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
using System.Threading;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using dnSpy.Avalonia.Controls;
using dnSpy.Avalonia.TreeNodes;

namespace dnSpy.Avalonia {
	// A tab that shows decompiled code. Each tab has its own history.
	sealed class DocumentTab {
		public TabItem TabItem { get; }
		public CodeViewer Viewer { get; }
		public TreeNode? Node { get; set; }
		public List<(TreeNode node, int caret)> BackStack { get; } = new List<(TreeNode node, int caret)>();
		public List<(TreeNode node, int caret)> ForwardStack { get; } = new List<(TreeNode node, int caret)>();
		public CancellationTokenSource? DecompileCancellation { get; set; }
		public Button CloseButton { get; }
		readonly TextBlock title;

		public DocumentTab() {
			Viewer = new CodeViewer();
			title = new TextBlock { VerticalAlignment = VerticalAlignment.Center, MaxWidth = 300, TextTrimming = global::Avalonia.Media.TextTrimming.CharacterEllipsis };
			CloseButton = new Button { Content = "✕", Padding = new global::Avalonia.Thickness(4, 0), Margin = new global::Avalonia.Thickness(6, 0, 0, 0), FontSize = 10 };
			TabItem = new TabItem {
				Header = new StackPanel { Orientation = Orientation.Horizontal, Children = { title, CloseButton } },
				Content = Viewer,
			};
			UpdateHeader();
		}

		public void UpdateHeader() {
			var text = Node?.ToString();
			title.Text = string.IsNullOrEmpty(text) ? "New Tab" : text;
			ToolTip.SetTip(TabItem, title.Text);
		}
	}

	// Document tabs. The tree view selection follows the active tab and selecting a tree node shows
	// it in the active tab.
	sealed partial class MainWindow {
		readonly List<DocumentTab> documentTabs = new List<DocumentTab>();
		// The selected document tab or the last selected one if a hex editor tab is selected
		DocumentTab activeTab = null!;

		internal CodeViewer CodeViewer => activeTab.Viewer;
		internal TreeNode? CurrentNode => activeTab.Node;
		internal IReadOnlyList<DocumentTab> DocumentTabs => documentTabs;

		void InitializeTabs() => activeTab = AddDocumentTab();

		DocumentTab AddDocumentTab() {
			var tab = new DocumentTab();
			tab.Viewer.ReferenceClicked += CodeViewer_ReferenceClicked;
			InitializeCodeViewerDebugger(tab.Viewer);
			tab.Viewer.ApplySettings(host.AppSettings);
			tab.CloseButton.Click += (s, e) => CloseDocumentTab(tab);
			tab.TabItem.ContextMenu = CreateTabContextMenu(tab);
			tab.TabItem.AddHandler(PointerReleasedEvent, (s, e) => {
				if (e.InitialPressMouseButton == MouseButton.Middle) {
					CloseDocumentTab(tab);
					e.Handled = true;
				}
			}, RoutingStrategies.Bubble);
			if (editContextMenuFactory is not null)
				tab.Viewer.ContextMenu = editContextMenuFactory();
			documentTabs.Add(tab);
			// After the last document tab, before the hex editor tabs
			int index = documentTabs.Count == 1 ? 0 : tabControl.Items.IndexOf(documentTabs[documentTabs.Count - 2].TabItem) + 1;
			tabControl.Items.Insert(index, tab.TabItem);
			return tab;
		}

		// The code viewer's context menu is created by the edit code, see InitializeEditing()
		System.Func<ContextMenu>? editContextMenuFactory;

		void SetCodeViewerContextMenuFactory(System.Func<ContextMenu> factory) {
			editContextMenuFactory = factory;
			foreach (var tab in documentTabs)
				tab.Viewer.ContextMenu = factory();
		}

		ContextMenu CreateTabContextMenu(DocumentTab tab) {
			var newTab = new MenuItem { Header = "_New Tab", InputGesture = new KeyGesture(Key.T, KeyModifiers.Control) };
			newTab.Click += (s, e) => NewTab();
			var close = new MenuItem { Header = "_Close", InputGesture = new KeyGesture(Key.W, KeyModifiers.Control) };
			close.Click += (s, e) => CloseDocumentTab(tab);
			var closeOthers = new MenuItem { Header = "Close All _But This" };
			closeOthers.Click += (s, e) => CloseTabsExcept(tab);
			var closeAll = new MenuItem { Header = "Close _All Tabs" };
			closeAll.Click += (s, e) => CloseAllTabs();
			var menu = new ContextMenu { Items = { newTab, close, closeOthers, closeAll } };
			menu.Opening += (s, e) => closeOthers.IsEnabled = documentTabs.Count > 1;
			return menu;
		}

		internal void CloseTabsExceptActive() => CloseTabsExcept(activeTab);
		void CloseTabsExcept(DocumentTab tab) {
			foreach (var other in documentTabs.ToArray()) {
				if (other != tab)
					CloseDocumentTab(other);
			}
		}

		void TabControl_SelectionChanged(object? sender, SelectionChangedEventArgs e) {
			// Ignore the events from the controls inside the tabs (eg. combo boxes)
			if (e.Source != tabControl)
				return;
			var tab = documentTabs.FirstOrDefault(a => a.TabItem == tabControl.SelectedItem);
			if (tab is null || tab == activeTab)
				return;
			activeTab = tab;
			SelectNodeNoDecompile(tab.Node);
			UpdateTitle();
		}

		void ActivateTab(DocumentTab tab) {
			tabControl.SelectedItem = tab.TabItem;
			activeTab = tab;
			UpdateTitle();
		}

		void NewTab_Click(object? sender, RoutedEventArgs e) => NewTab();
		void CloseTab_Click(object? sender, RoutedEventArgs e) => CloseActiveTab();
		void CloseAllTabs_Click(object? sender, RoutedEventArgs e) => CloseAllTabs();

		// Opens a new tab showing the same node as the active tab
		void NewTab() {
			var node = activeTab.Node;
			var caret = activeTab.Viewer.CaretOffset;
			var tab = AddDocumentTab();
			ActivateTab(tab);
			if (node is not null) {
				SelectNodeNoDecompile(node);
				Decompile(tab, node, caret);
			}
		}

		internal void OpenInNewTab(TreeNode node) {
			var tab = AddDocumentTab();
			ActivateTab(tab);
			SelectNodeNoDecompile(node);
			Decompile(tab, node, caret: null);
		}

		// Shows the node in the active tab or a new tab. moveCaret is called after it's been decompiled, if it
		// returns false, the caret is moved to the definition.
		internal void ShowNode(TreeNode node, bool newTab, Func<CodeViewer, bool>? moveCaret) {
			var tab = newTab ? AddDocumentTab() : activeTab;
			ActivateTab(tab);
			SelectNodeNoDecompile(node);
			if (tab.Node == node && tab.DecompileCancellation is null) {
				if (moveCaret?.Invoke(tab.Viewer) != true)
					tab.Viewer.MoveCaretToDefinition(node.Reference);
			}
			else
				NavigateTo(tab, node, caret: null, moveCaret);
			Dispatcher.UIThread.Post(() => tab.Viewer.Focus(), DispatcherPriority.Loaded);
		}

		internal void CloseActiveTab() {
			// Ctrl+W closes the hex editor or disassembly tab if it's active
			if (GetActiveDisassemblyTab() is DisassemblyTab disassemblyTab) {
				CloseDisassemblyTab(disassemblyTab);
				return;
			}
			var hexPanel = GetActiveHexPanel();
			if (hexPanel is not null) {
				var hexTab = hexTabs.First(a => a.panel == hexPanel).tab;
				_ = CloseHexTabAsync(hexTab, hexPanel);
			}
			else
				CloseDocumentTab(activeTab);
		}

		void CloseAllTabs() {
			foreach (var tab in disassemblyTabs.ToArray())
				CloseDisassemblyTab(tab);
			foreach (var tab in documentTabs.ToArray())
				CloseDocumentTab(tab);
		}

		// The last document tab is never closed, it's cleared instead
		void CloseDocumentTab(DocumentTab tab) {
			tab.DecompileCancellation?.Cancel();
			tab.DecompileCancellation = null;
			if (documentTabs.Count == 1) {
				tab.Node = null;
				tab.BackStack.Clear();
				tab.ForwardStack.Clear();
				tab.Viewer.SetText(string.Empty);
				tab.UpdateHeader();
				if (tab == activeTab) {
					SelectNodeNoDecompile(null);
					UpdateTitle();
				}
				return;
			}

			int index = documentTabs.IndexOf(tab);
			bool wasSelected = tabControl.SelectedItem == tab.TabItem;
			documentTabs.RemoveAt(index);
			tabControl.Items.Remove(tab.TabItem);
			if (tab == activeTab) {
				activeTab = documentTabs[System.Math.Min(index, documentTabs.Count - 1)];
				SelectNodeNoDecompile(activeTab.Node);
				UpdateTitle();
			}
			if (wasSelected || tabControl.SelectedItem is null)
				tabControl.SelectedItem = activeTab.TabItem;
			Dispatcher.UIThread.Post(() => activeTab.Viewer.Focus(), DispatcherPriority.Loaded);
		}

		// The node that "Open in New Tab" opens: the reference at the caret or the selected tree node
		TreeNode? GetNodeToOpen(bool fromCodeViewer) {
			if (fromCodeViewer) {
				var spanData = CodeViewer.Content?.ReferenceCollection.Find(CodeViewer.CaretOffset);
				if (spanData is null || spanData.Value.Data.IsLocal || spanData.Value.Data.Reference is null)
					return null;
				return treeModel.FindNode(spanData.Value.Data.Reference);
			}
			return treeView.SelectedItem is TreeNode node && node is not PlaceholderNode ? node : null;
		}

		// Inserts the navigation commands at the top of the tree view and code viewer context menus.
		// Returns a method that updates them when the menu is opened.
		System.Action InsertNavigationMenuItems(ItemCollection items, bool fromCodeViewer) {
			var openInNewTab = new MenuItem { Header = "Open in New _Tab" };
			openInNewTab.Click += (s, e) => {
				if (GetNodeToOpen(fromCodeViewer) is TreeNode node)
					OpenInNewTab(node);
			};
			items.Insert(0, new Separator());
			var updateAnalyzer = InsertAnalyzerMenuItems(items, 0, fromCodeViewer);
			items.Insert(0, openInNewTab);
			return () => {
				openInNewTab.IsEnabled = GetNodeToOpen(fromCodeViewer) is not null;
				updateAnalyzer();
			};
		}

		// Decompiles the tabs again after the modules were edited
		void RefreshDocumentTabs() {
			foreach (var tab in documentTabs.ToArray()) {
				if (tab.Node is null)
					continue;
				if (IsInTree(tab.Node))
					Decompile(tab, tab.Node, tab.Viewer.CaretOffset);
				else
					CloseDocumentTab(tab);
			}
		}
	}
}
