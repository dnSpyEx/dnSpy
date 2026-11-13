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
using Avalonia.Media;
using Avalonia.Threading;
using dnSpy.Avalonia.TreeNodes;
using dnSpy.Contracts.Avalonia.Menus;
using dnSpy.Contracts.Decompiler;
using dnSpy.Contracts.Documents;

namespace dnSpy.Avalonia {
	// An extension's menu command. Exceptions thrown by the extension are reported, not rethrown.
	sealed class ExtensionMenuCommand {
		readonly Lazy<IMenuCommand, IMenuCommandMetadata> lazy;
		readonly DnSpyHost host;
		bool failed;
		bool reportedQueryException;

		public IMenuCommandMetadata Metadata => lazy.Metadata;
		public string Header => Metadata.Header ?? "???";
		public KeyGesture? Gesture { get; }

		public ExtensionMenuCommand(Lazy<IMenuCommand, IMenuCommandMetadata> lazy, DnSpyHost host) {
			this.lazy = lazy;
			this.host = host;
			if (!string.IsNullOrEmpty(lazy.Metadata.InputGesture)) {
				try {
					Gesture = KeyGesture.Parse(lazy.Metadata.InputGesture);
				}
				catch (Exception ex) {
					host.AddExtensionError($"Extension command '{Header}' has an invalid InputGesture '{lazy.Metadata.InputGesture}': {ex.Message}");
				}
			}
		}

		IMenuCommand? GetCommand() {
			if (failed)
				return null;
			try {
				return lazy.Value;
			}
			catch (Exception ex) {
				failed = true;
				host.AddExtensionError($"Couldn't create extension command '{Header}': {ex}");
				return null;
			}
		}

		public bool IsVisible(IMenuCommandContext context) => Query(context, (c, ctx) => c.IsVisible(ctx));
		public bool IsEnabled(IMenuCommandContext context) => Query(context, (c, ctx) => c.IsEnabled(ctx));

		bool Query(IMenuCommandContext context, Func<IMenuCommand, IMenuCommandContext, bool> query) {
			var command = GetCommand();
			if (command is null)
				return false;
			try {
				return query(command, context);
			}
			catch (Exception ex) {
				// It's called each time a menu is opened so only report it once
				if (!reportedQueryException) {
					reportedQueryException = true;
					host.AddExtensionError($"Extension command '{Header}' threw an exception: {ex}");
				}
				return false;
			}
		}

		// Returns false if it's disabled
		public bool Execute(IMenuCommandContext context) {
			if (!IsVisible(context) || !IsEnabled(context))
				return false;
			try {
				GetCommand()?.Execute(context);
			}
			catch (Exception ex) {
				host.AddExtensionError($"Extension command '{Header}' threw an exception: {ex}");
			}
			return true;
		}
	}

	// Avalonia extensions (*.ax.dll): their menu commands, keyboard shortcuts and events
	sealed partial class MainWindow {
		sealed class ExtensionMenuGroup {
			public Separator? Separator;
			public readonly List<(MenuItem item, ExtensionMenuCommand command)> Items = new List<(MenuItem item, ExtensionMenuCommand command)>();
		}

		ExtensionMenuCommand[] extensionCommands = Array.Empty<ExtensionMenuCommand>();
		readonly Dictionary<string, TabItem> extensionToolPanels = new Dictionary<string, TabItem>(StringComparer.Ordinal);
		// Errors are shown in a message box once the window is shown
		bool canShowExtensionErrors;

		internal DnSpyHost Host => host;

		void InitializeExtensions() {
			extensionCommands = host.MenuCommands.Select(a => new ExtensionMenuCommand(a, host)).ToArray();
			AddExtensionMainMenuItems();
			if (treeView.ContextMenu is ContextMenu treeViewMenu)
				AddExtensionContextMenuItems(treeViewMenu, fromCodeViewer: false);
			if (editContextMenuFactory is Func<ContextMenu> factory) {
				SetCodeViewerContextMenuFactory(() => {
					var menu = factory();
					AddExtensionContextMenuItems(menu, fromCodeViewer: true);
					return menu;
				});
			}
			if (extensionCommands.Any(a => a.Gesture is not null))
				AddHandler(KeyDownEvent, Extensions_PreviewKeyDown, RoutingStrategies.Tunnel);

			host.ExtensionErrorAdded += (s, message) => {
				if (canShowExtensionErrors)
					Dispatcher.UIThread.Post(() => ShowExtensionErrors(new[] { message }));
			};
			host.LoadExtensions();
			Opened += (s, e) => Dispatcher.UIThread.Post(() => {
				host.OnAppLoaded();
				canShowExtensionErrors = true;
				if (host.ExtensionErrors.Count > 0)
					ShowExtensionErrors(host.ExtensionErrors);
			}, DispatcherPriority.Background);
			Closed += (s, e) => host.OnAppExit();
		}

		// The full messages are written to stderr
		void ShowExtensionErrors(IEnumerable<string> messages) {
			static string Shorten(string message) {
				var lines = message.Split('\n');
				return lines.Length <= 4 ? message : string.Join("\n", lines.Take(4)) + "\n...";
			}
			_ = Dialogs.MessageBox.ShowAsync(this, "Extension errors:\n\n" + string.Join("\n\n", messages.Select(Shorten)), "dnSpy");
		}

		static string NormalizeMenuHeader(string header) => header.Replace("_", string.Empty).Trim();

		void AddExtensionMainMenuItems() {
			if (editMenu.Parent is not Menu mainMenu)
				return;
			var byMenu = extensionCommands.Where(a => !string.IsNullOrWhiteSpace(a.Metadata.MainMenu)).GroupBy(a => NormalizeMenuHeader(a.Metadata.MainMenu!), StringComparer.OrdinalIgnoreCase);
			foreach (var commands in byMenu) {
				var topLevelItem = mainMenu.Items.OfType<MenuItem>().FirstOrDefault(a => a.Header is string header && StringComparer.OrdinalIgnoreCase.Equals(NormalizeMenuHeader(header), commands.Key));
				bool isNewMenu = topLevelItem is null;
				if (topLevelItem is null) {
					topLevelItem = new MenuItem { Header = commands.First().Metadata.MainMenu };
					mainMenu.Items.Add(topLevelItem);
				}
				var groups = AddExtensionMenuItems(topLevelItem.Items, commands, MenuCommandSource.MainMenu, separatorFirst: !isNewMenu);
				var menuItem = topLevelItem;
				menuItem.SubmenuOpened += (s, e) => {
					if (e.Source == menuItem)
						UpdateExtensionMenuItems(groups, MenuCommandSource.MainMenu);
				};
			}
		}

		void AddExtensionContextMenuItems(ContextMenu menu, bool fromCodeViewer) {
			var kind = fromCodeViewer ? ContextMenus.CodeViewer : ContextMenus.TreeView;
			var source = fromCodeViewer ? MenuCommandSource.CodeViewerContextMenu : MenuCommandSource.TreeViewContextMenu;
			var commands = extensionCommands.Where(a => (a.Metadata.ContextMenus & kind) != 0).ToArray();
			if (commands.Length == 0)
				return;
			var groups = AddExtensionMenuItems(menu.Items, commands, source, separatorFirst: true);
			menu.Opening += (s, e) => UpdateExtensionMenuItems(groups, source);
		}

		// Commands are sorted by group (the group with the lowest order first) and order with a separator between the groups
		List<ExtensionMenuGroup> AddExtensionMenuItems(ItemCollection items, IEnumerable<ExtensionMenuCommand> commands, MenuCommandSource source, bool separatorFirst) {
			var groups = new List<ExtensionMenuGroup>();
			var sortedGroups = commands.GroupBy(a => a.Metadata.Group ?? string.Empty, StringComparer.Ordinal).OrderBy(a => a.Min(b => b.Metadata.Order));
			foreach (var commandGroup in sortedGroups) {
				var group = new ExtensionMenuGroup();
				if (separatorFirst || groups.Count > 0) {
					group.Separator = new Separator();
					items.Add(group.Separator);
				}
				foreach (var command in commandGroup.OrderBy(a => a.Metadata.Order)) {
					var item = new MenuItem { Header = command.Header, InputGesture = command.Gesture };
					item.Click += (s, e) => command.Execute(CreateMenuCommandContext(source));
					items.Add(item);
					group.Items.Add((item, command));
				}
				groups.Add(group);
			}
			return groups;
		}

		void UpdateExtensionMenuItems(List<ExtensionMenuGroup> groups, MenuCommandSource source) {
			var context = CreateMenuCommandContext(source);
			foreach (var group in groups) {
				bool anyVisible = false;
				foreach (var (item, command) in group.Items) {
					bool visible = command.IsVisible(context);
					item.IsVisible = visible;
					item.IsEnabled = visible && command.IsEnabled(context);
					anyVisible |= visible;
				}
				if (group.Separator is not null)
					group.Separator.IsVisible = anyVisible;
			}
		}

		void Extensions_PreviewKeyDown(object? sender, KeyEventArgs e) {
			if (e.Handled)
				return;
			foreach (var command in extensionCommands) {
				if (command.Gesture is null || !command.Gesture.Matches(e))
					continue;
				var context = CreateMenuCommandContext(MenuCommandSource.KeyboardShortcut);
				if (!command.IsVisible(context) || !command.IsEnabled(context))
					continue;
				e.Handled = true;
				// The command could show a modal dialog
				Dispatcher.UIThread.Post(() => command.Execute(context));
				return;
			}
		}

		IMenuCommandContext CreateMenuCommandContext(MenuCommandSource source) => new MenuCommandContext(this, source);

		void ShowExtensionToolPanel(string id, string header, object content) {
			var control = content as Control ?? new TextBox {
				Text = content.ToString(),
				IsReadOnly = true,
				AcceptsReturn = true,
				TextWrapping = TextWrapping.NoWrap,
				FontFamily = CodeViewer.FontFamily,
			};
			if (extensionToolPanels.TryGetValue(id, out var oldTab)) {
				HideToolPanel(oldTab);
				oldTab.Content = null;
			}
			var tab = CreateToolPanel(header, control);
			extensionToolPanels[id] = tab;
			ShowToolPanel(tab);
		}

		bool GoToReference(object reference, bool newTab) {
			var node = treeModel.FindNode(reference);
			if (node is null)
				return false;
			if (newTab)
				OpenInNewTab(node);
			else
				SelectNode(node);
			return true;
		}

		// A snapshot of the window's state except the decompiled text which is read when it's needed
		sealed class MenuCommandContext : IMenuCommandContext {
			readonly MainWindow window;
			readonly Controls.CodeViewer codeViewer;
			string? activeTabText;

			public MenuCommandSource Source { get; }
			public IDsDocumentService DocumentService => window.host.DocumentService;
			public IDecompiler Decompiler { get; }
			public object? SelectedReference { get; }
			public IReadOnlyList<object> SelectedReferences { get; }
			public IDsDocument? SelectedDocument { get; }
			public string? SelectedNodeText { get; }
			public object? ActiveTabReference { get; }
			public string ActiveTabText => activeTabText ??= codeViewer.Text ?? string.Empty;
			public int CaretOffset { get; }
			public object? CaretReference { get; }

			public MenuCommandContext(MainWindow window, MenuCommandSource source) {
				this.window = window;
				codeViewer = window.CodeViewer;
				Source = source;
				Decompiler = window.host.DecompilerService.Decompiler;
				var node = window.treeView.SelectedItem as TreeNode;
				if (node is PlaceholderNode)
					node = null;
				SelectedReference = node?.Reference;
				SelectedReferences = window.treeView.SelectedItems.OfType<TreeNode>().Select(a => a.Reference).OfType<object>().ToArray();
				for (var n = node; n is not null; n = n.Parent) {
					if (n is DocumentNode documentNode) {
						SelectedDocument = documentNode.Document;
						break;
					}
				}
				SelectedNodeText = node?.ToString();
				ActiveTabReference = window.CurrentNode?.Reference;
				CaretOffset = codeViewer.CaretOffset;
				CaretReference = codeViewer.Content?.ReferenceCollection.Find(CaretOffset)?.Data.Reference;
			}

			public void ShowMessage(string message, string? title) =>
				_ = Dialogs.MessageBox.ShowAsync(window, message, title ?? "dnSpy");

			public void ShowToolPanel(string id, string header, object content) =>
				window.ShowExtensionToolPanel(id ?? throw new ArgumentNullException(nameof(id)), header ?? string.Empty, content ?? throw new ArgumentNullException(nameof(content)));

			public bool GoToReference(object reference, bool newTab) =>
				reference is not null && window.GoToReference(reference, newTab);
		}
	}
}
