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
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using dnSpy.Avalonia.AsmEditor;
using dnSpy.Avalonia.Debugger;
using dnSpy.Avalonia.UI;
using dnSpy.BamlDecompiler;
using dnSpy.Contracts.Decompiler;

namespace dnSpy.Avalonia.Dialogs {
	// View > Options. The debugger has its own dialog.
	sealed class OptionsDialog : DialogWindow {
		// Each page returns an error or null if its values are valid
		readonly List<Func<string?>> validators = new List<Func<string?>>();
		readonly List<Action> savers = new List<Action>();

		public TabControl Pages { get; } = new TabControl { Padding = new Thickness(0) };

		public OptionsDialog(AppSettings settings, IEnumerable<IDecompiler> decompilers, BamlSettings bamlSettings) {
			Title = "Options";
			Width = 640;
			Height = 620;

			AddPage("General", CreateGeneralPage(settings));
			// Several languages share the same settings (eg. C# and Visual Basic), only the changed options are written
			foreach (var group in decompilers.Where(a => a.Settings.Options.Any()).GroupBy(a => a.GenericNameUI))
				AddPage(group.Key, CreateDecompilerPage(group.First().Settings));
			AddPage("BAML", CreateBamlPage(bamlSettings));

			var error = new TextBlock { Foreground = Brushes.Red, TextWrapping = TextWrapping.Wrap };
			var buttons = DialogControls.CreateButtons(this, "OK", () => {
				foreach (var validator in validators) {
					if (validator() is string message) {
						error.Text = message;
						return false;
					}
				}
				foreach (var saver in savers)
					saver();
				return true;
			});
			var bottom = new StackPanel { Spacing = 6, Margin = new Thickness(0, 8, 0, 0), Children = { error, buttons } };
			DockPanel.SetDock(bottom, Dock.Bottom);
			Content = new DockPanel { Margin = new Thickness(12), Children = { bottom, Pages } };
		}

		void AddPage(string header, Control content) =>
			Pages.Items.Add(new TabItem { Header = header, FontSize = 16, Content = new ScrollViewer { Content = content, Margin = new Thickness(0, 8, 0, 0) } });

		CheckBox CreateCheckBox(string text, bool value, Action<bool> set) {
			var checkBox = new CheckBox { Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }, IsChecked = value, MinHeight = 26 };
			savers.Add(() => {
				if (checkBox.IsChecked == true != value)
					set(checkBox.IsChecked == true);
			});
			return checkBox;
		}

		Control CreateGeneralPage(AppSettings settings) {
			var form = DialogControls.CreateForm();
			var themes = new[] { "System", "Dark", "Light" };
			var theme = new ComboBox { ItemsSource = themes, SelectedIndex = Math.Max(0, Array.IndexOf(themes, settings.Theme)), MinWidth = 180 };
			var defaultFont = "(default)";
			var fonts = new[] { defaultFont }.Concat(FontManager.Current.SystemFonts.Select(a => a.Name).Distinct().OrderBy(a => a, StringComparer.CurrentCultureIgnoreCase)).ToList();
			if (settings.FontFamily.Length != 0 && !fonts.Contains(settings.FontFamily))
				fonts.Add(settings.FontFamily);
			var font = new ComboBox { ItemsSource = fonts, SelectedItem = settings.FontFamily.Length == 0 ? defaultFont : settings.FontFamily, MinWidth = 180 };
			var fontSize = new TextBox { Text = settings.FontSize.ToString(CultureInfo.CurrentCulture), Width = 80, HorizontalAlignment = HorizontalAlignment.Left };
			DialogControls.AddRow(form, "Theme", theme);
			DialogControls.AddRow(form, "Code font", font);
			DialogControls.AddRow(form, "Code font size", fontSize);
			double newFontSize = settings.FontSize;
			validators.Add(() => double.TryParse(fontSize.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out newFontSize) && newFontSize >= AppSettings.MinFontSize && newFontSize <= AppSettings.MaxFontSize ?
				null : $"The font size must be a number from {AppSettings.MinFontSize} to {AppSettings.MaxFontSize}");
			savers.Add(() => {
				settings.Theme = themes[Math.Max(0, theme.SelectedIndex)];
				settings.FontFamily = font.SelectedItem is string name && name != defaultFont ? name : string.Empty;
				settings.FontSize = newFontSize;
			});
			return new StackPanel {
				Children = {
					form,
					CreateCheckBox("Word wrap", settings.WordWrap, a => settings.WordWrap = a),
					CreateCheckBox("Show line numbers", settings.ShowLineNumbers, a => settings.ShowLineNumbers = a),
					CreateCheckBox("Highlight current line", settings.HighlightCurrentLine, a => settings.HighlightCurrentLine = a),
					CreateCheckBox("Show tokens in the tree view", settings.ShowTokens, a => settings.ShowTokens = a),
					CreateCheckBox("Restore tabs at startup", settings.RestoreTabs, a => settings.RestoreTabs = a),
				},
			};
		}

		Control CreateDecompilerPage(DecompilerSettingsBase settings) {
			var checkBoxes = new StackPanel();
			var form = DialogControls.CreateForm();
			foreach (var option in settings.Options.OrderBy(a => a.Description, StringComparer.CurrentCultureIgnoreCase)) {
				var text = option.Description ?? option.Name;
				if (text is null)
					continue;
				switch (option.Value) {
				case bool value:
					checkBoxes.Children.Add(CreateCheckBox(text, value, a => option.Value = a));
					break;
				case int value: {
					var textBox = new TextBox { Text = value.ToString(CultureInfo.InvariantCulture) };
					int newValue = value;
					validators.Add(() => int.TryParse(textBox.Text, NumberStyles.None, CultureInfo.InvariantCulture, out newValue) ? null : $"Not a valid number: {textBox.Text}");
					savers.Add(() => {
						if (newValue != value)
							option.Value = newValue;
					});
					DialogControls.AddRow(form, text, textBox);
					break;
				}
				case string value: {
					bool isMemberOrder = option.Guid == DecompilerOptionConstants.MemberOrder_GUID;
					var textBox = new TextBox { Text = value };
					if (isMemberOrder) {
						ToolTip.SetTip(textBox, "t = nested types, f = fields, e = events, p = properties, m = methods");
						validators.Add(() => string.Concat((textBox.Text ?? string.Empty).OrderBy(a => a)) == "efmpt" ? null : "The member order must have each of the letters t, f, e, p and m once");
					}
					savers.Add(() => {
						if (textBox.Text != value)
							option.Value = textBox.Text ?? string.Empty;
					});
					DialogControls.AddRow(form, text, textBox);
					break;
				}
				}
			}
			return new StackPanel { Children = { form, checkBoxes } };
		}

		Control CreateBamlPage(BamlSettings settings) => new StackPanel {
			Children = {
				CreateCheckBox("Disassemble BAML", settings.DisassembleBaml, a => settings.DisassembleBaml = a),
				CreateCheckBox("Indent with tabs", settings.UseTabs, a => settings.UseTabs = a),
				CreateCheckBox("Put each attribute on a new line", settings.NewLineOnAttributes, a => settings.NewLineOnAttributes = a),
			},
		};
	}
}
