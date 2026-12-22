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
using System.Linq;
using dnSpy.Contracts.Debugger.Breakpoints.Code;
using dnSpy.Contracts.Settings;
using dnSpy.Debugger.Breakpoints.Code;
using dnSpy.Debugger.Impl;

namespace dnSpy.Avalonia.Debugger {
	// Loads the breakpoints from the settings file, and saves them when the app exits (see DnSpyHost.SaveSettings())
	[Export(typeof(IDbgCodeBreakpointsServiceListener))]
	[Export(typeof(CodeBreakpointsPersistence))]
	sealed class CodeBreakpointsPersistence : IDbgCodeBreakpointsServiceListener {
		readonly DbgDispatcherProvider dispatcherProvider;
		readonly ISettingsService settingsService;
		readonly ISettingsServiceFactory settingsServiceFactory;
		readonly DbgCodeLocationSerializerService codeLocationSerializerService;
		DbgCodeBreakpointsService? breakpointsService;

		[ImportingConstructor]
		CodeBreakpointsPersistence(DbgDispatcherProvider dispatcherProvider, ISettingsService settingsService, ISettingsServiceFactory settingsServiceFactory, DbgCodeLocationSerializerService codeLocationSerializerService) {
			this.dispatcherProvider = dispatcherProvider;
			this.settingsService = settingsService;
			this.settingsServiceFactory = settingsServiceFactory;
			this.codeLocationSerializerService = codeLocationSerializerService;
		}

		void IDbgCodeBreakpointsServiceListener.Initialize(DbgCodeBreakpointsService dbgCodeBreakpointsService) {
			dispatcherProvider.Dbg(() => {
				dbgCodeBreakpointsService.Add(Load());
				// If it's null, they haven't been loaded so they can't be saved
				breakpointsService = dbgCodeBreakpointsService;
			});
		}

		// Reads the saved breakpoints, they aren't added
		internal DbgCodeBreakpointInfo[] Load() => new BreakpointsSerializer(settingsService, codeLocationSerializerService).Load();

		// Throws if the file can't be written
		public void Export(string filename, DbgCodeBreakpoint[] breakpoints) {
			var exportSettings = settingsServiceFactory.Create();
			new BreakpointsSerializer(exportSettings, codeLocationSerializerService).Save(breakpoints);
			exportSettings.Save(filename);
		}

		// Throws if the file can't be read
		public DbgCodeBreakpointInfo[] ReadExportedFile(string filename) {
			var importSettings = settingsServiceFactory.Create();
			importSettings.Open(filename);
			return new BreakpointsSerializer(importSettings, codeLocationSerializerService).Load();
		}

		public void Save() {
			if (breakpointsService is null)
				return;
			// Temporary and hidden breakpoints are created by code, not by the user. The options aren't serialized.
			new BreakpointsSerializer(settingsService, codeLocationSerializerService).Save(breakpointsService.Breakpoints.Where(a => a.Options == 0).ToArray());
		}
	}
}
