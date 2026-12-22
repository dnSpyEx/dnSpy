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
using System.IO;
using System.Linq;
using System.Text;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using dnSpy.Avalonia.Debugger;
using dnSpy.Avalonia.Dialogs;

namespace dnSpy.Avalonia.Hex {
	enum HexCopyKind {
		CSharpArray,
		VisualBasicArray,
		Utf8String,
		UnicodeString,
		Offset,
	}

	// The context menu of the hex editors and the memory windows
	static class HexContextMenu {
		// More bytes than this aren't copied as text
		const int MaxCopyLength = 16 * 1024 * 1024;

		public static ContextMenu Create(HexEditor editor) {
			var menu = new ContextMenu();
			Table.AddMenuItem(menu.Items, "_Copy", () => _ = editor.CopyAsync(), "Copy", new KeyGesture(Key.C, KeyModifiers.Control));
			var copySpecial = new MenuItem { Header = "Copy _Special" };
			menu.Items.Add(copySpecial);
			foreach (var (header, kind) in new[] {
				("_C# Array", HexCopyKind.CSharpArray), ("_Visual Basic Array", HexCopyKind.VisualBasicArray), ("_UTF-8 String", HexCopyKind.Utf8String),
				("U_nicode String", HexCopyKind.UnicodeString), ("_Offset", HexCopyKind.Offset),
			})
				Table.AddMenuItem(copySpecial.Items, header, () => SetClipboard(editor, GetText(editor, kind)));
			Table.AddMenuItem(menu.Items, "_Paste", () => _ = editor.PasteAsync(), "Paste", new KeyGesture(Key.V, KeyModifiers.Control));
			var pasteSpecial = new MenuItem { Header = "Paste Sp_ecial" };
			menu.Items.Add(pasteSpecial);
			Table.AddMenuItem(pasteSpecial.Items, "_UTF-8", () => Paste(editor, Encoding.UTF8));
			Table.AddMenuItem(pasteSpecial.Items, "U_nicode", () => Paste(editor, Encoding.Unicode));
			menu.Items.Add(new Separator());
			Table.AddMenuItem(menu.Items, "_Fill Selection...", () => FillSelection(editor));
			var save = Table.AddMenuItem(menu.Items, "S_ave Selection...", () => SaveSelection(editor), "Save");
			menu.Items.Add(new Separator());
			Table.AddMenuItem(menu.Items, "Select A_ll", editor.SelectAll, null, new KeyGesture(Key.A, KeyModifiers.Control));
			menu.Opening += (s, e) => {
				foreach (var item in menu.Items.OfType<MenuItem>())
					item.IsEnabled = editor.Document is { Length: > 0 };
				save.IsEnabled &= editor.Selection is not null;
			};
			return menu;
		}

		static void SetClipboard(HexEditor editor, string text) {
			if (TopLevel.GetTopLevel(editor)?.Clipboard is IClipboard clipboard)
				_ = clipboard.SetTextAsync(text);
		}

		static async void Paste(HexEditor editor, Encoding encoding) {
			if (TopLevel.GetTopLevel(editor)?.Clipboard is IClipboard clipboard && await clipboard.TryGetTextAsync() is string text)
				editor.WriteAtCaret(encoding.GetBytes(text));
		}

		internal static string GetText(HexEditor editor, HexCopyKind kind) {
			var (start, end) = editor.Selection ?? (editor.CaretOffset, editor.CaretOffset + 1);
			if (kind == HexCopyKind.Offset)
				return $"0x{start:X}";
			var bytes = editor.Document!.Read(start, (int)Math.Min(end - start, MaxCopyLength));
			switch (kind) {
			case HexCopyKind.CSharpArray:
				return CreateArray(bytes, "new byte[] {", "0x", "}", string.Empty);
			case HexCopyKind.VisualBasicArray:
				return CreateArray(bytes, "New Byte() {", "&H", "}", string.Empty);
			case HexCopyKind.Utf8String:
				return Encoding.UTF8.GetString(bytes);
			default:
				return Encoding.Unicode.GetString(bytes);
			}
		}

		static string CreateArray(byte[] bytes, string prefix, string bytePrefix, string suffix, string indent) {
			var sb = new StringBuilder(prefix);
			for (int i = 0; i < bytes.Length; i++) {
				if (i % 16 == 0)
					sb.AppendLine().Append('\t');
				else
					sb.Append(' ');
				sb.Append(indent).Append(bytePrefix).Append(bytes[i].ToString("X2"));
				if (i + 1 < bytes.Length)
					sb.Append(',');
			}
			return sb.AppendLine().Append(suffix).ToString();
		}

		static async void FillSelection(HexEditor editor) {
			if (TopLevel.GetTopLevel(editor) is not Window window)
				return;
			var (start, end) = editor.Selection ?? (editor.CaretOffset, editor.CaretOffset + 1);
			if (end - start > MaxCopyLength) {
				await MessageBox.ShowAsync(window, "The selection is too big", "dnSpy");
				return;
			}
			var text = await InputBox.ShowAsync(window, "Fill Selection", "Bytes (hex), they're repeated:", "00");
			if (text is null)
				return;
			var pattern = HexSearch.TryParse(text, HexSearchKind.Hex);
			if (pattern is null || Array.Exists(pattern, a => a is null)) {
				await MessageBox.ShowAsync(window, $"Invalid bytes: {text}", "dnSpy");
				return;
			}
			var bytes = new byte[end - start];
			for (int i = 0; i < bytes.Length; i++)
				bytes[i] = pattern[i % pattern.Length]!.Value;
			editor.Document!.Write(start, bytes);
			editor.Focus();
		}

		static async void SaveSelection(HexEditor editor) {
			if (TopLevel.GetTopLevel(editor) is not Window window || editor.Selection is not { } selection || editor.Document is not HexBuffer buffer)
				return;
			var file = await window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { Title = "Save Selection", SuggestedFileName = "data.bin" });
			if (file?.TryGetLocalPath() is not string filename)
				return;
			try {
				using (var stream = File.Create(filename)) {
					for (long offset = selection.start; offset < selection.end;) {
						var data = buffer.Read(offset, (int)Math.Min(selection.end - offset, 0x100000));
						if (data.Length == 0)
							break;
						stream.Write(data);
						offset += data.Length;
					}
				}
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) {
				await MessageBox.ShowAsync(window, $"Couldn't save '{filename}':\n\n{ex.Message}", "dnSpy");
			}
		}
	}
}
