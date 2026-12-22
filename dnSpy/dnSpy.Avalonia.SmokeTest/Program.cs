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
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit;
using AvaloniaEdit.Rendering;
using dnlib.DotNet;
using dnlib.DotNet.Emit;
using dnlib.DotNet.Resources;
using dnSpy.AsmEditor.DnlibDialogs;
using dnSpy.AsmEditor.Resources;
using dnSpy.AsmEditor.Method;
using dnSpy.AsmEditor.MethodBody;
using dnSpy.AsmEditor.Types;
using dnSpy.AsmEditor.SaveModule;
using dnSpy.Avalonia.AsmEditor;
using dnSpy.Avalonia.Controls;
using dnSpy.Avalonia.Editing;
using dnSpy.Avalonia.Search;
using dnSpy.Avalonia.TreeNodes;
using dnSpy.Contracts.AsmEditor.Compiler;
using dnSpy.Contracts.Decompiler;
using dnSpy.Contracts.Documents.Tabs.DocViewer;
using dnSpy.Contracts.Documents.TreeView.Resources;
using dnSpy.Documents.Tabs.DocViewer;
using dnSpy.Search;
using SkiaSharp;

namespace dnSpy.Avalonia.SmokeTest {
	// Drives the real MainWindow with the headless platform (simulated mouse/keyboard input, Skia
	// rendering) and checks that the browser works: tree, decompilation, following references,
	// history, decompiler switching and closing documents. dnlib.dll (which is in the output dir)
	// is the test input so the checks depend on its types.
	//
	//	dnSpy.Avalonia.SmokeTest [--screenshots dir] [--skip-code-editor] [--only Test1,Test2]
	//
	// --only runs the browse checks and then only the named tests (method names, eg. TestResources).
	//
	// The exit code is 1 if any check failed.
	sealed partial class Program {
		static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

		readonly string? screenshotDir;
		// Skips the edit code and hex editor tests (they're slow)
		static bool skipCodeEditor;
		// The tests that --only selected or null to run all of them
		static HashSet<string>? onlyTests;
		readonly MainWindow window;
		readonly TreeView treeView;
		// The active tab's code viewer
		CodeViewer code => window.CodeViewer;
		readonly ComboBox decompilerComboBox;
		int failures;

		static int Main(string[] args) {
			// The program that TestDebugger debugs
			if (args.Length != 0 && args[0] == "-debuggee")
				return Debuggee.Run(args);

			string? screenshotDir = null;
			for (int i = 0; i < args.Length; i++) {
				if (args[i] == "--screenshots" && i + 1 < args.Length)
					screenshotDir = args[++i];
				else if (args[i] == "--skip-code-editor")
					skipCodeEditor = true;
				else if (args[i] == "--only" && i + 1 < args.Length)
					onlyTests = new HashSet<string>(args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), StringComparer.OrdinalIgnoreCase);
				else {
					Console.Error.WriteLine("Usage: dnSpy.Avalonia.SmokeTest [--screenshots dir] [--skip-code-editor] [--only Test1,Test2]");
					return 1;
				}
			}

			// Debug builds of the ILSpy decompiler have asserts that would kill the process
			Trace.Listeners.Clear();
			Trace.Listeners.Add(new AssertLogger());

			AppBuilder.Configure<App>()
				.UseSkia()
				.UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
				.SetupWithoutStarting();
			AvaloniaSynchronizationContext.InstallIfNeeded();

			try {
				return new Program(screenshotDir).Run();
			}
			catch (Exception ex) {
				Console.WriteLine($"FAIL: unhandled exception: {ex}");
				return 1;
			}
		}

		Program(string? screenshotDir) {
			this.screenshotDir = screenshotDir;
			if (screenshotDir is not null)
				Directory.CreateDirectory(screenshotDir);
			var dnlibPath = typeof(ModuleDefMD).Assembly.Location;
			window = new MainWindow(new DnSpyHost(useUserFiles: false), new[] { dnlibPath }) {
				Width = 1280,
				Height = 800,
			};
			window.Show();
			treeView = window.FindControl<TreeView>("treeView")!;
			decompilerComboBox = window.FindControl<ComboBox>("decompilerComboBox")!;
		}

		int Run() {
			Check("there are no MEF composition errors", AssertLogger.MefErrors == 0);
			Check("assembly from the command line is decompiled", WaitFor(() => code.Text.Contains("[assembly: AssemblyVersion")));
			Screenshot("01-start");

			ExpandAndSelect("dnlib (", "dnlib.dll");
			ExpandAndSelect("dnlib.dll", "dnlib.DotNet");
			ExpandAndSelect("dnlib.DotNet", "ModuleDefMD");
			Check("type is decompiled", WaitFor(() => code.Text.Contains("class ModuleDefMD ")));
			Check("caret is at the type definition", code.Document.GetLineByOffset(code.CaretOffset).LineNumber > 1);
			Screenshot("02-type");

			// public sealed class ModuleDefMD : ModuleDefMD2, ...
			const string classDecl = "class ModuleDefMD : ";
			ClickCode(code.Text.IndexOf(classDecl, StringComparison.Ordinal) + classDecl.Length + 2);
			Check("clicking a reference decompiles it", WaitFor(() => code.Text.Contains("class ModuleDefMD2 ")));
			Check("clicking a reference selects its tree node", WaitFor(() => SelectedNodeText.StartsWith("ModuleDefMD2", StringComparison.Ordinal)));
			Screenshot("03-followed");

			PressKey(Key.Left, RawInputModifiers.Alt, PhysicalKey.ArrowLeft);
			Check("Alt+Left goes back", WaitFor(() => code.Text.Contains("class ModuleDefMD ") && SelectedNodeText == "ModuleDefMD"));
			PressKey(Key.Right, RawInputModifiers.Alt, PhysicalKey.ArrowRight);
			Check("Alt+Right goes forward", WaitFor(() => code.Text.Contains("class ModuleDefMD2 ")));

			// The UI independent custom data providers in dnSpy.Core run on headless content too
			var content = code.Content;
			Check("content has method debug info", content?.MethodDebugInfos.Count > 0);
			int braceIndex = code.Text.IndexOf('{');
			Check("content has brace pairs", braceIndex >= 0 && content?.GetCustomData<BracePairCollection>(DocumentViewerContentDataIds.BracePair)?.GetBracePairs(braceIndex) is not null);
			Check("content has block structure", content?.GetCustomData<LazyBlockStructureCollection>(DocumentViewerContentDataIds.BlockStructure)?.Collection.GetRanges(new TextSpan(braceIndex, 1)).Any() == true);

			// The assembly resolver finds the BCL in the installed .NET runtime and it gets its own root node
			var stringRef = code.Content?.ReferenceCollection.FirstOrDefault(a => a.Data.Reference is ITypeDefOrRef t && t.FullName == "System.String" && !a.Data.IsDefinition);
			Check("code has a System.String reference", stringRef?.Data.Reference is not null);
			if (stringRef?.Data.Reference is not null) {
				ClickCode(stringRef.Value.TextSpan.Start + 1);
				Check("following a BCL reference decompiles it", WaitFor(() => code.Text.Contains("class String ")));
				Check("following a BCL reference selects it in the BCL assembly", WaitFor(() => SelectedNodeText == "String" && GetRoot(treeView.SelectedItem as TreeNode)?.ToString()?.StartsWith("System.Private.CoreLib", StringComparison.Ordinal) == true));
				Screenshot("04-bcl");
			}

			SelectDecompiler("IL");
			Check("switching to IL re-decompiles", WaitFor(() => code.Text.Contains(".class ")));
			Check("switching to IL updates the tree text", WaitFor(() => FindItem("Predicate`1") is not null));
			Screenshot("05-il");

			SelectDecompiler("C#");
			Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
			Check("switching back to C# re-decompiles", WaitFor(() => code.Text.Contains("class String ") && !code.Text.Contains(".class ")));
			Screenshot("06-dark");

			SelectTreeItem("dnlib.DotNet.Pdb");
			Check("namespace lists its types", WaitFor(() => code.Text.StartsWith("// dnlib.DotNet.Pdb", StringComparison.Ordinal) && code.Text.Contains("// PdbConstant")));
			Screenshot("07-namespace");

			if (!skipCodeEditor) {
				RunTest(nameof(TestEditCode), TestEditCode);
				RunTest(nameof(TestHexEditor), TestHexEditor);
			}
			RunTest(nameof(TestEditSettings), TestEditSettings);
			RunTest(nameof(TestEditMethodBody), TestEditMethodBody);
			RunTest(nameof(TestCreateDelete), TestCreateDelete);
			RunTest(nameof(TestAssemblyAndNetModuleCommands), TestAssemblyAndNetModuleCommands);
			RunTest(nameof(TestResources), TestResources);
			RunTest(nameof(TestSaveModuleDialog), TestSaveModuleDialog);
			RunTest(nameof(TestImageListStreamerSerializer), TestImageListStreamerSerializer);
			RunTest(nameof(TestImageResources), TestImageResources);
			RunTest(nameof(TestSaveResources), TestSaveResources);
			RunTest(nameof(TestSaveAll), TestSaveAll);
			RunTest(nameof(TestTabs), TestTabs);
			RunTest(nameof(TestAnalyzer), TestAnalyzer);
			RunTest(nameof(TestSearch), TestSearch);
			RunTest(nameof(TestExtensions), TestExtensions);
			RunTest(nameof(TestBrowsing), TestBrowsing);
			RunTest(nameof(TestHexTools), TestHexTools);
			RunTest(nameof(TestStrings), TestStrings);
			RunTest(nameof(TestScript), TestScript);
			RunTest(nameof(TestDebugger), TestDebugger);

			SelectTreeItem("dnlib (");
			int rootCount = RootCount;
			PressKey(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete);
			Check("Delete closes the assembly", WaitFor(() => RootCount == rootCount - 1));
			Screenshot("08-closed");

			Console.WriteLine(failures == 0 ? "All checks passed" : $"{failures} check(s) failed");
			return failures == 0 ? 0 : 1;
		}

		void TestTabs() {
			var module = DnlibModule;
			var utf8 = module?.Find("dnlib.DotNet.UTF8String", false);
			var moduleDefMD = module?.Find("dnlib.DotNet.ModuleDefMD", false);
			if (utf8 is null || moduleDefMD is null || !window.SelectReference(utf8)) {
				Check("UTF8String can be selected", false);
				return;
			}
			Check("UTF8String is decompiled", WaitFor(() => code.Text.Contains("class UTF8String ")));
			var tabControl = window.FindControl<TabControl>("tabControl")!;
			var firstTab = window.DocumentTabs.First(a => a.Viewer == code);
			int tabCount = window.DocumentTabs.Count;

			code.Focus();
			PressKey(Key.T, RawInputModifiers.Control, PhysicalKey.T);
			Check("Ctrl+T opens a new tab", window.DocumentTabs.Count == tabCount + 1 && code != firstTab.Viewer && tabControl.SelectedItem == window.DocumentTabs.First(a => a.Viewer == code).TabItem);
			Check("the new tab shows the same node", WaitFor(() => code.Text.Contains("class UTF8String ")));
			var secondTab = window.DocumentTabs.First(a => a.Viewer == code);

			window.SelectReference(moduleDefMD);
			Check("selecting a tree node shows it in the active tab", WaitFor(() => secondTab.Viewer.Text.Contains("class ModuleDefMD ")));
			Check("the other tab still shows its node", firstTab.Viewer.Text.Contains("class UTF8String "));
			Screenshot("40-tabs");

			tabControl.SelectedItem = firstTab.TabItem;
			Check("switching tabs selects the tab's node in the tree", WaitFor(() => (treeView.SelectedItem as TreeNode)?.Reference == utf8));
			Check("switching tabs changes the active code viewer", code == firstTab.Viewer);
			Check("the title shows the active tab's node", window.Title?.StartsWith("UTF8String", StringComparison.Ordinal) == true);
			tabControl.SelectedItem = secondTab.TabItem;
			PressKey(Key.Left, RawInputModifiers.Alt, PhysicalKey.ArrowLeft);
			Check("each tab has its own history", WaitFor(() => secondTab.Viewer.Text.Contains("class UTF8String ")) && firstTab.Viewer.Text.Contains("class UTF8String "));

			// Ctrl+click opens the reference in a new tab
			IMemberDef? target = null;
			int targetOffset = -1;
			foreach (var spanData in code.Content?.ReferenceCollection ?? Enumerable.Empty<dnSpy.Contracts.Text.SpanData<ReferenceInfo>>()) {
				var info = spanData.Data;
				if (info.IsLocal || info.IsDefinition || info.NoFollow)
					continue;
				var def = info.Reference switch {
					ITypeDefOrRef t => (IMemberDef?)t.ResolveTypeDef(),
					IMethod m when m.IsMethod => m.ResolveMethodDef(),
					IField f when f.IsField => f.ResolveFieldDef(),
					_ => null,
				};
				if (def is not null && def.Module == module && def != utf8 && def.DeclaringType != utf8) {
					target = def;
					targetOffset = spanData.TextSpan.Start;
					break;
				}
			}
			if (target is not null) {
				tabCount = window.DocumentTabs.Count;
				var oldTab = window.DocumentTabs.First(a => a.Viewer == code);
				ClickCode(targetOffset + 1, RawInputModifiers.Control);
				Check("Ctrl+click opens the reference in a new tab", WaitFor(() => window.DocumentTabs.Count == tabCount + 1 && window.CurrentNode?.Reference == target));
				Check("the old tab keeps its node", oldTab.Node?.Reference == utf8);
				Check("the new tab decompiles the reference", WaitFor(() => code.Text.Length > 0 && code.Text != oldTab.Viewer.Text));
			}
			else
				Check("UTF8String's code has a reference to another dnlib member", false);

			// Middle click on the tab header closes it
			tabCount = window.DocumentTabs.Count;
			var activeTab = window.DocumentTabs.First(a => a.Viewer == code);
			if (activeTab.TabItem.Header is Visual header) {
				Click(header, new Point(10, header.Bounds.Height / 2), RawInputModifiers.None, MouseButton.Middle);
				Check("middle click closes the tab", WaitFor(() => window.DocumentTabs.Count == tabCount - 1 && !window.DocumentTabs.Contains(activeTab)));
			}

			code.Focus();
			tabCount = window.DocumentTabs.Count;
			PressKey(Key.W, RawInputModifiers.Control, PhysicalKey.W);
			Check("Ctrl+W closes the active tab", WaitFor(() => window.DocumentTabs.Count == tabCount - 1));

			window.SelectReference(utf8);
			WaitFor(() => code.Text.Contains("class UTF8String "));
			code.Focus();
			PressKey(Key.T, RawInputModifiers.Control, PhysicalKey.T);
			PressKey(Key.T, RawInputModifiers.Control, PhysicalKey.T);
			Check("there are several tabs", window.DocumentTabs.Count >= 3);
			// The last tab can't be closed, it's cleared
			while (window.DocumentTabs.Count > 1) {
				code.Focus();
				PressKey(Key.W, RawInputModifiers.Control, PhysicalKey.W);
			}
			code.Focus();
			PressKey(Key.W, RawInputModifiers.Control, PhysicalKey.W);
			Check("closing the last tab clears it", window.DocumentTabs.Count == 1 && window.CurrentNode is null && code.Text.Length == 0);
			Check("closing the last tab clears the tree selection", treeView.SelectedItem is null);
		}

		void TestAnalyzer() {
			var module = DnlibModule;
			var utf8 = module?.Find("dnlib.DotNet.UTF8String", false);
			var method = utf8?.FindMethod("IsNullOrEmpty");
			if (utf8 is null || method is null || !window.SelectReference(method)) {
				Check("UTF8String.IsNullOrEmpty can be selected", false);
				return;
			}
			WaitFor(() => window.CurrentNode?.Reference == method);
			int rootCount = window.AnalyzerRoots.Count;
			treeView.Focus();
			PressKey(Key.R, RawInputModifiers.Control, PhysicalKey.R);
			Check("Ctrl+R analyzes the selected method", WaitFor(() => window.AnalyzerRoots.Count == rootCount + 1));
			var root = window.AnalyzerRoots.OfType<dnSpy.Analyzer.TreeNodes.MethodNode>().FirstOrDefault(a => a.Member == method);
			Check("the analyzer shows the method", root is not null && root.ToString().Contains("IsNullOrEmpty"));
			Check("the analyzer tool panel is shown", window.AnalyzerTreeView?.IsEffectivelyVisible == true);
			if (root is null)
				return;
			Check("the analyzed method is expanded", root.IsExpanded);
			var usedBy = root.Children.OfType<dnSpy.Analyzer.TreeNodes.SearchNode>().FirstOrDefault(a => a.ToString() == "Used By");
			Check("the method has a Used By node", usedBy is not null && root.Children.Any(a => a.ToString() == "Uses"));
			if (usedBy is null)
				return;
			usedBy.IsExpanded = true;
			Check("Used By finds the callers", WaitFor(() => usedBy.Children.Count > 0 && !usedBy.Children.Any(a => a is dnSpy.Analyzer.TreeNodes.MessageNode)));
			Screenshot("41-analyzer");
			var caller = usedBy.Children.OfType<dnSpy.Analyzer.TreeNodes.EntityNode>().FirstOrDefault(a => a.SourceRef?.ILOffset is not null);
			Check("a caller has a code location", caller is not null);
			if (caller is not null) {
				var callerMethod = caller.SourceRef!.Value.Method;
				var analyzerTree = window.AnalyzerTreeView!;
				analyzerTree.SelectedItem = caller;
				(analyzerTree.TreeContainerFromItem(caller) as Control)?.Focus();
				Settle();
				PressKey(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter);
				Check("Enter shows the caller", WaitFor(() => window.CurrentNode?.Reference == callerMethod));
				Check("the caret is moved to the call", WaitFor(() => {
					var line = code.Document.GetLineByOffset(code.CaretOffset);
					return code.Document.GetText(line.Offset, line.Length).Contains("IsNullOrEmpty");
				}));
				Screenshot("42-analyzer-go-to");
			}

			// Analyzing the same member again selects the old node
			rootCount = window.AnalyzerRoots.Count;
			window.Analyze(method);
			Check("analyzing a member twice doesn't add another node", window.AnalyzerRoots.Count == rootCount);

			window.Analyze(utf8);
			var typeRoot = window.AnalyzerRoots.OfType<dnSpy.Analyzer.TreeNodes.TypeNode>().FirstOrDefault(a => a.Member == utf8);
			Check("a type can be analyzed", typeRoot is not null && typeRoot.Children.Any(a => a.ToString() == "Used By"));

			// Delete removes the selected top level nodes
			if (typeRoot is not null) {
				rootCount = window.AnalyzerRoots.Count;
				var analyzerTree = window.AnalyzerTreeView!;
				analyzerTree.SelectedItem = typeRoot;
				(analyzerTree.TreeContainerFromItem(typeRoot) as Control)?.Focus();
				Settle();
				PressKey(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete);
				Check("Delete removes the analyzer node", WaitFor(() => window.AnalyzerRoots.Count == rootCount - 1 && !window.AnalyzerRoots.Contains(typeRoot)));
			}
		}

		// Search: type, member and literal searches, following results, the search type filter and cancellation
		void TestSearch() {
			PressKey(Key.K, RawInputModifiers.Control | RawInputModifiers.Shift, PhysicalKey.K);
			var panel = window.SearchPanel;
			Check("Ctrl+Shift+K shows the search panel", WaitFor(() => panel.IsEffectivelyVisible && panel.SearchTextBox.IsKeyboardFocusWithin));
			var settings = panel.Settings;

			bool Search(SearchType searchType, string text) {
				settings.SearchType = searchType;
				panel.SearchText = text;
				// The search starts after a delay
				return WaitFor(() => !panel.IsSearching);
			}

			Check("type search completes", Search(SearchType.TypeDef, "ModuleDefMD"));
			Check("type search finds the type", panel.Results.Any(a => a.Match.Object is TypeDef td && td.FullName == "dnlib.DotNet.ModuleDefMD"));
			Check("type search only finds types", panel.Results.Count > 0 && panel.Results.All(a => a.Match.Object is TypeDef));
			Check("search results have icons and locations", panel.Results.All(a => a.Icon is not null) && panel.Results.First(a => a.SortKey == "ModuleDefMD").Location.ToString() == "dnlib.DotNet");
			Check("search status shows the result count", panel.StatusText.EndsWith("results", StringComparison.Ordinal) || panel.StatusText == "1 result");
			Screenshot("40-search-type");

			// Double click follows the result
			var typeResult = panel.Results.FirstOrDefault(a => a.SortKey == "ModuleDefMD");
			if (typeResult is not null) {
				SelectTreeItem("dnlib.DotNet.Pdb");
				panel.ResultsListBox.SelectedItem = typeResult;
				panel.ResultsListBox.ScrollIntoView(typeResult);
				Settle();
				if (panel.ResultsListBox.ContainerFromItem(typeResult) is Control container) {
					var p = container.TranslatePoint(new Point(40, container.Bounds.Height / 2), window) ?? default;
					window.MouseMove(p);
					window.MouseDown(p, MouseButton.Left);
					window.MouseUp(p, MouseButton.Left);
					window.MouseDown(p, MouseButton.Left);
					window.MouseUp(p, MouseButton.Left);
				}
				Check("double clicking a type result selects it", WaitFor(() => SelectedNodeText == "ModuleDefMD" && (treeView.SelectedItem as TreeNode)?.Reference is TypeDef { FullName: "dnlib.DotNet.ModuleDefMD" }));
				Check("double clicking a type result decompiles it", WaitFor(() => code.Text.Contains("class ModuleDefMD ")));
			}
			else
				Check("the ModuleDefMD result exists", false);

			// Changing the search type changes the results
			Check("type search for UTF8String completes", Search(SearchType.TypeDef, "UTF8String"));
			int typeCount = panel.Results.Count;
			Check("type search for UTF8String only finds types", typeCount > 0 && panel.Results.All(a => a.Match.Object is TypeDef));
			panel.SearchTypeComboBox.SelectedItem = panel.SearchTypeComboBox.ItemsSource!.Cast<SearchTypeItem>().First(a => a.SearchType == SearchType.Any);
			Check("selecting a search type changes the setting", settings.SearchType == SearchType.Any);
			Check("all of the above search completes", WaitFor(() => !panel.IsSearching));
			Check("all of the above search finds members too", panel.Results.Count > typeCount && panel.Results.Any(a => a.Match.Object is MethodDef) && panel.Results.Any(a => a.Match.Object is TypeDef));
			Check("the search type is saved", settings.ReadSavedSettings().SearchType == SearchType.Any);

			// Member search, Ctrl+Enter opens it in a new tab
			Check("member search completes", Search(SearchType.Member, "UTF8String::IsNullOrEmpty"));
			var memberResult = panel.Results.FirstOrDefault(a => a.Match.Object is MethodDef md && md.Name == "IsNullOrEmpty" && md.DeclaringType?.Name == "UTF8String");
			Check("member search finds the method", memberResult is not null && panel.Results.All(a => a.Match.Object is IMemberDef && a.Match.Object is not TypeDef));
			Screenshot("41-search-member");
			if (memberResult is not null) {
				int tabCount = window.DocumentTabs.Count;
				panel.ResultsListBox.SelectedItem = memberResult;
				Settle();
				(panel.ResultsListBox.ContainerFromItem(memberResult) as Control)?.Focus();
				PressKey(Key.Enter, RawInputModifiers.Control, PhysicalKey.Enter);
				Check("Ctrl+Enter opens the result in a new tab", WaitFor(() => window.DocumentTabs.Count == tabCount + 1));
				Check("the new tab shows the method", WaitFor(() => code.Text.Contains("IsNullOrEmpty(") && (window.CurrentNode?.Reference as MethodDef)?.Name == "IsNullOrEmpty"));
				window.DocumentTabs[window.DocumentTabs.Count - 1].CloseButton.RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
			}

			// Literal search: a string in a dnlib method, following it moves the caret to the statement
			var literal = FindStringLiteral(treeView.ItemsSource!.OfType<DocumentNode>().Select(a => a.Document.ModuleDef).FirstOrDefault(a => a?.Assembly?.Name == "dnlib"));
			Check("dnlib has a string literal to search for", literal is not null);
			if (literal is not null) {
				Check("literal search completes", Search(SearchType.Literal, literal));
				var literalResult = panel.Results.FirstOrDefault(a => a.Match.Body?.Operand is string s && s == literal && a.Match.Object is MethodDef);
				Check("literal search finds the method with the string", literalResult is not null);
				if (literalResult is not null) {
					panel.ResultsListBox.SelectedItem = literalResult;
					panel.FollowSelectedResult(newTab: false);
					var method = (MethodDef)literalResult.Match.Object;
					Check("following a literal result selects the method", WaitFor(() => window.CurrentNode?.Reference == method && treeView.SelectedItem == window.CurrentNode));
					Check("following a literal result moves the caret to the string", WaitFor(() => window.CurrentNode?.Reference == method && code.Document.GetText(code.Document.GetLineByOffset(code.CaretOffset)).Contains(literal)));
					Screenshot("42-search-literal");
				}
			}

			// Restarting the search while it's running cancels it
			settings.SearchType = SearchType.Any;
			foreach (var text in new[] { "e", "a", "Get", "s" }) {
				panel.SearchText = text;
				panel.Restart();
				WaitFor(() => false, TimeSpan.FromMilliseconds(30));
			}
			settings.CaseSensitive = true;
			settings.CaseSensitive = false;
			Check("a canceled search can be restarted", WaitFor(() => !panel.IsSearching, TimeSpan.FromSeconds(120)) && panel.SearchText == "s" && panel.Results.Count > 0);
			Check("a search with too many results is stopped", panel.TooManyResults && panel.Results.Count == DocumentSearchOptions.DEFAULT_MAX_RESULTS && panel.StatusText.StartsWith("Search aborted", StringComparison.Ordinal));
			panel.SearchText = "UTF8String";
			panel.Restart();
			window.HideToolPanel(window.SearchToolTab!);
			Check("closing the search panel cancels the search", !panel.IsSearching && panel.Results.Count == 0 && panel.SearchText.Length == 0);
			Settle();
			Check("closing the search panel hides it", !window.IsToolPanelVisible(window.SearchToolTab!));
		}

		// A string in a dnlib method that only has simple chars so it's not escaped by the decompiler
		static string? FindStringLiteral(ModuleDef? module) {
			if (module is null)
				return null;
			foreach (var type in module.GetTypes()) {
				if (type.Namespace != "dnlib.DotNet" || type.HasGenericParameters)
					continue;
				foreach (var method in type.Methods) {
					if (method.Body is null || method.HasGenericParameters || method.IsConstructor)
						continue;
					foreach (var instr in method.Body.Instructions) {
						if (instr.Operand is string s && s.Length >= 12 && s.All(c => char.IsLetter(c) || c == ' '))
							return s;
					}
				}
			}
			return null;
		}

		// The example extension (Example3.Avalonia.Extension.ax.dll) is copied to the output dir so it's loaded
		void TestExtensions() {
			var host = window.Host;
			Check("the example extension is loaded", host.LoadedExtensions.Any(a => a.Assembly.GetName().Name == "Example3.Avalonia.Extension.ax"));
			Check("there are no extension errors", host.ExtensionErrors.Count == 0);
			foreach (var error in host.ExtensionErrors)
				Console.WriteLine("  " + error);

			var dnlibPath = typeof(ModuleDefMD).Assembly.Location;
			var module = host.DocumentService.GetDocuments().FirstOrDefault(a => a.Filename == dnlibPath)?.ModuleDef;
			var type = module?.Types.FirstOrDefault(a => a.FullName == "dnlib.DotNet.ModuleDefMD");
			if (type is null || !window.SelectReference(type) || !WaitFor(() => (treeView.SelectedItem as TreeNode)?.Reference == type && code.Text.Contains("class ModuleDefMD "))) {
				Check("ModuleDefMD can be selected", false);
				return;
			}

			// A UI independent part: the extension's decompiler
			Check("the extension's decompiler is in the decompiler list", decompilerComboBox.ItemsSource!.Cast<IDecompiler>().Any(a => a.UniqueNameUI == "Member List"));
			SelectDecompiler("Member List");
			Check("the extension's decompiler decompiles the type", WaitFor(() => code.Text.Contains("Members of dnlib.DotNet.ModuleDefMD") && code.Text.Contains("method Load")));
			Check("the extension's decompiler writes references", code.Content?.ReferenceCollection.Any(a => a.Data.Reference is MethodDef) == true);
			Screenshot("40-extension-decompiler");
			SelectDecompiler("C#");
			Check("switching back to C# re-decompiles", WaitFor(() => code.Text.Contains("class ModuleDefMD ")));

			var mainMenu = window.FindControl<MenuItem>("editMenu")?.Parent as Menu;
			var exampleMenu = mainMenu?.Items.OfType<MenuItem>().FirstOrDefault(a => a.Header as string == "_Example");
			Check("the extension adds a top-level menu", exampleMenu is not null);
			if (mainMenu is null || exampleMenu is null)
				return;
			exampleMenu.Open();
			Settle();
			var showInfo = FindMenuItem(exampleMenu.Items, "Show _Selection Info");
			var listTypes = FindMenuItem(exampleMenu.Items, "List _Types in a Tool Panel");
			Check("the extension's menu has its commands", showInfo is not null && listTypes is not null);
			Check("the command has its shortcut", showInfo?.InputGesture?.Equals(new KeyGesture(Key.Q, KeyModifiers.Control | KeyModifiers.Alt)) == true);
			Check("the commands are enabled", showInfo?.IsEnabled == true && listTypes?.IsEnabled == true);
			Screenshot("41-extension-menu");
			exampleMenu.Close();
			Settle();

			// The command shows the selection and the events the extension got in a message box
			showInfo?.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
			var messageBox = WaitForMessageBox("Selected reference: TypeDefMD dnlib.DotNet.ModuleDefMD");
			Check("executing an extension's main menu command works", messageBox is not null);
			Check("the extension got the Loaded and AppLoaded events", messageBox is not null && GetMessage(messageBox).Contains("Extension events: Loaded, AppLoaded"));
			if (messageBox is not null)
				Screenshot(messageBox, "42-extension-message");
			messageBox?.Close();
			Settle();

			PressKey(Key.Q, RawInputModifiers.Control | RawInputModifiers.Alt, PhysicalKey.Q);
			messageBox = WaitForMessageBox("Selected reference: TypeDefMD dnlib.DotNet.ModuleDefMD");
			Check("an extension command's keyboard shortcut works", messageBox is not null);
			messageBox?.Close();
			Settle();

			listTypes?.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
			Check("an extension command can show text in a tool panel", WaitFor(() => window.ActiveToolPanel?.Content is TextBox textBox && textBox.Text?.Contains("dnlib.DotNet.ModuleDefMD\n") == true));
			Screenshot("43-extension-tool-panel");
			if (window.ActiveToolPanel is TabItem toolPanel)
				window.HideToolPanel(toolPanel);

			// Its command in an existing menu is disabled since dnlib has no entry point
			var viewMenu = mainMenu.Items.OfType<MenuItem>().FirstOrDefault(a => a.Header as string == "_View");
			viewMenu?.Open();
			Settle();
			var goToEntryPoint = viewMenu is null ? null : FindMenuItem(viewMenu.Items, "Example: Go to _Entry Point");
			Check("an extension command can be added to an existing menu", goToEntryPoint is not null);
			Check("an extension command's IsEnabled is used", goToEntryPoint?.IsEnabled == false);
			viewMenu?.Close();
			Settle();

			// Tree view context menu: the command is only visible when a type is selected
			var treeMenu = OpenContextMenu(treeView);
			var countMembers = treeMenu is null ? null : FindMenuItem(treeMenu.Items, "Example: Count Members");
			Check("an extension command is in the tree view context menu", countMembers?.IsVisible == true && countMembers.IsEnabled);
			treeMenu?.Close();
			countMembers?.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
			messageBox = WaitForMessageBox($"dnlib.DotNet.ModuleDefMD has {type.Methods.Count} methods");
			Check("executing an extension's tree view context menu command works", messageBox is not null);
			messageBox?.Close();
			Settle();
			if (window.SelectReference(module!) && WaitFor(() => (treeView.SelectedItem as TreeNode)?.Reference == module)) {
				treeMenu = OpenContextMenu(treeView);
				Check("an extension command's IsVisible is used", treeMenu is not null && FindMenuItem(treeMenu.Items, "Example: Count Members")?.IsVisible == false);
				treeMenu?.Close();
				Settle();
			}

			// Code viewer context menu: the reference at the caret
			window.SelectReference(type);
			WaitFor(() => code.Text.Contains("class ModuleDefMD "));
			const string classDecl = "class ModuleDefMD : ";
			code.CaretOffset = code.Text.IndexOf(classDecl, StringComparison.Ordinal) + classDecl.Length + 2;
			var codeMenu = OpenContextMenu(code.TextArea);
			var showReference = codeMenu is null ? null : FindMenuItem(codeMenu.Items, "Example: Show Reference at Caret");
			Check("an extension command is in the code viewer context menu", showReference?.IsVisible == true && showReference.IsEnabled);
			Screenshot("44-extension-context-menu");
			codeMenu?.Close();
			showReference?.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
			messageBox = WaitForMessageBox("dnlib.DotNet.ModuleDefMD2");
			Check("executing an extension's code viewer context menu command works", messageBox is not null);
			messageBox?.Close();
			Settle();
		}

		static MenuItem? FindMenuItem(ItemCollection items, string header) =>
			items.OfType<MenuItem>().FirstOrDefault(a => a.Header as string == header);

		// Opens the control's context menu like a keyboard request (the menu's Opening event is raised)
		static ContextMenu? OpenContextMenu(Control control) {
			control.RaiseEvent(new ContextRequestedEventArgs());
			ContextMenu? menu = null;
			for (Visual? v = control; v is not null && menu is null; v = v.GetVisualParent())
				menu = (v as Control)?.ContextMenu;
			if (menu is null || !WaitFor(() => menu.IsOpen))
				return null;
			Settle();
			return menu;
		}

		Window? WaitForMessageBox(string text) {
			Window? FindMessageBox() => window.OwnedWindows.FirstOrDefault(a => GetMessage(a).Contains(text, StringComparison.Ordinal));
			WaitFor(() => FindMessageBox() is not null);
			return FindMessageBox();
		}

		static string GetMessage(Window messageBox) =>
			string.Join("\n", messageBox.GetVisualDescendants().OfType<SelectableTextBlock>().Select(a => a.Text));

		static void RunTest(string name, Action test) {
			if (onlyTests is null || onlyTests.Contains(name))
				test();
		}

		const string EditMarker = "dnSpy edit test";
		// Its decompiled code compiles as-is (IsNullOrEmpty's 'utf8 == null' is ambiguous between UTF8String's == operators)
		const string EditedMethod = "Contains(string";
		string? savedModuleFilename;

		// Edit Method: decompile into the editor, completion, a compile error, a successful compile, undo/redo and save
		void TestEditCode() {
			ExpandAndSelect("UTF8String", EditedMethod);
			Check("method is decompiled", WaitFor(() => code.Text.Contains(EditedMethod)));
			var method = (treeView.SelectedItem as TreeNode)?.Reference as MethodDef;
			Check("a method is selected", method is not null);
			if (method is null)
				return;

			var editTask = window.EditCodeAsync(EditCodeKind.EditMethod, fromCodeViewer: false);
			Check("edit code window decompiles the method", WaitFor(() => window.LastEditCodeWindow?.HasDecompiled == true, TimeSpan.FromSeconds(60)));
			var editWindow = window.LastEditCodeWindow;
			if (editWindow is null || editWindow.Editors.Count == 0)
				return;
			var editor = editWindow.Editors[0];
			Check("editor has the method", editor.Text.Contains(EditedMethod) && editor.Text.Contains("class UTF8String"));
			Check("editor has a .g file with the other members", editWindow.Editors.Count == 2);
			Check("editor gets diagnostics and colors", WaitFor(() => editor.DiagnosticsUpdateCount > 0, TimeSpan.FromSeconds(60)));
			Screenshot("09-edit-method");

			// Insert code at the start of the method body
			int nameIndex = editor.Text.IndexOf(EditedMethod, StringComparison.Ordinal);
			int bodyStart = editor.Text.IndexOf('{', nameIndex) + 1;
			editor.Document.Insert(bodyStart, "\n\t\t\tSystem.String.Conc");
			editor.CaretOffset = bodyStart + "\n\t\t\tSystem.String.Conc".Length;
			editor.TextArea.Focus();
			Settle();
			editWindow.KeyPress(Key.Space, RawInputModifiers.Control, PhysicalKey.Space, null);
			editWindow.KeyRelease(Key.Space, RawInputModifiers.Control, PhysicalKey.Space, null);
			Check("Ctrl+Space shows completion items", WaitFor(() => editor.ActiveCompletionWindow?.CompletionList.CompletionData.Any(a => a.Text == "Concat") == true, TimeSpan.FromSeconds(60)));
			if (editor.ActiveCompletionWindow is null)
				Console.WriteLine($"  focused: {editWindow.FocusManager?.GetFocusedElement()?.GetType().Name ?? "(none)"}, editor focused: {editor.TextArea.IsKeyboardFocusWithin}");
			Screenshot("10-completion");
			editor.ActiveCompletionWindow?.Close();

			// A compile error keeps the window open and shows the error
			editor.Document.Replace(bodyStart, "\n\t\t\tSystem.String.Conc".Length, "\n\t\t\tint dnSpyError = \"\";");
			_ = editWindow.CompileAsync();
			if (!Check("compile error is reported", WaitFor(() => !editWindow.IsCompiling && editWindow.DiagnosticItems.Any(a => a.Diagnostic.Id == "CS0029"), TimeSpan.FromSeconds(60))))
				PrintDiagnostics(editWindow);
			Check("window stays open after a compile error", !editTask.IsCompleted);
			Screenshot("11-compile-error");

			int errorStart = editor.Text.IndexOf("int dnSpyError", StringComparison.Ordinal);
			editor.Document.Replace(errorStart, "int dnSpyError = \"\";".Length, $"System.String.Concat(\"{EditMarker}\", \"\");");
			_ = editWindow.CompileAsync();
			if (!Check("successful compile closes the window", WaitFor(() => editTask.IsCompleted, TimeSpan.FromSeconds(60))))
				PrintDiagnostics(editWindow);
			Check("edited method is decompiled with the new code", WaitFor(() => code.Text.Contains(EditMarker)));
			Check("method body was replaced", method.Body?.Instructions.Any(a => a.Operand is string str && str == EditMarker) == true);
			Check("module is marked as modified", window.EditService.IsModified(method.Module) && window.Title?.StartsWith("*", StringComparison.Ordinal) == true);
			Screenshot("12-edited");

			treeView.Focus();
			PressKey(Key.Z, RawInputModifiers.Control, PhysicalKey.Z);
			Check("Ctrl+Z undoes the edit", WaitFor(() => !code.Text.Contains(EditMarker) && code.Text.Contains(EditedMethod)));
			Check("undo restores the module", !window.EditService.IsModified(method.Module));
			PressKey(Key.Y, RawInputModifiers.Control, PhysicalKey.Y);
			Check("Ctrl+Y redoes the edit", WaitFor(() => code.Text.Contains(EditMarker)));

			var tempDir = Path.Combine(Path.GetTempPath(), "dnSpy.Avalonia.SmokeTest-" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(tempDir);
			savedModuleFilename = Path.Combine(tempDir, "dnlib.dll");
			var saveTask = window.SaveModuleToAsync(method.Module, savedModuleFilename);
			Check("module is saved", WaitFor(() => saveTask.IsCompleted, TimeSpan.FromSeconds(60)) && saveTask.Result);
			if (File.Exists(savedModuleFilename)) {
				using var saved = ModuleDefMD.Load(savedModuleFilename);
				var savedMethod = saved.Find(method.DeclaringType.FullName, isReflectionName: false)?.FindMethod(method.Name, method.MethodSig);
				Check("saved module has the edited method", savedMethod?.Body?.Instructions.Any(a => a.Operand is string str && str == EditMarker) == true);
			}
		}

		// Hex editor: open a file, overwrite a byte, undo/redo, save
		void TestHexEditor() {
			var filename = savedModuleFilename;
			if (filename is null || !File.Exists(filename)) {
				Check("hex editor test file exists", false);
				return;
			}
			var panel = window.OpenHexEditor(filename);
			Check("hex editor opens", panel is not null);
			if (panel is null)
				return;
			var doc = panel.Document;
			Check("hex editor has the file bytes", doc.Length == new FileInfo(filename).Length && doc[0] == (byte)'M' && doc[1] == (byte)'Z');
			Settle();
			panel.Editor.Focus();
			panel.Editor.MoveCaret(0);
			window.KeyTextInput("41");
			Check("typing hex digits overwrites a byte", WaitFor(() => doc[0] == 0x41 && doc.IsModified));
			Screenshot("13-hex");
			PressKey(Key.Z, RawInputModifiers.Control, PhysicalKey.Z);
			Check("Ctrl+Z in the hex editor undoes the byte", WaitFor(() => doc[0] == (byte)'M' && !doc.IsModified));
			PressKey(Key.Y, RawInputModifiers.Control, PhysicalKey.Y);
			Check("Ctrl+Y in the hex editor redoes the byte", WaitFor(() => doc[0] == 0x41));
			Check("the module edit wasn't undone by the hex editor's Ctrl+Z", code.Text.Contains(EditMarker) || window.EditService.CanUndo);
			var saveTask = panel.SaveAsync(saveAs: false);
			Check("hex editor saves the file", WaitFor(() => saveTask.IsCompleted) && saveTask.Result && File.ReadAllBytes(filename)[0] == 0x41 && !doc.IsModified);
			try {
				Directory.Delete(Path.GetDirectoryName(filename)!, recursive: true);
			}
			catch (IOException) {
			}
			// The rest of the test uses the code view
			treeView.Focus();
			// Undo the Edit Method change so closing dnlib at the end doesn't ask to save it
			while (window.EditService.CanUndo)
				window.EditService.Undo();
			Check("undoing the edits restores dnlib", WaitFor(() => !window.EditService.ModifiedModules.Any()));
		}

		TypeDef? utf8StringType;

		// Edit settings dialogs: rename a type (with validation), undo/redo, a nested dialog and the assembly dialog
		void TestEditSettings() {
			SelectTreeItem("UTF8String");
			var type = (treeView.SelectedItem as TreeNode)?.Reference as TypeDef;
			Check("UTF8String is selected", type?.Name == "UTF8String");
			utf8StringType = type;
			if (type is null)
				return;
			const string origName = "UTF8String";
			const string newName = "UTF8StringRenamed";
			bool shown = RunDialog(() => window.EditSettings(fromCodeViewer: false), dialog => {
				Check("Edit Type Settings shows the type dialog", dialog is TypeOptionsDlg && dialog.DataContext is TypeOptionsVM);
				var nameTextBox = dialog.FindControl<TextBox>("nameTextBox");
				var packingSizeTextBox = dialog.FindControl<TextBox>("packingSizeTextBox");
				var okButton = dialog.GetVisualDescendants().OfType<Button>().FirstOrDefault(a => a.IsDefault);
				Check("type dialog has the type name", nameTextBox?.Text == origName);
				Screenshot(dialog, "14-type-settings");
				if (nameTextBox is null || packingSizeTextBox is null || okButton is null)
					return;
				var origPackingSize = packingSizeTextBox.Text;
				packingSizeTextBox.Text = "x";
				Check("an invalid packing size is an error", WaitFor(() => DataValidationErrors.GetHasErrors(packingSizeTextBox) && !okButton.IsEffectivelyEnabled));
				Screenshot(dialog, "15-type-settings-error");
				packingSizeTextBox.Text = origPackingSize;
				Check("a valid packing size enables OK", WaitFor(() => !DataValidationErrors.GetHasErrors(packingSizeTextBox) && okButton.IsEffectivelyEnabled));
				nameTextBox.Text = newName;
				Click(dialog, okButton, new Point(5, 5));
			});
			Check("type dialog was shown", shown);
			Check("OK renames the type", type.Name == newName);
			Check("the renamed type's node is updated", WaitFor(() => SelectedNodeText == newName));
			Check("the renamed type is decompiled", WaitFor(() => code.Text.Contains("class " + newName)));
			Check("the module is marked as modified", window.EditService.IsModified(type.Module));
			treeView.Focus();
			PressKey(Key.Z, RawInputModifiers.Control, PhysicalKey.Z);
			Check("Ctrl+Z undoes the rename", WaitFor(() => type.Name == origName));
			Check("undo updates the type's node", WaitFor(() => FindItem(origName) is not null && FindItem(newName) is null));
			PressKey(Key.Y, RawInputModifiers.Control, PhysicalKey.Y);
			Check("Ctrl+Y redoes the rename", WaitFor(() => type.Name == newName));
			PressKey(Key.Z, RawInputModifiers.Control, PhysicalKey.Z);
			WaitFor(() => type.Name == origName);

			// A method's custom attributes tab opens the custom attribute dialog (a dialog in a dialog)
			var method = type.FindMethod("IsNullOrEmpty");
			Check("a method is selected", method is not null && window.SelectReference(method) && WaitFor(() => (treeView.SelectedItem as TreeNode)?.Reference == method));
			int caCount = method?.CustomAttributes.Count ?? -1;
			shown = RunDialog(() => window.EditSettings(fromCodeViewer: false), dialog => {
				var vm = dialog.DataContext as MethodOptionsVM;
				Check("Edit Method Settings shows the method dialog", dialog is MethodOptionsDlg && vm is not null);
				Screenshot(dialog, "16-method-settings");
				if (vm is null)
					return;
				var tabControl = dialog.GetVisualDescendants().OfType<TabControl>().First();
				tabControl.SelectedIndex = tabControl.Items.Count - 2;
				Settle();
				Screenshot(dialog, "17-method-custom-attributes");
				bool nestedShown = RunDialog(() => vm.CustomAttributesVM.AddCommand.Execute(null), nested => {
					Check("Add shows the custom attribute dialog", nested is CustomAttributeDlg && nested.DataContext is CustomAttributeVM);
					Screenshot(nested, "18-custom-attribute");
				});
				Check("custom attribute dialog was shown", nestedShown);
				Check("canceling the custom attribute dialog adds nothing", vm.CustomAttributesVM.Collection.Count == caCount);
			});
			Check("method dialog was shown", shown);
			Check("canceling the method dialog changes nothing", method?.CustomAttributes.Count == caCount);

			SelectTreeItem("dnlib (");
			shown = RunDialog(() => window.EditSettings(fromCodeViewer: false), dialog => {
				Check("Edit Assembly Settings shows the assembly dialog", dialog is AssemblyOptionsDlg);
				Check("assembly dialog has the name and version", dialog.FindControl<TextBox>("nameTextBox")?.Text == "dnlib" && dialog.FindControl<TextBox>("majorVersionTextBox")?.Text == type.Module.Assembly.Version.Major.ToString());
				Screenshot(dialog, "19-assembly-settings");
			});
			Check("assembly dialog was shown", shown);
		}

		// Method body (IL) editor: the instructions are listed, a shortcut key edits them, an operand's menu, OK,
		// undo, and replacing the body with a stub
		void TestEditMethodBody() {
			var method = utf8StringType?.FindMethod("IsNullOrEmpty");
			Check("IsNullOrEmpty is selected", method?.Body is not null && window.SelectReference(method) && WaitFor(() => (treeView.SelectedItem as TreeNode)?.Reference == method));
			if (method?.Body is null)
				return;
			var origCode = method.Body.Instructions[0].OpCode.Code;
			int instrCount = method.Body.Instructions.Count;
			bool shown = RunDialog(() => window.EditMethodBody(fromCodeViewer: false), dialog => {
				var vm = dialog.DataContext as MethodBodyVM;
				var control = (dialog as MethodBodyDlg)?.MethodBodyControl;
				Check("Edit IL Instructions shows the method body dialog", vm is not null && control is not null && vm.IsCilBody);
				if (vm is null || control is null)
					return;
				var listBox = control.InstructionsListBox;
				Check("the instructions are listed", WaitFor(() => listBox.ItemCount == instrCount && listBox.GetVisualDescendants().OfType<InstructionOperandControl>().Any()));
				Screenshot(dialog, "20-il-editor");

				// N replaces the selected instructions with nops
				dialog.Activate();
				listBox.SelectedIndex = 0;
				(listBox.ContainerFromIndex(0) as InputElement ?? listBox).Focus();
				Check("the instructions list has the keyboard focus", WaitFor(() => listBox.IsKeyboardFocusWithin));
				dialog.KeyPress(Key.N, RawInputModifiers.None, PhysicalKey.N, "n");
				dialog.KeyRelease(Key.N, RawInputModifiers.None, PhysicalKey.N, "n");
				Check("N replaces the instruction with a nop", WaitFor(() => vm.CilBodyVM.InstructionsListVM[0].Code == Code.Nop));

				// A field operand's button shows a menu with the pickers
				var callIndex = vm.CilBodyVM.InstructionsListVM.ToList().FindIndex(a => a.InstructionOperandVM.InstructionOperandType == InstructionOperandType.Field);
				Check("the method has a field operand", callIndex >= 0);
				if (callIndex >= 0) {
					listBox.ScrollIntoView(callIndex);
					Settle();
					var operandButton = (listBox.ContainerFromIndex(callIndex) as Visual)?.GetVisualDescendants().OfType<InstructionOperandControl>().FirstOrDefault()?.Content as Button;
					Check("a field operand is a button", operandButton is not null);
					if (operandButton is not null) {
						Click(dialog, operandButton, new Point(5, 5));
						Check("clicking a field operand shows the operand menu", WaitFor(() => InstructionsListHelper.LastOperandMenu?.IsOpen == true));
						Check("the field operand menu has the field and member reference pickers", InstructionsListHelper.LastOperandMenu?.ItemCount == 2);
						Screenshot(dialog, "21-il-operand-menu");
						InstructionsListHelper.LastOperandMenu?.Close();
					}
				}
				var okButton = dialog.GetVisualDescendants().OfType<Button>().FirstOrDefault(a => a.IsDefault);
				Check("the edited body has no errors", okButton?.IsEffectivelyEnabled == true);
				if (okButton is not null)
					Click(dialog, okButton, new Point(5, 5));
			});
			Check("method body dialog was shown", shown);
			Check("OK updates the method body", method.Body?.Instructions[0].OpCode.Code == Code.Nop && method.Body.Instructions.Count == instrCount);
			treeView.Focus();
			PressKey(Key.Z, RawInputModifiers.Control, PhysicalKey.Z);
			Check("Ctrl+Z restores the method body", WaitFor(() => method.Body?.Instructions[0].OpCode.Code == origCode));

			var origBody = method.Body;
			window.ReplaceMethodBodyWithStub(fromCodeViewer: false);
			Check("Replace Method Body with Stub replaces the body", method.Body != origBody && method.Body?.Instructions.Any(a => a.OpCode.Code == Code.Throw || a.OpCode.Code == Code.Ret) == true);
			PressKey(Key.Z, RawInputModifiers.Control, PhysicalKey.Z);
			Check("Ctrl+Z restores the replaced body", WaitFor(() => method.Body == origBody));
		}

		// Create a method and a field, delete them (with the confirmation), delete a property and its accessors,
		// create a type in a namespace and delete it with the Delete key. Everything is undone.
		void TestCreateDelete() {
			var type = utf8StringType;
			if (type is null || !window.SelectReference(type)) {
				Check("UTF8String can be selected", false);
				return;
			}
			var module = type.Module;
			WaitFor(() => (treeView.SelectedItem as TreeNode)?.Reference == type);

			const string methodName = "SmokeTestMethod";
			bool shown = RunDialog(() => window.Create(MainWindow.CreateKind.Method, fromCodeViewer: false), dialog => {
				Check("Create Method shows the method dialog", dialog is MethodOptionsDlg);
				var nameTextBox = dialog.FindControl<TextBox>("nameTextBox");
				Check("the new method has the default name", nameTextBox?.Text == "MyMethod");
				if (nameTextBox is not null)
					nameTextBox.Text = methodName;
				Screenshot(dialog, "22-create-method");
				ClickOK(dialog);
			});
			var newMethod = type.FindMethod(methodName);
			Check("Create Method adds the method", shown && newMethod is not null && newMethod.DeclaringType == type);
			Check("the new method is selected", WaitFor(() => (treeView.SelectedItem as TreeNode)?.Reference == newMethod));

			shown = RunDialog(() => window.Create(MainWindow.CreateKind.Field, fromCodeViewer: false), dialog => {
				Check("Create Field shows the field dialog", dialog is FieldOptionsDlg);
				ClickOK(dialog);
			});
			var newField = type.FindField("MyField");
			Check("Create Field adds the field", shown && newField is not null);

			// Delete asks first
			if (newMethod is not null && window.SelectReference(newMethod) && WaitFor(() => (treeView.SelectedItem as TreeNode)?.Reference == newMethod)) {
				shown = RunDialog(() => window.Delete(fromCodeViewer: false), dialog => {
					Check("deleting a method asks first", dialog is ConfirmDialog);
					Screenshot(dialog, "23-confirm-delete");
					ClickOK(dialog);
				});
				Check("Delete Method deletes the method", shown && type.FindMethod(methodName) is null);
				Check("the method's type is selected after the delete", WaitFor(() => (treeView.SelectedItem as TreeNode)?.Reference == type));
				treeView.Focus();
				PressKey(Key.Z, RawInputModifiers.Control, PhysicalKey.Z);
				Check("Ctrl+Z restores the deleted method", WaitFor(() => type.FindMethod(methodName) == newMethod));
			}
			else
				Check("the new method can be selected", false);

			// A property is deleted without asking and its accessors are deleted too
			var property = type.Properties.FirstOrDefault(a => a.GetMethod is not null);
			if (property is not null && window.SelectReference(property) && WaitFor(() => (treeView.SelectedItem as TreeNode)?.Reference == property)) {
				var getter = property.GetMethod!;
				treeView.Focus();
				PressKey(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete);
				Check("Delete key deletes the property and its getter", WaitFor(() => !type.Properties.Contains(property) && !type.Methods.Contains(getter)));
				PressKey(Key.Z, RawInputModifiers.Control, PhysicalKey.Z);
				Check("Ctrl+Z restores the property and its getter", WaitFor(() => type.Properties.Contains(property) && type.Methods.Contains(getter) && property.GetMethod == getter));
			}
			else
				Check("a property can be selected", false);

			// A new type in a namespace, deleted with the Delete key
			Check("a namespace is selected", window.SelectReference(new NamespaceReference(module.Assembly, "dnlib.DotNet.Pdb")) && WaitFor(() => treeView.SelectedItem is NamespaceNode nsNode && nsNode.Name == "dnlib.DotNet.Pdb"));
			shown = RunDialog(() => window.Create(MainWindow.CreateKind.Type, fromCodeViewer: false), dialog => {
				Check("Create Type shows the type dialog", dialog is TypeOptionsDlg && dialog.FindControl<TextBox>("nsTextBox")?.Text == "dnlib.DotNet.Pdb");
				ClickOK(dialog);
			});
			var newType = FindNewType(module);
			Check("Create Type adds the type to the namespace", shown && newType is not null);
			Check("the new type is selected", WaitFor(() => (treeView.SelectedItem as TreeNode)?.Reference == newType));
			if (newType is not null) {
				treeView.Focus();
				// The Delete key posts this command, the nested dispatcher frame of the confirmation can't run inside the
				// test's RunJobs() so the command is called directly
				shown = RunDialog(() => window.Delete(fromCodeViewer: false), ClickOK);
				Check("Delete Type deletes the type after asking", shown && FindNewType(module) is null);
			}

			// Undo the remaining changes: create type, create field, create method
			treeView.Focus();
			for (int i = 0; i < 4; i++)
				PressKey(Key.Z, RawInputModifiers.Control, PhysicalKey.Z);
			Check("Ctrl+Z undoes the created members", WaitFor(() => type.FindMethod(methodName) is null && type.FindField("MyField") is null && FindNewType(module) is null));
		}

		// Create an assembly, add a new netmodule to it, remove it, convert the assembly to a netmodule and back,
		// create a netmodule, and undo everything
		void TestAssemblyAndNetModuleCommands() {
			int origRootCount = RootCount;
			bool shown = RunDialog(() => window.CreateAssembly(), dialog => {
				Check("Create Assembly shows the assembly dialog", dialog is AssemblyOptionsDlg && dialog.FindControl<TextBox>("nameTextBox")?.Text == "MyAssembly");
				ClickOK(dialog);
			});
			var asmNode = treeView.SelectedItem as AssemblyDocumentNode;
			var asm = asmNode?.Document.AssemblyDef;
			Check("Create Assembly adds and selects the new assembly", shown && RootCount == origRootCount + 1 && asm?.Name == "MyAssembly");
			if (asmNode is null || asm is null)
				return;
			var module = asm.ManifestModule;
			Check("the new assembly is marked as modified", window.EditService.IsModified(module));

			shown = RunDialog(() => window.AddNewNetModuleToAssembly(), dialog => {
				Check("Add New NetModule shows the netmodule dialog", dialog is NetModuleOptionsDlg);
				ClickOK(dialog);
			});
			var netModule = asm.Modules.Count == 2 ? asm.Modules[1] : null;
			Check("Add New NetModule adds the netmodule to the assembly", shown && netModule is not null && netModule.Kind == ModuleKind.NetModule);
			Check("the assembly node shows the netmodule", WaitFor(() => asmNode.GetChildren().OfType<ModuleDocumentNode>().Count() == 2));
			Check("the new netmodule is marked as modified", netModule is not null && window.EditService.IsModified(netModule));
			if (netModule is not null && window.SelectReference(netModule) && WaitFor(() => (treeView.SelectedItem as ModuleDocumentNode)?.Module == netModule)) {
				window.RemoveNetModuleFromAssembly();
				Check("Remove NetModule removes it from the assembly", asm.Modules.Count == 1 && WaitFor(() => asmNode.GetChildren().OfType<ModuleDocumentNode>().Count() == 1));
				treeView.Focus();
				PressKey(Key.Z, RawInputModifiers.Control, PhysicalKey.Z);
				Check("Ctrl+Z adds the netmodule again", WaitFor(() => asm.Modules.Count == 2 && asmNode.GetChildren().OfType<ModuleDocumentNode>().Count() == 2));
				PressKey(Key.Z, RawInputModifiers.Control, PhysicalKey.Z);
				Check("Ctrl+Z removes the added netmodule", WaitFor(() => asm.Modules.Count == 1));
			}
			else
				Check("the netmodule can be selected", false);

			Check("the new assembly can be selected", window.SelectReference(asm) && WaitFor(() => treeView.SelectedItem == asmNode));
			window.ConvertAssemblyToNetModule();
			Check("Convert Assembly to NetModule makes it a netmodule", module.Assembly is null && module.Kind == ModuleKind.NetModule &&
				WaitFor(() => treeView.ItemsSource!.Cast<object>().OfType<ModuleDocumentNode>().Any(a => a.Module == module) && (treeView.SelectedItem as ModuleDocumentNode)?.Module == module));
			window.ConvertNetModuleToAssembly();
			Check("Convert NetModule to Assembly makes it an assembly", module.Assembly is not null && module.Kind == ModuleKind.Dll &&
				WaitFor(() => treeView.ItemsSource!.Cast<object>().OfType<AssemblyDocumentNode>().Any(a => a.Document.ModuleDef == module) && RootCount == origRootCount + 1));
			Screenshot("24-new-assembly");

			shown = RunDialog(() => window.CreateNetModule(), ClickOK);
			Check("Create NetModule adds a netmodule", shown && WaitFor(() => RootCount == origRootCount + 2 && treeView.SelectedItem is ModuleDocumentNode modNode && modNode.Parent is null));

			treeView.Focus();
			for (int i = 0; i < 4; i++)
				PressKey(Key.Z, RawInputModifiers.Control, PhysicalKey.Z);
			Check("Ctrl+Z removes the created assembly and netmodule", WaitFor(() => RootCount == origRootCount));
			// The rest of the test uses dnlib
			SelectTreeItem("dnlib (");
		}

		// Create a .resources file in dnlib (it has no resources), add, edit and delete elements, rename and delete
		// the resource, and undo everything
		void TestResources() {
			var module = utf8StringType?.Module;
			if (module is null || module.Resources.Count != 0 || !window.SelectReference(module) || !WaitFor(() => (treeView.SelectedItem as ModuleDocumentNode)?.Module == module)) {
				Check("the dnlib module without resources can be selected", false);
				return;
			}
			bool shown = RunDialog(() => window.CreateResource(ResourceType.Embedded), dialog => {
				Check("Create Multi-File Resource shows the resource dialog", dialog is ResourceDlg && FindTextBox(dialog, "nameTextBox")?.Text == "my.resources");
				Screenshot(dialog, "25-create-resource");
				ClickOK(dialog);
			});
			var resourceNode = treeView.SelectedItem as ResourceNode;
			Check("the new .resources file is added and selected", shown && module.Resources.Count == 1 && resourceNode?.Resource.Name == "my.resources" && resourceNode.IsResourceSet);
			if (resourceNode is null)
				return;

			shown = RunDialog(() => window.CreateResourceElement(), dialog => {
				Check("Create Resource shows the resource element dialog", dialog is ResourceElementDlg);
				var nameTextBox = FindTextBox(dialog, "nameTextBox");
				var valueTextBox = dialog.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(a => a.Name == "multiLineTextBox" && a.IsEffectivelyVisible) ??
					dialog.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(a => a.Name == "valueTextBox" && a.IsEffectivelyVisible);
				Check("the resource element dialog has a value text box", nameTextBox is not null && valueTextBox is not null);
				if (nameTextBox is null || valueTextBox is null)
					return;
				nameTextBox.Text = "Greeting";
				valueTextBox.Text = "Hello";
				Screenshot(dialog, "26-create-resource-element");
				ClickOK(dialog);
			});
			string? GetString(string name) {
				var er = module.Resources.FirstOrDefault(a => a.Name == "my.resources" || a.Name == "renamed.resources") as EmbeddedResource;
				var element = er is null ? null : ResourceReader.Read(module, er.CreateReader()).ResourceElements.FirstOrDefault(a => a.Name == name);
				return (element?.ResourceData as BuiltInResourceData)?.Data as string;
			}
			Check("Create Resource adds the string to the .resources file", shown && GetString("Greeting") == "Hello");
			Check("the new resource element is selected", WaitFor(() => (treeView.SelectedItem as ResourceElementNode)?.ResourceElement.Name == "Greeting"));

			shown = RunDialog(() => window.EditSettings(fromCodeViewer: false), dialog => {
				Check("Edit Resource shows the resource element dialog", dialog is ResourceElementDlg);
				var valueTextBox = dialog.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(a => (a.Name == "multiLineTextBox" || a.Name == "valueTextBox") && a.IsEffectivelyVisible);
				if (valueTextBox is not null)
					valueTextBox.Text = "Hello again";
				ClickOK(dialog);
			});
			Check("editing a resource element updates the .resources file", shown && GetString("Greeting") == "Hello again");

			if (treeView.SelectedItem is ResourceElementNode elementNode) {
				window.AddResourceElements(elementNode.ResourceNode, (EmbeddedResource)elementNode.ResourceNode.Resource, new[] {
					new ResourceElement { Name = "Data", ResourceData = new BuiltInResourceData(ResourceTypeCode.ByteArray, new byte[] { 1, 2, 3 }) },
				});
				Check("a byte array element is added", WaitFor(() => (treeView.SelectedItem as ResourceElementNode)?.ResourceElement.Name == "Data" && ((ResourceNode)((TreeNode)treeView.SelectedItem!).Parent!).GetChildren().Count == 2));
				window.Delete(fromCodeViewer: false);
				Check("Delete removes the resource element", WaitFor(() => treeView.SelectedItem is ResourceNode rn && rn.GetChildren().Count == 1) && GetString("Greeting") == "Hello again");
			}
			else
				Check("a resource element is selected", false);

			if (window.SelectReference(module) && WaitFor(() => treeView.SelectedItem is ModuleDocumentNode) && FindResourceNode(module) is ResourceNode rsrcNode) {
				treeView.SelectedItem = rsrcNode;
				shown = RunDialog(() => window.EditSettings(fromCodeViewer: false), dialog => {
					Check("Edit Resource shows the resource dialog", dialog is ResourceDlg);
					var nameTextBox = FindTextBox(dialog, "nameTextBox");
					if (nameTextBox is not null)
						nameTextBox.Text = "renamed.resources";
					ClickOK(dialog);
				});
				Check("Edit Resource renames the resource", shown && module.Resources.Count == 1 && module.Resources[0].Name == "renamed.resources");
				Screenshot("27-resources");
				window.Delete(fromCodeViewer: false);
				Check("Delete removes the resource", module.Resources.Count == 0);
			}
			else
				Check("the resource can be selected", false);

			treeView.Focus();
			PressKey(Key.Z, RawInputModifiers.Control, PhysicalKey.Z);
			Check("Ctrl+Z restores the deleted resource", WaitFor(() => module.Resources.Count == 1 && module.Resources[0].Name == "renamed.resources"));
			PressKey(Key.Z, RawInputModifiers.Control, PhysicalKey.Z);
			Check("Ctrl+Z undoes the rename", WaitFor(() => module.Resources.Count == 1 && module.Resources[0].Name == "my.resources" && GetString("Greeting") == "Hello again"));
			for (int i = 0; i < 5; i++)
				PressKey(Key.Z, RawInputModifiers.Control, PhysicalKey.Z);
			Check("Ctrl+Z undoes all resource changes", WaitFor(() => module.Resources.Count == 0));
		}

		// FindControl() doesn't find controls in a UserControl's name scope
		static TextBox? FindTextBox(Visual root, string name) =>
			root.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(a => a.Name == name);

		// Save Module shows the options dialog, the file is written to the filename in the dialog
		void TestSaveModuleDialog() {
			var module = utf8StringType?.Module;
			if (module is null || !window.SelectReference(module) || !WaitFor(() => (treeView.SelectedItem as ModuleDocumentNode)?.Module == module)) {
				Check("the dnlib module can be selected", false);
				return;
			}
			var dir = Path.Combine(Path.GetTempPath(), "dnSpy.Avalonia.SmokeTest-" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(dir);
			var filename = Path.Combine(dir, "saved.dll");
			Task? saveTask = null;
			bool shown = RunDialog(() => saveTask = window.SaveModuleAsync(fromCodeViewer: false), dialog => {
				Check("Save Module shows the save options dialog", dialog is SaveModuleOptionsDlg && dialog.DataContext is SaveModuleOptionsVM);
				var filenameTextBox = FindTextBox(dialog, "filenameTextBox");
				Check("the save dialog has the module's filename", filenameTextBox?.Text == module.Location);
				Screenshot(dialog, "28-save-module");
				var tabControl = dialog.GetVisualDescendants().OfType<TabControl>().First();
				tabControl.SelectedIndex = 1;
				Settle();
				Screenshot(dialog, "29-save-module-writer-options");
				tabControl.SelectedIndex = 0;
				Settle();
				if (filenameTextBox is not null)
					filenameTextBox.Text = filename;
				if (dialog.DataContext is SaveModuleOptionsVM vm)
					vm.WritePdb = false;
				ClickOK(dialog);
			});
			Check("save dialog was shown", shown);
			Check("Save Module writes the module", saveTask is not null && WaitFor(() => saveTask.IsCompleted, TimeSpan.FromSeconds(60)) && File.Exists(filename));
			if (File.Exists(filename)) {
				using (var saved = ModuleDefMD.Load(File.ReadAllBytes(filename)))
					Check("the saved module can be read", saved.Types.Count == module.Types.Count && saved.Name == module.Name);
			}
			try {
				Directory.Delete(dir, recursive: true);
			}
			catch (IOException) {
			}
		}

		ResourceNode? FindResourceNode(ModuleDef module) =>
			(treeView.SelectedItem as ModuleDocumentNode)?.GetChildren().OfType<ResourcesFolderNode>().FirstOrDefault()?.GetChildren().OfType<ResourceNode>().FirstOrDefault();

		static string CreateTempDir() {
			var dir = Path.Combine(Path.GetTempPath(), "dnSpy.Avalonia.SmokeTest-" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(dir);
			return dir;
		}

		static void DeleteTempDir(string dir) {
			try {
				Directory.Delete(dir, recursive: true);
			}
			catch (IOException) {
			}
			catch (UnauthorizedAccessException) {
			}
		}

		static byte[] CreatePng(int width, int height, Func<int, int, SKColor> getColor) {
			using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul));
			for (int y = 0; y < height; y++) {
				for (int x = 0; x < width; x++)
					bitmap.SetPixel(x, y, getColor(x, y));
			}
			using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
			return data.ToArray();
		}

		// An icon with one PNG image
		static byte[] CreateIco(byte[] png, int size) {
			var stream = new MemoryStream();
			var writer = new BinaryWriter(stream);
			writer.Write((ushort)0);
			writer.Write((ushort)1);// icon
			writer.Write((ushort)1);// count
			writer.Write((byte)size);
			writer.Write((byte)size);
			writer.Write((byte)0);
			writer.Write((byte)0);
			writer.Write((ushort)1);
			writer.Write((ushort)32);
			writer.Write(png.Length);
			writer.Write(6 + 16);
			writer.Write(png);
			return stream.ToArray();
		}

		static Bgra32Image CreateImage(int width, int height, Func<int, int, (byte r, byte g, byte b, byte a)> getColor) {
			var image = new Bgra32Image(width, height);
			for (int y = 0; y < height; y++) {
				for (int x = 0; x < width; x++) {
					var (r, g, b, a) = getColor(x, y);
					int i = (y * width + x) * 4;
					image.Pixels[i] = b;
					image.Pixels[i + 1] = g;
					image.Pixels[i + 2] = r;
					image.Pixels[i + 3] = a;
				}
			}
			return image;
		}

		static (byte r, byte g, byte b, byte a) GetPixel(Bgra32Image image, int x, int y) {
			int i = (y * image.Width + x) * 4;
			return (image.Pixels[i + 2], image.Pixels[i + 1], image.Pixels[i], image.Pixels[i + 3]);
		}

		// Writes and reads image lists with each color depth and reads the image lists in a .NET Framework assembly
		// (they were created by WinForms and comctl32 on Windows) if it's in the NuGet cache
		void TestImageListStreamerSerializer() {
			var colors = new (byte r, byte g, byte b)[] {
				(0x80, 0, 0), (0, 0x80, 0), (0xFF, 0xFF, 0), (0, 0, 0xFF), (0xFF, 0xFF, 0xFF), (0xC0, 0xC0, 0xC0),
				(0x12, 0x34, 0x56), (0xFE, 0xDC, 0xBA), (0, 0, 0), (0x40, 0x80, 0xC0), (0xFF, 0, 0xFF), (0x33, 0x99, 0x66),
			};
			Bgra32Image MakeImage(int index) => CreateImage(8, 6, (x, y) => {
				if ((x + y + index) % 5 == 0)
					return (0, 0, 0, 0);
				var c = colors[(x * 3 + y + index) % colors.Length];
				return (c.r, c.g, c.b, 0xFF);
			});
			foreach (var depth in new[] { ImageListColorDepth.Depth4Bit, ImageListColorDepth.Depth8Bit, ImageListColorDepth.Depth16Bit, ImageListColorDepth.Depth24Bit, ImageListColorDepth.Depth32Bit }) {
				var list = new ImageListStreamerData { ColorDepth = depth, ImageWidth = 8, ImageHeight = 6 };
				// More than 4 images so the bitmap has more than one row of images
				for (int i = 0; i < 6; i++)
					list.Images.Add(MakeImage(i));
				var data = ImageListStreamerSerializer.Write(list, null);
				ImageListStreamerData? read = null;
				try {
					read = ImageListStreamerSerializer.Read(data);
				}
				catch (Exception ex) {
					Console.WriteLine($"  {ex}");
				}
				int tolerance = depth == ImageListColorDepth.Depth16Bit ? 8 : 0;
				bool same = read is not null && read.ColorDepth == depth && read.ImageWidth == 8 && read.ImageHeight == 6 && read.Images.Count == list.Images.Count;
				for (int i = 0; same && i < list.Images.Count; i++) {
					for (int y = 0; same && y < 6; y++) {
						for (int x = 0; same && x < 8; x++) {
							var (r1, g1, b1, a1) = GetPixel(list.Images[i], x, y);
							var (r2, g2, b2, a2) = GetPixel(read!.Images[i], x, y);
							same = a1 == a2 && (a1 == 0 || (Math.Abs(r1 - r2) <= tolerance && Math.Abs(g1 - g2) <= tolerance && Math.Abs(b1 - b2) <= tolerance));
						}
					}
				}
				Check($"a {(int)depth}-bit image list can be written and read", data.Length > 4 && data[0] == 'M' && data[1] == 'S' && data[2] == 'F' && data[3] == 't' && same);
			}

			// 32-bit images keep the alpha channel, the transparent color is transparent and the images are scaled
			var alphaList = new ImageListStreamerData { ColorDepth = ImageListColorDepth.Depth32Bit, ImageWidth = 4, ImageHeight = 4 };
			alphaList.Images.Add(CreateImage(4, 4, (x, y) => x == 0 ? ((byte)0xFF, (byte)0, (byte)0xFF, (byte)0xFF) : ((byte)0x10, (byte)0x20, (byte)0x30, (byte)0x80)));
			alphaList.Images.Add(CreateImage(8, 8, (x, y) => (0, 0, 0xFF, 0xFF)));
			var alphaRead = ImageListStreamerSerializer.Read(ImageListStreamerSerializer.Write(alphaList, (0xFF, 0, 0xFF)));
			Check("32-bit images keep their alpha channel", GetPixel(alphaRead.Images[0], 1, 1) == (0x10, 0x20, 0x30, 0x80));
			Check("the transparent color is transparent", GetPixel(alphaRead.Images[0], 0, 2).a == 0);
			Check("images are scaled to the image list's size", alphaRead.Images[1].Width == 4 && GetPixel(alphaRead.Images[1], 2, 2) == (0, 0, 0xFF, 0xFF));

			// System.Workflow.*.dll have image lists created on Windows (WinForms designer resources)
			var refAsmDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages", "microsoft.netframework.referenceassemblies.net48");
			var files = Directory.Exists(refAsmDir) ? Directory.GetFiles(refAsmDir, "System.Workflow.*.dll", SearchOption.AllDirectories) : Array.Empty<string>();
			if (files.Length == 0) {
				Console.WriteLine("SKIP: no .NET Framework 4.8 reference assemblies with WinForms image lists in the NuGet cache");
				return;
			}
			int found = 0, readOk = 0;
			foreach (var file in files) {
				using var module = ModuleDefMD.Load(file);
				foreach (var er in module.Resources.OfType<EmbeddedResource>()) {
					if (!ResourceReader.CouldBeResourcesFile(er.CreateReader()))
						continue;
					foreach (var element in ResourceReader.Read(module, er.CreateReader()).ResourceElements) {
						if (ResourceDataUtils.GetKind(module, element) != ResourceElementKind.ImageListStreamer)
							continue;
						found++;
						var imageList = ImageListStreamerSerializer.TryRead(module, element);
						if (imageList is not null && imageList.Images.Count > 0 && imageList.Images.Any(img => img.Pixels.Where((b, i) => i % 4 == 3).Any(a => a != 0)))
							readOk++;
						else
							Console.WriteLine($"  can't read {element.Name} in {er.Name} ({Path.GetFileName(file)})");
					}
				}
			}
			Check($"image lists created by WinForms can be read ({readOk}/{found})", found > 0 && readOk == found);
		}

		// Create serialized images, an image element and an image list, edit them with the image dialogs and undo
		void TestImageResources() {
			var module = DnlibModule;
			if (module is null || module.Resources.Count != 0 || !window.SelectReference(module) || !WaitFor(() => (treeView.SelectedItem as ModuleDocumentNode)?.Module == module)) {
				Check("the dnlib module without resources can be selected", false);
				return;
			}
			RunDialog(() => window.CreateResource(ResourceType.Embedded), dialog => ClickOK(dialog));
			var resourceNode = treeView.SelectedItem as ResourceNode;
			if (resourceNode?.Resource is not EmbeddedResource) {
				Check("a .resources file is created", false);
				return;
			}
			EmbeddedResource GetResource() => (EmbeddedResource)module.Resources.First(a => a.Name == "my.resources");
			ResourceElement? GetElement(string name) => ResourceReader.Read(module, GetResource().CreateReader()).ResourceElements.FirstOrDefault(a => a.Name == name);
			ResourceElementNode? GetElementNode(string name) => resourceNode.GetChildren().OfType<ResourceElementNode>().FirstOrDefault(a => a.ResourceElement.Name == name);

			var dir = CreateTempDir();
			var redPng = CreatePng(16, 16, (x, y) => x < 8 ? new SKColor(0xFF, 0, 0) : SKColors.Transparent);
			var bluePng = CreatePng(16, 16, (x, y) => new SKColor(0, 0, 0xFF));
			var pngFile = Path.Combine(dir, "red.png");
			var icoFile = Path.Combine(dir, "icon.ico");
			File.WriteAllBytes(pngFile, redPng);
			File.WriteAllBytes(icoFile, CreateIco(CreatePng(32, 32, (x, y) => new SKColor(0, 0x80, 0)), 32));

			// Create System.Data.Bitmap/Icon Resource
			window.CreateImageResourceElements(resourceNode, GetResource(), new[] { pngFile, icoFile });
			var bitmapElement = GetElement("red.png");
			var iconElement = GetElement("icon.ico");
			Check("serialized Bitmap and Icon elements are created", (bitmapElement?.ResourceData as BinaryResourceData)?.TypeName.StartsWith("System.Drawing.Bitmap,", StringComparison.Ordinal) == true &&
				(iconElement?.ResourceData as BinaryResourceData)?.TypeName.StartsWith("System.Drawing.Icon,", StringComparison.Ordinal) == true);
			Check("the serialized image has the image file", bitmapElement is not null && ResourceDataUtils.GetSerializedImageData(module, bitmapElement)?.SequenceEqual(redPng) == true);
			var bitmapNode = GetElementNode("red.png");
			Check("serialized images have an image node", bitmapNode?.Kind == ResourceElementKind.SerializedImage && GetElementNode("icon.ico")?.Kind == ResourceElementKind.SerializedImage && bitmapNode.Icon == dnSpy.Avalonia.Images.ImageCache.Get("Image"));
			if (bitmapNode is not null) {
				treeView.SelectedItem = bitmapNode;
				Check("the image's size is shown", WaitFor(() => code.Text.Contains("red.png = image 16x16")));
			}

			// Edit a serialized image: it's edited as an image file and serialized with the same format
			bool shown = RunDialog(() => window.EditSettings(fromCodeViewer: false), dialog => {
				var vm = dialog.DataContext as ImageResourceElementVM;
				var preview = dialog.GetVisualDescendants().OfType<Image>().FirstOrDefault(a => a.Name == "previewImage");
				Check("Edit Resource shows the image dialog", dialog is ImageResourceElementDlg && vm?.Data?.SequenceEqual(redPng) == true);
				Check("the image dialog shows the image", (preview?.Source as Bitmap)?.PixelSize.Width == 16);
				Screenshot(dialog, "45-image-resource");
				if (vm is not null) {
					vm.Name = "blue.png";
					vm.Data = bluePng;
				}
				ClickOK(dialog);
			});
			var blueElement = GetElement("blue.png");
			Check("the serialized image is updated", shown && GetElement("red.png") is null && (blueElement?.ResourceData as BinaryResourceData)?.Format == SerializationFormat.BinaryFormatter &&
				ResourceDataUtils.GetSerializedImageData(module, blueElement!)?.SequenceEqual(bluePng) == true);

			// An image file in a byte array element
			window.AddResourceElements(resourceNode, GetResource(), new[] { new ResourceElement { Name = "raw.png", ResourceData = new BuiltInResourceData(ResourceTypeCode.ByteArray, redPng) } });
			Check("a byte array with an image file is an image node", WaitFor(() => (treeView.SelectedItem as ResourceElementNode)?.Kind == ResourceElementKind.Image));
			shown = RunDialog(() => window.EditSettings(fromCodeViewer: false), dialog => {
				Check("Edit Resource shows the image dialog for an image file", dialog is ImageResourceElementDlg);
				if (dialog.DataContext is ImageResourceElementVM vm)
					vm.Data = bluePng;
				ClickOK(dialog);
			});
			Check("the image file is updated", shown && ((GetElement("raw.png")?.ResourceData as BuiltInResourceData)?.Data as byte[])?.SequenceEqual(bluePng) == true);

			// Create System.Windows.Forms.ImageListStreamer Resource
			var image1 = CreateImage(16, 16, (x, y) => x < 8 ? ((byte)0xFF, (byte)0, (byte)0, (byte)0xFF) : y < 8 ? ((byte)0xFF, (byte)0, (byte)0xFF, (byte)0xFF) : ((byte)0, (byte)0, (byte)0, (byte)0));
			var image2 = CreateImage(24, 24, (x, y) => (0, 0, 0xFF, 0xFF));
			shown = RunDialog(() => window.CreateImageListResourceElement(), dialog => {
				var vm = dialog.DataContext as ImageListVM;
				Check("Create ImageListStreamer shows the image list dialog", dialog is ImageListDlg && vm?.Name == "my.ImageStream");
				Check("an empty image list can't be created", vm?.HasError == true);
				if (vm is null)
					return;
				vm.ImageListStreamerVM.Collection.Add(new ImageVM(image1));
				vm.ImageListStreamerVM.Collection.Add(new ImageVM(image2));
				vm.TransparentColorVM.StringValue = "Magenta";
				Check("the image list dialog is valid", !vm.HasError && vm.TransparentColorVM.Value.ToArgb() == System.Drawing.Color.Magenta.ToArgb());
				Screenshot(dialog, "46-image-list");
				ClickOK(dialog);
			});
			var imageListElement = GetElement("my.ImageStream");
			var imageList = imageListElement is null ? null : ImageListStreamerSerializer.TryRead(module, imageListElement);
			Check("the image list is created", shown && (imageListElement?.ResourceData as BinaryResourceData)?.TypeName.StartsWith("System.Windows.Forms.ImageListStreamer,", StringComparison.Ordinal) == true &&
				imageList?.Images.Count == 2 && imageList.ImageWidth == 16 && imageList.ColorDepth == ImageListColorDepth.Depth32Bit);
			Check("the image list has the images", imageList is not null && GetPixel(imageList.Images[0], 0, 0) == (0xFF, 0, 0, 0xFF) && GetPixel(imageList.Images[0], 10, 2).a == 0 && GetPixel(imageList.Images[0], 10, 10).a == 0 && GetPixel(imageList.Images[1], 5, 5) == (0, 0, 0xFF, 0xFF));
			Check("the image list node is an image list", WaitFor(() => (treeView.SelectedItem as ResourceElementNode)?.Kind == ResourceElementKind.ImageListStreamer));

			// Edit the image list
			shown = RunDialog(() => window.EditSettings(fromCodeViewer: false), dialog => {
				var vm = dialog.DataContext as ImageListVM;
				Check("Edit Resource shows the image list dialog", dialog is ImageListDlg && vm?.ImageListStreamerVM.Collection.Count == 2 && vm.WidthVM.Value == 16);
				if (vm is null)
					return;
				vm.ColorDepthVM.SelectedItem = ImageListColorDepth.Depth8Bit;
				vm.ImageListStreamerVM.Collection.RemoveAt(1);
				ClickOK(dialog);
			});
			imageListElement = GetElement("my.ImageStream");
			imageList = imageListElement is null ? null : ImageListStreamerSerializer.TryRead(module, imageListElement);
			Check("the image list is updated", shown && imageList?.Images.Count == 1 && imageList.ColorDepth == ImageListColorDepth.Depth8Bit && GetPixel(imageList.Images[0], 0, 0) == (0xFF, 0, 0, 0xFF));

			for (int i = 0; i < 20 && window.EditService.IsModified(module); i++)
				window.EditService.Undo();
			Check("undo removes the image resources", WaitFor(() => module.Resources.Count == 0));
			DeleteTempDir(dir);
		}

		// The save resources commands: deserialized and raw data, sub dirs, and names that aren't valid filenames
		void TestSaveResources() {
			var module = DnlibModule;
			if (module is null || module.Resources.Count != 0 || !window.SelectReference(module) || !WaitFor(() => (treeView.SelectedItem as ModuleDocumentNode)?.Module == module)) {
				Check("the dnlib module without resources can be selected", false);
				return;
			}
			RunDialog(() => window.CreateResource(ResourceType.Embedded), dialog => ClickOK(dialog));
			if (treeView.SelectedItem is not ResourceNode resourceNode || resourceNode.Resource is not EmbeddedResource resource) {
				Check("a .resources file is created", false);
				return;
			}
			var png = CreatePng(4, 4, (x, y) => new SKColor(0, 0xFF, 0));
			var dir = CreateTempDir();
			var pngFile = Path.Combine(dir, "pic.png");
			File.WriteAllBytes(pngFile, png);
			window.AddResourceElements(resourceNode, resource, new[] {
				new ResourceElement { Name = "Greeting", ResourceData = new BuiltInResourceData(ResourceTypeCode.String, "Hello") },
				new ResourceElement { Name = "dir/sub/data.bin", ResourceData = new BuiltInResourceData(ResourceTypeCode.ByteArray, new byte[] { 1, 2, 3 }) },
				new ResourceElement { Name = "../evil.txt", ResourceData = new BuiltInResourceData(ResourceTypeCode.Int32, 42) },
				SerializedImageUtilities.CreateSerializedImage(pngFile),
			});
			treeView.SelectedItem = resourceNode;
			if (!WaitFor(() => treeView.SelectedItem == resourceNode)) {
				Check("the .resources file can be selected", false);
				return;
			}

			var files = window.GetSaveResourceFiles(fromCodeViewer: false, ResourceSaveDataKind.Deserialized);
			var rawFiles = window.GetSaveResourceFiles(fromCodeViewer: false, ResourceSaveDataKind.Serialized);
			Check("Save saves the .resources file's elements", files.Count == 4);
			Check("Raw Save saves the .resources file", rawFiles.Count == 1 && rawFiles[0].Name == "my.resources");

			// Like a right click, ContextMenu.Open() doesn't raise Opening which updates the menu items
			var menu = treeView.ContextMenu!;
			treeView.RaiseEvent(new ContextRequestedEventArgs());
			Settle();
			var headers = menu.Items.OfType<MenuItem>().Where(a => a.IsVisible).Select(a => a.Header as string).ToArray();
			Check("the context menu has the save resource commands", headers.Contains("Save 4 resources...") && headers.Contains("Save 4 resources, use sub dirs...") && headers.Contains("Raw Save my.resources...") && !headers.Any(a => a?.StartsWith("Raw Save 1 resources", StringComparison.Ordinal) == true));
			Screenshot("47-save-resources-menu");
			menu.Close();
			Settle();

			var subDir = Path.Combine(dir, "subdirs");
			var task = window.SaveResourcesToDirectoryAsync(files, subDir, useSubDirs: true);
			Check("the resources are saved in sub dirs", WaitFor(() => task.IsCompleted) && task.Result &&
				File.ReadAllBytes(Path.Combine(subDir, "dir", "sub", "data.bin")).SequenceEqual(new byte[] { 1, 2, 3 }) &&
				File.ReadAllBytes(Path.Combine(subDir, "Greeting")).SequenceEqual(new byte[] { 0xEF, 0xBB, 0xBF, (byte)'H', (byte)'e', (byte)'l', (byte)'l', (byte)'o' }) &&
				File.ReadAllBytes(Path.Combine(subDir, "pic.png")).SequenceEqual(png));
			Check("'..' in a resource name can't save a file outside the folder", File.Exists(Path.Combine(subDir, "__", "evil.txt")) && File.ReadAllText(Path.Combine(subDir, "__", "evil.txt")) == dnSpy.Contracts.Utilities.SimpleTypeConverter.ToString(42) && !File.Exists(Path.Combine(dir, "evil.txt")));
			var flatDir = Path.Combine(dir, "flat");
			task = window.SaveResourcesToDirectoryAsync(files, flatDir, useSubDirs: false);
			Check("the resources are saved in one folder", WaitFor(() => task.IsCompleted) && task.Result && File.Exists(Path.Combine(flatDir, "data.bin")) && File.Exists(Path.Combine(flatDir, "evil.txt")));
			var rawDir = Path.Combine(dir, "raw");
			task = window.SaveResourcesToDirectoryAsync(rawFiles, rawDir, useSubDirs: false);
			Check("Raw Save saves the .resources file", WaitFor(() => task.IsCompleted) && task.Result && File.ReadAllBytes(Path.Combine(rawDir, "my.resources")).SequenceEqual(((EmbeddedResource)module.Resources[0]).CreateReader().ToArray()));

			var picNode = ((ResourceNode)treeView.SelectedItem!).GetChildren().OfType<ResourceElementNode>().FirstOrDefault(a => a.ResourceElement.Name == "pic.png");
			if (picNode is not null)
				treeView.SelectedItem = picNode;
			if (picNode is not null && WaitFor(() => treeView.SelectedItem == picNode)) {
				var picFiles = window.GetSaveResourceFiles(fromCodeViewer: false, ResourceSaveDataKind.Deserialized);
				var picRawFiles = window.GetSaveResourceFiles(fromCodeViewer: false, ResourceSaveDataKind.Serialized);
				Check("Save saves a serialized image's image file", picFiles.Count == 1 && picFiles[0].GetData().SequenceEqual(png));
				Check("Raw Save saves the serialized data", picRawFiles.Count == 1 && picRawFiles[0].GetData().SequenceEqual(((BinaryResourceData)picNode.ResourceElement.ResourceData).Data));
				Check("the code viewer saves the shown resource", WaitFor(() => window.CurrentNode == picNode) && window.GetSaveResourceFiles(fromCodeViewer: true, ResourceSaveDataKind.Deserialized).Count == 1);
			}
			else
				Check("the serialized image can be selected", false);

			for (int i = 0; i < 20 && window.EditService.IsModified(module); i++)
				window.EditService.Undo();
			Check("undo removes the resources", WaitFor(() => module.Resources.Count == 0));
			DeleteTempDir(dir);
		}

		// Save All with two modified modules shows the Save Modules dialog, Options... edits a module's options
		static string CreateAssemblyFile(string dir, string name) {
			var module = new ModuleDefUser(name + ".dll");
			var asm = new AssemblyDefUser(name, new Version(1, 0, 0, 0));
			asm.Modules.Add(module);
			module.Types.Add(new TypeDefUser("NS", "MyClass", module.CorLibTypes.Object.TypeDefOrRef));
			var filename = Path.Combine(dir, name + ".dll");
			module.Write(filename);
			return filename;
		}

		void TestSaveAll() {
			var dir = CreateTempDir();
			var fileA = CreateAssemblyFile(dir, "SaveAllA");
			var fileB = CreateAssemblyFile(dir, "SaveAllB");
			window.OpenFiles(new[] { fileA, fileB }, select: false);
			ModuleDef? FindModule(string filename) => treeView.ItemsSource!.OfType<DocumentNode>().FirstOrDefault(a => a.Document.Filename == filename)?.Document.ModuleDef;
			if (!WaitFor(() => FindModule(fileA) is not null && FindModule(fileB) is not null)) {
				Check("the assemblies are opened", false);
				return;
			}
			var moduleA = FindModule(fileA)!;
			var moduleB = FindModule(fileB)!;
			void Rename(ModuleDef module) {
				var type = module.Types.First(a => a.Name == "MyClass");
				window.EditService.Apply(new DelegateModuleEdit(module, () => type.Name = "Renamed", () => type.Name = "MyClass"));
			}
			Rename(moduleA);
			Rename(moduleB);
			Check("both modules are modified", window.EditService.IsModified(moduleA) && window.EditService.IsModified(moduleB));

			var copyA = Path.Combine(dir, "copy", "SaveAllA.dll");
			Directory.CreateDirectory(Path.GetDirectoryName(copyA)!);
			Task<bool>? saveTask = null;
			bool shown = RunDialog(() => saveTask = window.SaveAllAsync(), dialog => {
				var vm = dialog.DataContext as SaveMultiModuleVM;
				Check("Save All shows the Save Modules dialog", dialog is SaveMultiModuleDlg && vm?.Modules.Count == 2 && vm.Modules.Any(a => a.FileName == fileA) && vm.Modules.Any(a => a.FileName == fileB));
				Screenshot(dialog, "48-save-all");
				var optionsA = vm?.Modules.FirstOrDefault(a => a.Module == moduleA);
				if (vm is null || optionsA is null)
					return;
				bool optionsShown = RunDialog(() => ((SaveMultiModuleDlg)dialog).ShowOptions(optionsA), optionsDialog => {
					Check("Options... shows the save module dialog", optionsDialog is SaveModuleOptionsDlg && FindTextBox(optionsDialog, "filenameTextBox")?.Text == fileA);
					var filenameTextBox = FindTextBox(optionsDialog, "filenameTextBox");
					if (filenameTextBox is not null)
						filenameTextBox.Text = copyA;
					ClickOK(optionsDialog);
				});
				Check("Options... changes the module's options", optionsShown && optionsA.FileName == copyA);
				ClickOK(dialog);
				Check("Save All closes the dialog when the modules were saved", WaitFor(() => !DialogWindow.OpenDialogs.Contains(dialog), TimeSpan.FromSeconds(60)));
			});
			Check("Save All was shown", shown);
			Check("Save All saves the modules", saveTask is not null && WaitFor(() => saveTask.IsCompleted) && saveTask.Result);
			string? GetTypeName(string filename) {
				if (!File.Exists(filename))
					return null;
				using var saved = ModuleDefMD.Load(File.ReadAllBytes(filename));
				return saved.Types.FirstOrDefault(a => a.Namespace == "NS")?.Name;
			}
			Check("the modules are written to the filenames in the dialog", GetTypeName(copyA) == "Renamed" && GetTypeName(fileB) == "Renamed" && GetTypeName(fileA) == "MyClass");
			Check("a module saved to its own file isn't modified", !window.EditService.IsModified(moduleB) && window.EditService.IsModified(moduleA));

			// One modified module: the Save Module dialog is shown
			shown = RunDialog(() => saveTask = window.SaveAllAsync(), dialog => {
				Check("Save All with one module shows the save module dialog", dialog is SaveModuleOptionsDlg && (dialog.DataContext as SaveModuleOptionsVM)?.Module == moduleA);
				ClickOK(dialog);
			});
			Check("Save All saves the module", shown && saveTask is not null && WaitFor(() => saveTask.IsCompleted, TimeSpan.FromSeconds(60)) && saveTask.Result && GetTypeName(fileA) == "Renamed" && !window.EditService.ModifiedModules.Any());

			// The roots aren't visible (they're the last ones) so they're not clicked
			foreach (var filename in new[] { fileA, fileB }) {
				var root = treeView.ItemsSource!.OfType<DocumentNode>().FirstOrDefault(a => a.Document.Filename == filename);
				if (root is null)
					continue;
				treeView.SelectedItem = root;
				if (WaitFor(() => treeView.SelectedItem == root)) {
					window.CloseSelectedDocuments();
					WaitFor(() => FindModule(filename) is null);
				}
			}
			Check("the saved assemblies are closed", FindModule(fileA) is null && FindModule(fileB) is null);
			DeleteTempDir(dir);
		}

		// Not ModuleDef.Find(), its cache throws when the types list was modified
		static TypeDef? FindNewType(ModuleDef module) => module.Types.FirstOrDefault(a => a.Namespace == "dnlib.DotNet.Pdb" && a.Name == "MyType");

		static void ClickOK(DialogWindow dialog) {
			var okButton = dialog.GetVisualDescendants().OfType<Button>().FirstOrDefault(a => a.IsDefault);
			if (okButton is not null && okButton.IsEffectivelyEnabled)
				Click(dialog, okButton, new Point(5, 5));
		}

		// Calls 'show' which shows a modal dialog (it runs a nested dispatcher frame until it's closed) and runs
		// 'interact' while it's open. The dialog is canceled afterwards if it's still open. Returns false if no
		// dialog was shown.
		bool RunDialog(Action show, Action<DialogWindow> interact) {
			int depth = DialogWindow.OpenDialogs.Count;
			bool ran = false, done = false;
			void Job() {
				if (done)
					return;
				if (DialogWindow.OpenDialogs.Count <= depth) {
					// Not Post(): RunJobs() runs until the queue is empty and the key press methods call it
					DispatcherTimer.RunOnce(Job, TimeSpan.FromMilliseconds(20));
					return;
				}
				done = ran = true;
				var dialog = DialogWindow.OpenDialogs[DialogWindow.OpenDialogs.Count - 1];
				try {
					Settle();
					interact(dialog);
				}
				catch (Exception ex) {
					Check($"dialog interaction: {ex}", false);
				}
				finally {
					if (DialogWindow.OpenDialogs.Contains(dialog))
						dialog.CloseDialog(false);
				}
			}
			Dispatcher.UIThread.Post(Job, DispatcherPriority.Background);
			show();
			done = true;
			Settle();
			return ran;
		}

		int RootCount => treeView.ItemsSource!.Cast<object>().Count();
		string SelectedNodeText => treeView.SelectedItem?.ToString() ?? string.Empty;

		static TreeNode? GetRoot(TreeNode? node) {
			while (node?.Parent is not null)
				node = node.Parent;
			return node;
		}

		// Shows why a compile check failed
		static void PrintDiagnostics(EditCodeWindow editWindow) {
			Console.WriteLine($"  compiling: {editWindow.IsCompiling}, {editWindow.DiagnosticItems.Count} diagnostic(s)");
			foreach (var item in editWindow.DiagnosticItems.Take(10)) {
				Console.WriteLine($"  {item.Diagnostic.Severity} {item.Diagnostic.Id}: {item.Diagnostic.Description} {item.Location}");
				if (item.Diagnostic.Severity == CompilerDiagnosticSeverity.Error && item.Diagnostic.LineLocationSpan is LineLocationSpan span && item.Diagnostic.Filename == "main.cs") {
					var doc = editWindow.Editors[0].Document;
					if (span.StartLinePosition.Line < doc.LineCount)
						Console.WriteLine("    " + doc.GetText(doc.GetLineByNumber(span.StartLinePosition.Line + 1)).Trim());
				}
			}
		}

		bool Check(string name, bool ok) {
			Console.WriteLine($"{(ok ? "PASS" : "FAIL")}: {name}");
			if (!ok)
				failures++;
			return ok;
		}

		// Runs the dispatcher until the condition is true. Decompilation happens on another thread.
		static bool WaitFor(Func<bool> condition) => WaitFor(condition, Timeout);

		static bool WaitFor(Func<bool> condition, TimeSpan timeout) {
			var sw = Stopwatch.StartNew();
			do {
				Dispatcher.UIThread.RunJobs();
				AvaloniaHeadlessPlatform.ForceRenderTimerTick();
				if (condition())
					return true;
				Thread.Sleep(20);
			} while (sw.Elapsed < timeout);
			return false;
		}

		// Lets layout, deferred dispatcher work and rendering catch up
		static void Settle() => WaitFor(() => false, TimeSpan.FromMilliseconds(500));

		void Screenshot(string name) => Screenshot(window, name);

		void Screenshot(TopLevel topLevel, string name) {
			if (screenshotDir is null)
				return;
			Settle();
			topLevel.CaptureRenderedFrame()?.Save(Path.Combine(screenshotDir, name + ".png"), new PngBitmapEncoderOptions());
		}

		void PressKey(Key key, RawInputModifiers modifiers, PhysicalKey physicalKey) {
			window.KeyPress(key, modifiers, physicalKey, null);
			window.KeyRelease(key, modifiers, physicalKey, null);
		}

		void Click(Visual visual, Point point, RawInputModifiers modifiers = RawInputModifiers.None, MouseButton button = MouseButton.Left) =>
			Click(window, visual, point, modifiers, button);

		static void Click(TopLevel topLevel, Visual visual, Point point, RawInputModifiers modifiers = RawInputModifiers.None, MouseButton button = MouseButton.Left) {
			var p = visual.TranslatePoint(point, topLevel) ?? throw new InvalidOperationException("Not in the window");
			topLevel.MouseMove(p, modifiers);
			topLevel.MouseDown(p, button, modifiers);
			topLevel.MouseUp(p, button, modifiers);
		}

		// Text is a prefix of the node's text
		TreeViewItem? FindItem(string text) =>
			treeView.GetVisualDescendants().OfType<TreeViewItem>().FirstOrDefault(a => a.DataContext?.ToString()?.StartsWith(text, StringComparison.Ordinal) == true);

		void SelectTreeItem(string text) {
			WaitFor(() => FindItem(text) is not null);
			var item = FindItem(text) ?? throw new InvalidOperationException($"Tree node '{text}' wasn't found");
			item.BringIntoView();
			Settle();
			// The header is to the right of the expander
			var header = item.GetVisualDescendants().OfType<ContentPresenter>().First(a => a.Name == "PART_HeaderPresenter");
			Click(header, new Point(30, header.Bounds.Height / 2));
			Settle();
		}

		void ExpandAndSelect(string parent, string child) {
			SelectTreeItem(parent);
			PressKey(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight);
			Check($"Right arrow expands '{parent}'", WaitFor(() => FindItem(child) is not null));
			SelectTreeItem(child);
		}

		void ClickCode(int offset, RawInputModifiers modifiers = RawInputModifiers.None) {
			code.ScrollTo(code.Document.GetLineByOffset(offset).LineNumber, 1);
			Settle();
			var textView = code.TextArea.TextView;
			var location = code.Document.GetLocation(offset);
			var point = textView.GetVisualPosition(new TextViewPosition(location), VisualYPosition.LineMiddle) - textView.ScrollOffset;
			Click(textView, point, modifiers);
		}

		ModuleDef? DnlibModule =>
			treeView.ItemsSource!.OfType<DocumentNode>().Select(a => a.Document.ModuleDef).FirstOrDefault(a => a?.Assembly?.Name == "dnlib");

		void SelectDecompiler(string name) =>
			decompilerComboBox.SelectedItem = decompilerComboBox.ItemsSource!.Cast<IDecompiler>().First(a => a.UniqueNameUI == name);

		sealed class AssertLogger : TraceListener {
			public static int MefErrors;
			public override void Fail(string? message, string? detailMessage) => Console.WriteLine($"  Debug.Assert failed: {message}");
			public override void Write(string? message) { }
			public override void WriteLine(string? message) {
				if (message?.StartsWith("MEF error: ", StringComparison.Ordinal) == true) {
					MefErrors++;
					Console.WriteLine("  " + message);
				}
			}
		}
	}
}
