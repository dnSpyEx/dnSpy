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
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace dnSpy.Debugger.DotNet.CorDebug.Ferrite {
	enum FerriteKind {
		Server,
		Client,
	}

	/// <summary>
	/// A Ferrite engine install (a Rust server or client built on the Ferrite engine).
	/// Layout: <c>&lt;root&gt;\&lt;exe&gt;</c> is a native host, managed assemblies are in <c>&lt;root&gt;\bin</c>
	/// and the private .NET runtime is in <c>&lt;root&gt;\bin\win-x64\shared\Microsoft.NETCore.App\&lt;ver&gt;</c>.
	/// NativeAOT builds (the shipping client) have no CoreCLR and can't be debugged by a managed debugger.
	/// </summary>
	sealed class FerriteInstall {
		/// <summary>Engine GUID used to pick the Ferrite page in the Start Debugging dialog</summary>
		public static readonly Guid EngineGuid = new Guid("3E1F5B8C-6E1A-4B5D-9C55-0F3E7D2A9B41");

		public string ExeFilename { get; }
		public string RootDirectory { get; }
		public string BinDirectory { get; }
		public FerriteKind Kind { get; }
		/// <summary>Directory with coreclr.dll or null if it's a NativeAOT build</summary>
		public string? RuntimeDirectory { get; }
		public bool IsNativeAot => RuntimeDirectory is null;

		FerriteInstall(string exeFilename, string rootDirectory, string binDirectory, FerriteKind kind, string? runtimeDirectory) {
			ExeFilename = exeFilename;
			RootDirectory = rootDirectory;
			BinDirectory = binDirectory;
			Kind = kind;
			RuntimeDirectory = runtimeDirectory;
		}

		public string KindName => Kind == FerriteKind.Server ? "server" : "client";

		/// <summary>
		/// Returns a Ferrite install if <paramref name="exeFilename"/> is a Ferrite host executable
		/// </summary>
		public static FerriteInstall? TryCreate(string? exeFilename) {
			try {
				if (string.IsNullOrEmpty(exeFilename) || !File.Exists(exeFilename))
					return null;
				if (!StringComparer.OrdinalIgnoreCase.Equals(Path.GetExtension(exeFilename), ".exe"))
					return null;
				var root = Path.GetDirectoryName(Path.GetFullPath(exeFilename));
				if (root is null)
					return null;
				var bin = Path.Combine(root, "bin");
				if (!Directory.Exists(bin))
					return null;
				bool hasManaged = File.Exists(Path.Combine(bin, "Ferrite.Host.dll"));
				bool hasDepot = File.Exists(Path.Combine(bin, "ferrite-depot.json"));
				if (!hasManaged && !hasDepot)
					return null;

				var runtimeDir = hasManaged ? FindRuntimeDirectory(bin) : null;
				var kind = GetKind(exeFilename, bin);
				return new FerriteInstall(Path.GetFullPath(exeFilename), root, bin, kind, runtimeDir);
			}
			catch {
				return null;
			}
		}

		static FerriteKind GetKind(string exeFilename, string bin) {
			if (File.Exists(Path.Combine(bin, "Rust.ServerHost.dll")) || File.Exists(Path.Combine(bin, "ferrite-server.runtimeconfig.json")))
				return FerriteKind.Server;
			if (Path.GetFileNameWithoutExtension(exeFilename).IndexOf("Dedicated", StringComparison.OrdinalIgnoreCase) >= 0)
				return FerriteKind.Server;
			return FerriteKind.Client;
		}

		static string? FindRuntimeDirectory(string bin) {
			foreach (var rid in new[] { "win-x64", "win-arm64", "win-x86" }) {
				var shared = Path.Combine(bin, rid, "shared", "Microsoft.NETCore.App");
				if (!Directory.Exists(shared))
					continue;
				foreach (var dir in Directory.GetDirectories(shared).OrderByDescending(a => a, StringComparer.OrdinalIgnoreCase)) {
					if (File.Exists(Path.Combine(dir, "coreclr.dll")))
						return dir;
				}
			}
			if (File.Exists(Path.Combine(bin, "coreclr.dll")))
				return bin;
			return null;
		}

		/// <summary>
		/// Gets a Ferrite install from a running process or null if it's not a Ferrite process
		/// </summary>
		public static FerriteInstall? TryCreate(Process process) {
			string? filename;
			try {
				filename = process.MainModule?.FileName;
			}
			catch {
				return null;
			}
			return TryCreate(filename);
		}

		/// <summary>
		/// Gets a short runtime version, eg. "11.0.0", from a coreclr.dll path. Ferrite ships a
		/// locally built runtime whose file version is 42.42.42.42424, so prefer the shared framework
		/// directory name.
		/// </summary>
		public static string? GetRuntimeVersion(string? coreclrFilename) {
			if (string.IsNullOrEmpty(coreclrFilename))
				return null;
			try {
				var dir = Path.GetDirectoryName(coreclrFilename);
				var parent = dir is null ? null : Path.GetDirectoryName(dir);
				if (dir is not null && parent is not null && StringComparer.OrdinalIgnoreCase.Equals(Path.GetFileName(parent), "Microsoft.NETCore.App"))
					return Path.GetFileName(dir);
				if (File.Exists(coreclrFilename)) {
					var pv = FileVersionInfo.GetVersionInfo(coreclrFilename).ProductVersion;
					if (!string.IsNullOrEmpty(pv)) {
						int index = pv!.IndexOfAny(new[] { ' ', '+' });
						return index < 0 ? pv : pv.Substring(0, index);
					}
				}
			}
			catch {
			}
			return null;
		}

		public string GetDescription() {
			if (IsNativeAot)
				return $"Ferrite {KindName} (NativeAOT build: it has no CoreCLR or IL, so dnSpy can't debug it. Use a native debugger such as WinDbg or Visual Studio)";
			var ver = GetRuntimeVersion(Path.Combine(RuntimeDirectory!, "coreclr.dll"));
			return $"Ferrite {KindName}, CoreCLR {ver ?? "?"}, assemblies in {BinDirectory}";
		}
	}
}
