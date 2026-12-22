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
using System.Linq;
using System.Threading;
using Avalonia.Threading;
using dnlib.DotNet;
using dnSpy.Contracts.Decompiler;
using dnSpy.Contracts.Documents;
using dnSpy.Contracts.Scripting;
using dnSpy.Contracts.Text;
using dnSpy.Documents.Tabs.DocViewer;

namespace dnSpy.Avalonia.Scripting {
	// Scripts call it on any thread
	sealed class ScriptGlobals : IScriptGlobals {
		readonly DnSpyHost host;
		readonly MainWindow window;
		readonly CancellationTokenSource cancellation = new CancellationTokenSource();

		public Action<TextColor, string>? Write { get; set; }
		public event EventHandler? ScriptResetting;
		public CancellationToken Token { get; }

		public ScriptGlobals(DnSpyHost host, MainWindow window) {
			this.host = host;
			this.window = window;
			Token = cancellation.Token;
		}

		public void Reset() {
			cancellation.Cancel();
			try {
				ScriptResetting?.Invoke(this, EventArgs.Empty);
			}
			catch {
				// Ignore buggy script exceptions
			}
		}

		public IDsDocumentService DocumentService => host.DocumentService;
		public IEnumerable<ModuleDef> Modules => host.DocumentService.GetDocuments().SelectMany(a => a.GetAllChildrenAndSelf()).Select(a => a.ModuleDef).OfType<ModuleDef>().Distinct();
		public object? Current => UI(() => window.CurrentNode?.Reference);
		public IDecompiler Decompiler => host.DecompilerService.Decompiler;
		public void Print(object? value, TextColor color) => PrintText(value?.ToString() ?? string.Empty, color);
		public void PrintLine(object? value, TextColor color) => PrintText(value + "\n", color);
		void PrintText(string text, TextColor color) => Dispatcher.UIThread.Post(() => Write?.Invoke(color, text));
		public bool GoTo(object reference, bool newTab) => UI(() => window.ShowReference(reference, newTab));

		public string Decompile(IMemberDef member) {
			var output = new StringBuilderDecompilerOutput();
			var context = new DecompilationContext { CancellationToken = Token, GetDisableAssemblyLoad = () => host.DocumentService.DisableAssemblyLoad() };
			switch (member) {
			case TypeDef type: Decompiler.Decompile(type, output, context); break;
			case MethodDef method: Decompiler.Decompile(method, output, context); break;
			case FieldDef field: Decompiler.Decompile(field, output, context); break;
			case PropertyDef property: Decompiler.Decompile(property, output, context); break;
			case EventDef @event: Decompiler.Decompile(@event, output, context); break;
			default: throw new ArgumentException("It's not a definition", nameof(member));
			}
			return output.ToString();
		}

		public void UI(Action action) {
			if (Dispatcher.UIThread.CheckAccess())
				action();
			else
				Dispatcher.UIThread.Invoke(action);
		}

		public T UI<T>(Func<T> func) => Dispatcher.UIThread.CheckAccess() ? func() : Dispatcher.UIThread.Invoke(func);
		public T Resolve<T>() where T : class => host.GetExportedValue<T>();
	}
}
