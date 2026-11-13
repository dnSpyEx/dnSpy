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
using System.Collections.Concurrent;
using System.IO;
using dnlib.DotNet;
using dnSpy.Contracts.Utilities;

namespace dnSpy_Console {
	/// <summary>
	/// Also searches the installed .NET runtimes (dnlib only searches the GAC) and the reference assemblies of
	/// frameworks that aren't installed, eg. WPF on Linux and macOS (needed to decompile BAML). These dirs are
	/// searched after the GAC and the search paths, and the version number doesn't have to match.
	/// </summary>
	sealed class ConsoleAssemblyResolver : AssemblyResolver, IAssemblyResolver {
		enum FrameworkKind {
			Unknown,
			NetFramework,
			DotNet,
		}

		readonly struct FrameworkInfo {
			public readonly FrameworkKind Kind;
			public readonly Version? Version;
			public readonly int Bitness;
			public FrameworkInfo(FrameworkKind kind, Version? version, int bitness) {
				Kind = kind;
				Version = version;
				Bitness = bitness;
			}
		}

		static readonly UTF8String mscorlibName = new UTF8String("mscorlib");
		static readonly UTF8String systemRuntimeName = new UTF8String("System.Runtime");
		static readonly UTF8String netstandardName = new UTF8String("netstandard");

		readonly DotNetPathProvider dotNetPathProvider = new DotNetPathProvider();
		readonly ConcurrentDictionary<ModuleDef, FrameworkInfo> moduleFrameworks = new ConcurrentDictionary<ModuleDef, FrameworkInfo>();
		readonly ConcurrentDictionary<string, AssemblyDef?> fallbackCache = new ConcurrentDictionary<string, AssemblyDef?>(StringComparer.Ordinal);
		FrameworkInfo defaultFramework;

		public ConsoleAssemblyResolver(ModuleContext moduleContext)
			: base(moduleContext) {
		}

		AssemblyDef? IAssemblyResolver.Resolve(IAssembly assembly, ModuleDef? sourceModule) {
			var asm = Resolve(assembly, sourceModule);
			if (asm is not null || !UseGAC || assembly.IsContentTypeWindowsRuntime)
				return asm;

			var fwInfo = GetFramework(sourceModule);
			var key = ((int)fwInfo.Kind).ToString() + (fwInfo.Version?.ToString() ?? string.Empty) + ":" + assembly.FullNameToken;
			if (fallbackCache.TryGetValue(key, out asm))
				return asm;
			asm = ResolveFromFrameworkDirs(assembly, fwInfo);
			if (asm is not null && !AddToCache(asm)) {
				// Another thread added it, use the cached one
				var cached = Resolve(asm, null);
				asm.ManifestModule?.Dispose();
				asm = cached;
			}
			return fallbackCache.GetOrAdd(key, asm);
		}

		AssemblyDef? ResolveFromFrameworkDirs(IAssembly assembly, FrameworkInfo fwInfo) {
			string[]? dirs;
			switch (fwInfo.Kind) {
			case FrameworkKind.DotNet:
				dirs = ReferenceAssemblyLocator.TryGetDotNetPaths(dotNetPathProvider, fwInfo.Version ?? new Version(int.MaxValue, 0), fwInfo.Bitness);
				break;
			case FrameworkKind.NetFramework:
				dirs = ReferenceAssemblyLocator.GetNetFrameworkPaths(fwInfo.Version);
				break;
			default:
				return null;
			}
			if (dirs is null)
				return null;

			var name = assembly.Name.String;
			if (string.IsNullOrEmpty(name) || name.IndexOfAny(invalidFileNameChars) >= 0)
				return null;
			var comparer = new AssemblyNameComparer(AssemblyNameComparerFlags.All & ~AssemblyNameComparerFlags.Version);
			foreach (var dir in dirs) {
				foreach (var ext in extensions) {
					var filename = Path.Combine(dir, name + ext);
					if (!File.Exists(filename))
						continue;
					ModuleDefMD? module = null;
					try {
						module = ModuleDefMD.Load(filename, DefaultModuleContext);
						var asm = module.Assembly;
						if (asm is not null && comparer.Equals(assembly, asm)) {
							module = null;
							return asm;
						}
					}
					catch {
					}
					finally {
						module?.Dispose();
					}
				}
			}
			return null;
		}
		static readonly char[] invalidFileNameChars = Path.GetInvalidFileNameChars();
		static readonly string[] extensions = new string[] { ".dll", ".exe" };

		FrameworkInfo GetFramework(ModuleDef? module) {
			if (module is null)
				return defaultFramework;
			var info = moduleFrameworks.GetOrAdd(module, m => GetFrameworkCore(m));
			if (info.Kind == FrameworkKind.Unknown)
				return defaultFramework;
			// The first module with a known framework is used when there's no source module
			if (defaultFramework.Kind == FrameworkKind.Unknown)
				defaultFramework = info;
			return info;
		}

		static FrameworkInfo GetFrameworkCore(ModuleDef module) {
			int bitness = module.GetPointerSize(IntPtr.Size) * 8;
			if (module.Assembly is AssemblyDef asm && asm.TryGetOriginalTargetFrameworkAttribute(out var framework, out var version, out _)) {
				switch (framework) {
				case ".NETCoreApp":
					return new FrameworkInfo(FrameworkKind.DotNet, version, bitness);
				case ".NETFramework":
					return new FrameworkInfo(FrameworkKind.NetFramework, version, bitness);
				case ".NETStandard":
					// Any .NET version can be used, use the latest one
					return new FrameworkInfo(FrameworkKind.DotNet, null, bitness);
				}
			}

			AssemblyRef? mscorlibRef = null;
			foreach (var asmRef in module.GetAssemblyRefs()) {
				if (asmRef.Name == systemRuntimeName) {
					// .NET 5+ (.NET Core and .NET Standard 1.x use 4.x versions)
					if (asmRef.Version.Major >= 5)
						return new FrameworkInfo(FrameworkKind.DotNet, new Version(asmRef.Version.Major, asmRef.Version.Minor), bitness);
				}
				else if (asmRef.Name == netstandardName)
					return new FrameworkInfo(FrameworkKind.DotNet, null, bitness);
				else if (asmRef.Name == mscorlibName)
					mscorlibRef = asmRef;
			}
			if (mscorlibRef is not null && mscorlibRef.Version.Major == 4)
				return new FrameworkInfo(FrameworkKind.NetFramework, null, bitness);
			return new FrameworkInfo(FrameworkKind.Unknown, null, bitness);
		}
	}
}
