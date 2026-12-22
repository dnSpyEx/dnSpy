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
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Threading;
using dnSpy.Avalonia.Controls;
using dnSpy.Avalonia.Debugger;
using dnSpy.Contracts.Debugger;
using dnSpy.Contracts.Debugger.Breakpoints.Code;
using dnSpy.Contracts.Debugger.CallStack;
using dnSpy.Contracts.Debugger.Disassembly;
using dnSpy.Contracts.Decompiler;
using dnSpy.Contracts.Disassembly.Viewer;
using dnSpy.Contracts.Text;
using dnSpy.Disassembly.Viewer.X86;
using dnSpy.Documents.Tabs.DocViewer;
using Iced.Intel;

namespace dnSpy.Avalonia {
	// The disassembly of methods in the debugged process. Each method is shown in its own tab after the document tabs.
	sealed partial class MainWindow {
		internal sealed class DisassemblyTab {
			public TabItem TabItem { get; }
			public CodeViewer Viewer { get; }
			public DisassemblyContentProvider ContentProvider { get; }
			public DisassemblyTab(TabItem tabItem, CodeViewer viewer, DisassemblyContentProvider contentProvider) {
				TabItem = tabItem;
				Viewer = viewer;
				ContentProvider = contentProvider;
			}
		}

		readonly List<DisassemblyTab> disassemblyTabs = new List<DisassemblyTab>();
		internal IReadOnlyList<DisassemblyTab> DisassemblyTabs => disassemblyTabs;
		DisassemblyTab? GetActiveDisassemblyTab() => disassemblyTabs.FirstOrDefault(a => a.TabItem == tabControl.SelectedItem);

		DbgNativeCodeOptions GetNativeCodeOptions() {
			var settings = debugger.DisassemblySettings;
			var options = DbgNativeCodeOptions.None;
			if (settings.ShowILCode)
				options |= DbgNativeCodeOptions.ShowILCode;
			if (settings.ShowCode)
				options |= DbgNativeCodeOptions.ShowCode;
			return options;
		}

		internal bool CanShowDisassembly(DbgStackFrame? frame) => frame is not null && !frame.IsClosed && debugger.NativeCode.CanGetNativeCode(frame);

		internal void ShowDisassembly(DbgStackFrame? frame) {
			if (frame is null || !CanShowDisassembly(frame))
				return;
			ShowDisassembly(debugger.NativeCode.TryGetNativeCode(frame, GetNativeCodeOptions(), out var result), result);
		}

		internal bool CanShowDisassembly(DbgBoundCodeBreakpoint? breakpoint) => breakpoint is not null && !breakpoint.IsClosed && debugger.NativeCode.CanGetNativeCode(breakpoint);

		internal void ShowDisassembly(DbgBoundCodeBreakpoint? breakpoint) {
			if (breakpoint is null || !CanShowDisassembly(breakpoint))
				return;
			ShowDisassembly(debugger.NativeCode.TryGetNativeCode(breakpoint, GetNativeCodeOptions(), out var result), result);
		}

		DbgRuntime? CurrentRuntime => DbgManager.CurrentThread.Current?.Runtime ?? DbgManager.CurrentRuntime.Current;
		bool CanShowDisassemblyAtCaret() => IsPaused && CurrentRuntime is not null && FindStatements(CodeViewer, CodeViewer.CaretOffset).Length != 0;

		// Shows the disassembly of the method at the caret
		internal void ShowDisassemblyAtCaret() {
			if (!IsPaused || CurrentRuntime is not DbgRuntime runtime)
				return;
			var locations = CreateLocations(FindStatements(CodeViewer, CodeViewer.CaretOffset));
			if (locations.Length == 0)
				return;
			GetNativeCodeResult result = default;
			bool ok = false;
			foreach (var location in locations) {
				if (debugger.NativeCode.CanGetNativeCode(runtime, location) && debugger.NativeCode.TryGetNativeCode(runtime, location, GetNativeCodeOptions(), out result)) {
					ok = true;
					break;
				}
			}
			DbgManager.Close(locations);
			ShowDisassembly(ok, result);
		}

		void ShowDisassembly(bool ok, GetNativeCodeResult result) {
			if (!ok) {
				ShowDebuggerError("Couldn't get the native code. The method hasn't been jitted yet or the runtime isn't supported.");
				return;
			}
			var contentProvider = debugger.DisassemblyFactory.Create(result.Code, DisassemblyContentFormatterOptions.None, result.SymbolResolver, result.Header);
			var viewer = new CodeViewer { FollowLocalReferences = true, GetReferenceToolTip = GetDisassemblyToolTip };
			viewer.ApplySettings(host.AppSettings);
			// There are no breakpoints in native code
			viewer.GlyphMargin.IsVisible = false;
			viewer.ContextMenu = CreateDisassemblyContextMenu(viewer);
			var title = new TextBlock { Text = (contentProvider.Title ?? "Disassembly") + " (asm)", VerticalAlignment = VerticalAlignment.Center, MaxWidth = 300, TextTrimming = global::Avalonia.Media.TextTrimming.CharacterEllipsis };
			var closeButton = new Button { Content = "✕", Padding = new global::Avalonia.Thickness(4, 0), Margin = new global::Avalonia.Thickness(6, 0, 0, 0), FontSize = 10 };
			var tabItem = new TabItem {
				Header = new StackPanel { Orientation = Orientation.Horizontal, Children = { title, closeButton } },
				Content = viewer,
			};
			ToolTip.SetTip(tabItem, contentProvider.Description);
			var tab = new DisassemblyTab(tabItem, viewer, contentProvider);
			closeButton.Click += (s, e) => CloseDisassemblyTab(tab);
			// The options were changed
			contentProvider.OnContentChanged += (s, e) => Dispatcher.UIThread.Post(() => {
				if (disassemblyTabs.Contains(tab))
					UpdateDisassembly(tab);
			});
			disassemblyTabs.Add(tab);
			UpdateDisassembly(tab);
			tabControl.Items.Add(tabItem);
			tabControl.SelectedItem = tabItem;
			Dispatcher.UIThread.Post(() => viewer.Focus(), DispatcherPriority.Loaded);
		}

		void UpdateDisassembly(DisassemblyTab tab) {
			var output = new DocumentViewerOutputBase();
			foreach (var text in tab.ContentProvider.GetContent().Text) {
				if (text.Reference is null)
					output.Write(text.Text, text.Color);
				else
					output.Write(text.Text, text.Reference, ToDecompilerReferenceFlags(text.ReferenceFlags), text.Color);
			}
			int caret = tab.Viewer.CaretOffset;
			tab.Viewer.SetContent(output.CreateContent());
			tab.Viewer.MoveCaret(caret);
		}

		static DecompilerReferenceFlags ToDecompilerReferenceFlags(DisassemblyReferenceFlags referenceFlags) {
			var flags = DecompilerReferenceFlags.None;
			if ((referenceFlags & DisassemblyReferenceFlags.Definition) != 0)
				flags |= DecompilerReferenceFlags.Definition;
			if ((referenceFlags & DisassemblyReferenceFlags.Local) != 0)
				flags |= DecompilerReferenceFlags.Local;
			if ((referenceFlags & DisassemblyReferenceFlags.IsWrite) != 0)
				flags |= DecompilerReferenceFlags.IsWrite;
			if ((referenceFlags & DisassemblyReferenceFlags.Hidden) != 0)
				flags |= DecompilerReferenceFlags.Hidden;
			if ((referenceFlags & DisassemblyReferenceFlags.NoFollow) != 0)
				flags |= DecompilerReferenceFlags.NoFollow;
			return flags;
		}

		static string? GetDisassemblyToolTip(object reference) {
			if (reference is not MnemonicReference mnemonic)
				return null;
			var opCode = mnemonic.Code.ToOpCode();
			return $"Opcode: {opCode.ToOpCodeString()}\nInstruction: {opCode.ToInstructionString()}\nCPUID: {string.Join(", ", mnemonic.CpuidFeatures)}";
		}

		ContextMenu CreateDisassemblyContextMenu(CodeViewer viewer) {
			var settings = debugger.DisassemblySettings;
			var menu = new ContextMenu();
			Table.AddMenuItem(menu.Items, "_Copy", viewer.Copy, "Copy", new KeyGesture(Key.C, KeyModifiers.Control));
			Table.AddMenuItem(menu.Items, "Select _All", viewer.SelectAll);
			menu.Items.Add(new Separator());
			var updateItems = new List<Action>();
			void Add(string header, MenuItemToggleType toggleType, Func<bool> get, Action execute) {
				var menuItem = Table.AddMenuItem(menu.Items, header, execute);
				menuItem.ToggleType = toggleType;
				updateItems.Add(() => menuItem.IsChecked = get());
			}
			Add("Show Instruction A_ddresses", MenuItemToggleType.CheckBox, () => settings.ShowInstructionAddress, () => settings.ShowInstructionAddress = !settings.ShowInstructionAddress);
			Add("Show Instruction _Bytes", MenuItemToggleType.CheckBox, () => settings.ShowInstructionBytes, () => settings.ShowInstructionBytes = !settings.ShowInstructionBytes);
			Add("Add _Labels", MenuItemToggleType.CheckBox, () => settings.AddLabels, () => settings.AddLabels = !settings.AddLabels);
			Add("_Empty Lines Between Basic Blocks", MenuItemToggleType.CheckBox, () => settings.EmptyLineBetweenBasicBlocks, () => settings.EmptyLineBetweenBasicBlocks = !settings.EmptyLineBetweenBasicBlocks);
			menu.Items.Add(new Separator());
			// These are read from the process so they're used the next time a method is shown
			Add("Show _IL Code (New Tabs)", MenuItemToggleType.CheckBox, () => settings.ShowILCode, () => settings.ShowILCode = !settings.ShowILCode);
			Add("Show S_ource Code (New Tabs)", MenuItemToggleType.CheckBox, () => settings.ShowCode, () => settings.ShowCode = !settings.ShowCode);
			menu.Items.Add(new Separator());
			foreach (var (disassembler, name) in new[] { (X86Disassembler.Masm, "_MASM"), (X86Disassembler.Nasm, "_NASM"), (X86Disassembler.Gas, "_GNU Assembler (AT&T)") })
				Add(name, MenuItemToggleType.Radio, () => settings.X86Disassembler == disassembler, () => settings.X86Disassembler = disassembler);
			menu.Opening += (s, e) => {
				foreach (var update in updateItems)
					update();
			};
			return menu;
		}

		internal void CloseDisassemblyTab(DisassemblyTab tab) {
			if (!disassemblyTabs.Remove(tab))
				return;
			tab.ContentProvider.Dispose();
			bool wasSelected = tabControl.SelectedItem == tab.TabItem;
			tabControl.Items.Remove(tab.TabItem);
			if (wasSelected || tabControl.SelectedItem is null)
				tabControl.SelectedItem = activeTab.TabItem;
		}
	}
}
