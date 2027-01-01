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
using dnSpy.Contracts.App;
using dnSpy.Contracts.Debugger;
using dnSpy.Contracts.Debugger.Dialogs;
using dnSpy.Contracts.Debugger.DotNet.CorDebug;
using dnSpy.Contracts.Debugger.StartDebugging;
using dnSpy.Contracts.Debugger.StartDebugging.Dialog;
using dnSpy.Contracts.MVVM;
using dnSpy.Debugger.DotNet.CorDebug.Ferrite;

namespace dnSpy.Debugger.DotNet.CorDebug.Dialogs.DebugProgram {
	/// <summary>
	/// Starts a Ferrite engine host (eg. RustDedicated.exe) under the .NET debugger. The host is a
	/// native executable that loads its own CoreCLR, so it's started directly (no dotnet.exe) and
	/// dnSpy connects when the runtime starts. Because the debugger is there from the start, JIT
	/// optimizations can be disabled for the game assemblies, so all locals are visible.
	/// </summary>
	sealed class FerriteStartDebuggingOptionsPage : DotNetCommonStartDebuggingOptionsPage {
		// Shouldn't be changed: it's saved in the MRU list
		public override Guid Guid => new Guid("B0A3C4E2-7D61-4F0E-8C3A-5E2B9D7F1A60");
		public override double DisplayOrder => PredefinedStartDebuggingOptionsPageDisplayOrders.DotNet + 500;
		// Shouldn't be localized
		public override string DisplayName => "Ferrite";

		const uint DefaultConnectionTimeoutSeconds = 60;

		// Ferrite's native crash reporter (ferrite_crash.dll) fails while it installs itself in a process
		// started by the debugger (SEHException, exit code 0xC0000235, STATUS_HANDLE_NOT_CLOSABLE), so the
		// server dies at start-up. The debugger should see crashes anyway, so turn it off by default.
		internal const string NoCrashReportsOption = "--no-crash-reports";

		public bool DisableCrashReporter {
			get => disableCrashReporter;
			set {
				if (disableCrashReporter != value) {
					disableCrashReporter = value;
					OnPropertyChanged(nameof(DisableCrashReporter));
				}
			}
		}
		bool disableCrashReporter = true;

		// Rust's server console (Terminal.ConsoleWindow) calls FreeConsole() and attaches to or allocates another
		// console. Ferrite's log still writes to the old console handle, the write fails ('Access to the path is
		// denied') and the server ends at start-up, more often when a GUI app such as dnSpy started it.
		internal const string NoConsoleOption = "-noconsole";

		public bool DisableRustConsole {
			get => disableRustConsole;
			set {
				if (disableRustConsole != value) {
					disableRustConsole = value;
					OnPropertyChanged(nameof(DisableRustConsole));
				}
			}
		}
		bool disableRustConsole = true;

		public UInt32VM ConnectionTimeout { get; }

		public string InstallInfo {
			get => installInfo;
			private set {
				if (installInfo != value) {
					installInfo = value;
					OnPropertyChanged(nameof(InstallInfo));
				}
			}
		}
		string installInfo = string.Empty;

		FerriteInstall? install;

		public FerriteStartDebuggingOptionsPage(IPickFilename pickFilename, IPickDirectory pickDirectory, IDbgEnvironmentEditorService environmentEditorService)
			: base(pickFilename, pickDirectory, environmentEditorService) {
			ConnectionTimeout = new UInt32VM(DefaultConnectionTimeoutSeconds, a => UpdateIsValid(), useDecimal: true);
			PropertyChanged += (s, e) => {
				if (e.PropertyName == nameof(Filename))
					UpdateInstall();
			};
			UpdateInstall();
		}

		void UpdateInstall() {
			install = FerriteInstall.TryCreate(Filename);
			if (install is not null)
				InstallInfo = install.GetDescription();
			else if (string.IsNullOrWhiteSpace(Filename))
				InstallInfo = "Pick the Ferrite host executable, eg. <install>\\RustDedicated.exe";
			else
				InstallInfo = "Not a Ferrite install: expected a bin folder with Ferrite.Host.dll next to the executable";
			UpdateIsValid();
		}

		protected override void PickNewFilename() {
			var newFilename = pickFilename.GetFilename(Filename, "exe", PickFilenameConstants.ExecutableFilter);
			if (newFilename is null)
				return;

			Filename = newFilename;
		}

		public override void InitializePreviousOptions(StartDebuggingOptions options) {
			if (options is DotNetStartDebuggingOptions dncOptions)
				Initialize(dncOptions);
		}

		public override void InitializeDefaultOptions(string filename, string breakKind, StartDebuggingOptions? options) {
			if (FerriteInstall.TryCreate(filename) is not null) {
				var newOptions = CreateOptions(breakKind);
				Initialize(filename, newOptions);
				Initialize(newOptions);
			}
			else if (options is DotNetStartDebuggingOptions dncOptions)
				Initialize(dncOptions);
			else
				Initialize(CreateOptions(breakKind));
		}

		DotNetStartDebuggingOptions CreateOptions(string breakKind) =>
			InitializeDefault(new DotNetStartDebuggingOptions {
				UseHost = false,
				CommandLine = NoCrashReportsOption + " " + NoConsoleOption,
				ConnectionTimeout = TimeSpan.FromSeconds(DefaultConnectionTimeoutSeconds),
			}, breakKind);

		void Initialize(DotNetStartDebuggingOptions options) {
			base.Initialize(options);
			ConnectionTimeout.Value = Math.Max(1, (uint)options.ConnectionTimeout.TotalSeconds);
			// The option is shown as a check box, not in the arguments
			var args = CommandLine;
			DisableCrashReporter = RemoveOption(ref args, NoCrashReportsOption);
			DisableRustConsole = RemoveOption(ref args, NoConsoleOption);
			CommandLine = args;
		}

		static bool RemoveOption(ref string commandLine, string option) {
			var parts = commandLine.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
			if (Array.IndexOf(parts, option) < 0)
				return false;
			commandLine = string.Join(" ", Array.FindAll(parts, a => a != option));
			return true;
		}

		public override StartDebuggingOptionsInfo GetOptions() {
			var options = GetOptions(new DotNetStartDebuggingOptions {
				UseHost = false,
				Host = null,
				HostArguments = null,
				ConnectionTimeout = TimeSpan.FromSeconds(ConnectionTimeout.Value),
			});
			var args = options.CommandLine ?? string.Empty;
			RemoveOption(ref args, NoCrashReportsOption);
			RemoveOption(ref args, NoConsoleOption);
			if (DisableCrashReporter)
				args = args.Length == 0 ? NoCrashReportsOption : args + " " + NoCrashReportsOption;
			if (DisableRustConsole)
				args = args.Length == 0 ? NoConsoleOption : args + " " + NoConsoleOption;
			options.CommandLine = args;
			return new StartDebuggingOptionsInfo(options, options.Filename, StartDebuggingOptionsInfoFlags.None);
		}

		public override bool SupportsDebugEngine(Guid engineGuid, out double order) {
			if (engineGuid == FerriteInstall.EngineGuid) {
				order = PredefinedGenericDebugEngineOrders.DotNet - 1;
				return true;
			}

			order = 0;
			return false;
		}

		protected override bool CalculateIsValid() =>
			string.IsNullOrEmpty(Verify(nameof(Filename))) && !ConnectionTimeout.HasError;

		protected override string Verify(string columnName) {
			if (columnName == nameof(Filename)) {
				var error = VerifyFilename(Filename);
				if (!string.IsNullOrEmpty(error))
					return error;
				var inst = install ?? FerriteInstall.TryCreate(Filename);
				if (inst is null)
					return "Not a Ferrite install";
				if (inst.IsNativeAot)
					return "NativeAOT build: it can't be debugged by dnSpy";
			}

			return string.Empty;
		}
	}

	[ExportGenericDebugEngineGuidProvider(PredefinedGenericDebugEngineGuidProviderOrders.DotNetAny + 0.5)]
	sealed class FerriteGenericDebugEngineGuidProvider : GenericDebugEngineGuidProvider {
		public override Guid? GetEngineGuid(string filename) {
			var install = FerriteInstall.TryCreate(filename);
			if (install is null || install.IsNativeAot)
				return null;
			return FerriteInstall.EngineGuid;
		}
	}
}
