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
using System.Diagnostics;
using System.IO;
using Microsoft.Diagnostics.Runtime;

namespace dnSpy.Debugger.DotNet.CorDebug.DAC {
	abstract class ClrDacProvider {
		public abstract ClrDac Create(int pid, string clrPath, IClrDacDebugger clrDacDebugger);
	}

	[Export(typeof(ClrDacProvider))]
	sealed class ClrDacProviderImpl : ClrDacProvider {
		public override ClrDac Create(int pid, string clrPath, IClrDacDebugger clrDacDebugger) {
			if (clrPath is null)
				throw new ArgumentNullException(nameof(clrPath));
			var clrDac = CreateCore(pid, clrPath, clrDacDebugger);
			Debug2.Assert(clrDac is not null);
			return clrDac ?? NullClrDac.Instance;
		}

		ClrDac? CreateCore(int pid, string clrPath, IClrDacDebugger clrDacDebugger) {
			DataTarget? dataTarget = null;
			bool failed = true;
			try {
#if DNSPY_COMWRAPPERS
				dataTarget = DataTarget.AttachToProcess(pid, suspend: false);
				var clrInfo = GetClrInfo(dataTarget, clrPath);
				if (clrInfo is null)
					return null;

				// Use the runtime's own DAC. The overload without a path could download it.
				var dacPath = GetDacPath(clrPath);
				if (!File.Exists(dacPath))
					return null;
				// ClrMD can't read the version of libcoreclr ("Mismatched dac [...] expected: 0.0"). It's in the same
				// directory as the runtime so it's the right one.
				var clrRuntime = clrInfo.CreateRuntime(dacPath, ignoreMismatch: true);
#else
				// The timeout isn't used if Passive is used
				dataTarget = DataTarget.AttachToProcess(pid, 0, AttachFlag.Passive);
				var clrInfo = GetClrInfo(dataTarget, clrPath);
				if (clrInfo is null)
					return null;

				// Use this overload to make sure it doesn't try to download the dac file which
				// will block this thread for several seconds or much longer.
				var clrRuntime = clrInfo.CreateRuntime(clrInfo.LocalMatchingDac);
#endif

				var clrDac = new ClrDacImpl(dataTarget, clrRuntime, clrDacDebugger);
				failed = false;
				return clrDac;
			}
			catch (ClrDiagnosticsException) {
				return null;
			}
			catch (IOException) {
				return null;
			}
			catch (InvalidOperationException) {
				return null;
			}
#if DNSPY_COMWRAPPERS
			catch (Exception ex) when (ex is ArgumentException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is DllNotFoundException) {
				// The process can't be read (eg. it isn't allowed) or the DAC can't be loaded
				return null;
			}
#endif
			finally {
				if (failed)
					dataTarget?.Dispose();
			}
		}

#if DNSPY_COMWRAPPERS
		static string GetDacPath(string clrPath) {
			var name = OperatingSystem.IsWindows() ? "mscordaccore.dll" : OperatingSystem.IsMacOS() ? "libmscordaccore.dylib" : "libmscordaccore.so";
			return Path.Combine(Path.GetDirectoryName(clrPath)!, name);
		}

		static ClrInfo? GetClrInfo(DataTarget dt, string clrPath) {
			foreach (var clrInfo in dt.ClrVersions) {
				if (StringComparer.Ordinal.Equals(Path.GetFileName(clrInfo.ModuleInfo.FileName), Path.GetFileName(clrPath)))
					return clrInfo;
			}
			return null;
		}
#else
		static ClrInfo? GetClrInfo(DataTarget dt, string clrPath) {
			foreach (var clrInfo in dt.ClrVersions) {
				if (!StringComparer.OrdinalIgnoreCase.Equals(clrInfo.ModuleInfo.FileName, clrPath))
					continue;
				Debug.Assert(File.Exists(clrInfo.LocalMatchingDac));
				if (!File.Exists(clrInfo.LocalMatchingDac))
					continue;
				return clrInfo;
			}
			return null;
		}
#endif
	}
}
