/*
    Copyright (C) 2014-2026 de4dot@gmail.com

    This file is part of dnSpy

    dnSpy is free software: you can redistribute it and/or modify
    it under the terms of the GNU General Public License as published by
    the Free Software Foundation, either version 3 of the License, or
    (at your option) any later version.

    dnSpy is distributed in the hope that it will be useful,
    but WITHOUT ANY WARRANTY; without even the implied warranty of
    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
    GNU General Public License for more details.

    You should have received a copy of the GNU General Public License
    along with dnSpy.  If not, see <http://www.gnu.org/licenses/>.
*/

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using dnlib.DotNet;
using dnlib.DotNet.Emit;
using dnSpy.Avalonia.Controls;
using dnSpy.Avalonia.Debugger;
using dnSpy.Contracts.Text;

namespace dnSpy.Avalonia.Strings {
	enum StringKind {
		IL,
		Constant,
		Attribute,
	}

	// A string literal and where it's used
	sealed class StringReference {
		public string Value { get; }
		public StringKind Kind { get; }
		// A type or member, or the module or assembly if it's one of their attributes
		public object Owner { get; }
		public ModuleDef Module { get; }
		public uint ILOffset { get; }
		public string Literal { get; }
		public string OwnerText { get; }

		public StringReference(string value, StringKind kind, object owner, ModuleDef module, uint ilOffset, string? details) {
			Value = value;
			Kind = kind;
			Owner = owner;
			Module = module;
			ILOffset = ilOffset;
			Literal = ToLiteral(value);
			OwnerText = (owner is IMemberDef member ? member.FullName : owner.ToString()) + (kind == StringKind.IL ? $" IL_{ilOffset:X4}" : details is null ? string.Empty : $" {details}");
		}

		static string ToLiteral(string value) {
			var sb = new StringBuilder(value.Length + 2).Append('"');
			foreach (var c in value) {
				switch (c) {
				case '"': sb.Append("\\\""); break;
				case '\\': sb.Append("\\\\"); break;
				case '\n': sb.Append("\\n"); break;
				case '\r': sb.Append("\\r"); break;
				case '\t': sb.Append("\\t"); break;
				case '\0': sb.Append("\\0"); break;
				default:
					if (char.IsControl(c))
						sb.Append("\\u").Append(((int)c).ToString("X4"));
					else
						sb.Append(c);
					break;
				}
			}
			return sb.Append('"').ToString();
		}
	}

	static class StringFinder {
		public static List<StringReference> Find(IEnumerable<ModuleDef> modules, CancellationToken cancellationToken) {
			var result = new List<StringReference>();
			foreach (var module in modules) {
				AddAttributes(result, module, module, module);
				if (module.IsManifestModule && module.Assembly is AssemblyDef asm)
					AddAttributes(result, asm, asm, module);
				foreach (var type in module.GetTypes()) {
					cancellationToken.ThrowIfCancellationRequested();
					AddAttributes(result, type, type, module);
					foreach (var param in type.GenericParameters)
						AddAttributes(result, param, type, module);
					foreach (var field in type.Fields) {
						AddConstant(result, field, field, module);
						AddAttributes(result, field, field, module);
					}
					foreach (var property in type.Properties) {
						AddConstant(result, property, property, module);
						AddAttributes(result, property, property, module);
					}
					foreach (var @event in type.Events)
						AddAttributes(result, @event, @event, module);
					foreach (var method in type.Methods)
						AddMethod(result, method, module);
				}
			}
			return result;
		}

		static void AddMethod(List<StringReference> result, MethodDef method, ModuleDef module) {
			AddAttributes(result, method, method, module);
			foreach (var param in method.GenericParameters)
				AddAttributes(result, param, method, module);
			foreach (var param in method.ParamDefs) {
				AddConstant(result, param, method, module);
				AddAttributes(result, param, method, module);
			}
			if (method.Body is not CilBody body)
				return;
			foreach (var instr in body.Instructions) {
				if (instr.OpCode.Code == Code.Ldstr && instr.Operand is string { Length: > 0 } value)
					result.Add(new StringReference(value, StringKind.IL, method, module, instr.Offset, null));
			}
		}

		static void AddConstant(List<StringReference> result, IHasConstant item, object owner, ModuleDef module) {
			if (item.Constant?.Value is string { Length: > 0 } value)
				result.Add(new StringReference(value, StringKind.Constant, owner, module, 0, item is ParamDef param ? param.Name : null));
		}

		static void AddAttributes(List<StringReference> result, IHasCustomAttribute item, object owner, ModuleDef module) {
			foreach (var ca in item.CustomAttributes) {
				foreach (var arg in ca.ConstructorArguments)
					AddArgument(result, ca, arg.Value, owner, module);
				foreach (var arg in ca.NamedArguments)
					AddArgument(result, ca, arg.Value, owner, module);
			}
		}

		static void AddArgument(List<StringReference> result, CustomAttribute ca, object? value, object owner, ModuleDef module) {
			switch (value) {
			case UTF8String { Length: > 0 } s:
				result.Add(new StringReference(s.String, StringKind.Attribute, owner, module, 0, $"[{ca.AttributeType?.Name}]"));
				break;
			case CAArgument arg:
				AddArgument(result, ca, arg.Value, owner, module);
				break;
			case IEnumerable<CAArgument> args:
				foreach (var arg in args)
					AddArgument(result, ca, arg.Value, owner, module);
				break;
			}
		}
	}

	// Lists all strings of the selected modules
	sealed class StringsPanel : DockPanel {
		readonly Table table;
		readonly TextBlock status = new TextBlock { VerticalAlignment = VerticalAlignment.Center, FontSize = 12, Margin = new global::Avalonia.Thickness(8, 0) };
		StringReference[] all = Array.Empty<StringReference>();
		CancellationTokenSource? cancellation;

		public TextBox SearchText { get; } = new TextBox { PlaceholderText = "Search", Width = 280, FontSize = 12, MinHeight = 24, Padding = new global::Avalonia.Thickness(4, 2) };
		public ModuleDef[] Modules { get; private set; } = Array.Empty<ModuleDef>();
		public IReadOnlyList<StringReference> Rows { get; private set; } = Array.Empty<StringReference>();
		public bool IsSearching => cancellation is not null;
		public event Action<StringReference, bool>? FollowReference;

		public StringsPanel() {
			table = new Table(new[] { new TableColumn("String", 480), new TableColumn("Kind", 80), new TableColumn("Used By", 520), new TableColumn("Module", 200) }, item => {
				var reference = (StringReference)item;
				var text = new ColoredText();
				text.Write(BoxedTextColor.String, reference.Literal.Length <= 500 ? reference.Literal : reference.Literal.Substring(0, 500) + "...");
				return new[] { Table.Text(text), Table.Text(reference.Kind.ToString()), Table.Text(reference.OwnerText), Table.Text(reference.Module.Name) };
			});
			table.ItemActivated += a => FollowReference?.Invoke((StringReference)a, false);
			SearchText.TextChanged += (s, e) => Filter();
			var toolBar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new global::Avalonia.Thickness(2), Children = { SearchText, status } };
			SetDock(toolBar, Dock.Top);
			Children.Add(toolBar);
			Children.Add(table);

			var menu = new ContextMenu();
			Table.AddMenuItem(menu.Items, "_Go to Code", () => Follow(false));
			Table.AddMenuItem(menu.Items, "Go to Code (New _Tab)", () => Follow(true));
			menu.Items.Add(new Separator());
			Table.AddMenuItem(menu.Items, "Copy _Value", () => Copy(a => a.Value));
			Table.AddMenuItem(menu.Items, "Copy _Literal", () => Copy(a => a.Literal));
			menu.Opening += (s, e) => {
				foreach (var item in menu.Items.OfType<MenuItem>())
					item.IsEnabled = table.List.SelectedItem is not null;
			};
			table.List.ContextMenu = menu;
			UpdateStatus();
		}

		void Follow(bool newTab) {
			if (table.List.SelectedItem is StringReference reference)
				FollowReference?.Invoke(reference, newTab);
		}

		void Copy(Func<StringReference, string> getText) {
			var items = table.GetSelectedItems<StringReference>();
			if (items.Length != 0 && TopLevel.GetTopLevel(this)?.Clipboard is IClipboard clipboard)
				_ = clipboard.SetTextAsync(string.Join(Environment.NewLine, items.Select(getText)));
		}

		public async void Analyze(ModuleDef[] modules) {
			cancellation?.Cancel();
			Modules = modules;
			all = Array.Empty<StringReference>();
			if (modules.Length == 0) {
				cancellation = null;
				Filter();
				return;
			}
			var current = cancellation = new CancellationTokenSource();
			Filter();
			List<StringReference> result;
			try {
				result = await Task.Run(() => StringFinder.Find(modules, current.Token), current.Token);
			}
			catch (OperationCanceledException) {
				return;
			}
			if (cancellation != current)
				return;
			cancellation = null;
			all = result.ToArray();
			Filter();
		}

		void Filter() {
			var text = SearchText.Text ?? string.Empty;
			Rows = text.Length == 0 ? all : all.Where(a => a.Value.Contains(text, StringComparison.OrdinalIgnoreCase)).ToArray();
			table.List.ItemsSource = Rows;
			UpdateStatus();
		}

		void UpdateStatus() => status.Text = IsSearching ? "Searching..." : Modules.Length == 0 ? "No module is selected" : $"{Rows.Count} of {all.Length} strings in {string.Join(", ", Modules.Take(3).Select(a => a.Name.String))}{(Modules.Length > 3 ? ", ..." : string.Empty)}";
	}
}
