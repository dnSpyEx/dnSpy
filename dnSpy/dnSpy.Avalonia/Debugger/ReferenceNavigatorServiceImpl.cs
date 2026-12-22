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

using System.ComponentModel.Composition;
using Avalonia.Threading;
using dnSpy.Contracts.Debugger.DotNet.Code;
using dnSpy.Contracts.Debugger.References;
using dnSpy.Contracts.Documents;

namespace dnSpy.Avalonia.Debugger {
	// Used by the debugger to show code
	[Export(typeof(ReferenceNavigatorService))]
	sealed class ReferenceNavigatorServiceImpl : ReferenceNavigatorService {
		readonly DebuggerWindowContext windowContext;

		[ImportingConstructor]
		ReferenceNavigatorServiceImpl(DebuggerWindowContext windowContext) => this.windowContext = windowContext;

		public override void GoTo(object reference, object[]? options) {
			bool newTab = false;
			foreach (var option in options ?? System.Array.Empty<object>())
				newTab |= option is string s && s == PredefinedReferenceNavigatorOptions.NewTab;
			Dispatcher.UIThread.Post(() => {
				if (reference is IDbgDotNetCodeLocation location)
					windowContext.Window?.GoToCodeLocation(location, newTab);
				else if (reference is DbgLoadModuleReference moduleRef)
					windowContext.Window?.OpenDebuggedModule(moduleRef.Module, moduleRef.UseMemory, newTab);
			});
		}
	}
}
