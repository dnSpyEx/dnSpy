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
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using dnSpy.Avalonia.Dialogs;

namespace dnSpy.Avalonia.Hex {
	// A hex editor tab's content: a toolbar, the hex editor, its scroll bar and a status line
	sealed class HexEditorPanel : DockPanel {
		readonly TextBlock statusText;
		readonly TextBlock structureText;
		readonly DockPanel findBar;
		readonly ComboBox findKind;
		HexFileStructure? structure;
		bool isStructureLoaded;

		public HexEditor Editor { get; }
		public HexDocument Document { get; }
		public TextBox FindText { get; }

		// The PE and .NET structures of the file when it was opened or saved. Null if it's another kind of file.
		public HexFileStructure? Structure {
			get {
				if (!isStructureLoaded) {
					isStructureLoaded = true;
					structure = HexFileStructure.TryCreate(Document.Read(0, (int)Document.Length));
				}
				return structure;
			}
		}

		// The user wants to see the code of the bytes at the caret
		public event EventHandler? GoToCode;

		// Raised before the file is written (the arg is the filename) so the owner can stop reading it lazily,
		// and after the file was saved so the owner can reload the assembly
		public event EventHandler<string>? Saving;
		public event EventHandler<string>? Saved;

		public HexEditorPanel(HexDocument document) {
			Document = document;
			Editor = new HexEditor { Document = document };

			var saveButton = new Button { Content = "Save", Margin = new global::Avalonia.Thickness(2) };
			saveButton.Click += async (s, e) => await SaveAsync(saveAs: false);
			var saveAsButton = new Button { Content = "Save As...", Margin = new global::Avalonia.Thickness(2) };
			saveAsButton.Click += async (s, e) => await SaveAsync(saveAs: true);
			var goToButton = new Button { Content = "Go to Offset...", Margin = new global::Avalonia.Thickness(2) };
			goToButton.Click += async (s, e) => await GoToOffsetAsync();
			var undoButton = new Button { Content = "Undo", Margin = new global::Avalonia.Thickness(2) };
			undoButton.Click += (s, e) => { Editor.Undo(); Editor.Focus(); };
			var redoButton = new Button { Content = "Redo", Margin = new global::Avalonia.Thickness(2) };
			redoButton.Click += (s, e) => { Editor.Redo(); Editor.Focus(); };
			var toolbar = new StackPanel {
				Orientation = Orientation.Horizontal,
				Children = { saveButton, saveAsButton, goToButton, undoButton, redoButton, CreateButton("Find", ShowFind) },
			};
			SetDock(toolbar, Dock.Top);
			Children.Add(toolbar);

			FindText = new TextBox { PlaceholderText = "4D 5A ?? 00", MinHeight = 26 };
			findKind = new ComboBox { ItemsSource = new[] { "Hex", "UTF-8 text", "UTF-16 text" }, SelectedIndex = 0, MinWidth = 110, Margin = new global::Avalonia.Thickness(4, 0) };
			var findButtons = new StackPanel { Orientation = Orientation.Horizontal, Children = { findKind, CreateButton("Next", () => FindNext(forward: true)), CreateButton("Previous", () => FindNext(forward: false)), CreateButton("Close", HideFind) } };
			SetDock(findButtons, Dock.Right);
			findBar = new DockPanel { IsVisible = false, Margin = new global::Avalonia.Thickness(2), Children = { findButtons, FindText } };
			SetDock(findBar, Dock.Top);
			Children.Add(findBar);

			structureText = new TextBlock { Margin = new global::Avalonia.Thickness(4, 0, 4, 2), TextTrimming = global::Avalonia.Media.TextTrimming.CharacterEllipsis };
			SetDock(structureText, Dock.Bottom);
			Children.Add(structureText);
			statusText = new TextBlock { Margin = new global::Avalonia.Thickness(4, 2) };
			SetDock(statusText, Dock.Bottom);
			Children.Add(statusText);

			var scrollBar = new HexScrollBar(Editor);
			SetDock(scrollBar, Dock.Right);
			Children.Add(scrollBar);

			Children.Add(Editor);

			var menuItems = Editor.ContextMenu!.Items;
			menuItems.Add(new Separator());
			menuItems.Add(CreateMenuItem("_Go to Code", new KeyGesture(Key.F12), () => GoToCode?.Invoke(this, EventArgs.Empty)));
			menuItems.Add(CreateMenuItem("Follow _Reference", new KeyGesture(Key.F12, KeyModifiers.Control), () => FollowReference()));
			menuItems.Add(CreateMenuItem("Select S_tructure", null, SelectStructure));
			menuItems.Add(CreateMenuItem("Go to RVA...", null, () => _ = GoToAsync("RVA", text => TryParseOffset(text, out long rva) && rva >= 0 && rva <= uint.MaxValue ? Structure?.FromRva((uint)rva) : null)));
			menuItems.Add(CreateMenuItem("Go to Metadata Table Row...", null, () => _ = GoToAsync("Token", text => TryParseOffset(text, out long token) && token >= 0 && token <= uint.MaxValue ? Structure?.FromToken((uint)token) : null)));

			var writeBody = new MenuItem { Header = "_Write Method Body" };
			writeBody.Items.Add(CreateMenuItem("return _true;", null, () => WriteMethodBody(true)));
			writeBody.Items.Add(CreateMenuItem("return _false;", null, () => WriteMethodBody(false)));
			writeBody.Items.Add(CreateMenuItem("_Empty", null, () => WriteMethodBody(null)));
			menuItems.Add(writeBody);
			Editor.ContextMenu.Opening += (s, e) => {
				var canWrite = new[] { true, false, (bool?)null }.Select(a => Structure?.CreateMethodBody(Editor.CaretOffset, a) is not null).ToArray();
				for (int i = 0; i < canWrite.Length; i++)
					((MenuItem)writeBody.Items[i]!).IsEnabled = canWrite[i];
				writeBody.IsEnabled = canWrite.Contains(true);
			};

			Editor.CaretMoved += (s, e) => UpdateStatus();
			document.Changed += (s, e) => UpdateStatus();
			UpdateStatus();
		}

		static Button CreateButton(string text, Action execute) {
			var button = new Button { Content = text, Margin = new global::Avalonia.Thickness(2) };
			button.Click += (s, e) => execute();
			return button;
		}

		static MenuItem CreateMenuItem(string header, KeyGesture? gesture, Action execute) {
			var menuItem = new MenuItem { Header = header, InputGesture = gesture };
			menuItem.Click += (s, e) => execute();
			return menuItem;
		}

		public void ShowFind() {
			findBar.IsVisible = true;
			FindText.Focus();
			FindText.SelectAll();
		}

		void HideFind() {
			findBar.IsVisible = false;
			Editor.Focus();
		}

		// Finds the next or previous match and continues at the other end of the file
		public bool FindNext(bool forward) {
			if (HexSearch.TryParse(FindText.Text ?? string.Empty, (HexSearchKind)findKind.SelectedIndex) is not byte?[] pattern) {
				structureText.Text = "Enter hex bytes, eg. 4D 5A ?? 00";
				return false;
			}
			long caret = Editor.CaretOffset;
			var offset = forward ?
				HexSearch.Find(Document, pattern, caret + 1, Document.Length, true) ?? HexSearch.Find(Document, pattern, 0, caret + 1, true) :
				HexSearch.Find(Document, pattern, 0, caret, false) ?? HexSearch.Find(Document, pattern, caret, Document.Length, false);
			if (offset is null) {
				structureText.Text = "The bytes weren't found";
				return false;
			}
			Editor.Select(offset.Value, pattern.Length);
			return true;
		}

		internal bool FollowReference() {
			if (Structure?.FindStructure(Editor.CaretOffset)?.Target is not long target)
				return false;
			Editor.MoveCaret(target);
			return true;
		}

		// Overwrites the body of the method at the caret
		internal bool WriteMethodBody(bool? returnValue) {
			if (Structure?.CreateMethodBody(Editor.CaretOffset, returnValue) is not { } info)
				return false;
			Document.Write(info.offset, info.body);
			Editor.Select(info.offset, info.body.Length);
			return true;
		}

		void SelectStructure() {
			if (Structure?.FindStructure(Editor.CaretOffset) is HexStructure info)
				Editor.Select(info.Start, info.Length);
		}

		async Task GoToAsync(string name, Func<string, long?> getOffset) {
			if (TopLevel.GetTopLevel(this) is not Window window)
				return;
			var text = await InputBox.ShowAsync(window, $"Go to {name}", $"{name} (hex):", string.Empty);
			if (text is null)
				return;
			if (getOffset(text) is long offset)
				Editor.MoveCaret(offset);
			else
				await MessageBox.ShowAsync(window, $"Not found: {text}", $"Go to {name}");
			Editor.Focus();
		}

		public string Title => (Document.IsModified ? "*" : string.Empty) + Document.Name + " (hex)";
		public event EventHandler? TitleChanged;

		void UpdateStatus() {
			var text = $"Offset: 0x{Editor.CaretOffset:X8}   Length: 0x{Document.Length:X} ({Document.Length} bytes)";
			if (Editor.Selection is { } sel)
				text += $"   Selection: 0x{sel.start:X8}-0x{sel.end - 1:X8} (0x{sel.end - sel.start:X} bytes)";
			if (Document.Length > 0) {
				byte b = Document[Editor.CaretOffset];
				text += $"   Byte: 0x{b:X2} ({b})";
			}
			if (Structure?.ToRva(Editor.CaretOffset) is uint rva && Structure.FromRva(rva) == Editor.CaretOffset)
				text += $"   RVA: 0x{rva:X8}";
			statusText.Text = text;
			structureText.Text = Structure?.FindStructure(Editor.CaretOffset)?.Name ?? string.Empty;
			TitleChanged?.Invoke(this, EventArgs.Empty);
		}

		protected override void OnKeyDown(KeyEventArgs e) {
			base.OnKeyDown(e);
			if (e.Handled)
				return;
			if (e.Key == Key.S && e.KeyModifiers == KeyModifiers.Control) {
				_ = SaveAsync(saveAs: false);
				e.Handled = true;
			}
			else if (e.Key == Key.G && e.KeyModifiers == KeyModifiers.Control) {
				_ = GoToOffsetAsync();
				e.Handled = true;
			}
			else if (e.Key == Key.F && e.KeyModifiers == KeyModifiers.Control) {
				ShowFind();
				e.Handled = true;
			}
			else if (e.Key == Key.F3 && (e.KeyModifiers & ~KeyModifiers.Shift) == 0 || e.Key == Key.Enter && e.Source == FindText) {
				FindNext(forward: (e.KeyModifiers & KeyModifiers.Shift) == 0);
				e.Handled = true;
			}
			else if (e.Key == Key.Escape && findBar.IsVisible) {
				HideFind();
				e.Handled = true;
			}
			else if (e.Key == Key.F12 && e.KeyModifiers == KeyModifiers.Control) {
				FollowReference();
				e.Handled = true;
			}
			else if (e.Key == Key.F12 && e.KeyModifiers == KeyModifiers.None) {
				GoToCode?.Invoke(this, EventArgs.Empty);
				e.Handled = true;
			}
		}

		public async Task<bool> SaveAsync(bool saveAs) {
			if (TopLevel.GetTopLevel(this) is not Window window)
				return false;
			var filename = Document.Filename;
			if (saveAs || filename is null) {
				var file = await window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions {
					Title = "Save",
					SuggestedFileName = Document.Name,
				});
				filename = file?.TryGetLocalPath();
				if (filename is null)
					return false;
			}
			try {
				Saving?.Invoke(this, filename);
				Document.Save(filename);
			}
			catch (Exception ex) {
				await MessageBox.ShowAsync(window, $"Couldn't save '{filename}':\n\n{ex.Message}", "Save");
				return false;
			}
			isStructureLoaded = false;
			UpdateStatus();
			Saved?.Invoke(this, filename);
			return true;
		}

		async Task GoToOffsetAsync() {
			if (TopLevel.GetTopLevel(this) is not Window window)
				return;
			var text = await InputBox.ShowAsync(window, "Go to Offset", "Offset (hex, or decimal with a 0n prefix):", $"0x{Editor.CaretOffset:X}");
			if (text is null)
				return;
			if (TryParseOffset(text, out long offset) && offset >= 0 && offset < Document.Length)
				Editor.MoveCaret(offset);
			else
				await MessageBox.ShowAsync(window, $"Invalid offset: {text}", "Go to Offset");
			Editor.Focus();
		}

		internal static bool TryParseOffset(string text, out long offset) {
			text = text.Trim();
			if (text.StartsWith("0n", StringComparison.OrdinalIgnoreCase))
				return long.TryParse(text.Substring(2), NumberStyles.None, CultureInfo.InvariantCulture, out offset);
			if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
				text = text.Substring(2);
			return long.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out offset);
		}
	}
}
