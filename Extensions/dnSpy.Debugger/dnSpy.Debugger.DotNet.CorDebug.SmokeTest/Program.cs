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
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using dndbg.COM.CorDebug;
using dndbg.Engine;

namespace dnSpy.Debugger.DotNet.CorDebug.SmokeTest {
	// Debugs a .NET program with the dndbg engine (CoreCLR, dbgshim) and checks the debugger events: the process
	// starts, its module is loaded, a breakpoint is hit and the argument can be read, and the process exits. Then
	// it does the same with DbgManager (see DbgManagerTest). It debugs itself, started with -debuggee. The console
	// output of the launched debuggee is redirected and its exit code is checked. Then it starts itself with
	// -attachee, attaches to it, hits a breakpoint, detaches and lets it run to the end.
	//
	//	dnSpy.Debugger.DotNet.CorDebug.SmokeTest [--dbgshim path]
	//
	// DbgSessionTest tests what the debugger windows use: the call stack, stepping, locals, expressions, attaching to a
	// process in the list of attachable processes, and Mono if DNSPY_TEST_MONO is the path to the mono executable.
	//
	// The exit code is 1 if any check failed.
	static class Program {
		const int TargetArgument = 42;
		internal const int DebuggeeExitCode = 37;
		const int AttacheeExitCode = 38;
		internal const string DebuggeeStartedMessage = "debuggee: started";

		static int Main(string[] args) {
			if (args.Length > 0 && args[0] == "-debuggee")
				return Debuggee();
			if (args.Length > 0 && args[0] == "-attachee")
				return Attachee();
			if (args.Length > 0 && args[0] == "-evaluee")
				return EvalDebuggee.Main();
			// Shows exceptions the engine swallows
			if (Environment.GetEnvironmentVariable("DNSPY_DEBUGGER_TEST_TRACE") == "1")
				AppDomain.CurrentDomain.FirstChanceException += (s, e) => Console.Error.WriteLine($"FIRSTCHANCE {e.Exception.GetType().Name}: {e.Exception.Message}\n{new System.Diagnostics.StackTrace(1, true).ToString().Split('\n').Take(8).Aggregate((a, b) => a + "\n" + b)}");
			string? dbgshim = null;
			for (int i = 0; i < args.Length; i++) {
				if (args[i] == "--dbgshim" && i + 1 < args.Length)
					dbgshim = args[++i];
				else {
					Console.Error.WriteLine("Usage: dnSpy.Debugger.DotNet.CorDebug.SmokeTest [--dbgshim path]");
					return 1;
				}
			}
			try {
				return new Tester(dbgshim ?? FindDbgShim()).Run();
			}
			catch (Exception ex) {
				Console.WriteLine($"FAIL: unhandled exception: {ex}");
				return 1;
			}
		}

		// The debugged program
		static int Debuggee() {
			Console.WriteLine(DebuggeeStartedMessage);
			int result = Target(TargetArgument);
			Console.WriteLine($"debuggee: done ({result})");
			return DebuggeeExitCode;
		}

		// The program the debugger attaches to: it calls Target() until a line is read from stdin
		static int Attachee() {
			var quit = new ManualResetEventSlim();
			new Thread(() => { Console.ReadLine(); quit.Set(); }) { IsBackground = true }.Start();
			Console.WriteLine("attachee: ready");
			while (!quit.IsSet) {
				Target(TargetArgument);
				Thread.Sleep(20);
			}
			Console.WriteLine("attachee: done");
			return AttacheeExitCode;
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		static int Target(int value) => value * 2;

		// The NuGet package copies it to runtimes/<rid>/native
		static string FindDbgShim() {
			var name = FileName();
			var dir = Path.Combine(AppContext.BaseDirectory, "runtimes");
			var arch = RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();
			var os = OperatingSystem.IsWindows() ? "win" : OperatingSystem.IsMacOS() ? "osx" : "linux";
			var candidates = new[] { $"{os}-{arch}", RuntimeInformation.RuntimeIdentifier };
			foreach (var rid in candidates) {
				var path = Path.Combine(dir, rid, "native", name);
				if (File.Exists(path))
					return path;
			}
			throw new FileNotFoundException($"Couldn't find {name} in {dir}");

			static string FileName() =>
				OperatingSystem.IsWindows() ? "dbgshim.dll" : OperatingSystem.IsMacOS() ? "libdbgshim.dylib" : "libdbgshim.so";
		}

		static uint TargetToken => (uint)typeof(Program).GetMethod(nameof(Target), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.MetadataToken;

		sealed class Tester {
			readonly string dbgshim;
			readonly Dispatcher dispatcher = new Dispatcher();
			readonly List<DebugCallbackKind> events = new List<DebugCallbackKind>();
			readonly List<string> modules = new List<string>();
			int? breakpointArgument;
			string? breakpointFunction;
			uint breakpointOffset = uint.MaxValue;
			int failures;

			public Tester(string dbgshim) => this.dbgshim = dbgshim;

			public int Run() {
				var debuggeeFilename = typeof(Program).Assembly.Location;
				// The dotnet host is <root>/dotnet, the runtime is in <root>/shared/Microsoft.NETCore.App/<version>/
				var dotnetRoot = Path.GetFullPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", ".."));
				var host = Path.Combine(dotnetRoot, OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet");
				Console.WriteLine($"dbgshim: {dbgshim}");
				Console.WriteLine($"debuggee: {host} {debuggeeFilename} -debuggee");

				var options = new DebugProcessOptions(new CoreCLRTypeDebugInfo(dbgshim, host, string.Empty, TimeSpan.FromSeconds(30))) {
					Filename = debuggeeFilename,
					CommandLine = "-debuggee",
					CurrentDirectory = Path.GetDirectoryName(debuggeeFilename),
					DebugMessageDispatcher = dispatcher,
					DebugOptions = new DebugOptions { DebugOptionsProvider = new TestDebugOptionsProvider() },
					BreakProcessKind = BreakProcessKind.None,
					RedirectConsoleOutput = true,
				};
				var output = new System.Text.StringBuilder();

				DnDebugger? dbg = null;
				var exited = new ManualResetEventSlim();
				dispatcher.ExecuteAsync(() => {
					dbg = DnDebugger.DebugProcess(options);
					dbg.DebugCallbackEvent += (s, e) => {
						lock (events)
							events.Add(e.Kind);
						if (e.Kind == DebugCallbackKind.ExitProcess)
							exited.Set();
					};
					dbg.OnRedirectedOutput += (s, e) => {
						lock (output)
							output.Append(e.Text);
					};
					dbg.OnModuleAdded += (s, e) => {
						if (e.Added)
							modules.Add(e.Module.Name);
					};
					dbg.CreateBreakpoint(DnModuleId.Create(debuggeeFilename), TargetToken, 0, ctx => {
						var frame = ctx.E.CorThread?.ActiveFrame;
						breakpointFunction = frame?.Function?.GetName();
						breakpointOffset = frame?.ILFrameIP.Offset ?? uint.MaxValue;
						var arg = frame?.GetILArgument(0, out _);
						var bytes = arg?.ReadGenericValue();
						if (arg?.ElementType == CorElementType.I4 && bytes?.Length == 4)
							breakpointArgument = BitConverter.ToInt32(bytes, 0);
						// Don't pause, let it run to the end
						return false;
					});
				});
				bool ok = dispatcher.RunUntil(() => exited.IsSet, TimeSpan.FromSeconds(60));

				Check("the process is started and the debugger attaches", events.Contains(DebugCallbackKind.CreateProcess));
				Check("the debuggee module is loaded", modules.Any(a => StringComparer.OrdinalIgnoreCase.Equals(a, debuggeeFilename)));
				Check("the breakpoint is hit", breakpointFunction == nameof(Target) && breakpointOffset == 0);
				Check("the breakpoint's frame has the argument", breakpointArgument == TargetArgument);
				Check("the process exits", ok && events.Contains(DebugCallbackKind.ExitProcess));
				// The output is read asynchronously, give it some time
				dispatcher.RunUntil(() => { lock (output) return output.ToString().Contains("debuggee: done"); }, TimeSpan.FromSeconds(5));
				lock (output)
					Check("the debuggee's console output is redirected", output.ToString().Contains(DebuggeeStartedMessage) && output.ToString().Contains("debuggee: done"));
				lock (events)
					Console.WriteLine($"  {events.Count} debug event(s): " + string.Join(", ", events.GroupBy(a => a).Select(a => $"{a.Key} x{a.Count()}")));

				dispatcher.ExecuteAsync(() => dbg?.Dispose());
				dispatcher.RunUntil(() => false, TimeSpan.FromMilliseconds(200));

				new DbgManagerTest(Check, debuggeeFilename, host, TargetToken).Run();
				new DbgSessionTest(Check, debuggeeFilename, host).Run();
				RunAttach(debuggeeFilename, host);
				Console.WriteLine(failures == 0 ? "All checks passed" : $"{failures} check(s) failed");
				return failures == 0 ? 0 : 1;
			}

			// Starts the program with -attachee, attaches to it, hits a breakpoint, detaches and lets it exit
			void RunAttach(string debuggeeFilename, string host) {
				var psi = new System.Diagnostics.ProcessStartInfo(host) {
					RedirectStandardInput = true,
					RedirectStandardOutput = true,
					UseShellExecute = false,
				};
				psi.ArgumentList.Add(debuggeeFilename);
				psi.ArgumentList.Add("-attachee");
				using var process = System.Diagnostics.Process.Start(psi)!;
				try {
					var ready = process.StandardOutput.ReadLine();
					Check("attach: the program is started", ready == "attachee: ready");

					var attachEvents = new List<DebugCallbackKind>();
					DnDebugger? dbg = null;
					Exception? attachException = null;
					int? argument = null;
					bool bpHit = false, attached = false;
					dispatcher.ExecuteAsync(() => {
						try {
							var options = new AttachProcessOptions(new CoreCLRTypeAttachInfo(null, dbgshim, null)) {
								ProcessId = process.Id,
								DebugMessageDispatcher = dispatcher,
								DebugOptions = new DebugOptions { DebugOptionsProvider = new TestDebugOptionsProvider() },
							};
							dbg = DnDebugger.Attach(options);
							dbg.DebugCallbackEvent += (s, e) => {
								lock (attachEvents)
									attachEvents.Add(e.Kind);
							};
							dbg.OnAttachComplete += (s, e) => attached = true;
							dbg.CreateBreakpoint(DnModuleId.Create(debuggeeFilename), TargetToken, 0, ctx => {
								var frame = ctx.E.CorThread?.ActiveFrame;
								var arg = frame?.GetILArgument(0, out _);
								var bytes = arg?.ReadGenericValue();
								if (arg?.ElementType == CorElementType.I4 && bytes?.Length == 4)
									argument = BitConverter.ToInt32(bytes, 0);
								bpHit = frame?.Function?.GetName() == nameof(Target);
								return false;
							});
						}
						catch (Exception ex) {
							attachException = ex;
						}
					});
					bool hit = dispatcher.RunUntil(() => bpHit || attachException is not null, TimeSpan.FromSeconds(30));
					Check($"attach: the debugger attaches{(attachException is null ? string.Empty : ": " + attachException)}", attachException is null && dbg is not null);
					Check("attach: the attach completes", attached);
					Check("attach: the breakpoint is hit", hit && bpHit);
					Check("attach: the breakpoint's frame has the argument", argument == TargetArgument);

					int detachResult = -1;
					bool detached = false;
					dispatcher.ExecuteAsync(() => {
						if (dbg is not null) {
							detachResult = dbg.TryDetach();
							dbg.Dispose();
						}
						detached = true;
					});
					dispatcher.RunUntil(() => detached, TimeSpan.FromSeconds(10));
					Check($"attach: the debugger detaches (hr=0x{detachResult:X8})", detachResult >= 0);
					lock (attachEvents)
						Console.WriteLine($"  {attachEvents.Count} debug event(s): " + string.Join(", ", attachEvents.GroupBy(a => a).Select(a => $"{a.Key} x{a.Count()}")));

					// It still runs after the debugger detached
					bool stillRunning = !process.WaitForExit(500);
					process.StandardInput.WriteLine();
					process.StandardInput.Flush();
					bool exitedOk = process.WaitForExit(30_000);
					var rest = exitedOk ? process.StandardOutput.ReadToEnd() : string.Empty;
					Check("attach: the program runs to the end after detaching", stillRunning && exitedOk && rest.Contains("attachee: done"));
					Check($"attach: the program's exit code is {AttacheeExitCode} ({(exitedOk ? process.ExitCode.ToString() : "-")})", exitedOk && process.ExitCode == AttacheeExitCode);
				}
				finally {
					if (!process.HasExited)
						process.Kill();
				}
			}

			public void Check(string name, bool ok) {
				Console.WriteLine($"{(ok ? "PASS" : "FAIL")}: {name}");
				if (!ok)
					failures++;
			}
		}

		sealed class TestDebugOptionsProvider : DebugOptionsProvider {
			public override CorDebugJITCompilerFlags GetDesiredNGENCompilerFlags(DnProcess process) => CorDebugJITCompilerFlags.CORDEBUG_JIT_DEFAULT;
			public override ModuleLoadOptions GetModuleLoadOptions(DnModule module) => new ModuleLoadOptions {
				JITCompilerFlags = CorDebugJITCompilerFlags.CORDEBUG_JIT_DEFAULT,
				ModuleTrackJITInfo = true,
				ModuleAllowJitOptimizations = true,
			};
		}

		// The engine thread: the debugger is created on it and the debug events are handled on it
		sealed class Dispatcher : IDebugMessageDispatcher {
			readonly BlockingCollection<Action> queue = new BlockingCollection<Action>();
			object? cancelResult;
			volatile bool canceled;

			public void ExecuteAsync(Action action) => queue.Add(action);

			// Runs the queued actions until the condition is true or it times out
			public bool RunUntil(Func<bool> condition, TimeSpan timeout) {
				var end = DateTime.UtcNow + timeout;
				while (!condition()) {
					var left = end - DateTime.UtcNow;
					if (left <= TimeSpan.Zero)
						return false;
					if (queue.TryTake(out var action, left < TimeSpan.FromMilliseconds(100) ? left : TimeSpan.FromMilliseconds(100)))
						action();
				}
				return true;
			}

			public object? DispatchQueue(TimeSpan waitTime, out bool timedOut) {
				canceled = false;
				cancelResult = null;
				timedOut = !RunUntil(() => canceled, waitTime < TimeSpan.Zero ? TimeSpan.FromDays(1) : waitTime);
				return cancelResult;
			}

			public void CancelDispatchQueue(object? result) {
				cancelResult = result;
				canceled = true;
			}
		}
	}
}
