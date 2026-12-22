/*
    Copyright (C) 2014-2026 de4dot@gmail.com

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
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using dnlib.DotNet;
using dnSpy.Avalonia.Debugger;
using dnSpy.Avalonia.Dialogs;
using dnSpy.Avalonia.TreeNodes;
using dnSpy.Avalonia.UI;
using dnSpy.Contracts.Decompiler.XmlDoc;
using dnSpy.Contracts.Documents;
using dnSpy.Contracts.Utilities;

namespace dnSpy.Avalonia {
	// File menu (recent files, lists, reload, export), go to and copy commands, options and the saved window state
	sealed partial class MainWindow {
		AppSettings appSettings = null!;
		WindowState stateBeforeFullScreen;

		internal AppSettings AppSettings => appSettings;

		// Called before the files are loaded
		void InitializeBrowsing() {
			appSettings = host.AppSettings;
			TreeNode.ShowTokens = appSettings.ShowTokens;
			appSettings.Changed += (s, e) => ApplyAppSettings();
			if (appSettings.WindowWidth >= 300 && appSettings.WindowHeight >= 200) {
				Width = appSettings.WindowWidth;
				Height = appSettings.WindowHeight;
			}
			if (appSettings.IsMaximized)
				WindowState = WindowState.Maximized;
			ApplyAppSettings();
			recentFilesMenu.Items.Add(new MenuItem());
			fileMenu.SubmenuOpened += (s, e) => {
				if (e.Source == fileMenu)
					UpdateFileMenu();
			};
			editMenu.SubmenuOpened += (s, e) => UpdateGoToMenuItems();
			viewMenu.SubmenuOpened += (s, e) => {
				wordWrapMenuItem.IsChecked = appSettings.WordWrap;
				lineNumbersMenuItem.IsChecked = appSettings.ShowLineNumbers;
			};
			AddHandler(PointerWheelChangedEvent, Window_PointerWheelChanged, RoutingStrategies.Tunnel);
			Closed += (s, e) => SaveWindowState();
			host.GetOrderedDocuments = () => treeModel.Roots.Select(a => a.Document).ToArray();
		}

		void ApplyCommandLineArgs(CommandLineArgs args) {
			if (args.Theme is not null) {
				appSettings.Theme = args.Theme;
				appSettings.OnChanged();
			}
			if (args.Language is string language &&
				host.DecompilerService.AllDecompilers.FirstOrDefault(a => StringComparer.OrdinalIgnoreCase.Equals(a.UniqueNameUI, language) || Guid.TryParse(language, out var guid) && (a.UniqueGuid == guid || a.GenericGuid == guid)) is { } decompiler)
				host.DecompilerService.Decompiler = decompiler;
			if (args.SelectMember is not null)
				SelectMember(args.SelectMember);
			if (args.SearchText is not null || args.SearchType is not null || args.SearchLocation is not null) {
				ShowSearch();
				if (args.SearchType is { } searchType)
					SearchPanel.Settings.SearchType = searchType;
				if (args.SearchLocation is { } searchLocation)
					SearchPanel.Settings.SearchLocation = searchLocation;
				if (args.SearchText is not null)
					SearchPanel.SearchText = args.SearchText;
			}
			if (args.FullScreen)
				Opened += (s, e) => ToggleFullScreen();
			if (args.ProcessId is int pid)
				Opened += (s, e) => _ = AttachToProcessAsync($"process {pid}", null, new[] { pid });
			else if (args.ProcessName is string processName)
				Opened += (s, e) => _ = AttachToProcessAsync($"'{processName}'", new[] { processName }, null);
		}

		// A token in the selected module or an XML doc ID in any module
		internal bool SelectMember(string text) {
			if (text.Length > 0 && char.IsDigit(text[0]))
				return GetSelectedModules().FirstOrDefault() is ModuleDef module && GoToToken(module, text);
			foreach (var module in GetSelectedModules().Concat(host.DocumentService.GetDocuments().Select(a => a.ModuleDef).OfType<ModuleDef>()).Distinct()) {
				if (text.StartsWith("N:", StringComparison.Ordinal)) {
					if ((treeModel.FindNode(module) as ModuleDocumentNode)?.FindNamespace(text.Substring(2)) is TreeNode node) {
						ShowNode(node, newTab: false, moveCaret: null);
						return true;
					}
				}
				else if (XmlDocKeyProvider.FindMemberByKey(module, text) is IMemberRef member)
					return GoToDefinition(member);
			}
			return false;
		}

		async Task AttachToProcessAsync(string text, string[]? names, int[]? pids) {
			var processes = await debugger.AttachableProcesses.GetAttachableProcessesAsync(names, pids, null, default);
			if (processes.Length != 0)
				processes[0].Attach();
			else
				await MessageBox.ShowAsync(this, $"Can't attach to {text}. It isn't running or it isn't a .NET program.", "dnSpy");
		}

		void ApplyAppSettings() {
			SetTheme(appSettings.Theme switch {
				"Dark" => ThemeVariant.Dark,
				"Light" => ThemeVariant.Light,
				_ => ThemeVariant.Default,
			});
			foreach (var viewer in documentTabs.Select(a => a.Viewer).Concat(disassemblyTabs.Select(a => a.Viewer)))
				viewer.ApplySettings(appSettings);
			if (TreeNode.ShowTokens != appSettings.ShowTokens) {
				TreeNode.ShowTokens = appSettings.ShowTokens;
				foreach (var root in treeModel.Roots)
					root.RefreshText();
			}
		}

		void Options_Click(object? sender, RoutedEventArgs e) => ShowOptions();
		internal void ShowOptions() {
			if (!new OptionsDialog(appSettings, host.DecompilerService.AllDecompilers, host.BamlSettings).ShowModal(this))
				return;
			appSettings.OnChanged();
			RefreshDocumentTabs();
		}

		void WordWrap_Click(object? sender, RoutedEventArgs e) => ToggleWordWrap();
		void ToggleWordWrap() {
			appSettings.WordWrap = !appSettings.WordWrap;
			appSettings.OnChanged();
		}
		void LineNumbers_Click(object? sender, RoutedEventArgs e) {
			appSettings.ShowLineNumbers = !appSettings.ShowLineNumbers;
			appSettings.OnChanged();
		}
		void ZoomIn_Click(object? sender, RoutedEventArgs e) => Zoom(1);
		void ZoomOut_Click(object? sender, RoutedEventArgs e) => Zoom(-1);
		void ResetZoom_Click(object? sender, RoutedEventArgs e) => SetFontSize(AppSettings.DefaultFontSize);
		void Zoom(int delta) => SetFontSize(appSettings.FontSize + delta);
		void SetFontSize(double size) {
			appSettings.FontSize = Math.Clamp(size, AppSettings.MinFontSize, AppSettings.MaxFontSize);
			appSettings.OnChanged();
		}

		void Window_PointerWheelChanged(object? sender, PointerWheelEventArgs e) {
			if (e.KeyModifiers != KeyModifiers.Control || e.Delta.Y == 0 || !CodeViewer.IsPointerOver)
				return;
			Zoom(Math.Sign(e.Delta.Y));
			e.Handled = true;
		}

		void FullScreen_Click(object? sender, RoutedEventArgs e) => ToggleFullScreen();
		void ToggleFullScreen() {
			if (WindowState == WindowState.FullScreen)
				WindowState = stateBeforeFullScreen;
			else {
				stateBeforeFullScreen = WindowState;
				WindowState = WindowState.FullScreen;
			}
		}

		// Returns true if the key was handled
		bool HandleBrowsingKey(KeyEventArgs e) {
			switch (e.Key) {
			case Key.F when e.KeyModifiers == KeyModifiers.Control:
				ShowFind();
				return true;
			case Key.D when e.KeyModifiers == KeyModifiers.Control:
				_ = GoToTokenAsync();
				return true;
			case Key.G when e.KeyModifiers == KeyModifiers.Control:
				_ = GoToLineAsync();
				return true;
			case Key.Enter when e.KeyModifiers == (KeyModifiers.Shift | KeyModifiers.Alt):
				ToggleFullScreen();
				return true;
			case Key.N when e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Alt):
				ShowScript();
				return true;
			case Key.W when e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Alt):
				ToggleWordWrap();
				return true;
			case Key.OemPlus or Key.Add when (e.KeyModifiers & ~KeyModifiers.Shift) == KeyModifiers.Control:
				Zoom(1);
				return true;
			case Key.OemMinus or Key.Subtract when e.KeyModifiers == KeyModifiers.Control:
				Zoom(-1);
				return true;
			case Key.D0 or Key.NumPad0 when e.KeyModifiers == KeyModifiers.Control:
				SetFontSize(AppSettings.DefaultFontSize);
				return true;
			default:
				return false;
			}
		}

		// Find in the decompiled code or the disassembly
		void Find_Click(object? sender, RoutedEventArgs e) => ShowFind();
		internal void ShowFind() {
			if (GetActiveHexPanel() is Hex.HexEditorPanel hexPanel) {
				hexPanel.ShowFind();
				return;
			}
			var viewer = GetActiveDisassemblyTab()?.Viewer ?? CodeViewer;
			viewer.SearchPanel.Open();
			if (viewer.SelectionLength != 0 && viewer.SelectedText.IndexOf('\n') < 0)
				viewer.SearchPanel.SearchPattern = viewer.SelectedText;
			viewer.SearchPanel.Reactivate();
		}

		// File menu

		void UpdateFileMenu() {
			recentFilesMenu.Items.Clear();
			foreach (var filename in appSettings.RecentFiles) {
				// _ is an access key
				var menuItem = new MenuItem { Header = filename.Replace("_", "__") };
				menuItem.Click += (s, e) => {
					if (File.Exists(filename))
						OpenFiles(new[] { filename }, select: true);
					else {
						appSettings.RecentFiles.Remove(filename);
						_ = MessageBox.ShowAsync(this, $"The file doesn't exist:\n\n{filename}", "dnSpy");
					}
				};
				recentFilesMenu.Items.Add(menuItem);
			}
			recentFilesMenu.IsEnabled = appSettings.RecentFiles.Count != 0;
			exportMenuItem.IsEnabled = GetSelectedModules().Length != 0;
			saveCodeMenuItem.IsEnabled = CurrentNode is not null;
			loadDependenciesMenuItem.IsEnabled = GetSelectedModules().Length != 0;
		}

		void OpenRuntimeAssembly_Click(object? sender, RoutedEventArgs e) {
			var dialog = new RuntimeAssembliesDialog();
			if (dialog.ShowModal(this))
				OpenFiles(dialog.SelectedFilenames, select: true);
		}

		void OpenList_Click(object? sender, RoutedEventArgs e) => _ = OpenListAsync();
		internal async Task OpenListAsync() {
			var dialog = new AssemblyListsDialog(host.AssemblyLists);
			if (!dialog.ShowModal(this) || dialog.SelectedName is not string name || name == host.AssemblyLists.CurrentName)
				return;
			if (!await ConfirmCloseModifiedAsync(host.DocumentService.GetDocuments()))
				return;
			if (host.SaveDocuments)
				host.UpdateCurrentAssemblyList();
			host.AssemblyLists.CurrentName = name;
			host.SaveDocuments = true;
			ReplaceDocuments(host.AssemblyLists.Lists[name].ToArray());
		}

		void ReloadAll_Click(object? sender, RoutedEventArgs e) => _ = ReloadAllAsync();
		// Reads all files again
		internal async Task ReloadAllAsync() {
			if (!await ConfirmCloseModifiedAsync(host.DocumentService.GetDocuments()))
				return;
			var infos = host.GetDocumentInfos();
			var tabs = GetSavedTabs();
			ReplaceDocuments(infos);
			RestoreTabs(tabs);
		}

		void ReplaceDocuments(IEnumerable<DsDocumentInfo> infos) {
			host.DocumentService.Clear();
			treeModel.SyncWithDocumentService();
			ClearHistory();
			LoadDocuments(infos);
		}

		void LoadDocuments(IEnumerable<DsDocumentInfo> infos) {
			using (host.DocumentService.DisableAssemblyLoad()) {
				foreach (var info in infos) {
					if (host.DocumentService.TryGetOrCreate(info) is IDsDocument document)
						treeModel.GetOrAddNode(document);
				}
			}
		}

		void SortAssemblies_Click(object? sender, RoutedEventArgs e) => treeModel.Sort();

		void CloseFrameworkAssemblies_Click(object? sender, RoutedEventArgs e) =>
			CloseDocuments(a => FrameworkFileUtils.IsFrameworkAssembly(a.Filename, a.AssemblyDef?.Name));
		void CloseMissingFiles_Click(object? sender, RoutedEventArgs e) =>
			CloseDocuments(a => a.Filename.Length != 0 && a.SerializedDocument?.Type == DocumentConstants.DOCUMENTTYPE_FILE && !File.Exists(a.Filename));

		async void CloseDocuments(Func<IDsDocument, bool> predicate) {
			var nodes = treeModel.Roots.Where(a => predicate(a.Document)).ToArray();
			if (nodes.Length == 0 || !await ConfirmCloseModifiedAsync(nodes.Select(a => a.Document)))
				return;
			treeModel.Remove(nodes);
			treeModel.SyncWithDocumentService();
			ClearHistory();
		}

		void LoadDependencies_Click(object? sender, RoutedEventArgs e) => LoadDependencies();
		// Loads all assemblies the selected modules reference, and the assemblies they reference, etc
		internal void LoadDependencies() {
			var visited = new HashSet<ModuleDef>();
			var modules = new Stack<ModuleDef>(GetSelectedModules());
			while (modules.Count != 0) {
				var module = modules.Pop();
				if (!visited.Add(module))
					continue;
				foreach (var asmRef in module.GetAssemblyRefs()) {
					if (host.DocumentService.Resolve(asmRef, module)?.ModuleDef is ModuleDef reference)
						modules.Push(reference);
				}
			}
			treeModel.SyncWithDocumentService();
		}

		ModuleDef[] GetSelectedModules() => treeView.SelectedItems.OfType<TreeNode>().SelectMany(node => {
			for (var n = node; n is not null; n = n.Parent) {
				if (n is ModuleDocumentNode moduleNode)
					return new[] { moduleNode.Module };
				if (n is AssemblyDocumentNode asmNode)
					return asmNode.Document.AssemblyDef?.Modules.ToArray() ?? Array.Empty<ModuleDef>();
			}
			return Array.Empty<ModuleDef>();
		}).Distinct().ToArray();

		void ExportToProject_Click(object? sender, RoutedEventArgs e) => ExportToProject();
		internal void ExportToProject() {
			var modules = GetSelectedModules();
			if (modules.Length != 0)
				new ExportProjectDialog(modules, host.DocumentService, host.DecompilerService, host.BamlDecompiler, host.XamlOutputOptionsProvider).ShowModal(this);
		}

		async void SaveCode_Click(object? sender, RoutedEventArgs e) {
			if (CurrentNode is not TreeNode node)
				return;
			var name = node.ToString() ?? "code";
			var nameEnd = name.IndexOfAny(new[] { '(', ' ' });
			if (nameEnd > 0)
				name = name.Substring(0, nameEnd);
			var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions {
				Title = "Save Code",
				SuggestedFileName = string.Concat(name.Split(Path.GetInvalidFileNameChars())) + host.DecompilerService.Decompiler.FileExtension,
			});
			if (file?.TryGetLocalPath() is not string filename)
				return;
			try {
				File.WriteAllText(filename, CodeViewer.Text);
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) {
				await MessageBox.ShowAsync(this, $"Couldn't save '{filename}':\n\n{ex.Message}", "dnSpy");
			}
		}

		// Go to

		ModuleDef? GetCurrentModule() => GetEditTarget(CodeViewer.IsKeyboardFocusWithin).module ?? GetSelectedModules().FirstOrDefault();

		void UpdateGoToMenuItems() {
			var module = GetCurrentModule();
			goToTokenMenuItem.IsEnabled = module is not null;
			goToEntryPointMenuItem.IsEnabled = module?.EntryPoint is not null;
			goToModuleCctorMenuItem.IsEnabled = module?.GlobalType?.FindStaticConstructor() is not null;
		}

		void GoToToken_Click(object? sender, RoutedEventArgs e) => _ = GoToTokenAsync();
		void GoToLine_Click(object? sender, RoutedEventArgs e) => _ = GoToLineAsync();
		void GoToEntryPoint_Click(object? sender, RoutedEventArgs e) => GoToDefinition(GetCurrentModule()?.EntryPoint);
		void GoToModuleCctor_Click(object? sender, RoutedEventArgs e) => GoToDefinition(GetCurrentModule()?.GlobalType?.FindStaticConstructor());

		bool GoToDefinition(object? reference) {
			if (treeModel.FindNode(reference) is not TreeNode node)
				return false;
			ShowNode(node, newTab: false, moveCaret: null);
			return true;
		}

		async Task GoToTokenAsync() {
			if (GetCurrentModule() is not ModuleDef module)
				return;
			var text = await InputBox.ShowAsync(this, "Go to Metadata Token", $"Token in {module.Name} (hex):", string.Empty);
			if (text is not null && !GoToToken(module, text))
				await MessageBox.ShowAsync(this, $"Invalid token: {text}", "dnSpy");
		}

		internal bool GoToToken(ModuleDef module, string text) {
			text = text.Trim();
			if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
				text = text.Substring(2);
			return uint.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint token) &&
				module is ModuleDefMD moduleMD && GoToDefinition(moduleMD.ResolveToken(token));
		}

		async Task GoToLineAsync() {
			var viewer = GetActiveDisassemblyTab()?.Viewer ?? CodeViewer;
			var text = await InputBox.ShowAsync(this, "Go to Line", $"Line (1 - {viewer.Document.LineCount}):", viewer.TextArea.Caret.Line.ToString(CultureInfo.InvariantCulture));
			if (text is null)
				return;
			if (int.TryParse(text, out int line) && line >= 1 && line <= viewer.Document.LineCount) {
				viewer.MoveCaret(viewer.Document.GetLineByNumber(line).Offset);
				viewer.Focus();
			}
			else
				await MessageBox.ShowAsync(this, $"Invalid line: {text}", "dnSpy");
		}

		// Copy commands and other commands in the tree view's and code viewer's context menus

		internal object? GetReference(bool fromCodeViewer) {
			if (fromCodeViewer) {
				var data = CodeViewer.Content?.ReferenceCollection.Find(CodeViewer.CaretOffset)?.Data;
				return data?.IsLocal == false ? data.Value.Reference : null;
			}
			return (treeView.SelectedItem as TreeNode)?.Reference;
		}

		static string? GetFullName(object? reference) => reference switch {
			IMemberRef member => member.FullName,
			IAssembly asm => asm.FullName,
			ModuleDef module => module.Name,
			dnSpy.Contracts.Decompiler.NamespaceReference ns => ns.Namespace,
			_ => null,
		};

		// The filename of the selected node's document
		string? GetFilename(bool fromCodeViewer) => GetEditTarget(fromCodeViewer).document?.Filename is string filename && filename.Length != 0 ? filename : null;

		void CopyText(string? text) {
			if (text is not null && Clipboard is IClipboard clipboard)
				_ = clipboard.SetTextAsync(text);
		}

		// Returns a method that updates the menu items when the menu is opened
		Action AddCopyMenuItems(ItemCollection items, bool fromCodeViewer) {
			var copyMenu = new MenuItem { Header = "Cop_y" };
			items.Add(copyMenu);
			var copyName = Table.AddMenuItem(copyMenu.Items, "_Full Name", () => CopyText(GetFullName(GetReference(fromCodeViewer))));
			var copyToken = Table.AddMenuItem(copyMenu.Items, "Metadata _Token", () => {
				if (GetReference(fromCodeViewer) is IMDTokenProvider provider)
					CopyText($"0x{provider.MDToken.Raw:X8}");
			});
			var copyPath = Table.AddMenuItem(copyMenu.Items, "File _Path", () => CopyText(GetFilename(fromCodeViewer)));
			var openFolder = Table.AddMenuItem(items, "Open Containing Fol_der", () => {
				if (Path.GetDirectoryName(GetFilename(fromCodeViewer)) is string dir)
					ShellOpen(dir);
			});
			var searchDocs = Table.AddMenuItem(items, "Search Microsoft _Learn", () => {
				if (GetDocsUrl(GetReference(fromCodeViewer)) is string url)
					ShellOpen(url);
			});
			return () => {
				var reference = GetReference(fromCodeViewer);
				copyName.IsEnabled = GetFullName(reference) is not null;
				copyToken.IsEnabled = reference is IMDTokenProvider;
				copyPath.IsEnabled = openFolder.IsEnabled = GetFilename(fromCodeViewer) is not null;
				searchDocs.IsEnabled = GetDocsUrl(reference) is not null;
			};
		}

		// Only public .NET APIs have a page
		internal static string? GetDocsUrl(object? reference) {
			if (reference is not IMemberRef member)
				return null;
			var type = member as ITypeDefOrRef ?? member.DeclaringType;
			var typeDef = type?.ScopeType?.ResolveTypeDef();
			if (typeDef is null || !FrameworkFileUtils.IsFrameworkAssembly(typeDef.Module?.Location ?? string.Empty, typeDef.Module?.Assembly?.Name))
				return null;
			for (var t = typeDef; t is not null; t = t.DeclaringType) {
				if (!t.IsPublic && !t.IsNestedPublic)
					return null;
			}
			var name = typeDef.ReflectionFullName.Replace('+', '.').Replace('`', '-');
			if (member is not ITypeDefOrRef)
				name += "." + (member.Name == ".ctor" ? "-ctor" : member.Name.String);
			return "https://learn.microsoft.com/dotnet/api/" + Uri.EscapeDataString(name.ToLowerInvariant());
		}

		void ShellOpen(string target) {
			try {
				Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
			}
			catch (Exception ex) {
				_ = MessageBox.ShowAsync(this, $"Couldn't open '{target}':\n\n{ex.Message}", "dnSpy");
			}
		}

		void About_Click(object? sender, RoutedEventArgs e) {
			var version = System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(typeof(MainWindow).Assembly)?.InformationalVersion;
			_ = MessageBox.ShowAsync(this, $"dnSpy {version} (Avalonia preview)\n.NET {Environment.Version}, {System.Runtime.InteropServices.RuntimeInformation.OSDescription}\n\nhttps://github.com/dnSpyEx/dnSpy\nLicensed under the GNU GPLv3", "About dnSpy");
		}

		// Saved window state

		void SaveWindowState() {
			if (WindowState == WindowState.Normal) {
				appSettings.WindowWidth = Width;
				appSettings.WindowHeight = Height;
			}
			appSettings.IsMaximized = (WindowState == WindowState.FullScreen ? stateBeforeFullScreen : WindowState) == WindowState.Maximized;
			if (!host.SaveDocuments)
				return;
			appSettings.Tabs.Clear();
			appSettings.Tabs.AddRange(GetSavedTabs());
		}

		internal SavedTab[] GetSavedTabs() => documentTabs.Select(CreateSavedTab).OfType<SavedTab>().ToArray();

		SavedTab? CreateSavedTab(DocumentTab tab) {
			var saved = new SavedTab { Caret = tab.Viewer.CaretOffset, IsActive = tab == activeTab };
			// The closest node that can be found again, eg. the module if it's a resource
			for (var node = tab.Node; node is not null; node = node.Parent) {
				if (node is DocumentNode docNode) {
					if (saved.ModuleName is null && node is ModuleDocumentNode moduleNode && node.Parent is not null) {
						saved.ModuleName = moduleNode.Module.Name;
						continue;
					}
					saved.Filename = docNode.Document.Filename;
					return saved.Filename.Length == 0 ? null : saved;
				}
				if (saved.Token == 0 && saved.Namespace is null) {
					if (node is NamespaceNode nsNode)
						saved.Namespace = nsNode.Name;
					else if (node.Reference is IMemberDef def)
						saved.Token = def.MDToken.Raw;
				}
			}
			return null;
		}

		internal void RestoreTabs(IEnumerable<SavedTab> tabs) {
			DocumentTab? active = null;
			foreach (var saved in tabs) {
				if (FindNode(saved) is not TreeNode node)
					continue;
				var tab = documentTabs.Count == 1 && activeTab.Node is null ? activeTab : AddDocumentTab();
				Decompile(tab, node, saved.Caret);
				if (saved.IsActive || active is null)
					active = tab;
			}
			if (active is null)
				return;
			ActivateTab(active);
			SelectNodeNoDecompile(active.Node);
		}

		TreeNode? FindNode(SavedTab saved) {
			var root = treeModel.Roots.FirstOrDefault(a => StringComparer.Ordinal.Equals(a.Document.Filename, saved.Filename));
			if (root is null)
				return null;
			var module = root as ModuleDocumentNode ?? root.GetChildren().OfType<ModuleDocumentNode>().FirstOrDefault(a => a.Module.Name == saved.ModuleName);
			if (module is null)
				return root;
			if (saved.Token != 0)
				return treeModel.FindNode((module.Module as ModuleDefMD)?.ResolveToken(saved.Token)) ?? module;
			if (saved.Namespace is not null)
				return module.FindNamespace(saved.Namespace) ?? (TreeNode)module;
			return module;
		}
	}
}
