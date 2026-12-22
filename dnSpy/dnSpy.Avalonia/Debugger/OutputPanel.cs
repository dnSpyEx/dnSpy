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
using System.ComponentModel.Composition;
using System.IO;
using Avalonia.Controls;
using Avalonia.Threading;
using dnSpy.Avalonia.Controls;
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
		public override DebuggerChange Changes => DebuggerChange.None;

		readonly OutputTextView view = new OutputTextView();

		public OutputPanel(MainWindow window, DebuggerServices services) : base(window, services, "Output") { }

		protected override Control CreateContent() => view;
		protected override void Refresh() { }

		internal string Text => view.AllText;
		public void Clear() => view.Clear();
		public void Write(TextColor color, string text) => view.Write(color, text);
	}
}
