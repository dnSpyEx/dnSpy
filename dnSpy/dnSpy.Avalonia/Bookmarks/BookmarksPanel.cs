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
using dnSpy.Avalonia.Controls;
using dnSpy.Avalonia.Debugger;
using dnSpy.Avalonia.Dialogs;
using dnSpy.Contracts.Bookmarks;

namespace dnSpy.Avalonia.Bookmarks {
	sealed class BookmarksPanel : DebuggerPanel {
		public override DebuggerChange Changes => DebuggerChange.Bookmarks;

		internal sealed class Row {
			public Bookmark Bookmark { get; }
			public ColoredText Location { get; }
			public ColoredText Module { get; }
			public Row(Bookmark bookmark, ColoredText location, ColoredText module) {
				Bookmark = bookmark;
				Location = location;
				Module = module;
			}
		}

		readonly BookmarkServices bookmarkServices;
		Table table = null!;
		internal IReadOnlyList<Row> Rows { get; private set; } = Array.Empty<Row>();

		public BookmarksPanel(MainWindow window, DebuggerServices services, BookmarkServices bookmarkServices) : base(window, services, "Bookmarks") => this.bookmarkServices = bookmarkServices;

		protected override Control CreateContent() {
			table = new Table(new[] {
				new TableColumn(string.Empty, 50), new TableColumn("Name", 220), new TableColumn("Labels", 140), new TableColumn("Location", 520), new TableColumn("Module", 200),
			}, item => {
				var row = (Row)item;
				var bookmark = row.Bookmark;
				var settings = bookmark.Settings;
				var checkBox = new CheckBox { IsChecked = settings.IsEnabled, MinWidth = 0, MinHeight = 0, Padding = new Thickness(0), Focusable = false, VerticalAlignment = VerticalAlignment.Center };
				checkBox.IsCheckedChanged += (s, e) => {
					if (!bookmark.IsClosed)
						bookmark.IsEnabled = checkBox.IsChecked == true;
				};
				return new[] {
					new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { checkBox, Table.Image(settings.IsEnabled ? "Bookmark" : "BookmarkDisabled") } },
					Table.Text(settings.Name),
					Table.Text(settings.Labels is null ? null : string.Join(", ", settings.Labels)),
					Table.Text(row.Location),
					Table.Text(row.Module),
				};
			});
			table.ItemActivated += item => Window.GoToBookmark(((Row)item).Bookmark, newTab: false);
			table.List.KeyDown += (s, e) => {
				if (e.KeyModifiers != KeyModifiers.None)
					return;
				if (e.Key == Key.Delete)
					DeleteSelected();
				else if (e.Key == Key.Space)
					ToggleEnabled();
				else if (e.Key == Key.F2)
					Rename();
				else
					return;
				e.Handled = true;
			};

			var menu = new ContextMenu();
			var goTo = Table.AddMenuItem(menu.Items, "_Go to Location", () => GoToSelected(false), "GoToSourceCode", new KeyGesture(Key.Enter));
			var goToNewTab = Table.AddMenuItem(menu.Items, "Go to Location (New _Tab)", () => GoToSelected(true));
			menu.Items.Add(new Separator());
			var rename = Table.AddMenuItem(menu.Items, "_Rename...", Rename, "Edit", new KeyGesture(Key.F2));
			var labels = Table.AddMenuItem(menu.Items, "Edit _Labels...", EditLabels, "Label");
			var toggle = Table.AddMenuItem(menu.Items, "Toggle _Enabled", ToggleEnabled, null, new KeyGesture(Key.Space));
			menu.Items.Add(new Separator());
			var export = Table.AddMenuItem(menu.Items, "E_xport Selected...", () => Window.ExportBookmarks(GetSelected()), "Open");
			var delete = Table.AddMenuItem(menu.Items, "_Delete", DeleteSelected, "ClearBookmark", new KeyGesture(Key.Delete));
			menu.Opening += (s, e) => {
				int count = GetSelected().Length;
				goTo.IsEnabled = goToNewTab.IsEnabled = rename.IsEnabled = count == 1;
				labels.IsEnabled = toggle.IsEnabled = export.IsEnabled = delete.IsEnabled = count != 0;
			};
			table.List.ContextMenu = menu;

			var toolBar = new StackPanel {
				Orientation = Orientation.Horizontal,
				Children = {
					Table.CreateButton("Bookmark", "Add or remove a bookmark at the caret (Ctrl+K, Ctrl+K)", () => Window.ToggleBookmark()),
					Table.CreateButton("PreviousBookmark", "Previous bookmark (Ctrl+K, Ctrl+P)", () => Window.GoToNextBookmark(-1)),
					Table.CreateButton("NextBookmark", "Next bookmark (Ctrl+K, Ctrl+N)", () => Window.GoToNextBookmark(1)),
					Table.CreateButton("PreviousBookmarkInFolder", "Previous bookmark with the same labels", () => Window.GoToNextBookmark(-1, BookmarkFilter.SameLabels)),
					Table.CreateButton("NextBookmarkInFolder", "Next bookmark with the same labels", () => Window.GoToNextBookmark(1, BookmarkFilter.SameLabels)),
					Table.CreateButton("PreviousBookmarkInFile", "Previous bookmark in the same module", () => Window.GoToNextBookmark(-1, BookmarkFilter.SameModule)),
					Table.CreateButton("NextBookmarkInFile", "Next bookmark in the same module", () => Window.GoToNextBookmark(1, BookmarkFilter.SameModule)),
					Table.CreateButton("ClearBookmark", "Delete all bookmarks (Ctrl+K, Ctrl+L)", () => Window.DeleteAllBookmarks()),
					Table.CreateButton("Save", "Export all bookmarks", () => Window.ExportBookmarks(bookmarkServices.Bookmarks.Bookmarks)),
					Table.CreateButton("Import", "Import bookmarks", () => Window.ImportBookmarks()),
				},
			};
			DockPanel.SetDock(toolBar, Dock.Top);
			return new DockPanel { Children = { toolBar, table } };
		}

		Bookmark[] GetSelected() => table.GetSelectedItems<Row>().Select(a => a.Bookmark).Where(a => !a.IsClosed).ToArray();

		void GoToSelected(bool newTab) {
			if (GetSelected() is { Length: 1 } bookmarks)
				Window.GoToBookmark(bookmarks[0], newTab);
		}

		void DeleteSelected() {
			var bookmarks = GetSelected();
			if (bookmarks.Length != 0)
				bookmarkServices.Bookmarks.Remove(bookmarks);
		}

		void ToggleEnabled() {
			var bookmarks = GetSelected();
			bool enable = !bookmarks.All(a => a.IsEnabled);
			Modify(bookmarks, settings => {
				settings.IsEnabled = enable;
				return settings;
			});
		}

		void Modify(Bookmark[] bookmarks, Func<BookmarkSettings, BookmarkSettings> modify) =>
			bookmarkServices.Bookmarks.Modify(bookmarks.Where(a => !a.IsClosed).Select(a => new BookmarkAndSettings(a, modify(a.Settings))).ToArray());

		async void Rename() {
			if (GetSelected() is not { Length: 1 } bookmarks)
				return;
			var name = await InputBox.ShowAsync(Window, "Rename Bookmark", "Name", bookmarks[0].Name);
			if (name is not null && !bookmarks[0].IsClosed)
				bookmarks[0].Name = name;
		}

		async void EditLabels() {
			var bookmarks = GetSelected();
			if (bookmarks.Length == 0)
				return;
			var text = await InputBox.ShowAsync(Window, "Edit Labels", "Comma separated labels", string.Join(", ", bookmarks[0].Labels ?? new ReadOnlyCollection<string>(Array.Empty<string>())));
			if (text is null)
				return;
			var labels = new ReadOnlyCollection<string>(text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
			Modify(bookmarks, settings => {
				settings.Labels = labels;
				return settings;
			});
		}

		internal void Select(Bookmark bookmark) {
			if (table is not null && Rows.FirstOrDefault(a => a.Bookmark == bookmark) is Row row)
				table.List.SelectedItem = row;
		}

		protected override void Refresh() {
			const BookmarkLocationFormatterOptions options =
				BookmarkLocationFormatterOptions.ParameterTypes | BookmarkLocationFormatterOptions.DeclaringTypes |
				BookmarkLocationFormatterOptions.Namespaces | BookmarkLocationFormatterOptions.IntrinsicTypeKeywords;
			var rows = new List<Row>();
			foreach (var bookmark in bookmarkServices.Bookmarks.Bookmarks.OrderBy(a => a.Id)) {
				var location = new ColoredText();
				var module = new ColoredText();
				// The formatter is cached and owned by the location
				var formatter = bookmarkServices.Formatters.GetFormatter(bookmark.Location);
				formatter.WriteLocation(location, options);
				formatter.WriteModule(module);
				rows.Add(new Row(bookmark, location, module));
			}
			Rows = rows;
			table.SetItems(rows, a => a.Bookmark);
		}
	}
}
