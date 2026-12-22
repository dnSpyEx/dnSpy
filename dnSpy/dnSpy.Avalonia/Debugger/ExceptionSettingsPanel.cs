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
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using dnSpy.Avalonia.AsmEditor;
using dnSpy.Avalonia.Dialogs;
using dnSpy.Contracts.Debugger.Exceptions;

namespace dnSpy.Avalonia.Debugger {
	// Selects the exceptions that pause the program when they're thrown
	sealed class ExceptionSettingsPanel : DebuggerPanel {
		public override DebuggerChange Changes => DebuggerChange.Exceptions;

		sealed class Row {
			public DbgExceptionSettingsInfo Info { get; }
			public Row(DbgExceptionSettingsInfo info) => Info = info;
		}

		Table table = null!;
		TextBox filter = null!;
		CheckBox onlyEnabled = null!;
		ComboBox category = null!;

		public ExceptionSettingsPanel(MainWindow window, DebuggerServices services) : base(window, services, "Exception Settings") { }

		protected override Control CreateContent() {
			table = new Table(new[] { new TableColumn("Break When Thrown", 480), new TableColumn("Category", 260), new TableColumn("Conditions", 400) }, item => {
				var info = ((Row)item).Info;
				var checkBox = new CheckBox { IsChecked = (info.Settings.Flags & DbgExceptionDefinitionFlags.StopFirstChance) != 0, MinWidth = 0, MinHeight = 0, Padding = new Thickness(0), Focusable = false, VerticalAlignment = VerticalAlignment.Center };
				checkBox.IsCheckedChanged += (s, e) => SetBreakWhenThrown(new[] { info.Definition.Id }, checkBox.IsChecked == true);
				return new[] {
					new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 0), Children = { checkBox, Table.Text(GetName(info.Definition)) } },
					Table.Text(GetCategoryName(info.Definition.Id.Category)),
					Table.Text(string.Join("; ", info.Settings.Conditions.Select(ConditionToString))),
				};
			});
			table.List.KeyDown += (s, e) => {
				if (e.KeyModifiers != KeyModifiers.None)
					return;
				if (e.Key == Key.Space)
					Toggle();
				else if (e.Key == Key.Delete)
					Remove();
				else
					return;
				e.Handled = true;
			};
			var menu = new ContextMenu();
			var toggle = Table.AddMenuItem(menu.Items, "_Toggle Break When Thrown", Toggle, gesture: new KeyGesture(Key.Space));
			var conditions = Table.AddMenuItem(menu.Items, "Edit _Conditions...", EditConditions, "Edit");
			menu.Items.Add(new Separator());
			Table.AddMenuItem(menu.Items, "_Add Exception...", Add, "Add");
			var remove = Table.AddMenuItem(menu.Items, "_Remove", Remove, "Remove", new KeyGesture(Key.Delete));
			menu.Items.Add(new Separator());
			Table.AddMenuItem(menu.Items, "Restore _Default Settings", RestoreDefaults, "UndoCheckBoxList");
			menu.Opening += (s, e) => {
				var rows = table.GetSelectedItems<Row>();
				toggle.IsEnabled = conditions.IsEnabled = rows.Length != 0;
				remove.IsEnabled = rows.Any(CanRemove);
			};
			table.List.ContextMenu = menu;

			filter = new TextBox { PlaceholderText = "Filter", FontSize = 12, MinHeight = 24, Width = 300, Padding = new Thickness(4, 2) };
			filter.TextChanged += (s, e) => Refresh();
			onlyEnabled = new CheckBox { Content = "Only enabled", FontSize = 12, MinHeight = 0, Focusable = false };
			onlyEnabled.IsCheckedChanged += (s, e) => Refresh();
			category = new ComboBox { FontSize = 12, MinHeight = 24, Padding = new Thickness(4, 2), ItemsSource = new[] { "All categories" }.Concat(Services.ExceptionSettings.CategoryDefinitions.Select(a => a.DisplayName)).ToArray(), SelectedIndex = 0 };
			category.SelectionChanged += (s, e) => Refresh();
			var toolBar = new StackPanel {
				Orientation = Orientation.Horizontal,
				Spacing = 6,
				Children = {
					filter, category, onlyEnabled,
					Table.CreateButton("Add", "Add an exception", Add),
					Table.CreateButton("UndoCheckBoxList", "Restore the default settings", RestoreDefaults),
				},
			};
			DockPanel.SetDock(toolBar, Dock.Top);
			return new DockPanel { Children = { toolBar, table } };
		}

		static string GetName(in DbgExceptionDefinition definition) {
			var id = definition.Id;
			var name = id.IsDefaultId ? "<All exceptions not in this list>" : id.HasCode ? "0x" + id.Code.ToString("X8") : id.Name ?? "???";
			return string.IsNullOrEmpty(definition.Description) ? name : $"{name} ({definition.Description})";
		}

		string GetCategoryName(string name) => Services.ExceptionSettings.TryGetCategoryDefinition(name, out var definition) ? definition.DisplayName : name;

		static string ConditionToString(DbgExceptionConditionSettings condition) =>
			(condition.ConditionType == DbgExceptionConditionType.ModuleNameEquals ? "module == " : "module != ") + condition.Condition;

		bool CanRemove(Row row) => !row.Info.Definition.Id.IsDefaultId;

		void SetBreakWhenThrown(DbgExceptionId[] ids, bool value) => Services.ExceptionSettings.Modify(ids.Select(a => {
			var settings = Services.ExceptionSettings.GetSettings(a);
			var flags = value ? settings.Flags | DbgExceptionDefinitionFlags.StopFirstChance : settings.Flags & ~DbgExceptionDefinitionFlags.StopFirstChance;
			return new DbgExceptionIdAndSettings(a, new DbgExceptionSettings(flags, settings.Conditions));
		}).ToArray());

		void Toggle() {
			var rows = table.GetSelectedItems<Row>();
			if (rows.Length != 0)
				SetBreakWhenThrown(rows.Select(a => a.Info.Definition.Id).ToArray(), !rows.All(a => (a.Info.Settings.Flags & DbgExceptionDefinitionFlags.StopFirstChance) != 0));
		}

		void Remove() {
			var ids = table.GetSelectedItems<Row>().Where(CanRemove).Select(a => a.Info.Definition.Id).ToArray();
			if (ids.Length != 0)
				Services.ExceptionSettings.Remove(ids);
		}

		async void RestoreDefaults() {
			if (await MessageBox.ShowAsync(Window, "Restore the default exception settings?", "dnSpy", MessageBoxButtons.YesNo) == MessageBoxResult.Yes)
				Services.ExceptionSettings.Reset();
		}

		async void Add() {
			var categories = Services.ExceptionSettings.CategoryDefinitions;
			var definition = category.SelectedIndex > 0 ? categories[category.SelectedIndex - 1] : categories.First(a => a.Name == PredefinedExceptionCategories.DotNet);
			bool isCode = (definition.Flags & DbgExceptionCategoryDefinitionFlags.Code) != 0;
			var text = (await InputBox.ShowAsync(Window, "Add Exception", $"{definition.DisplayName}: {(isCode ? "exception code" : "full name of the exception, eg. System.ArgumentException")}", string.Empty))?.Trim();
			if (string.IsNullOrEmpty(text))
				return;
			DbgExceptionId id;
			if (isCode) {
				var digits = text.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? text.Substring(2) : null;
				if (!(digits is null ? uint.TryParse(text, out uint code) : uint.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))) {
					await MessageBox.ShowAsync(Window, $"'{text}' isn't an exception code", "Add Exception");
					return;
				}
				id = new DbgExceptionId(definition.Name, code);
			}
			else
				id = new DbgExceptionId(definition.Name, text);
			const DbgExceptionDefinitionFlags flags = DbgExceptionDefinitionFlags.StopFirstChance | DbgExceptionDefinitionFlags.StopSecondChance;
			if (Services.ExceptionSettings.TryGetDefinition(id, out _))
				SetBreakWhenThrown(new[] { id }, true);
			else
				Services.ExceptionSettings.Add(new DbgExceptionSettingsInfo(new DbgExceptionDefinition(id, flags), new DbgExceptionSettings(flags)));
		}

		void EditConditions() {
			var rows = table.GetSelectedItems<Row>();
			if (rows.Length == 0)
				return;
			var dialog = new ExceptionConditionsDialog(string.Join(Environment.NewLine, rows[0].Info.Settings.Conditions.Select(ConditionToString)));
			if (!dialog.ShowModal(Window))
				return;
			Services.ExceptionSettings.Modify(rows.Select(a => new DbgExceptionIdAndSettings(a.Info.Definition.Id, new DbgExceptionSettings(Services.ExceptionSettings.GetSettings(a.Info.Definition.Id).Flags, new ReadOnlyCollection<DbgExceptionConditionSettings>(dialog.Conditions)))).ToArray());
		}

		protected override void Refresh() {
			var text = filter.Text?.Trim() ?? string.Empty;
			var categoryName = category.SelectedIndex > 0 ? Services.ExceptionSettings.CategoryDefinitions[category.SelectedIndex - 1].Name : null;
			var rows = Services.ExceptionSettings.Exceptions
				.Where(a => categoryName is null || a.Definition.Id.Category == categoryName)
				.Where(a => onlyEnabled.IsChecked != true || (a.Settings.Flags & DbgExceptionDefinitionFlags.StopFirstChance) != 0)
				.Where(a => text.Length == 0 || GetName(a.Definition).Contains(text, StringComparison.OrdinalIgnoreCase))
				.OrderBy(a => a.Definition.Id.Category == PredefinedExceptionCategories.DotNet ? 0 : 1)
				.ThenBy(a => a.Definition.Id.Category, StringComparer.Ordinal)
				.ThenBy(a => a.Definition.Id.IsDefaultId ? 0 : 1)
				.ThenBy(a => a.Definition.Id.HasCode ? ((uint)a.Definition.Id.Code).ToString("X8") : a.Definition.Id.Name, StringComparer.OrdinalIgnoreCase)
				.Select(a => new Row(a)).ToArray();
			table.SetItems(rows, a => (object)a.Info.Definition.Id);
		}
	}

	sealed class ExceptionConditionsDialog : DialogWindow {
		public List<DbgExceptionConditionSettings> Conditions { get; } = new List<DbgExceptionConditionSettings>();

		public ExceptionConditionsDialog(string text) {
			Title = "Edit Conditions";
			Width = 480;
			Height = 280;
			var textBox = new TextBox { Text = text, AcceptsReturn = true };
			var error = new TextBlock { Foreground = global::Avalonia.Media.Brushes.Red };
			var buttons = DialogControls.CreateButtons(this, "OK", () => {
				Conditions.Clear();
				foreach (var line in (textBox.Text ?? string.Empty).Split('\n').Select(a => a.Trim()).Where(a => a.Length != 0)) {
					int index = line.IndexOf("==", StringComparison.Ordinal);
					var type = DbgExceptionConditionType.ModuleNameEquals;
					if (index < 0) {
						index = line.IndexOf("!=", StringComparison.Ordinal);
						type = DbgExceptionConditionType.ModuleNameNotEquals;
					}
					if (index < 0 || line.Substring(0, index).Trim() != "module" || line.Substring(index + 2).Trim() is not { Length: > 0 } name) {
						error.Text = $"Invalid condition: {line}";
						return false;
					}
					Conditions.Add(new DbgExceptionConditionSettings(type, name));
				}
				return true;
			});
			var help = new TextBlock { Text = "One condition per line, wildcards are supported:\nmodule == *mymodule.dll\nmodule != mscorlib.dll", Margin = new Thickness(0, 0, 0, 6) };
			var bottom = new StackPanel { Spacing = 6, Margin = new Thickness(0, 6, 0, 0), Children = { error, buttons } };
			DockPanel.SetDock(help, Dock.Top);
			DockPanel.SetDock(bottom, Dock.Bottom);
			Content = new DockPanel { Margin = new Thickness(12), Children = { help, bottom, textBox } };
			Opened += (s, e) => textBox.Focus();
		}
	}
}
