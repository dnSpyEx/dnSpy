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
using System.Linq;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using dnlib.DotNet;
using dnSpy.Analyzer;
using dnSpy.Analyzer.TreeNodes;
using dnSpy.Avalonia.Controls;
using TreeNode = dnSpy.Avalonia.TreeNodes.TreeNode;
using dnSpy.Contracts.Decompiler;
using dnSpy.Contracts.Documents;
using dnSpy.Contracts.Documents.Tabs.DocViewer;
using dnSpy.Contracts.Images;
using dnSpy.Contracts.Text;
using dnSpy.Contracts.TreeView;

namespace dnSpy.Avalonia {
	// The analyzer tool panel. The analyzer nodes are shared with the WPF analyzer, see Analyzer/AnalyzerTreeNodeData.cs.
	sealed partial class MainWindow : IAnalyzerService {
		sealed class AnalyzerContext : IAnalyzerTreeNodeDataContext {
			readonly MainWindow owner;
			public AnalyzerContext(MainWindow owner) => this.owner = owner;
			public bool ShowToken => true;
			public IDecompiler Decompiler => owner.host.DecompilerService.Decompiler;
			public IDotNetImageService DotNetImageService => Images.DotNetImageService.Instance;
			public IDsDocumentService DocumentService => owner.host.DocumentService;
			public IAnalyzerService AnalyzerService => owner;
		}

		readonly ObservableCollection<AnalyzerTreeNodeData> analyzerRoots = new ObservableCollection<AnalyzerTreeNodeData>();
		AnalyzerContext? analyzerContext;
		TreeView? analyzerTreeView;
		TabItem? analyzerToolPanel;

		internal TreeView? AnalyzerTreeView => analyzerTreeView;
		internal IReadOnlyList<AnalyzerTreeNodeData> AnalyzerRoots => analyzerRoots;

		void InitializeAnalyzer() {
			analyzerContext = new AnalyzerContext(this);
			host.DocumentService.CollectionChanged += (s, e) => Dispatcher.UIThread.Post(() => AnalyzerDocumentService_CollectionChanged(e));
			host.DecompilerService.DecompilerChanged += (s, e) => {
				foreach (var root in analyzerRoots)
					root.RefreshText();
			};
			editService.ModuleChanged += (s, e) => {
				var documents = host.DocumentService.GetDocuments();
				foreach (var root in analyzerRoots.ToArray()) {
					if (!root.HandleModelUpdated(documents)) {
						AnalyzerTreeNodeData.CancelSelfAndChildren(root);
						analyzerRoots.Remove(root);
					}
				}
			};
		}

		void AnalyzerDocumentService_CollectionChanged(NotifyDocumentCollectionChangedEventArgs e) {
			IDsDocument[] removed, added;
			switch (e.Type) {
			case NotifyDocumentCollectionType.Add:
				removed = Array.Empty<IDsDocument>();
				added = e.Documents;
				break;
			case NotifyDocumentCollectionType.Remove:
			case NotifyDocumentCollectionType.Clear:
				removed = e.Documents;
				added = Array.Empty<IDsDocument>();
				break;
			default:
				return;
			}
			foreach (var root in analyzerRoots.ToArray()) {
				if (!root.HandleAssemblyListChanged(removed, added)) {
					AnalyzerTreeNodeData.CancelSelfAndChildren(root);
					analyzerRoots.Remove(root);
				}
			}
		}

		void ShowAnalyzer_Click(object? sender, RoutedEventArgs e) {
			ShowToolPanel(GetOrCreateAnalyzerToolPanel());
			FocusAnalyzerNode(analyzerTreeView?.SelectedItem as AnalyzerTreeNodeData);
		}

		// The tree view can't get the keyboard focus, its items can
		void FocusAnalyzerNode(AnalyzerTreeNodeData? node) {
			Dispatcher.UIThread.Post(() => {
				if (analyzerTreeView is not TreeView treeView)
					return;
				if (node is not null && treeView.TreeContainerFromItem(node) is Control container)
					container.Focus();
				else if (treeView.ContainerFromIndex(0) is Control first)
					first.Focus();
			}, DispatcherPriority.Loaded);
		}

		TabItem GetOrCreateAnalyzerToolPanel() {
			if (analyzerToolPanel is not null)
				return analyzerToolPanel;
			var treeView = analyzerTreeView = new TreeView {
				ItemsSource = analyzerRoots,
				SelectionMode = SelectionMode.Multiple,
				ItemTemplate = new FuncTreeDataTemplate<AnalyzerTreeNodeData>((node, ns) => new StackPanel {
					Orientation = Orientation.Horizontal,
					Spacing = 4,
					Children = {
						new Image { Width = 16, Height = 16, [!Image.SourceProperty] = new Binding(nameof(AnalyzerTreeNodeData.Icon)) },
						new ColoredTextBlock { VerticalAlignment = VerticalAlignment.Center, [!ColoredTextBlock.ColoredTextProperty] = new Binding(nameof(AnalyzerTreeNodeData.Text)) },
					},
				}, node => node.Children),
			};
			treeView.Styles.Add(new global::Avalonia.Styling.Style(x => global::Avalonia.Styling.Selectors.OfType<TreeViewItem>(x)) {
				Setters = {
					new global::Avalonia.Styling.Setter(TreeViewItem.IsExpandedProperty, new Binding(nameof(AnalyzerTreeNodeData.IsExpanded)) { Mode = BindingMode.TwoWay }),
					new global::Avalonia.Styling.Setter(TreeViewItem.MinHeightProperty, 20.0),
				},
			});
			// The tree view items handle double clicks (expand/collapse) and Enter/Delete
			treeView.AddHandler(DoubleTappedEvent, (s, e) => {
				if (GetTreeViewItemNode(e.Source) is AnalyzerTreeNodeData node) {
					ActivateAnalyzerNode(node, newTab: (e.KeyModifiers & KeyModifiers.Control) != 0);
					e.Handled = true;
				}
			}, RoutingStrategies.Bubble, handledEventsToo: true);
			treeView.AddHandler(KeyDownEvent, AnalyzerTreeView_KeyDown, RoutingStrategies.Tunnel);
			treeView.ContextMenu = CreateAnalyzerContextMenu();
			analyzerToolPanel = CreateToolPanel("Analyzer", treeView);
			return analyzerToolPanel;
		}

		static AnalyzerTreeNodeData? GetTreeViewItemNode(object? source) {
			for (var c = source as global::Avalonia.StyledElement; c is not null; c = c.Parent) {
				if (c is TreeViewItem item)
					return item.DataContext as AnalyzerTreeNodeData;
			}
			return null;
		}

		void AnalyzerTreeView_KeyDown(object? sender, KeyEventArgs e) {
			var node = analyzerTreeView?.SelectedItem as AnalyzerTreeNodeData;
			if (e.Key == Key.Enter && (e.KeyModifiers == KeyModifiers.None || e.KeyModifiers == KeyModifiers.Control) && node is not null) {
				if (!ActivateAnalyzerNode(node, newTab: e.KeyModifiers == KeyModifiers.Control))
					node.IsExpanded = !node.IsExpanded;
				e.Handled = true;
			}
			else if (e.Key == Key.Delete && e.KeyModifiers == KeyModifiers.None) {
				if (GetSelectedAnalyzerRoots() is AnalyzerTreeNodeData[] roots) {
					RemoveAnalyzerRoots(roots);
					e.Handled = true;
				}
			}
			else if (e.Key == Key.R && e.KeyModifiers == KeyModifiers.Control && node is not null) {
				Analyze(GetAnalyzerNodeMember(node));
				e.Handled = true;
			}
		}

		// The selected nodes if they're all top level nodes
		AnalyzerTreeNodeData[]? GetSelectedAnalyzerRoots() {
			var nodes = analyzerTreeView?.SelectedItems?.OfType<AnalyzerTreeNodeData>().ToArray();
			if (nodes is null || nodes.Length == 0 || !nodes.All(a => a.Parent is null))
				return null;
			return nodes;
		}

		void RemoveAnalyzerRoots(AnalyzerTreeNodeData[] roots) {
			foreach (var root in roots) {
				AnalyzerTreeNodeData.CancelSelfAndChildren(root);
				analyzerRoots.Remove(root);
			}
		}

		static IMemberRef? GetAnalyzerNodeMember(AnalyzerTreeNodeData? node) => (node as IMDTokenNode)?.Reference as IMemberRef;

		ContextMenu CreateAnalyzerContextMenu() {
			var analyze = new MenuItem { Header = "_Analyze", InputGesture = new KeyGesture(Key.R, KeyModifiers.Control) };
			analyze.Click += (s, e) => Analyze(GetAnalyzerNodeMember(analyzerTreeView?.SelectedItem as AnalyzerTreeNodeData));
			var goToReference = new MenuItem { Header = "_Go to Reference" };
			goToReference.Click += (s, e) => {
				if (analyzerTreeView?.SelectedItem is AnalyzerTreeNodeData node)
					FollowAnalyzerNode(node, newTab: false, useCodeRef: true);
			};
			var showReference = new MenuItem { Header = "_Show Reference" };
			showReference.Click += (s, e) => {
				if (analyzerTreeView?.SelectedItem is AnalyzerTreeNodeData node)
					FollowAnalyzerNode(node, newTab: false, useCodeRef: false);
			};
			var openInNewTab = new MenuItem { Header = "Open in New _Tab" };
			openInNewTab.Click += (s, e) => {
				if (analyzerTreeView?.SelectedItem is AnalyzerTreeNodeData node)
					FollowAnalyzerNode(node, newTab: true, useCodeRef: null);
			};
			var remove = new MenuItem { Header = "_Remove", InputGesture = new KeyGesture(Key.Delete) };
			remove.Click += (s, e) => {
				if (GetSelectedAnalyzerRoots() is AnalyzerTreeNodeData[] roots)
					RemoveAnalyzerRoots(roots);
			};
			var menu = new ContextMenu { Items = { analyze, new Separator(), goToReference, showReference, openInNewTab, new Separator(), remove } };
			menu.Opening += (s, e) => {
				var node = analyzerTreeView?.SelectedItem as AnalyzerTreeNodeData;
				analyze.IsEnabled = CanAnalyze(GetAnalyzerNodeMember(node));
				goToReference.IsEnabled = (node as EntityNode)?.SourceRef is not null;
				showReference.IsEnabled = openInNewTab.IsEnabled = GetAnalyzerNodeMember(node) is not null;
				remove.IsEnabled = GetSelectedAnalyzerRoots() is not null;
			};
			return menu;
		}

		// Inserts the Analyze command in the tree view and code viewer context menus
		Action InsertAnalyzerMenuItems(ItemCollection items, int index, bool fromCodeViewer) {
			var analyze = new MenuItem { Header = "_Analyze", InputGesture = new KeyGesture(Key.R, KeyModifiers.Control) };
			analyze.Click += (s, e) => Analyze(GetMemberToAnalyze(fromCodeViewer));
			items.Insert(index, analyze);
			return () => analyze.IsEnabled = CanAnalyze(GetMemberToAnalyze(fromCodeViewer));
		}

		// The reference at the caret or the selected tree node's member
		IMemberRef? GetMemberToAnalyze(bool fromCodeViewer) {
			if (fromCodeViewer) {
				var spanData = CodeViewer.Content?.ReferenceCollection.Find(CodeViewer.CaretOffset);
				if (spanData is null || spanData.Value.Data.IsLocal)
					return null;
				return spanData.Value.Data.Reference as IMemberRef;
			}
			return (treeView.SelectedItem as TreeNode)?.Reference as IMemberRef;
		}

		void AnalyzeSelection() {
			if (analyzerTreeView?.IsKeyboardFocusWithin == true)
				Analyze(GetAnalyzerNodeMember(analyzerTreeView.SelectedItem as AnalyzerTreeNodeData));
			else
				Analyze(GetMemberToAnalyze(CodeViewer.IsKeyboardFocusWithin));
		}

		bool CanAnalyze(IMemberRef? member) {
			var def = ResolveReference(member);
			var decompiler = host.DecompilerService.Decompiler;
			return def is TypeDef || def is FieldDef || def is MethodDef ||
				PropertyNode.CanShow(member, decompiler) || EventNode.CanShow(member, decompiler);
		}

		internal void Analyze(IMemberRef? member) {
			var def = ResolveReference(member);
			var decompiler = host.DecompilerService.Decompiler;
			AnalyzerTreeNodeData? node = def switch {
				TypeDef type => new TypeNode(type),
				FieldDef field => new FieldNode(field),
				MethodDef method => new MethodNode(method),
				_ => null,
			};
			node ??= PropertyNode.TryCreateAnalyzer(member, decompiler);
			node ??= EventNode.TryCreateAnalyzer(member, decompiler);
			if (node is not null)
				AddAnalyzerRoot(node);
		}

		void AddAnalyzerRoot(AnalyzerTreeNodeData node) {
			ShowToolPanel(GetOrCreateAnalyzerToolPanel());
			var treeView = analyzerTreeView!;
			if (node is EntityNode entityNode) {
				var found = analyzerRoots.OfType<EntityNode>().FirstOrDefault(a => a.Member == entityNode.Member);
				if (found is not null) {
					found.IsExpanded = true;
					treeView.SelectedItem = found;
					FocusAnalyzerNode(found);
					return;
				}
			}
			node.Context = analyzerContext!;
			node.Initialize();
			analyzerRoots.Add(node);
			node.IsExpanded = true;
			treeView.SelectedItem = node;
			FocusAnalyzerNode(node);
		}

		static IMemberDef? ResolveReference(object? reference) {
			if (reference is ITypeDefOrRef)
				return ((ITypeDefOrRef)reference).ResolveTypeDef();
			else if (reference is IMethod && ((IMethod)reference).MethodSig is not null)
				return ((IMethod)reference).ResolveMethodDef();
			else if (reference is IField)
				return ((IField)reference).ResolveFieldDef();
			else if (reference is PropertyDef)
				return (PropertyDef)reference;
			else if (reference is EventDef)
				return (EventDef)reference;
			return null;
		}

		// Returns false if the node can't be activated (eg. a search node)
		bool ActivateAnalyzerNode(AnalyzerTreeNodeData node, bool newTab) {
			activateNewTab = newTab;
			try {
				return node.Activate();
			}
			finally {
				activateNewTab = false;
			}
		}
		bool activateNewTab;

		// Called by EntityNode.Activate()
		void IAnalyzerService.OnActivated(AnalyzerTreeNodeData node) => FollowAnalyzerNode(node, activateNewTab, null);

		// Shows the analyzed member or the code that references it (useCodeRef)
		internal void FollowAnalyzerNode(AnalyzerTreeNodeData node, bool newTab, bool? useCodeRef) {
			var reference = (node as IMDTokenNode)?.Reference;
			var srcRef = (node as EntityNode)?.SourceRef;
			bool code = useCodeRef ?? srcRef is not null;
			if (code) {
				if (srcRef is not SourceRef sr)
					return;
				ShowReference(sr.Method, newTab, sr.ILOffset is uint ilOffset ? viewer => GoTo(viewer, sr.Method, ilOffset, sr.Reference) : null);
			}
			else if (reference is not null)
				ShowReference(reference, newTab, null);
		}

		void ShowReference(object reference, bool newTab, Func<CodeViewer, bool>? moveCaret) {
			if (treeModel.FindNode(reference) is TreeNode node)
				ShowNode(node, newTab, moveCaret);
		}

		// Moves the caret to the statement at the IL offset, or to the reference in that statement
		internal static bool GoTo(CodeViewer viewer, MethodDef method, uint ilOffset, object? reference) {
			var content = viewer.Content;
			if (content is null)
				return false;
			foreach (var info in content.MethodDebugInfos) {
				if (info.Method != method)
					continue;
				var statement = info.GetSourceStatementByCodeOffset(ilOffset);
				if (statement is null)
					continue;
				var textSpan = statement.Value.TextSpan;
				viewer.MoveCaret(FindLocation(viewer, content, textSpan.Start, textSpan.End, reference) ?? textSpan.Start);
				return true;
			}
			return false;
		}

		// Finds the reference on the statement's lines
		static int? FindLocation(CodeViewer viewer, DocumentViewerContent content, int start, int end, object? reference) {
			var document = viewer.Document;
			if ((uint)end > (uint)document.TextLength)
				return null;
			int lastLine = document.GetLineByOffset(end).LineNumber;
			foreach (var info in content.ReferenceCollection.FindFrom(start)) {
				if ((uint)info.TextSpan.Start > (uint)document.TextLength)
					break;
				int line = document.GetLineByOffset(info.TextSpan.Start).LineNumber;
				if (line > lastLine || (line == lastLine && info.TextSpan.Start > end))
					break;
				if (RefEquals(reference, info.Data.Reference))
					return info.TextSpan.Start;
			}
			return null;
		}

		static bool RefEquals(object? a, object? b) {
			if (Equals(a, b))
				return true;
			if (a is null || b is null)
				return false;

			{
				if (b is PropertyDef) {
					var tmp = a;
					a = b;
					b = tmp;
				}
				if (b is EventDef) {
					var tmp = a;
					a = b;
					b = tmp;
				}
			}

			const SigComparerOptions flags = SigComparerOptions.CompareDeclaringTypes | SigComparerOptions.PrivateScopeIsComparable;

			if (a is IType type)
				return new SigComparer().Equals(type, b as IType);

			if (a is IMethod method && method.IsMethod)
				return new SigComparer(flags).Equals(method, b as IMethod);

			if (a is IField field && field.IsField)
				return new SigComparer(flags).Equals(field, b as IField);

			if (a is PropertyDef prop) {
				if (new SigComparer(flags).Equals(prop, b as PropertyDef))
					return true;
				var bm = b as IMethod;
				return bm is not null &&
					(new SigComparer(flags).Equals(prop.GetMethod, bm) ||
					new SigComparer(flags).Equals(prop.SetMethod, bm));
			}

			if (a is EventDef evt) {
				if (new SigComparer(flags).Equals(evt, b as EventDef))
					return true;
				var bm = b as IMethod;
				return bm is not null &&
					(new SigComparer(flags).Equals(evt.AddMethod, bm) ||
					new SigComparer(flags).Equals(evt.InvokeMethod, bm) ||
					new SigComparer(flags).Equals(evt.RemoveMethod, bm));
			}

			Debug.Fail("Shouldn't be here");
			return false;
		}
	}
}
