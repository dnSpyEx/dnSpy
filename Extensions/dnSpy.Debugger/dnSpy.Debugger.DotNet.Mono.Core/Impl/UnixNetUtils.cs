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
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace dnSpy.Debugger.DotNet.Mono.Impl {
	// Finds the process that owns a TCP port on Linux (/proc) and macOS (lsof)
	static class UnixNetUtils {
		const string TCP_STATE_ESTABLISHED = "01";
		const string TCP_STATE_LISTEN = "0A";

		// The process must be running on this computer. Only the port is checked since mono listens on 127.0.0.1 or 0.0.0.0.
		public static int? GetProcessIdOfListener(ushort port) {
			try {
				if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
					return GetProcessIdLinux(port);
				return GetProcessIdLsof(port);
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception) {
				return null;
			}
		}

		static int? GetProcessIdLinux(ushort port) {
			// mono closes the listening socket once the debugger has connected, so established connections are also checked.
			// A socket's inode is 0 if no process owns it, eg. TIME_WAIT
			var sockets = new HashSet<string>(StringComparer.Ordinal);
			foreach (var file in new[] { "/proc/net/tcp", "/proc/net/tcp6" }) {
				if (!File.Exists(file))
					continue;
				foreach (var line in File.ReadAllLines(file)) {
					//   sl  local_address rem_address   st tx_queue:rx_queue tr:tm->when retrnsmt uid timeout inode
					var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
					if (parts.Length < 10 || (parts[3] != TCP_STATE_LISTEN && parts[3] != TCP_STATE_ESTABLISHED) || parts[9] == "0")
						continue;
					int index = parts[1].LastIndexOf(':');
					if (index < 0 || !ushort.TryParse(parts[1].Substring(index + 1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var localPort))
						continue;
					if (localPort == port)
						sockets.Add("socket:[" + parts[9] + "]");
				}
			}
			if (sockets.Count == 0)
				return null;

			foreach (var processDir in Directory.GetDirectories("/proc")) {
				if (!int.TryParse(Path.GetFileName(processDir), NumberStyles.None, CultureInfo.InvariantCulture, out int pid))
					continue;
				string[] fds;
				try {
					fds = Directory.GetFileSystemEntries(Path.Combine(processDir, "fd"));
				}
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) {
					// It has exited or it's another user's process
					continue;
				}
				foreach (var fd in fds) {
					if (ReadLink(fd) is string target && sockets.Contains(target))
						return pid;
				}
			}
			return null;
		}

		static int? GetProcessIdLsof(ushort port) {
			var psi = new ProcessStartInfo("lsof", "-nP -Fpn -iTCP:" + port.ToString(CultureInfo.InvariantCulture)) {
				UseShellExecute = false,
				RedirectStandardOutput = true,
			};
			using (var process = Process.Start(psi)!) {
				var output = process.StandardOutput.ReadToEnd();
				process.WaitForExit();
				int? pid = null;
				var localPort = ":" + port.ToString(CultureInfo.InvariantCulture);
				// p<pid>, f<fd>, n<local address>[-><remote address>]
				foreach (var line in output.Split('\n')) {
					if (line.Length == 0)
						continue;
					if (line[0] == 'p')
						pid = int.TryParse(line.Substring(1), NumberStyles.None, CultureInfo.InvariantCulture, out int value) ? value : (int?)null;
					else if (line[0] == 'n' && pid is not null) {
						var address = line.Substring(1);
						int index = address.IndexOf("->", StringComparison.Ordinal);
						if (index >= 0)
							address = address.Substring(0, index);
						if (address.EndsWith(localPort, StringComparison.Ordinal))
							return pid;
					}
				}
			}
			return null;
		}

		static string? ReadLink(string path) {
			var buffer = new byte[256];
			var size = readlink(path, buffer, (IntPtr)buffer.Length).ToInt64();
			return size <= 0 ? null : Encoding.UTF8.GetString(buffer, 0, (int)size);
		}

		[DllImport("libc")]
		static extern IntPtr readlink([MarshalAs(UnmanagedType.LPStr)] string path, byte[] buf, IntPtr bufsiz);
	}
}
