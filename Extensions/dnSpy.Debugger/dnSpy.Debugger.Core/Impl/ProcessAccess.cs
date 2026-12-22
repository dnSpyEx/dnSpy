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
	// Linux uses /proc/<pid>/mem (the debugger starts the process so it's allowed to read it). The engine is used if the
	// memory can't be accessed (macOS), see DbgEngine.TryReadMemory(). Linux/macOS get the exit code with waitid(), it's only known if the debugger
	// started the process (it's a child process).
	abstract class ProcessAccess : IDisposable {
		public abstract int Bitness { get; }
		public abstract bool IsClosed { get; }

		// false if Read() and Write() always fail
		public abstract bool CanAccessMemory { get; }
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
		public override bool CanAccessMemory => true;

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
		readonly int pid;
		readonly string memFilename;
		SafeFileHandle? readHandle;
		SafeFileHandle? writeHandle;
		bool closed;

		// Only processes with the same bitness can be debugged
		public override int Bitness => IntPtr.Size * 8;
		public override bool IsClosed => closed;
		public override bool CanAccessMemory => GetHandle(ref readHandle, System.IO.FileAccess.Read) is not null;

		public UnixProcessAccess(int pid) {
			this.pid = pid;
			memFilename = $"/proc/{pid}/mem";
			StartExitCodeThread();
		}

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

		[DllImport("libc", SetLastError = true)]
		static extern unsafe int waitid(int idtype, int id, byte* infop, int options);

		// The exit code is read by a thread that waits until the process exits. It must get it before the process is
		// reaped: dbgshim/mscordbi (PAL) poll the child process with waitpid() and reap it. WNOWAIT leaves the process
		// a zombie so the PAL still gets the exit status. It's best effort, if the PAL reaps it first, it's -1.
		// waitid() fails immediately if it's not a child process (attach), then the exit code isn't known (-1).
		readonly System.Threading.ManualResetEventSlim exitCodeEvent = new System.Threading.ManualResetEventSlim();
		volatile int exitCode = -1;

		void StartExitCodeThread() {
			var thread = new System.Threading.Thread(WaitForExitCode) {
				IsBackground = true,
				Name = $"waitid {pid}",
			};
			thread.Start();
		}

		unsafe void WaitForExitCode() {
			try {
				exitCode = WaitForExit(pid);
			}
			finally {
				exitCodeEvent.Set();
			}
		}

		// Returns the exit code, or 128 + the signal number if it was killed (like the shells), or -1
		static unsafe int WaitForExit(int pid) {
			const int P_PID = 1;
			const int WEXITED = 4;
			const int CLD_EXITED = 1, CLD_KILLED = 2, CLD_DUMPED = 3;
			const int EINTR = 4;
			bool isMacOS = OperatingSystem.IsMacOS();
			int WNOWAIT = isMacOS ? 0x20 : 0x01000000;
			// siginfo_t: si_signo, si_errno, si_code, then (Linux) the union (8-byte aligned on 64-bit) with
			// si_pid, si_uid, si_status. macOS: si_pid, si_uid, si_status follow si_code.
			int pidOffset = isMacOS || IntPtr.Size == 4 ? 12 : 16;
			int statusOffset = pidOffset + 8;
			const int infoSize = 256;
			var info = stackalloc byte[infoSize];
			for (;;) {
				new Span<byte>(info, infoSize).Clear();
				if (waitid(P_PID, pid, info, WEXITED | WNOWAIT) < 0) {
					if (Marshal.GetLastWin32Error() == EINTR)
						continue;
					// ECHILD: not a child process or it has already been reaped
					return -1;
				}
				if (*(int*)(info + pidOffset) != pid)
					continue;
				int status = *(int*)(info + statusOffset);
				switch (*(int*)(info + 8)) {
				case CLD_EXITED:	return status;
				case CLD_KILLED:
				case CLD_DUMPED:	return 128 + status;
				default:			return -1;
				}
			}
		}

		public override int GetExitCode() {
			// The runtime can report that the process exited before it's gone
			exitCodeEvent.Wait(TimeSpan.FromSeconds(2));
			return exitCode;
		}

		public override void Dispose() {
			closed = true;
			readHandle?.Dispose();
			writeHandle?.Dispose();
		}
	}
#endif
}
