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
using System.IO;
using System.Linq;
using Avalonia.Threading;
using dnSpy.AsmEditor.Compiler;
using dnSpy.Composition;
using dnSpy.Contracts.Decompiler;
using dnSpy.Contracts.Documents;
using dnSpy.Contracts.Settings;
using dnSpy.Documents.Tabs.DocViewer;
using Microsoft.VisualStudio.Composition;

namespace dnSpy.Avalonia {
	// Owns the headless MEF host and the services the UI uses
	sealed partial class DnSpyHost {
		static readonly Guid SETTINGS_GUID = new Guid("6B1D3B8C-6E58-4C3C-9D3E-9D7C2B0F5E41");
		const string DOCUMENT_SECTION = "Document";
		const string DOCUMENT_NAME_ATTR = "name";
		const string DOCUMENT_TYPE_ATTR = "type";

		readonly ExportProvider exportProvider;

		public IDsDocumentService DocumentService { get; }
		public IDecompilerService DecompilerService { get; }
		public ISettingsService SettingsService { get; }
		public IMethodAnnotations MethodAnnotations { get; }
		public RawModuleBytesProvider RawModuleBytesProvider { get; }
		public ContentCustomDataService ContentCustomDataService { get; }
		public Debugger.DebuggerServices Debugger { get; }
		public Bookmarks.BookmarkServices Bookmarks { get; }
		public UI.AppSettings AppSettings { get; }
		public UI.AssemblyLists AssemblyLists { get; }
		public BamlDecompiler.BamlSettings BamlSettings { get; }
		public IBamlDecompiler? BamlDecompiler { get; }
		public IXamlOutputOptionsProvider? XamlOutputOptionsProvider { get; }
		// Returns the documents in the same order as in the tree view
		public Func<IDsDocument[]>? GetOrderedDocuments { get; set; }

		// useUserFiles is false in the smoke test: it doesn't read the settings file or read/write the MEF cache.
		// Settings are only written by SaveSettings().
		public DnSpyHost(bool useUserFiles = true, string? extensionDirectory = null) {
			var options = new MefHostOptions {
				CacheFilename = Path.Combine(Path.GetDirectoryName(MefHost.DefaultCacheFilename)!, "dnSpy.Avalonia-mef-info.bin"),
				UseCache = useUserFiles,
				ReadSettings = useUserFiles,
				ExtraExtensionDirectory = extensionDirectory,
			};
			options.Assemblies.Add(typeof(IDsDocumentService).Assembly);
			// The ILSpy decompiler parts are internal, its resources class is the only public type
			options.Assemblies.Add(typeof(Decompiler.ILSpy.Core.Properties.dnSpy_Decompiler_ILSpy_Core_Resources).Assembly);
			options.Assemblies.Add(typeof(BamlDecompiler.BamlSettings).Assembly);
			// The code editor's module importer
			options.Assemblies.Add(typeof(RawModuleBytesProvider).Assembly);
			// The debugger
			options.Assemblies.Add(typeof(Roslyn.Properties.dnSpy_Roslyn_Resources).Assembly);
			options.Assemblies.Add(typeof(global::dnSpy.Debugger.Properties.dnSpy_Debugger_Resources).Assembly);
			options.Assemblies.Add(typeof(global::dnSpy.Debugger.DotNet.Properties.dnSpy_Debugger_DotNet_Resources).Assembly);
			options.Assemblies.Add(typeof(dndbg.Engine.DnDebugger).Assembly);
			options.Assemblies.Add(typeof(global::dnSpy.Debugger.DotNet.Mono.Properties.dnSpy_Debugger_DotNet_Mono_Resources).Assembly);
			// The debugger UI, see the Debugger folder
			options.Assemblies.Add(typeof(DnSpyHost).Assembly);
			AddExtensionOptions(options, useUserFiles);
			var mefHost = new MefHost(options);
			exportProvider = mefHost.CreateExportProvider();

			DocumentService = exportProvider.GetExportedValue<IDsDocumentService>();
			DecompilerService = exportProvider.GetExportedValue<IDecompilerService>();
			SettingsService = exportProvider.GetExportedValue<ISettingsService>();
			MethodAnnotations = exportProvider.GetExportedValue<IMethodAnnotations>();
			RawModuleBytesProvider = exportProvider.GetExportedValue<RawModuleBytesProvider>();
			ContentCustomDataService = exportProvider.GetExportedValue<ContentCustomDataService>();
			// The method body editor writes IL operands with it. WPF initializes it with an IAutoLoaded part.
			global::dnSpy.AsmEditor.MethodBody.BodyUtils.Initialize(exportProvider.GetExportedValues<ISimpleILPrinter>());
			DocumentService.SetDispatcher(a => Dispatcher.UIThread.Post(a, DispatcherPriority.Background));
			Debugger = exportProvider.GetExportedValue<Debugger.DebuggerServices>();
			Bookmarks = exportProvider.GetExportedValue<Bookmarks.BookmarkServices>();
			AppSettings = exportProvider.GetExportedValue<UI.AppSettings>();
			AssemblyLists = exportProvider.GetExportedValue<UI.AssemblyLists>();
			BamlSettings = exportProvider.GetExportedValue<BamlDecompiler.BamlSettings>();
			BamlDecompiler = exportProvider.GetExportedValues<IBamlDecompiler>().FirstOrDefault();
			XamlOutputOptionsProvider = exportProvider.GetExportedValues<IXamlOutputOptionsProvider>().FirstOrDefault();
			InitializeExtensions(mefHost);
		}

		public T GetExportedValue<T>() where T : class => exportProvider.GetExportedValue<T>();

		public IEnumerable<DsDocumentInfo> GetSavedDocuments() {
			var section = SettingsService.GetOrCreateSection(SETTINGS_GUID);
			foreach (var docSection in section.SectionsWithName(DOCUMENT_SECTION)) {
				var name = docSection.Attribute<string>(DOCUMENT_NAME_ATTR);
				var type = docSection.Attribute<Guid?>(DOCUMENT_TYPE_ATTR) ?? DocumentConstants.DOCUMENTTYPE_FILE;
				if (!string.IsNullOrEmpty(name))
					yield return new DsDocumentInfo(name, type);
			}
		}

		// The opened files, without the ones that were loaded because another file references them
		public DsDocumentInfo[] GetDocumentInfos() {
			var documents = DocumentService.GetDocuments();
			var order = GetOrderedDocuments?.Invoke() ?? Array.Empty<IDsDocument>();
			return documents.OrderBy(a => Array.IndexOf(order, a)).Where(a => !a.IsAutoLoaded).Select(a => a.SerializedDocument).OfType<DsDocumentInfo>().ToArray();
		}

		// false if the saved files weren't loaded. They're not replaced with the ones that are open now.
		public bool SaveDocuments { get; set; } = true;

		public void UpdateCurrentAssemblyList() => AssemblyLists.Lists[AssemblyLists.CurrentName] = GetDocumentInfos().ToList();

		public void SaveSettings() {
			AppSettings.Save();
			if (SaveDocuments)
				SaveDocumentList();
			Debugger.BreakpointsPersistence.Save();
			MefHost.SaveSettings(exportProvider);
		}

		void SaveDocumentList() {
			UpdateCurrentAssemblyList();
			AssemblyLists.Save();
			var section = SettingsService.RecreateSection(SETTINGS_GUID);
			foreach (var info in GetDocumentInfos()) {
				var docSection = section.CreateSection(DOCUMENT_SECTION);
				docSection.Attribute(DOCUMENT_NAME_ATTR, info.Name);
				docSection.Attribute(DOCUMENT_TYPE_ATTR, info.Type);
			}
		}
	}
}
