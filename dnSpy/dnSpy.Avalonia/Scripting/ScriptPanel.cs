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
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using dnlib.DotNet;
using dnSpy.Avalonia.Controls;
using dnSpy.Avalonia.Debugger;
using dnSpy.Contracts.Documents;
using dnSpy.Contracts.Scripting;
using dnSpy.Contracts.Text;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Scripting;
using Microsoft.CodeAnalysis.CSharp.Scripting.Hosting;
using Microsoft.CodeAnalysis.Scripting;
using Microsoft.CodeAnalysis.Scripting.Hosting;

namespace dnSpy.Avalonia.Scripting {
	// The C# Interactive window
	sealed class ScriptPanel : DockPanel {
		const string Help = "Enter runs the code, Shift+Enter adds a new line, Alt+Up and Alt+Down show older code.\n#reset resets the script, #cls clears the window, #help shows this text.\nUse Modules, Current, Decompiler, GoTo(), Decompile(), Print(), PrintLine(), UI() and Resolve<T>() to access dnSpy.\n";

		readonly Func<ScriptGlobals> createGlobals;
		readonly OutputTextView output = new OutputTextView();
		readonly List<string> history = new List<string>();
		int historyIndex;
		ScriptGlobals? globals;
		ScriptState<object>? state;

		public TextBox Input { get; }
		public string OutputText => output.AllText;
		public bool IsExecuting { get; private set; }

		public ScriptPanel(Func<ScriptGlobals> createGlobals) {
			this.createGlobals = createGlobals;
			Input = new TextBox {
				AcceptsReturn = true,
				AcceptsTab = true,
				PlaceholderText = "C# code",
				FontFamily = output.FontFamily,
				FontSize = 12,
				MinHeight = 28,
				MaxHeight = 160,
			};
			// Before the text box adds a new line
			Input.AddHandler(KeyDownEvent, Input_KeyDown, RoutingStrategies.Tunnel);
			var toolBar = new StackPanel {
				Orientation = Orientation.Horizontal,
				Children = { Table.CreateButton("Restart", "Reset the script", Reset), Table.CreateButton("ClearWindowContent", "Clear the window", output.Clear) },
			};
			SetDock(toolBar, Dock.Top);
			SetDock(Input, Dock.Bottom);
			Children.Add(toolBar);
			Children.Add(Input);
			Children.Add(output);
			output.Write(TextColor.ReplOutputText, $"C# Interactive\n{Help}");
		}

		void Input_KeyDown(object? sender, KeyEventArgs e) {
			if (e.Key == Key.Enter && e.KeyModifiers is (KeyModifiers.None or KeyModifiers.Control)) {
				var text = Input.Text ?? string.Empty;
				if (string.IsNullOrWhiteSpace(text) || IsExecuting)
					e.Handled = true;
				// Ctrl+Enter always runs it
				else if (e.KeyModifiers == KeyModifiers.Control || text.StartsWith('#') || IsComplete(text)) {
					e.Handled = true;
					Input.Text = string.Empty;
					_ = ExecuteAsync(text);
				}
			}
			else if (e.KeyModifiers == KeyModifiers.Alt && (e.Key == Key.Up || e.Key == Key.Down)) {
				e.Handled = true;
				historyIndex = Math.Clamp(historyIndex + (e.Key == Key.Up ? -1 : 1), 0, history.Count);
				Input.Text = historyIndex < history.Count ? history[historyIndex] : string.Empty;
				Input.CaretIndex = Input.Text.Length;
			}
		}

		static readonly CSharpParseOptions parseOptions = new CSharpParseOptions(LanguageVersion.Latest, kind: Microsoft.CodeAnalysis.SourceCodeKind.Script);
		static bool IsComplete(string text) => SyntaxFactory.IsCompleteSubmission(CSharpSyntaxTree.ParseText(text, parseOptions));

		public void Reset() {
			globals?.Reset();
			globals = null;
			state = null;
			IsExecuting = false;
			output.Write(TextColor.ReplOutputText, "The script was reset\n");
		}

		internal async Task ExecuteAsync(string code) {
			history.Remove(code);
			history.Add(code);
			historyIndex = history.Count;
			output.Write(TextColor.ReplPrompt1, "> ");
			output.Write(TextColor.Text, code.TrimEnd() + "\n");
			switch (code.Trim()) {
			case "#reset":
				Reset();
				return;
			case "#cls":
			case "#clear":
				output.Clear();
				return;
			case "#help":
				output.Write(TextColor.ReplOutputText, Help);
				return;
			}

			IsExecuting = true;
			var currentGlobals = globals ??= CreateGlobals();
			var currentState = state;
			var token = currentGlobals.Token;
			ScriptState<object>? newState = null;
			Exception? error = null;
			try {
				newState = await Task.Run(async () => {
					if (currentState is not null)
						return await currentState.ContinueWithAsync(code, cancellationToken: token);
					// The script must use the assemblies that are already loaded, not other copies of them
					var loader = new InteractiveAssemblyLoader();
					foreach (var assembly in GetAssemblies())
						loader.RegisterDependency(assembly);
					return await CSharpScript.Create<object>(code, CreateOptions(), typeof(IScriptGlobals), loader).RunAsync(currentGlobals, token);
				}, token);
			}
			catch (Exception ex) {
				error = ex;
			}
			// It was reset
			if (globals != currentGlobals)
				return;
			IsExecuting = false;
			switch (error) {
			case null:
				state = newState;
				if (newState!.ReturnValue is object value)
					output.Write(TextColor.ReplOutputText, Format(value) + "\n");
				break;
			case CompilationErrorException compileError:
				foreach (var diagnostic in compileError.Diagnostics.Take(5))
					output.Write(TextColor.Error, CSharpDiagnosticFormatter.Instance.Format(diagnostic) + "\n");
				if (compileError.Diagnostics.Length > 5)
					output.Write(TextColor.Error, $"{compileError.Diagnostics.Length - 5} more error(s)\n");
				break;
			default:
				output.Write(TextColor.Error, CSharpObjectFormatter.Instance.FormatException(error).TrimEnd() + "\n");
				break;
			}
		}

		static string Format(object value) {
			try {
				return CSharpObjectFormatter.Instance.FormatObject(value);
			}
			catch (Exception ex) {
				return $"{value.GetType()}: {ex.Message}";
			}
		}

		ScriptGlobals CreateGlobals() {
			var newGlobals = createGlobals();
			newGlobals.Write = (color, text) => {
				if (globals == newGlobals)
					output.Write(color, text);
			};
			return newGlobals;
		}

		// dnlib and the public contracts
		static IEnumerable<Assembly> GetAssemblies() => new[] {
			typeof(IScriptGlobals).Assembly,
			typeof(IDsDocumentService).Assembly,
			typeof(dnSpy.Contracts.Decompiler.IDecompiler).Assembly,
			typeof(ModuleDef).Assembly,
		};

		static ScriptOptions CreateOptions() {
			var scriptsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "scripts");
			var searchPaths = ImmutableArray.Create(scriptsDir, AppContext.BaseDirectory);
			return ScriptOptions.Default
				.WithReferences(GetAssemblies())
				.AddReferences("System", "System.Core", "System.Runtime", "System.Collections", "System.Collections.Immutable", "System.Linq", "System.Linq.Expressions", "System.Memory", "System.Text.RegularExpressions", "Microsoft.CSharp")
				.WithMetadataResolver(ScriptMetadataResolver.Default.WithBaseDirectory(AppContext.BaseDirectory).WithSearchPaths(searchPaths))
				.WithSourceResolver(ScriptSourceResolver.Default.WithBaseDirectory(AppContext.BaseDirectory).WithSearchPaths(searchPaths))
				.WithImports("System", "System.IO", "System.Collections.Generic", "System.Diagnostics", "System.Linq", "System.Text", "System.Threading.Tasks", "dnlib.DotNet", "dnlib.DotNet.Emit", "dnSpy.Contracts.Text");
		}
	}
}
