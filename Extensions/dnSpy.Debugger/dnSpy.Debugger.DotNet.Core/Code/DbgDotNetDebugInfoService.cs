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
using System.ComponentModel.Composition;
using System.Threading;
using System.Threading.Tasks;
using dnSpy.Contracts.Debugger;
using dnSpy.Contracts.Debugger.DotNet.Code;
using dnSpy.Contracts.Decompiler;
using dnSpy.Contracts.Metadata;
using dnSpy.Debugger.DotNet.Metadata;

namespace dnSpy.Debugger.DotNet.Code {
	abstract class DbgDotNetDebugInfoService {
		public abstract Task<MethodDebugInfoResult> GetMethodDebugInfoAsync(DbgModule module, uint token);
	}

	// Optional, exported by the WPF GUI: the debug info of the method in the active document tab so the debugger
	// uses the code the user sees. Returns null if the tab doesn't have the method.
	abstract class DbgDocumentMethodDebugInfoProvider {
		public abstract Task<DbgMethodDebugInfo?> TryGetMethodDebugInfoAsync(ModuleTokenId key);
	}

	[Export(typeof(DbgDotNetDebugInfoService))]
	sealed class DbgDotNetDebugInfoServiceImpl : DbgDotNetDebugInfoService {
		readonly DbgModuleIdProviderService dbgModuleIdProviderService;
		readonly Lazy<DbgMethodDebugInfoProvider> dbgMethodDebugInfoProvider;
		readonly Lazy<IDecompilerService> decompilerService;
		readonly Lazy<DbgDocumentMethodDebugInfoProvider>[] documentMethodDebugInfoProviders;

		[ImportingConstructor]
		DbgDotNetDebugInfoServiceImpl(DbgModuleIdProviderService dbgModuleIdProviderService, Lazy<DbgMethodDebugInfoProvider> dbgMethodDebugInfoProvider, Lazy<IDecompilerService> decompilerService, [ImportMany] IEnumerable<Lazy<DbgDocumentMethodDebugInfoProvider>> documentMethodDebugInfoProviders) {
			this.dbgModuleIdProviderService = dbgModuleIdProviderService;
			this.dbgMethodDebugInfoProvider = dbgMethodDebugInfoProvider;
			this.decompilerService = decompilerService;
			this.documentMethodDebugInfoProviders = System.Linq.Enumerable.ToArray(documentMethodDebugInfoProviders);
		}

		public override async Task<MethodDebugInfoResult> GetMethodDebugInfoAsync(DbgModule module, uint token) {
			if (module is null)
				throw new ArgumentNullException(nameof(module));
			var moduleId = dbgModuleIdProviderService.GetModuleId(module);
			if (moduleId is null)
				return default;

			var key = new ModuleTokenId(moduleId.Value, token);
			foreach (var provider in documentMethodDebugInfoProviders) {
				var documentDebugInfo = await provider.Value.TryGetMethodDebugInfoAsync(key).ConfigureAwait(false);
				if (documentDebugInfo is not null)
					return new MethodDebugInfoResult(1, documentDebugInfo, null);
			}

			// Decompile the method with the current decompiler
			var result = dbgMethodDebugInfoProvider.Value.GetMethodDebugInfo(decompilerService.Value.Decompiler, module, token, CancellationToken.None);
			return new MethodDebugInfoResult(result.MethodVersion, result.DebugInfo, result.StateMachineDebugInfo);
		}
	}
}
