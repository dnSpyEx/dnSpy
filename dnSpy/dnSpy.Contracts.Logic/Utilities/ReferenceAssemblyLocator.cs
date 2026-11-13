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
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace dnSpy.Contracts.Utilities {
	/// <summary>
	/// Locates the reference assemblies of frameworks that aren't installed, eg. WPF and Windows Forms on
	/// Linux and macOS. They're found in the .NET SDK's targeting packs and in the NuGet package caches.
	/// </summary>
	public static class ReferenceAssemblyLocator {
		const string WindowsDesktopRuntimeName = "Microsoft.WindowsDesktop.App";
		const string WindowsDesktopRefPackName = "Microsoft.WindowsDesktop.App.Ref";
		const string WindowsDesktopRefPackageId = "microsoft.windowsdesktop.app.ref";
		const string NetFrameworkRefPackageIdPrefix = "microsoft.netframework.referenceassemblies.";
		static readonly string[] netFrameworkRefPackageTfms = new string[] {
			"net481", "net48", "net472", "net471", "net47", "net462", "net461", "net46", "net452", "net451", "net45", "net40",
		};

		readonly struct Candidate {
			public readonly string Path;
			// Version of the framework, eg. 10.0 (net10.0) or 4.7.2 (.NETFramework v4.7.2)
			public readonly Version FrameworkVersion;
			// Version of the targeting pack or runtime, eg. 10.0.14
			public readonly Version PackageVersion;
			public Candidate(string path, Version frameworkVersion, Version packageVersion) {
				Path = path;
				FrameworkVersion = frameworkVersion;
				PackageVersion = packageVersion;
			}
		}

		static readonly Lazy<Candidate[]> windowsDesktopCandidates = new Lazy<Candidate[]>(FindWindowsDesktopCandidates);
		static readonly Lazy<Candidate[]> netFrameworkCandidates = new Lazy<Candidate[]>(FindNetFrameworkCandidates);
		static readonly ConcurrentDictionary<Version, string[]> windowsDesktopPaths = new ConcurrentDictionary<Version, string[]>();
		static readonly ConcurrentDictionary<Version, string[]> netFrameworkPaths = new ConcurrentDictionary<Version, string[]>();
		static readonly Version anyVersion = new Version(0, 0);

		/// <summary>
		/// Returns the directory with the WPF and Windows Forms assemblies (Microsoft.WindowsDesktop.App) of the .NET
		/// version that best matches <paramref name="version"/>, or an empty array if none was found. It's an installed
		/// Microsoft.WindowsDesktop.App runtime or a Microsoft.WindowsDesktop.App.Ref targeting pack from the .NET SDK
		/// or the NuGet package cache.
		/// </summary>
		/// <param name="version">Preferred .NET version or null to use the latest version</param>
		/// <returns>The WPF and Windows Forms assembly directory or an empty array</returns>
		public static string[] GetWindowsDesktopPaths(Version? version) =>
			windowsDesktopPaths.GetOrAdd(Normalize(version, 2), v => GetBestPaths(windowsDesktopCandidates.Value, v, includeFacades: false));

		/// <summary>
		/// Returns the .NET Framework 4.x reference assembly directories (the version dir and its Facades sub dir) of
		/// the version that best matches <paramref name="version"/>, or an empty array if none was found. They're found
		/// in the Microsoft.NETFramework.ReferenceAssemblies.net4* NuGet packages.
		/// </summary>
		/// <param name="version">Preferred .NET Framework version, eg. 4.7.2, or null to use the latest version</param>
		/// <returns>The .NET Framework reference assembly directories or an empty array</returns>
		public static string[] GetNetFrameworkPaths(Version? version) =>
			netFrameworkPaths.GetOrAdd(Normalize(version, 3), v => GetBestPaths(netFrameworkCandidates.Value, v, includeFacades: true));

		/// <summary>
		/// Returns the .NET runtime directories that best match <paramref name="version"/> (see
		/// <see cref="DotNetPathProvider.TryGetSharedDotNetPaths(Version, int)"/>). If they don't include
		/// Microsoft.WindowsDesktop.App (it's only installed on Windows), the WPF and Windows Forms directory
		/// returned by <see cref="GetWindowsDesktopPaths(Version?)"/> is added before the other directories.
		/// </summary>
		/// <param name="dotNetPathProvider">.NET path provider</param>
		/// <param name="version">Preferred .NET version</param>
		/// <param name="bitness">Preferred bitness</param>
		/// <returns>.NET runtime directories, null if not found</returns>
		public static string[]? TryGetDotNetPaths(DotNetPathProvider dotNetPathProvider, Version version, int bitness) {
			if (dotNetPathProvider is null)
				throw new ArgumentNullException(nameof(dotNetPathProvider));
			var paths = dotNetPathProvider.TryGetSharedDotNetPaths(version, bitness);
			if (paths is not null) {
				foreach (var path in paths) {
					if (StringComparer.OrdinalIgnoreCase.Equals(Path.GetFileName(Path.GetDirectoryName(path)), WindowsDesktopRuntimeName))
						return paths;
				}
			}
			var desktopPaths = GetWindowsDesktopPaths(version);
			if (desktopPaths.Length == 0)
				return paths;
			if (paths is null)
				return desktopPaths;
			// The Microsoft.NETCore.App dir is last since it has eg. a WindowsBase.dll facade with no types
			return desktopPaths.Concat(paths).ToArray();
		}

		static Version Normalize(Version? version, int fieldCount) {
			if (version is null)
				return anyVersion;
			if (fieldCount == 2)
				return new Version(version.Major, version.Minor);
			return new Version(version.Major, version.Minor, Math.Max(version.Build, 0));
		}

		static string[] GetBestPaths(Candidate[] candidates, Version version, bool includeFacades) {
			if (candidates.Length == 0)
				return Array.Empty<string>();

			// Same framework version, else the closest newer framework version, else the latest one
			IEnumerable<Candidate> list = candidates.Where(a => a.FrameworkVersion == version);
			if (version == anyVersion || !list.Any()) {
				var newer = candidates.Where(a => a.FrameworkVersion > version).ToArray();
				if (version != anyVersion && newer.Length != 0) {
					var min = newer.Min(a => a.FrameworkVersion);
					list = newer.Where(a => a.FrameworkVersion == min);
				}
				else {
					var max = candidates.Max(a => a.FrameworkVersion);
					list = candidates.Where(a => a.FrameworkVersion == max);
				}
			}
			var best = list.OrderByDescending(a => a.PackageVersion).First();

			if (includeFacades) {
				var facades = Path.Combine(best.Path, "Facades");
				if (Directory.Exists(facades))
					return new[] { best.Path, facades };
			}
			return new[] { best.Path };
		}

		static Candidate[] FindWindowsDesktopCandidates() {
			var list = new List<Candidate>();
			try {
				foreach (var baseDir in DotNetPathProvider.GetDotNetBaseDirectories()) {
					// <dotnet>/shared/Microsoft.WindowsDesktop.App/<version>
					foreach (var versionDir in GetDirectories(Path.Combine(baseDir, "shared", WindowsDesktopRuntimeName))) {
						var version = TryParsePackageVersion(Path.GetFileName(versionDir));
						if (version is not null && IsWindowsDesktopDir(versionDir))
							list.Add(new Candidate(versionDir, new Version(version.Major, version.Minor), version));
					}
					// <dotnet>/packs/Microsoft.WindowsDesktop.App.Ref/<version>/ref/net<X.Y>
					foreach (var versionDir in GetDirectories(Path.Combine(baseDir, "packs", WindowsDesktopRefPackName)))
						AddWindowsDesktopRefPack(list, versionDir);
				}
				// <nuget packages>/microsoft.windowsdesktop.app.ref/<version>/ref/net<X.Y>
				foreach (var source in NuGetPackageLocator.GetPossibleNuGetPackageLocations(WindowsDesktopRefPackageId, null)) {
					foreach (var versionDir in source)
						AddWindowsDesktopRefPack(list, versionDir);
				}
			}
			catch {
			}
			return list.ToArray();
		}

		static void AddWindowsDesktopRefPack(List<Candidate> list, string versionDir) {
			var version = TryParsePackageVersion(Path.GetFileName(versionDir));
			if (version is null)
				return;
			foreach (var tfmDir in GetDirectories(Path.Combine(versionDir, "ref"))) {
				var tfmVersion = TryParseTargetFrameworkVersion(Path.GetFileName(tfmDir));
				if (tfmVersion is not null && IsWindowsDesktopDir(tfmDir))
					list.Add(new Candidate(tfmDir, tfmVersion, version));
			}
		}

		static bool IsWindowsDesktopDir(string dir) => File.Exists(Path.Combine(dir, "PresentationFramework.dll"));

		static Candidate[] FindNetFrameworkCandidates() {
			var list = new List<Candidate>();
			try {
				foreach (var tfm in netFrameworkRefPackageTfms) {
					// <nuget packages>/microsoft.netframework.referenceassemblies.net48/<version>/build/.NETFramework/v4.8
					foreach (var source in NuGetPackageLocator.GetPossibleNuGetPackageLocations(NetFrameworkRefPackageIdPrefix + tfm, null)) {
						foreach (var versionDir in source) {
							var version = TryParsePackageVersion(Path.GetFileName(versionDir));
							if (version is null)
								continue;
							foreach (var fxDir in GetDirectories(Path.Combine(versionDir, "build", ".NETFramework"))) {
								var name = Path.GetFileName(fxDir);
								if (!name.StartsWith("v", StringComparison.Ordinal) || !Version.TryParse(name.Substring(1), out var fxVersion))
									continue;
								if (fxVersion.Major != 4 || !File.Exists(Path.Combine(fxDir, "mscorlib.dll")))
									continue;
								list.Add(new Candidate(fxDir, Normalize(fxVersion, 3), version));
							}
						}
					}
				}
			}
			catch {
			}
			return list.ToArray();
		}

		// "10.0.14", "10.0.0-rc.1.25451.107"
		static Version? TryParsePackageVersion(string s) {
			int index = s.IndexOf('-');
			if (index >= 0)
				s = s.Substring(0, index);
			return Version.TryParse(s, out var version) ? version : null;
		}

		// "net10.0", "netcoreapp3.1"
		static Version? TryParseTargetFrameworkVersion(string tfm) {
			string verStr;
			if (tfm.StartsWith("netcoreapp", StringComparison.Ordinal))
				verStr = tfm.Substring("netcoreapp".Length);
			else if (tfm.StartsWith("net", StringComparison.Ordinal))
				verStr = tfm.Substring("net".Length);
			else
				return null;
			if (!verStr.Contains(".") || !Version.TryParse(verStr, out var version))
				return null;
			return new Version(version.Major, version.Minor);
		}

		static string[] GetDirectories(string dir) {
			try {
				if (Directory.Exists(dir))
					return Directory.GetDirectories(dir);
			}
			catch {
			}
			return Array.Empty<string>();
		}
	}
}
