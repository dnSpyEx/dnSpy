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
using System.Text;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using dnSpy.Avalonia.Debugger;
using dnSpy.Avalonia.Themes;
using dnSpy.Contracts.Text;

namespace dnSpy.Avalonia.Controls {
	// Read-only colorized text that's only added to, eg. the output of a program
	sealed class OutputTextView : TextEditor {
		// The oldest text is removed when it's this big
		const int MaxLength = 4 * 1024 * 1024;
		readonly Colorizer colorizer = new Colorizer();
		readonly List<(TextColor color, string text)> pending = new List<(TextColor color, string text)>();
		bool isFlushQueued;

		protected override Type StyleKeyOverride => typeof(TextEditor);

		public OutputTextView() {
			IsReadOnly = true;
			FontFamily = new FontFamily("Cascadia Mono, Consolas, Menlo, DejaVu Sans Mono, Liberation Mono, Noto Sans Mono, monospace");
			FontSize = 12;
			Document = new TextDocument { UndoStack = { SizeLimit = 0 } };
			Options.AllowScrollBelowDocument = false;
			Options.EnableHyperlinks = false;
			Options.EnableEmailHyperlinks = false;
			TextArea.TextView.LineTransformers.Add(colorizer);
			var menu = new ContextMenu();
			Table.AddMenuItem(menu.Items, "_Copy", Copy, "Copy", new KeyGesture(Key.C, KeyModifiers.Control));
			Table.AddMenuItem(menu.Items, "Select _All", SelectAll);
			menu.Items.Add(new Separator());
			Table.AddMenuItem(menu.Items, "Clear A_ll", Clear, "ClearWindowContent");
			ContextMenu = menu;
		}

		// Includes the text that hasn't been shown yet
		public string AllText {
			get {
				Flush();
				return Text;
			}
		}

		public new void Clear() {
			pending.Clear();
			colorizer.Spans.Clear();
			Document.Text = string.Empty;
		}

		// Text is added in batches since a program can write a lot of text
		public void Write(TextColor color, string text) {
			pending.Add((color, text));
			if (!isFlushQueued) {
				isFlushQueued = true;
				Dispatcher.UIThread.Post(Flush, DispatcherPriority.Background);
			}
		}

		void Flush() {
			isFlushQueued = false;
			if (pending.Count == 0)
				return;
			var document = Document;
			bool scroll = CaretOffset == document.TextLength;
			var sb = new StringBuilder();
			foreach (var (color, text) in pending) {
				colorizer.Spans.Add((document.TextLength + sb.Length, text.Length, color));
				sb.Append(text);
			}
			pending.Clear();
			document.Insert(document.TextLength, sb.ToString());
			if (document.TextLength > MaxLength) {
				int length = document.GetLineByOffset(document.TextLength - MaxLength / 2).Offset;
				document.Remove(0, length);
				colorizer.Spans.RemoveAll(a => a.start < length);
				for (int i = 0; i < colorizer.Spans.Count; i++) {
					var span = colorizer.Spans[i];
					colorizer.Spans[i] = (span.start - length, span.length, span.color);
				}
			}
			if (scroll) {
				CaretOffset = document.TextLength;
				ScrollToEnd();
			}
		}

		sealed class Colorizer : DocumentColorizingTransformer {
			// Sorted by position
			public List<(int start, int length, TextColor color)> Spans { get; } = new List<(int start, int length, TextColor color)>();

			protected override void ColorizeLine(DocumentLine line) {
				int lo = 0, hi = Spans.Count - 1;
				while (lo <= hi) {
					int mid = (lo + hi) / 2;
					if (Spans[mid].start + Spans[mid].length <= line.Offset)
						lo = mid + 1;
					else
						hi = mid - 1;
				}
				for (int i = lo; i < Spans.Count && Spans[i].start < line.EndOffset; i++) {
					var span = Spans[i];
					int start = Math.Max(span.start, line.Offset);
					int end = Math.Min(span.start + span.length, line.EndOffset);
					if (start < end && TextColorTheme.Current.Get(span.color).Foreground is IBrush brush)
						ChangeLinePart(start, end, element => element.TextRunProperties.SetForegroundBrush(brush));
				}
			}
		}
	}
}
