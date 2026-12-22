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
using Avalonia.Headless;
using dnlib.DotNet;
using dnSpy.Avalonia.Hex;

namespace dnSpy.Avalonia.SmokeTest {
	// Hex editor navigation, the strings window and C# Interactive
	sealed partial class Program {
		void TestHexTools() {
			var module = (ModuleDefMD)DnlibModule!;
			var panel = window.OpenHexEditor(module.Location)!;
			var editor = panel.Editor;
			Settle();
			var structure = panel.Structure;
			Check("the file's structures are found", structure is not null);
			if (structure is null)
				return;
			Check("the DOS header is found", structure.FindStructure(0)?.Name == "DOS header");

			// Method body
			var method = module.Find("dnlib.DotNet.UTF8String", false).Methods.First(a => a.Name == "GetHashCode");
			var offset = (long)module.Metadata.PEImage.ToFileOffset(method.RVA);
			Check("an RVA can be converted", structure.FromRva((uint)method.RVA) == offset && structure.ToRva(offset) == (uint)method.RVA);
			Check("a method body is found", structure.FindStructure(offset + 1)?.Name.Contains("UTF8String::GetHashCode") == true);
			editor.MoveCaret(offset + 1);
			Screenshot("74-hex-method");
			Check("F12 shows the method", window.GoToCode(panel) && WaitFor(() => window.CurrentNode?.Reference == method && code.Text.Contains("GetHashCode")));

			// Write a new body
			var isNull = module.Find("dnlib.DotNet.UTF8String", false).Methods.First(a => a.Name == "IsNull");
			var isNullOffset = (long)module.Metadata.PEImage.ToFileOffset(isNull.RVA);
			window.OpenHexEditor(module.Location);
			editor.MoveCaret(isNullOffset);
			Check("a method body can be overwritten", !panel.WriteMethodBody(null) && panel.WriteMethodBody(true) && panel.Document.Read(isNullOffset, 3).SequenceEqual(new byte[] { 0x0A, 0x17, 0x2A }));
			var patched = ModuleDefMD.Load(panel.Document.Read(0, (int)panel.Document.Length));
			var instrs = ((MethodDef)patched.ResolveToken(isNull.MDToken)).Body.Instructions;
			Check("the new body returns true", instrs.Count == 2 && instrs[0].OpCode.Code == dnlib.DotNet.Emit.Code.Ldc_I4_1 && instrs[1].OpCode.Code == dnlib.DotNet.Emit.Code.Ret);
			editor.Undo();
			Check("it can be undone", !panel.Document.IsModified);

			// Metadata table row
			window.OpenHexEditor(module.Location);
			var rowOffset = structure.FromToken(method.MDToken.Raw)!.Value;
			editor.MoveCaret(rowOffset);
			Check("a table column is found", structure.FindStructure(rowOffset)?.Name.StartsWith($"Method 0x{method.MDToken.Raw:X8} RVA = 0x", StringComparison.Ordinal) == true);
			Screenshot("75-hex-row");
			Check("the RVA column can be followed", panel.FollowReference() && editor.CaretOffset == offset);
			// RVA (4), ImplFlags (2), Flags (2), Name
			Check("the name column has the name", structure.FindStructure(rowOffset + 8)?.Name.Contains("\"GetHashCode\"") == true);
			Check("the token of the row is found", structure.FindToken(rowOffset) == method.MDToken.Raw);

			// Find
			panel.FindText.Text = "50 45 00 00 ?? ??";
			editor.MoveCaret(0);
			long peOffset = (long)module.Metadata.PEImage.ImageNTHeaders.StartOffset;
			panel.ShowFind();
			Check("bytes can be found", panel.FindNext(forward: true) && editor.CaretOffset == peOffset && editor.Selection == (peOffset, peOffset + 6));
			Screenshot("76-hex-find");
			Check("the C# array has the bytes", HexContextMenu.GetText(editor, HexCopyKind.CSharpArray).Replace("\r", string.Empty).StartsWith("new byte[] {\n\t0x50, 0x45, 0x00, 0x00, ", StringComparison.Ordinal));
			Check("searching backwards continues at the end", panel.FindNext(forward: false));
			panel.FindText.Text = "4D5";
			Check("an invalid pattern isn't found", !panel.FindNext(forward: true));

			// Patterns across chunks
			var data = new byte[3 * 1024 * 1024];
			var chunkPos = 1024 * 1024 - 2;
			data[chunkPos] = 1; data[chunkPos + 1] = 2; data[chunkPos + 2] = 3;
			var doc = new HexDocument("test", null, data);
			var pattern = HexSearch.TryParse("01 02 03", HexSearchKind.Hex)!;
			Check("bytes are found across chunks", HexSearch.Find(doc, pattern, 0, doc.Length, true) == chunkPos && HexSearch.Find(doc, pattern, 0, doc.Length, false) == chunkPos);
			Check("bytes outside the range aren't found", HexSearch.Find(doc, pattern, chunkPos + 1, doc.Length, true) is null && HexSearch.Find(doc, pattern, 0, chunkPos, false) is null);
			window.CloseActiveTab();
			Settle();
		}

		void TestStrings() {
			var module = DnlibModule!;
			window.SelectReference(module.Find("dnlib.DotNet.UTF8String", false));
			window.ShowStrings();
			var panel = window.StringsPanel!;
			Check("strings are found", WaitFor(() => !panel.IsSearching && panel.Rows.Count > 1000, TimeSpan.FromMinutes(1)));
			panel.SearchText.Text = "mscorlib";
			Check("the strings can be filtered", WaitFor(() => panel.Rows.Count > 0 && panel.Rows.All(a => a.Value.Contains("mscorlib", StringComparison.OrdinalIgnoreCase))));
			Screenshot("77-strings");
			var reference = panel.Rows.First(a => a.Kind == Strings.StringKind.IL);
			window.FollowString(reference, newTab: false);
			Check("the string's code is shown", WaitFor(() => code.Document.TextLength != 0 && code.Document.GetText(code.Document.GetLineByOffset(code.CaretOffset)).Contains("mscorlib")));
			window.HideToolPanel(window.ActiveToolPanel!);
		}

		void TestScript() {
			var panel = window.ShowScript();
			bool Run(string text, string expected) {
				int length = panel.OutputText.Length;
				_ = panel.ExecuteAsync(text);
				return WaitFor(() => !panel.IsExecuting && panel.OutputText.Substring(Math.Min(length, panel.OutputText.Length)).Contains(expected), TimeSpan.FromMinutes(1));
			}
			Check("C# code is executed", Run("var x = 1 + 2; x * 7", "21"));
			Check("variables are kept", Run("x", "3"));
			Check("scripts can use the loaded modules", Run("Modules.Single(a => a.Name == \"dnlib.dll\").Types.Count(a => a.Name == \"UTF8String\")", "> Modules.Single(a => a.Name == \"dnlib.dll\").Types.Count(a => a.Name == \"UTF8String\")\n1\n"));
			Check("scripts can decompile code", Run("PrintLine(Decompile(Modules.Single(a => a.Name == \"dnlib.dll\").Find(\"dnlib.DotNet.UTF8String\", false)).Contains(\"class UTF8String\"))", "True"));
			Check("compiler errors are shown", Run("int y = \"\";", "CS0029"));
			Check("exceptions are shown", Run("throw new InvalidOperationException(\"oops\");", "oops"));
			// Type it like a user
			panel.Input.Focus();
			Settle();
			window.KeyTextInput("x + 100");
			PressKey(global::Avalonia.Input.Key.Enter, global::Avalonia.Input.RawInputModifiers.None, global::Avalonia.Input.PhysicalKey.Enter);
			Check("Enter runs the code", WaitFor(() => panel.OutputText.Contains("\n103\n"), TimeSpan.FromSeconds(30)));
			Screenshot("78-script");
			_ = panel.ExecuteAsync("#reset");
			Check("a reset script has no variables", Run("x", "CS0103"));
			window.HideToolPanel(window.ActiveToolPanel!);
		}
	}
}
