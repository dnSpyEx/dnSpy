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
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using dnlib.DotNet;
using dnSpy.Avalonia.Hex;
using dnSpy.Avalonia.Scripting;
using dnSpy.Avalonia.Strings;
using dnSpy.Avalonia.TreeNodes;
using dnSpy.Contracts.Documents;
using dnSpy.Contracts.Metadata;

namespace dnSpy.Avalonia {
	// The strings window, the C# Interactive window and the hex editor's navigation commands
	sealed partial class MainWindow {
		StringsPanel? stringsPanel;
		TabItem? stringsToolTab;
		ScriptPanel? scriptPanel;
		TabItem? scriptToolTab;

		internal StringsPanel? StringsPanel => stringsPanel;
		internal ScriptPanel? ScriptPanel => scriptPanel;

		void Strings_Click(object? sender, RoutedEventArgs e) => ShowStrings();
		// Finds the strings in the selected modules
		internal void ShowStrings() {
			if (stringsPanel is null) {
				var panel = stringsPanel = new StringsPanel();
				panel.FollowReference += FollowString;
				stringsToolTab = CreateToolPanel("Strings", panel);
				editService.ModuleChanged += (s, e) => {
					if (IsToolPanelVisible(stringsToolTab) && panel.Modules.Intersect(e.Modules).Any())
						panel.Analyze(panel.Modules);
				};
				host.DocumentService.CollectionChanged += (s, e) => {
					// Don't show or keep the closed modules in memory
					var open = panel.Modules.Where(a => FindDocument(a) is not null).ToArray();
					if (open.Length != panel.Modules.Length)
						panel.Analyze(open);
				};
			}
			ShowToolPanel(stringsToolTab!);
			stringsPanel.Analyze(GetSelectedModules());
			Dispatcher.UIThread.Post(() => stringsPanel.SearchText.Focus(), DispatcherPriority.Loaded);
		}

		internal void FollowString(StringReference reference, bool newTab) {
			if (reference.Kind == StringKind.IL && reference.Owner is MethodDef method)
				ShowMethodOffset(method, reference.ILOffset, newTab);
			else
				ShowReference(reference.Owner, newTab);
		}

		internal bool ShowReference(object reference, bool newTab) {
			if (treeModel.FindNode(reference) is not TreeNode node)
				return false;
			ShowNode(node, newTab, moveCaret: null);
			return true;
		}

		// Shows the method and moves the caret to the statement at the IL offset
		internal bool ShowMethodOffset(MethodDef method, uint ilOffset, bool newTab) {
			if ((treeModel.FindNode(method) ?? treeModel.FindNode(method.DeclaringType)) is not TreeNode node)
				return false;
			ShowNode(node, newTab, viewer => {
				var key = new ModuleTokenId(debugger.ModuleIdProvider.Create(method.Module), method.MDToken);
				if (GetMethodDebugService(viewer)?.FindByCodeOffset(key, ilOffset) is not { } statement)
					return false;
				viewer.MoveCaret(statement.TextSpan.Start);
				return true;
			});
			return true;
		}

		void CSharpInteractive_Click(object? sender, RoutedEventArgs e) => ShowScript();
		internal ScriptPanel ShowScript() {
			if (scriptPanel is null) {
				scriptPanel = new ScriptPanel(() => new ScriptGlobals(host, this));
				scriptToolTab = CreateToolPanel("C# Interactive", scriptPanel);
			}
			ShowToolPanel(scriptToolTab!);
			Dispatcher.UIThread.Post(() => scriptPanel.Input.Focus(), DispatcherPriority.Loaded);
			return scriptPanel;
		}

		// Shows the code of the method body or the metadata table row at the caret in the hex editor
		internal bool GoToCode(HexEditorPanel panel) {
			if (panel.Structure is not HexFileStructure structure || panel.Document.Filename is not string filename)
				return false;
			var module = host.DocumentService.GetDocuments().SelectMany(a => a.GetAllChildrenAndSelf()).
				FirstOrDefault(a => a.ModuleDef is ModuleDefMD && StringComparer.Ordinal.Equals(a.Filename, filename))?.ModuleDef as ModuleDefMD;
			if (module is null) {
				OpenFiles(new[] { filename }, select: false);
				module = host.DocumentService.GetDocuments().SelectMany(a => a.GetAllChildrenAndSelf()).FirstOrDefault(a => StringComparer.Ordinal.Equals(a.Filename, filename) && a.ModuleDef is ModuleDefMD)?.ModuleDef as ModuleDefMD;
			}
			var offset = panel.Editor.CaretOffset;
			var token = structure.FindToken(offset);
			if (token == 0 || module?.ResolveToken(token) is not object reference)
				return false;
			return structure.FindMethod(offset) is { } info && reference is MethodDef method ? ShowMethodOffset(method, info.ilOffset, newTab: false) : ShowReference(reference, newTab: false);
		}
	}
}
