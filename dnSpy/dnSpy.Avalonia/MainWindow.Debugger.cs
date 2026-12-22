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
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using dnlib.DotNet;
using dnSpy.Avalonia.AsmEditor;
using dnSpy.Avalonia.Controls;
using dnSpy.Avalonia.Debugger;
using dnSpy.Avalonia.Dialogs;
using dnSpy.Avalonia.TreeNodes;
using dnSpy.Contracts.Debugger;
using dnSpy.Contracts.Debugger.Breakpoints.Code;
using dnSpy.Contracts.Debugger.CallStack;
using dnSpy.Contracts.Debugger.Code;
using dnSpy.Contracts.Debugger.DotNet;
using dnSpy.Contracts.Debugger.DotNet.Code;
using dnSpy.Contracts.Debugger.DotNet.Metadata;
using dnSpy.Contracts.Debugger.Exceptions;
using dnSpy.Contracts.Debugger.StartDebugging;
using dnSpy.Contracts.Debugger.Steppers;
using dnSpy.Contracts.Decompiler;
using dnSpy.Contracts.Documents.Tabs.DocViewer;
using dnSpy.Contracts.Metadata;
using dnSpy.Contracts.MVVM;
using dnSpy.Debugger.DotNet.Metadata;
using dnSpy.Debugger.Properties;
using dnSpy.Decompiler.Utils;

namespace dnSpy.Avalonia {
	// The debugger: the Debug menu, the breakpoints and the current statement in the code viewers and the tool panels
	// (see the Debugger folder). The debugger's events are raised on its own thread.
	sealed partial class MainWindow {
		DebuggerServices debugger = null!;
		readonly List<DebuggerPanel> debuggerPanels = new List<DebuggerPanel>();
		readonly List<Action> updateDebugMenuItems = new List<Action>();
		readonly ConditionalWeakTable<DocumentViewerContent, MethodDebugService> methodDebugServices = new ConditionalWeakTable<DocumentViewerContent, MethodDebugService>();
		// Options of the files that were debugged in this session
		readonly Dictionary<string, StartDebuggingInfo> startDebuggingInfos = new Dictionary<string, StartDebuggingInfo>(StringComparer.Ordinal);
		StartDebuggingInfo? lastStartDebuggingInfo;
		DebuggerChange pendingDebuggerChanges;
		bool closeWhileDebuggingConfirmed;

		internal DebuggerServices DebuggerServices => debugger;
		internal OutputPanel DebuggerOutput { get; private set; } = null!;
		internal LocalsPanel LocalsPanel { get; private set; } = null!;
		internal AutosPanel AutosPanel { get; private set; } = null!;
		internal WatchPanel[] WatchPanels { get; private set; } = Array.Empty<WatchPanel>();
		internal WatchPanel WatchPanel => WatchPanels[0];
		internal MemoryPanel[] MemoryPanels { get; private set; } = Array.Empty<MemoryPanel>();
		internal ModuleBreakpointsPanel ModuleBreakpointsPanel { get; private set; } = null!;
		internal CallStackPanel CallStackPanel { get; private set; } = null!;
		internal ThreadsPanel ThreadsPanel { get; private set; } = null!;
		internal ModulesPanel ModulesPanel { get; private set; } = null!;
		internal BreakpointsPanel BreakpointsPanel { get; private set; } = null!;
		internal ExceptionSettingsPanel ExceptionSettingsPanel { get; private set; } = null!;
		// Set when the user switches to another thread
		internal bool ShowFirstStatementOnFramesChanged { get; set; }

		DbgManager DbgManager => debugger.DbgManager;
		bool IsPaused => DbgManager.IsDebugging && DbgManager.IsRunning != true;
		bool CanStep => DbgManager.CurrentThread.Current?.Process.State == DbgProcessState.Paused;

		void InitializeDebugger() {
			debugger = host.Debugger;
			debugger.WindowContext.Window = this;
			T Add<T>(T panel) where T : DebuggerPanel {
				debuggerPanels.Add(panel);
				return panel;
			}
			DebuggerOutput = Add(new OutputPanel(this, debugger));
			LocalsPanel = Add(new LocalsPanel(this, debugger));
			AutosPanel = Add(new AutosPanel(this, debugger));
			WatchPanels = Enumerable.Range(0, WatchPanel.Count).Select(a => Add(new WatchPanel(this, debugger, host.SettingsService, a))).ToArray();
			Add(new StaticFieldsPanel(this, debugger));
			CallStackPanel = Add(new CallStackPanel(this, debugger));
			ThreadsPanel = Add(new ThreadsPanel(this, debugger));
			ModulesPanel = Add(new ModulesPanel(this, debugger));
			Add(new ProcessesPanel(this, debugger));
			BreakpointsPanel = Add(new BreakpointsPanel(this, debugger));
			ModuleBreakpointsPanel = Add(new ModuleBreakpointsPanel(this, debugger));
			MemoryPanels = Enumerable.Range(0, MemoryPanel.Count).Select(a => Add(new MemoryPanel(this, debugger, a))).ToArray();
			ExceptionSettingsPanel = Add(new ExceptionSettingsPanel(this, debugger));
			toolTabControl.SelectionChanged += (s, e) => {
				if (e.Source == toolTabControl)
					Dispatcher.UIThread.Post(RefreshActiveDebuggerPanel);
			};
			CreateDebugMenu();
			CreateDebugToolBar();
			InitializeBookmarks();
			AddHandler(KeyDownEvent, Window_DebuggerKeyDown, RoutingStrategies.Tunnel);

			DbgManager.Dispatcher.BeginInvoke(InitializeDebuggerEvents);
		}

		// Debugger thread
		void InitializeDebuggerEvents() {
			var manager = DbgManager;
			debugger.Breakpoints.BreakpointsChanged += (s, e) => OnDebuggerChanged(DebuggerChange.Breakpoints);
			debugger.Breakpoints.BreakpointsModified += (s, e) => OnDebuggerChanged(DebuggerChange.Breakpoints);
			debugger.Breakpoints.BoundBreakpointsMessageChanged += (s, e) => OnDebuggerChanged(DebuggerChange.Breakpoints);
			debugger.HitCounts.HitCountChanged += (s, e) => OnDebuggerChanged(DebuggerChange.Breakpoints);
			debugger.ModuleBreakpoints.BreakpointsChanged += (s, e) => OnDebuggerChanged(DebuggerChange.ModuleBreakpoints);
			debugger.ModuleBreakpoints.BreakpointsModified += (s, e) => OnDebuggerChanged(DebuggerChange.ModuleBreakpoints);
			debugger.ObjectIds.ObjectIdsChanged += (s, e) => OnDebuggerChanged(DebuggerChange.Frames);
			debugger.CallStack.FramesChanged += (s, e) => OnDebuggerChanged(DebuggerChange.Frames);
			debugger.Languages.LanguageChanged += (s, e) => OnDebuggerChanged(DebuggerChange.Frames);
			manager.IsDebuggingChanged += (s, e) => OnDebuggerChanged(DebuggerChange.All & ~DebuggerChange.Exceptions);
			manager.IsRunningChanged += DbgManager_IsRunningChanged;
			manager.ProcessesChanged += DbgManager_ProcessesChanged;
			manager.CurrentThreadChanged += (s, e) => OnDebuggerChanged(DebuggerChange.Threads | DebuggerChange.Processes);
			manager.ProcessPaused += DbgManager_ProcessPaused;
			manager.MessageSetIPComplete += (s, e) => ShowDebuggerError(e.Error);
			manager.MessageUserMessage += (s, e) => ShowDebuggerError(e.Message);
			manager.MessageStepComplete += (s, e) => ShowDebuggerError(e.Error);
			manager.MessageExceptionThrown += DbgManager_MessageExceptionThrown;
			manager.DbgManagerMessage += (s, e) => {
				if (e.MessageKind == PredefinedDbgManagerMessageKinds.ErrorUser)
					ShowDebuggerError(e.Message);
			};
			// The exceptions are read from an XML file when it's created
			debugger.ExceptionSettings.ExceptionsChanged += (s, e) => OnDebuggerChanged(DebuggerChange.Exceptions);
			debugger.ExceptionSettings.ExceptionSettingsModified += (s, e) => OnDebuggerChanged(DebuggerChange.Exceptions);
			// They could've been loaded before the event handlers were added
			OnDebuggerChanged(DebuggerChange.Breakpoints | DebuggerChange.ModuleBreakpoints);
		}

		// Updates the tool panels and the code viewers. Can be called on any thread.
		internal void OnDebuggerChanged(DebuggerChange changes) {
			lock (debuggerPanels) {
				bool isQueued = pendingDebuggerChanges != DebuggerChange.None;
				pendingDebuggerChanges |= changes;
				if (isQueued)
					return;
			}
			Dispatcher.UIThread.Post(() => {
				DebuggerChange allChanges;
				lock (debuggerPanels) {
					allChanges = pendingDebuggerChanges;
					pendingDebuggerChanges = DebuggerChange.None;
				}
				UpdateDebuggerState();
				if ((allChanges & (DebuggerChange.Breakpoints | DebuggerChange.Bookmarks | DebuggerChange.Frames)) != 0) {
					foreach (var tab in documentTabs)
						UpdateCodeMarkers(tab.Viewer);
				}
				if ((allChanges & DebuggerChange.Frames) != 0 && ShowFirstStatementOnFramesChanged && debugger.CallStack.Frames.Frames.Count != 0) {
					ShowFirstStatementOnFramesChanged = false;
					ShowNextStatement();
				}
				foreach (var panel in debuggerPanels) {
					try {
						panel.OnChanged(allChanges);
					}
					catch (Exception ex) {
						OnDebuggerPanelError(panel, ex);
					}
				}
			});
		}

		void RefreshActiveDebuggerPanel() {
			foreach (var panel in debuggerPanels) {
				try {
					panel.RefreshIfActive();
				}
				catch (Exception ex) {
					OnDebuggerPanelError(panel, ex);
				}
			}
		}

		void OnDebuggerPanelError(DebuggerPanel panel, Exception ex) =>
			DebuggerOutput.Write(dnSpy.Contracts.Text.TextColor.Error, $"Couldn't refresh the {panel.Title} window: {ex}{Environment.NewLine}");

		internal void ShowDebuggerPanel(DebuggerPanel panel) {
			ShowToolPanel(panel.TabItem);
			RefreshActiveDebuggerPanel();
		}

		internal void AddWatch(string expression) {
			ShowDebuggerPanel(WatchPanel);
			WatchPanel.Add(expression);
		}

		// Uses the first visible memory window, or the first one
		internal void ShowMemory(DbgProcess process, ulong address, ulong length) {
			var panel = MemoryPanels.FirstOrDefault(a => a.IsActive) ?? MemoryPanels[0];
			ShowDebuggerPanel(panel);
			panel.Show(process, address, length);
		}

		// Menu, toolbar and keyboard shortcuts

		readonly struct DebugCommand {
			public readonly KeyGesture gesture;
			public readonly Func<bool> canExecute;
			public readonly Action execute;
			public DebugCommand(KeyGesture gesture, Func<bool> canExecute, Action execute) {
				this.gesture = gesture;
				this.canExecute = canExecute;
				this.execute = execute;
			}
		}
		readonly List<DebugCommand> debugCommands = new List<DebugCommand>();

		void CreateDebugMenu() {
			var items = debugMenu.Items;
			MenuItem Add(ItemCollection items, string header, string? imageName, string? gestureText, Func<bool> canExecute, Action execute) {
				var gesture = gestureText is null ? null : KeyGesture.Parse(gestureText);
				var menuItem = Table.AddMenuItem(items, header, execute, imageName, gesture);
				updateDebugMenuItems.Add(() => menuItem.IsEnabled = canExecute());
				if (gesture is not null)
					debugCommands.Add(new DebugCommand(gesture, canExecute, execute));
				return menuItem;
			}

			var windows = new MenuItem { Header = "_Windows" };
			MenuItem? group = null;
			foreach (var panel in debuggerPanels) {
				var panelItems = windows.Items;
				// There's more than one Watch and Memory window
				if (panel is WatchPanel || panel is MemoryPanel) {
					var header = panel is WatchPanel ? "Watch" : "Memory";
					if (group?.Header as string != header)
						windows.Items.Add(group = new MenuItem { Header = header, Icon = Table.Image(GetPanelImageName(panel)) });
					panelItems = group!.Items;
				}
				Table.AddMenuItem(panelItems, panel.Title, () => ShowDebuggerPanel(panel), GetPanelImageName(panel));
			}
			Add(windows.Items, "_Disassembly", "DisassemblyWindow", "Ctrl+Alt+D", () => CanShowDisassembly(debugger.CallStack.ActiveFrame), () => ShowDisassembly(debugger.CallStack.ActiveFrame));
			items.Add(windows);
			items.Add(new Separator());
			var start = Add(items, "_Start Debugging...", "Run", "F5", () => !DbgManager.IsDebugging || IsPaused, ContinueOrStartDebugging);
			Add(items, "Start Without Debugging", "RunOutline", "Ctrl+F5", () => GetStartFilename() is not null, StartWithoutDebugging);
			Add(items, "_Continue", "Run", null, () => IsPaused, () => DbgManager.RunAll());
			Add(items, "_Break", "Pause", "Ctrl+Alt+Pause", () => DbgManager.IsDebugging && DbgManager.IsRunning != false, () => DbgManager.BreakAll());
			Add(items, "Stop Debugging", "Stop", "Shift+F5", () => DbgManager.IsDebugging, () => DbgManager.StopDebuggingAll());
			Add(items, "_Detach", null, null, () => DbgManager.IsDebugging, DetachAll);
			Add(items, "_Restart", "Restart", "Ctrl+Shift+F5", () => DbgManager.IsDebugging && DbgManager.CanRestart, () => DbgManager.Restart());
			Add(items, "Attach to _Process...", "Process", "Ctrl+Alt+P", () => true, AttachToProcess);
			items.Add(new Separator());
			Add(items, "Step _Into", "StepInto", "F11", () => CanStep, () => Step(DbgStepKind.StepInto));
			Add(items, "Step _Over", "StepOver", "F10", () => CanStep, () => Step(DbgStepKind.StepOver));
			Add(items, "Step Ou_t", "StepOut", "Shift+F11", () => CanStep, () => Step(DbgStepKind.StepOut));
			Add(items, "Show _Next Statement", "GoToNext", "Alt+Multiply", () => IsPaused, () => ShowNextStatement());
			Add(items, "Set Next Statement", "GoToNextInList", "Ctrl+Shift+F10", CanSetNextStatement, SetNextStatement);
			items.Add(new Separator());
			Add(items, "To_ggle Breakpoint", "ToggleAllBreakpoints", "F9", () => GetToggleBreakpointLocations(CodeViewer, CodeViewer.CaretOffset).Length != 0, () => ToggleBreakpoint(CodeViewer, CodeViewer.CaretOffset));
			Add(items, "Enable/Disable Breakpoint", null, "Ctrl+F9", () => GetBreakpoints(CodeViewer, CodeViewer.CaretOffset).Length != 0, () => ToggleBreakpointsEnabled(GetBreakpoints(CodeViewer, CodeViewer.CaretOffset)));
			Add(items, "Breakpoint Settings...", "Settings", null, () => GetBreakpoints(CodeViewer, CodeViewer.CaretOffset).Length != 0, () => EditBreakpointSettings(GetBreakpoints(CodeViewer, CodeViewer.CaretOffset)));
			Add(items, "Delete A_ll Breakpoints", "ClearBreakpointGroup", "Ctrl+Shift+F9", () => debugger.Breakpoints.VisibleBreakpoints.Any(), DeleteAllBreakpoints);
			Add(items, "Export Breakpoints...", "Save", null, () => debugger.Breakpoints.VisibleBreakpoints.Any(), () => ExportBreakpoints(debugger.Breakpoints.VisibleBreakpoints.ToArray()));
			Add(items, "Import Breakpoints...", "Import", null, () => true, ImportBreakpoints);
			Add(items, "Enable All Breakpoints", "EnableAllBreakpoints", null, () => debugger.Breakpoints.VisibleBreakpoints.Any(a => !a.IsEnabled), () => EnableAllBreakpoints(true));
			Add(items, "Disable All Breakpoints", "DisableAllBreakpoints", null, () => debugger.Breakpoints.VisibleBreakpoints.Any(a => a.IsEnabled), () => EnableAllBreakpoints(false));
			items.Add(new Separator());
			Add(items, "Options...", "Settings", null, () => true, ShowDebuggerOptions);

			debugMenu.SubmenuOpened += (s, e) => {
				if (e.Source != debugMenu)
					return;
				start.IsVisible = !DbgManager.IsDebugging;
				foreach (var update in updateDebugMenuItems)
					update();
			};
		}

		static string GetPanelImageName(DebuggerPanel panel) => panel switch {
			OutputPanel => "Output",
			LocalsPanel _ => "LocalsWindow",
			AutosPanel _ => "AutosWindow",
			WatchPanel _ => "Watch",
			StaticFieldsPanel => "FieldPublic",
			CallStackPanel _ => "CallStackWindow",
			ThreadsPanel _ => "Thread",
			ModulesPanel _ => "ModulesWindow",
			ProcessesPanel => "Process",
			BreakpointsPanel _ => "BreakpointsWindow",
			ModuleBreakpointsPanel _ => "ModulePublic",
			MemoryPanel => "MemoryWindow",
			_ => "ExceptionSettings",
		};

		readonly List<(Button button, Func<bool> isVisible, Func<bool> isEnabled)> debugToolBarButtons = new List<(Button button, Func<bool> isVisible, Func<bool> isEnabled)>();

		void CreateDebugToolBar() {
			void Add(string imageName, string toolTip, Func<bool> isVisible, Func<bool> isEnabled, Action execute) {
				var button = Table.CreateButton(imageName, toolTip, execute);
				debugToolBar.Children.Add(button);
				debugToolBarButtons.Add((button, isVisible, isEnabled));
			}
			Func<bool> isDebugging = () => DbgManager.IsDebugging;
			Add("Run", "Start or continue debugging (F5)", () => true, () => !DbgManager.IsDebugging || IsPaused, ContinueOrStartDebugging);
			Add("Pause", "Break (Ctrl+Alt+Pause)", isDebugging, () => DbgManager.IsRunning != false, () => DbgManager.BreakAll());
			Add("Stop", "Stop debugging (Shift+F5)", isDebugging, isDebugging, () => DbgManager.StopDebuggingAll());
			Add("Restart", "Restart (Ctrl+Shift+F5)", isDebugging, () => DbgManager.CanRestart, () => DbgManager.Restart());
			Add("GoToNext", "Show next statement (Alt+*)", isDebugging, () => IsPaused, () => ShowNextStatement());
			Add("StepInto", "Step into (F11)", isDebugging, () => CanStep, () => Step(DbgStepKind.StepInto));
			Add("StepOver", "Step over (F10)", isDebugging, () => CanStep, () => Step(DbgStepKind.StepOver));
			Add("StepOut", "Step out (Shift+F11)", isDebugging, () => CanStep, () => Step(DbgStepKind.StepOut));
			UpdateDebuggerState();
		}

		// Handled before the text editors get the keys
		void Window_DebuggerKeyDown(object? sender, KeyEventArgs e) {
			foreach (var command in debugCommands) {
				if (!command.gesture.Matches(e))
					continue;
				e.Handled = true;
				if (command.canExecute()) {
					// Some of them show a modal dialog
					Dispatcher.UIThread.Post(command.execute);
				}
				return;
			}
			// F10 and F11 start the program and stop at the entry point if nothing is debugged
			if (!DbgManager.IsDebugging && e.KeyModifiers == KeyModifiers.None && (e.Key == Key.F10 || e.Key == Key.F11)) {
				e.Handled = true;
				Dispatcher.UIThread.Post(() => ShowStartDebuggingDialog(PredefinedBreakKinds.EntryPoint));
			}
		}

		// The debugger's items in the code viewer's context menu. Returns a method that updates them.
		Action AddDebuggerMenuItems(ItemCollection items) {
			var toggle = Table.AddMenuItem(items, "Toggle Breakpoint", () => ToggleBreakpoint(CodeViewer, CodeViewer.CaretOffset), "ToggleAllBreakpoints", new KeyGesture(Key.F9));
			var settings = Table.AddMenuItem(items, "Breakpoint Settings...", () => EditBreakpointSettings(GetBreakpoints(CodeViewer, CodeViewer.CaretOffset)), "Settings");
			var showNext = Table.AddMenuItem(items, "Show Next Statement", () => ShowNextStatement(), "GoToNext");
			var setNext = Table.AddMenuItem(items, "Set Next Statement", SetNextStatement, "GoToNextInList", new KeyGesture(Key.F10, KeyModifiers.Control | KeyModifiers.Shift));
			var disassembly = Table.AddMenuItem(items, "Go to Disassembly", ShowDisassemblyAtCaret, "DisassemblyWindow");
			var bookmark = Table.AddMenuItem(items, "Toggle Bookmark", ToggleBookmark, "Bookmark");
			return () => {
				bookmark.IsEnabled = CreateBookmarkTarget(CodeViewer) is not null;
				disassembly.IsVisible = DbgManager.IsDebugging;
				disassembly.IsEnabled = CanShowDisassemblyAtCaret();
				toggle.IsEnabled = GetToggleBreakpointLocations(CodeViewer, CodeViewer.CaretOffset).Length != 0;
				settings.IsVisible = GetBreakpoints(CodeViewer, CodeViewer.CaretOffset).Length != 0;
				showNext.IsVisible = setNext.IsVisible = DbgManager.IsDebugging;
				showNext.IsEnabled = IsPaused;
				setNext.IsEnabled = CanSetNextStatement();
			};
		}

		// Status

		void UpdateDebuggerState() {
			bool isDebugging = DbgManager.IsDebugging;
			debuggerStatusBar.IsVisible = isDebugging;
			if (!isDebugging)
				debuggerStatusText.Text = null;
			foreach (var (button, isVisible, isEnabled) in debugToolBarButtons) {
				button.IsVisible = isVisible();
				button.IsEnabled = isEnabled();
			}
			UpdateTitle();
		}

		internal string? DebuggerStatusText => debuggerStatusText.Text;

		// Debugger thread
		void DbgManager_IsRunningChanged(object? sender, EventArgs e) {
			var manager = (DbgManager)sender!;
			var status = GetStatusText(manager.IsRunning, manager.CurrentRuntime.Break?.BreakInfos);
			Dispatcher.UIThread.Post(() => debuggerStatusText.Text = DbgManager.IsDebugging ? status : null);
			OnDebuggerChanged(DebuggerChange.Frames | DebuggerChange.Threads | DebuggerChange.Processes);
		}

		// Debugger thread
		void DbgManager_ProcessesChanged(object? sender, DbgCollectionChangedEventArgs<DbgProcess> e) {
			foreach (var process in e.Objects) {
				if (e.Added) {
					process.ThreadsChanged += (s, e2) => OnDebuggerChanged(DebuggerChange.Threads);
					process.RuntimesChanged += (s, e2) => {
						if (e2.Added) {
							foreach (var runtime in e2.Objects)
								runtime.ModulesChanged += (s2, e3) => OnDebuggerChanged(DebuggerChange.Modules);
						}
						OnDebuggerChanged(DebuggerChange.Processes | DebuggerChange.Modules);
					};
				}
			}
			OnDebuggerChanged(DebuggerChange.Processes | DebuggerChange.Threads | DebuggerChange.Modules);
		}

		static string GetStatusText(bool? isRunning, IList<DbgBreakInfo>? breakInfos) {
			if (isRunning != false || breakInfos is null)
				return dnSpy_Debugger_Resources.StatusBar_Running;
			var messages = breakInfos.Where(a => a.Kind == DbgBreakInfoKind.Message).Select(a => a.Data).ToArray();
			if (messages.OfType<DbgMessageExceptionThrownEventArgs>().FirstOrDefault()?.Exception is DbgException ex) {
				var text = ex.IsUnhandled ? dnSpy_Debugger_Resources.Debug_EventDescription_UnhandledException : dnSpy_Debugger_Resources.Debug_EventDescription_Exception;
				text += $" : pid={ex.Process.Id}({ex.Process.Name}), {(ex.Id.HasName ? ex.Id.Name : ex.Id.ToString())}";
				return string.IsNullOrEmpty(ex.Message) ? text : $"{text} : {ex.Message}";
			}
			if (messages.OfType<DbgMessageBoundBreakpointEventArgs>().FirstOrDefault()?.BoundBreakpoint is DbgBoundCodeBreakpoint breakpoint) {
				var text = $"{dnSpy_Debugger_Resources.StatusBar_BreakpointHit} #{breakpoint.Breakpoint.Id} : pid={breakpoint.Process.Id}({breakpoint.Process.Name})";
				if (breakpoint.Module is not null)
					text += $", {breakpoint.Module.Name}";
				if (breakpoint.HasAddress)
					text += $", 0x{breakpoint.Address:X}";
				return text;
			}
			return dnSpy_Debugger_Resources.StatusBar_Ready;
		}

		// Debugger thread
		void DbgManager_MessageExceptionThrown(object? sender, DbgMessageExceptionThrownEventArgs e) {
			if (debugger.Settings.IgnoreUnhandledExceptions || !e.Exception.IsUnhandled)
				return;
			e.Pause = true;
			var ex = e.Exception;
			var sb = new StringBuilder();
			sb.AppendLine(string.Format(dnSpy_Debugger_Resources.UnhandledExceptionMessage_ProcessName_ProcessId, ex.Process.Name, ex.Process.Id));
			sb.AppendLine();
			sb.AppendLine(string.Format(dnSpy_Debugger_Resources.ExceptionName, debugger.ExceptionFormatter.ToString(ex.Id)));
			sb.AppendLine();
			sb.AppendLine(string.Format(dnSpy_Debugger_Resources.ExceptionMessage, ex.Message ?? dnSpy_Debugger_Resources.ExceptionMessageIsNull));
			ShowDebuggerError(sb.ToString());
		}

		// Any thread
		void ShowDebuggerError(string? message) {
			if (string.IsNullOrEmpty(message))
				return;
			Dispatcher.UIThread.Post(() => {
				Activate();
				_ = MessageBox.ShowAsync(this, message, "dnSpy");
			});
		}

		// Starting, attaching

		string? GetStartFilename() {
			var filename = treeView.SelectedItem is TreeNode node && GetRootNode(node) is DocumentNode docNode ? docNode.Document.Filename : null;
			return !string.IsNullOrEmpty(filename) && File.Exists(filename) ? filename : null;
		}

		void ContinueOrStartDebugging() {
			if (IsPaused)
				DbgManager.RunAll();
			else if (!DbgManager.IsDebugging)
				ShowStartDebuggingDialog(null);
		}

		// Gets the options to show in the dialog
		internal StartDebuggingInfo CreateStartDebuggingInfo(string? filename, string? breakKind) {
			StartDebuggingInfo info;
			if (filename is not null && startDebuggingInfos.TryGetValue(filename, out var oldInfo))
				info = oldInfo.Clone();
			else {
				DebugEngineKind? kind = null;
				if (filename is not null) {
					foreach (var lz in debugger.EngineGuidProviders) {
						if (lz.Value.GetEngineGuid(filename) is not Guid guid)
							continue;
						if (guid == PredefinedGenericDebugEngineGuids.DotNet)
							kind = DebugEngineKind.DotNet;
						else if (guid == PredefinedGenericDebugEngineGuids.DotNetUnity)
							kind = DebugEngineKind.Unity;
						else if (guid == PredefinedGenericDebugEngineGuids.DotNetFramework)
							kind = OperatingSystem.IsWindows() && lastStartDebuggingInfo?.Kind != DebugEngineKind.Mono ? DebugEngineKind.DotNetFramework : DebugEngineKind.Mono;
						else
							continue;
						break;
					}
				}
				// If a library is selected, debug the last program again
				if (lastStartDebuggingInfo is not null && (filename is null || kind is null || !IsExecutable(filename)))
					info = lastStartDebuggingInfo.Clone();
				else {
					info = new StartDebuggingInfo { Kind = kind ?? DebugEngineKind.DotNet };
					if (filename is not null && IsExecutable(filename))
						info.SetFilename(filename);
				}
			}
			if (breakKind is not null)
				info.BreakKind = breakKind;
			return info;
		}

		bool IsExecutable(string filename) {
			var module = host.DocumentService.GetDocuments().FirstOrDefault(a => a.Filename == filename)?.ModuleDef;
			if (module is not null)
				return module.EntryPoint is not null;
			// An app host
			return File.Exists(Path.ChangeExtension(filename, "dll")) || File.Exists(filename + ".dll");
		}

		void ShowStartDebuggingDialog(string? breakKind) {
			var dialog = new StartDebuggingDialog(CreateStartDebuggingInfo(GetStartFilename(), breakKind));
			if (!dialog.ShowModal(this))
				return;
			var info = dialog.Info;
			lastStartDebuggingInfo = info;
			if (!info.IsConnect)
				startDebuggingInfos[info.Filename] = info;
			StartDebugging(info);
		}

		internal void StartDebugging(StartDebuggingInfo info) {
			if (debugger.Settings.AutoOpenLocalsWindow && !debuggerPanels.Any(a => a.IsActive))
				ShowDebuggerPanel(LocalsPanel);
			var error = DbgManager.Start(info.CreateOptions());
			if (error is not null)
				ShowDebuggerError(error);
		}

		async void StartWithoutDebugging() {
			var filename = GetStartFilename();
			if (filename is null)
				return;
			var info = CreateStartDebuggingInfo(filename, null);
			var startInfo = new ProcessStartInfo { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(filename) };
			switch (info.Kind) {
			case DebugEngineKind.DotNet when info.Filename == filename && info.UseHost:
				startInfo.FileName = info.Host.Length == 0 ? "dotnet" : info.Host;
				startInfo.ArgumentList.Add(filename);
				break;
			case DebugEngineKind.Mono when !OperatingSystem.IsWindows():
				startInfo.FileName = info.MonoPath.Length == 0 ? "mono" : info.MonoPath;
				startInfo.ArgumentList.Add(filename);
				break;
			default:
				startInfo.FileName = filename;
				break;
			}
			try {
				Process.Start(startInfo)?.Dispose();
			}
			catch (Exception ex) {
				await MessageBox.ShowAsync(this, $"Couldn't start '{filename}'\n\n{ex.Message}", "dnSpy");
			}
		}

		internal void AttachToProcess() {
			var dialog = new AttachToProcessDialog(debugger);
			if (!dialog.ShowModal(this))
				return;
			if (debugger.Settings.AutoOpenLocalsWindow && !debuggerPanels.Any(a => a.IsActive))
				ShowDebuggerPanel(LocalsPanel);
			foreach (var process in dialog.SelectedProcesses)
				process.Attach();
		}

		async void DetachAll() {
			if (!DbgManager.CanDetachWithoutTerminating && await MessageBox.ShowAsync(this, dnSpy_Debugger_Resources.DetachingWillCauseTerminationOfDebuggeeProcess, "dnSpy", MessageBoxButtons.YesNo) != MessageBoxResult.Yes)
				return;
			DbgManager.DetachAll();
		}

		void ShowDebuggerOptions() {
			if (new DebuggerOptionsDialog(debugger.Settings).ShowModal(this))
				OnDebuggerChanged(DebuggerChange.All);
		}

		// Returns true if the window can't be closed yet
		bool ConfirmCloseWhileDebugging() {
			if (closeWhileDebuggingConfirmed || !DbgManager.IsDebugging)
				return false;
			Dispatcher.UIThread.Post(async () => {
				if (await MessageBox.ShowAsync(this, dnSpy_Debugger_Resources.AskAppWindowClosingStopDebugging, "dnSpy", MessageBoxButtons.YesNo) != MessageBoxResult.Yes)
					return;
				DbgManager.StopDebuggingAll();
				// Wait for the processes to be terminated or detached
				for (int i = 0; i < 50 && DbgManager.IsDebugging; i++)
					await Task.Delay(100);
				closeWhileDebuggingConfirmed = true;
				Close();
			});
			return true;
		}

		// Stepping

		sealed class StepperState : IDisposable {
			DbgStepper? activeStepper;

			// An old stepper is still active if eg. a breakpoint was hit before it completed
			public void SetStepper(DbgStepper stepper) {
				var oldStepper = activeStepper;
				activeStepper = stepper;
				oldStepper?.Cancel();
				oldStepper?.Close();
			}

			public void OnClosed(DbgStepper stepper) {
				if (activeStepper == stepper)
					activeStepper = null;
			}

			public void Dispose() {
				activeStepper?.Close();
				activeStepper = null;
			}
		}

		internal void Step(DbgStepKind kind) {
			var thread = DbgManager.CurrentThread.Current;
			if (thread is null || !CanStep)
				return;
			var state = thread.Runtime.GetOrCreateData<StepperState>();
			var stepper = thread.CreateStepper();
			state.SetStepper(stepper);
			stepper.Closed += (s, e) => Dispatcher.UIThread.Post(() => state.OnClosed(stepper));
			stepper.Step(kind, autoClose: true);
		}

		bool CanSetNextStatement() => CanStep && FindStatements(CodeViewer, CodeViewer.CaretOffset).Length != 0;

		internal void SetNextStatement() {
			var thread = DbgManager.CurrentThread.Current;
			if (thread is null || !CanStep)
				return;
			var locations = CreateLocations(FindStatements(CodeViewer, CodeViewer.CaretOffset));
			if (locations.Length == 0)
				return;
			thread.SetIP(locations.FirstOrDefault(thread.CanSetIP) ?? locations[0]);
			DbgManager.Close(locations);
		}

		// Navigation

		// Debugger thread
		void DbgManager_ProcessPaused(object? sender, ProcessPausedEventArgs e) => Dispatcher.UIThread.Post(() => {
			ShowNextStatement();
			if (debugger.Settings.FocusDebuggerWhenProcessBreaks)
				Activate();
		});

		// Shows the first frame that has a location
		internal bool ShowNextStatement() {
			var frames = debugger.CallStack.Frames.Frames;
			for (int i = 0; i < frames.Count; i++) {
				if (!frames[i].IsClosed && frames[i].Location is IDbgDotNetCodeLocation location) {
					debugger.CallStack.ActiveFrameIndex = i;
					GoToCodeLocation(location, newTab: false);
					return true;
				}
			}
			return false;
		}

		static uint? GetCodeOffset(IDbgDotNetCodeLocation location, MethodDebugInfo? debugInfo) {
			switch (location.ILOffsetMapping) {
			case DbgILOffsetMapping.Prolog:
				return 0;
			case DbgILOffsetMapping.Epilog:
				return debugInfo?.Statements.Length > 0 ? debugInfo.Statements.Max(a => a.ILSpan.End) - 1 : null;
			default:
				return location.Offset;
			}
		}

		static SourceStatement? FindStatement(MethodDebugService service, IDbgDotNetCodeLocation location) {
			var debugInfo = service.TryGetMethodDebugInfo(new ModuleTokenId(location.Module, location.Token));
			return debugInfo is not null && GetCodeOffset(location, debugInfo) is uint offset ? debugInfo.GetSourceStatementByCodeOffset(offset) : null;
		}

		internal void GoToCodeLocation(IDbgDotNetCodeLocation location, bool newTab) {
			var service = GetMethodDebugService(CodeViewer);
			// The method is often shown in the active tab. If it's being decompiled, the new content is needed.
			if (!newTab && service is not null && activeTab.DecompileCancellation is null && FindStatement(service, location) is SourceStatement statement) {
				ActivateTab(activeTab);
				CodeViewer.MoveCaret(statement.TextSpan.Start);
				CodeViewer.Focus();
				return;
			}
			GoToCodeLocation(location, newTab, canReadMemory: true);
		}

		void GoToCodeLocation(IDbgDotNetCodeLocation location, bool newTab, bool canReadMemory) {
			var module = location.DbgModule is DbgModule dbgModule && !dbgModule.IsClosed ?
				debugger.Metadata.TryGetMetadata(dbgModule, DbgLoadModuleOptions.AutoLoaded) :
				debugger.Metadata.TryGetMetadata(location.Module, DbgLoadModuleOptions.AutoLoaded);
			if (module?.ResolveToken(location.Token) is not MethodDef method)
				return;
			treeModel.SyncWithDocumentService();
			// The statements of async methods and iterators are in the method that created the state machine
			TreeNode? node = null;
			if (StateMachineHelpers.TryGetKickoffMethod(method, out var kickoffMethod) && host.DecompilerService.Decompiler.GenericGuid != DecompilerConstants.LANGUAGE_IL)
				node = treeModel.FindNode(kickoffMethod);
			node ??= treeModel.FindNode(method);
			// Eg. a hidden compiler generated method
			node ??= treeModel.FindNode(method.DeclaringType);
			if (node is null)
				return;
			ShowNode(node, newTab, viewer => {
				if (GetMethodDebugService(viewer) is not MethodDebugService service)
					return false;
				if (FindStatement(service, location) is SourceStatement statement) {
					viewer.MoveCaret(statement.TextSpan.Start);
					return true;
				}
				// The method on disk could be encrypted, show the method in memory
				if (canReadMemory && location.ILOffsetMapping != DbgILOffsetMapping.Prolog && location.ILOffsetMapping != DbgILOffsetMapping.Epilog &&
					location.DbgModule is DbgModule dbgModule && !dbgModule.IsClosed && !dbgModule.IsDynamic && method.Body is not null && !method.Body.Instructions.Any(a => a.Offset == location.Offset)) {
					Dispatcher.UIThread.Post(() => ShowMethodInMemory(location, dbgModule, module));
				}
				return false;
			});
		}

		void ShowMethodInMemory(IDbgDotNetCodeLocation location, DbgModule dbgModule, ModuleDef module) {
			if (dbgModule.IsClosed)
				return;
			if (FindDocument(module) is MemoryModuleDefDocument document)
				document.UpdateMemory();
			else if (debugger.Metadata.TryGetMetadata(dbgModule, DbgLoadModuleOptions.ForceMemory | DbgLoadModuleOptions.AutoLoaded) is null)
				return;
			GoToCodeLocation(location, newTab: false, canReadMemory: false);
		}

		internal async void OpenDebuggedModule(DbgModule module, bool fromMemory, bool newTab) {
			if (module.IsClosed)
				return;
			if (module.IsDynamic && module.Process.State != DbgProcessState.Paused) {
				await MessageBox.ShowAsync(this, "You must break the process before you can load dynamic modules", "dnSpy");
				return;
			}
			ModuleDef? md = null;
			if (module.IsDotNetModule())
				md = debugger.Metadata.TryGetMetadata(module, fromMemory ? DbgLoadModuleOptions.ForceMemory : DbgLoadModuleOptions.None);
			if (md is null) {
				await MessageBox.ShowAsync(this, "Failed to obtain valid in-memory metadata for the module", "dnSpy");
				return;
			}
			treeModel.SyncWithDocumentService();
			if (treeModel.FindNode(md) is TreeNode node)
				ShowNode(node, newTab, null);
		}

		// Shows the new types and decompiles the code again. Called when a dynamic module has new types or if the
		// memory of an in-memory module was read again.
		internal void RefreshModules(ModuleDef[] modules) {
			treeModel.SyncWithDocumentService();
			var roots = modules.Select(a => treeModel.FindNode(a)).OfType<TreeNode>().Select(GetRootNode).OfType<DocumentNode>().Distinct().ToArray();
			foreach (var root in roots)
				root.ReloadChildren();
			foreach (var tab in documentTabs.ToArray()) {
				if (tab.Node is null || (GetRootNode(tab.Node) is DocumentNode root && !roots.Contains(root)))
					continue;
				if (IsInTree(tab.Node))
					Decompile(tab, tab.Node, tab.Viewer.CaretOffset);
				else
					CloseDocumentTab(tab);
			}
		}

		// Breakpoints and markers

		internal MethodDebugService? GetMethodDebugService(CodeViewer viewer) =>
			viewer.Content is DocumentViewerContent content ? methodDebugServices.GetValue(content, a => new MethodDebugService(a, debugger.ModuleIdProvider)) : null;

		void InitializeCodeViewerDebugger(CodeViewer viewer) {
			viewer.ContentChanged += (s, e) => UpdateCodeMarkers(viewer);
			viewer.GlyphMargin.LineClicked += (offset, markers) => {
				if (markers.Length != 0)
					ToggleBreakpoints(markers.Select(a => a.Breakpoint!).ToArray());
				else
					ToggleBreakpoint(viewer, offset);
			};
			viewer.GlyphMargin.ContextMenuRequested += (offset, markers) => {
				var breakpoints = markers.Select(a => a.Breakpoint!).ToArray();
				var menu = new ContextMenu();
				if (breakpoints.Length == 0)
					Table.AddMenuItem(menu.Items, "_Add Breakpoint", () => ToggleBreakpoint(viewer, offset), "BreakpointEnabled").IsEnabled = FindStatements(viewer, offset).Length != 0;
				else {
					Table.AddMenuItem(menu.Items, "_Delete Breakpoint", () => debugger.Breakpoints.Remove(breakpoints), "DeleteBreakpoint");
					Table.AddMenuItem(menu.Items, breakpoints.All(a => a.IsEnabled) ? "D_isable Breakpoint" : "_Enable Breakpoint", () => ToggleBreakpointsEnabled(breakpoints));
					Table.AddMenuItem(menu.Items, "_Settings...", () => EditBreakpointSettings(breakpoints), "Settings");
				}
				menu.Open(viewer.GlyphMargin);
			};
		}

		void UpdateCodeMarkers(CodeViewer viewer) {
			// It's called by the constructor
			if (debugger is null || bookmarkServices is null)
				return;
			var service = GetMethodDebugService(viewer);
			var markers = new List<CodeMarker>();
			if (service is not null) {
				// The others are drawn on top of the bookmarks
				AddBookmarkMarkers(viewer, service, markers);
				foreach (var breakpoint in debugger.Breakpoints.VisibleBreakpoints) {
					if (!breakpoint.IsClosed && breakpoint.Location is IDbgDotNetCodeLocation location && FindStatement(service, location) is SourceStatement statement)
						markers.Add(CodeMarker.Create(statement.TextSpan, breakpoint));
				}
				var info = debugger.CallStack.Frames;
				void AddFrame(int index, string imageName, string name) {
					var frame = info.Frames[index];
					if (!frame.IsClosed && frame.Location is IDbgDotNetCodeLocation location && FindStatement(service, location) is SourceStatement statement)
						markers.Add(new CodeMarker(statement.TextSpan, imageName, name, name + "marker", null));
				}
				if (info.ActiveFrameIndex > 0 && info.ActiveFrameIndex < info.Frames.Count)
					AddFrame(info.ActiveFrameIndex, "CallReturnInstructionPointer", "callreturn");
				if (info.Frames.Count != 0)
					AddFrame(0, "CurrentInstructionPointer", "currentstatement");
			}
			if (markers.Count != 0 || viewer.Markers.Length != 0)
				viewer.Markers = markers.ToArray();
		}

		MethodStatement[] FindStatements(CodeViewer viewer, int offset) => GetMethodDebugService(viewer)?.FindByTextPosition(offset) ?? Array.Empty<MethodStatement>();

		DbgCodeLocation[] CreateLocations(MethodStatement[] statements) =>
			statements.Select(a => (DbgCodeLocation)debugger.CodeLocationFactory.Create(debugger.ModuleIdProvider.Create(a.Method.Module), a.Method.MDToken.Raw, a.Statement.ILSpan.Start)).ToArray();

		// The breakpoints of the statement that the breakpoint commands use
		internal DbgCodeBreakpoint[] GetBreakpoints(CodeViewer viewer, int offset) {
			var statements = FindStatements(viewer, offset);
			if (statements.Length == 0)
				return Array.Empty<DbgCodeBreakpoint>();
			var span = statements[0].Statement.TextSpan;
			return viewer.Markers.Where(a => a.Breakpoint is not null && !a.Breakpoint.IsClosed && a.Span == span).Select(a => a.Breakpoint!).ToArray();
		}

		MethodStatement[] GetToggleBreakpointLocations(CodeViewer viewer, int offset) => FindStatements(viewer, offset);

		internal void ToggleBreakpoint(CodeViewer viewer, int offset) {
			var breakpoints = GetBreakpoints(viewer, offset);
			if (breakpoints.Length != 0) {
				ToggleBreakpoints(breakpoints);
				return;
			}
			var locations = CreateLocations(FindStatements(viewer, offset));
			if (locations.Length != 0)
				debugger.Breakpoints.Add(locations.Select(a => new DbgCodeBreakpointInfo(a, new DbgCodeBreakpointSettings { IsEnabled = true })).ToArray());
		}

		// Disabled breakpoints are enabled, enabled breakpoints are deleted
		void ToggleBreakpoints(DbgCodeBreakpoint[] breakpoints) {
			if (breakpoints.All(a => a.IsEnabled))
				debugger.Breakpoints.Remove(breakpoints);
			else
				SetBreakpointsEnabled(breakpoints, true);
		}

		internal void ToggleBreakpointsEnabled(DbgCodeBreakpoint[] breakpoints) {
			if (breakpoints.Length != 0)
				SetBreakpointsEnabled(breakpoints, !breakpoints.All(a => a.IsEnabled));
		}

		void SetBreakpointsEnabled(IEnumerable<DbgCodeBreakpoint> breakpoints, bool enable) =>
			debugger.Breakpoints.Modify(breakpoints.Where(a => a.IsEnabled != enable).Select(a => {
				var settings = a.Settings;
				settings.IsEnabled = enable;
				return new DbgCodeBreakpointAndSettings(a, settings);
			}).ToArray());

		internal void EnableAllBreakpoints(bool enable) => SetBreakpointsEnabled(debugger.Breakpoints.VisibleBreakpoints, enable);

		internal async void DeleteAllBreakpoints() {
			if (debugger.Breakpoints.VisibleBreakpoints.Any() && await MessageBox.ShowAsync(this, dnSpy_Debugger_Resources.AskDeleteAllBreakpoints, "dnSpy", MessageBoxButtons.YesNo) == MessageBoxResult.Yes)
				debugger.Breakpoints.Clear();
		}

		internal void ExportBreakpoints(DbgCodeBreakpoint[] breakpoints) {
			if (breakpoints.Length != 0 && DialogUtils.PickSaveFilename(this, "breakpoints.xml", "xml", PickFilenameConstants.XmlFilenameFilter) is string filename)
				ShowErrorIfFailed(() => debugger.BreakpointsPersistence.Export(filename, breakpoints));
		}

		internal void ImportBreakpoints() {
			if (DialogUtils.PickOpenFilename(this, PickFilenameConstants.XmlFilenameFilter) is string filename)
				ImportBreakpoints(filename);
		}

		internal bool ImportBreakpoints(string filename) =>
			ShowErrorIfFailed(() => debugger.Breakpoints.Add(debugger.BreakpointsPersistence.ReadExportedFile(filename)));

		internal void EditBreakpointSettings(DbgCodeBreakpoint[] breakpoints) {
			if (breakpoints.Length == 0)
				return;
			var dialog = new BreakpointSettingsDialog(breakpoints[0].Settings);
			if (dialog.ShowModal(this))
				debugger.Breakpoints.Modify(breakpoints.Where(a => !a.IsClosed).Select(a => new DbgCodeBreakpointAndSettings(a, dialog.Settings)).ToArray());
		}
	}
}
