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
using dnlib.DotNet.Resources;
using dnSpy.Avalonia.Controls;
using dnSpy.Avalonia.Search;
using dnSpy.Avalonia.TreeNodes;
using dnSpy.Contracts.Decompiler;
using dnSpy.Contracts.Documents;
using dnSpy.Search;

namespace dnSpy.Avalonia {
	// The search tool panel (View > Search, Ctrl+Shift+K)
	sealed partial class MainWindow {
		SearchPanel? searchPanel;
		TabItem? searchToolTab;

		internal TabItem? SearchToolTab => searchToolTab;

		internal SearchPanel SearchPanel {
			get {
				if (searchPanel is null)
					CreateSearchPanel();
				return searchPanel!;
			}
		}

		void InitializeSearch() {
			AddHandler(KeyDownEvent, Search_KeyDown);
			host.DocumentService.CollectionChanged += Search_DocumentService_CollectionChanged;
			host.DecompilerService.DecompilerChanged += (s, e) => searchPanel?.RefreshResults();
			editService.ModuleChanged += (s, e) => {
				if (searchPanel?.CanSearch == true)
					searchPanel.Restart();
			};
		}

		void CreateSearchPanel() {
			var panel = searchPanel = new SearchPanel(new SearchSettings(host.SettingsService), () => host.DecompilerService.Decompiler, new SearchScope(this));
			panel.ResultActivated += (s, e) => FollowSearchResult(e.Match, e.NewTab);
			var tab = searchToolTab = CreateToolPanel("Search", panel);
			// Nothing is searched while the tool is closed
			tab.DetachedFromLogicalTree += (s, e) => {
				if (!IsToolPanelVisible(tab))
					panel.CanSearch = false;
			};
		}

		void Search_Click(object? sender, RoutedEventArgs e) => ShowSearch();

		void Search_KeyDown(object? sender, KeyEventArgs e) {
			if (!e.Handled && e.Key == Key.K && e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift)) {
				ShowSearch();
				e.Handled = true;
			}
		}

		internal void ShowSearch() {
			var panel = SearchPanel;
			ShowToolPanel(searchToolTab!);
			panel.CanSearch = true;
			Dispatcher.UIThread.Post(panel.FocusSearchTextBox, DispatcherPriority.Loaded);
		}

		void Search_DocumentService_CollectionChanged(object? sender, NotifyDocumentCollectionChangedEventArgs e) {
			if (searchPanel?.CanSearch != true)
				return;
			switch (e.Type) {
			case NotifyDocumentCollectionType.Clear:
				searchPanel.Clear();
				break;
			case NotifyDocumentCollectionType.Add:
				// Same as WPF: assembly resolves don't restart the search, they happen too often
				if (e.Documents.Any(a => !a.IsAutoLoaded))
					searchPanel.Restart();
				break;
			case NotifyDocumentCollectionType.Remove:
				searchPanel.Restart();
				break;
			}
		}

		// Shows the result in the active tab or a new tab. If it's an instruction, the caret is moved to its statement.
		internal void FollowSearchResult(SearchMatch match, bool newTab) {
			var node = FindSearchResultNode(match);
			if (node is null)
				return;
			Func<CodeViewer, bool>? moveCaret = null;
			if (match.Body is SearchBodyMatch body && match.Object is MethodDef method)
				moveCaret = viewer => GoTo(viewer, method, body.ILOffset, null);
			ShowNode(node, newTab, moveCaret);
		}

		TreeNode? FindSearchResultNode(SearchMatch match) {
			var module = match.Document.ModuleDef;
			switch (match.Object) {
			case NamespaceReference nsRef:
				// The namespace in the module it was found in, not the first module with that namespace
				if (module is not null && treeModel.FindNode(module) is ModuleDocumentNode modNode)
					return (TreeNode?)modNode.FindNamespace(nsRef.Namespace ?? string.Empty) ?? modNode;
				break;
			case ParamDef pd:
				// Custom attributes
				if (pd.DeclaringMethod is MethodDef declMethod)
					return treeModel.FindNode(declMethod);
				break;
			case AssemblyRef:
			case ModuleRef:
				if (module is not null && treeModel.FindNode(module) is ModuleDocumentNode refModNode) {
					var refsNode = refModNode.GetChildren().OfType<ReferencesFolderNode>().FirstOrDefault();
					if (refsNode is not null)
						return refsNode.GetChildren().FirstOrDefault(a => a.Reference == match.Object) ?? refsNode;
				}
				break;
			case Resource resource:
				if (module is not null && FindResourceNode(module, resource.Name, null) is TreeNode resourceNode)
					return resourceNode;
				break;
			case ResourceElement element:
				if (module is not null && match.Location is Resource elementResource)
					return FindResourceNode(module, elementResource.Name, element.Name) ?? FindResourceNode(module, elementResource.Name, null);
				break;
			default:
				if (treeModel.FindNode(match.Object) is TreeNode node)
					return node;
				break;
			}
			return treeModel.FindNode(match.Location) ?? treeModel.FindNode(match.Document);
		}

		// The documents and types that the search panel searches
		sealed class SearchScope : ISearchScope {
			readonly MainWindow owner;

			public SearchScope(MainWindow owner) => this.owner = owner;

			public IEnumerable<IDsDocument> AllDocuments => owner.host.DocumentService.GetDocuments();

			IEnumerable<TreeNode> SelectedNodes => owner.treeView.SelectedItems.OfType<TreeNode>().Where(a => a is not PlaceholderNode);

			public IEnumerable<IDsDocument> SelectedDocuments =>
				SelectedNodes.Select(GetRootNode).OfType<DocumentNode>().Select(a => a.Document).Distinct();

			public IEnumerable<(IDsDocument module, TypeDef type)> SelectedTypes {
				get {
					var types = new HashSet<TypeDef>();
					foreach (var node in SelectedNodes) {
						var typeNode = GetAncestorOrSelf<TypeNode>(node);
						var modNode = GetAncestorOrSelf<ModuleDocumentNode>(node);
						if (typeNode is null || modNode is null || !types.Add(typeNode.TypeDef))
							continue;
						yield return (modNode.Document, typeNode.TypeDef);
					}
				}
			}

			static T? GetAncestorOrSelf<T>(TreeNode? node) where T : TreeNode {
				for (; node is not null; node = node.Parent) {
					if (node is T t)
						return t;
				}
				return null;
			}
		}
	}
}
