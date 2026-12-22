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
using Avalonia.Interactivity;
using Avalonia.Threading;
using dnlib.DotNet;
using dnSpy.Avalonia.AsmEditor;
using dnSpy.Avalonia.Bookmarks;
using dnSpy.Avalonia.Controls;
using dnSpy.Avalonia.Debugger;
using dnSpy.Avalonia.Dialogs;
using dnSpy.Avalonia.TreeNodes;
using dnSpy.Bookmarks.DotNet;
using dnSpy.Contracts.Bookmarks;
using dnSpy.Contracts.Bookmarks.DotNet;
using dnSpy.Contracts.Debugger.DotNet.Code;
using dnSpy.Contracts.Debugger.DotNet.Metadata;
using dnSpy.Contracts.Decompiler;
using dnSpy.Contracts.Documents;
using dnSpy.Contracts.Metadata;
using dnSpy.Contracts.MVVM;

namespace dnSpy.Avalonia {
	enum BookmarkFilter {
		All,
		SameModule,
		SameLabels,
	}

	// Bookmarks: View > Bookmarks, the Ctrl+K shortcuts, the glyphs in the code viewers and the Bookmarks window
	sealed partial class MainWindow {
		BookmarkServices bookmarkServices = null!;
		Bookmark? activeBookmark;
		// true if Ctrl+K was pressed, the next key is a bookmark command
		bool isBookmarkChord;

		internal BookmarkServices BookmarkServices => bookmarkServices;
		internal BookmarksPanel BookmarksPanel { get; private set; } = null!;

		// Called by InitializeDebugger()
		void InitializeBookmarks() {
			bookmarkServices = host.Bookmarks;
			BookmarksPanel = new BookmarksPanel(this, debugger, bookmarkServices);
			debuggerPanels.Add(BookmarksPanel);
			bookmarkServices.Bookmarks.BookmarksChanged += (s, e) => OnDebuggerChanged(DebuggerChange.Bookmarks);
			bookmarkServices.Bookmarks.BookmarksModified += (s, e) => OnDebuggerChanged(DebuggerChange.Bookmarks);
			host.DecompilerService.DecompilerChanged += (s, e) => OnDebuggerChanged(DebuggerChange.Bookmarks);
			host.DocumentService.CollectionChanged += (s, e) => {
				if (e.Type != NotifyDocumentCollectionType.Add) {
					// It could be added again, eg. when it's reloaded
					var documents = e.Documents;
					Dispatcher.UIThread.Post(() => DeleteLocationsInRemovedModules(documents), DispatcherPriority.Background);
				}
			};

			var items = bookmarksMenu.Items;
			var updateItems = new List<Action>();
			void Add(string header, string? imageName, Key? key, Func<bool> canExecute, Action execute) {
				var menuItem = Table.AddMenuItem(items, key is null ? header : $"{header} (Ctrl+K, Ctrl+{key})", execute, imageName);
				updateItems.Add(() => menuItem.IsEnabled = canExecute());
			}
			Func<bool> hasBookmarks = () => bookmarkServices.Bookmarks.Bookmarks.Length != 0;
			Add("Bookmarks _Window", "BookmarkMainMenuItem", Key.W, () => true, () => ShowDebuggerPanel(BookmarksPanel));
			items.Add(new Separator());
			Add("_Toggle Bookmark", "Bookmark", Key.K, () => CreateBookmarkTarget(CodeViewer) is not null, ToggleBookmark);
			Add("Enable All Bookmarks", null, null, () => bookmarkServices.Bookmarks.Bookmarks.Any(a => !a.IsEnabled), () => EnableAllBookmarks(true));
			Add("Disable All Bookmarks", "BookmarkDisabled", null, () => bookmarkServices.Bookmarks.Bookmarks.Any(a => a.IsEnabled), () => EnableAllBookmarks(false));
			Add("_Previous Bookmark", "PreviousBookmark", Key.P, hasBookmarks, () => GoToNextBookmark(-1));
			Add("_Next Bookmark", "NextBookmark", Key.N, hasBookmarks, () => GoToNextBookmark(1));
			Add("Previous Bookmark in Module", "PreviousBookmarkInFile", null, hasBookmarks, () => GoToNextBookmark(-1, BookmarkFilter.SameModule));
			Add("Next Bookmark in Module", "NextBookmarkInFile", null, hasBookmarks, () => GoToNextBookmark(1, BookmarkFilter.SameModule));
			Add("Previous Bookmark with Same Label", "PreviousBookmarkInFolder", null, hasBookmarks, () => GoToNextBookmark(-1, BookmarkFilter.SameLabels));
			Add("Next Bookmark with Same Label", "NextBookmarkInFolder", null, hasBookmarks, () => GoToNextBookmark(1, BookmarkFilter.SameLabels));
			items.Add(new Separator());
			Add("_Export...", "Save", null, hasBookmarks, () => ExportBookmarks(bookmarkServices.Bookmarks.Bookmarks));
			Add("_Import...", "Import", null, () => true, ImportBookmarks);
			Add("_Delete All Bookmarks", "ClearBookmark", Key.L, hasBookmarks, DeleteAllBookmarks);
			bookmarksMenu.SubmenuOpened += (s, e) => {
				if (e.Source != bookmarksMenu)
					return;
				foreach (var update in updateItems)
					update();
			};
			AddHandler(KeyDownEvent, Window_BookmarksKeyDown, RoutingStrategies.Tunnel);
		}

		void Window_BookmarksKeyDown(object? sender, KeyEventArgs e) {
			if (e.Key == Key.LeftCtrl || e.Key == Key.RightCtrl)
				return;
			bool isControl = e.KeyModifiers == KeyModifiers.Control;
			if (!isBookmarkChord) {
				if (isControl && e.Key == Key.K)
					isBookmarkChord = e.Handled = true;
				return;
			}
			isBookmarkChord = false;
			if (!isControl)
				return;
			Action? action = e.Key switch {
				Key.K => ToggleBookmark,
				Key.N => () => GoToNextBookmark(1),
				Key.P => () => GoToNextBookmark(-1),
				Key.L => DeleteAllBookmarks,
				Key.W => () => ShowDebuggerPanel(BookmarksPanel),
				_ => null,
			};
			if (action is null)
				return;
			e.Handled = true;
			// Some of them show a modal dialog
			Dispatcher.UIThread.Post(action);
		}

		// The statement or the definition at the caret's line, or the next one. The offset is null if it's a definition.
		(ModuleId module, uint token, uint? offset)? CreateBookmarkTarget(CodeViewer viewer) {
			if (viewer.Content is not { } content)
				return null;
			int lineStart = viewer.Document.GetLineByOffset(viewer.CaretOffset).Offset;
			MethodStatement? statement = null;
			var statements = GetMethodDebugService(viewer)?.FindByTextPosition(lineStart);
			if (statements is not null && statements.Length != 0)
				statement = statements[0];
			foreach (var spanData in content.ReferenceCollection.FindFrom(lineStart)) {
				if (!spanData.Data.IsDefinition || spanData.Data.Reference is not IMemberDef def || def.Module is null)
					continue;
				if (statement is null || spanData.TextSpan.Start < statement.Value.Statement.TextSpan.Start)
					return (debugger.ModuleIdProvider.Create(def.Module), def.MDToken.Raw, null);
				break;
			}
			if (statement is null)
				return null;
			var method = statement.Value.Method;
			return (debugger.ModuleIdProvider.Create(method.Module), method.MDToken.Raw, statement.Value.Statement.ILSpan.Start);
		}

		internal void ToggleBookmark() {
			if (CreateBookmarkTarget(CodeViewer) is not { } target)
				return;
			var existing = bookmarkServices.Bookmarks.Bookmarks.Where(a => a.Location switch {
				DotNetMethodBodyBookmarkLocation loc => loc.Module == target.module && loc.Token == target.token && loc.Offset == target.offset,
				DotNetTokenBookmarkLocation loc => loc.Module == target.module && loc.Token == target.token && target.offset is null,
				_ => false,
			}).ToArray();
			if (existing.Length != 0)
				bookmarkServices.Bookmarks.Remove(existing);
			else if (target.offset is uint offset)
				activeBookmark = bookmarkServices.Factory.Create(target.module, target.token, offset);
			else
				activeBookmark = bookmarkServices.Factory.Create(target.module, target.token);
		}

		void EnableAllBookmarks(bool enable) =>
			bookmarkServices.Bookmarks.Modify(bookmarkServices.Bookmarks.Bookmarks.Where(a => a.IsEnabled != enable).Select(a => {
				var settings = a.Settings;
				settings.IsEnabled = enable;
				return new BookmarkAndSettings(a, settings);
			}).ToArray());

		internal async void DeleteAllBookmarks() {
			if (bookmarkServices.Bookmarks.Bookmarks.Length != 0 && await MessageBox.ShowAsync(this, "Do you want to delete all bookmarks?", "dnSpy", MessageBoxButtons.YesNo) == MessageBoxResult.Yes)
				bookmarkServices.Bookmarks.Clear();
		}

		// Goes to the next (1) or previous (-1) enabled bookmark
		internal void GoToNextBookmark(int increment, BookmarkFilter filter = BookmarkFilter.All) {
			var bookmarks = bookmarkServices.Bookmarks.Bookmarks.OrderBy(a => a.Id).ToArray();
			if (bookmarks.Length == 0)
				return;
			int index = activeBookmark is null ? -1 : Array.IndexOf(bookmarks, activeBookmark);
			var active = index < 0 ? null : bookmarks[index];
			if (index < 0 && increment < 0)
				index = 0;
			for (int i = 0; i < bookmarks.Length; i++) {
				index = (index + increment + bookmarks.Length) % bookmarks.Length;
				var bookmark = bookmarks[index];
				if (!bookmark.IsEnabled || !IsMatch(bookmark, active, filter))
					continue;
				GoToBookmark(bookmark, newTab: false);
				return;
			}
		}

		static bool IsMatch(Bookmark bookmark, Bookmark? active, BookmarkFilter filter) {
			if (active is null)
				return true;
			switch (filter) {
			case BookmarkFilter.SameModule:
				return (bookmark.Location as IDotNetBookmarkLocation)?.Module == (active.Location as IDotNetBookmarkLocation)?.Module;
			case BookmarkFilter.SameLabels:
				return new HashSet<string>(bookmark.Labels ?? Enumerable.Empty<string>(), StringComparer.Ordinal).SetEquals(active.Labels ?? Enumerable.Empty<string>());
			default:
				return true;
			}
		}

		internal void GoToBookmark(Bookmark bookmark, bool newTab) {
			if (bookmark.IsClosed)
				return;
			activeBookmark = bookmark;
			BookmarksPanel.Select(bookmark);
			switch (bookmark.Location) {
			case DotNetMethodBodyBookmarkLocation loc:
				GoToCodeLocation(debugger.CodeLocationFactory.Create(loc.Module, loc.Token, loc.Offset, DbgILOffsetMapping.Exact), newTab);
				break;
			case DotNetTokenBookmarkLocation loc:
				var module = debugger.Metadata.TryGetMetadata(loc.Module, DbgLoadModuleOptions.AutoLoaded);
				if (module?.ResolveToken(loc.Token) is not IMemberDef member)
					return;
				treeModel.SyncWithDocumentService();
				if (treeModel.FindNode(member) is TreeNode node)
					ShowNode(node, newTab, null);
				break;
			}
		}

		internal void ExportBookmarks(Bookmark[] bookmarks) {
			if (bookmarks.Length != 0 && DialogUtils.PickSaveFilename(this, "bookmarks.xml", "xml", PickFilenameConstants.XmlFilenameFilter) is string filename)
				ShowErrorIfFailed(() => bookmarkServices.Export(filename, bookmarks));
		}

		internal void ImportBookmarks() {
			if (DialogUtils.PickOpenFilename(this, PickFilenameConstants.XmlFilenameFilter) is string filename)
				ShowErrorIfFailed(() => bookmarkServices.Import(filename));
		}

		internal bool ShowErrorIfFailed(Action action) {
			try {
				action();
				return true;
			}
			// The settings reader and writer can throw IO and XML exceptions
			catch (Exception ex) {
				_ = MessageBox.ShowAsync(this, ex.Message, "dnSpy");
				return false;
			}
		}

		void AddBookmarkMarkers(CodeViewer viewer, MethodDebugService service, List<CodeMarker> markers) {
			foreach (var bookmark in bookmarkServices.Bookmarks.Bookmarks) {
				TextSpan? span = null;
				switch (bookmark.Location) {
				case DotNetMethodBodyBookmarkLocation loc:
					span = service.FindByCodeOffset(new ModuleTokenId(loc.Module, loc.Token), loc.Offset)?.TextSpan;
					break;
				case DotNetTokenBookmarkLocation loc:
					foreach (var spanData in viewer.Content!.ReferenceCollection) {
						if (spanData.Data.IsDefinition && spanData.Data.Reference is IMemberDef def && def.MDToken.Raw == loc.Token && def.Module is not null && debugger.ModuleIdProvider.Create(def.Module) == loc.Module) {
							span = spanData.TextSpan;
							break;
						}
					}
					break;
				}
				if (span is not null)
					markers.Add(new CodeMarker(span.Value, bookmark.IsEnabled ? "Bookmark" : "BookmarkDisabled", null, null, null));
			}
		}

		// Deletes the bookmarks and breakpoints in closed files
		void DeleteLocationsInRemovedModules(IDsDocument[] documents) {
			static IEnumerable<ModuleDef> GetModules(IEnumerable<IDsDocument> documents) =>
				documents.SelectMany(a => a.GetAllChildrenAndSelf()).Select(a => a.ModuleDef).OfType<ModuleDef>();
			var removed = new HashSet<ModuleId>(GetModules(documents).Select(a => debugger.ModuleIdProvider.Create(a)));
			removed.ExceptWith(GetModules(host.DocumentService.GetDocuments()).Select(a => debugger.ModuleIdProvider.Create(a)));
			// Dynamic modules have no file so the user must delete them
			removed.RemoveWhere(a => a.IsDynamic);
			if (removed.Count == 0)
				return;
			var bookmarks = bookmarkServices.Bookmarks.Bookmarks.Where(a => a.Location is IDotNetBookmarkLocation loc && removed.Contains(loc.Module)).ToArray();
			if (bookmarks.Length != 0)
				bookmarkServices.Bookmarks.Remove(bookmarks);
			var breakpoints = debugger.Breakpoints.VisibleBreakpoints.Where(a => a.Location is IDbgDotNetCodeLocation loc && removed.Contains(loc.Module)).ToArray();
			if (breakpoints.Length != 0)
				debugger.Breakpoints.Remove(breakpoints);
		}
	}
}
