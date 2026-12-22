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
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using dnSpy.Avalonia.Controls;
using dnSpy.Contracts.Debugger.Breakpoints.Code;
using dnSpy.Contracts.Debugger.DotNet.Code;

namespace dnSpy.Avalonia.Debugger {
	sealed class BreakpointsPanel : DebuggerPanel {
		public override DebuggerChange Changes => DebuggerChange.Breakpoints;

		internal sealed class Row {
			public DbgCodeBreakpoint Breakpoint { get; }
			public ColoredText Name { get; }
			public ColoredText Module { get; }
			public Row(DbgCodeBreakpoint breakpoint, ColoredText name, ColoredText module) {
				Breakpoint = breakpoint;
				Name = name;
				Module = module;
			}
		}

		Table table = null!;
		internal IReadOnlyList<Row> Rows { get; private set; } = Array.Empty<Row>();

		public BreakpointsPanel(MainWindow window, DebuggerServices services) : base(window, services, "Breakpoints") { }

		protected override Control CreateContent() {
			table = new Table(new[] {
				new TableColumn(string.Empty, 50), new TableColumn("Name", 500), new TableColumn("Labels", 100), new TableColumn("Condition", 180), new TableColumn("Hit Count", 160),
				new TableColumn("Filter", 120), new TableColumn("When Hit", 200), new TableColumn("Module", 200),
			}, item => {
				var row = (Row)item;
				var breakpoint = row.Breakpoint;
				var settings = breakpoint.Settings;
				var checkBox = new CheckBox { IsChecked = settings.IsEnabled, MinWidth = 0, MinHeight = 0, Padding = new Thickness(0), Focusable = false, VerticalAlignment = VerticalAlignment.Center };
				checkBox.IsCheckedChanged += (s, e) => {
					if (!breakpoint.IsClosed)
						breakpoint.IsEnabled = checkBox.IsChecked == true;
				};
				var enabled = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { checkBox, Table.Image(CodeMarker.GetImageName(breakpoint)) } };
				var message = breakpoint.BoundBreakpointsMessage;
				if (message.Severity != DbgBoundCodeBreakpointSeverity.None)
					ToolTip.SetTip(enabled, message.Message);
				return new[] {
					enabled,
					Table.Text(row.Name),
					Table.Text(settings.Labels is null ? null : string.Join(", ", settings.Labels)),
					Table.Text(GetConditionText(settings.Condition)),
					Table.Text(GetHitCountText(breakpoint, settings.HitCount)),
					Table.Text(settings.Filter?.Filter),
					Table.Text(settings.Trace is DbgCodeBreakpointTrace trace ? (trace.Continue ? "Print: " : "Break and print: ") + trace.Message : null),
					Table.Text(row.Module),
				};
			});
			table.ItemActivated += item => GoTo((Row)item, newTab: false);
			table.List.KeyDown += (s, e) => {
				if (e.KeyModifiers != KeyModifiers.None)
					return;
				if (e.Key == Key.Delete)
					Services.Breakpoints.Remove(GetSelected());
				else if (e.Key == Key.Space)
					ToggleEnabled();
				else
					return;
				e.Handled = true;
			};

			var menu = new ContextMenu();
			var goTo = Table.AddMenuItem(menu.Items, "_Go to Code", () => GoToSelected(false), "GoToSourceCode", new KeyGesture(Key.Enter));
			var goToNewTab = Table.AddMenuItem(menu.Items, "Go to Code (New _Tab)", () => GoToSelected(true));
			var disassembly = Table.AddMenuItem(menu.Items, "Go to D_isassembly", () => Window.ShowDisassembly(GetBoundBreakpoint()), "DisassemblyWindow");
			menu.Items.Add(new Separator());
			var settings = Table.AddMenuItem(menu.Items, "_Settings...", () => Window.EditBreakpointSettings(GetSelected()), "Settings");
			var toggle = Table.AddMenuItem(menu.Items, "Toggle _Enabled", ToggleEnabled, "ToggleAllBreakpoints", new KeyGesture(Key.Space));
			var resetHitCount = Table.AddMenuItem(menu.Items, "_Reset Hit Count", () => {
				Services.HitCounts.Reset(GetSelected());
				Window.OnDebuggerChanged(DebuggerChange.Breakpoints);
			});
			var export = Table.AddMenuItem(menu.Items, "E_xport Selected...", () => Window.ExportBreakpoints(GetSelected()), "Save");
			menu.Items.Add(new Separator());
			var delete = Table.AddMenuItem(menu.Items, "_Delete", () => Services.Breakpoints.Remove(GetSelected()), "DeleteBreakpoint", new KeyGesture(Key.Delete));
			menu.Opening += (s, e) => {
				int count = GetSelected().Length;
				goTo.IsEnabled = goToNewTab.IsEnabled = count == 1;
				disassembly.IsEnabled = Window.CanShowDisassembly(GetBoundBreakpoint());
				export.IsEnabled = settings.IsEnabled = toggle.IsEnabled = resetHitCount.IsEnabled = delete.IsEnabled = count != 0;
			};
			table.List.ContextMenu = menu;

			var toolBar = new StackPanel {
				Orientation = Orientation.Horizontal,
				Children = {
					Table.CreateButton("DeleteBreakpoint", "Delete the selected breakpoints", () => Services.Breakpoints.Remove(GetSelected())),
					Table.CreateButton("ClearBreakpointGroup", "Delete all breakpoints (Ctrl+Shift+F9)", () => Window.DeleteAllBreakpoints()),
					Table.CreateButton("EnableAllBreakpoints", "Enable all breakpoints", () => Window.EnableAllBreakpoints(true)),
					Table.CreateButton("DisableAllBreakpoints", "Disable all breakpoints", () => Window.EnableAllBreakpoints(false)),
					Table.CreateButton("Settings", "Settings", () => Window.EditBreakpointSettings(GetSelected())),
					Table.CreateButton("Save", "Export all breakpoints", () => Window.ExportBreakpoints(Services.Breakpoints.VisibleBreakpoints.ToArray())),
					Table.CreateButton("Import", "Import breakpoints", () => Window.ImportBreakpoints()),
				},
			};
			DockPanel.SetDock(toolBar, Dock.Top);
			return new DockPanel { Children = { toolBar, table } };
		}

		static string? GetConditionText(DbgCodeBreakpointCondition? condition) =>
			condition is null ? null : condition.Value.Kind == DbgCodeBreakpointConditionKind.IsTrue ? $"when '{condition.Value.Condition}' is true" : $"when '{condition.Value.Condition}' has changed";

		string GetHitCountText(DbgCodeBreakpoint breakpoint, DbgCodeBreakpointHitCount? hitCount) {
			string text;
			switch (hitCount?.Kind) {
			case null:
				text = "break always";
				break;
			case DbgCodeBreakpointHitCountKind.Equals:
				text = $"hit count = {hitCount.Value.Count}";
				break;
			case DbgCodeBreakpointHitCountKind.MultipleOf:
				text = $"hit count is a multiple of {hitCount.Value.Count}";
				break;
			default:
				text = $"hit count >= {hitCount.Value.Count}";
				break;
			}
			return Services.HitCounts.GetHitCount(breakpoint) is int count ? $"{text} (currently {count})" : text;
		}

		DbgCodeBreakpoint[] GetSelected() => table.GetSelectedItems<Row>().Select(a => a.Breakpoint).Where(a => !a.IsClosed).ToArray();

		DbgBoundCodeBreakpoint? GetBoundBreakpoint() => GetSelected() is { Length: 1 } breakpoints ? breakpoints[0].BoundBreakpoints.FirstOrDefault() : null;

		void ToggleEnabled() => Window.ToggleBreakpointsEnabled(GetSelected());

		void GoToSelected(bool newTab) {
			if (table.List.SelectedItem is Row row)
				GoTo(row, newTab);
		}

		void GoTo(Row row, bool newTab) {
			if (!row.Breakpoint.IsClosed && row.Breakpoint.Location is IDbgDotNetCodeLocation location)
				Window.GoToCodeLocation(location, newTab);
		}

		protected override void Refresh() {
			const DbgBreakpointLocationFormatterOptions options =
				DbgBreakpointLocationFormatterOptions.ParameterTypes | DbgBreakpointLocationFormatterOptions.DeclaringTypes |
				DbgBreakpointLocationFormatterOptions.Namespaces | DbgBreakpointLocationFormatterOptions.IntrinsicTypeKeywords;
			var rows = new List<Row>();
			foreach (var breakpoint in Services.Breakpoints.VisibleBreakpoints.OrderBy(a => a.Id)) {
				if (breakpoint.IsClosed)
					continue;
				var name = new DbgColoredTextWriter();
				var module = new DbgColoredTextWriter();
				using (var formatter = Services.LocationFormatters.GetFormatter(breakpoint.Location)) {
					formatter.WriteName(name, options);
					formatter.WriteModule(module);
				}
				rows.Add(new Row(breakpoint, name.Text, module.Text));
			}
			Rows = rows;
			table.SetItems(rows, a => a.Breakpoint);
		}
	}
}
