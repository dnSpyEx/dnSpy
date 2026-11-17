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
using dnSpy.Contracts.Debugger.DotNet.Code;
using dnSpy.Contracts.Decompiler;
using dnSpy.Contracts.Documents.Tabs;
using dnSpy.Contracts.Documents.Tabs.DocViewer;
using dnSpy.Contracts.Metadata;
using dnSpy.Debugger.DotNet.UI;

namespace dnSpy.Debugger.DotNet.Code {
	// The debug info of the decompiled method in the active tab, the debugger uses the code the user sees
	[Export(typeof(DbgDocumentMethodDebugInfoProvider))]
	sealed class DbgDocumentMethodDebugInfoProviderImpl : DbgDocumentMethodDebugInfoProvider {
		readonly UIDispatcher uiDispatcher;
		readonly Lazy<IDocumentTabService> documentTabService;

		[ImportingConstructor]
		DbgDocumentMethodDebugInfoProviderImpl(UIDispatcher uiDispatcher, Lazy<IDocumentTabService> documentTabService) {
			this.uiDispatcher = uiDispatcher;
			this.documentTabService = documentTabService;
		}

		public override Task<DbgMethodDebugInfo?> TryGetMethodDebugInfoAsync(ModuleTokenId key) {
			var tcs = new TaskCompletionSource<DbgMethodDebugInfo?>();
			uiDispatcher.UI(() => {
				try {
					var tab = documentTabService.Value.GetOrCreateActiveTab();
					var methodDebugService = tab.TryGetDocumentViewer().GetMethodDebugService();
					var decompilerDebugInfo = methodDebugService.TryGetMethodDebugInfo(key);
					tcs.SetResult(decompilerDebugInfo is null ? null : DbgMethodDebugInfoUtils.ToDbgMethodDebugInfo(decompilerDebugInfo));
				}
				catch (Exception ex) {
					tcs.SetException(ex);
				}
			});
			return tcs.Task;
		}
	}
}
