/*
    Copyright (C) 2014-2019 de4dot@gmail.com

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
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using dnSpy.Avalonia.AsmEditor;
using dnSpy.Avalonia.Controls;
using dnSpy.Avalonia.Dialogs;
using dnSpy.Avalonia.Images;
using dnSpy.Avalonia.Themes;
using dnSpy.Contracts.Debugger;
using dnSpy.Contracts.Debugger.CallStack;
using dnSpy.Contracts.Debugger.Evaluation;
using dnSpy.Contracts.MVVM;
using dnSpy.Contracts.Settings;
using dnSpy.Contracts.Text;
using dnSpy.Debugger.Evaluation;

namespace dnSpy.Avalonia.Debugger {
	// A row in one of the variables windows. The tree is shown as a flat list, see VariablesPanel.Rows
	sealed class VariableRow {
		public VariableRow? Parent { get; }
		public int Level { get; }
		// Null if it's the 'show more' row, or if a watch expression couldn't be evaluated
		public DbgValueNode? Node { get; set; }
		// Identifies the row after the variables have been refreshed
		public string Key { get; set; } = string.Empty;
		public string? ImageName { get; set; }
		public ColoredText Name { get; set; } = new ColoredText();
		public ColoredText Value { get; set; } = new ColoredText();
		// The value without the object id
		public string ValueText { get; set; } = string.Empty;
		public ColoredText Type { get; set; } = new ColoredText();
		public bool ValueChanged { get; set; }
		public bool CanExpand { get; set; }
		public bool IsExpanded { get; set; }
		public bool IsShowMore { get; set; }
		public WatchExpression? Watch { get; set; }

		public VariableRow(VariableRow? parent) {
			Parent = parent;
			Level = parent is null ? 0 : parent.Level + 1;
		}
	}

	sealed class WatchExpression {
		public string Expression { get; }
		public object? EvaluatorState { get; set; }
		public DbgLanguage? EvaluatorStateLanguage { get; set; }
		// true if the user wants to evaluate it even if it has side effects
		public bool ForceEval { get; set; }
		public WatchExpression(string expression) => Expression = expression;
	}

	// Base class of the locals, autos, static fields and watch windows
	abstract class VariablesPanel : DebuggerPanel {
		// Number of children that are created when a node is expanded and when the 'show more' row is activated
		const int ChildrenCount = 1000;
		public override DebuggerChange Changes => DebuggerChange.Frames;

		protected Table Table { get; private set; } = null!;
		internal ObservableCollection<VariableRow> Rows { get; } = new ObservableCollection<VariableRow>();
		readonly HashSet<string> expandedKeys = new HashSet<string>(StringComparer.Ordinal);
		readonly Dictionary<string, int> childrenCounts = new Dictionary<string, int>(StringComparer.Ordinal);
		// The values that are shown (row key -> value) and the values the last time the process was paused
		Dictionary<string, string> currentValues = new Dictionary<string, string>(StringComparer.Ordinal);
		Dictionary<string, string> oldValues = new Dictionary<string, string>(StringComparer.Ordinal);
		// The method that the values belong to
		string? valuesMethod;
		DbgStackFrame? valuesFrame;
		DbgEvaluationInfo? evalInfo;

		protected VariablesPanel(MainWindow window, DebuggerServices services, string title) : base(window, services, title) { }

		protected override Control CreateContent() {
			Table = new Table(new[] { new TableColumn("Name", 300), new TableColumn("Value", 500), new TableColumn("Type", 350) }, item => CreateCells((VariableRow)item));
			Table.List.ItemsSource = Rows;
			Table.ItemActivated += item => Activate((VariableRow)item);
			Table.List.KeyDown += List_KeyDown;

			var menu = new ContextMenu();
			var edit = Table.AddMenuItem(menu.Items, "_Edit Value...", () => EditValue(SelectedRow), "Edit", new KeyGesture(Key.F2));
			var copy = Table.AddMenuItem(menu.Items, "_Copy", Copy, "Copy", CopyGesture);
			var copyValue = Table.AddMenuItem(menu.Items, "Copy _Value", () => CopyToClipboard(string.Join(Environment.NewLine, Table.GetSelectedItems<VariableRow>().Select(a => a.Value.ToString()))));
			var copyExpression = Table.AddMenuItem(menu.Items, "Copy E_xpression", () => CopyToClipboard(string.Join(Environment.NewLine, GetExpressions())));
			menu.Items.Add(new Separator());
			var addWatch = Table.AddMenuItem(menu.Items, "Add _Watch", () => {
				foreach (var expression in GetExpressions())
					Window.AddWatch(expression);
			}, "Watch");
			var makeObjectId = Table.AddMenuItem(menu.Items, "_Make Object ID", () => MakeObjectIds(Table.GetSelectedItems<VariableRow>()));
			var deleteObjectId = Table.AddMenuItem(menu.Items, "Delete _Object ID", () => DeleteObjectIds(Table.GetSelectedItems<VariableRow>()));
			var showMemory = Table.AddMenuItem(menu.Items, "Show in Memor_y Window", () => ShowInMemoryWindow(SelectedRow), "MemoryWindow");
			var save = Table.AddMenuItem(menu.Items, "_Save...", () => SaveValue(SelectedRow), "Save");
			AddMenuItems(menu.Items);
			menu.Items.Add(new Separator());
			var hexadecimal = Table.AddMenuItem(menu.Items, "_Hexadecimal Display", () => {
				Services.Settings.UseHexadecimal = !Services.Settings.UseHexadecimal;
				// All numbers are different now
				oldValues.Clear();
				currentValues.Clear();
				Window.OnDebuggerChanged(DebuggerChange.Frames);
			});
			hexadecimal.ToggleType = MenuItemToggleType.CheckBox;
			menu.Opening += (s, e) => {
				var row = SelectedRow;
				edit.IsEnabled = CanEditValue(row);
				copy.IsEnabled = copyValue.IsEnabled = row is not null;
				copyExpression.IsEnabled = addWatch.IsEnabled = GetExpressions().Any();
				var values = GetValues(Table.GetSelectedItems<VariableRow>());
				makeObjectId.IsVisible = values.Any(a => Services.ObjectIds.CanCreateObjectId(a));
				deleteObjectId.IsVisible = values.Any(a => Services.ObjectIds.GetObjectId(a) is not null);
				showMemory.IsEnabled = save.IsEnabled = GetRawAddress(row) is not null;
				hexadecimal.IsChecked = Services.Settings.UseHexadecimal;
			};
			Table.List.ContextMenu = menu;
			return Table;
		}

		protected virtual void AddMenuItems(ItemCollection items) { }

		protected VariableRow? SelectedRow => Table.List.SelectedItem as VariableRow;

		string[] GetExpressions() => Table.GetSelectedItems<VariableRow>().Where(a => a.Node?.CanEvaluateExpression == true).Select(a => a.Node!.Expression).ToArray();

		void Copy() => CopyToClipboard(string.Join(Environment.NewLine, Table.GetSelectedItems<VariableRow>().OrderBy(a => Rows.IndexOf(a)).Select(a => $"{a.Name}\t{a.Value}\t{a.Type}")));

		DbgValue[] GetValues(IEnumerable<VariableRow> rows) =>
			evalInfo is null || evalInfo.Frame.IsClosed ? Array.Empty<DbgValue>() : rows.Select(a => a.Node is DbgValueNode node && !node.IsClosed ? node.Value : null).OfType<DbgValue>().ToArray();

		internal void MakeObjectIds(IEnumerable<VariableRow> rows) {
			var values = GetValues(rows).Where(a => Services.ObjectIds.CanCreateObjectId(a)).ToArray();
			if (values.Length != 0)
				Services.ObjectIds.CreateObjectIds(values);
		}

		internal void DeleteObjectIds(IEnumerable<VariableRow> rows) {
			var ids = GetValues(rows).Select(a => Services.ObjectIds.GetObjectId(a)).OfType<DbgObjectId>().ToArray();
			if (ids.Length != 0)
				Services.ObjectIds.Remove(ids);
		}

		// The address of the value's data, eg. a string's characters
		DbgRawAddressValue? GetRawAddress(VariableRow? row) =>
			row is not null && GetValues(new[] { row }) is { Length: 1 } values && values[0].GetRawAddressValue(onlyDataAddress: true) is DbgRawAddressValue address && address.Length != 0 ? address : null;

		internal void ShowInMemoryWindow(VariableRow? row) {
			if (GetRawAddress(row) is DbgRawAddressValue address)
				Window.ShowMemory(evalInfo!.Runtime.Process, address.Address, address.Length);
		}

		void SaveValue(VariableRow? row) {
			if (GetRawAddress(row) is not DbgRawAddressValue address)
				return;
			// Read it before the dialog is shown, the process could be continued
			var data = evalInfo!.Runtime.Process.ReadMemory(address.Address, (int)Math.Min(address.Length, int.MaxValue / 2));
			if (DialogUtils.PickSaveFilename(Window, null, "bin", PickFilenameConstants.AnyFilenameFilter) is string filename)
				Window.ShowErrorIfFailed(() => System.IO.File.WriteAllBytes(filename, data));
		}

		static string GetImageName(DbgValueNode node) {
			var name = node.ImageName ?? string.Empty;
			switch (name) {
			case PredefinedDbgValueNodeImageNames.Information:
			case PredefinedDbgValueNodeImageNames.Warning:
			case PredefinedDbgValueNodeImageNames.Error:
				name = "Status" + name;
				break;
			// There's an image with this name but it's not the one that's used by the debugger
			case PredefinedDbgValueNodeImageNames.Parameter:
				return "FieldPublic";
			case PredefinedDbgValueNodeImageNames.InstanceMembers:
			case PredefinedDbgValueNodeImageNames.StaticMembers:
				name = "ClassPublic";
				break;
			default:
				name = Replace(name, "FamilyAndAssembly", "Internal") ?? Replace(name, "FamilyOrAssembly", "Shortcut") ?? Replace(name, "CompilerControlled", "Sealed") ??
					Replace(name, "Assembly", "Internal") ?? Replace(name, "Family", "Protected") ?? name;
				break;
			}
			if (ImageCache.Get(name) is not null)
				return name;
			if (ImageCache.Get(name + "Public") is not null)
				return name + "Public";
			return name == "PropertyPublic" ? "Property" : "FieldPublic";
		}

		static string? Replace(string name, string suffix, string newSuffix) =>
			name.EndsWith(suffix, StringComparison.Ordinal) ? name.Substring(0, name.Length - suffix.Length) + newSuffix : null;

		Control[] CreateCells(VariableRow row) {
			var toggle = new Border { Width = 16, Height = 16, Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Center };
			if (row.CanExpand) {
				toggle.Child = new global::Avalonia.Controls.Shapes.Path {
					Data = Geometry.Parse(row.IsExpanded ? "M 0,7 L 7,7 L 7,0 Z" : "M 0,0 L 5,5 L 0,10 Z"),
					Fill = Brushes.Gray,
					HorizontalAlignment = HorizontalAlignment.Center,
					VerticalAlignment = VerticalAlignment.Center,
				};
			}
			toggle.PointerPressed += (s, e) => {
				if (row.CanExpand && e.GetCurrentPoint(toggle).Properties.IsLeftButtonPressed) {
					ToggleExpanded(row);
					e.Handled = true;
				}
			};
			var name = Table.Text(row.Name);
			var nameCell = new DockPanel { Margin = new Thickness(row.Level * 14, 0, 0, 0), Children = { toggle, Table.Image(row.ImageName), name } };
			var value = Table.Text(row.Value);
			ToolTip.SetTip(value, row.Value.Parts.Count == 0 ? null : row.Value.ToString());
			var valueCell = new Border {
				Child = value,
				Background = row.ValueChanged ? TextColorTheme.Current.GetByName("debuggervaluechangedhighlight").Background : null,
			};
			return new Control[] { nameCell, valueCell, Table.Text(row.Type) };
		}

		void List_KeyDown(object? sender, KeyEventArgs e) {
			var row = SelectedRow;
			if (CopyGesture.Matches(e))
				Copy();
			else if (row is null || e.KeyModifiers != KeyModifiers.None)
				return;
			else if (e.Key == Key.F2)
				EditValue(row);
			else if (e.Key == Key.Right && row.CanExpand && !row.IsExpanded)
				ToggleExpanded(row);
			else if (e.Key == Key.Left && row.IsExpanded)
				ToggleExpanded(row);
			else if (e.Key == Key.Left && row.Parent is not null) {
				Table.List.SelectedItem = row.Parent;
				Table.List.ScrollIntoView(row.Parent);
			}
			else
				return;
			e.Handled = true;
		}

		protected virtual void Activate(VariableRow row) {
			if (row.IsShowMore)
				ShowMore(row);
			else if (CanEditValue(row))
				EditValue(row);
			else if (row.CanExpand)
				ToggleExpanded(row);
		}

		void ShowMore(VariableRow row) {
			var parent = row.Parent!;
			childrenCounts.TryGetValue(parent.Key, out int count);
			childrenCounts[parent.Key] = Math.Max(count, ChildrenCount) + ChildrenCount;
			SetExpanded(parent, false);
			SetExpanded(parent, true);
		}

		protected override void Refresh() {
			var selectedKey = SelectedRow?.Key;
			var focused = Table.List.IsKeyboardFocusWithin;
			var oldInfo = evalInfo;
			evalInfo = null;
			CloseNodes(Rows);
			Rows.Clear();
			oldInfo?.Context.Close();

			var frame = Services.CallStack.ActiveFrame;
			if (frame is null || frame.IsClosed) {
				AddRows(0, GetRootRowsNotDebugging());
				return;
			}
			try {
				var language = Services.Languages.GetCurrentLanguage(frame.Runtime.RuntimeKindGuid);
				evalInfo = new DbgEvaluationInfo(language.CreateContext(frame), frame);
				var frameKey = $"{frame.Process.Id}:{frame.Thread.Id}:{frame.Module?.Name}:{frame.FunctionToken:X8}";
				if (frameKey != valuesMethod) {
					oldValues.Clear();
					currentValues.Clear();
				}
				else if (frame != valuesFrame)
					oldValues = currentValues;
				currentValues = new Dictionary<string, string>(StringComparer.Ordinal);
				valuesMethod = frameKey;
				valuesFrame = frame;
				var rows = GetRootRows(evalInfo, language);
				var usedKeys = new HashSet<string>(StringComparer.Ordinal);
				foreach (var row in rows)
					InitializeRow(row, usedKeys);
				AddRows(0, rows);
				foreach (var row in rows) {
					if (row.CanExpand && expandedKeys.Contains(row.Key))
						SetExpanded(row, true);
				}
			}
			// A TaskCanceledException is thrown if the runtime's dispatcher has shut down
			catch (Exception) when (frame.IsClosed || frame.Runtime.IsClosed) {
			}

			if (selectedKey is not null && Rows.FirstOrDefault(a => a.Key == selectedKey) is VariableRow newSelected)
				Table.List.SelectedItem = newSelected;
			if (focused)
				Table.List.Focus();
		}

		void AddRows(int index, IList<VariableRow> rows) {
			foreach (var row in rows)
				Rows.Insert(index++, row);
		}

		void CloseNodes(IEnumerable<VariableRow> rows) {
			var nodes = rows.Select(a => a.Node).OfType<DbgObject>().Where(a => !a.IsClosed).Distinct().ToArray();
			if (nodes.Length != 0)
				Services.DbgManager.Close(nodes);
		}

		protected virtual IList<VariableRow> GetRootRowsNotDebugging() => Array.Empty<VariableRow>();
		protected abstract IList<VariableRow> GetRootRows(DbgEvaluationInfo evalInfo, DbgLanguage language);

		protected static VariableRow CreateRow(DbgValueNode node) => new VariableRow(null) { Node = node };

		protected DbgValueNodeEvaluationOptions GetNodeOptions() {
			var settings = Services.Settings;
			var options = DbgValueNodeEvaluationOptions.None;
			if (!settings.PropertyEvalAndFunctionCalls)
				options |= DbgValueNodeEvaluationOptions.NoFuncEval;
			if (settings.ShowRawStructureOfObjects)
				options |= DbgValueNodeEvaluationOptions.RawView;
			if (settings.HideCompilerGeneratedMembers)
				options |= DbgValueNodeEvaluationOptions.HideCompilerGeneratedMembers;
			if (settings.RespectHideMemberAttributes)
				options |= DbgValueNodeEvaluationOptions.RespectHideMemberAttributes;
			if (settings.HideDeprecatedError)
				options |= DbgValueNodeEvaluationOptions.HideDeprecatedError;
			if (settings.ShowOnlyPublicMembers)
				options |= DbgValueNodeEvaluationOptions.PublicMembers;
			return options;
		}

		DbgValueFormatterOptions GetFormatterOptions(bool edit) {
			var settings = Services.Settings;
			var options = DbgValueFormatterOptions.Namespaces | DbgValueFormatterOptions.IntrinsicTypeKeywords;
			if (edit)
				options |= DbgValueFormatterOptions.Edit;
			if (!settings.UseHexadecimal)
				options |= DbgValueFormatterOptions.Decimal;
			if (settings.PropertyEvalAndFunctionCalls)
				options |= DbgValueFormatterOptions.FuncEval;
			if (settings.PropertyEvalAndFunctionCalls && settings.UseStringConversionFunction)
				options |= DbgValueFormatterOptions.ToString;
			if (settings.UseDigitSeparators)
				options |= DbgValueFormatterOptions.DigitSeparators;
			if (settings.FullString)
				options |= DbgValueFormatterOptions.FullString;
			return options;
		}

		// Formats the row and gives it a unique key
		void InitializeRow(VariableRow row, HashSet<string> usedKeys) {
			var node = row.Node;
			if (node is not null && evalInfo is not null) {
				var name = new DbgColoredTextWriter();
				var value = new DbgColoredTextWriter();
				var expectedType = new DbgColoredTextWriter();
				var actualType = new DbgColoredTextWriter();
				var options = GetFormatterOptions(edit: false);
				var typeOptions = DbgValueFormatterTypeOptions.Namespaces | DbgValueFormatterTypeOptions.IntrinsicTypeKeywords;
				if (!Services.Settings.UseHexadecimal)
					typeOptions |= DbgValueFormatterTypeOptions.Decimal;
				node.FormatName(evalInfo, name, options);
				if (node.ErrorMessage is string error)
					value.Text.Write(TextColor.Error, PredefinedEvaluationErrorMessagesHelper.GetErrorMessage(error));
				else
					node.FormatValue(evalInfo, value, options, null);
				row.ValueText = value.Text.ToString();
				if (node.Value is DbgValue dbgValue && Services.ObjectIds.GetObjectId(dbgValue) is DbgObjectId objectId) {
					value.Text.Write(TextColor.Text, " ");
					value.Text.Write(TextColor.Punctuation, "{");
					evalInfo.Context.Language.Formatter.FormatObjectIdName(evalInfo.Context, value, objectId.Id);
					value.Text.Write(TextColor.Punctuation, "}");
				}
				node.FormatExpectedType(evalInfo, expectedType, typeOptions, options, null);
				node.FormatActualType(evalInfo, actualType, typeOptions, options, null);
				var type = expectedType.Text;
				if (actualType.Text.Parts.Count != 0 && actualType.Text.ToString() != type.ToString()) {
					type.Write(TextColor.Text, " {");
					foreach (var (color, text) in actualType.Text.Parts)
						type.Write(color, text);
					type.Write(TextColor.Text, "}");
				}
				row.Name = name.Text;
				row.Value = value.Text;
				row.Type = type;
				row.ImageName = GetImageName(node);
				row.CanExpand = node.HasChildren ?? node.GetChildCount(evalInfo) != 0;
			}
			var key = $"{row.Parent?.Key}/{row.Name}";
			var uniqueKey = key;
			for (int i = 2; !usedKeys.Add(uniqueKey); i++)
				uniqueKey = $"{key}#{i}";
			row.Key = uniqueKey;
			currentValues[row.Key] = row.ValueText;
			row.ValueChanged = Services.Settings.HighlightChangedVariables && oldValues.TryGetValue(row.Key, out var oldValue) && oldValue != row.ValueText;
		}

		internal void ToggleExpanded(VariableRow row) {
			if (row.Node is null || row.Node.IsClosed)
				return;
			if (row.IsExpanded)
				expandedKeys.Remove(row.Key);
			else
				expandedKeys.Add(row.Key);
			SetExpanded(row, !row.IsExpanded);
		}

		void SetExpanded(VariableRow row, bool expand) {
			int index = Rows.IndexOf(row);
			if (index < 0 || row.IsExpanded == expand || evalInfo is null)
				return;
			row.IsExpanded = expand;
			if (!expand) {
				int end = index + 1;
				while (end < Rows.Count && Rows[end].Level > row.Level)
					end++;
				CloseNodes(Rows.Skip(index + 1).Take(end - index - 1).ToArray());
				while (--end > index)
					Rows.RemoveAt(end);
			}
			else {
				var children = CreateChildren(row, evalInfo);
				AddRows(index + 1, children);
				foreach (var child in children) {
					if (child.CanExpand && expandedKeys.Contains(child.Key))
						SetExpanded(child, true);
				}
			}
			// Recreates the row's controls
			bool isSelected = Table.List.SelectedItem == row;
			Rows[index] = row;
			if (isSelected)
				Table.List.SelectedItem = row;
		}

		List<VariableRow> CreateChildren(VariableRow row, DbgEvaluationInfo evalInfo) {
			var children = new List<VariableRow>();
			var node = row.Node!;
			try {
				ulong total = node.GetChildCount(evalInfo);
				if (!childrenCounts.TryGetValue(row.Key, out int maxCount))
					maxCount = ChildrenCount;
				int count = (int)Math.Min(total, (ulong)maxCount);
				var usedKeys = new HashSet<string>(StringComparer.Ordinal);
				foreach (var child in node.GetChildren(evalInfo, 0, count, GetNodeOptions())) {
					var childRow = new VariableRow(row) { Node = child };
					InitializeRow(childRow, usedKeys);
					children.Add(childRow);
				}
				if ((ulong)count < total) {
					var showMore = new VariableRow(row) { IsShowMore = true, ImageName = "StatusInformation" };
					showMore.Name.Write(TextColor.Text, $"Show more ({(ulong)count} of {total} are shown)");
					InitializeRow(showMore, usedKeys);
					children.Add(showMore);
				}
			}
			catch (Exception) when (evalInfo.Frame.IsClosed || evalInfo.Runtime.IsClosed) {
			}
			return children;
		}

		bool CanEditValue(VariableRow? row) => evalInfo is not null && row?.Node is DbgValueNode node && !node.IsClosed && !node.IsReadOnly && !evalInfo.Frame.IsClosed;

		async void EditValue(VariableRow? row) {
			if (row is null || !CanEditValue(row))
				return;
			var writer = new DbgColoredTextWriter();
			row.Node!.FormatValue(evalInfo!, writer, GetFormatterOptions(edit: true), null);
			var oldText = writer.Text.ToString();
			var text = await InputBox.ShowAsync(Window, "Edit Value", row.Name.ToString(), oldText);
			if (text is null || text == oldText)
				return;
			var error = Assign(row, text);
			if (error is not null)
				await MessageBox.ShowAsync(Window, error, "Edit Value");
		}

		// Returns an error message or null
		internal string? Assign(VariableRow row, string expression) {
			// The process could've been continued while the dialog was shown
			if (!CanEditValue(row))
				return null;
			var result = row.Node!.Assign(evalInfo!, expression, DbgEvaluationOptions.Expression);
			// Highlight the values that were changed by the assignment
			oldValues = new Dictionary<string, string>(currentValues, StringComparer.Ordinal);
			// Other variables could've been changed too
			Window.OnDebuggerChanged(DebuggerChange.Frames);
			return result.Error is null ? null : PredefinedEvaluationErrorMessagesHelper.GetErrorMessage(result.Error);
		}
	}

	sealed class LocalsPanel : VariablesPanel {
		public LocalsPanel(MainWindow window, DebuggerServices services) : base(window, services, "Locals") { }

		protected override IList<VariableRow> GetRootRows(DbgEvaluationInfo evalInfo, DbgLanguage language) {
			var settings = Services.Settings;
			var options = GetNodeOptions();
			var localsOptions = DbgLocalsValueNodeEvaluationOptions.None;
			if (settings.ShowCompilerGeneratedVariables)
				localsOptions |= DbgLocalsValueNodeEvaluationOptions.ShowCompilerGeneratedVariables;
			if (settings.ShowDecompilerGeneratedVariables)
				localsOptions |= DbgLocalsValueNodeEvaluationOptions.ShowDecompilerGeneratedVariables;
			if (settings.ShowRawLocals)
				localsOptions |= DbgLocalsValueNodeEvaluationOptions.ShowRawLocals;

			var nodes = new List<DbgValueNode>();
			nodes.AddRange(language.ExceptionsProvider.GetNodes(evalInfo, options));
			if (settings.ShowReturnValues)
				nodes.AddRange(language.ReturnValuesProvider.GetNodes(evalInfo, options));
			var objectIds = Services.ObjectIds.GetObjectIds(evalInfo.Runtime).OrderBy(a => a.Id).ToArray();
			if (objectIds.Length != 0)
				nodes.AddRange(language.ValueNodeFactory.Create(evalInfo, objectIds, options));
			var locals = language.LocalsProvider.GetNodes(evalInfo, options, localsOptions);
			if (settings.SortParameters || settings.SortLocals) {
				bool together = settings.GroupParametersAndLocalsTogether;
				nodes.AddRange(locals.Select((a, i) => (a, i))
					.OrderBy(t => together ? 0 : t.a.Kind == DbgLocalsValueNodeKind.Parameter ? 0 : t.a.Kind == DbgLocalsValueNodeKind.Local ? 1 : 2)
					.ThenBy(t => together || (t.a.Kind == DbgLocalsValueNodeKind.Parameter ? settings.SortParameters : settings.SortLocals) ? t.a.ValueNode.Expression : string.Empty, StringComparer.OrdinalIgnoreCase)
					.ThenBy(t => t.i)
					.Select(t => t.a.ValueNode));
			}
			else
				nodes.AddRange(locals.Select(a => a.ValueNode));
			nodes.AddRange(language.TypeVariablesProvider.GetNodes(evalInfo, options));
			return nodes.Select(CreateRow).ToArray();
		}
	}

	sealed class AutosPanel : VariablesPanel {
		public AutosPanel(MainWindow window, DebuggerServices services) : base(window, services, "Autos") { }

		protected override IList<VariableRow> GetRootRows(DbgEvaluationInfo evalInfo, DbgLanguage language) {
			var nodes = new List<DbgValueNode>();
			if (Services.Settings.ShowReturnValues)
				nodes.AddRange(language.ReturnValuesProvider.GetNodes(evalInfo, GetNodeOptions()));
			nodes.AddRange(language.AutosProvider.GetNodes(evalInfo, GetNodeOptions()));
			return nodes.Select(CreateRow).ToArray();
		}
	}

	sealed class StaticFieldsPanel : VariablesPanel {
		public StaticFieldsPanel(MainWindow window, DebuggerServices services) : base(window, services, "Static Fields") { }

		protected override IList<VariableRow> GetRootRows(DbgEvaluationInfo evalInfo, DbgLanguage language) =>
			language.StaticFieldsProvider.GetNodes(evalInfo, GetNodeOptions()).Select(CreateRow).ToArray();
	}

	sealed class WatchPanel : VariablesPanel {
		public const int Count = 4;
		// The WPF app uses the same section and indexes
		static readonly Guid SETTINGS_GUID = new Guid("4052EF89-2381-4CD0-B296-A5497C204B98");
		readonly ISettingsService settingsService;
		readonly int index;
		readonly List<WatchExpression> expressions = new List<WatchExpression>();

		internal IReadOnlyList<WatchExpression> Expressions => expressions;

		public WatchPanel(MainWindow window, DebuggerServices services, ISettingsService settingsService, int index) : base(window, services, $"Watch {index + 1}") {
			this.index = index;
			this.settingsService = settingsService;
			if (GetSection() is ISettingsSection section) {
				foreach (var exprSection in section.SectionsWithName("Expression")) {
					if (exprSection.Attribute<string>("Value") is string expression)
						expressions.Add(new WatchExpression(expression));
				}
			}
		}

		ISettingsSection? GetSection() =>
			settingsService.GetOrCreateSection(SETTINGS_GUID).SectionsWithName("Watch").FirstOrDefault(a => a.Attribute<int?>("Index") == index);

		void Save() {
			var parent = settingsService.GetOrCreateSection(SETTINGS_GUID);
			if (GetSection() is ISettingsSection oldSection)
				parent.RemoveSection(oldSection);
			var section = parent.CreateSection("Watch");
			section.Attribute("Index", index);
			foreach (var expression in expressions)
				section.CreateSection("Expression").Attribute("Value", expression.Expression);
		}

		void OnExpressionsChanged() {
			Save();
			OnChanged(DebuggerChange.Frames);
		}

		protected override Control CreateContent() {
			var table = base.CreateContent();
			var textBox = new TextBox { PlaceholderText = "Add an expression", FontSize = 12, MinHeight = 24, Padding = new Thickness(4, 2) };
			textBox.KeyDown += (s, e) => {
				if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None) {
					Add(textBox.Text ?? string.Empty);
					textBox.Text = string.Empty;
					e.Handled = true;
				}
			};
			Table.List.KeyDown += (s, e) => {
				if (e.Key == Key.Delete && e.KeyModifiers == KeyModifiers.None) {
					DeleteSelected();
					e.Handled = true;
				}
			};
			DockPanel.SetDock(textBox, Dock.Bottom);
			return new DockPanel { Children = { textBox, table } };
		}

		protected override void AddMenuItems(ItemCollection items) {
			Table.AddMenuItem(items, "Edit Expression...", EditExpression);
			Table.AddMenuItem(items, "_Delete Watch", DeleteSelected, "DeleteWatch", new KeyGesture(Key.Delete));
			Table.AddMenuItem(items, "Clear _All", () => {
				expressions.Clear();
				OnExpressionsChanged();
			});
		}

		public void Add(string expression) {
			expression = expression.Trim();
			if (expression.Length == 0)
				return;
			expressions.Add(new WatchExpression(expression));
			OnExpressionsChanged();
		}

		void DeleteSelected() {
			var selected = Table.GetSelectedItems<VariableRow>().Select(a => a.Watch).OfType<WatchExpression>().ToArray();
			if (selected.Length == 0)
				return;
			expressions.RemoveAll(selected.Contains);
			OnExpressionsChanged();
		}

		async void EditExpression() {
			if (SelectedRow?.Watch is not WatchExpression watch)
				return;
			var text = await InputBox.ShowAsync(Window, "Edit Expression", "Expression", watch.Expression);
			int index = expressions.IndexOf(watch);
			if (string.IsNullOrWhiteSpace(text) || index < 0)
				return;
			expressions[index] = new WatchExpression(text.Trim());
			OnExpressionsChanged();
		}

		protected override void Activate(VariableRow row) {
			if (row.Watch is WatchExpression watch && row.Node?.CausesSideEffects == true) {
				watch.ForceEval = true;
				Window.OnDebuggerChanged(DebuggerChange.Frames);
			}
			else
				base.Activate(row);
		}

		protected override IList<VariableRow> GetRootRowsNotDebugging() => expressions.Select(a => {
			var row = new VariableRow(null) { Watch = a, ImageName = "StatusError", Key = a.Expression };
			row.Name.Write(TextColor.Text, a.Expression);
			row.Value.Write(TextColor.Error, "The expression can only be evaluated when the process is paused");
			return row;
		}).ToArray();

		protected override IList<VariableRow> GetRootRows(DbgEvaluationInfo evalInfo, DbgLanguage language) {
			if (expressions.Count == 0)
				return Array.Empty<VariableRow>();
			var infos = expressions.Select(a => {
				var options = DbgEvaluationOptions.Expression;
				if (!a.ForceEval)
					options |= DbgEvaluationOptions.NoSideEffects;
				a.ForceEval = false;
				if (a.EvaluatorStateLanguage != language) {
					a.EvaluatorStateLanguage = language;
					a.EvaluatorState = language.ExpressionEvaluator.CreateExpressionEvaluatorState();
				}
				// Watch expressions can always call methods
				return new DbgExpressionEvaluationInfo(a.Expression, GetNodeOptions() & ~DbgValueNodeEvaluationOptions.NoFuncEval, options, a.EvaluatorState);
			}).ToArray();
			var nodes = language.ValueNodeFactory.Create(evalInfo, infos);
			return nodes.Select((a, i) => new VariableRow(null) { Node = a.ValueNode, Watch = expressions[i] }).ToArray();
		}
	}
}
