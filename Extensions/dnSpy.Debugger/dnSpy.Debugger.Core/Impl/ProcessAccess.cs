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
using System.Runtime.InteropServices;
using dnSpy.Debugger.Native;
using dnSpy.Debugger.Utilities;
using Microsoft.Win32.SafeHandles;

namespace dnSpy.Debugger.Impl {
	// Reads and writes the debugged process' memory and gets its exit code. Windows uses the process handle,
	// Linux uses /proc/<pid>/mem (the debugger starts the process so it's allowed to read it). macOS isn't supported
	// yet, reads return zeroes.
	abstract class ProcessAccess : IDisposable {
		public abstract int Bitness { get; }
		public abstract bool IsClosed { get; }

		// Reads or writes len bytes in one page, returns false if it failed
		public abstract unsafe bool Read(ulong address, byte* destination, int len);
		public abstract unsafe void Write(ulong address, byte* source, int len);
		public abstract int GetExitCode();
		public abstract void Dispose();

		public static ProcessAccess Create(int pid) {
			if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
				return new WindowsProcessAccess(pid);
#if NETFRAMEWORK
			throw new PlatformNotSupportedException();
#else
			return new UnixProcessAccess(pid);
#endif
		}
	}

	sealed class WindowsProcessAccess : ProcessAccess {
		readonly SafeProcessHandle hProcess;

		public override int Bitness { get; }
		public override bool IsClosed => hProcess.IsClosed;

		public WindowsProcessAccess(int pid) {
			const int dwDesiredAccess = NativeMethods.PROCESS_VM_OPERATION | NativeMethods.PROCESS_VM_READ |
				NativeMethods.PROCESS_VM_WRITE | NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION;
			hProcess = NativeMethods.OpenProcess(dwDesiredAccess, false, pid);
			if (hProcess.IsInvalid)
				throw new InvalidOperationException($"Couldn't open process {pid}, error: 0x{Marshal.GetLastWin32Error():X8}");
			Bitness = ProcessUtilities.GetBitness(hProcess.DangerousGetHandle());
		}

		public override unsafe bool Read(ulong address, byte* destination, int len) {
			bool b = NativeMethods.ReadProcessMemory(hProcess.DangerousGetHandle(), (void*)address, destination, new IntPtr(len), out var sizeRead);
			return b && sizeRead.ToInt64() == len;
		}

		public override unsafe void Write(ulong address, byte* source, int len) {
			var hProcessLocal = hProcess.DangerousGetHandle();
			bool restoreOldProtect = NativeMethods.VirtualProtectEx(hProcessLocal, (void*)address, new IntPtr(len), NativeMethods.PAGE_EXECUTE_READWRITE, out uint oldProtect);
			NativeMethods.WriteProcessMemory(hProcessLocal, (void*)address, source, new IntPtr(len), out _);
			if (restoreOldProtect)
				NativeMethods.VirtualProtectEx(hProcessLocal, (void*)address, new IntPtr(len), oldProtect, out oldProtect);
		}

		public override int GetExitCode() => NativeMethods.GetExitCodeProcess(hProcess.DangerousGetHandle(), out int exitCode) ? exitCode : -1;
		public override void Dispose() => hProcess.Dispose();
	}

#if !NETFRAMEWORK
	sealed class UnixProcessAccess : ProcessAccess {
		readonly string memFilename;
		SafeFileHandle? readHandle;
		SafeFileHandle? writeHandle;
		bool closed;

		// Only processes with the same bitness can be debugged
		public override int Bitness => IntPtr.Size * 8;
		public override bool IsClosed => closed;

		public UnixProcessAccess(int pid) => memFilename = $"/proc/{pid}/mem";

		SafeFileHandle? GetHandle(ref SafeFileHandle? handle, System.IO.FileAccess access) {
			if (closed)
				return null;
			if (handle is null) {
				try {
					handle = System.IO.File.OpenHandle(memFilename, System.IO.FileMode.Open, access, System.IO.FileShare.ReadWrite);
				}
				catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException) {
					return null;
				}
			}
			return handle;
		}

		public override unsafe bool Read(ulong address, byte* destination, int len) {
			if (address > long.MaxValue || GetHandle(ref readHandle, System.IO.FileAccess.Read) is not SafeFileHandle handle)
				return false;
			try {
				return System.IO.RandomAccess.Read(handle, new Span<byte>(destination, len), (long)address) == len;
			}
			catch (System.IO.IOException) {
				return false;
			}
		}

		public override unsafe void Write(ulong address, byte* source, int len) {
			if (address > long.MaxValue || GetHandle(ref writeHandle, System.IO.FileAccess.Write) is not SafeFileHandle handle)
				return;
			try {
				System.IO.RandomAccess.Write(handle, new ReadOnlySpan<byte>(source, len), (long)address);
			}
			catch (System.IO.IOException) {
			}
		}

		// The engine knows the exit code
		public override int GetExitCode() => -1;

		public override void Dispose() {
			closed = true;
			readHandle?.Dispose();
			writeHandle?.Dispose();
		}
	}
#endif
}
