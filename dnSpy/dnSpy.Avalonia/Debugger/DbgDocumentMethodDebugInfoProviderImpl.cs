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
using System.ComponentModel.Composition;
using System.Threading.Tasks;
using Avalonia.Threading;
using dnSpy.Contracts.Debugger.DotNet.Code;
using dnSpy.Contracts.Metadata;
using dnSpy.Debugger.DotNet.Code;

namespace dnSpy.Avalonia.Debugger {
	// The debug info of the decompiled method in the active tab, the debugger steps in the code the user sees
	[Export(typeof(DbgDocumentMethodDebugInfoProvider))]
	sealed class DbgDocumentMethodDebugInfoProviderImpl : DbgDocumentMethodDebugInfoProvider {
		readonly DebuggerWindowContext windowContext;

		[ImportingConstructor]
		DbgDocumentMethodDebugInfoProviderImpl(DebuggerWindowContext windowContext) => this.windowContext = windowContext;

		public override Task<DbgMethodDebugInfo?> TryGetMethodDebugInfoAsync(ModuleTokenId key) {
			var tcs = new TaskCompletionSource<DbgMethodDebugInfo?>();
			Dispatcher.UIThread.Post(() => {
				try {
					var debugInfo = windowContext.Window?.GetMethodDebugService(windowContext.Window.CodeViewer)?.TryGetMethodDebugInfo(key);
					tcs.SetResult(debugInfo is null ? null : DbgMethodDebugInfoUtils.ToDbgMethodDebugInfo(debugInfo));
				}
				catch (Exception ex) {
					tcs.SetException(ex);
				}
			});
			return tcs.Task;
		}
	}
}
