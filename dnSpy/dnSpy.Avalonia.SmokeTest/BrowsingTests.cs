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
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using dnlib.DotNet;
using dnSpy.Avalonia.Dialogs;
using dnSpy.Avalonia.TreeNodes;
using dnSpy.Avalonia.UI;
using dnSpy.Contracts.Decompiler;

namespace dnSpy.Avalonia.SmokeTest {
	// Options, find, go to, reload, lists, saved tabs and project export
	sealed partial class Program {
		void TestBrowsing() {
			var module = DnlibModule!;
			var utf8 = module.Find("dnlib.DotNet.UTF8String", false);
			window.SelectReference(utf8);
			Check("UTF8String is shown", WaitFor(() => code.Text.Contains("class UTF8String ")));

			// Find
			code.Focus();
			PressKey(Key.F, RawInputModifiers.Control, PhysicalKey.F);
			Check("Ctrl+F opens the search panel", WaitFor(() => code.SearchPanel.IsOpened));
			code.SearchPanel.SearchPattern = "IsNullOrEmpty";
			code.SearchPanel.FindNext(0);
			Check("the text is found", WaitFor(() => code.SelectedText == "IsNullOrEmpty"));
			Screenshot("70-find");
			code.SearchPanel.Close();

			// Go to
			var method = utf8.Methods.First(a => a.Name == "GetHashCode");
			Check("a token can be shown", window.GoToToken(module, $"0x{method.MDToken.Raw:X8}") && WaitFor(() => window.CurrentNode?.Reference == method));
			Check("an invalid token isn't shown", !window.GoToToken(module, "06FFFFFF") && !window.GoToToken(module, "xyz"));
			code.Focus();
			PressKey(Key.G, RawInputModifiers.Control, PhysicalKey.G);
			Check("Ctrl+G shows the go to line dialog", WaitFor(() => window.OwnedWindows.Count == 1));
			foreach (var dialog in window.OwnedWindows.ToArray())
				dialog.Close();
			Settle();
			Check("a .NET type has a documentation page", MainWindow.GetDocsUrl(module.CorLibTypes.String.TypeDefOrRef) == "https://learn.microsoft.com/dotnet/api/system.string");
			Check("other types don't", MainWindow.GetDocsUrl(utf8) is null);

			// Base and derived types
			var moduleDef = module.Find("dnlib.DotNet.ModuleDef", false);
			window.SelectReference(moduleDef);
			var typeNode = (TreeNode)treeView.SelectedItem!;
			typeNode.IsExpanded = true;
			var folders = typeNode.GetChildren().OfType<TypeHierarchyFolderNode>().ToArray();
			Check("a class has base types and derived types", folders.Length == 2 && folders[0].GetChildren().Any(a => a.ToString() == "IModule") &&
				folders[1].GetChildren().Any(a => a.ToString() == "ModuleDefMD2"));
			folders[0].IsExpanded = folders[1].IsExpanded = true;
			Settle();
			Screenshot("702-base-types");
			folders[0].IsExpanded = folders[1].IsExpanded = typeNode.IsExpanded = false;

			// Command line
			Check("a member can be selected with its doc ID", window.SelectMember("T:dnlib.DotNet.UTF8String") && WaitFor(() => window.CurrentNode?.Reference == utf8) && !window.SelectMember("T:Missing"));
			var args = new CommandLineArgs(new[] { "a.dll", "--select", "0x06000001", "--theme", "dark", "-p", "123", "--", "--b.dll" });
			Check("the command line is parsed", args.Error is null && args.Filenames.SequenceEqual(new[] { "a.dll", "--b.dll" }) && args.SelectMember == "0x06000001" && args.Theme == "Dark" && args.ProcessId == 123);
			args = new CommandLineArgs(new[] { "--search-for", "method", "--search-in", "selected", "--culture", "de", "--settings-file", "s.xml", "-pn", "test*" });
			Check("search, language, settings file and process options are parsed", args.Error is null && args.SearchType == dnSpy.Search.SearchType.MethodDef && args.SearchLocation == dnSpy.Search.SearchLocation.SelectedFiles &&
				args.Culture?.Name == "de" && args.SettingsFilename == System.IO.Path.GetFullPath("s.xml") && args.ProcessName == "test*");
			Check("invalid option values are errors", new CommandLineArgs(new[] { "--search-for", "xyz" }).Error is not null && new CommandLineArgs(new[] { "--search-in", "xyz" }).Error is not null && new CommandLineArgs(new[] { "--culture", "not-a-culture" }).Error is not null);
			Check("invalid options are errors", new CommandLineArgs(new[] { "--xyz" }).Error is not null && new CommandLineArgs(new[] { "--pid" }).Error is not null);

			// Options
			var csharp = window.Host.DecompilerService.AllDecompilers.First(a => a.GenericGuid == DecompilerConstants.LANGUAGE_CSHARP);
			var tokenOption = csharp.Settings.TryGetOption(DecompilerOptionConstants.ShowTokenAndRvaComments_GUID)!;
			window.SelectReference(utf8);
			Check("tokens are shown in comments", WaitFor(() => code.Text.Contains("// Token: ")));
			void SetOption(string page, string text, bool value) => Check($"the options have '{text}'", RunDialog(() => window.ShowOptions(), dialog => {
				var options = (OptionsDialog)dialog;
				options.Pages.SelectedItem = options.Pages.Items.OfType<TabItem>().First(a => (string?)a.Header == page);
				Settle();
				if (value)
					Screenshot(dialog, "71-options-" + page.Replace("#", "Sharp"));
				var checkBox = dialog.GetVisualDescendants().OfType<CheckBox>().First(a => (a.Content as TextBlock)?.Text == text);
				checkBox.IsChecked = value;
				ClickOK(dialog);
			}));
			var tokenText = tokenOption.Description!;
			SetOption("C#", tokenText, false);
			Check("a decompiler option updates the code", tokenOption.Value is false && WaitFor(() => code.Text.Contains("class UTF8String ") && !code.Text.Contains("// Token: ")));
			SetOption("C#", tokenText, true);
			SetOption("General", "Show tokens in the tree view", true);
			Check("tokens are shown in the tree view", WaitFor(() => SelectedNodeText.Contains($"@{utf8.MDToken.Raw:X8}")));
			SetOption("General", "Show tokens in the tree view", false);
			double fontSize = code.FontSize;
			code.Focus();
			PressKey(Key.OemPlus, RawInputModifiers.Control, PhysicalKey.Equal);
			Check("Ctrl++ zooms in", code.FontSize == fontSize + 1);
			PressKey(Key.D0, RawInputModifiers.Control, PhysicalKey.Digit0);
			Check("Ctrl+0 resets the zoom", code.FontSize == fontSize);

			// Export
			var dir = CreateTempDir();
			try {
				Check("the export dialog is shown", RunDialog(() => window.ExportToProject(), dialog => {
					var export = (ExportProjectDialog)dialog;
					export.Directory.Text = dir;
					Screenshot(dialog, "72-export");
					_ = export.ExportAsync();
					Check("the project is exported", WaitFor(() => export.IsComplete, TimeSpan.FromMinutes(5)));
					Console.WriteLine("  " + export.Log.Replace("\n", "\n  "));
				}));
				Check("there's a project, a solution and source code", Directory.GetFiles(dir, "*.csproj", SearchOption.AllDirectories).Length == 1 &&
					Directory.GetFiles(dir, "*.sln").Length == 1 && Directory.GetFiles(dir, "UTF8String.cs", SearchOption.AllDirectories).Length == 1);
			}
			finally {
				DeleteTempDir(dir);
			}

			// Reload
			window.SelectReference(utf8);
			WaitFor(() => code.Text.Contains("class UTF8String "));
			window.OpenInNewTab(window.CurrentNode!);
			WaitFor(() => code.Text.Contains("class UTF8String "));
			var tabs = window.GetSavedTabs();
			Check("the open tabs are saved", tabs.Count(a => a.Token == utf8.MDToken.Raw) == 2 && tabs.Count(a => a.IsActive) == 1);
			_ = window.ReloadAllAsync();
			Settle();
			Check("the files are reloaded", WaitFor(() => DnlibModule is ModuleDef newModule && newModule != module));
			Check("the tabs are restored", WaitFor(() => window.DocumentTabs.Count == tabs.Length && code.Text.Contains("class UTF8String ") && window.CurrentNode?.Reference is TypeDef type && type != utf8));
			window.CloseTabsExceptActive();

			// Lists
			int count = RootCount;
			void OpenList(string name, bool create) => Check($"the list {name} can be opened", RunDialog(() => _ = window.OpenListAsync(), dialog => {
				var lists = (AssemblyListsDialog)dialog;
				if (create) {
					lists.NewName.Text = name;
					Click(dialog, lists.AddButton, new global::Avalonia.Point(5, 5));
				}
				lists.ListBox.SelectedItem = name;
				ClickOK(dialog);
			}));
			OpenList("Test", create: true);
			Check("the new list is empty", WaitFor(() => RootCount == 0));
			OpenList("Default", create: false);
			Check("the first list has the same files", WaitFor(() => DnlibModule is not null) && RootCount <= count);

			Check(".NET assemblies can be found", RunDialog(() => new RuntimeAssembliesDialog().ShowModal(window), dialog => {
				((RuntimeAssembliesDialog)dialog).SearchText.Text = "Private.CoreLib";
				Settle();
				Screenshot(dialog, "73-runtime-assemblies");
				Check("there's a System.Private.CoreLib", ((RuntimeAssembliesDialog)dialog).ListBox.ItemCount > 0);
			}));
		}
	}
}
