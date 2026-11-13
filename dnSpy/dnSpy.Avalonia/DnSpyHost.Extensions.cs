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
using System.Reflection;
using dnSpy.Composition;
using dnSpy.Contracts.App;
using dnSpy.Contracts.Avalonia.Menus;
using dnSpy.Extension;

namespace dnSpy.Avalonia {
	// Extensions: *.ax.dll files in the app dir, its Extensions dir (and its subdirs) and in the user's
	// Extensions dir (and its subdirs). WPF extensions are *.x.dll so they're never loaded.
	sealed partial class DnSpyHost {
		public const string ExtensionSearchPattern = "*.ax.dll";
		const string USER_EXTENSIONS_DIR = "Extensions";

		// Assemblies that only WPF extensions reference
		static readonly HashSet<string> wpfAssemblyNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
			"PresentationCore",
			"PresentationFramework",
			"System.Xaml",
			"System.Windows.Forms",
			"dnSpy.Contracts.DnSpy",
		};

		ExtensionService extensionService = null!;
		readonly List<string> extensionErrors = new List<string>();

		public IReadOnlyList<LoadedExtension> LoadedExtensions => extensionService.LoadedExtensions.ToArray();
		public Lazy<IMenuCommand, IMenuCommandMetadata>[] MenuCommands { get; private set; } = Array.Empty<Lazy<IMenuCommand, IMenuCommandMetadata>>();
		// Extensions that couldn't be loaded and exceptions thrown by extensions
		public IReadOnlyList<string> ExtensionErrors => extensionErrors;
		public event EventHandler<string>? ExtensionErrorAdded;

		// The user's extensions dir isn't used if useUserFiles is false
		static void AddExtensionOptions(MefHostOptions options, bool useUserFiles) {
			options.ExtensionSearchPattern = ExtensionSearchPattern;
			options.CheckExtension = CheckExtension;
			if (useUserFiles && !StringComparer.OrdinalIgnoreCase.Equals(AppDirectories.DataDirectory, AppDirectories.BinDirectory))
				options.ExtensionDirectories.Add(Path.Combine(AppDirectories.DataDirectory, USER_EXTENSIONS_DIR));
		}

		static string? CheckExtension(Assembly asm) {
			foreach (var asmRef in asm.GetReferencedAssemblies()) {
				if (asmRef.Name is string name && wpfAssemblyNames.Contains(name))
					return $"It's a WPF extension (it references {name}). Only Avalonia extensions can be loaded.";
			}
			return null;
		}

		void InitializeExtensions(MefHost mefHost) {
			foreach (var failed in mefHost.FailedExtensions)
				AddExtensionError($"Couldn't load extension {failed}");
			extensionService = exportProvider.GetExportedValue<ExtensionService>();
			extensionService.LoadedExtensions = mefHost.LoadedExtensions;
			extensionService.ExceptionHandler = ex => AddExtensionError($"An extension threw an exception: {ex}");
			MenuCommands = exportProvider.GetExports<IMenuCommand, IMenuCommandMetadata>().ToArray();
		}

		public void AddExtensionError(string message) {
			extensionErrors.Add(message);
			Console.Error.WriteLine("dnSpy: " + message);
			ExtensionErrorAdded?.Invoke(this, message);
		}

		// Called after the main window has been created and the saved documents have been loaded
		public void LoadExtensions() => extensionService.LoadExtensions();
		// Called when the main window is shown
		public void OnAppLoaded() => extensionService.OnAppLoaded();
		public void OnAppExit() => extensionService.OnAppExit();
	}
}
