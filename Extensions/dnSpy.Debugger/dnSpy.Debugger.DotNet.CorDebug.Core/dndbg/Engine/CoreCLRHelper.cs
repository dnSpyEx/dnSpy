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
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using dndbg.COM.CorDebug;
using dndbg.COM.MetaHost;
using dnlib.PE;
using dnSpy.Contracts.Utilities;
using dnSpy.Debugger.Shared;

namespace dndbg.Engine {
	readonly struct CoreCLRInfo {
		public int ProcessId { get; }
		public CoreCLRTypeAttachInfo CoreCLRTypeInfo { get; }

		public CoreCLRInfo(int pid, string coreclrFilename, string? version, string dbgShimFilename) {
			ProcessId = pid;
			CoreCLRTypeInfo = new CoreCLRTypeAttachInfo(version, dbgShimFilename, coreclrFilename);
		}
	}

#if DNSPY_COMWRAPPERS
	[System.Runtime.InteropServices.Marshalling.GeneratedComClass]
#endif
	sealed partial class CLRDebuggingLibraryProvider : ICLRDebuggingLibraryProvider2, ICLRDebuggingLibraryProvider3 {
		readonly string coreclrFileName;
		readonly DotNetPathProvider dotNetPathProvider;

		public CLRDebuggingLibraryProvider(string coreclrFileName) {
			this.coreclrFileName = coreclrFileName;
			dotNetPathProvider = new DotNetPathProvider();
		}

		public int ProvideLibrary2(string pwszFileName, int dwTimestamp, int dwSizeOfImage, out IntPtr ppResolvedModulePath) {
			var resultFile = LocateDebuggingLibrary(coreclrFileName, pwszFileName, dwTimestamp, dwSizeOfImage);
			if (resultFile is not null) {
				ppResolvedModulePath = Marshal.StringToCoTaskMemUni(resultFile);
				return 0;
			}

			ppResolvedModulePath = IntPtr.Zero;
			return -1;
		}

		public int ProvideWindowsLibrary(string pwszFileName, string pwszRuntimeModule, LIBRARY_PROVIDER_INDEX_TYPE indexType, int dwTimestamp, int dwSizeOfImage, out IntPtr ppResolvedModulePath) {
			Debug2.Assert(indexType == LIBRARY_PROVIDER_INDEX_TYPE.Identity);
			Debug2.Assert(pwszRuntimeModule == coreclrFileName);

			var resultFile = LocateDebuggingLibrary(pwszRuntimeModule, pwszFileName, dwTimestamp, dwSizeOfImage);
			if (resultFile is not null) {
				ppResolvedModulePath = Marshal.StringToCoTaskMemUni(resultFile);
				return 0;
			}

			ppResolvedModulePath = IntPtr.Zero;
			return -1;
		}

		string? LocateDebuggingLibrary(string clrFileName, string libraryName, int timeStamp, int sizeOfImage) {
			// Check to see if the file is available next to the runtime dll.
			var runtimeDirectory = Path.GetDirectoryName(clrFileName);
			string? defaultFileName = null;
			if (runtimeDirectory is not null) {
				defaultFileName = Path.Combine(runtimeDirectory, libraryName);
				if (File.Exists(defaultFileName) && VerifyPEMatches(defaultFileName, timeStamp, sizeOfImage))
					return defaultFileName;
			}

			// Check if the user has a matching .NET runtime installed, if so, try to load the file from there.
			var clrFileVersion = FileVersionInfo.GetVersionInfo(clrFileName);
			var dotNetVersion = new Version(clrFileVersion.FileMajorPart, clrFileVersion.FileMinorPart, clrFileVersion.FileBuildPart / 100, 0);
			var dotNetPaths = dotNetPathProvider.TryFindExactRuntimePaths(dotNetVersion, IntPtr.Size * 8);
			foreach (string dotNetPath in dotNetPaths) {
				var fileName = Path.Combine(dotNetPath, libraryName);
				if (File.Exists(fileName) && VerifyPEMatches(fileName, timeStamp, sizeOfImage))
					return fileName;
			}

			// Fall back to file path net to the runtime dll
			return defaultFileName;
		}

		static bool VerifyPEMatches(string fileName, int timeStamp, int sizeOfImage) {
			using (var peImage = new PEImage(fileName)) {
				if (peImage.ImageNTHeaders.FileHeader.TimeDateStamp != timeStamp)
					return false;
				if (peImage.ImageNTHeaders.OptionalHeader.SizeOfImage != sizeOfImage)
					return false;

				switch (peImage.ImageNTHeaders.OptionalHeader.Magic) {
				case 0x010B when IntPtr.Size == 4:
				case 0x020B when IntPtr.Size == 8:
					return true;
				default:
					return false;
				}
			}
		}

		// Linux and macOS: libmscordbi and libmscordaccore are next to libcoreclr (the build ID isn't verified)
		public int ProvideUnixLibrary(string pwszFileName, string pwszRuntimeModule, LIBRARY_PROVIDER_INDEX_TYPE indexType, byte[] pbBuildId, int iBuildIdSize, out IntPtr ppResolvedModulePath) {
			foreach (var runtimeModule in new[] { pwszRuntimeModule, coreclrFileName }) {
				var runtimeDirectory = string.IsNullOrEmpty(runtimeModule) ? null : Path.GetDirectoryName(runtimeModule);
				if (runtimeDirectory is null)
					continue;
				var filename = Path.Combine(runtimeDirectory, pwszFileName);
				if (File.Exists(filename)) {
					ppResolvedModulePath = Marshal.StringToCoTaskMemUni(filename);
					return 0;
				}
			}
			ppResolvedModulePath = IntPtr.Zero;
			return -1;
		}
	}

	static class CoreCLRHelper {
		static readonly string dbgshimFilename = FileUtilities.GetNativeDllFilename("dbgshim");
		delegate int GetStartupNotificationEvent(uint debuggeePID, out IntPtr phStartupEvent);
		delegate int CloseCLREnumeration(IntPtr pHandleArray, IntPtr pStringArray, uint dwArrayLength);
		delegate int EnumerateCLRs(uint debuggeePID, out IntPtr ppHandleArrayOut, out IntPtr ppStringArrayOut, out uint pdwArrayLengthOut);
		delegate int CreateVersionStringFromModule(uint pidDebuggee, [MarshalAs(UnmanagedType.LPWStr)] string szModuleName, [MarshalAs(UnmanagedType.LPWStr)] StringBuilder pBuffer, uint cchBuffer, out uint pdwLength);
		// The COM objects are IntPtrs (see ComHelpers), built-in COM marshalling only exists on Windows
		delegate int CreateDebuggingInterfaceFromVersionEx(CorDebugInterfaceVersion iDebuggerVersion, [MarshalAs(UnmanagedType.LPWStr)] string? szDebuggeeVersion, out IntPtr ppCordb);
		delegate int CreateDebuggingInterfaceFromVersion3(CorDebugInterfaceVersion iDebuggerVersion, [MarshalAs(UnmanagedType.LPWStr)] string? szDebuggeeVersion, [MarshalAs(UnmanagedType.LPWStr)] string? szApplicationGroupId, IntPtr pLibraryProvider, out IntPtr ppCordb);
		// These are only used on Linux and macOS (they also exist in the Windows dbgshim.dll)
		unsafe delegate int CreateProcessForLaunch(char* lpCommandLine, int bSuspendProcess, char* lpEnvironment, char* lpCurrentDirectory, out uint pProcessId, out IntPtr pResumeHandle);
		delegate int ResumeProcess(IntPtr hResumeHandle);
		delegate int CloseResumeHandle(IntPtr hResumeHandle);
		delegate int RegisterForRuntimeStartup(uint dwProcessId, IntPtr pfnCallback, IntPtr parameter, out IntPtr ppUnregisterToken);
		delegate int UnregisterForRuntimeStartup(IntPtr pUnregisterToken);

		/// <summary>
		/// Searches for CoreCLR runtimes in a process
		/// </summary>
		/// <param name="pid">Process ID</param>
		/// <param name="runtimePath">Path of CoreCLR.dll or path of the CoreCLR runtime. This is
		/// used to find <c>dbgshim.dll</c> if <paramref name="dbgshimPath"/> is null</param>
		/// <param name="dbgshimPath">Filename of dbgshim.dll or null if we should look in
		/// <paramref name="runtimePath"/></param>
		/// <returns></returns>
		public unsafe static CoreCLRInfo[] GetCoreCLRInfos(int pid, string? runtimePath, string? dbgshimPath) {
			var dbgShimState = GetOrCreateDbgShimState(runtimePath, dbgshimPath);
			if (dbgShimState is null)
				return Array.Empty<CoreCLRInfo>();
			int hr = dbgShimState.EnumerateCLRs!((uint)pid, out var pHandleArray, out var pStringArray, out uint dwArrayLength);
			if (hr < 0 || dwArrayLength == 0)
				return Array.Empty<CoreCLRInfo>();
			try {
				var ary = new CoreCLRInfo[dwArrayLength];
				var psa = (IntPtr*)pStringArray;
				for (int i = 0; i < ary.Length; i++) {
					var version = GetVersionStringFromModule(dbgShimState, (uint)pid, psa[i], out string coreclrFilename);
					ary[i] = new CoreCLRInfo(pid, coreclrFilename, version, dbgShimState.Filename!);
				}

				return ary;
			}
			finally {
				hr = dbgShimState.CloseCLREnumeration!(pHandleArray, pStringArray, dwArrayLength);
				Debug.Assert(hr >= 0);
			}
		}

		static string? GetVersionStringFromModule(DbgShimState dbgShimState, uint pid, IntPtr ps, out string coreclrFilename) {
			var sb = new StringBuilder(0x1000);
			coreclrFilename = Marshal.PtrToStringUni(ps)!;
			int hr = dbgShimState.CreateVersionStringFromModule!(pid, coreclrFilename, sb, (uint)sb.Capacity, out uint verLen);
			if (hr != 0) {
				sb.EnsureCapacity((int)verLen);
				hr = dbgShimState.CreateVersionStringFromModule(pid, coreclrFilename, sb, (uint)sb.Capacity, out verLen);
			}
			return hr < 0 ? null : sb.ToString();
		}

		static List<string> GetDbgShimPaths(string? runtimePath, string? dbgshimPath) {
			var list = new List<string>(3);
			if (File.Exists(dbgshimPath))
				list.Add(dbgshimPath!);
			if (!string2.IsNullOrEmpty(runtimePath)) {
				var dbgshimPathTemp = GetDbgShimPathFromRuntimePath(runtimePath);
				if (File.Exists(dbgshimPathTemp))
					list.Add(dbgshimPathTemp!);
			}
			return list;
		}

		static DbgShimState? GetOrCreateDbgShimState(string? runtimePath, string? dbgshimPath) {
			var paths = GetDbgShimPaths(runtimePath, dbgshimPath);
			DbgShimState? dbgShimState;
			foreach (var path in paths) {
				if (dbgShimStateDict.TryGetValue(path, out dbgShimState))
					return dbgShimState;
			}

			if (paths.Count == 0)
				return null;
			dbgshimPath = paths[0];

			var handle = LoadLibrary(dbgshimPath);
			if (handle == IntPtr.Zero)
				return null;	// eg. it's x86 but we're x64 or vice versa, or it's not a valid PE file

			dbgShimState = new DbgShimState();
			dbgShimState.Filename = dbgshimPath;
			dbgShimState.Handle = handle;
			dbgShimState.GetStartupNotificationEvent = GetDelegate<GetStartupNotificationEvent>(handle, "GetStartupNotificationEvent");
			dbgShimState.CloseCLREnumeration = GetDelegate<CloseCLREnumeration>(handle, "CloseCLREnumeration");
			dbgShimState.EnumerateCLRs = GetDelegate<EnumerateCLRs>(handle, "EnumerateCLRs");
			dbgShimState.CreateVersionStringFromModule = GetDelegate<CreateVersionStringFromModule>(handle, "CreateVersionStringFromModule");
			dbgShimState.CreateDebuggingInterfaceFromVersionEx = GetDelegate<CreateDebuggingInterfaceFromVersionEx>(handle, "CreateDebuggingInterfaceFromVersionEx");
			dbgShimState.CreateDebuggingInterfaceFromVersion3 = GetDelegate<CreateDebuggingInterfaceFromVersion3>(handle, "CreateDebuggingInterfaceFromVersion3");
			dbgShimState.CreateProcessForLaunch = GetDelegate<CreateProcessForLaunch>(handle, "CreateProcessForLaunch");
			dbgShimState.ResumeProcess = GetDelegate<ResumeProcess>(handle, "ResumeProcess");
			dbgShimState.CloseResumeHandle = GetDelegate<CloseResumeHandle>(handle, "CloseResumeHandle");
			dbgShimState.RegisterForRuntimeStartup = GetDelegate<RegisterForRuntimeStartup>(handle, "RegisterForRuntimeStartup");
			dbgShimState.UnregisterForRuntimeStartup = GetDelegate<UnregisterForRuntimeStartup>(handle, "UnregisterForRuntimeStartup");
			if (dbgShimState.GetStartupNotificationEvent is null ||
				dbgShimState.CloseCLREnumeration is null ||
				dbgShimState.EnumerateCLRs is null ||
				dbgShimState.CreateVersionStringFromModule is null ||
				dbgShimState.CreateDebuggingInterfaceFromVersionEx is null) {
				FreeLibrary(handle);
				return null;
			}

			dbgShimStateDict.Add(dbgShimState.Filename, dbgShimState);
			return dbgShimState;
		}
		static readonly Dictionary<string, DbgShimState> dbgShimStateDict = new Dictionary<string, DbgShimState>(StringComparer.OrdinalIgnoreCase);
		sealed class DbgShimState {
			public string? Filename;
			public IntPtr Handle;
			public GetStartupNotificationEvent? GetStartupNotificationEvent;
			public CloseCLREnumeration? CloseCLREnumeration;
			public EnumerateCLRs? EnumerateCLRs;
			public CreateVersionStringFromModule? CreateVersionStringFromModule;
			public CreateDebuggingInterfaceFromVersionEx? CreateDebuggingInterfaceFromVersionEx;
			public CreateDebuggingInterfaceFromVersion3? CreateDebuggingInterfaceFromVersion3;
			public CreateProcessForLaunch? CreateProcessForLaunch;
			public ResumeProcess? ResumeProcess;
			public CloseResumeHandle? CloseResumeHandle;
			public RegisterForRuntimeStartup? RegisterForRuntimeStartup;
			public UnregisterForRuntimeStartup? UnregisterForRuntimeStartup;
		}

		// Windows uses the same flags as dbgshim.dll uses when it loads mscordbi.dll. .NET Framework only runs on Windows.
		static IntPtr LoadLibrary(string filename) {
			if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
				return NativeMethods.LoadLibraryEx(filename, IntPtr.Zero, NativeMethods.LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | NativeMethods.LOAD_LIBRARY_SEARCH_DEFAULT_DIRS);
#if NETFRAMEWORK
			return IntPtr.Zero;
#else
			return NativeLibrary.TryLoad(filename, out var handle) ? handle : IntPtr.Zero;
#endif
		}

		static IntPtr GetProcAddress(IntPtr handle, string name) {
			if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
				return NativeMethods.GetProcAddress(handle, name);
#if NETFRAMEWORK
			return IntPtr.Zero;
#else
			return NativeLibrary.TryGetExport(handle, name, out var address) ? address : IntPtr.Zero;
#endif
		}

		static void FreeLibrary(IntPtr handle) {
			if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
				NativeMethods.FreeLibrary(handle);
#if !NETFRAMEWORK
			else
				NativeLibrary.Free(handle);
#endif
		}

		static T? GetDelegate<T>(IntPtr handle, string funcName) where T : class {
			var addr = GetProcAddress(handle, funcName);
			if (addr == IntPtr.Zero)
				return null;
			return (T)(object)Marshal.GetDelegateForFunctionPointer(addr, typeof(T));
		}

		static string? GetDbgShimPathFromRuntimePath(string path) {
			try {
				return Path.Combine(Path.GetDirectoryName(path)!, dbgshimFilename);
			}
			catch {
			}
			return null;
		}

		static ICorDebug CreateDebuggingInterfaceFromVersion(DbgShimState dbgShimState, string? debuggeeVersion, string coreclrFilename) {
			int hr;
			IntPtr obj;
			const CorDebugInterfaceVersion interfaceVersion = CorDebugInterfaceVersion.CorDebugVersion_4_5;
			if (dbgShimState.CreateDebuggingInterfaceFromVersion3 is not null) {
				var libraryProvider = ComHelpers.GetComPointer<ICLRDebuggingLibraryProvider3>(new CLRDebuggingLibraryProvider(coreclrFilename));
				try {
					hr = dbgShimState.CreateDebuggingInterfaceFromVersion3(interfaceVersion, debuggeeVersion, null, libraryProvider, out obj);
				}
				finally {
					Marshal.Release(libraryProvider);
				}
			}
			else
				hr = dbgShimState.CreateDebuggingInterfaceFromVersionEx!(interfaceVersion, debuggeeVersion, out obj);

			if (hr < 0 || ComHelpers.GetObjectAndRelease<ICorDebug>(obj) is not ICorDebug corDebug)
				throw new Exception($"Could not create a ICorDebug: hr=0x{hr:X8}");
			return corDebug;
		}

		public static ICorDebug? CreateCorDebug(int pid, CoreCLRTypeAttachInfo info, out string coreclrFilename, out string? otherVersion) {
			string? clrPath = info.CoreCLRFilename;
			otherVersion = info.Version;

			if (clrPath is null || otherVersion is null) {
				var infos = GetCoreCLRInfos(pid, runtimePath: null, dbgshimPath: info.DbgShimFilename);
				if (infos.Length != 0) {
					clrPath ??= infos[0].CoreCLRTypeInfo.CoreCLRFilename;
					otherVersion ??= infos[0].CoreCLRTypeInfo.Version;
				}
				else
					throw new ArgumentException("Couldn't find a CoreCLR process");
			}
			coreclrFilename = clrPath ?? throw new ArgumentException($"Couldn't get the CLR path");

			var dbgShimState = GetOrCreateDbgShimState(null, info.DbgShimFilename);
			if (dbgShimState is null)
				return null;
			return CreateDebuggingInterfaceFromVersion(dbgShimState, otherVersion, coreclrFilename);
		}

		public unsafe static DnDebugger CreateDnDebugger(DebugProcessOptions options, CoreCLRTypeDebugInfo info, IntPtr outputHandle, IntPtr errorHandle, Func<bool> keepWaiting, Func<ICorDebug, string, uint, string?, DnDebugger> createDnDebugger) {
			var dbgShimState = GetOrCreateDbgShimState(info.HostFilename, info.DbgShimFilename);
			if (dbgShimState is null)
				throw new Exception($"Could not load {dbgshimFilename}: '{info.DbgShimFilename}' . Make sure you use the {IntPtr.Size * 8}-bit version");
			if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
				return CreateDnDebuggerUnix(dbgShimState, options, info, outputHandle, errorHandle, keepWaiting, createDnDebugger);

			var startupEvent = IntPtr.Zero;
			var hThread = IntPtr.Zero;
			IntPtr pHandleArray = IntPtr.Zero, pStringArray = IntPtr.Zero;
			uint dwArrayLength = 0;

			bool useHost = info.HostFilename is not null;
			var pi = new PROCESS_INFORMATION();
			bool error = true, calledSetEvent = false;
			try {
				bool inheritHandles = options.InheritHandles;
				var dwCreationFlags = options.ProcessCreationFlags ?? DebugProcessOptions.DefaultProcessCreationFlags;
				dwCreationFlags |= ProcessCreationFlags.CREATE_SUSPENDED;
				var si = new STARTUPINFO();
				si.hStdOutput = outputHandle;
				si.hStdError = errorHandle;
				if (si.hStdOutput != IntPtr.Zero || si.hStdError != IntPtr.Zero) {
					si.dwFlags |= STARTUPINFO.STARTF_USESTDHANDLES;
					inheritHandles = true;
				}
				si.cb = (uint)(4 * 1 + IntPtr.Size * 3 + 4 * 8 + 2 * 2 + IntPtr.Size * 4);
				string cmdline;
				if (useHost)
					cmdline = "\"" + info.HostFilename + "\" " + info.HostCommandLine + " \"" + options.Filename + "\"" + (string.IsNullOrEmpty(options.CommandLine) ? string.Empty : " " + options.CommandLine);
				else
					cmdline = "\"" + options.Filename + "\"" + (string.IsNullOrEmpty(options.CommandLine) ? string.Empty : " " + options.CommandLine);
				var env = Win32EnvironmentStringBuilder.CreateEnvironmentUnicodeString(options.Environment!);
				dwCreationFlags |= ProcessCreationFlags.CREATE_UNICODE_ENVIRONMENT;
				var appName = useHost ? info.HostFilename : options.Filename;
				bool b = NativeMethods.CreateProcess(appName ?? string.Empty, cmdline, IntPtr.Zero, IntPtr.Zero,
							inheritHandles, dwCreationFlags, env, options.CurrentDirectory,
							ref si, out pi);
				hThread = pi.hThread;
				if (!b)
					throw new Exception($"Could not execute '{options.Filename}'");

				int hr = dbgShimState.GetStartupNotificationEvent!(pi.dwProcessId, out startupEvent);
				if (hr < 0)
					throw new Exception($"GetStartupNotificationEvent failed: 0x{hr:X8}");

				NativeMethods.ResumeThread(hThread);

				uint WAIT_MS = (uint)info.ConnectionTimeout.TotalMilliseconds;
				for (;;) {
					uint res = NativeMethods.WaitForSingleObject(startupEvent, WAIT_MS);
					if (res == 0)
						break;

					if (res == NativeMethods.WAIT_FAILED)
						throw new Exception($"Error waiting for startup event: 0x{Marshal.GetLastWin32Error():X8}");
					if (res == NativeMethods.WAIT_TIMEOUT) {
						if (keepWaiting())
							continue;
						throw new TimeoutException("Waiting for CoreCLR timed out. Debug 32-bit .NET apps with 32-bit dnSpy (dnSpy-x86.exe), and 64-bit .NET apps with 64-bit dnSpy (dnSpy.exe).");
					}
					Debug.Fail($"Unknown result from WaitForMultipleObjects: 0x{res:X8}");
					throw new Exception("Error waiting for startup event");
				}

				hr = dbgShimState.EnumerateCLRs!(pi.dwProcessId, out pHandleArray, out pStringArray, out dwArrayLength);
				if (hr < 0 || dwArrayLength == 0) {
					// CoreCLR doesn't give us a good error code if we try to debug a .NET app
					// with an incompatible bitness:
					//		x86 tries to debug x64: hr == 0x8007012B (ERROR_PARTIAL_COPY)
					//		x64 tries to debug x86: hr == 0x00000000 && dwArrayLength == 0x00000000
					if (IntPtr.Size == 4 && (uint)hr == 0x8007012B)
						throw new StartDebuggerException(StartDebuggerError.UnsupportedBitness);
					if (IntPtr.Size == 8 && hr == 0 && dwArrayLength == 0)
						throw new StartDebuggerException(StartDebuggerError.UnsupportedBitness);
					throw new Exception("Process started but no CoreCLR found");
				}
				var psa = (IntPtr*)pStringArray;
				var pha = (IntPtr*)pHandleArray;
				const int index = 0;
				var version = GetVersionStringFromModule(dbgShimState, pi.dwProcessId, psa[index], out string coreclrFilename);
				var corDebug = CreateDebuggingInterfaceFromVersion(dbgShimState, version, coreclrFilename);
				var dbg = createDnDebugger(corDebug, coreclrFilename, pi.dwProcessId, version);
				for (uint i = 0; i < dwArrayLength; i++)
					NativeMethods.SetEvent(pha[i]);
				calledSetEvent = true;
				error = false;
				return dbg;
			}
			finally {
				if (!calledSetEvent && pHandleArray != IntPtr.Zero && dwArrayLength != 0) {
					var pha = (IntPtr*)pHandleArray;
					for (uint i = 0; i < dwArrayLength; i++)
						NativeMethods.SetEvent(pha[i]);
				}
				if (startupEvent != IntPtr.Zero)
					NativeMethods.CloseHandle(startupEvent);
				if (hThread != IntPtr.Zero)
					NativeMethods.CloseHandle(hThread);
				if (pHandleArray != IntPtr.Zero)
					dbgShimState.CloseCLREnumeration!(pHandleArray, pStringArray, dwArrayLength);
				if (error)
					NativeMethods.TerminateProcess(pi.hProcess, uint.MaxValue);
				if (pi.hProcess != IntPtr.Zero)
					NativeMethods.CloseHandle(pi.hProcess);
			}
		}
		static string GetCommandLine(DebugProcessOptions options, CoreCLRTypeDebugInfo info) {
			if (info.HostFilename is not null)
				return "\"" + info.HostFilename + "\" " + info.HostCommandLine + " \"" + options.Filename + "\"" + (string.IsNullOrEmpty(options.CommandLine) ? string.Empty : " " + options.CommandLine);
			return "\"" + options.Filename + "\"" + (string.IsNullOrEmpty(options.CommandLine) ? string.Empty : " " + options.CommandLine);
		}

		// Linux and macOS: dbgshim starts the process (suspended) and calls RuntimeStartupCallback() when the runtime
		// has started. The runtime waits until the callback returns so the debugger attaches before any managed code
		// runs, like the startup event that the Windows code waits for.
		sealed class RuntimeStartupState {
			public readonly ManualResetEventSlim Started = new ManualResetEventSlim();
			public readonly ManualResetEventSlim Attached = new ManualResetEventSlim();
			public IntPtr CorDebug;
			public int HResult;
		}

		delegate void RuntimeStartupCallbackDelegate(IntPtr pCordb, IntPtr parameter, int hr);
		// Not collected, native code calls it
		static readonly RuntimeStartupCallbackDelegate runtimeStartupCallback = RuntimeStartupCallback;

		static void RuntimeStartupCallback(IntPtr pCordb, IntPtr parameter, int hr) {
			if (GCHandle.FromIntPtr(parameter).Target is not RuntimeStartupState state)
				return;
			if (pCordb != IntPtr.Zero)
				Marshal.AddRef(pCordb);
			state.CorDebug = pCordb;
			state.HResult = hr;
			state.Started.Set();
			state.Attached.Wait();
		}

		// CreateProcessForLaunch() has no stdout/stderr parameters, the child process inherits the debugger's file
		// descriptors 1 and 2 when it's forked. They're temporarily replaced with the pipes while the process is
		// created. Anything the debugger writes to stdout/stderr at the same time goes to the debuggee's pipes.
		static readonly object stdHandlesLock = new object();
		const string libc = "libc";
		[DllImport(libc, SetLastError = true)]
		static extern int dup(int oldfd);
		[DllImport(libc, SetLastError = true)]
		static extern int dup2(int oldfd, int newfd);
		[DllImport(libc, SetLastError = true)]
		static extern int close(int fd);

		readonly struct StdHandlesRedirector : IDisposable {
			readonly int savedOutput, savedError;

			public StdHandlesRedirector(IntPtr outputHandle, IntPtr errorHandle) {
				savedOutput = Redirect(outputHandle, 1);
				savedError = Redirect(errorHandle, 2);
			}

			static int Redirect(IntPtr handle, int fd) {
				if (handle == IntPtr.Zero)
					return -1;
				Console.Out.Flush();
				Console.Error.Flush();
				int saved = dup(fd);
				if (saved < 0)
					throw new Exception($"dup({fd}) failed: errno {Marshal.GetLastWin32Error()}");
				if (dup2((int)handle, fd) < 0) {
					int errno = Marshal.GetLastWin32Error();
					close(saved);
					throw new Exception($"dup2({fd}) failed: errno {errno}");
				}
				return saved;
			}

			static void Restore(int saved, int fd) {
				if (saved < 0)
					return;
				dup2(saved, fd);
				close(saved);
			}

			public void Dispose() {
				Restore(savedOutput, 1);
				Restore(savedError, 2);
			}
		}

		unsafe static DnDebugger CreateDnDebuggerUnix(DbgShimState dbgShimState, DebugProcessOptions options, CoreCLRTypeDebugInfo info, IntPtr outputHandle, IntPtr errorHandle, Func<bool> keepWaiting, Func<ICorDebug, string, uint, string?, DnDebugger> createDnDebugger) {
			if (dbgShimState.CreateProcessForLaunch is null || dbgShimState.ResumeProcess is null || dbgShimState.CloseResumeHandle is null ||
				dbgShimState.RegisterForRuntimeStartup is null || dbgShimState.UnregisterForRuntimeStartup is null)
				throw new Exception($"{dbgShimState.Filename} doesn't export CreateProcessForLaunch() and RegisterForRuntimeStartup()");

			var cmdline = GetCommandLine(options, info);
			var env = options.Environment is null ? null : Win32EnvironmentStringBuilder.CreateEnvironmentUnicodeString(options.Environment);
			var state = new RuntimeStartupState();
			var stateHandle = GCHandle.Alloc(state);
			IntPtr resumeHandle = IntPtr.Zero, unregisterToken = IntPtr.Zero;
			uint pid = 0;
			bool error = true;
			try {
				int hr;
				fixed (char* pCmdline = cmdline)
				fixed (char* pEnv = env)
				fixed (char* pCurrentDirectory = options.CurrentDirectory) {
					lock (stdHandlesLock) {
						using (new StdHandlesRedirector(outputHandle, errorHandle))
							hr = dbgShimState.CreateProcessForLaunch(pCmdline, 1, pEnv, pCurrentDirectory, out pid, out resumeHandle);
					}
				}
				if (hr < 0)
					throw new Exception($"Could not execute '{options.Filename}': 0x{hr:X8}");
				hr = dbgShimState.RegisterForRuntimeStartup(pid, Marshal.GetFunctionPointerForDelegate(runtimeStartupCallback), GCHandle.ToIntPtr(stateHandle), out unregisterToken);
				if (hr < 0)
					throw new Exception($"RegisterForRuntimeStartup failed: 0x{hr:X8}");
				hr = dbgShimState.ResumeProcess(resumeHandle);
				if (hr < 0)
					throw new Exception($"ResumeProcess failed: 0x{hr:X8}");

				var timeout = info.ConnectionTimeout > TimeSpan.Zero ? info.ConnectionTimeout : TimeSpan.FromSeconds(10);
				while (!state.Started.Wait(timeout)) {
					if (!keepWaiting())
						throw new TimeoutException("Waiting for CoreCLR timed out");
				}
				if (state.HResult < 0 || state.CorDebug == IntPtr.Zero)
					throw new Exception($"Could not start debugging the process: 0x{state.HResult:X8}");
				var corDebug = ComHelpers.GetObjectAndRelease<ICorDebug>(state.CorDebug)!;
				state.CorDebug = IntPtr.Zero;

				var infos = GetCoreCLRInfos((int)pid, runtimePath: null, dbgShimState.Filename);
				if (infos.Length == 0)
					throw new Exception("Process started but no CoreCLR found");
				var coreclrInfo = infos[0].CoreCLRTypeInfo;
				var dbg = createDnDebugger(corDebug, coreclrInfo.CoreCLRFilename!, pid, coreclrInfo.Version);
				error = false;
				return dbg;
			}
			finally {
				// Let the runtime continue
				state.Attached.Set();
				if (state.CorDebug != IntPtr.Zero)
					Marshal.Release(state.CorDebug);
				if (unregisterToken != IntPtr.Zero)
					dbgShimState.UnregisterForRuntimeStartup(unregisterToken);
				if (resumeHandle != IntPtr.Zero)
					dbgShimState.CloseResumeHandle(resumeHandle);
				if (error && pid != 0) {
					try {
						using (var process = Process.GetProcessById((int)pid))
							process.Kill();
					}
					catch {
					}
				}
				// The callback could still be called if it timed out, then the handle is leaked
				if (state.Started.IsSet)
					stateHandle.Free();
			}
		}
	}
}
