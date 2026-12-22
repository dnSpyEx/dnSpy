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
using Avalonia.Controls;
using Avalonia.Input;

namespace dnSpy.Avalonia.Debugger {
	// What was changed in the debugger, the tool panels are refreshed if they show it
	[Flags]
	enum DebuggerChange {
		None			= 0,
		Frames			= 1,
		Threads			= 2,
		Modules			= 4,
		Processes		= 8,
		Breakpoints		= 0x10,
		Exceptions		= 0x20,
		ModuleBreakpoints = 0x40,
		Bookmarks		= 0x80,
		All				= Frames | Threads | Modules | Processes | Breakpoints | Exceptions | ModuleBreakpoints | Bookmarks,
	}

	// A debugger tool panel. It's only refreshed when it's visible.
	abstract class DebuggerPanel {
		protected MainWindow Window { get; }
		protected DebuggerServices Services { get; }
		public string Title { get; }
		public abstract DebuggerChange Changes { get; }
		public TabItem TabItem => tabItem ??= Window.CreateToolPanel(Title, Content);
		TabItem? tabItem;
		public Control Content => content ??= CreateContent();
		Control? content;
		bool isDirty = true;

		protected DebuggerPanel(MainWindow window, DebuggerServices services, string title) {
			Window = window;
			Services = services;
			Title = title;
		}

		protected abstract Control CreateContent();
		protected abstract void Refresh();

		public bool IsActive => tabItem is not null && Window.ActiveToolPanel == tabItem;

		public void OnChanged(DebuggerChange changes) {
			if ((changes & Changes) == 0)
				return;
			isDirty = true;
			RefreshIfActive();
		}

		public void RefreshIfActive() {
			if (!isDirty || !IsActive)
				return;
			isDirty = false;
			Refresh();
		}

		protected void CopyToClipboard(string text) {
			if (text.Length != 0 && Window.Clipboard is { } clipboard)
				_ = global::Avalonia.Input.Platform.ClipboardExtensions.SetTextAsync(clipboard, text);
		}

		protected static readonly KeyGesture CopyGesture = new KeyGesture(Key.C, KeyModifiers.Control);
	}
}
