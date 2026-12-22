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
using Avalonia.Media;
using dnSpy.Avalonia.AsmEditor;
using dnSpy.Contracts.Debugger.Breakpoints.Modules;

namespace dnSpy.Avalonia.Debugger {
	// Breakpoints that are hit when a module is loaded or unloaded
	sealed class ModuleBreakpointsPanel : DebuggerPanel {
		public override DebuggerChange Changes => DebuggerChange.ModuleBreakpoints;

		// The rows are recreated when the breakpoints are modified
		internal sealed class Row {
			public DbgModuleBreakpoint Breakpoint { get; }
			public Row(DbgModuleBreakpoint breakpoint) => Breakpoint = breakpoint;
		}

		Table table = null!;
		internal IReadOnlyList<Row> Rows { get; private set; } = Array.Empty<Row>();

		public ModuleBreakpointsPanel(MainWindow window, DebuggerServices services) : base(window, services, "Module Breakpoints") { }

		protected override Control CreateContent() {
			table = new Table(new[] {
				new TableColumn(string.Empty, 30), new TableColumn("Module Name", 300), new TableColumn("Break On", 110), new TableColumn("Dynamic", 80), new TableColumn("In Memory", 80),
				new TableColumn("Order", 60), new TableColumn("Process", 180), new TableColumn("AppDomain", 180),
			}, item => {
				var breakpoint = ((Row)item).Breakpoint;
				var settings = breakpoint.Settings;
				var checkBox = new CheckBox { IsChecked = settings.IsEnabled, MinWidth = 0, MinHeight = 0, Padding = new Thickness(0), Focusable = false, VerticalAlignment = VerticalAlignment.Center };
				checkBox.IsCheckedChanged += (s, e) => {
					if (!breakpoint.IsClosed)
						breakpoint.IsEnabled = checkBox.IsChecked == true;
				};
				return new[] {
					checkBox,
					Table.Text(string.IsNullOrEmpty(settings.ModuleName) ? "*" : settings.ModuleName),
					Table.Text(settings.IsLoaded is null ? "Load or unload" : settings.IsLoaded.Value ? "Load" : "Unload"),
					Table.Text(ToString(settings.IsDynamic)),
					Table.Text(ToString(settings.IsInMemory)),
					Table.Text(settings.Order?.ToString()),
					Table.Text(settings.ProcessName),
					Table.Text(settings.AppDomainName),
				};
			});
			table.ItemActivated += item => Edit(((Row)item).Breakpoint);
			table.List.KeyDown += (s, e) => {
				if (e.KeyModifiers != KeyModifiers.None)
					return;
				if (e.Key == Key.Delete)
					DeleteSelected();
				else if (e.Key == Key.Space)
					ToggleEnabled();
				else if (e.Key == Key.Insert)
					Add();
				else
					return;
				e.Handled = true;
			};

			var menu = new ContextMenu();
			Table.AddMenuItem(menu.Items, "_Add...", Add, "ModulePublic", new KeyGesture(Key.Insert));
			var edit = Table.AddMenuItem(menu.Items, "_Settings...", () => Edit(GetSelected().FirstOrDefault()), "Settings", new KeyGesture(Key.Enter));
			var toggle = Table.AddMenuItem(menu.Items, "Toggle _Enabled", ToggleEnabled, "ToggleAllBreakpoints", new KeyGesture(Key.Space));
			menu.Items.Add(new Separator());
			var delete = Table.AddMenuItem(menu.Items, "_Delete", DeleteSelected, "DeleteBreakpoint", new KeyGesture(Key.Delete));
			menu.Opening += (s, e) => {
				int count = GetSelected().Length;
				edit.IsEnabled = count == 1;
				toggle.IsEnabled = delete.IsEnabled = count != 0;
			};
			table.List.ContextMenu = menu;

			var toolBar = new StackPanel {
				Orientation = Orientation.Horizontal,
				Children = {
					Table.CreateButton("ModulePublic", "Add a module breakpoint (Insert)", Add),
					Table.CreateButton("DeleteBreakpoint", "Delete the selected module breakpoints", DeleteSelected),
					Table.CreateButton("ClearBreakpointGroup", "Delete all module breakpoints", () => Services.ModuleBreakpoints.Clear()),
					Table.CreateButton("Settings", "Settings", () => Edit(GetSelected().FirstOrDefault())),
				},
			};
			DockPanel.SetDock(toolBar, Dock.Top);
			return new DockPanel { Children = { toolBar, table } };
		}

		static string? ToString(bool? value) => value is null ? null : value.Value ? "Yes" : "No";

		DbgModuleBreakpoint[] GetSelected() => table.GetSelectedItems<Row>().Select(a => a.Breakpoint).Where(a => !a.IsClosed).ToArray();

		void DeleteSelected() {
			var breakpoints = GetSelected();
			if (breakpoints.Length != 0)
				Services.ModuleBreakpoints.Remove(breakpoints);
		}

		void ToggleEnabled() {
			var breakpoints = GetSelected();
			bool enable = !breakpoints.All(a => a.IsEnabled);
			Services.ModuleBreakpoints.Modify(breakpoints.Select(a => {
				var settings = a.Settings;
				settings.IsEnabled = enable;
				return new DbgModuleBreakpointAndSettings(a, settings);
			}).ToArray());
		}

		internal void Add() {
			var dialog = new ModuleBreakpointDialog(new DbgModuleBreakpointSettings { IsEnabled = true, IsLoaded = true });
			if (dialog.ShowModal(Window))
				Services.ModuleBreakpoints.Add(dialog.Settings);
		}

		void Edit(DbgModuleBreakpoint? breakpoint) {
			if (breakpoint is null || breakpoint.IsClosed)
				return;
			var dialog = new ModuleBreakpointDialog(breakpoint.Settings);
			if (dialog.ShowModal(Window) && !breakpoint.IsClosed)
				Services.ModuleBreakpoints.Modify(breakpoint, dialog.Settings);
		}

		protected override void Refresh() {
			Rows = Services.ModuleBreakpoints.Breakpoints.Where(a => !a.IsClosed).OrderBy(a => a.Id).Select(a => new Row(a)).ToArray();
			table.SetItems(Rows.ToArray(), a => a.Breakpoint);
		}
	}

	sealed class ModuleBreakpointDialog : DialogWindow {
		public DbgModuleBreakpointSettings Settings { get; private set; }

		public ModuleBreakpointDialog(DbgModuleBreakpointSettings settings) {
			Settings = settings;
			Title = "Module Breakpoint";
			Width = 520;
			SizeToContent = SizeToContent.Height;

			// null, true, false
			static ComboBox CreateComboBox(bool? value, string anyText, string trueText, string falseText) =>
				new ComboBox { ItemsSource = new[] { anyText, trueText, falseText }, SelectedIndex = value is null ? 0 : value.Value ? 1 : 2 };
			static bool? GetValue(ComboBox comboBox) => comboBox.SelectedIndex <= 0 ? null : comboBox.SelectedIndex == 1;
			static string? GetText(TextBox textBox) => string.IsNullOrWhiteSpace(textBox.Text) ? null : textBox.Text.Trim();

			var enabled = new CheckBox { Content = "_Enabled", IsChecked = settings.IsEnabled };
			var moduleName = new TextBox { Text = settings.ModuleName, PlaceholderText = "Wildcards: * and ?, eg. System.*" };
			var isLoaded = CreateComboBox(settings.IsLoaded, "Load or unload", "Load", "Unload");
			var isDynamic = CreateComboBox(settings.IsDynamic, "Any", "Yes", "No");
			var isInMemory = CreateComboBox(settings.IsInMemory, "Any", "Yes", "No");
			var order = new TextBox { Text = settings.Order?.ToString(), PlaceholderText = "Any" };
			var processName = new TextBox { Text = settings.ProcessName, PlaceholderText = "Any" };
			var appDomainName = new TextBox { Text = settings.AppDomainName, PlaceholderText = "Any" };
			var grid = DialogControls.CreateForm();
			DialogControls.AddRow(grid, "Module name", moduleName);
			DialogControls.AddRow(grid, "Break on", isLoaded);
			DialogControls.AddRow(grid, "Dynamic", isDynamic);
			DialogControls.AddRow(grid, "In memory", isInMemory);
			DialogControls.AddRow(grid, "Load order", order);
			DialogControls.AddRow(grid, "Process name", processName);
			DialogControls.AddRow(grid, "AppDomain name", appDomainName);
			var error = new TextBlock { Foreground = Brushes.Red };
			Content = new StackPanel {
				Margin = new Thickness(12),
				Spacing = 4,
				Children = {
					enabled, grid, error,
					DialogControls.CreateButtons(this, "OK", () => {
						int? orderValue = null;
						if (GetText(order) is string orderText) {
							if (!int.TryParse(orderText, out int value)) {
								error.Text = "The load order must be a number";
								return false;
							}
							orderValue = value;
						}
						Settings = new DbgModuleBreakpointSettings {
							IsEnabled = enabled.IsChecked == true,
							ModuleName = GetText(moduleName),
							IsLoaded = GetValue(isLoaded),
							IsDynamic = GetValue(isDynamic),
							IsInMemory = GetValue(isInMemory),
							Order = orderValue,
							ProcessName = GetText(processName),
							AppDomainName = GetText(appDomainName),
						};
						return true;
					}),
				},
			};
		}
	}
}
