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
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using dnSpy.Avalonia.Hex;
using dnSpy.Contracts.Debugger;

namespace dnSpy.Avalonia.Debugger {
	// A process' memory. The offsets are addresses. The pages are cached until Invalidate() is called.
	sealed class ProcessMemoryBuffer : HexBuffer {
		const int PageSize = 0x1000;
		const int MaxCachedPages = 0x1000;
		// The value is null if the page isn't readable
		readonly Dictionary<long, byte[]?> pages = new Dictionary<long, byte[]?>();
		volatile bool hasRun;

		public DbgProcess Process { get; }
		// User mode addresses use at most 48 bits
		public override long Length { get; }

		// Raised when the user changed the memory
		public event EventHandler? Written;

		public ProcessMemoryBuffer(DbgProcess process) {
			Process = process;
			Length = process.Bitness == 32 ? 1L << 32 : 1L << 48;
			// Raised on the debugger thread
			process.IsRunningChanged += (s, e) => hasRun = true;
		}

		// Reads the memory again when it's needed
		public void Invalidate() {
			pages.Clear();
			OnChanged();
		}

		byte[]? GetPage(long address) {
			long pageAddress = address & ~(PageSize - 1L);
			if (!pages.TryGetValue(pageAddress, out var page)) {
				if (pages.Count >= MaxCachedPages)
					pages.Clear();
				page = new byte[PageSize];
				if (Process.IsClosed || !Process.TryReadMemory((ulong)pageAddress, page))
					page = null;
				pages.Add(pageAddress, page);
			}
			return page;
		}

		public override byte this[long offset] => GetPage(offset) is byte[] page ? page[(int)(offset & (PageSize - 1))] : (byte)0;
		public override bool IsReadable(long offset) => GetPage(offset) is not null;
		public override bool IsByteModified(long offset) => false;

		public override byte[] Read(long offset, int count) {
			if (offset < 0 || offset > Length)
				throw new ArgumentOutOfRangeException(nameof(offset));
			var result = new byte[(int)Math.Min(count, Length - offset)];
			if (result.Length != 0 && !Process.IsClosed)
				Process.ReadMemory((ulong)offset, result, 0, result.Length);
			return result;
		}

		protected override void WriteCore(long offset, byte[] bytes) {
			if (!Process.IsClosed)
				Process.WriteMemory((ulong)offset, bytes, 0, bytes.Length);
			// Read it again, it's not changed if the memory isn't writable
			pages.Clear();
		}

		// The GC could've moved the objects if the process has been running, so old changes can't be undone
		void ClearOldChanges() {
			if (hasRun) {
				hasRun = false;
				ClearUndo();
			}
		}

		public override void Write(long offset, byte[] bytes, bool merge = false) {
			ClearOldChanges();
			if (Process.IsClosed || offset < 0 || offset >= Length || bytes.Length == 0 || !IsReadable(offset) || !IsReadable(Math.Min(offset + bytes.Length, Length) - 1))
				return;
			base.Write(offset, bytes, merge);
			Written?.Invoke(this, EventArgs.Empty);
		}

		public override long? Undo() => OnUndoRedo(() => base.Undo());
		public override long? Redo() => OnUndoRedo(() => base.Redo());

		long? OnUndoRedo(Func<long?> action) {
			ClearOldChanges();
			var offset = Process.IsClosed ? null : action();
			if (offset is not null)
				Written?.Invoke(this, EventArgs.Empty);
			return offset;
		}
	}

	sealed class MemoryPanel : DebuggerPanel {
		public const int Count = 4;
		public override DebuggerChange Changes => DebuggerChange.Processes | DebuggerChange.Frames;

		TextBox address = null!;
		ComboBox processes = null!;
		TextBlock status = null!;
		bool ignoreProcessChanged;

		internal HexEditor Editor { get; private set; } = null!;
		internal ProcessMemoryBuffer? Buffer => Editor.Document as ProcessMemoryBuffer;

		sealed class ProcessItem {
			public DbgProcess Process { get; }
			public ProcessItem(DbgProcess process) => Process = process;
			public override string ToString() => $"[{Process.Id}] {Process.Name}";
		}

		public MemoryPanel(MainWindow window, DebuggerServices services, int index) : base(window, services, $"Memory {index + 1}") { }

		protected override Control CreateContent() {
			Editor = new HexEditor();
			address = new TextBox { PlaceholderText = "Address", Width = 220, FontSize = 12, MinHeight = 24, Padding = new Thickness(4, 2) };
			address.KeyDown += (s, e) => {
				if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None) {
					GoToAddress(address.Text ?? string.Empty);
					e.Handled = true;
				}
			};
			processes = new ComboBox { FontSize = 12, MinHeight = 24, MinWidth = 200, Padding = new Thickness(4, 2) };
			processes.SelectionChanged += (s, e) => {
				if (!ignoreProcessChanged && processes.SelectedItem is ProcessItem item)
					SetProcess(item.Process);
			};
			status = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0) };
			var toolBar = new StackPanel {
				Orientation = Orientation.Horizontal,
				Spacing = 4,
				Children = { address, processes, Table.CreateButton("Refresh", "Read the memory again", () => Buffer?.Invalidate()), status },
			};
			Editor.CaretMoved += (s, e) => UpdateStatus();
			var scrollBar = new HexScrollBar(Editor);
			DockPanel.SetDock(toolBar, Dock.Top);
			DockPanel.SetDock(scrollBar, Dock.Right);
			UpdateStatus();
			return new DockPanel { Children = { toolBar, scrollBar, Editor } };
		}

		void UpdateStatus() =>
			status.Text = Buffer is null ? "No process is being debugged" :
				Editor.Selection is { } sel ? $"0x{sel.start:X}-0x{sel.end - 1:X} (0x{sel.end - sel.start:X} bytes)" : $"0x{Editor.CaretOffset:X}";

		void SetProcess(DbgProcess? process) {
			if (Buffer?.Process == process)
				return;
			ProcessMemoryBuffer? buffer = null;
			if (process is not null) {
				buffer = new ProcessMemoryBuffer(process);
				// The variables could've been changed
				buffer.Written += (s, e) => Window.OnDebuggerChanged(DebuggerChange.Frames);
			}
			Editor.Document = buffer;
			UpdateStatus();
		}

		protected override void Refresh() {
			var all = Services.DbgManager.Processes.Where(a => !a.IsClosed).OrderBy(a => a.Id).ToArray();
			var process = Buffer?.Process is DbgProcess current && all.Contains(current) ? current : all.FirstOrDefault();
			ignoreProcessChanged = true;
			try {
				var items = all.Select(a => new ProcessItem(a)).ToArray();
				processes.ItemsSource = items;
				processes.SelectedItem = items.FirstOrDefault(a => a.Process == process);
				processes.IsVisible = items.Length > 1;
			}
			finally {
				ignoreProcessChanged = false;
			}
			SetProcess(process);
			Buffer?.Invalidate();
		}

		internal bool GoToAddress(string text) {
			if (Buffer is not ProcessMemoryBuffer buffer)
				return false;
			text = text.Trim().Replace("_", string.Empty);
			ulong value;
			bool ok = text.StartsWith("0n", StringComparison.OrdinalIgnoreCase) ?
				ulong.TryParse(text.AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out value) :
				ulong.TryParse(text.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? text.AsSpan(2) : text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value);
			if (!ok || value >= (ulong)buffer.Length) {
				status.Text = "Invalid address (hexadecimal, or decimal with a 0n prefix)";
				return false;
			}
			Editor.Select((long)value, 1);
			Editor.Focus();
			return true;
		}

		// The panel must be visible
		internal void Show(DbgProcess process, ulong start, ulong length) {
			if (process.IsClosed)
				return;
			SetProcess(process);
			ignoreProcessChanged = true;
			processes.SelectedItem = processes.Items.OfType<ProcessItem>().FirstOrDefault(a => a.Process == process);
			ignoreProcessChanged = false;
			if (start >= (ulong)Buffer!.Length)
				return;
			address.Text = $"0x{start:X}";
			Editor.Select((long)start, (long)Math.Min(length, (ulong)Buffer.Length - start));
			Editor.Focus();
		}
	}
}
