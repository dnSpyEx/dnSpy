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
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using dnSpy.Contracts.Debugger;
using dnSpy.Contracts.Debugger.Attach;
using dnSpy.Contracts.Debugger.Breakpoints.Code;
using dnSpy.Contracts.Debugger.CallStack;
using dnSpy.Contracts.Debugger.DotNet.Code;
using dnSpy.Contracts.Debugger.DotNet.CorDebug;
using dnSpy.Contracts.Debugger.DotNet.Mono;
using dnSpy.Contracts.Debugger.Evaluation;
using dnSpy.Contracts.Debugger.Steppers;
using dnSpy.Contracts.Debugger.Text;
using dnSpy.Contracts.Metadata;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.VisualStudio.Composition;

namespace dnSpy.Debugger.DotNet.CorDebug.SmokeTest {
	// Uses the same services as the debugger windows: call stack, stepping, locals, expressions, attachable processes
	sealed class DbgSessionTest {
		static readonly TimeSpan timeout = TimeSpan.FromSeconds(30);

		readonly Action<string, bool> check;
		readonly string debuggeeFilename;
		readonly string host;
		readonly ExportProvider exportProvider;
		readonly DbgManager dbgManager;
		readonly AutoResetEvent paused = new AutoResetEvent(false);
		readonly ManualResetEventSlim stopped = new ManualResetEventSlim();
		int exitCode = int.MinValue;

		public DbgSessionTest(Action<string, bool> check, string debuggeeFilename, string host) {
			this.check = check;
			this.debuggeeFilename = debuggeeFilename;
			this.host = host;
			exportProvider = TestHost.ExportProvider;
			dbgManager = exportProvider.GetExportedValue<DbgManager>();
			dbgManager.ProcessPaused += (s, e) => paused.Set();
			dbgManager.IsDebuggingChanged += (s, e) => {
				if (!dbgManager.IsDebugging)
					stopped.Set();
			};
			dbgManager.MessageProcessExited += (s, e) => exitCode = e.ExitCode;
			dbgManager.MessageUserMessage += (s, e) => Console.WriteLine($"  debugger message: {e.Message}");
			dbgManager.DbgManagerMessage += (s, e) => Console.WriteLine($"  debugger output: {e.MessageKind}: {e.Message}");
		}

		public void Run() {
			RunSession("CoreCLR", debuggeeFilename, GetToken(nameof(EvalDebuggee.Calculate)), GetToken(nameof(EvalDebuggee.Add)), new DotNetStartDebuggingOptions {
				Filename = debuggeeFilename,
				CommandLine = "-evaluee",
				WorkingDirectory = Path.GetDirectoryName(debuggeeFilename),
				Host = host,
				UseHost = true,
				ConnectionTimeout = timeout,
			});
			RunAttach();
			RunMono();
		}

		void Reset() {
			// Wait for the previous session to end
			SpinWait.SpinUntil(() => !dbgManager.IsDebugging, timeout);
			WaitForDispatcher();
			paused.Reset();
			stopped.Reset();
			exitCode = int.MinValue;
		}

		DbgCodeBreakpoint AddBreakpoint(string filename, uint token) {
			var location = exportProvider.GetExportedValue<DbgDotNetCodeLocationFactory>().Create(ModuleId.Create(filename), token, 0, DbgILOffsetMapping.Exact);
			return exportProvider.GetExportedValue<DbgCodeBreakpointsService>().Add(new DbgCodeBreakpointInfo(location, new DbgCodeBreakpointSettings { IsEnabled = true }))!;
		}

		void RemoveBreakpoints() => exportProvider.GetExportedValue<DbgCodeBreakpointsService>().Clear();

		static uint GetToken(string name) => (uint)typeof(EvalDebuggee).GetMethod(name)!.MetadataToken;

		void RunSession(string name, string filename, uint calculateToken, uint addToken, DebugProgramOptions options) {
			Reset();
			AddBreakpoint(filename, calculateToken);
			var error = dbgManager.Start(options);
			check($"{name}: the program is started{(error is null ? string.Empty : ": " + error)}", error is null);
			if (error is not null)
				return;
			bool isPaused = WaitUntilPaused();
			check($"{name}: it breaks at the breakpoint", isPaused);
			if (isPaused) {
				try {
					TestPaused(name, addToken);
				}
				catch (Exception ex) {
					check($"{name}: unhandled exception: {ex}", false);
				}
			}
			RemoveBreakpoints();
			dbgManager.RunAll();
			bool ok = WaitUntilStopped();
			check($"{name}: the program exits with code {EvalDebuggee.ExitCode} ({exitCode})", ok && exitCode == EvalDebuggee.ExitCode);
			if (!ok) {
				dbgManager.TerminateAll();
				WaitUntilStopped();
			}
		}

		bool WaitUntilPaused() {
			if (!paused.WaitOne(timeout))
				return false;
			// The current thread is updated by the same callback
			return WaitForDispatcher();
		}

		bool WaitUntilStopped() => stopped.Wait(timeout) && WaitForDispatcher();

		// Waits until the debugger thread has raised all pending events
		bool WaitForDispatcher() {
			var done = new ManualResetEventSlim();
			dbgManager.Dispatcher.BeginInvoke(done.Set);
			return done.Wait(timeout);
		}

		DbgStackFrame[] GetFrames() => dbgManager.CurrentThread.Current!.GetFrames(10);

		bool Step(DbgStepKind kind) {
			paused.Reset();
			dbgManager.CurrentThread.Current!.CreateStepper().Step(kind, autoClose: true);
			return WaitUntilPaused();
		}

		void TestPaused(string name, uint addToken) {
			var thread = dbgManager.CurrentThread.Current;
			check($"{name}: there's a current thread", thread is not null);
			if (thread is null)
				return;
			var languageService = exportProvider.GetExportedValue<DbgLanguageService>();
			var languages = languageService.GetLanguages(thread.Runtime.RuntimeKindGuid);
			check($"{name}: C# and VB are available ({string.Join(", ", languages.Select(a => a.DisplayName))})", languages.Any(a => a.Name == PredefinedDbgLanguageNames.CSharp) && languages.Any(a => a.Name == PredefinedDbgLanguageNames.VisualBasic));

			var frames = Format(GetFrames());
			check($"{name}: the call stack has the method and its caller ({string.Join(" <- ", frames)})", frames.Length >= 2 && frames[0].Contains("Calculate") && frames[1].Contains("Main"));

			var locals = GetLocals();
			check($"{name}: the parameters are shown ({string.Join(", ", locals.Select(a => a.Key + "=" + a.Value))})", locals.TryGetValue("person", out var person) && person.Contains("Person") && locals.TryGetValue("numbers", out var numbers) && numbers.Contains("3"));

			if (thread.Runtime.RuntimeKindGuid == PredefinedDbgRuntimeKindGuids.DotNet_Guid && thread.Runtime.Guid != PredefinedDbgRuntimeGuids.DotNetMono_Guid) {
				var threads = thread.Runtime.Threads;
				check($"{name}: the DAC knows the managed thread id ({string.Join(", ", threads.Select(a => $"{a.Kind}/{a.ManagedId}/{a.UIName}"))})", thread.ManagedId == 1);
			}

			CheckExpression(name, "person.Name", "\"dnSpy\"");
			CheckExpression(name, "person.Age + 2", "42");
			CheckExpression(name, "person.AgeIn(10)", "50");
			CheckExpression(name, "numbers.Count", "3");
			CheckExpression(name, "numbers[1]", "2");
			CheckExpression(name, "doesNotExist", null);

			bool inAdd = false;
			for (int i = 0; i < 50 && !inAdd; i++) {
				if (!Step(DbgStepKind.StepInto))
					break;
				inAdd = GetFrames()[0].FunctionToken == addToken;
			}
			check($"{name}: stepping enters the called method", inAdd);
			if (!inAdd)
				return;
			locals = GetLocals();
			check($"{name}: the called method's arguments are 6 and 40", locals.TryGetValue("a", out var a) && a == "6" && locals.TryGetValue("b", out var b) && b == "40");
			bool stepOut = Step(DbgStepKind.StepOut);
			frames = Format(GetFrames());
			check($"{name}: stepping out returns to the caller ({frames[0]})", stepOut && frames[0].Contains("Calculate"));
			bool stepOver = Step(DbgStepKind.StepOver);
			locals = GetLocals();
			check($"{name}: stepping over updates the local ({string.Join(", ", locals.Select(l => l.Key + "=" + l.Value))})", stepOver && locals.Values.Contains("46"));
		}

		T WithFrame<T>(Func<DbgEvaluationInfo, DbgLanguage, T> func) {
			var frame = GetFrames()[0];
			var language = exportProvider.GetExportedValue<DbgLanguageService>().GetLanguages(frame.Runtime.RuntimeKindGuid).First(a => a.Name == PredefinedDbgLanguageNames.CSharp);
			var evalInfo = new DbgEvaluationInfo(language.CreateContext(frame), frame);
			try {
				return func(evalInfo, language);
			}
			finally {
				evalInfo.Close();
			}
		}

		string[] Format(DbgStackFrame[] frames) => frames.Select(frame => {
			var language = exportProvider.GetExportedValue<DbgLanguageService>().GetCurrentLanguage(frame.Runtime.RuntimeKindGuid);
			var evalInfo = new DbgEvaluationInfo(language.CreateContext(frame, DbgEvaluationContextOptions.NoMethodBody), frame);
			var output = new DbgStringBuilderTextWriter();
			language.Formatter.FormatFrame(evalInfo, output, DbgStackFrameFormatterOptions.DeclaringTypes, DbgValueFormatterOptions.Decimal, CultureInfo.InvariantCulture);
			evalInfo.Close();
			return output.ToString();
		}).ToArray();

		static string FormatValue(DbgEvaluationInfo evalInfo, DbgValueNode node) {
			if (node.ErrorMessage is not null)
				return "error: " + node.ErrorMessage;
			var output = new DbgStringBuilderTextWriter();
			node.FormatValue(evalInfo, output, DbgValueFormatterOptions.Decimal | DbgValueFormatterOptions.FuncEval | DbgValueFormatterOptions.ToString, CultureInfo.InvariantCulture);
			return output.ToString();
		}

		Dictionary<string, string> GetLocals() => WithFrame((evalInfo, language) => {
			var result = new Dictionary<string, string>();
			foreach (var info in language.LocalsProvider.GetNodes(evalInfo, DbgValueNodeEvaluationOptions.None, DbgLocalsValueNodeEvaluationOptions.None)) {
				var output = new DbgStringBuilderTextWriter();
				info.ValueNode.FormatName(evalInfo, output, DbgValueFormatterOptions.None);
				result[output.ToString()] = FormatValue(evalInfo, info.ValueNode);
			}
			return result;
		});

		void CheckExpression(string name, string expression, string? expected) {
			var value = WithFrame((evalInfo, language) => {
				var res = language.ValueNodeFactory.Create(evalInfo, expression, DbgValueNodeEvaluationOptions.None, DbgEvaluationOptions.Expression, null);
				return FormatValue(evalInfo, res.ValueNode);
			});
			if (expected is null)
				check($"{name}: '{expression}' is an error ({value})", value.StartsWith("error: ", StringComparison.Ordinal));
			else
				check($"{name}: '{expression}' is {expected} ({value})", value == expected);
		}

		// Attaches to a process in the list of attachable processes, like the Attach to Process dialog box
		void RunAttach() {
			Reset();
			var psi = new ProcessStartInfo(host) { RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false };
			psi.ArgumentList.Add(debuggeeFilename);
			psi.ArgumentList.Add("-attachee");
			using (var process = Process.Start(psi)!) {
				try {
					process.StandardOutput.ReadLine();
					var service = exportProvider.GetExportedValue<AttachableProcessesService>();
					var processes = service.GetAttachableProcessesAsync().GetAwaiter().GetResult();
					var info = processes.FirstOrDefault(a => a.ProcessId == process.Id);
					check($"attach: the program is in the list of {processes.Length} attachable process(es)", info is not null);
					if (info is null)
						return;
					check($"attach: it has a name, path and runtime ({info.Name}, {info.Filename}, {info.RuntimeName})", info.Name.Length != 0 && File.Exists(info.Filename) && info.RuntimeName.StartsWith("CoreCLR ", StringComparison.Ordinal));
					AddBreakpoint(debuggeeFilename, (uint)typeof(Program).GetMethod("Target", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.MetadataToken);
					info.Attach();
					bool isPaused = WaitUntilPaused();
					check("attach: DbgManager attaches and the breakpoint is hit", isPaused);
					if (isPaused)
						CheckExpression("attach", "value", "42");
					RemoveBreakpoints();
					dbgManager.DetachAll();
					check("attach: DbgManager detaches", WaitUntilStopped());
					process.StandardInput.WriteLine();
					bool exited = process.WaitForExit((int)timeout.TotalMilliseconds);
					check($"attach: the program exits normally ({(exited ? process.ExitCode.ToString() : "-")})", exited && process.ExitCode == 38);
				}
				finally {
					RemoveBreakpoints();
					if (!process.HasExited)
						process.Kill();
				}
			}
		}

		void RunMono() {
			var mono = Environment.GetEnvironmentVariable("DNSPY_TEST_MONO");
			if (string.IsNullOrEmpty(mono)) {
				Console.WriteLine("  (Mono isn't tested, set DNSPY_TEST_MONO to the path of the mono executable)");
				return;
			}
			var dir = Directory.CreateTempSubdirectory("dnSpy.Debugger.SmokeTest").FullName;
			try {
				var filename = Path.Combine(dir, "MonoDebuggee.exe");
				CompileMonoDebuggee(mono, filename);
				// Read the tokens from the file, they aren't the same as this assembly's
				uint calculateToken, addToken;
				using (var module = dnlib.DotNet.ModuleDefMD.Load(File.ReadAllBytes(filename))) {
					var type = module.Find(typeof(EvalDebuggee).FullName, isReflectionName: true);
					calculateToken = type.FindMethod(nameof(EvalDebuggee.Calculate)).MDToken.Raw;
					addToken = type.FindMethod(nameof(EvalDebuggee.Add)).MDToken.Raw;
				}
				RunSession("Mono", filename, calculateToken, addToken, new MonoStartDebuggingOptions {
					Filename = filename,
					WorkingDirectory = dir,
					MonoExePath = mono,
					ConnectionTimeout = timeout,
				});
			}
			finally {
				Directory.Delete(dir, recursive: true);
			}
		}

		static void CompileMonoDebuggee(string mono, string filename) {
			using var stream = typeof(DbgSessionTest).Assembly.GetManifestResourceStream("EvalDebuggee.cs")!;
			var source = new StreamReader(stream).ReadToEnd();
			var mscorlib = Path.Combine(Path.GetDirectoryName(mono)!, "..", "lib", "mono", "4.5", "mscorlib.dll");
			var compilation = CSharpCompilation.Create(Path.GetFileNameWithoutExtension(filename),
				new[] { CSharpSyntaxTree.ParseText(source) },
				new[] { MetadataReference.CreateFromFile(mscorlib) },
				new CSharpCompilationOptions(OutputKind.ConsoleApplication, optimizationLevel: OptimizationLevel.Debug));
			var result = compilation.Emit(filename);
			if (!result.Success)
				throw new InvalidOperationException("Couldn't compile the Mono program: " + string.Join("\n", result.Diagnostics));
		}
	}
}
