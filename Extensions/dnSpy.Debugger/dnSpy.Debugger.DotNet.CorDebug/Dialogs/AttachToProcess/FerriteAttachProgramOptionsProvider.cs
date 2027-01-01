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
using dndbg.Engine;
using dnSpy.Contracts.Debugger.Attach;
using dnSpy.Debugger.DotNet.CorDebug.Ferrite;
using dnSpy.Debugger.DotNet.CorDebug.Utilities;

namespace dnSpy.Debugger.DotNet.CorDebug.Dialogs.AttachToProcess {
	/// <summary>
	/// Lists running Ferrite engine processes (eg. RustDedicated.exe). They're normal CoreCLR
	/// processes, so attaching uses the .NET engine. It's only used by the Attach to Process (Unity/Ferrite)
	/// dialog; the normal dialog already shows them via the .NET provider.
	/// </summary>
	[ExportAttachProgramOptionsProviderFactory(PredefinedAttachProgramOptionsProviderNames.Ferrite)]
	sealed class FerriteAttachProgramOptionsProviderFactory : AttachProgramOptionsProviderFactory {
		public override AttachProgramOptionsProvider? Create(bool allFactories) => allFactories ? null : new FerriteAttachProgramOptionsProvider();
	}

	sealed class FerriteAttachProgramOptionsProvider : AttachProgramOptionsProvider {
		public override IEnumerable<AttachProgramOptions> Create(AttachProgramOptionsProviderContext context) {
			int bitness = IntPtr.Size * 8;
			var dbgShimFilename = DotNetHelpers.GetDebugShimFilename(bitness);
			foreach (var process in DebuggableProcesses.GetProcesses(context.ProcessIds, context.IsValidProcess, context.CancellationToken)) {
				var install = FerriteInstall.TryCreate(process);
				if (install is null || install.IsNativeAot)
					continue;
				foreach (var ccInfo in CoreCLRHelper.GetCoreCLRInfos(process.Id, null, dbgShimFilename)) {
					context.CancellationToken.ThrowIfCancellationRequested();
					var version = FerriteInstall.GetRuntimeVersion(ccInfo.CoreCLRTypeInfo.CoreCLRFilename) ?? ccInfo.CoreCLRTypeInfo.Version;
					var runtimeName = $"Ferrite {install.KindName} (CoreCLR {version})";
					yield return new DotNetAttachProgramOptions(process.Id, ccInfo.CoreCLRTypeInfo.Version, ccInfo.CoreCLRTypeInfo.CoreCLRFilename, runtimeName);
				}
			}
		}
	}
}
