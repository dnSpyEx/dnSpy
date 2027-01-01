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
using dnSpy.Contracts.Debugger;
using dnSpy.Contracts.Menus;
using dnSpy.Debugger.DotNet.CorDebug.Impl;
using dnSpy.Debugger.DotNet.CorDebug.Impl.Evaluation;

namespace dnSpy.Debugger.DotNet.CorDebug.Dialogs {
	/// <summary>
	/// Returns from the current method without running the rest of it (sets the next statement to its
	/// last <c>ret</c>). Used to skip a call that would end the process, eg. Environment.FailFast().
	/// </summary>
	[ExportMenuItem(OwnerGuid = MenuConstants.APP_MENU_DEBUG_GUID, Header = "S_kip Rest of Method (Return)", Group = MenuConstants.GROUP_APP_MENU_DEBUG_STEP, Order = 1000)]
	sealed class SkipRestOfMethodCommand : MenuItemBase {
		readonly Lazy<DbgManager> dbgManager;

		[ImportingConstructor]
		SkipRestOfMethodCommand(Lazy<DbgManager> dbgManager) => this.dbgManager = dbgManager;

		DbgThread? GetThread(out DbgEngineImpl? engine) {
			engine = null;
			if (!dbgManager.Value.IsDebugging || dbgManager.Value.IsRunning != false)
				return null;
			var thread = dbgManager.Value.CurrentThread.Current;
			if (thread is null)
				return null;
			engine = (thread.Runtime.InternalRuntime as DbgCorDebugInternalRuntimeImpl)?.Engine;
			return engine is null ? null : thread;
		}

		public override bool IsVisible(IMenuItemContext context) => dbgManager.Value.IsDebugging;

		public override bool IsEnabled(IMenuItemContext context) {
			var thread = GetThread(out var engine);
			return thread is not null && engine is not null && engine.CanSkipRestOfMethod(thread);
		}

		public override void Execute(IMenuItemContext context) {
			var thread = GetThread(out var engine);
			if (thread is not null && engine is not null)
				engine.SkipRestOfMethod(thread);
		}
	}
}
