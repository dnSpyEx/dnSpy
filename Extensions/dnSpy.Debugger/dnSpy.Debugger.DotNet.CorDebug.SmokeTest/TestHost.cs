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
using dnSpy.Composition;
using Microsoft.VisualStudio.Composition;

namespace dnSpy.Debugger.DotNet.CorDebug.SmokeTest {
	// The headless MEF host. There can only be one in a process.
	static class TestHost {
		public static ExportProvider ExportProvider => exportProvider.Value;
		static readonly Lazy<ExportProvider> exportProvider = new Lazy<ExportProvider>(Create);

		static ExportProvider Create() {
			var options = new MefHostOptions {
				LoadExtensions = false,
				UseCache = false,
				ReadSettings = false,
			};
			options.Assemblies.Add(typeof(dnSpy.Contracts.Documents.IDsDocumentService).Assembly);
			options.Assemblies.Add(typeof(dnSpy.Decompiler.ILSpy.Core.Properties.dnSpy_Decompiler_ILSpy_Core_Resources).Assembly);
			options.Assemblies.Add(typeof(dnSpy.Debugger.Properties.dnSpy_Debugger_Resources).Assembly);
			options.Assemblies.Add(typeof(dnSpy.Debugger.DotNet.Properties.dnSpy_Debugger_DotNet_Resources).Assembly);
			options.Assemblies.Add(typeof(dndbg.Engine.DnDebugger).Assembly);
			options.Assemblies.Add(typeof(dnSpy.Debugger.DotNet.Mono.Properties.dnSpy_Debugger_DotNet_Mono_Resources).Assembly);
			options.Assemblies.Add(typeof(dnSpy.Roslyn.Properties.dnSpy_Roslyn_Resources).Assembly);
			return new MefHost(options).CreateExportProvider();
		}
	}
}
