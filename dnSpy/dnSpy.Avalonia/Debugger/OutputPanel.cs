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
using System.ComponentModel.Composition;
using System.IO;
using System.Text;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using dnSpy.Avalonia.Themes;
using dnSpy.Contracts.Debugger;
using dnSpy.Contracts.Debugger.Exceptions;
using dnSpy.Contracts.Text;
using dnSpy.Debugger.Breakpoints.Code;
using dnSpy.Debugger.Exceptions;
using dnSpy.Debugger.Properties;

namespace dnSpy.Avalonia.Debugger {
	// Writes debugger events, tracepoint messages and the program's output to the output panel
	[Export(typeof(IDbgManagerStartListener))]
	[Export(typeof(ITracepointMessageListener))]
	sealed class OutputLogger : IDbgManagerStartListener, ITracepointMessageListener {
		readonly DebuggerWindowContext windowContext;
		readonly Lazy<DbgExceptionFormatterService> exceptionFormatter;

		[ImportingConstructor]
		OutputLogger(DebuggerWindowContext windowContext, Lazy<DbgExceptionFormatterService> exceptionFormatter) {
			this.windowContext = windowContext;
			this.exceptionFormatter = exceptionFormatter;
		}

		void Write(TextColor color, string text) => Dispatcher.UIThread.Post(() => windowContext.Window?.DebuggerOutput.Write(color, text));
		void WriteLine(TextColor color, string text) => Write(color, text + Environment.NewLine);

		void ITracepointMessageListener.Message(string message) => WriteLine(TextColor.DebugLogTrace, message);

		void IDbgManagerStartListener.OnStart(DbgManager dbgManager) {
			dbgManager.IsDebuggingChanged += (s, e) => {
				if (dbgManager.IsDebugging)
					Dispatcher.UIThread.Post(() => windowContext.Window?.DebuggerOutput.Clear());
			};
			dbgManager.MessageProcessExited += (s, e) => WriteLine(TextColor.DebugLogExitProcess, string.Format(dnSpy_Debugger_Resources.DebugLogExitProcess, $"[0x{e.Process.Id:X}] {GetFilename(e.Process.Filename)}", e.ExitCode));
			dbgManager.MessageModuleLoaded += (s, e) => WriteLine(TextColor.DebugLogLoadModule, $"{GetPrefix(e.Module)}{string.Format(dnSpy_Debugger_Resources.DebugLogLoadModule, e.Module.Filename)}");
			dbgManager.MessageModuleUnloaded += (s, e) => WriteLine(TextColor.DebugLogUnloadModule, $"{GetPrefix(e.Module)}{string.Format(dnSpy_Debugger_Resources.DebugLogUnloadModule, e.Module.Filename)}");
			dbgManager.MessageThreadExited += (s, e) => WriteLine(TextColor.DebugLogExitThread, string.Format(dnSpy_Debugger_Resources.DebugLogExitThread, e.Thread.Id, e.ExitCode));
			dbgManager.MessageExceptionThrown += DbgManager_MessageExceptionThrown;
			dbgManager.MessageProgramMessage += (s, e) => Write(TextColor.DebugLogProgramOutput, e.Message);
			dbgManager.MessageAsyncProgramMessage += (s, e) => Write(TextColor.DebugLogProgramOutput, e.Message);
			dbgManager.DbgManagerMessage += (s, e) => {
				if (e.MessageKind == PredefinedDbgManagerMessageKinds.Output)
					WriteLine(TextColor.DebugLogExtensionMessage, e.Message);
				else if (e.MessageKind == PredefinedDbgManagerMessageKinds.StepFilter)
					WriteLine(TextColor.DebugLogStepFiltering, e.Message);
			};
		}

		static string GetFilename(string filename) => Path.GetFileName(filename) is string name && name.Length != 0 ? name : "???";
		static string GetPrefix(DbgModule module) => $"{GetFilename(module.Process.Filename)} ({module.Runtime.Name}: {module.AppDomain?.Name ?? "???"}): ";

		void DbgManager_MessageExceptionThrown(object? sender, DbgMessageExceptionThrownEventArgs e) {
			var ex = e.Exception;
			TextColor color;
			string format;
			if (ex.Id.Category == PredefinedExceptionCategories.MDA) {
				WriteLine(TextColor.DebugLogMDA, string.Format(dnSpy_Debugger_Resources.DebugLogMDA, exceptionFormatter.Value.ToString(ex.Id), ex.Process.Filename));
				if (ex.Message is not null)
					WriteLine(TextColor.DebugLogMDA, string.Format(dnSpy_Debugger_Resources.DebugLogAdditionalInformation, ex.Message));
				return;
			}
			if (ex.IsFirstChance) {
				color = TextColor.DebugLogExceptionHandled;
				format = dnSpy_Debugger_Resources.DebugLogExceptionHandled;
			}
			else if (ex.IsUnhandled) {
				color = TextColor.DebugLogExceptionUnhandled;
				format = dnSpy_Debugger_Resources.DebugLogExceptionUnhandled;
			}
			else
				return;
			WriteLine(color, string.Format(format, exceptionFormatter.Value.ToString(ex.Id), ex.Module is null ? "???" : GetFilename(ex.Module.Filename)));
			if (ex.Message is not null)
				WriteLine(color, string.Format(dnSpy_Debugger_Resources.DebugLogAdditionalInformation, ex.Message));
		}
	}

	sealed class OutputPanel : DebuggerPanel {
		// The oldest text is removed when it's this big
		const int MaxLength = 4 * 1024 * 1024;
		public override DebuggerChange Changes => DebuggerChange.None;

		readonly TextEditor editor;
		readonly Colorizer colorizer = new Colorizer();
		readonly List<(TextColor color, string text)> pending = new List<(TextColor color, string text)>();
		bool isFlushQueued;

		public OutputPanel(MainWindow window, DebuggerServices services) : base(window, services, "Output") {
			editor = new TextEditor {
				IsReadOnly = true,
				FontFamily = new FontFamily("Cascadia Mono, Consolas, Menlo, DejaVu Sans Mono, Liberation Mono, Noto Sans Mono, monospace"),
				FontSize = 12,
				Document = new TextDocument { UndoStack = { SizeLimit = 0 } },
			};
			editor.Options.AllowScrollBelowDocument = false;
			editor.Options.EnableHyperlinks = false;
			editor.Options.EnableEmailHyperlinks = false;
			editor.TextArea.TextView.LineTransformers.Add(colorizer);
			var menu = new ContextMenu();
			Table.AddMenuItem(menu.Items, "_Copy", () => editor.Copy(), "Copy", CopyGesture);
			Table.AddMenuItem(menu.Items, "Select _All", () => editor.SelectAll());
			menu.Items.Add(new Separator());
			Table.AddMenuItem(menu.Items, "Clear A_ll", Clear, "ClearWindowContent");
			editor.ContextMenu = menu;
		}

		protected override Control CreateContent() => editor;
		protected override void Refresh() { }

		internal string Text {
			get {
				Flush();
				return editor.Text;
			}
		}

		public void Clear() {
			pending.Clear();
			colorizer.Spans.Clear();
			editor.Document.Text = string.Empty;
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
			var document = editor.Document;
			bool scroll = editor.CaretOffset == document.TextLength;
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
				editor.CaretOffset = document.TextLength;
				editor.ScrollToEnd();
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
