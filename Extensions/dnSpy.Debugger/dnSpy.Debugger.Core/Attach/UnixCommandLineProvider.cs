/*
    Copyright (C) 2014-2026 de4dot@gmail.com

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
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace dnSpy.Debugger.Attach {
	static class UnixCommandLineProvider {
		public static string? TryGetCommandLine(int pid) {
			try {
				if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux)) {
					// The arguments are zero terminated
					var args = Encoding.UTF8.GetString(File.ReadAllBytes($"/proc/{pid}/cmdline")).TrimEnd('\0').Split('\0');
					for (int i = 0; i < args.Length; i++) {
						if (args[i].Length == 0 || args[i].IndexOf(' ') >= 0)
							args[i] = "\"" + args[i] + "\"";
					}
					return string.Join(" ", args);
				}

				var psi = new ProcessStartInfo("ps", $"-ww -o command= -p {pid}") {
					UseShellExecute = false,
					RedirectStandardOutput = true,
				};
				using (var process = Process.Start(psi)!) {
					var output = process.StandardOutput.ReadToEnd();
					process.WaitForExit();
					return output.TrimEnd();
				}
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException || ex is Win32Exception) {
				return null;
			}
		}
	}
}
