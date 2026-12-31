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
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using dnlib.DotNet;

namespace dnSpy.Decompiler.MSBuild {
	sealed class SatelliteAssemblyFinder : IDisposable {
		readonly HashSet<string> cultures;
		readonly Dictionary<string, ModuleDef?> openedModules;

		public SatelliteAssemblyFinder() {
			cultures = new HashSet<string>(CultureInfo.GetCultures(CultureTypes.AllCultures).Select(a => a.Name), StringComparer.OrdinalIgnoreCase);
			openedModules = new Dictionary<string, ModuleDef?>(StringComparer.OrdinalIgnoreCase);
		}

		bool IsValidCulture(string name) => !string.IsNullOrEmpty(name) && cultures.Contains(name);

		public IEnumerable<ModuleDef> GetSatelliteAssemblies(ModuleDef module) {
			var asm = module.Assembly;
			if (asm is null)
				yield break;
			var satAsmName = new AssemblyNameInfo(asm);
			satAsmName.Name = asm.Name + ".resources";
			foreach (var filename in GetFiles(asm, module)) {
				if (!File.Exists(filename))
					continue;
				var satAsm = TryOpenAssembly(filename);
				if (satAsm is null || !AssemblyNameComparer.NameAndPublicKeyTokenOnly.Equals(satAsmName, satAsm))
					continue;
				yield return satAsm.ManifestModule;
			}
		}

		IEnumerable<string> GetFiles(AssemblyDef asm, ModuleDef mod) {
			var baseDir = GetBaseDirectory(asm, mod);
			if (string2.IsNullOrEmpty(baseDir))
				yield break;
			var baseDirs = new List<string>();
			baseDirs.Add(baseDir);

			string configName = mod.Location + ".config";
			if (File.Exists(configName))
				baseDirs.AddRange(GetPrivatePaths(configName));

			foreach (var bd in baseDirs) {
				foreach (var dir in GetDirectories(bd)) {
					var name = Path.GetFileName(dir);
					if (!IsValidCulture(name))
						continue;
					yield return Path.Combine(dir, asm.Name + ".resources.dll");
					yield return Path.Combine(dir, asm.Name, asm.Name + ".resources.dll");
				}
			}
		}

		static List<string> GetPrivatePaths(string configFileName) {
			var searchPaths = new List<string>();

			try {
				string? dirName = Path.GetDirectoryName(Path.GetFullPath(configFileName));
				if (dirName is null)
					return searchPaths;

				var sep = Path.DirectorySeparatorChar;
				var comparison = sep == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
				var prefix = dirName.TrimEnd(sep, Path.AltDirectorySeparatorChar) + sep;

				var doc = new XmlDocument();
				using (var xmlStream = File.OpenRead(configFileName))
				using (var reader = XmlReader.Create(xmlStream, new XmlReaderSettings { XmlResolver = null }))
					doc.Load(reader);

				foreach (object tmp in doc.GetElementsByTagName("probing")) {
					if (tmp is not XmlElement probingElem)
						continue;
					string privatePath = probingElem.GetAttribute("privatePath");
					if (string.IsNullOrEmpty(privatePath))
						continue;
					string[] paths = privatePath.Split(';');
					for (int i = 0; i < paths.Length; i++) {
						string path = paths[i].Trim();
						if (string.IsNullOrEmpty(path))
							continue;
						try {
							var newPath = Path.GetFullPath(Path.Combine(dirName, path.Replace('\\', sep)));
							if (newPath.Length > prefix.Length && newPath.StartsWith(prefix, comparison) && Directory.Exists(newPath))
								searchPaths.Add(newPath);
						}
						catch (ArgumentException) { }
						catch (NotSupportedException) { }
						catch (PathTooLongException) { }
					}
				}
			}
			catch (ArgumentException) { }
			catch (IOException) { }
			catch (UnauthorizedAccessException) { }
			catch (NotSupportedException) { }
			catch (XmlException) { }

			return searchPaths;
		}

		string? GetBaseDirectory(AssemblyDef asm, ModuleDef mod) {
			if (string.IsNullOrEmpty(mod.Location))
				return null;
			try {
				return Path.GetDirectoryName(mod.Location);
			}
			catch {
				return null;
			}
		}

		static string[] GetDirectories(string dir) {
			try {
				return Directory.GetDirectories(dir);
			}
			catch {
			}
			return Array.Empty<string>();
		}

		AssemblyDef? TryOpenAssembly(string filename) {
			lock (openedModules) {
				if (openedModules.TryGetValue(filename, out var mod))
					return mod?.Assembly;
				openedModules[filename] = null;
				if (!File.Exists(filename))
					return null;
				try {
					mod = ModuleDefMD.Load(filename);
					if (mod.Assembly is null || UTF8String.IsNullOrEmpty(mod.Assembly.Culture)) {
						mod.Dispose();
						return null;
					}
					openedModules[filename] = mod;
					return mod.Assembly;
				}
				catch {
					return null;
				}
			}
		}

		public void Dispose() {
			foreach (var mod in openedModules.Values)
				mod?.Dispose();
		}
	}
}
