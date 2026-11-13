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

// The analyzer nodes are linked from the WPF analyzer where they derive from TreeNodeData
global using TreeNodeData = dnSpy.Analyzer.TreeNodes.AnalyzerTreeNodeData;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using dnlib.DotNet;
using dnSpy.Analyzer.Properties;
using dnSpy.Avalonia.Controls;
using dnSpy.Avalonia.Images;
using dnSpy.Contracts.Decompiler;
using dnSpy.Contracts.Documents;
using dnSpy.Contracts.Images;
using dnSpy.Contracts.Text;

namespace dnSpy.Analyzer {
	interface IAnalyzerService {
		void OnActivated(TreeNodes.AnalyzerTreeNodeData node);
	}
}

namespace dnSpy.Analyzer.TreeNodes {
	interface IAnalyzerTreeNodeDataContext {
		bool ShowToken { get; }
		IDecompiler Decompiler { get; }
		IDotNetImageService DotNetImageService { get; }
		IDsDocumentService DocumentService { get; }
		IAnalyzerService AnalyzerService { get; }
	}

	// The Avalonia version of the WPF analyzer node base class. The nodes in Extensions/dnSpy.Analyzer/TreeNodes
	// are compiled against it. It's also the analyzer tree view's view model.
	abstract class AnalyzerTreeNodeData : INotifyPropertyChanged {
		public event PropertyChangedEventHandler? PropertyChanged;

#pragma warning disable CS8618 // Non-nullable field is uninitialized.
		public IAnalyzerTreeNodeDataContext Context { get; set; }
#pragma warning restore CS8618 // Non-nullable field is uninitialized.
		public AnalyzerTreeNodeData? Parent { get; private set; }
		public ObservableCollection<AnalyzerTreeNodeData> Children { get; } = new ObservableCollection<AnalyzerTreeNodeData>();
		// The WPF nodes access their tree node with this property, here it's the node itself
		public AnalyzerTreeNodeData TreeNode => this;

		bool lazyLoading;
		bool isExpanded;
		ColoredText? text;

		// If true, the children are created by CreateChildren() the next time the node is expanded
		public bool LazyLoading {
			get => lazyLoading;
			set {
				if (lazyLoading == value)
					return;
				lazyLoading = value;
				if (value) {
					// The placeholder makes the tree view show an expander
					Children.Clear();
					Children.Add(new PlaceholderNode());
					if (isExpanded) {
						isExpanded = false;
						OnPropertyChanged(nameof(IsExpanded));
					}
				}
			}
		}

		public bool IsExpanded {
			get => isExpanded;
			set {
				if (isExpanded == value)
					return;
				isExpanded = value;
				if (value)
					EnsureChildrenLoaded();
				OnPropertyChanged(nameof(IsExpanded));
				OnIsExpandedChanged(value);
			}
		}

		public ColoredText Text {
			get {
				if (text is null) {
					text = new ColoredText();
					Write(text, Context.Decompiler);
				}
				return text;
			}
		}

		public Bitmap? Icon => ImageCache.Get(GetIcon(Context.DotNetImageService).Name);

		protected abstract ImageReference GetIcon(IDotNetImageService dnImgMgr);
		protected abstract void Write(ITextColorWriter output, IDecompiler decompiler);

		// Called when it's added to its parent
		public virtual void Initialize() { }
		public virtual IEnumerable<TreeNodeData> CreateChildren() => Array.Empty<TreeNodeData>();
		// Called when it's double clicked or Enter is pressed
		public virtual bool Activate() => false;
		public virtual void OnIsExpandedChanged(bool isExpanded) { }
		public abstract bool HandleAssemblyListChanged(IDsDocument[] removedAssemblies, IDsDocument[] addedAssemblies);
		public abstract bool HandleModelUpdated(IDsDocument[] documents);

		public void EnsureChildrenLoaded() {
			if (!lazyLoading)
				return;
			lazyLoading = false;
			Children.Clear();
			foreach (var child in CreateChildren())
				AddChild(child);
		}

		// Children are sorted by their text like the WPF analyzer does
		public void AddChild(AnalyzerTreeNodeData child) {
			child.Parent = this;
			child.Context ??= Context;
			child.Initialize();
			var name = child.ToString();
			int index = 0;
			while (index < Children.Count && StringComparer.OrdinalIgnoreCase.Compare(Children[index].ToString(), name) <= 0)
				index++;
			Children.Insert(index, child);
		}

		public void RefreshText() {
			text = null;
			OnPropertyChanged(nameof(Text));
			foreach (var child in Children)
				child.RefreshText();
		}

		public sealed override string ToString() => ToString(Context.Decompiler);

		public string ToString(IDecompiler decompiler) {
			var output = new StringBuilderTextColorOutput();
			Write(output, decompiler);
			return output.ToString();
		}

		public IEnumerable<AnalyzerTreeNodeData> DescendantsAndSelf() {
			yield return this;
			foreach (var child in Children) {
				foreach (var node in child.DescendantsAndSelf())
					yield return node;
			}
		}

		public static void CancelSelfAndChildren(AnalyzerTreeNodeData node) {
			foreach (var c in node.DescendantsAndSelf().ToArray()) {
				if (c is IAsyncCancellable id)
					id.Cancel();
			}
		}

		public static void HandleAssemblyListChanged(AnalyzerTreeNodeData node, IDsDocument[] removedAssemblies, IDsDocument[] addedAssemblies) {
			var children = node.Children.ToArray();
			for (int i = children.Length - 1; i >= 0; i--) {
				var c = children[i];
				if (!c.HandleAssemblyListChanged(removedAssemblies, addedAssemblies)) {
					CancelSelfAndChildren(c);
					node.Children.RemoveAt(i);
				}
			}
		}

		public static void HandleModelUpdated(AnalyzerTreeNodeData node, IDsDocument[] documents) {
			var children = node.Children.ToArray();
			for (int i = children.Length - 1; i >= 0; i--) {
				var c = children[i];
				if (!c.HandleModelUpdated(documents)) {
					CancelSelfAndChildren(c);
					node.Children.RemoveAt(i);
				}
			}
		}

		protected IMemberRef GetOriginalCodeLocation(IMemberRef member) {
			// Emulate the original code. Only the C# override returned something other than the input
			if (Context.Decompiler.UniqueGuid != DecompilerConstants.LANGUAGE_CSHARP_ILSPY)
				return member;
			if (!Context.Decompiler.Settings.GetBoolean(DecompilerOptionConstants.AnonymousMethods_GUID))
				return member;
			return Helpers.GetOriginalCodeLocation(member);
		}

		protected void OnPropertyChanged(string propertyName) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

		sealed class PlaceholderNode : AnalyzerTreeNodeData {
			protected override ImageReference GetIcon(IDotNetImageService dnImgMgr) => default;
			protected override void Write(ITextColorWriter output, IDecompiler decompiler) { }
			public override bool HandleAssemblyListChanged(IDsDocument[] removedAssemblies, IDsDocument[] addedAssemblies) => true;
			public override bool HandleModelUpdated(IDsDocument[] documents) => true;
		}
	}

	// Shows a message, eg. "Searching..."
	sealed class MessageNode : AnalyzerTreeNodeData {
		readonly string message;
		readonly bool isError;

		public MessageNode(string message, bool isError = false) {
			this.message = message;
			this.isError = isError;
		}

		protected override ImageReference GetIcon(IDotNetImageService dnImgMgr) => new ImageReference(null, isError ? DsImageStrings.StatusError : DsImageStrings.Search);
		protected override void Write(ITextColorWriter output, IDecompiler decompiler) => output.Write(isError ? BoxedTextColor.Error : BoxedTextColor.Text, message);
		public override bool HandleAssemblyListChanged(IDsDocument[] removedAssemblies, IDsDocument[] addedAssemblies) => true;
		public override bool HandleModelUpdated(IDsDocument[] documents) => true;
	}

	// Base class for analyzer nodes that perform a search. The search runs in the background and the
	// results are added when they're found.
	abstract partial class SearchNode : AnalyzerTreeNodeData, IAsyncCancellable {
		CancellationTokenSource? cancellation;
		bool completed;

		protected SearchNode() {
		}

		public override void Initialize() => TreeNode.LazyLoading = true;
		protected override ImageReference GetIcon(IDotNetImageService dnImgMgr) => new ImageReference(null, DsImageStrings.Search);

		public override IEnumerable<TreeNodeData> CreateChildren() {
			StartSearch();
			return Array.Empty<TreeNodeData>();
		}

		protected abstract IEnumerable<AnalyzerTreeNodeData> FetchChildren(CancellationToken ct);
		internal IEnumerable<AnalyzerTreeNodeData> FetchChildrenInternal(CancellationToken token) => FetchChildren(token);

		void StartSearch() {
			Debug2.Assert(cancellation is null);
			var cts = cancellation = new CancellationTokenSource();
			completed = false;
			var searching = new MessageNode(dnSpy_Analyzer_Resources.Searching);
			AddChild(searching);
			var token = cts.Token;
			Task.Run(() => {
				var found = new List<AnalyzerTreeNodeData>();
				Exception? error = null;
				try {
					var sw = Stopwatch.StartNew();
					foreach (var child in FetchChildren(token)) {
						token.ThrowIfCancellationRequested();
						found.Add(child);
						// Show the results in batches so the UI thread isn't flooded
						if (sw.ElapsedMilliseconds >= 100) {
							Post(cts, found.ToArray());
							found.Clear();
							sw.Restart();
						}
					}
				}
				catch (OperationCanceledException) when (token.IsCancellationRequested) {
					return;
				}
				catch (Exception ex) {
					error = ex;
				}
				Post(cts, found.ToArray());
				Dispatcher.UIThread.Post(() => {
					if (cancellation != cts)
						return;
					Children.Remove(searching);
					if (error is not null)
						AddChild(new MessageNode(error.Message, isError: true));
					completed = true;
					cancellation = null;
					cts.Dispose();
				});
			});
		}

		void Post(CancellationTokenSource cts, AnalyzerTreeNodeData[] nodes) {
			if (nodes.Length == 0)
				return;
			Dispatcher.UIThread.Post(() => {
				if (cancellation != cts)
					return;
				foreach (var node in nodes)
					AddChild(node);
			});
		}

		public override void OnIsExpandedChanged(bool isExpanded) {
			// Restart an unfinished search the next time it's expanded
			if (!isExpanded && !completed && cancellation is not null)
				CancelAndClearChildren();
		}

		public override bool HandleAssemblyListChanged(IDsDocument[] removedAssemblies, IDsDocument[] addedAssemblies) {
			// only cancel a running analysis if user has manually added/removed assemblies
			bool manualAdd = false;
			foreach (var asm in addedAssemblies) {
				if (!asm.IsAutoLoaded)
					manualAdd = true;
			}
			if (removedAssemblies.Length > 0 || manualAdd) {
				CancelAndClearChildren();
			}
			return true;
		}

		public override bool HandleModelUpdated(IDsDocument[] documents) {
			CancelAndClearChildren();
			return true;
		}

		void CancelAndClearChildren() {
			CancelSelfAndChildren(this);
			completed = false;
			// It also removes the children
			TreeNode.LazyLoading = true;
		}

		public void Cancel() {
			cancellation?.Cancel();
			cancellation = null;
		}
	}
}
