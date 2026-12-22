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
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using dnlib.DotNet;
using dnlib.DotNet.MD;
using dnSpy.Contracts.Debugger;
using dnSpy.Contracts.Debugger.DotNet.Metadata;
using dnSpy.Contracts.Documents;
using dnSpy.Contracts.Documents.Tabs.DocViewer;
using dnSpy.Debugger.DotNet.Metadata;

namespace dnSpy.Avalonia.Debugger {
	// Loads modules from the debugged process' memory and dynamic (Reflection.Emit) modules. The documents are added to
	// the document service so they're shown in the tree view. The WPF version is in dnSpy.Debugger.DotNet.
	[Export(typeof(DbgInMemoryModuleService))]
	[Export(typeof(IDbgManagerStartListener))]
	sealed class DbgInMemoryModuleServiceImpl : DbgInMemoryModuleService, IDbgManagerStartListener {
		const bool UseDebugSymbols = true;

		readonly object lockObj = new object();
		readonly DebuggerWindowContext windowContext;
		readonly Lazy<IMethodAnnotations> methodAnnotations;
		readonly DsDocumentProvider documentProvider;
		readonly DbgAssemblyInfoProviderService assemblyInfoProviderService;
		readonly DbgDynamicModuleProviderService dynamicModuleProviderService;
		readonly Lazy<DbgModuleMemoryRefreshedNotifier2> moduleMemoryRefreshedNotifier;

		sealed class RuntimeInfo {
			public DbgAssemblyInfoProvider AssemblyInfoProvider { get; }
			public DbgDynamicModuleProvider? DynamicModuleProvider { get; }
			// Dynamic modules' classes that were loaded since the last time the process was paused
			public Dictionary<DbgModule, HashSet<uint>> LoadedClasses { get; } = new Dictionary<DbgModule, HashSet<uint>>();

			public RuntimeInfo(DbgAssemblyInfoProvider assemblyInfoProvider, DbgDynamicModuleProvider? dynamicModuleProvider) {
				AssemblyInfoProvider = assemblyInfoProvider;
				DynamicModuleProvider = dynamicModuleProvider;
				if (dynamicModuleProvider is not null)
					dynamicModuleProvider.ClassLoaded += DynamicModuleProvider_ClassLoaded;
			}

			void DynamicModuleProvider_ClassLoaded(object? sender, ClassLoadedEventArgs e) {
				lock (LoadedClasses) {
					if (!LoadedClasses.TryGetValue(e.Module, out var tokens))
						LoadedClasses.Add(e.Module, tokens = new HashSet<uint>());
					tokens.Add(e.LoadedClassToken);
				}
			}
		}

		[ImportingConstructor]
		DbgInMemoryModuleServiceImpl(DebuggerWindowContext windowContext, Lazy<IMethodAnnotations> methodAnnotations, DsDocumentProvider documentProvider, DbgAssemblyInfoProviderService assemblyInfoProviderService, DbgDynamicModuleProviderService dynamicModuleProviderService, Lazy<DbgModuleMemoryRefreshedNotifier2> moduleMemoryRefreshedNotifier) {
			this.windowContext = windowContext;
			this.methodAnnotations = methodAnnotations;
			this.documentProvider = documentProvider;
			this.assemblyInfoProviderService = assemblyInfoProviderService;
			this.dynamicModuleProviderService = dynamicModuleProviderService;
			this.moduleMemoryRefreshedNotifier = moduleMemoryRefreshedNotifier;
		}

		void IDbgManagerStartListener.OnStart(DbgManager dbgManager) => dbgManager.ProcessesChanged += DbgManager_ProcessesChanged;

		void DbgManager_ProcessesChanged(object? sender, DbgCollectionChangedEventArgs<DbgProcess> e) {
			foreach (var process in e.Objects) {
				if (e.Added) {
					process.RuntimesChanged += DbgProcess_RuntimesChanged;
					process.IsRunningChanged += DbgProcess_IsRunningChanged;
				}
				else {
					process.RuntimesChanged -= DbgProcess_RuntimesChanged;
					process.IsRunningChanged -= DbgProcess_IsRunningChanged;
				}
			}
		}

		void DbgProcess_RuntimesChanged(object? sender, DbgCollectionChangedEventArgs<DbgRuntime> e) {
			foreach (var runtime in e.Objects) {
				if (e.Added) {
					var assemblyInfoProvider = assemblyInfoProviderService.Create(runtime);
					if (assemblyInfoProvider is null)
						continue;
					var dynamicModuleProvider = dynamicModuleProviderService.Create(runtime);
					runtime.GetOrCreateData(() => new RuntimeInfo(assemblyInfoProvider, dynamicModuleProvider));
					runtime.ModulesChanged += DbgRuntime_ModulesChanged;
				}
				else
					runtime.ModulesChanged -= DbgRuntime_ModulesChanged;
			}
		}

		static bool TryGetRuntimeInfo(DbgRuntime runtime, [NotNullWhen(true)] out RuntimeInfo? info) => runtime.TryGetData(out info);

		void DbgProcess_IsRunningChanged(object? sender, EventArgs e) {
			var process = (DbgProcess)sender!;
			if (process.State != DbgProcessState.Paused)
				return;
			foreach (var runtime in process.Runtimes) {
				if (TryGetRuntimeInfo(runtime, out var info) && info.DynamicModuleProvider is not null)
					info.DynamicModuleProvider.BeginInvoke(() => LoadNewClasses(runtime, info, info.DynamicModuleProvider));
			}
		}

		// Engine thread. Updates the opened dynamic modules when new types were created
		void LoadNewClasses(DbgRuntime runtime, RuntimeInfo info, DbgDynamicModuleProvider provider) {
			if (runtime.IsClosed || runtime.Process.State != DbgProcessState.Paused)
				return;
			KeyValuePair<DbgModule, HashSet<uint>>[] loadedClasses;
			lock (info.LoadedClasses) {
				loadedClasses = info.LoadedClasses.ToArray();
				info.LoadedClasses.Clear();
			}
			var changed = new List<DynamicModuleDefDocument>();
			foreach (var document in documentProvider.Documents.OfType<DynamicModuleDefDocument>().GroupBy(a => a.DbgModule).Select(a => a.First()).ToArray()) {
				var module = document.DbgModule;
				if (module.Runtime != runtime || !module.IsDynamic || module.IsClosed)
					continue;
				var loaded = loadedClasses.FirstOrDefault(a => a.Key == module).Value;
				var modified = new HashSet<uint>(provider.GetModifiedTypes(module));
				provider.InitializeNonLoadedClasses(module, modified.Where(a => loaded?.Contains(a) != true).OrderBy(a => a).ToArray());
				if (modified.Count != 0 || loaded is not null)
					changed.Add(document);
			}
			if (changed.Count == 0)
				return;
			LoadEverything(provider, changed);
			Dispatcher.UIThread.Post(() => windowContext.Window?.RefreshModules(changed.Select(a => a.ModuleDef!).ToArray()));
		}

		// Engine thread
		static void LoadEverything(DbgDynamicModuleProvider provider, IList<DynamicModuleDefDocument> documents) {
			var modules = documents.Select(a => a.DbgModule).ToArray();
			provider.LoadEverything(modules, started: true);
			try {
				foreach (var document in documents) {
					if (document.DbgModule.IsClosed)
						continue;
					var module = document.ModuleDef!;
					module.LoadEverything(null);
					ResetTypeDefFindCache(module);
				}
			}
			finally {
				provider.LoadEverything(modules, started: false);
			}
		}

		// There could be new types
		static void ResetTypeDefFindCache(ModuleDef module) {
			if (module.EnableTypeDefFindCache) {
				module.EnableTypeDefFindCache = false;
				module.EnableTypeDefFindCache = true;
			}
		}

		// Reads all metadata of dynamic modules. It must be read on the engine thread while the process is paused.
		static void LoadEverythingAndWait(DbgRuntime runtime, DbgDynamicModuleProvider provider, IList<DynamicModuleDefDocument> documents) {
			var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
			provider.BeginInvoke(() => {
				try {
					LoadEverything(provider, documents);
					tcs.SetResult(true);
				}
				catch (Exception ex) {
					tcs.SetException(ex);
				}
			});
			// The engine thread's dispatcher doesn't call us if the process was terminated
			while (!((IAsyncResult)tcs.Task).AsyncWaitHandle.WaitOne(100)) {
				if (runtime.IsClosed)
					return;
			}
			tcs.Task.GetAwaiter().GetResult();
		}

		// Adds new netmodules to an assembly that's already been opened
		void DbgRuntime_ModulesChanged(object? sender, DbgCollectionChangedEventArgs<DbgModule> e) {
			if (!e.Added || !TryGetRuntimeInfo((DbgRuntime)sender!, out var info))
				return;
			foreach (var module in e.Objects) {
				var manifestModule = info.AssemblyInfoProvider.GetManifestModule(module);
				if (manifestModule is not null && manifestModule != module)
					Dispatcher.UIThread.Post(() => AddNetModule(info, manifestModule, module));
			}
		}

		void AddNetModule(RuntimeInfo info, DbgModule manifestModule, DbgModule module) {
			if (module.IsClosed || manifestModule.IsClosed)
				return;
			if (info.DynamicModuleProvider is not null && documentProvider.Find(DynamicModuleDefDocument.CreateKey(manifestModule)) is IDsDocument dynamicAsm) {
				var key = DynamicModuleDefDocument.CreateKey(module);
				if (module.Process.State == DbgProcessState.Paused && !dynamicAsm.Children.Any(a => key.Equals(a.Key))) {
					var md = info.DynamicModuleProvider.GetDynamicMetadata(module, out var moduleId);
					if (md is not null) {
						UpdateResolver(md);
						var document = new DynamicModuleDefDocument(moduleId, module, md, UseDebugSymbols);
						dynamicAsm.Children.Add(document);
						LoadEverythingAndWait(module.Runtime, info.DynamicModuleProvider, new[] { document });
						windowContext.Window?.RefreshModules(new[] { md });
					}
				}
			}
			if (manifestModule.HasAddress && module.HasAddress && documentProvider.Find(MemoryModuleDefDocument.CreateKey(manifestModule.Process, manifestModule.Address)) is IDsDocument memoryAsm) {
				var key = MemoryModuleDefDocument.CreateKey(module.Process, module.Address);
				if (!memoryAsm.Children.Any(a => key.Equals(a.Key))) {
					MemoryModuleDefDocument document;
					try {
						document = MemoryModuleDefDocument.Create(this, module, UseDebugSymbols);
					}
					catch (Exception) {
						// The headers are probably corrupt
						return;
					}
					UpdateResolver(document.ModuleDef!);
					memoryAsm.Children.Add(document);
					document.ModuleDef!.Assembly?.Modules.Remove(document.ModuleDef);
					memoryAsm.ModuleDef?.Assembly?.Modules.Add(document.ModuleDef);
					windowContext.Window?.RefreshModules(new[] { document.ModuleDef });
				}
			}
		}

		void UpdateResolver(ModuleDef module) => module.Context = DsDotNetDocumentBase.CreateModuleContext(documentProvider.AssemblyResolver);

		public override ModuleDef? LoadModule(DbgModule module) => module.IsDynamic ? LoadDynamicModule(module) : LoadMemoryModule(module);

		ModuleDef? LoadDynamicModule(DbgModule module) {
			var md = FindDynamicModule(module);
			if (md is not null)
				return md;
			if (!TryGetRuntimeInfo(module.Runtime, out var info) || info.DynamicModuleProvider is null)
				return null;
			if (module.Process.State != DbgProcessState.Paused)
				return null;

			lock (lockObj) {
				md = FindDynamicModule(module);
				if (md is not null)
					return md;

				var modules = info.AssemblyInfoProvider.GetAssemblyModules(module);
				if (modules.Length == 0 || documentProvider.Find(DynamicModuleDefDocument.CreateKey(modules[0])) is not null || FindDynamicModule(modules[0]) is not null)
					return null;

				var documents = new List<DynamicModuleDefDocument>(modules.Length);
				DynamicModuleDefDocument? result = null;
				foreach (var m in modules) {
					var dynMd = info.DynamicModuleProvider.GetDynamicMetadata(m, out var moduleId);
					if (dynMd is null)
						continue;
					UpdateResolver(dynMd);
					var document = new DynamicModuleDefDocument(moduleId, m, dynMd, UseDebugSymbols);
					if (m == module)
						result = document;
					documents.Add(document);
				}
				if (documents.Count == 0)
					return null;

				LoadEverythingAndWait(module.Runtime, info.DynamicModuleProvider, documents);
				documentProvider.GetOrAdd(DynamicModuleDefDocument.CreateAssembly(documents));
				return result?.ModuleDef;
			}
		}

		ModuleDef? LoadMemoryModule(DbgModule module) {
			if (!TryGetRuntimeInfo(module.Runtime, out var info) || !module.HasAddress)
				return null;
			var md = FindMemoryModule(module);
			if (md is not null)
				return md;

			MemoryModuleDefDocument? result = null;
			lock (lockObj) {
				md = FindMemoryModule(module);
				if (md is not null)
					return md;

				var modules = info.AssemblyInfoProvider.GetAssemblyModules(module);
				if (modules.Length == 0 || documentProvider.Find(MemoryModuleDefDocument.CreateKey(modules[0].Process, modules[0].Address)) is not null || FindMemoryModule(modules[0]) is not null)
					return null;

				var documents = new List<MemoryModuleDefDocument>(modules.Length);
				foreach (var m in modules) {
					MemoryModuleDefDocument document;
					try {
						document = MemoryModuleDefDocument.Create(this, m, UseDebugSymbols);
						UpdateResolver(document.ModuleDef!);
					}
					catch (Exception) {
						// The PE headers and/or .NET headers are probably corrupt, use the runtime's metadata APIs
						return LoadDynamicModule(module);
					}
					if (m == module)
						result = document;
					documents.Add(document);
				}
				if (result is null)
					return null;

				var asmDocument = MemoryModuleDefDocument.CreateAssembly(documents);
				var asm = documents[0].AssemblyDef;
				if (asm is null && documents.Count > 1) {
					asm = documents[0].ModuleDef!.UpdateRowId(new AssemblyDefUser("???"));
					asm.Modules.Add(documents[0].ModuleDef);
				}
				if (asm is not null) {
					asm.Modules.Clear();
					foreach (var document in documents) {
						// It could be a netmodule that has an assembly row
						document.ModuleDef!.Assembly?.Modules.Remove(document.ModuleDef);
						asm.Modules.Add(document.ModuleDef);
					}
				}
				documentProvider.GetOrAdd(asmDocument);
			}

			// The debugger could be using the file on disk, tell it to read the memory
			RaiseModulesRefreshed(result.Process, result.Address);
			return result.ModuleDef;
		}

		void RaiseModulesRefreshed(DbgProcess process, ulong address) {
			var modules = process.Runtimes.SelectMany(a => a.Modules).Where(a => a.HasAddress && a.Address == address).ToArray();
			if (modules.Length > 0)
				moduleMemoryRefreshedNotifier.Value.RaiseModulesRefreshed(modules);
		}

		// It could be a dynamic module if LoadMemoryModule() failed and called LoadDynamicModule()
		public override ModuleDef? FindModule(DbgModule module) => (module.IsDynamic ? null : FindMemoryModule(module)) ?? FindDynamicModule(module);

		ModuleDef? FindDynamicModule(DbgModule module) =>
			documentProvider.Documents.OfType<DynamicModuleDefDocument>().FirstOrDefault(a => a.DbgModule == module)?.ModuleDef;

		ModuleDef? FindMemoryModule(DbgModule module) {
			if (!module.HasAddress)
				return null;
			var key = MemoryModuleDefDocument.CreateKey(module.Process, module.Address);
			return documentProvider.Documents.OfType<MemoryModuleDefDocument>().FirstOrDefault(a => key.Equals(a.Key))?.ModuleDef;
		}

		public override void UpdateModuleMemory(MemoryModuleDefDocument document) {
			Dispatcher.UIThread.VerifyAccess();
			if (document.TryUpdateMemory())
				RefreshBodies(document.ModuleDef!);
			// Always reset the breakpoints. If they couldn't be set because the module was encrypted, the memory could've
			// been read after it was decrypted, and then TryUpdateMemory() returns false.
			RaiseModulesRefreshed(document.Process, document.Address);
		}

		void RefreshBodies(ModuleDef module) {
			ResetTypeDefFindCache(module);
			// Free all method bodies so the new ones are read, eg. if they were decrypted in memory
			for (uint rid = 1; ; rid++) {
				if (module.ResolveToken(new MDToken(dnlib.DotNet.MD.Table.Method, rid)) is not MethodDef method)
					break;
				methodAnnotations.Value.SetBodyModified(method, false);
				method.FreeMethodBody();
			}
			windowContext.Window?.RefreshModules(new[] { module });
		}
	}
}
