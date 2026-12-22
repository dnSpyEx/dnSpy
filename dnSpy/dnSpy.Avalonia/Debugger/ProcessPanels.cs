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
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using dnSpy.Avalonia.Controls;
using dnSpy.Contracts.Debugger;
using dnSpy.Contracts.Debugger.Breakpoints.Modules;
using dnSpy.Contracts.Debugger.CallStack;
using dnSpy.Contracts.Debugger.DotNet;
using dnSpy.Contracts.Debugger.DotNet.Code;
using dnSpy.Contracts.Debugger.Evaluation;

namespace dnSpy.Avalonia.Debugger {
	static class FrameFormatter {
		public const DbgStackFrameFormatterOptions DefaultOptions =
			DbgStackFrameFormatterOptions.ModuleNames | DbgStackFrameFormatterOptions.ParameterTypes | DbgStackFrameFormatterOptions.ParameterNames |
			DbgStackFrameFormatterOptions.DeclaringTypes | DbgStackFrameFormatterOptions.Namespaces | DbgStackFrameFormatterOptions.IntrinsicTypeKeywords |
			DbgStackFrameFormatterOptions.IP;

		public static ColoredText Format(DebuggerServices services, DbgStackFrame frame, DbgStackFrameFormatterOptions options) {
			var writer = new DbgColoredTextWriter();
			DbgEvaluationContext? context = null;
			try {
				var language = services.Languages.GetCurrentLanguage(frame.Runtime.RuntimeKindGuid);
				context = language.CreateContext(frame, DbgEvaluationContextOptions.NoMethodBody);
				if (!services.Settings.UseHexadecimal)
					options |= DbgStackFrameFormatterOptions.Decimal;
				language.Formatter.FormatFrame(new DbgEvaluationInfo(context, frame), writer, options, services.Settings.UseHexadecimal ? DbgValueFormatterOptions.None : DbgValueFormatterOptions.Decimal, null);
			}
			catch (Exception ex) when (frame.IsClosed || frame.Runtime.IsClosed) {
				// The process was continued or terminated
				_ = ex;
			}
			finally {
				context?.Close();
			}
			return writer.Text;
		}
	}

	sealed class CallStackPanel : DebuggerPanel {
		public override DebuggerChange Changes => DebuggerChange.Frames;

		internal sealed class Row {
			public int Index { get; }
			public DbgStackFrame? Frame { get; }
			public string? ImageName { get; }
			public ColoredText Text { get; }
			public Row(int index, DbgStackFrame? frame, string? imageName, ColoredText text) {
				Index = index;
				Frame = frame;
				ImageName = imageName;
				Text = text;
			}
		}

		Table table = null!;
		internal IReadOnlyList<Row> Rows { get; private set; } = Array.Empty<Row>();

		public CallStackPanel(MainWindow window, DebuggerServices services) : base(window, services, "Call Stack") { }

		protected override Control CreateContent() {
			table = new Table(new[] { new TableColumn(string.Empty, 22), new TableColumn("Name", 900) }, item => {
				var row = (Row)item;
				return new[] { Table.Image(row.ImageName), Table.Text(row.Text) };
			});
			table.ItemActivated += item => Activate((Row)item, newTab: false);
			var menu = new ContextMenu();
			var goTo = Table.AddMenuItem(menu.Items, "_Go to Code", () => ActivateSelected(false), "GoToSourceCode", new KeyGesture(Key.Enter));
			var goToNewTab = Table.AddMenuItem(menu.Items, "Go to Code (New _Tab)", () => ActivateSelected(true));
			var disassembly = Table.AddMenuItem(menu.Items, "Go to _Disassembly", () => Window.ShowDisassembly((table.List.SelectedItem as Row)?.Frame), "DisassemblyWindow");
			menu.Items.Add(new Separator());
			var copy = Table.AddMenuItem(menu.Items, "_Copy", Copy, "Copy", CopyGesture);
			menu.Opening += (s, e) => {
				goTo.IsEnabled = goToNewTab.IsEnabled = copy.IsEnabled = table.List.SelectedItem is Row;
				disassembly.IsEnabled = Window.CanShowDisassembly((table.List.SelectedItem as Row)?.Frame);
			};
			table.List.ContextMenu = menu;
			table.List.KeyDown += (s, e) => {
				if (CopyGesture.Matches(e)) {
					Copy();
					e.Handled = true;
				}
			};
			return table;
		}

		void Copy() => CopyToClipboard(string.Join(Environment.NewLine, table.GetSelectedItems<Row>().OrderBy(a => a.Index).Select(a => a.Text.ToString())));

		void ActivateSelected(bool newTab) {
			if (table.List.SelectedItem is Row row)
				Activate(row, newTab);
		}

		internal void Activate(Row row, bool newTab) {
			if (row.Frame is null || row.Frame.IsClosed)
				return;
			Services.CallStack.ActiveFrameIndex = row.Index;
			if (row.Frame.Location is IDbgDotNetCodeLocation location)
				Window.GoToCodeLocation(location, newTab);
		}

		protected override void Refresh() {
			var info = Services.CallStack.Frames;
			var rows = new List<Row>(info.Frames.Count + 1);
			for (int i = 0; i < info.Frames.Count; i++) {
				var frame = info.Frames[i];
				if (frame.IsClosed)
					break;
				var imageName = i == 0 ? "CurrentInstructionPointer" : i == info.ActiveFrameIndex ? "CallReturnInstructionPointer" : null;
				rows.Add(new Row(i, frame, imageName, FrameFormatter.Format(Services, frame, FrameFormatter.DefaultOptions)));
			}
			if (info.FramesTruncated) {
				var text = new ColoredText();
				text.Write(dnSpy.Contracts.Text.TextColor.Error, $"The maximum number of stack frames supported by dnSpy has been exceeded ({info.Frames.Count})");
				rows.Add(new Row(rows.Count, null, "StatusError", text));
			}
			Rows = rows;
			table.SetItems(rows, a => a.Frame);
		}
	}

	sealed class ThreadsPanel : DebuggerPanel {
		public override DebuggerChange Changes => DebuggerChange.Threads | DebuggerChange.Frames;

		internal sealed class Row {
			public DbgThread Thread { get; }
			public bool IsCurrent { get; }
			public ColoredText? Location { get; }
			public Row(DbgThread thread, bool isCurrent, ColoredText? location) {
				Thread = thread;
				IsCurrent = isCurrent;
				Location = location;
			}
		}

		Table table = null!;
		internal IReadOnlyList<Row> Rows { get; private set; } = Array.Empty<Row>();

		public ThreadsPanel(MainWindow window, DebuggerServices services) : base(window, services, "Threads") { }

		protected override Control CreateContent() {
			table = new Table(new[] {
				new TableColumn(string.Empty, 22), new TableColumn("ID", 80), new TableColumn("Managed ID", 80), new TableColumn("Category", 130), new TableColumn("Name", 180),
				new TableColumn("Location", 500), new TableColumn("Suspended", 70), new TableColumn("State", 160), new TableColumn("Process", 160),
			}, item => {
				var row = (Row)item;
				var thread = row.Thread;
				return new[] {
					Table.Image(row.IsCurrent ? "CurrentInstructionPointer" : null),
					Table.Text(thread.Id.ToString()),
					Table.Text(thread.ManagedId?.ToString()),
					Table.Text(GetKind(thread.Kind)),
					Table.Text(thread.UIName),
					Table.Text(row.Location),
					Table.Text(thread.SuspendedCount.ToString()),
					Table.Text(string.Join(", ", thread.State.Select(a => a.LocalizedState))),
					Table.Text($"[{thread.Process.Id}] {thread.Process.Name}"),
				};
			});
			table.ItemActivated += item => Activate((Row)item);
			var menu = new ContextMenu();
			var switchTo = Table.AddMenuItem(menu.Items, "_Switch to Thread", () => {
				if (table.List.SelectedItem is Row row)
					Activate(row);
			}, "Thread", new KeyGesture(Key.Enter));
			menu.Items.Add(new Separator());
			var rename = Table.AddMenuItem(menu.Items, "_Rename...", async () => {
				if (table.List.SelectedItem is not Row row)
					return;
				var name = await Dialogs.InputBox.ShowAsync(Window, "Rename Thread", "Name", row.Thread.UIName);
				if (name is not null && !row.Thread.IsClosed) {
					row.Thread.UIName = name;
					Window.OnDebuggerChanged(DebuggerChange.Threads);
				}
			});
			var freeze = Table.AddMenuItem(menu.Items, "_Freeze", () => SetFrozen(true), "Pause");
			var thaw = Table.AddMenuItem(menu.Items, "T_haw", () => SetFrozen(false), "Run");
			menu.Opening += (s, e) => {
				var rows = table.GetSelectedItems<Row>();
				switchTo.IsEnabled = rename.IsEnabled = rows.Length == 1;
				bool canChange = rows.Length != 0 && rows.All(a => !a.Thread.IsClosed && a.Thread.Process.State == DbgProcessState.Paused);
				freeze.IsEnabled = canChange;
				thaw.IsEnabled = canChange && rows.Any(a => a.Thread.SuspendedCount != 0);
			};
			table.List.ContextMenu = menu;
			return table;
		}

		static string GetKind(string kind) {
			switch (kind) {
			case PredefinedThreadKinds.Main:				return "Main Thread";
			case PredefinedThreadKinds.ThreadPool:			return "Thread Pool";
			case PredefinedThreadKinds.WorkerThread:		return "Worker Thread";
			default:										return kind;
			}
		}

		void SetFrozen(bool freeze) {
			foreach (var row in table.GetSelectedItems<Row>()) {
				if (freeze)
					row.Thread.Freeze();
				else
					row.Thread.Thaw();
			}
			Window.OnDebuggerChanged(DebuggerChange.Threads);
		}

		internal void Activate(Row row) {
			if (row.Thread.IsClosed || row.Thread.Process.State != DbgProcessState.Paused)
				return;
			Window.ShowFirstStatementOnFramesChanged = true;
			Services.DbgManager.CurrentThread.Current = row.Thread;
		}

		protected override void Refresh() {
			var manager = Services.DbgManager;
			var current = manager.CurrentThread.Current;
			Rows = manager.Processes.SelectMany(a => a.Threads).OrderBy(a => a.Process.Id).ThenByDescending(a => a.IsMain).ThenBy(a => a.Id)
				.Select(a => new Row(a, a == current, GetLocation(a))).ToArray();
			table.SetItems(Rows.ToArray(), a => a.Thread);
		}

		ColoredText? GetLocation(DbgThread thread) {
			if (thread.IsClosed || thread.Process.State != DbgProcessState.Paused)
				return null;
			DbgStackFrame? frame = null;
			try {
				frame = thread.GetTopStackFrame();
				return frame is null ? null : FrameFormatter.Format(Services, frame, FrameFormatter.DefaultOptions & ~DbgStackFrameFormatterOptions.IP);
			}
			catch (Exception) when (thread.IsClosed || thread.Runtime.IsClosed) {
				return null;
			}
			finally {
				frame?.Close();
			}
		}
	}

	sealed class ModulesPanel : DebuggerPanel {
		public override DebuggerChange Changes => DebuggerChange.Modules;

		Table table = null!;
		TextBox filter = null!;
		internal IReadOnlyList<DbgModule> Modules { get; private set; } = Array.Empty<DbgModule>();

		public ModulesPanel(MainWindow window, DebuggerServices services) : base(window, services, "Modules") { }

		protected override Control CreateContent() {
			table = new Table(new[] {
				new TableColumn("Name", 240), new TableColumn("Optimized", 75), new TableColumn("Dynamic", 65), new TableColumn("In Memory", 75), new TableColumn("Order", 50),
				new TableColumn("Version", 130), new TableColumn("Timestamp", 140), new TableColumn("Address", 250), new TableColumn("Process", 140), new TableColumn("AppDomain", 140), new TableColumn("Path", 500),
			}, item => {
				var module = (DbgModule)item;
				return new[] {
					Table.Text(module.Name),
					Table.Text(module.IsOptimized is null ? null : YesNo(module.IsOptimized.Value)),
					Table.Text(YesNo(module.IsDynamic)),
					Table.Text(YesNo(module.IsInMemory)),
					Table.Text(module.Order.ToString()),
					Table.Text(module.Version),
					Table.Text(module.Timestamp?.ToLocalTime().ToString("g")),
					Table.Text(module.HasAddress ? $"{module.Address:X8}-{module.Address + module.Size:X8}" : null),
					Table.Text($"[{module.Process.Id}] {module.Process.Name}"),
					Table.Text(module.AppDomain is null ? null : $"[{module.AppDomain.Id}] {module.AppDomain.Name}"),
					Table.Text(module.Filename),
				};
			});
			table.ItemActivated += item => Window.OpenDebuggedModule((DbgModule)item, fromMemory: false, newTab: false);
			var menu = new ContextMenu();
			var open = Table.AddMenuItem(menu.Items, "_Open Module", () => Open(fromMemory: false), "ModulePublic", new KeyGesture(Key.Enter));
			var openMemory = Table.AddMenuItem(menu.Items, "Open Module from _Memory", () => Open(fromMemory: true));
			var showMemory = Table.AddMenuItem(menu.Items, "_Show in Memory Window", () => {
				if (table.List.SelectedItem is DbgModule module && module.HasAddress)
					Window.ShowMemory(module.Process, module.Address, module.Size);
			}, "MemoryWindow");
			var addBreakpoint = Table.AddMenuItem(menu.Items, "Add Module _Breakpoint", () => {
				Services.ModuleBreakpoints.Add(table.GetSelectedItems<DbgModule>().Select(a => new DbgModuleBreakpointSettings { IsEnabled = true, ModuleName = a.Name, IsLoaded = true }).ToArray());
				Window.ShowDebuggerPanel(Window.ModuleBreakpointsPanel);
			}, "BreakpointEnabled");
			menu.Items.Add(new Separator());
			var copyName = Table.AddMenuItem(menu.Items, "_Copy Filename", () => CopyToClipboard(string.Join(Environment.NewLine, table.GetSelectedItems<DbgModule>().Select(a => a.Filename))), "Copy", CopyGesture);
			menu.Opening += (s, e) => {
				var modules = table.GetSelectedItems<DbgModule>();
				open.IsEnabled = modules.Length == 1;
				openMemory.IsEnabled = modules.Length == 1 && !modules[0].IsDynamic;
				showMemory.IsEnabled = modules.Length == 1 && modules[0].HasAddress;
				addBreakpoint.IsEnabled = copyName.IsEnabled = modules.Length != 0;
			};
			table.List.ContextMenu = menu;
			filter = new TextBox { PlaceholderText = "Filter", FontSize = 12, MinHeight = 24, Padding = new global::Avalonia.Thickness(4, 2) };
			filter.TextChanged += (s, e) => Refresh();
			DockPanel.SetDock(filter, Dock.Top);
			return new DockPanel { Children = { filter, table } };
		}

		static string YesNo(bool value) => value ? "Yes" : "No";

		void Open(bool fromMemory) {
			if (table.List.SelectedItem is DbgModule module)
				Window.OpenDebuggedModule(module, fromMemory, newTab: false);
		}

		protected override void Refresh() {
			var text = filter.Text?.Trim() ?? string.Empty;
			Modules = Services.DbgManager.Processes.SelectMany(a => a.Runtimes).SelectMany(a => a.Modules)
				.Where(a => text.Length == 0 || a.Name.Contains(text, StringComparison.OrdinalIgnoreCase) || a.Filename.Contains(text, StringComparison.OrdinalIgnoreCase))
				.OrderBy(a => a.Process.Id).ThenBy(a => a.Order).ToArray();
			table.SetItems(Modules.ToArray(), a => a);
		}
	}

	sealed class ProcessesPanel : DebuggerPanel {
		public override DebuggerChange Changes => DebuggerChange.Processes | DebuggerChange.Frames;

		// The rows are recreated when the state changes
		sealed class Row {
			public DbgProcess Process { get; }
			public Row(DbgProcess process) => Process = process;
		}

		Table table = null!;

		public ProcessesPanel(MainWindow window, DebuggerServices services) : base(window, services, "Processes") { }

		protected override Control CreateContent() {
			table = new Table(new[] {
				new TableColumn(string.Empty, 22), new TableColumn("Name", 200), new TableColumn("ID", 70), new TableColumn("State", 90), new TableColumn("Debugging", 180), new TableColumn("Architecture", 90), new TableColumn("Path", 500),
			}, item => {
				var process = ((Row)item).Process;
				return new[] {
					Table.Image(process == Services.DbgManager.CurrentProcess.Current ? "CurrentInstructionPointer" : null),
					Table.Text(process.Name),
					Table.Text(process.Id.ToString()),
					Table.Text(process.State.ToString()),
					Table.Text(string.Join(", ", process.Debugging)),
					Table.Text(process.Architecture.ToString()),
					Table.Text(process.Filename),
				};
			});
			table.ItemActivated += item => {
				var process = ((Row)item).Process;
				if (!process.IsClosed)
					Services.DbgManager.CurrentProcess.Current = process;
			};
			var menu = new ContextMenu();
			var cont = Table.AddMenuItem(menu.Items, "_Continue", () => ForEach(a => a.Run()), "Run");
			var brk = Table.AddMenuItem(menu.Items, "_Break", () => ForEach(a => a.Break()), "Pause");
			menu.Items.Add(new Separator());
			var detach = Table.AddMenuItem(menu.Items, "_Detach", () => ForEach(a => a.Detach()));
			var terminate = Table.AddMenuItem(menu.Items, "_Terminate", () => ForEach(a => a.Terminate()), "Stop");
			menu.Items.Add(new Separator());
			Table.AddMenuItem(menu.Items, "_Attach to Process...", () => Window.AttachToProcess());
			menu.Opening += (s, e) => {
				var rows = table.GetSelectedItems<Row>();
				cont.IsEnabled = rows.Any(a => a.Process.State == DbgProcessState.Paused);
				brk.IsEnabled = rows.Any(a => a.Process.State == DbgProcessState.Running);
				detach.IsEnabled = terminate.IsEnabled = rows.Any(a => a.Process.State != DbgProcessState.Terminated);
			};
			table.List.ContextMenu = menu;
			return table;
		}

		void ForEach(Action<DbgProcess> action) {
			foreach (var row in table.GetSelectedItems<Row>()) {
				if (!row.Process.IsClosed)
					action(row.Process);
			}
		}

		protected override void Refresh() => table.SetItems(Services.DbgManager.Processes.OrderBy(a => a.Id).Select(a => new Row(a)).ToArray(), a => a.Process);
	}
}
