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
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using dnSpy.Avalonia.AsmEditor;
using dnSpy.Avalonia.Debugger;
using dnSpy.Avalonia.UI;
using dnSpy.Contracts.Documents;
using dnSpy.Contracts.Utilities;

namespace dnSpy.Avalonia.Dialogs {
	// Picks, creates and deletes assembly lists
	sealed class AssemblyListsDialog : DialogWindow {
		public ListBox ListBox { get; } = new ListBox();
		public TextBox NewName { get; } = new TextBox { PlaceholderText = "Name of the new list" };
		public Button AddButton { get; } = new Button { Content = "_New" };
		public string? SelectedName => ListBox.SelectedItem as string;

		public AssemblyListsDialog(AssemblyLists lists) {
			Title = "Open List";
			Width = 420;
			Height = 400;
			void Refresh(string selected) {
				ListBox.ItemsSource = lists.Lists.Keys.ToArray();
				ListBox.SelectedItem = selected;
			}
			Refresh(lists.CurrentName);
			ListBox.DoubleTapped += (s, e) => {
				if (SelectedName is not null)
					CloseDialog(true);
			};
			AddButton.Click += (s, e) => {
				var name = NewName.Text?.Trim();
				if (string.IsNullOrEmpty(name))
					return;
				if (!lists.Lists.ContainsKey(name))
					lists.Lists.Add(name, new List<DsDocumentInfo>());
				NewName.Text = string.Empty;
				Refresh(lists.Lists.Keys.First(a => StringComparer.CurrentCultureIgnoreCase.Equals(a, name)));
			};
			var deleteButton = new Button { Content = "_Delete" };
			deleteButton.Click += (s, e) => {
				if (SelectedName is string name && name != lists.CurrentName) {
					lists.Lists.Remove(name);
					Refresh(lists.CurrentName);
				}
			};
			// The current list can't be deleted
			ListBox.SelectionChanged += (s, e) => deleteButton.IsEnabled = SelectedName is string name && name != lists.CurrentName;
			deleteButton.IsEnabled = false;

			var editButtons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { AddButton, deleteButton } };
			DockPanel.SetDock(editButtons, Dock.Right);
			var newPanel = new DockPanel { HorizontalSpacing = 6, Children = { editButtons, NewName } };
			var bottom = new StackPanel { Spacing = 8, Margin = new Thickness(0, 8, 0, 0), Children = { newPanel, DialogControls.CreateButtons(this, "Open", () => SelectedName is not null) } };
			DockPanel.SetDock(bottom, Dock.Bottom);
			Content = new DockPanel { Margin = new Thickness(12), Children = { bottom, ListBox } };
		}
	}

	// Opens assemblies of the installed .NET runtimes. The WPF app's Open from GAC only has .NET Framework assemblies.
	sealed class RuntimeAssembliesDialog : DialogWindow {
		sealed class Item {
			public string Filename { get; }
			readonly string text;
			public Item(string filename, string version) {
				Filename = filename;
				text = $"{Path.GetFileNameWithoutExtension(filename)}   {Path.GetFileName(Path.GetDirectoryName(filename))}   {version}";
			}
			public override string ToString() => text;
		}

		public TextBox SearchText { get; } = new TextBox { PlaceholderText = "Search" };
		public ListBox ListBox { get; } = new ListBox { SelectionMode = SelectionMode.Multiple };
		public string[] SelectedFilenames => ListBox.SelectedItems!.OfType<Item>().Select(a => a.Filename).ToArray();

		public RuntimeAssembliesDialog() {
			Title = "Open .NET Assembly";
			Width = 620;
			Height = 560;
			var items = GetDirectories().SelectMany(GetFiles).OrderBy(a => a.ToString(), StringComparer.OrdinalIgnoreCase).ToArray();
			ListBox.ItemsSource = items;
			SearchText.TextChanged += (s, e) => {
				var words = (SearchText.Text ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
				ListBox.ItemsSource = items.Where(a => words.All(b => a.ToString().Contains(b, StringComparison.OrdinalIgnoreCase))).ToArray();
			};
			ListBox.DoubleTapped += (s, e) => {
				if (SelectedFilenames.Length != 0)
					CloseDialog(true);
			};
			DockPanel.SetDock(SearchText, Dock.Top);
			var buttons = DialogControls.CreateButtons(this, "Open", () => SelectedFilenames.Length != 0);
			buttons.Margin = new Thickness(0, 8, 0, 0);
			DockPanel.SetDock(buttons, Dock.Bottom);
			Content = new DockPanel { Margin = new Thickness(12), VerticalSpacing = 6, Children = { SearchText, buttons, ListBox } };
			Opened += (s, e) => SearchText.Focus();
		}

		// shared/<framework name>/<version>
		static IEnumerable<string> GetDirectories() {
			var roots = new List<string>();
			void Add(string? dir) {
				if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
					roots.Add(Path.GetFullPath(dir));
			}
			if (Path.GetDirectoryName(typeof(object).Assembly.Location) is string runtimeDir && runtimeDir.Length != 0)
				Add(Path.Combine(runtimeDir, "..", ".."));
			Add(Environment.GetEnvironmentVariable("DOTNET_ROOT") is string root && root.Length != 0 ? Path.Combine(root, "shared") : null);
			Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".dotnet", "shared"));
			if (OperatingSystem.IsWindows())
				Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet", "shared"));
			else {
				Add("/usr/share/dotnet/shared");
				Add("/usr/lib/dotnet/shared");
				Add("/usr/lib64/dotnet/shared");
				Add("/usr/local/share/dotnet/shared");
			}
			foreach (var dir in roots.Distinct()) {
				foreach (var framework in GetSubDirectories(dir)) {
					foreach (var version in GetSubDirectories(framework))
						yield return version;
				}
			}
		}

		static string[] GetSubDirectories(string dir) {
			try {
				return Directory.GetDirectories(dir);
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) {
				return Array.Empty<string>();
			}
		}

		static IEnumerable<Item> GetFiles(string dir) {
			string[] files;
			try {
				files = Directory.GetFiles(dir, "*.dll");
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) {
				yield break;
			}
			var framework = Path.GetFileName(Path.GetDirectoryName(dir));
			foreach (var file in files) {
				// Native Windows files, the API set forwarders
				if (!Path.GetFileName(file).StartsWith("api-ms-win-", StringComparison.OrdinalIgnoreCase))
					yield return new Item(file, framework ?? string.Empty);
			}
		}
	}
}
