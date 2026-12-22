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
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using dnlib.DotNet;
using dnSpy.Avalonia.AsmEditor;
using dnSpy.Avalonia.Debugger;
using dnSpy.Contracts.Debugger;
using dnSpy.Contracts.Debugger.Breakpoints.Code;
using dnSpy.Contracts.Debugger.DotNet.Code;
using dnSpy.Contracts.Debugger.Exceptions;
using dnSpy.Contracts.Debugger.StartDebugging;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace dnSpy.Avalonia.SmokeTest {
	// The debugger UI. It debugs this assembly, see Debuggee.
	sealed partial class Program {
		DebuggerServices Debugger => window.DebuggerServices;
		static string DebuggeeFilename => typeof(Program).Assembly.Location;
		static string DotNetHost => Path.Combine(Path.GetFullPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", "..")), OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet");

		StartDebuggingInfo CreateStartInfo(string arguments) => new StartDebuggingInfo {
			Kind = DebugEngineKind.DotNet,
			Filename = DebuggeeFilename,
			Arguments = arguments,
			WorkingDirectory = Path.GetDirectoryName(DebuggeeFilename)!,
			Host = DotNetHost,
			ConnectionTimeout = 30,
		};

		bool IsPaused => Debugger.DbgManager.IsDebugging && Debugger.DbgManager.IsRunning == false && Debugger.CallStack.Frames.Frames.Count != 0;
		string CurrentStatement => code.Markers.FirstOrDefault(a => a.ImageName == "CurrentInstructionPointer") is CodeMarker marker ? code.Text.Substring(marker.Span.Start, marker.Span.Length) : string.Empty;
		VariableRow? FindLocal(string name) => window.LocalsPanel.Rows.FirstOrDefault(a => a.Name.ToString() == name);

		// Runs the action and waits until it's paused at the statement
		bool RunUntil(Action action, string statement) {
			action();
			// It's running or it has paused again
			bool ok = WaitFor(() => IsPaused && CurrentStatement.Contains(statement, StringComparison.Ordinal));
			if (!ok)
				PrintDebuggerState();
			Settle();
			return ok;
		}

		void PrintDebuggerState() {
			Console.WriteLine($"  debugging: {Debugger.DbgManager.IsDebugging}, running: {Debugger.DbgManager.IsRunning}, statement: '{CurrentStatement}', status: {window.DebuggerStatusText}");
			foreach (var frame in Debugger.CallStack.Frames.Frames.Take(5))
				Console.WriteLine($"  frame: {frame.Module?.Name} {frame.FunctionToken:X8} {frame.FunctionOffset:X4} {frame.Location}");
			foreach (var line in window.DebuggerOutput.Text.Split('\n').TakeLast(10))
				Console.WriteLine("  output: " + line);
		}

		bool SelectDebuggeeMethod(string name) {
			var module = window.Host.DocumentService.GetDocuments().FirstOrDefault(a => a.Filename == DebuggeeFilename)?.ModuleDef;
			var method = module?.Find(typeof(Debuggee).FullName, false)?.FindMethod(name);
			return Check($"{name} is decompiled", method is not null && window.SelectReference(method) && WaitFor(() => window.CurrentNode?.Reference == method && code.Text.Contains(" " + name + "(")));
		}

		void TestDebugger() {
			window.OpenFiles(new[] { DebuggeeFilename }, select: true);
			if (!SelectDebuggeeMethod(nameof(Debuggee.Calculate)))
				return;
			try {
				Debugger.Settings.UseHexadecimal = false;
				TestBookmarks();
				TestModuleBreakpoints();
				if (!SelectDebuggeeMethod(nameof(Debuggee.Calculate)))
					return;
				TestBreakpoints();
				TestDebugSession();
				TestAttach();
				TestMono();
			}
			finally {
				Debugger.Breakpoints.Clear();
				Debugger.ModuleBreakpoints.Clear();
				window.BookmarkServices.Bookmarks.Clear();
				if (Debugger.DbgManager.IsDebugging) {
					Debugger.DbgManager.TerminateAll();
					WaitFor(() => !Debugger.DbgManager.IsDebugging);
				}
			}
		}

		void TestBreakpoints() {
			const string statement = "Add(";
			int offset = code.Text.IndexOf(statement, StringComparison.Ordinal);
			// Clicking it would follow the reference
			code.CaretOffset = offset + 1;
			code.Focus();
			PressKey(Key.F9, RawInputModifiers.None, PhysicalKey.F9);
			Check("F9 adds a breakpoint", WaitFor(() => Debugger.Breakpoints.Breakpoints.Length == 1 && code.Markers.Length == 1));
			var breakpoint = Debugger.Breakpoints.Breakpoints.FirstOrDefault();
			if (breakpoint is null)
				return;
			Check("the breakpoint is at the statement", code.Text.Substring(code.Markers[0].Span.Start, code.Markers[0].Span.Length).Contains(statement));

			window.ShowDebuggerPanel(window.BreakpointsPanel);
			Check("the breakpoint is in the Breakpoints window", WaitFor(() => window.BreakpointsPanel.Rows.Count == 1 && window.BreakpointsPanel.Rows[0].Name.ToString().Contains("Debuggee.Calculate")));
			Screenshot("60-breakpoint");

			PressKey(Key.F9, RawInputModifiers.Control, PhysicalKey.F9);
			Check("Ctrl+F9 disables it", WaitFor(() => !breakpoint.IsEnabled && code.Markers.Length == 1));
			PressKey(Key.F9, RawInputModifiers.None, PhysicalKey.F9);
			Check("F9 enables a disabled breakpoint", WaitFor(() => breakpoint.IsEnabled));
			PressKey(Key.F9, RawInputModifiers.None, PhysicalKey.F9);
			Check("F9 deletes an enabled breakpoint", WaitFor(() => Debugger.Breakpoints.Breakpoints.Length == 0 && code.Markers.Length == 0));

			// The margin to the left of the code
			var textView = code.TextArea.TextView;
			var line = textView.GetVisualLine(code.Document.GetLineByOffset(offset).LineNumber);
			if (Check("the breakpoint's line is visible", line is not null)) {
				var point = new Point(5, line!.VisualTop + line.Height / 2 - textView.ScrollOffset.Y);
				Click(code.GlyphMargin, point);
				Check("clicking the margin adds a breakpoint", WaitFor(() => Debugger.Breakpoints.Breakpoints.Length == 1 && code.Markers.Length == 1));
				Click(code.GlyphMargin, point);
				Check("clicking the margin again deletes it", WaitFor(() => Debugger.Breakpoints.Breakpoints.Length == 0 && code.Markers.Length == 0));
			}

			window.ToggleBreakpoint(code, offset);
			WaitFor(() => code.Markers.Length == 1);
			var breakpoints = window.GetBreakpoints(code, offset);
			RunDialog(() => window.EditBreakpointSettings(breakpoints), dialog => {
				Screenshot(dialog, "61-breakpoint-settings");
				foreach (var checkBox in dialog.GetVisualDescendants().OfType<CheckBox>().ToArray()) {
					if (checkBox.Content is string s && s.Contains("expression"))
						checkBox.IsChecked = true;
				}
				Settle();
				dialog.GetVisualDescendants().OfType<TextBox>().First(a => a.PlaceholderText == "x == 5" && a.IsEffectivelyVisible).Text = "sum == 6";
				ClickOK(dialog);
			});
			Check("the breakpoint has a condition", WaitFor(() => Debugger.Breakpoints.Breakpoints.FirstOrDefault()?.Condition?.Condition == "sum == 6"));
			Debugger.BreakpointsPersistence.Save();
			var saved = Debugger.BreakpointsPersistence.Load();
			Check("the breakpoint is saved in the settings", saved.Length == 1 && saved[0].Settings.Condition?.Condition == "sum == 6" && saved[0].Location.Equals(Debugger.Breakpoints.Breakpoints[0].Location));

			var filename = Path.GetTempFileName();
			try {
				Debugger.BreakpointsPersistence.Export(filename, Debugger.Breakpoints.Breakpoints);
				Debugger.Breakpoints.Clear();
				WaitFor(() => Debugger.Breakpoints.Breakpoints.Length == 0);
				Check("exported breakpoints can be imported", window.ImportBreakpoints(filename) &&
					WaitFor(() => Debugger.Breakpoints.Breakpoints.FirstOrDefault()?.Condition?.Condition == "sum == 6" && code.Markers.Length == 1));
				File.WriteAllText(filename, "not XML");
				bool ok = window.ImportBreakpoints(filename);
				Check("importing an invalid file shows an error", !ok && WaitFor(() => window.OwnedWindows.Count == 1) && Debugger.Breakpoints.Breakpoints.Length == 1);
				foreach (var messageBox in window.OwnedWindows.ToArray())
					messageBox.Close();
				Settle();
			}
			finally {
				File.Delete(filename);
			}
		}

		void TestBookmarks() {
			var bookmarks = window.BookmarkServices.Bookmarks;
			void PressCtrlK(Key key, PhysicalKey physicalKey) {
				code.Focus();
				PressKey(Key.K, RawInputModifiers.Control, PhysicalKey.K);
				PressKey(key, RawInputModifiers.Control, physicalKey);
			}
			bool IsAtStatement(string text) => code.Text.Substring(code.CaretOffset).StartsWith(text, StringComparison.Ordinal);

			code.CaretOffset = code.Text.IndexOf("numbers.Add(", StringComparison.Ordinal) + 1;
			PressCtrlK(Key.K, PhysicalKey.K);
			Check("Ctrl+K, Ctrl+K adds a bookmark", WaitFor(() => bookmarks.Bookmarks.Length == 1 && code.Markers.Length == 1 && code.Markers[0].ImageName == "Bookmark"));
			PressCtrlK(Key.K, PhysicalKey.K);
			Check("Ctrl+K, Ctrl+K deletes the bookmark", WaitFor(() => bookmarks.Bookmarks.Length == 0 && code.Markers.Length == 0));
			PressCtrlK(Key.K, PhysicalKey.K);
			WaitFor(() => bookmarks.Bookmarks.Length == 1);
			// The definition, it's not in the method body
			code.CaretOffset = code.Text.IndexOf(" Calculate(", StringComparison.Ordinal) + 1;
			window.ToggleBookmark();
			Check("a definition can have a bookmark", WaitFor(() => bookmarks.Bookmarks.Length == 2 && code.Markers.Length == 2));
			window.ShowDebuggerPanel(window.BookmarksPanel);
			Check("the bookmarks are shown", WaitFor(() => window.BookmarksPanel.Rows.Count == 2 && window.BookmarksPanel.Rows.All(a => a.Location.ToString().Contains("Debuggee.Calculate") && a.Module.ToString().Contains("SmokeTest"))));
			Screenshot("59-bookmarks");

			SelectDebuggeeMethod(nameof(Debuggee.Add));
			PressCtrlK(Key.N, PhysicalKey.N);
			Check("Ctrl+K, Ctrl+N goes to the next bookmark", WaitFor(() => IsAtStatement("numbers.Add(")));
			PressCtrlK(Key.P, PhysicalKey.P);
			Check("Ctrl+K, Ctrl+P goes to the previous bookmark", WaitFor(() => IsAtStatement("Calculate(")));

			bookmarks.Bookmarks[0].Name = "New name";
			Check("a bookmark can be renamed", WaitFor(() => bookmarks.Bookmarks[0].Name == "New name" && window.BookmarksPanel.Rows.Any(a => a.Bookmark.Name == "New name")));
			var filename = Path.GetTempFileName();
			try {
				window.BookmarkServices.Export(filename, bookmarks.Bookmarks);
				bookmarks.Clear();
				WaitFor(() => bookmarks.Bookmarks.Length == 0);
				window.BookmarkServices.Import(filename);
				Check("exported bookmarks can be imported", WaitFor(() => bookmarks.Bookmarks.Length == 2 && bookmarks.Bookmarks.Any(a => a.Name == "New name") && code.Markers.Length == 2));
			}
			finally {
				File.Delete(filename);
			}
			bookmarks.Clear();
			Check("all bookmarks are deleted", WaitFor(() => bookmarks.Bookmarks.Length == 0 && code.Markers.Length == 0));
		}

		void TestModuleBreakpoints() {
			window.ShowDebuggerPanel(window.ModuleBreakpointsPanel);
			RunDialog(() => window.ModuleBreakpointsPanel.Add(), dialog => {
				dialog.GetVisualDescendants().OfType<TextBox>().First(a => a.PlaceholderText?.StartsWith("Wildcards") == true).Text = "System.Linq*";
				Settle();
				Screenshot(dialog, "57-module-breakpoint");
				ClickOK(dialog);
			});
			Check("a module breakpoint can be added", WaitFor(() => window.ModuleBreakpointsPanel.Rows.Count == 1 && window.ModuleBreakpointsPanel.Rows[0].Breakpoint.ModuleName == "System.Linq*"));
			window.StartDebugging(CreateStartInfo("-debuggee"));
			Check("it breaks when the module is loaded", WaitFor(() => Debugger.DbgManager.IsDebugging && Debugger.DbgManager.IsRunning == false &&
				Debugger.DbgManager.CurrentRuntime.Break?.BreakInfos.Any(a => a.Data is DbgMessageModuleLoadedEventArgs e && e.Module.Name.StartsWith("System.Linq", StringComparison.Ordinal)) == true));
			Settle();
			Screenshot("58-module-breakpoints");
			Debugger.ModuleBreakpoints.Clear();
			Debugger.DbgManager.TerminateAll();
			Check("the program can be terminated", WaitFor(() => !Debugger.DbgManager.IsDebugging));
			Check("the module breakpoint is deleted", WaitFor(() => window.ModuleBreakpointsPanel.Rows.Count == 0));
		}

		void TestObjectIds() {
			window.ShowDebuggerPanel(window.LocalsPanel);
			WaitFor(() => FindLocal("person") is not null);
			window.LocalsPanel.MakeObjectIds(new[] { FindLocal("person")! });
			Check("an object id can be created", WaitFor(() => FindLocal("$1") is not null && FindLocal("person")?.Value.ToString().EndsWith(" {$1}", StringComparison.Ordinal) == true));
			Check("the value isn't shown as changed", FindLocal("person")?.ValueChanged == false);
			window.ShowDebuggerPanel(window.WatchPanels[1]);
			window.WatchPanels[1].Add("$1.Name");
			Check("an object id can be used in the second Watch window", WaitFor(() => window.WatchPanels[1].Rows.Count == 1 && window.WatchPanels[1].Rows[0].Value.ToString() == "\"dnSpy\""));
			Check("the Watch windows have their own expressions", window.WatchPanels[0].Expressions.Count == 2);
			window.ShowDebuggerPanel(window.LocalsPanel);
			WaitFor(() => FindLocal("$1") is not null);
			Settle();
			Screenshot("641-object-id");
			window.LocalsPanel.DeleteObjectIds(new[] { FindLocal("person")! });
			Check("the object id can be deleted", WaitFor(() => FindLocal("$1") is null && FindLocal("person")?.Value.ToString().Contains("$1") == false));
		}

		void TestMemory() {
			var person = FindLocal("person")!;
			if (!person.IsExpanded)
				window.LocalsPanel.ToggleExpanded(person);
			window.LocalsPanel.ShowInMemoryWindow(FindLocal("Name"));
			var panel = window.MemoryPanels[0];
			var editor = panel.Editor;
			bool ok = panel.IsActive && editor.Selection is { } selection && selection.end - selection.start == 10 && editor.GetSelectedText() == "64006E00530070007900";
			Settle();
			Screenshot("642-memory");
			if (!Check("a string is shown in the memory window", ok))
				return;
			long address = editor.Selection!.Value.start;
			panel.Buffer!.Write(address, new[] { (byte)'D' });
			window.ShowDebuggerPanel(window.LocalsPanel);
			Check("the memory can be changed", WaitFor(() => FindLocal("Name")?.Value.ToString() == "\"DnSpy\""));
			window.ShowDebuggerPanel(panel);
			Check("a memory change can be undone and redone", panel.Buffer!.Undo() == address && panel.Buffer[address] == (byte)'d' && panel.Buffer.Redo() == address && panel.Buffer[address] == (byte)'D');
			editor.Undo();
			Check("unreadable memory is known", panel.Buffer.IsReadable(address) && !panel.Buffer.IsReadable(0));
			panel.GoToAddress("0");
			Settle();
			Screenshot("6421-unreadable-memory");
			Check("an address can be entered", panel.GoToAddress($"0x{address + 2:X}") && editor.CaretOffset == address + 2 && panel.Buffer[address + 2] == (byte)'n');
			Check("an invalid address is ignored", !panel.GoToAddress("xyz") && editor.CaretOffset == address + 2);
			window.ShowDebuggerPanel(window.LocalsPanel);
			Check("the undone string is shown", WaitFor(() => FindLocal("Name")?.Value.ToString() == "\"dnSpy\""));
		}

		void TestDisassembly() {
			code.Focus();
			PressKey(Key.D, RawInputModifiers.Control | RawInputModifiers.Alt, PhysicalKey.D);
			if (!Check("Ctrl+Alt+D shows the disassembly", WaitFor(() => window.DisassemblyTabs.Count == 1)))
				return;
			var viewer = window.DisassemblyTabs[0].Viewer;
			Check("the method is disassembled", viewer.Text.Contains("Calculate") && viewer.Text.Contains("ret") && viewer.Text.Contains("call"));
			Settle();
			Screenshot("643-disassembly");
			var settings = Debugger.DisassemblySettings;
			var oldDisassembler = settings.X86Disassembler;
			var oldText = viewer.Text;
			settings.X86Disassembler = dnSpy.Contracts.Disassembly.Viewer.X86Disassembler.Gas;
			Check("the text is updated when the options are changed", WaitFor(() => viewer.Text != oldText && viewer.Text.Contains("%r")));
			settings.X86Disassembler = oldDisassembler;
			WaitFor(() => viewer.Text == oldText);
			PressKey(Key.W, RawInputModifiers.Control, PhysicalKey.W);
			Check("Ctrl+W closes the disassembly", WaitFor(() => window.DisassemblyTabs.Count == 0) && window.DocumentTabs.Count == 1);
			code.CaretOffset = code.Text.IndexOf("Add(", StringComparison.Ordinal) + 1;
			window.ShowDisassemblyAtCaret();
			Check("the method at the caret can be disassembled", WaitFor(() => window.DisassemblyTabs.Count == 1 && window.DisassemblyTabs[0].Viewer.Text.Contains("Calculate")));
			foreach (var tab in window.DisassemblyTabs.ToArray())
				window.CloseDisassemblyTab(tab);
		}

		void TestDebugSession() {
			// F5 shows the dialog
			code.Focus();
			StartDebuggingInfo? shownInfo = null;
			bool shown = RunDialog(() => {
				PressKey(Key.F5, RawInputModifiers.None, PhysicalKey.F5);
				WaitFor(() => shownInfo is not null);
			}, dialog => {
				shownInfo = (dialog as StartDebuggingDialog)?.Info;
				Screenshot(dialog, "62-start-debugging");
			});
			Check("F5 shows the start debugging dialog", shown && shownInfo is not null);
			Check("the dialog has the selected file and .NET is selected", shownInfo?.Filename == DebuggeeFilename && shownInfo.Kind == DebugEngineKind.DotNet && shownInfo.UseHost);

			window.ShowDebuggerPanel(window.LocalsPanel);
			bool ok = RunUntil(() => window.StartDebugging(CreateStartInfo("-debuggee")), "Add(");
			if (!Check("the program breaks at the conditional breakpoint", ok))
				return;
			Check("the status bar shows the breakpoint", window.DebuggerStatusText?.Contains("#") == true);
			Check("the locals are shown", WaitFor(() => FindLocal("sum")?.Value.ToString() == "6" && FindLocal("person") is not null));
			Screenshot("63-paused");

			var person = FindLocal("person");
			if (Check("an object can be expanded", person?.CanExpand == true)) {
				window.LocalsPanel.ToggleExpanded(person!);
				Check("its members are shown", FindLocal("Age")?.Value.ToString() == "40" && FindLocal("Name")?.Value.ToString() == "\"dnSpy\"");
			}
			if (FindLocal("Age") is VariableRow age) {
				Check("a property can be changed", window.LocalsPanel.Assign(age, "50") is null);
				Check("the new value is shown and the object is still expanded", WaitFor(() => FindLocal("Age")?.Value.ToString() == "50" && FindLocal("Age")!.ValueChanged));
			}
			if (FindLocal("sum") is VariableRow sum)
				Check("an invalid value returns an error", window.LocalsPanel.Assign(sum, "invalid name") is not null);
			WaitFor(() => FindLocal("sum")?.Value.ToString() == "6");

			window.AddWatch("person.Name + sum");
			window.AddWatch("numbers.Count * 2");
			Check("watch expressions are evaluated", WaitFor(() => window.WatchPanel.Rows.Count == 2 && window.WatchPanel.Rows[0].Value.ToString() == "\"dnSpy6\"" && window.WatchPanel.Rows[1].Value.ToString() == "6"));
			foreach (var row in window.WatchPanel.Rows)
				Console.WriteLine($"  {row.Name} = {row.Value} ({row.Type})");
			Screenshot("64-watch");
			TestObjectIds();
			TestMemory();
			TestDisassembly();

			window.ShowDebuggerPanel(window.CallStackPanel);
			Check("the call stack is shown", WaitFor(() => window.CallStackPanel.Rows.Count >= 2 && window.CallStackPanel.Rows[0].Text.ToString().Contains("Calculate") && window.CallStackPanel.Rows[1].Text.ToString().Contains("Run")));
			if (window.CallStackPanel.Rows.Count >= 2) {
				window.CallStackPanel.Activate(window.CallStackPanel.Rows[1], newTab: false);
				Check("activating a frame shows its code", WaitFor(() => code.Markers.Any(a => a.ImageName == "CallReturnInstructionPointer") && code.Text.Contains(" Run(")));
				Screenshot("65-callstack");
				Check("Show Next Statement goes back", window.ShowNextStatement() && WaitFor(() => CurrentStatement.Contains("Add(")));
			}

			window.ShowDebuggerPanel(window.LocalsPanel);
			code.Focus();
			Check("F11 steps into the method", RunUntil(() => PressKey(Key.F11, RawInputModifiers.None, PhysicalKey.F11), "a + b") || CurrentStatement.Length != 0 && code.Text.Contains(" Add("));
			Check("a memory change can't be undone after the process has been running", window.MemoryPanels[0].Buffer!.Redo() is null);
			Check("the callee's parameters are shown", WaitFor(() => FindLocal("a")?.Value.ToString() == "6" && FindLocal("b")?.Value.ToString() == "50"));
			code.Focus();
			PressKey(Key.F11, RawInputModifiers.Shift, PhysicalKey.F11);
			Check("Shift+F11 steps out", WaitFor(() => IsPaused && FindLocal("sum") is not null && CurrentStatement.Length != 0));
			Settle();
			code.Focus();
			bool stepped = false;
			for (int i = 0; i < 4 && !stepped; i++)
				stepped = RunStep(() => PressKey(Key.F10, RawInputModifiers.None, PhysicalKey.F10)) && CurrentStatement.Contains("numbers.Add(");
			Check("F10 steps over", stepped);
			Check("the local has a new value", WaitFor(() => window.LocalsPanel.Rows.Any(a => a.Value.ToString() == "56")));

			// Set next statement
			var modulesPanel = window.ModulesPanel;
			int returnOffset = code.Text.IndexOf("return ", code.Text.IndexOf("numbers.Add(", StringComparison.Ordinal), StringComparison.Ordinal);
			code.CaretOffset = returnOffset + 1;
			window.SetNextStatement();
			Check("the next statement can be changed", WaitFor(() => CurrentStatement.StartsWith("return ", StringComparison.Ordinal)));

			window.ShowDebuggerPanel(window.ThreadsPanel);
			Check("the threads are shown", WaitFor(() => window.ThreadsPanel.Rows.Count >= 1));
			Screenshot("66-threads");
			window.ShowDebuggerPanel(modulesPanel);
			Settle();
			Screenshot("67-modules");

			// Async methods: the statement is in the kickoff method
			if (SelectDebuggeeMethod(nameof(Debuggee.CalculateAsync))) {
				window.ToggleBreakpoint(code, code.Text.IndexOf("in async method", StringComparison.Ordinal));
				Check("a breakpoint can be set in an async method", WaitFor(() => code.Markers.Length == 1));
				Check("it breaks in the async method", RunUntil(() => PressKey(Key.F5, RawInputModifiers.None, PhysicalKey.F5), "in async method"));
				Check("the hoisted parameter is shown", ShowLocals() && WaitFor(() => FindLocal("value")?.Value.ToString() == "56"));
			}

			// Dynamic modules
			if (SelectDebuggeeMethod(nameof(Debuggee.CalledByGeneratedCode))) {
				window.ToggleBreakpoint(code, code.Text.IndexOf("called by generated", StringComparison.Ordinal));
				Check("it breaks in the method called by generated code", RunUntil(() => PressKey(Key.F5, RawInputModifiers.None, PhysicalKey.F5), "called by generated"));
				window.ShowDebuggerPanel(window.CallStackPanel);
				WaitFor(() => window.CallStackPanel.Rows.Count > 1);
				var row = window.CallStackPanel.Rows.FirstOrDefault(a => a.Text.ToString().Contains("GeneratedMethod"));
				if (Check("the dynamic method is in the call stack", row is not null)) {
					window.CallStackPanel.Activate(row!, newTab: false);
					Check("activating it decompiles the dynamic module", WaitFor(() => code.Text.Contains(" GeneratedMethod(") && code.Markers.Any(a => a.ImageName == "CallReturnInstructionPointer")));
					Screenshot("68-dynamic-module");
				}
				var module = Debugger.DbgManager.Processes.SelectMany(a => a.Runtimes).SelectMany(a => a.Modules).FirstOrDefault(a => StringComparer.OrdinalIgnoreCase.Equals(a.Filename, DebuggeeFilename));
				if (Check("the program's module is loaded", module is not null)) {
					int count = RootCount;
					window.OpenDebuggedModule(module!, fromMemory: true, newTab: true);
					Check("a module can be opened from memory", WaitFor(() => RootCount == count + 1 && GetRoot(window.CurrentNode)?.ToString()?.StartsWith("dnSpy.Avalonia.SmokeTest", StringComparison.Ordinal) == true));
					Check("it's a new tab", window.DocumentTabs.Count >= 2);
					PressKey(Key.W, RawInputModifiers.Control, PhysicalKey.W);
				}
			}

			// Exceptions
			var exceptionId = new DbgExceptionId(PredefinedExceptionCategories.DotNet, "System.InvalidOperationException");
			var oldSettings = Debugger.ExceptionSettings.GetSettings(exceptionId);
			window.ShowDebuggerPanel(window.ExceptionSettingsPanel);
			Settle();
			Screenshot("69-exceptions");
			Debugger.ExceptionSettings.Modify(new[] { new DbgExceptionIdAndSettings(exceptionId, new DbgExceptionSettings(oldSettings.Flags | DbgExceptionDefinitionFlags.StopFirstChance, oldSettings.Conditions)) });
			PressKey(Key.F5, RawInputModifiers.None, PhysicalKey.F5);
			Check("it breaks when an exception is thrown", WaitFor(() => IsPaused && window.DebuggerStatusText?.Contains("System.InvalidOperationException") == true && window.DebuggerStatusText.Contains("Test exception")));
			Check("the exception is a local", ShowLocals() && WaitFor(() => window.LocalsPanel.Rows.Any(a => a.Value.ToString().Contains("Test exception"))));
			Debugger.ExceptionSettings.Modify(new[] { new DbgExceptionIdAndSettings(exceptionId, oldSettings) });

			window.ShowDebuggerPanel(window.DebuggerOutput);
			PressKey(Key.F5, RawInputModifiers.None, PhysicalKey.F5);
			Check("the program exits", WaitFor(() => !Debugger.DbgManager.IsDebugging));
			Check("the output window has the exit code", WaitFor(() => window.DebuggerOutput.Text.Contains(Debuggee.ExitCode.ToString()) && window.DebuggerOutput.Text.Contains("InvalidOperationException")));
			Settle();
			Screenshot("70-output");
			Check("the current statement isn't shown anymore", WaitFor(() => window.DocumentTabs.All(a => a.Viewer.Markers.All(b => b.Breakpoint is not null)) && window.DebuggerStatusText is null));
			Debugger.Breakpoints.Clear();
			WaitFor(() => Debugger.Breakpoints.Breakpoints.Length == 0);
		}

		bool ShowLocals() {
			window.ShowDebuggerPanel(window.LocalsPanel);
			return true;
		}

		// Waits until the statement has changed
		bool RunStep(Action action) {
			var oldFrame = Debugger.CallStack.Frames.Frames.FirstOrDefault();
			action();
			bool ok = WaitFor(() => IsPaused && Debugger.CallStack.Frames.Frames[0] != oldFrame && CurrentStatement.Length != 0);
			Settle();
			return ok;
		}

		void TestAttach() {
			using var process = Process.Start(new ProcessStartInfo(DotNetHost) { ArgumentList = { "exec", DebuggeeFilename, "-debuggee", "-wait" }, RedirectStandardOutput = true, UseShellExecute = false })!;
			try {
				process.StandardOutput.ReadLine();
				bool attached = false;
				RunDialog(window.AttachToProcess, dialog => {
					var attachDialog = (AttachToProcessDialog)dialog;
					Check("the process can be attached to", WaitFor(() => attachDialog.Processes.Any(a => a.ProcessId == process.Id)));
					Settle();
					Screenshot(dialog, "71-attach");
					attachDialog.ProcessTable.List.SelectedItem = attachDialog.Processes.FirstOrDefault(a => a.ProcessId == process.Id);
					attached = attachDialog.ProcessTable.List.SelectedItem is not null;
					ClickOK(dialog);
				});
				if (!attached)
					return;
				Check("it's debugged", WaitFor(() => Debugger.DbgManager.Processes.Any(a => a.Id == process.Id && a.Runtimes.Any(b => b.Modules.Length != 0))));
				Debugger.DbgManager.BreakAll();
				Check("the attached process can be paused", WaitFor(() => IsPaused));
				Check("its call stack has the Wait method", WaitFor(() => {
					window.ShowDebuggerPanel(window.CallStackPanel);
					return window.CallStackPanel.Rows.Any(a => a.Text.ToString().Contains("Debuggee.Wait"));
				}));
				Debugger.DbgManager.DetachAll();
				Check("the debugger can detach", WaitFor(() => !Debugger.DbgManager.IsDebugging));
				Check("the process is still running", !process.WaitForExit(500));
			}
			finally {
				if (!process.HasExited)
					process.Kill();
			}
		}

		// Mono isn't installed on most computers. It's skipped if DNSPY_TEST_MONO isn't the path of a mono executable.
		void TestMono() {
			var mono = Environment.GetEnvironmentVariable("DNSPY_TEST_MONO");
			if (string.IsNullOrEmpty(mono)) {
				Console.WriteLine("SKIP: Mono, DNSPY_TEST_MONO isn't set");
				return;
			}
			const string source = @"
public static class MonoDebuggee {
	public static int Main() {
		System.Console.WriteLine(""mono: started"");
		return Twice(21);
	}
	public static int Twice(int value) {
		System.Console.WriteLine(value);
		return value * 2;
	}
}";
			var dir = Directory.CreateTempSubdirectory("dnSpy-smoke-test").FullName;
			try {
				var filename = Path.Combine(dir, "MonoDebuggee.exe");
				var mscorlib = Path.Combine(Path.GetDirectoryName(mono)!, "..", "lib", "mono", "4.5", "mscorlib.dll");
				var result = CSharpCompilation.Create("MonoDebuggee", new[] { CSharpSyntaxTree.ParseText(source) }, new[] { MetadataReference.CreateFromFile(mscorlib) },
					new CSharpCompilationOptions(OutputKind.ConsoleApplication, optimizationLevel: OptimizationLevel.Release)).Emit(filename);
				if (!Check("the Mono program is compiled", result.Success))
					return;
				window.OpenFiles(new[] { filename }, select: true);
				var method = window.Host.DocumentService.GetDocuments().First(a => a.Filename == filename).ModuleDef!.Find("MonoDebuggee", false).FindMethod("Twice");
				window.SelectReference(method);
				WaitFor(() => code.Text.Contains(" Twice(int value)"));
				window.ToggleBreakpoint(code, code.Text.IndexOf("return ", StringComparison.Ordinal));
				var info = window.CreateStartDebuggingInfo(filename, null);
				if (!OperatingSystem.IsWindows())
					Check("Mono is the default engine of .NET Framework programs", info.Kind == DebugEngineKind.Mono);
				info.Kind = DebugEngineKind.Mono;
				info.MonoPath = mono;
				info.ConnectionTimeout = 30;
				window.ShowDebuggerPanel(window.LocalsPanel);
				Check("the Mono program breaks at the breakpoint", RunUntil(() => window.StartDebugging(info), "return "));
				Check("the Mono program's argument is shown", WaitFor(() => FindLocal("value")?.Value.ToString() == "21"));
				PressKey(Key.F5, RawInputModifiers.None, PhysicalKey.F5);
				if (!Check("the Mono program exits", WaitFor(() => !Debugger.DbgManager.IsDebugging && window.DebuggerOutput.Text.Contains("42 (0x2a)"))))
					PrintDebuggerState();
				Check("the Mono program's output is shown", window.DebuggerOutput.Text.Contains("mono: started"));
			}
			finally {
				Directory.Delete(dir, recursive: true);
			}
		}
	}
}
