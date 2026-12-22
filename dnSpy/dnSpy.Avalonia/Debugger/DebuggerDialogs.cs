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
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using dnSpy.Avalonia.AsmEditor;
using dnSpy.Contracts.Debugger;
using dnSpy.Contracts.Debugger.Attach;
using dnSpy.Contracts.Debugger.Breakpoints.Code;
using dnSpy.Contracts.Debugger.DotNet.CorDebug;
using dnSpy.Contracts.Debugger.DotNet.Mono;
using dnSpy.Contracts.Debugger.StartDebugging;
using dnSpy.Debugger.Attach;

namespace dnSpy.Avalonia.Debugger {
	static class DialogControls {
		// ok returns false if the input is invalid
		public static Control CreateButtons(DialogWindow dialog, string okText, Func<bool> ok) {
			var okButton = new Button { Content = okText, IsDefault = true };
			okButton.Classes.Add("dialog");
			okButton.Click += (s, e) => {
				if (ok())
					dialog.CloseDialog(true);
			};
			var cancelButton = new Button { Content = "Cancel", IsCancel = true };
			cancelButton.Classes.Add("dialog");
			cancelButton.Click += (s, e) => dialog.CloseDialog(false);
			return new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Right, Children = { okButton, cancelButton } };
		}

		// Label + control rows
		public static Grid CreateForm() => new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };

		public static void AddRow(Grid grid, string? label, Control control) {
			int row = grid.RowDefinitions.Count;
			grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
			if (label is not null) {
				var text = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 3, 10, 3) };
				Grid.SetRow(text, row);
				grid.Children.Add(text);
			}
			control.Margin = new Thickness(0, 3);
			Grid.SetRow(control, row);
			Grid.SetColumn(control, 1);
			grid.Children.Add(control);
		}

		public static Control WithBrowseButton(TextBox textBox, Func<string?> browse) {
			var button = new Button { Content = "...", Margin = new Thickness(4, 0, 0, 0) };
			button.Click += (s, e) => {
				if (browse() is string filename)
					textBox.Text = filename;
			};
			DockPanel.SetDock(button, Dock.Right);
			return new DockPanel { Children = { button, textBox } };
		}
	}

	enum DebugEngineKind {
		DotNet,
		DotNetFramework,
		Mono,
		MonoConnect,
		Unity,
		UnityConnect,
	}

	// The options of a debug engine that was used, see StartDebuggingDialog
	sealed class StartDebuggingInfo {
		public DebugEngineKind Kind { get; set; }
		public string Filename { get; set; } = string.Empty;
		public string Arguments { get; set; } = string.Empty;
		public string WorkingDirectory { get; set; } = string.Empty;
		// NAME=value lines
		public string EnvironmentVariables { get; set; } = string.Empty;
		public bool UseHost { get; set; } = true;
		public string Host { get; set; } = string.Empty;
		public string HostArguments { get; set; } = "exec";
		public string MonoPath { get; set; } = string.Empty;
		public string Address { get; set; } = string.Empty;
		public ushort Port { get; set; }
		public bool ProcessIsSuspended { get; set; }
		// Seconds, 0 is the engine's default
		public int ConnectionTimeout { get; set; }
		public string BreakKind { get; set; } = PredefinedBreakKinds.DontBreak;

		public bool IsConnect => Kind == DebugEngineKind.MonoConnect || Kind == DebugEngineKind.UnityConnect;

		public StartDebuggingInfo Clone() => (StartDebuggingInfo)MemberwiseClone();

		// Uses the settings that belong to a new file
		public void SetFilename(string filename) {
			Filename = filename;
			WorkingDirectory = Path.GetDirectoryName(filename) ?? string.Empty;
			// The app host (eg. MyApp.exe or MyApp) starts itself
			UseHost = !IsAppHost(filename);
		}

		static bool IsAppHost(string filename) {
			var extension = Path.GetExtension(filename);
			if (StringComparer.OrdinalIgnoreCase.Equals(extension, ".dll"))
				return false;
			var dll = StringComparer.OrdinalIgnoreCase.Equals(extension, ".exe") ? Path.ChangeExtension(filename, "dll") : filename + ".dll";
			return File.Exists(filename) && File.Exists(dll);
		}

		void AddEnvironment(DbgEnvironment environment) {
			foreach (var line in EnvironmentVariables.Split('\n').Select(a => a.Trim('\r'))) {
				int index = line.IndexOf('=');
				if (index > 0)
					environment.Add(line.Substring(0, index).Trim(), line.Substring(index + 1));
			}
		}

		public string? Validate() {
			if (IsConnect) {
				if (Port == 0)
					return "The port must be 1-65535";
				return null;
			}
			if (!File.Exists(Filename))
				return "The file doesn't exist: " + Filename;
			if (WorkingDirectory.Length != 0 && !Directory.Exists(WorkingDirectory))
				return "The working directory doesn't exist: " + WorkingDirectory;
			if (Kind == DebugEngineKind.DotNet && UseHost && Host.Length != 0 && !File.Exists(Host))
				return "The host doesn't exist: " + Host;
			if (Kind == DebugEngineKind.Mono && MonoPath.Length != 0 && !File.Exists(MonoPath))
				return "The Mono executable doesn't exist: " + MonoPath;
			foreach (var line in EnvironmentVariables.Split('\n').Select(a => a.Trim())) {
				if (line.Length != 0 && line.IndexOf('=') <= 0)
					return "Invalid environment variable, it should be NAME=value: " + line;
			}
			return null;
		}

		public StartDebuggingOptions CreateOptions() {
			var options = CreateOptionsCore();
			options.BreakKind = BreakKind;
			return options;
		}

		StartDebuggingOptions CreateOptionsCore() {
			switch (Kind) {
			case DebugEngineKind.DotNet: {
				var options = new DotNetStartDebuggingOptions { UseHost = UseHost, Host = Host.Length == 0 ? null : Host, HostArguments = HostArguments };
				if (ConnectionTimeout > 0)
					options.ConnectionTimeout = TimeSpan.FromSeconds(ConnectionTimeout);
				Initialize(options);
				return options;
			}
			case DebugEngineKind.DotNetFramework: {
				var options = new DotNetFrameworkStartDebuggingOptions();
				Initialize(options);
				return options;
			}
			case DebugEngineKind.Mono: {
				var options = new MonoStartDebuggingOptions { MonoExePath = MonoPath.Length == 0 ? null : MonoPath };
				Initialize(options);
				return options;
			}
			case DebugEngineKind.Unity: {
				var options = new UnityStartDebuggingOptions();
				Initialize(options);
				return options;
			}
			case DebugEngineKind.MonoConnect:
				return Initialize(new MonoConnectStartDebuggingOptions());
			case DebugEngineKind.UnityConnect:
				return Initialize(new UnityConnectStartDebuggingOptions());
			default:
				throw new InvalidOperationException();
			}
		}

		void Initialize(CorDebugStartDebuggingOptions options) {
			options.Filename = Filename;
			options.CommandLine = Arguments;
			options.WorkingDirectory = WorkingDirectory;
			AddEnvironment(options.Environment);
		}

		void Initialize(MonoStartDebuggingOptionsBase options) {
			options.Filename = Filename;
			options.CommandLine = Arguments;
			options.WorkingDirectory = WorkingDirectory;
			options.ConnectionPort = Port;
			options.ConnectionTimeout = TimeSpan.FromSeconds(ConnectionTimeout);
			AddEnvironment(options.Environment);
		}

		StartDebuggingOptions Initialize(MonoConnectStartDebuggingOptionsBase options) {
			options.Address = Address;
			options.Port = Port;
			options.ConnectionTimeout = TimeSpan.FromSeconds(ConnectionTimeout);
			options.ProcessIsSuspended = ProcessIsSuspended;
			return options;
		}
	}

	sealed class StartDebuggingDialog : DialogWindow {
		static readonly (DebugEngineKind kind, string name)[] engines = new[] {
			(DebugEngineKind.DotNet, ".NET"),
			(DebugEngineKind.DotNetFramework, ".NET Framework"),
			(DebugEngineKind.Mono, "Mono"),
			(DebugEngineKind.MonoConnect, "Mono (Connect)"),
			(DebugEngineKind.Unity, "Unity"),
			(DebugEngineKind.UnityConnect, "Unity (Connect)"),
		};
		static readonly (string kind, string name)[] breakKinds = new[] {
			(PredefinedBreakKinds.DontBreak, "Don't break"),
			(PredefinedBreakKinds.CreateProcess, "Create process event"),
			(PredefinedBreakKinds.EntryPoint, "Entry point"),
			(PredefinedBreakKinds.ModuleCctorOrEntryPoint, "Module class constructor or entry point"),
		};

		readonly StartDebuggingInfo info;
		readonly (DebugEngineKind kind, string name)[] shownEngines;
		readonly ComboBox engine;
		readonly ContentControl form = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch };
		readonly TextBlock error = new TextBlock { Foreground = Brushes.Red, TextWrapping = TextWrapping.Wrap };
		Action updateInfo = () => { };

		public StartDebuggingInfo Info => info;
		internal ComboBox EngineComboBox => engine;

		public StartDebuggingDialog(StartDebuggingInfo info) {
			this.info = info;
			Title = "Debug Program";
			Width = 620;
			SizeToContent = SizeToContent.Height;
			// .NET Framework only exists on Windows
			shownEngines = engines.Where(a => a.kind != DebugEngineKind.DotNetFramework || RuntimeInformation.IsOSPlatform(OSPlatform.Windows)).ToArray();
			engine = new ComboBox { ItemsSource = shownEngines.Select(a => a.name).ToArray(), HorizontalAlignment = HorizontalAlignment.Stretch };
			engine.SelectedIndex = Math.Max(0, Array.FindIndex(shownEngines, a => a.kind == info.Kind));
			engine.SelectionChanged += (s, e) => {
				if (engine.SelectedIndex < 0)
					return;
				updateInfo();
				var oldInfo = info.Clone();
				info.Kind = shownEngines[engine.SelectedIndex].kind;
				if (oldInfo.IsConnect != info.IsConnect)
					info.Port = 0;
				CreateForm();
			};
			var engineGrid = DialogControls.CreateForm();
			DialogControls.AddRow(engineGrid, "Debug engine", engine);
			info.Kind = shownEngines[engine.SelectedIndex].kind;
			CreateForm();
			Content = new StackPanel {
				Margin = new Thickness(12),
				Spacing = 6,
				Children = {
					engineGrid, form, error,
					DialogControls.CreateButtons(this, "OK", () => {
						updateInfo();
						error.Text = info.Validate();
						return error.Text is null;
					}),
				},
			};
		}

		void CreateForm() {
			var grid = DialogControls.CreateForm();
			var updates = new List<Action>();
			TextBox AddText(string label, string text, Action<string> setText, string? placeholder = null, Func<string?>? browse = null) {
				var textBox = new TextBox { Text = text, PlaceholderText = placeholder };
				updates.Add(() => setText((textBox.Text ?? string.Empty).Trim()));
				DialogControls.AddRow(grid, label, browse is null ? textBox : DialogControls.WithBrowseButton(textBox, browse));
				return textBox;
			}
			void AddCheckBox(string label, bool value, Action<bool> setValue) {
				var checkBox = new CheckBox { Content = label, IsChecked = value };
				updates.Add(() => setValue(checkBox.IsChecked == true));
				DialogControls.AddRow(grid, null, checkBox);
			}
			void AddNumber(string label, int value, int max, string placeholder, Action<int> setValue) =>
				AddText(label, value == 0 ? string.Empty : value.ToString(), a => setValue(int.TryParse(a, out int number) && number >= 0 && number <= max ? number : 0), placeholder);

			if (info.IsConnect) {
				AddText("IP address", info.Address, a => info.Address = a, "127.0.0.1");
				AddNumber("Port", info.Port, ushort.MaxValue, string.Empty, a => info.Port = (ushort)a);
				AddNumber("Timeout (s)", info.ConnectionTimeout, 100000, "Default", a => info.ConnectionTimeout = a);
				if (info.Kind == DebugEngineKind.MonoConnect)
					AddCheckBox("Process is suspended (suspend=y)", info.ProcessIsSuspended, a => info.ProcessIsSuspended = a);
			}
			else {
				var filename = AddText("Executable", info.Filename, a => info.Filename = a, browse: () => DialogUtils.PickOpenFilename(this, ".NET Executables (*.exe, *.dll)|*.exe;*.dll|All files (*.*)|*"));
				AddText("Arguments", info.Arguments, a => info.Arguments = a);
				var workingDirectory = AddText("Working directory", info.WorkingDirectory, a => info.WorkingDirectory = a);
				CheckBox? useHost = null;
				if (info.Kind == DebugEngineKind.DotNet) {
					useHost = new CheckBox { Content = "Use a host executable (dotnet)", IsChecked = info.UseHost };
					updates.Add(() => info.UseHost = useHost.IsChecked == true);
					DialogControls.AddRow(grid, null, useHost);
					AddText("Host", info.Host, a => info.Host = a, "The installed dotnet", () => DialogUtils.PickOpenFilename(this, null));
					AddText("Host arguments", info.HostArguments, a => info.HostArguments = a);
				}
				if (info.Kind == DebugEngineKind.Mono)
					AddText("Mono executable", info.MonoPath, a => info.MonoPath = a, "The installed Mono", () => DialogUtils.PickOpenFilename(this, null));
				if (info.Kind == DebugEngineKind.Mono || info.Kind == DebugEngineKind.Unity)
					AddNumber("Port", info.Port, ushort.MaxValue, "Any unused port", a => info.Port = (ushort)a);
				if (info.Kind != DebugEngineKind.DotNetFramework)
					AddNumber("Timeout (s)", info.ConnectionTimeout, 100000, "Default", a => info.ConnectionTimeout = a);
				var environment = new TextBox { Text = info.EnvironmentVariables, AcceptsReturn = true, Height = 66, PlaceholderText = "NAME=value\nThey're added to dnSpy's environment variables" };
				updates.Add(() => info.EnvironmentVariables = environment.Text ?? string.Empty);
				DialogControls.AddRow(grid, "Environment", environment);
				filename.TextChanged += (s, e) => {
					// Only if it's a real file, the user could be typing the filename
					var text = filename.Text?.Trim() ?? string.Empty;
					if (!File.Exists(text) || text == info.Filename)
						return;
					info.SetFilename(text);
					workingDirectory.Text = info.WorkingDirectory;
					if (useHost is not null)
						useHost.IsChecked = info.UseHost;
				};
			}
			var breakKind = new ComboBox { ItemsSource = breakKinds.Select(a => a.name).ToArray(), HorizontalAlignment = HorizontalAlignment.Stretch };
			breakKind.SelectedIndex = Math.Max(0, Array.FindIndex(breakKinds, a => a.kind == info.BreakKind));
			updates.Add(() => info.BreakKind = breakKinds[Math.Max(0, breakKind.SelectedIndex)].kind);
			DialogControls.AddRow(grid, "Break at", breakKind);

			updateInfo = () => {
				foreach (var update in updates)
					update();
			};
			form.Content = grid;
		}
	}

	sealed class AttachToProcessDialog : DialogWindow {
		readonly DebuggerServices services;
		readonly Table table;
		readonly TextBox filter;
		readonly TextBlock status = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
		AttachableProcess[] processes = Array.Empty<AttachableProcess>();
		CancellationTokenSource? cancellation;

		public AttachableProcess[] SelectedProcesses { get; private set; } = Array.Empty<AttachableProcess>();
		internal IReadOnlyList<AttachableProcess> Processes => processes;
		internal Table ProcessTable => table;

		public AttachToProcessDialog(DebuggerServices services) {
			this.services = services;
			Title = "Attach to Process";
			Width = 1000;
			Height = 550;
			table = new Table(new[] {
				new TableColumn("Process", 180), new TableColumn("ID", 70), new TableColumn("Title", 150), new TableColumn("Type", 160), new TableColumn("Architecture", 90), new TableColumn("Filename", 300), new TableColumn("Command Line", 600),
			}, item => {
				var process = (AttachableProcess)item;
				return new[] {
					Table.Text(process.Name), Table.Text(process.ProcessId.ToString()), Table.Text(process.Title), Table.Text(process.RuntimeName),
					Table.Text(process.Architecture.ToString()), Table.Text(process.Filename), Table.Text(GetCommandLine(process)),
				};
			});
			table.ItemActivated += item => {
				if (Accept())
					CloseDialog(true);
			};
			filter = new TextBox { PlaceholderText = "Filter" };
			filter.TextChanged += (s, e) => UpdateList();
			var refresh = new Button { Content = "_Refresh" };
			refresh.Click += (s, e) => Reload();
			refresh.Classes.Add("dialog");
			var bottom = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
			var buttons = DialogControls.CreateButtons(this, "Attach", Accept);
			DockPanel.SetDock(buttons, Dock.Right);
			DockPanel.SetDock(refresh, Dock.Left);
			status.Margin = new Thickness(8, 0);
			bottom.Children.AddRange(new Control[] { buttons, refresh, status });
			DockPanel.SetDock(filter, Dock.Top);
			DockPanel.SetDock(bottom, Dock.Bottom);
			Content = new DockPanel { Margin = new Thickness(12), Children = { filter, bottom, table } };
			Opened += (s, e) => {
				filter.Focus();
				Reload();
			};
			Closed += (s, e) => cancellation?.Cancel();
		}

		static string GetCommandLine(AttachableProcess process) => (process as AttachableProcessImpl)?.CommandLine ?? string.Empty;

		bool Accept() {
			SelectedProcesses = table.GetSelectedItems<AttachableProcess>();
			return SelectedProcesses.Length != 0;
		}

		async void Reload() {
			cancellation?.Cancel();
			var newCancellation = cancellation = new CancellationTokenSource();
			status.Text = "Searching...";
			try {
				var result = await services.AttachableProcesses.GetAttachableProcessesAsync(newCancellation.Token);
				if (newCancellation != cancellation)
					return;
				processes = result.OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase).ThenBy(a => a.ProcessId).ToArray();
				status.Text = processes.Length == 0 ? "No processes that can be debugged were found" : null;
			}
			catch (OperationCanceledException) {
				return;
			}
			catch (Exception ex) {
				status.Text = ex.Message;
			}
			UpdateList();
		}

		void UpdateList() {
			var text = filter.Text?.Trim() ?? string.Empty;
			table.SetItems(processes.Where(a => text.Length == 0 || new[] { a.Name, a.Title, a.Filename, GetCommandLine(a), a.RuntimeName, a.ProcessId.ToString() }.Any(b => b.Contains(text, StringComparison.OrdinalIgnoreCase))).ToArray(), a => (a.ProcessId, a.RuntimeId));
		}
	}

	sealed class BreakpointSettingsDialog : DialogWindow {
		public DbgCodeBreakpointSettings Settings { get; private set; }

		public BreakpointSettingsDialog(DbgCodeBreakpointSettings settings) {
			Settings = settings;
			Title = "Breakpoint Settings";
			Width = 600;
			SizeToContent = SizeToContent.Height;

			var enabled = new CheckBox { Content = "_Enabled", IsChecked = settings.IsEnabled };
			(CheckBox checkBox, Grid grid) AddGroup(string header, bool isChecked) {
				var checkBox = new CheckBox { Content = header, IsChecked = isChecked };
				var grid = DialogControls.CreateForm();
				grid.Margin = new Thickness(28, 0, 0, 0);
				grid.IsVisible = isChecked;
				checkBox.IsCheckedChanged += (s, e) => grid.IsVisible = checkBox.IsChecked == true;
				return (checkBox, grid);
			}

			var (hasCondition, conditionGrid) = AddGroup("Conditional _expression", settings.Condition is not null);
			var conditionKind = new ComboBox { ItemsSource = new[] { "Is true", "Has changed" }, SelectedIndex = (int)(settings.Condition?.Kind ?? 0) };
			var condition = new TextBox { Text = settings.Condition?.Condition, PlaceholderText = "x == 5" };
			DialogControls.AddRow(conditionGrid, "Break when", conditionKind);
			DialogControls.AddRow(conditionGrid, "Expression", condition);

			var (hasHitCount, hitCountGrid) = AddGroup("_Hit count", settings.HitCount is not null);
			var hitCountKind = new ComboBox { ItemsSource = new[] { "=", "Is a multiple of", ">=" }, SelectedIndex = (int)(settings.HitCount?.Kind ?? 0) };
			var hitCount = new TextBox { Text = (settings.HitCount?.Count ?? 1).ToString() };
			DialogControls.AddRow(hitCountGrid, "Compare", hitCountKind);
			DialogControls.AddRow(hitCountGrid, "Hit count", hitCount);

			var (hasFilter, filterGrid) = AddGroup("_Filter", settings.Filter is not null);
			var filter = new TextBox { Text = settings.Filter?.Filter, PlaceholderText = "ThreadName == \"My Thread\" && ProcessId == 1234" };
			DialogControls.AddRow(filterGrid, "Filter", filter);
			DialogControls.AddRow(filterGrid, null, new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12, Text = "Names: MachineName, ProcessId, ProcessName, ThreadId, ThreadName. Combine them with && || ! ( )" });

			var (hasTrace, traceGrid) = AddGroup("_Log a message", settings.Trace is not null);
			var trace = new TextBox { Text = settings.Trace?.Message, PlaceholderText = "x is {x}, called by $CALLER" };
			var traceContinue = new CheckBox { Content = "_Continue execution", IsChecked = settings.Trace?.Continue ?? true };
			DialogControls.AddRow(traceGrid, "Message", trace);
			DialogControls.AddRow(traceGrid, null, new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12, Text = "{expression} is replaced with its value. Keywords: $FUNCTION, $CALLER, $CALLSTACK, $TID, $TNAME, $PID, $PNAME, $ADDRESS" });
			DialogControls.AddRow(traceGrid, null, traceContinue);

			var labels = new TextBox { Text = settings.Labels is null ? string.Empty : string.Join(", ", settings.Labels), PlaceholderText = "Comma separated labels" };
			var labelsGrid = DialogControls.CreateForm();
			DialogControls.AddRow(labelsGrid, "Labels", labels);

			var error = new TextBlock { Foreground = Brushes.Red };
			Content = new StackPanel {
				Margin = new Thickness(12),
				Spacing = 4,
				Children = {
					enabled, hasCondition, conditionGrid, hasHitCount, hitCountGrid, hasFilter, filterGrid, hasTrace, traceGrid, labelsGrid, error,
					DialogControls.CreateButtons(this, "OK", () => {
						int count = 0;
						if (hasHitCount.IsChecked == true && (!int.TryParse(hitCount.Text, out count) || count <= 0)) {
							error.Text = "The hit count must be greater than 0";
							return false;
						}
						if (hasCondition.IsChecked == true && string.IsNullOrWhiteSpace(condition.Text)) {
							error.Text = "The conditional expression is empty";
							return false;
						}
						Settings = new DbgCodeBreakpointSettings {
							IsEnabled = enabled.IsChecked == true,
							Condition = hasCondition.IsChecked == true ? new DbgCodeBreakpointCondition((DbgCodeBreakpointConditionKind)conditionKind.SelectedIndex, condition.Text!.Trim()) : null,
							HitCount = hasHitCount.IsChecked == true ? new DbgCodeBreakpointHitCount((DbgCodeBreakpointHitCountKind)hitCountKind.SelectedIndex, count) : null,
							Filter = hasFilter.IsChecked == true && !string.IsNullOrWhiteSpace(filter.Text) ? new DbgCodeBreakpointFilter(filter.Text.Trim()) : null,
							Trace = hasTrace.IsChecked == true ? new DbgCodeBreakpointTrace(trace.Text ?? string.Empty, traceContinue.IsChecked == true) : null,
							Labels = new ReadOnlyCollection<string>((labels.Text ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)),
						};
						return true;
					}),
				},
			};
		}
	}

	sealed class DebuggerOptionsDialog : DialogWindow {
		static readonly (string? header, string text, Func<DebuggerSettings, bool> get, Action<DebuggerSettings, bool> set, bool windowsOnly)[] options = new (string?, string, Func<DebuggerSettings, bool>, Action<DebuggerSettings, bool>, bool)[] {
			("Debugging", "Break all processes when one process breaks", a => a.BreakAllProcesses, (a, b) => a.BreakAllProcesses = b, false),
			(null, "Ignore break instructions and Debugger.Break() method calls", a => a.IgnoreBreakInstructions, (a, b) => a.IgnoreBreakInstructions = b, false),
			(null, "Ignore unhandled exceptions", a => a.IgnoreUnhandledExceptions, (a, b) => a.IgnoreUnhandledExceptions = b, false),
			(null, "Enable Just My Code debugging", a => a.EnableJustMyCodeDebugging, (a, b) => a.EnableJustMyCodeDebugging = b, false),
			(null, "Step over system modules", a => a.StepOverCodeInSystemModules, (a, b) => a.StepOverCodeInSystemModules = b, false),
			(null, "Step over properties and operators", a => a.StepOverPropertiesAndOperators, (a, b) => a.StepOverPropertiesAndOperators = b, false),
			(null, "Debug async methods like normal methods", a => a.AsyncDebugging, (a, b) => a.AsyncDebugging = b, false),
			(null, "Use modules loaded from memory", a => a.UseMemoryModules, (a, b) => a.UseMemoryModules = b, false),
			(null, "Suppress JIT optimization on module load (system modules)", a => a.SuppressJITOptimization_SystemModules, (a, b) => a.SuppressJITOptimization_SystemModules = b, false),
			(null, "Suppress JIT optimization on module load (program modules)", a => a.SuppressJITOptimization_ProgramModules, (a, b) => a.SuppressJITOptimization_ProgramModules = b, false),
			(null, "Redirect GUI console output to the Output window", a => a.RedirectGuiConsoleOutput, (a, b) => a.RedirectGuiConsoleOutput = b, false),
			(null, "Activate dnSpy when the process breaks", a => a.FocusDebuggerWhenProcessBreaks, (a, b) => a.FocusDebuggerWhenProcessBreaks = b, false),
			(null, "Prevent code from detecting the debugger (managed)", a => a.PreventManagedDebuggerDetection, (a, b) => a.PreventManagedDebuggerDetection = b, false),
			(null, "Prevent code from detecting the debugger (IsDebuggerPresent)", a => a.AntiIsDebuggerPresent, (a, b) => a.AntiIsDebuggerPresent = b, true),
			(null, "Prevent code from detecting the debugger (CheckRemoteDebuggerPresent)", a => a.AntiCheckRemoteDebuggerPresent, (a, b) => a.AntiCheckRemoteDebuggerPresent = b, true),
			("Local Variables", "Show return values in the Locals and Autos windows", a => a.ShowReturnValues, (a, b) => a.ShowReturnValues = b, false),
			(null, "Enable property evaluation and other implicit function calls", a => a.PropertyEvalAndFunctionCalls, (a, b) => a.PropertyEvalAndFunctionCalls = b, false),
			(null, "Call string-conversion function on objects", a => a.UseStringConversionFunction, (a, b) => a.UseStringConversionFunction = b, false),
			(null, "Highlight changed variables", a => a.HighlightChangedVariables, (a, b) => a.HighlightChangedVariables = b, false),
			(null, "Show raw structure of objects", a => a.ShowRawStructureOfObjects, (a, b) => a.ShowRawStructureOfObjects = b, false),
			(null, "Show raw locals", a => a.ShowRawLocals, (a, b) => a.ShowRawLocals = b, false),
			(null, "Show only public members", a => a.ShowOnlyPublicMembers, (a, b) => a.ShowOnlyPublicMembers = b, false),
			(null, "Hide compiler generated members", a => a.HideCompilerGeneratedMembers, (a, b) => a.HideCompilerGeneratedMembers = b, false),
			(null, "Respect attributes that hide members", a => a.RespectHideMemberAttributes, (a, b) => a.RespectHideMemberAttributes = b, false),
			(null, "Hide deprecated members", a => a.HideDeprecatedError, (a, b) => a.HideDeprecatedError = b, false),
			(null, "Show compiler generated variables", a => a.ShowCompilerGeneratedVariables, (a, b) => a.ShowCompilerGeneratedVariables = b, false),
			(null, "Show decompiler generated variables", a => a.ShowDecompilerGeneratedVariables, (a, b) => a.ShowDecompilerGeneratedVariables = b, false),
			(null, "Sort parameters", a => a.SortParameters, (a, b) => a.SortParameters = b, false),
			(null, "Sort locals", a => a.SortLocals, (a, b) => a.SortLocals = b, false),
			(null, "Group parameters and locals together", a => a.GroupParametersAndLocalsTogether, (a, b) => a.GroupParametersAndLocalsTogether = b, false),
			("Numbers and Strings", "Use hexadecimal numbers", a => a.UseHexadecimal, (a, b) => a.UseHexadecimal = b, false),
			(null, "Use digit separators", a => a.UseDigitSeparators, (a, b) => a.UseDigitSeparators = b, false),
			(null, "Show all characters in strings", a => a.FullString, (a, b) => a.FullString = b, false),
		};

		public DebuggerOptionsDialog(DebuggerSettings settings) {
			Title = "Debugger Options";
			Width = 560;
			Height = 600;
			var panel = new StackPanel();
			var checkBoxes = new List<(CheckBox checkBox, Action<DebuggerSettings, bool> set)>();
			foreach (var option in options) {
				if (option.header is not null)
					panel.Children.Add(new TextBlock { Text = option.header, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 2) });
				if (option.windowsOnly && !RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
					continue;
				var checkBox = new CheckBox { Content = option.text, IsChecked = option.get(settings), MinHeight = 26 };
				checkBoxes.Add((checkBox, option.set));
				panel.Children.Add(checkBox);
			}
			var buttons = DialogControls.CreateButtons(this, "OK", () => {
				foreach (var (checkBox, set) in checkBoxes)
					set(settings, checkBox.IsChecked == true);
				return true;
			});
			buttons.Margin = new Thickness(0, 8, 0, 0);
			DockPanel.SetDock(buttons, Dock.Bottom);
			Content = new DockPanel { Margin = new Thickness(12), Children = { buttons, new ScrollViewer { Content = panel } } };
		}
	}
}
