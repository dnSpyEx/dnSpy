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
using System.Linq;
using dnSpy.Contracts.Debugger;
using dnSpy.Contracts.Debugger.Attach;
using dnSpy.Contracts.Debugger.Breakpoints.Code;
using dnSpy.Contracts.Debugger.Breakpoints.Modules;
using dnSpy.Contracts.Debugger.CallStack;
using dnSpy.Contracts.Debugger.Disassembly;
using dnSpy.Contracts.Debugger.DotNet.Code;
using dnSpy.Contracts.Debugger.DotNet.Metadata;
using dnSpy.Contracts.Debugger.Evaluation;
using dnSpy.Contracts.Debugger.Exceptions;
using dnSpy.Contracts.Debugger.StartDebugging;
using dnSpy.Contracts.Disassembly.Viewer;
using dnSpy.Contracts.Metadata;
using dnSpy.Debugger.Breakpoints.Code;
using dnSpy.Debugger.Exceptions;

namespace dnSpy.Avalonia.Debugger {
	// Gives the MEF parts in this folder access to the main window. It's null until the window has been created.
	[Export(typeof(DebuggerWindowContext))]
	sealed class DebuggerWindowContext {
		public MainWindow? Window { get; set; }
	}

	// The debugger services used by the UI. They're created when they're needed since most of them aren't needed
	// until something is debugged.
	[Export(typeof(DebuggerServices))]
	sealed class DebuggerServices {
		readonly Lazy<DbgManager> dbgManager;
		readonly Lazy<DbgCodeBreakpointsService> breakpoints;
		readonly Lazy<DbgCodeBreakpointHitCountService> hitCounts;
		readonly Lazy<DbgBreakpointLocationFormatterService> locationFormatters;
		readonly Lazy<DbgCallStackService> callStack;
		readonly Lazy<DbgLanguageService> languages;
		readonly Lazy<DbgMetadataService> metadata;
		readonly Lazy<DbgDotNetCodeLocationFactory> codeLocationFactory;
		readonly Lazy<DbgExceptionSettingsService> exceptionSettings;
		readonly Lazy<DbgExceptionFormatterService> exceptionFormatter;
		readonly Lazy<AttachableProcessesService> attachableProcesses;
		readonly Lazy<DbgObjectIdService> objectIds;
		readonly Lazy<DbgModuleBreakpointsService> moduleBreakpoints;
		readonly Lazy<DbgNativeCodeProvider> nativeCode;
		readonly Lazy<DisassemblyContentSettings> disassemblySettings;
		readonly Lazy<DisassemblyContentProviderFactory> disassemblyFactory;

		public DebuggerWindowContext WindowContext { get; }
		public DebuggerSettings Settings { get; }
		public CodeBreakpointsPersistence BreakpointsPersistence { get; }
		public IModuleIdProvider ModuleIdProvider { get; }
		public Lazy<GenericDebugEngineGuidProvider, IGenericDebugEngineGuidProviderMetadata>[] EngineGuidProviders { get; }

		public DbgManager DbgManager => dbgManager.Value;
		public DbgCodeBreakpointsService Breakpoints => breakpoints.Value;
		public DbgCodeBreakpointHitCountService HitCounts => hitCounts.Value;
		public DbgBreakpointLocationFormatterService LocationFormatters => locationFormatters.Value;
		public DbgCallStackService CallStack => callStack.Value;
		public DbgLanguageService Languages => languages.Value;
		public DbgMetadataService Metadata => metadata.Value;
		public DbgDotNetCodeLocationFactory CodeLocationFactory => codeLocationFactory.Value;
		public DbgExceptionSettingsService ExceptionSettings => exceptionSettings.Value;
		public DbgExceptionFormatterService ExceptionFormatter => exceptionFormatter.Value;
		public AttachableProcessesService AttachableProcesses => attachableProcesses.Value;
		public DbgObjectIdService ObjectIds => objectIds.Value;
		public DbgModuleBreakpointsService ModuleBreakpoints => moduleBreakpoints.Value;
		public DbgNativeCodeProvider NativeCode => nativeCode.Value;
		public DisassemblyContentSettings DisassemblySettings => disassemblySettings.Value;
		public DisassemblyContentProviderFactory DisassemblyFactory => disassemblyFactory.Value;

		[ImportingConstructor]
		DebuggerServices(DebuggerWindowContext windowContext, DebuggerSettings settings, CodeBreakpointsPersistence breakpointsPersistence, IModuleIdProvider moduleIdProvider, Lazy<DbgManager> dbgManager, Lazy<DbgCodeBreakpointsService> breakpoints, Lazy<DbgCodeBreakpointHitCountService> hitCounts, Lazy<DbgBreakpointLocationFormatterService> locationFormatters, Lazy<DbgCallStackService> callStack, Lazy<DbgLanguageService> languages, Lazy<DbgMetadataService> metadata, Lazy<DbgDotNetCodeLocationFactory> codeLocationFactory, Lazy<DbgExceptionSettingsService> exceptionSettings, Lazy<DbgExceptionFormatterService> exceptionFormatter, Lazy<AttachableProcessesService> attachableProcesses, Lazy<DbgObjectIdService> objectIds, Lazy<DbgModuleBreakpointsService> moduleBreakpoints, Lazy<DbgNativeCodeProvider> nativeCode, Lazy<DisassemblyContentSettings> disassemblySettings, Lazy<DisassemblyContentProviderFactory> disassemblyFactory, [ImportMany] IEnumerable<Lazy<GenericDebugEngineGuidProvider, IGenericDebugEngineGuidProviderMetadata>> engineGuidProviders) {
			WindowContext = windowContext;
			Settings = settings;
			BreakpointsPersistence = breakpointsPersistence;
			ModuleIdProvider = moduleIdProvider;
			this.dbgManager = dbgManager;
			this.breakpoints = breakpoints;
			this.hitCounts = hitCounts;
			this.locationFormatters = locationFormatters;
			this.callStack = callStack;
			this.languages = languages;
			this.metadata = metadata;
			this.codeLocationFactory = codeLocationFactory;
			this.exceptionSettings = exceptionSettings;
			this.exceptionFormatter = exceptionFormatter;
			this.attachableProcesses = attachableProcesses;
			this.objectIds = objectIds;
			this.moduleBreakpoints = moduleBreakpoints;
			this.nativeCode = nativeCode;
			this.disassemblySettings = disassemblySettings;
			this.disassemblyFactory = disassemblyFactory;
			EngineGuidProviders = engineGuidProviders.OrderBy(a => a.Metadata.Order).ToArray();
		}
	}
}
