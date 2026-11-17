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
using System.Linq;
using System.Threading;
using dnSpy.Composition;
using dnSpy.Contracts.Debugger;
using dnSpy.Contracts.Debugger.Breakpoints.Code;
using dnSpy.Contracts.Debugger.DotNet.Code;
using dnSpy.Contracts.Debugger.DotNet.CorDebug;
using dnSpy.Contracts.Metadata;

namespace dnSpy.Debugger.DotNet.CorDebug.SmokeTest {
	// Debugs the program with DbgManager: the debugger engine (dnSpy.Debugger.Core, dnSpy.Debugger.DotNet.Core and
	// dnSpy.Debugger.DotNet.CorDebug.Core) composed with the headless MEF host, no UI.
	sealed class DbgManagerTest {
		readonly Action<string, bool> check;
		readonly string debuggeeFilename;
		readonly string host;
		readonly uint targetToken;

		public DbgManagerTest(Action<string, bool> check, string debuggeeFilename, string host, uint targetToken) {
			this.check = check;
			this.debuggeeFilename = debuggeeFilename;
			this.host = host;
			this.targetToken = targetToken;
		}

		public void Run() {
			var options = new MefHostOptions {
				LoadExtensions = false,
				UseCache = false,
				ReadSettings = false,
			};
			options.Assemblies.Add(typeof(dnSpy.Contracts.Documents.IDsDocumentService).Assembly);
			options.Assemblies.Add(typeof(dnSpy.Decompiler.ILSpy.Core.Properties.dnSpy_Decompiler_ILSpy_Core_Resources).Assembly);
			options.Assemblies.Add(typeof(dnSpy.Debugger.Properties.dnSpy_Debugger_Resources).Assembly);
			options.Assemblies.Add(typeof(dnSpy.Debugger.DotNet.Properties.dnSpy_Debugger_DotNet_Resources).Assembly);
			options.Assemblies.Add(typeof(dndbg.Engine.DnDebugger).Assembly);
			var mefHost = new MefHost(options);
			var exportProvider = mefHost.CreateExportProvider();
			var dbgManager = exportProvider.GetExportedValue<DbgManager>();
			check("DbgManager is composed without a UI", dbgManager is not null);
			if (dbgManager is null)
				return;

			var events = new List<string>();
			var modules = new List<string>();
			bool breakpointHit = false;
			uint frameToken = 0, frameOffset = uint.MaxValue;
			var exited = new ManualResetEventSlim();
			var errors = new List<string>();
			void Add(string e) {
				lock (events)
					events.Add(e);
			}
			dbgManager.MessageProcessCreated += (s, e) => Add("ProcessCreated");
			dbgManager.MessageRuntimeCreated += (s, e) => Add("RuntimeCreated");
			dbgManager.MessageModuleLoaded += (s, e) => {
				Add("ModuleLoaded");
				lock (modules)
					modules.Add(e.Module.Filename);
			};
			dbgManager.MessageBoundBreakpoint += (s, e) => {
				Add("BoundBreakpoint");
				var frame = e.Thread?.GetTopStackFrame();
				frameToken = frame?.FunctionToken ?? 0;
				frameOffset = frame?.FunctionOffset ?? uint.MaxValue;
				breakpointHit = true;
			};
			dbgManager.MessageUserMessage += (s, e) => {
				lock (errors)
					errors.Add(e.Message);
			};
			int processExitCode = int.MinValue;
			var output = new System.Text.StringBuilder();
			dbgManager.MessageAsyncProgramMessage += (s, e) => {
				lock (output)
					output.Append(e.Message);
			};
			dbgManager.MessageProcessExited += (s, e) => {
				Add("ProcessExited");
				processExitCode = e.ExitCode;
				exited.Set();
			};
			// Resume when the breakpoint pauses the process
			dbgManager.ProcessPaused += (s, e) => {
				Add("ProcessPaused");
				dbgManager.RunAll();
			};

			var codeLocationFactory = exportProvider.GetExportedValue<DbgDotNetCodeLocationFactory>();
			var breakpointsService = exportProvider.GetExportedValue<DbgCodeBreakpointsService>();
			var location = codeLocationFactory.Create(ModuleId.Create(debuggeeFilename), targetToken, 0, DbgILOffsetMapping.Exact);
			breakpointsService.Add(new[] { new DbgCodeBreakpointInfo(location, new DbgCodeBreakpointSettings { IsEnabled = true }) });

			var startOptions = new DotNetStartDebuggingOptions {
				Filename = debuggeeFilename,
				CommandLine = "-debuggee",
				WorkingDirectory = System.IO.Path.GetDirectoryName(debuggeeFilename),
				Host = host,
				HostArguments = string.Empty,
				UseHost = true,
				ConnectionTimeout = TimeSpan.FromSeconds(30),
			};
			var error = dbgManager.Start(startOptions);
			check($"DbgManager.Start() succeeds{(error is null ? string.Empty : ": " + error)}", error is null);
			bool ok = error is null && exited.Wait(TimeSpan.FromSeconds(60));
			lock (errors) {
				foreach (var msg in errors)
					Console.WriteLine($"  debugger message: {msg}");
			}

			check("DbgManager: the process and runtime are created", events.Contains("ProcessCreated") && events.Contains("RuntimeCreated"));
			lock (modules)
				check("DbgManager: the debuggee module is loaded", modules.Any(a => StringComparer.OrdinalIgnoreCase.Equals(a, debuggeeFilename)));
			check("DbgManager: the code breakpoint is hit", breakpointHit && frameToken == targetToken && frameOffset == 0);
			check("DbgManager: the process exits", ok);
			if (OperatingSystem.IsWindows())
				Console.WriteLine("  (the console output is only redirected on Linux/macOS)");
			else {
				// The output is read asynchronously
				for (int i = 0; i < 50; i++) {
					lock (output) {
						if (output.ToString().Contains("debuggee: done"))
							break;
					}
					Thread.Sleep(100);
				}
				lock (output)
					check("DbgManager: the debuggee's console output is redirected", output.ToString().Contains(Program.DebuggeeStartedMessage) && output.ToString().Contains("debuggee: done"));
			}
			check($"DbgManager: the process exit code is {Program.DebuggeeExitCode} ({processExitCode})", processExitCode == Program.DebuggeeExitCode);
			lock (events)
				Console.WriteLine($"  {events.Count} message(s): " + string.Join(", ", events.GroupBy(a => a).Select(a => $"{a.Key} x{a.Count()}")));
			if (dbgManager.IsDebugging)
				dbgManager.StopDebuggingAll();
		}
	}
}
