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

#nullable disable
using System;
using System.Runtime.InteropServices;
#if DNSPY_COMWRAPPERS
using System.Runtime.InteropServices.Marshalling;
#endif
using System.Security;
using System.Text;
using dndbg.Engine;

#pragma warning disable CS0108 // Member hides inherited member; missing new keyword
#pragma warning disable CS0649
namespace dndbg.COM.CorDebug {
	enum CorDebugInterfaceVersion {
		CorDebugInvalidVersion = 0,
		CorDebugVersion_1_0 = CorDebugInvalidVersion + 1,

		ver_ICorDebugManagedCallback = CorDebugVersion_1_0,
		ver_ICorDebugUnmanagedCallback = CorDebugVersion_1_0,
		ver_ICorDebug = CorDebugVersion_1_0,
		ver_ICorDebugController = CorDebugVersion_1_0,
		ver_ICorDebugAppDomain = CorDebugVersion_1_0,
		ver_ICorDebugAssembly = CorDebugVersion_1_0,
		ver_ICorDebugProcess = CorDebugVersion_1_0,
		ver_ICorDebugBreakpoint = CorDebugVersion_1_0,
		ver_ICorDebugFunctionBreakpoint = CorDebugVersion_1_0,
		ver_ICorDebugModuleBreakpoint = CorDebugVersion_1_0,
		ver_ICorDebugValueBreakpoint = CorDebugVersion_1_0,
		ver_ICorDebugStepper = CorDebugVersion_1_0,
		ver_ICorDebugRegisterSet = CorDebugVersion_1_0,
		ver_ICorDebugThread = CorDebugVersion_1_0,
		ver_ICorDebugChain = CorDebugVersion_1_0,
		ver_ICorDebugFrame = CorDebugVersion_1_0,
		ver_ICorDebugILFrame = CorDebugVersion_1_0,
		ver_ICorDebugNativeFrame = CorDebugVersion_1_0,
		ver_ICorDebugModule = CorDebugVersion_1_0,
		ver_ICorDebugFunction = CorDebugVersion_1_0,
		ver_ICorDebugCode = CorDebugVersion_1_0,
		ver_ICorDebugClass = CorDebugVersion_1_0,
		ver_ICorDebugEval = CorDebugVersion_1_0,
		ver_ICorDebugValue = CorDebugVersion_1_0,
		ver_ICorDebugGenericValue = CorDebugVersion_1_0,
		ver_ICorDebugReferenceValue = CorDebugVersion_1_0,
		ver_ICorDebugHeapValue = CorDebugVersion_1_0,
		ver_ICorDebugObjectValue = CorDebugVersion_1_0,
		ver_ICorDebugBoxValue = CorDebugVersion_1_0,
		ver_ICorDebugStringValue = CorDebugVersion_1_0,
		ver_ICorDebugArrayValue = CorDebugVersion_1_0,
		ver_ICorDebugContext = CorDebugVersion_1_0,
		ver_ICorDebugEnum = CorDebugVersion_1_0,
		ver_ICorDebugObjectEnum = CorDebugVersion_1_0,
		ver_ICorDebugBreakpointEnum = CorDebugVersion_1_0,
		ver_ICorDebugStepperEnum = CorDebugVersion_1_0,
		ver_ICorDebugProcessEnum = CorDebugVersion_1_0,
		ver_ICorDebugThreadEnum = CorDebugVersion_1_0,
		ver_ICorDebugFrameEnum = CorDebugVersion_1_0,
		ver_ICorDebugChainEnum = CorDebugVersion_1_0,
		ver_ICorDebugModuleEnum = CorDebugVersion_1_0,
		ver_ICorDebugValueEnum = CorDebugVersion_1_0,
		ver_ICorDebugCodeEnum = CorDebugVersion_1_0,
		ver_ICorDebugTypeEnum = CorDebugVersion_1_0,
		ver_ICorDebugErrorInfoEnum = CorDebugVersion_1_0,
		ver_ICorDebugAppDomainEnum = CorDebugVersion_1_0,
		ver_ICorDebugAssemblyEnum = CorDebugVersion_1_0,
		ver_ICorDebugEditAndContinueErrorInfo
										  = CorDebugVersion_1_0,
		ver_ICorDebugEditAndContinueSnapshot
										  = CorDebugVersion_1_0,

		CorDebugVersion_1_1 = CorDebugVersion_1_0 + 1,
		// No interface definitions in version 1.1.

		CorDebugVersion_2_0 = CorDebugVersion_1_1 + 1,

		ver_ICorDebugManagedCallback2 = CorDebugVersion_2_0,
		ver_ICorDebugAppDomain2 = CorDebugVersion_2_0,
		ver_ICorDebugProcess2 = CorDebugVersion_2_0,
		ver_ICorDebugStepper2 = CorDebugVersion_2_0,
		ver_ICorDebugRegisterSet2 = CorDebugVersion_2_0,
		ver_ICorDebugThread2 = CorDebugVersion_2_0,
		ver_ICorDebugILFrame2 = CorDebugVersion_2_0,
		ver_ICorDebugModule2 = CorDebugVersion_2_0,
		ver_ICorDebugFunction2 = CorDebugVersion_2_0,
		ver_ICorDebugCode2 = CorDebugVersion_2_0,
		ver_ICorDebugClass2 = CorDebugVersion_2_0,
		ver_ICorDebugValue2 = CorDebugVersion_2_0,
		ver_ICorDebugEval2 = CorDebugVersion_2_0,
		ver_ICorDebugObjectValue2 = CorDebugVersion_2_0,

		// CLR v4 - next major CLR version after CLR v2
		// Includes Silverlight 4
		CorDebugVersion_4_0 = CorDebugVersion_2_0 + 1,

		ver_ICorDebugThread3 = CorDebugVersion_4_0,
		ver_ICorDebugThread4 = CorDebugVersion_4_0,
		ver_ICorDebugStackWalk = CorDebugVersion_4_0,
		ver_ICorDebugNativeFrame2 = CorDebugVersion_4_0,
		ver_ICorDebugInternalFrame2 = CorDebugVersion_4_0,
		ver_ICorDebugRuntimeUnwindableFrame = CorDebugVersion_4_0,
		ver_ICorDebugHeapValue3 = CorDebugVersion_4_0,
		ver_ICorDebugBlockingObjectEnum = CorDebugVersion_4_0,
		ver_ICorDebugValue3 = CorDebugVersion_4_0,

		CorDebugVersion_4_5 = CorDebugVersion_4_0 + 1,

		ver_ICorDebugComObjectValue = CorDebugVersion_4_5,
		ver_ICorDebugAppDomain3 = CorDebugVersion_4_5,
		ver_ICorDebugCode3 = CorDebugVersion_4_5,
		ver_ICorDebugILFrame3 = CorDebugVersion_4_5,

		CorDebugLatestVersion = CorDebugVersion_4_5
	}
	enum CorElementType : uint {
		End			= 0x00,
		Void		= 0x01,
		Boolean		= 0x02,
		Char		= 0x03,
		I1			= 0x04,
		U1 			= 0x05,
		I2 			= 0x06,
		U2 			= 0x07,
		I4 			= 0x08,
		U4			= 0x09,
		I8			= 0x0A,
		U8			= 0x0B,
		R4			= 0x0C,
		R8			= 0x0D,
		String		= 0x0E,
		Ptr			= 0x0F,
		ByRef		= 0x10,
		ValueType	= 0x11,
		Class		= 0x12,
		Var			= 0x13,
		Array		= 0x14,
		GenericInst	= 0x15,
		TypedByRef	= 0x16,
		ValueArray	= 0x17,
		I			= 0x18,
		U			= 0x19,
		R			= 0x1A,
		FnPtr		= 0x1B,
		Object		= 0x1C,
		SZArray		= 0x1D,
		MVar		= 0x1E,
		CModReqd	= 0x1F,
		CModOpt		= 0x20,
		Internal	= 0x21,
		Module		= 0x3F,
		Sentinel	= 0x41,
		Pinned		= 0x45,
	}
	struct CodeChunkInfo {
		public ulong StartAddr;
		public uint Length;
		uint pad;
	};
	struct ILToNativeMap {
		public uint ilOffset;
		public uint nativeStartOffset;
		public uint nativeEndOffset;
	}
	enum CorDebugIlToNativeMappingTypes {
		NO_MAPPING = -1,
		PROLOG     = -2,
		EPILOG     = -3
	}
	[StructLayout(LayoutKind.Sequential)]
	struct CorDebugExceptionObjectStackFrame {
		// ICorDebugModule (blittable so the source generated COM interfaces can use it)
		public IntPtr pModule;
		public ulong ip;
		public uint methodDef;
		// BOOL
		public int isLastForeignExceptionFrame;
	}
	enum CorDebugJITCompilerFlags : uint {
		CORDEBUG_JIT_DEFAULT = 0x1,
		CORDEBUG_JIT_DISABLE_OPTIMIZATION = 0x3,
		CORDEBUG_JIT_ENABLE_ENC = 0x7
	}
	struct PROCESS_INFORMATION {
		public IntPtr hProcess;
		public IntPtr hThread;
		public uint dwProcessId;
		public uint dwThreadId;
	}
	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	struct STARTUPINFO {
		public const uint STARTF_USESTDHANDLES = 0x00000100;
		public uint cb;
		// LPWSTR, they're IntPtr so the struct is blittable
		public IntPtr lpReserved;
		public IntPtr lpDesktop;
		public IntPtr lpTitle;
		public uint dwX;
		public uint dwY;
		public uint dwXSize;
		public uint dwYSize;
		public uint dwXCountChars;
		public uint dwYCountChars;
		public uint dwFillAttribute;
		public uint dwFlags;
		public ushort wShowWindow;
		public ushort cbReserved2;
		public IntPtr lpReserved2;
		public IntPtr hStdInput;
		public IntPtr hStdOutput;
		public IntPtr hStdError;
	}
	struct COR_HEAPINFO {
		public int areGCStructuresValid;
		public uint pointerSize;
		public uint numHeaps;
		public int concurrent;
		public CorDebugGCType gcType;
	}
	struct COR_IL_MAP {
		public uint oldOffset;
		public uint newOffset;
		public int fAccurate;
	}
	struct COR_VERSION {
		public uint dwMajor;
		public uint dwMinor;
		public uint dwBuild;
		public uint dwSubBuild;
	}
	struct FILETIME {
		public uint dwLowDateTime;
		public uint dwHighDateTime;
	}
	struct LARGE_INTEGER {
		public long QuadPart;
	}
	struct SECURITY_ATTRIBUTES {
		public uint nLength;
		public IntPtr lpSecurityDescriptor;
		public int bInheritHandle;
	}
	struct ULARGE_INTEGER {
		public ulong QuadPart;
	}
	struct COR_ARRAY_LAYOUT {
		public COR_TYPEID componentID;
		public CorElementType componentType;
		public uint firstElementOffset;
		public uint elementSize;
		public uint countOffset;
		public uint rankSize;
		public uint numRanks;
		public uint rankOffset;
	}
	struct COR_FIELD {
		public uint token;
		public uint offset;
		public COR_TYPEID id;
		public CorElementType fieldType;
	}
	struct COR_TYPE_LAYOUT {
		public COR_TYPEID parentID;
		public uint objectSize;
		public uint numFields;
		public uint boxOffset;
		public CorElementType type;
	}
	struct COR_TYPEID {
		public ulong token1;
		public ulong token2;
	}
	[Flags]
	enum CorDebugChainReason {
		CHAIN_NONE,
		CHAIN_CLASS_INIT,
		CHAIN_EXCEPTION_FILTER,
		CHAIN_SECURITY = 4,
		CHAIN_CONTEXT_POLICY = 8,
		CHAIN_INTERCEPTION = 16,
		CHAIN_PROCESS_START = 32,
		CHAIN_THREAD_START = 64,
		CHAIN_ENTER_MANAGED = 128,
		CHAIN_ENTER_UNMANAGED = 256,
		CHAIN_DEBUGGER_EVAL = 512,
		CHAIN_CONTEXT_SWITCH = 1024,
		CHAIN_FUNC_EVAL = 2048
	}
	enum CorDebugCodeInvokeKind {
		CODE_INVOKE_KIND_NONE,
		CODE_INVOKE_KIND_RETURN,
		CODE_INVOKE_KIND_TAILCALL
	}
	enum CorDebugCodeInvokePurpose {
		CODE_INVOKE_PURPOSE_NONE,
		CODE_INVOKE_PURPOSE_NATIVE_TO_MANAGED_TRANSITION,
		CODE_INVOKE_PURPOSE_CLASS_INIT,
		CODE_INVOKE_PURPOSE_INTERFACE_DISPATCH
	}
	enum CorDebugCreateProcessFlags {
		DEBUG_NO_SPECIAL_OPTIONS
	}
	enum CorDebugDebugEventKind {
		DEBUG_EVENT_KIND_MODULE_LOADED = 1,
		DEBUG_EVENT_KIND_MODULE_UNLOADED,
		DEBUG_EVENT_KIND_MANAGED_EXCEPTION_FIRST_CHANCE,
		DEBUG_EVENT_KIND_MANAGED_EXCEPTION_USER_FIRST_CHANCE,
		DEBUG_EVENT_KIND_MANAGED_EXCEPTION_CATCH_HANDLER_FOUND,
		DEBUG_EVENT_KIND_MANAGED_EXCEPTION_UNHANDLED
	}
	enum CorDebugExceptionCallbackType {
		DEBUG_EXCEPTION_FIRST_CHANCE = 1,
		DEBUG_EXCEPTION_USER_FIRST_CHANCE,
		DEBUG_EXCEPTION_CATCH_HANDLER_FOUND,
		DEBUG_EXCEPTION_UNHANDLED
	}
	enum CorDebugExceptionFlags : uint {
		DEBUG_EXCEPTION_NONE,
		DEBUG_EXCEPTION_CAN_BE_INTERCEPTED
	}
	enum CorDebugExceptionUnwindCallbackType {
		DEBUG_EXCEPTION_UNWIND_BEGIN = 1,
		DEBUG_EXCEPTION_INTERCEPTED
	}
	enum CorDebugGCType {
		CorDebugWorkstationGC,
		CorDebugServerGC
	}
	enum CorDebugHandleType {
		HANDLE_STRONG = 1,
		HANDLE_WEAK_TRACK_RESURRECTION
	}
	enum CorDebugIntercept {
		INTERCEPT_NONE,
		INTERCEPT_CLASS_INIT,
		INTERCEPT_EXCEPTION_FILTER,
		INTERCEPT_SECURITY = 4,
		INTERCEPT_CONTEXT_POLICY = 8,
		INTERCEPT_INTERCEPTION = 16,
		INTERCEPT_ALL = 65535
	}
	enum CorDebugInternalFrameType {
		STUBFRAME_NONE,
		STUBFRAME_M2U,
		STUBFRAME_U2M,
		STUBFRAME_APPDOMAIN_TRANSITION,
		STUBFRAME_LIGHTWEIGHT_FUNCTION,
		STUBFRAME_FUNC_EVAL,
		STUBFRAME_INTERNALCALL,
		STUBFRAME_CLASS_INIT,
		STUBFRAME_EXCEPTION,
		STUBFRAME_SECURITY,
		STUBFRAME_JIT_COMPILATION
	}
	[Flags]
	enum CorDebugMappingResult {
		MAPPING_PROLOG = 1,
		MAPPING_EPILOG,
		MAPPING_NO_INFO = 4,
		MAPPING_UNMAPPED_ADDRESS = 8,
		MAPPING_EXACT = 16,
		MAPPING_APPROXIMATE = 32
	}
	[Flags]
	enum CorDebugMDAFlags {
		MDA_FLAG_SLIP = 2
	}
	enum CorDebugNGENPolicy {
		DISABLE_LOCAL_NIC = 1
	}
	enum CorDebugPlatform {
		CORDB_PLATFORM_WINDOWS_X86,
		CORDB_PLATFORM_WINDOWS_AMD64,
		CORDB_PLATFORM_WINDOWS_IA64,
		CORDB_PLATFORM_MAC_PPC,
		CORDB_PLATFORM_MAC_X86,
		CORDB_PLATFORM_WINDOWS_ARM,
		CORDB_PLATFORM_MAC_AMD64,
		CORDB_PLATFORM_WINDOWS_ARM64
	}
	enum CorDebugRecordFormat {
		FORMAT_WINDOWS_EXCEPTIONRECORD32 = 1,
		FORMAT_WINDOWS_EXCEPTIONRECORD64
	}
	enum CorDebugRegister {
		REGISTER_INSTRUCTION_POINTER,
		REGISTER_STACK_POINTER,
		REGISTER_FRAME_POINTER,
		REGISTER_X86_EIP = 0,
		REGISTER_X86_ESP,
		REGISTER_X86_EBP,
		REGISTER_X86_EAX,
		REGISTER_X86_ECX,
		REGISTER_X86_EDX,
		REGISTER_X86_EBX,
		REGISTER_X86_ESI,
		REGISTER_X86_EDI,
		REGISTER_X86_FPSTACK_0,
		REGISTER_X86_FPSTACK_1,
		REGISTER_X86_FPSTACK_2,
		REGISTER_X86_FPSTACK_3,
		REGISTER_X86_FPSTACK_4,
		REGISTER_X86_FPSTACK_5,
		REGISTER_X86_FPSTACK_6,
		REGISTER_X86_FPSTACK_7,
		REGISTER_AMD64_RIP = 0,
		REGISTER_AMD64_RSP,
		REGISTER_AMD64_RBP,
		REGISTER_AMD64_RAX,
		REGISTER_AMD64_RCX,
		REGISTER_AMD64_RDX,
		REGISTER_AMD64_RBX,
		REGISTER_AMD64_RSI,
		REGISTER_AMD64_RDI,
		REGISTER_AMD64_R8,
		REGISTER_AMD64_R9,
		REGISTER_AMD64_R10,
		REGISTER_AMD64_R11,
		REGISTER_AMD64_R12,
		REGISTER_AMD64_R13,
		REGISTER_AMD64_R14,
		REGISTER_AMD64_R15,
		REGISTER_AMD64_XMM0,
		REGISTER_AMD64_XMM1,
		REGISTER_AMD64_XMM2,
		REGISTER_AMD64_XMM3,
		REGISTER_AMD64_XMM4,
		REGISTER_AMD64_XMM5,
		REGISTER_AMD64_XMM6,
		REGISTER_AMD64_XMM7,
		REGISTER_AMD64_XMM8,
		REGISTER_AMD64_XMM9,
		REGISTER_AMD64_XMM10,
		REGISTER_AMD64_XMM11,
		REGISTER_AMD64_XMM12,
		REGISTER_AMD64_XMM13,
		REGISTER_AMD64_XMM14,
		REGISTER_AMD64_XMM15,
		REGISTER_IA64_BSP = 2,
		REGISTER_IA64_R0,
		REGISTER_IA64_F0 = 131,
		REGISTER_ARM_PC = 0,
		REGISTER_ARM_SP,
		REGISTER_ARM_R0,
		REGISTER_ARM_R1,
		REGISTER_ARM_R2,
		REGISTER_ARM_R3,
		REGISTER_ARM_R4,
		REGISTER_ARM_R5,
		REGISTER_ARM_R6,
		REGISTER_ARM_R7,
		REGISTER_ARM_R8,
		REGISTER_ARM_R9,
		REGISTER_ARM_R10,
		REGISTER_ARM_R11,
		REGISTER_ARM_R12,
		REGISTER_ARM_LR,
		REGISTER_ARM64_PC = 0,
		REGISTER_ARM64_SP,
		REGISTER_ARM64_FP,
		REGISTER_ARM64_X0,
		REGISTER_ARM64_X1,
		REGISTER_ARM64_X2,
		REGISTER_ARM64_X3,
		REGISTER_ARM64_X4,
		REGISTER_ARM64_X5,
		REGISTER_ARM64_X6,
		REGISTER_ARM64_X7,
		REGISTER_ARM64_X8,
		REGISTER_ARM64_X9,
		REGISTER_ARM64_X10,
		REGISTER_ARM64_X11,
		REGISTER_ARM64_X12,
		REGISTER_ARM64_X13,
		REGISTER_ARM64_X14,
		REGISTER_ARM64_X15,
		REGISTER_ARM64_X16,
		REGISTER_ARM64_X17,
		REGISTER_ARM64_X18,
		REGISTER_ARM64_X19,
		REGISTER_ARM64_X20,
		REGISTER_ARM64_X21,
		REGISTER_ARM64_X22,
		REGISTER_ARM64_X23,
		REGISTER_ARM64_X24,
		REGISTER_ARM64_X25,
		REGISTER_ARM64_X26,
		REGISTER_ARM64_X27,
		REGISTER_ARM64_X28,
		REGISTER_ARM64_LR
	}
	enum CorDebugSetContextFlag {
		SET_CONTEXT_FLAG_ACTIVE_FRAME = 1,
		SET_CONTEXT_FLAG_UNWIND_FRAME
	}
	enum CorDebugStateChange {
		PROCESS_RUNNING = 1,
		FLUSH_ALL
	}
	enum CorDebugStepReason {
		STEP_NORMAL,
		STEP_RETURN,
		STEP_CALL,
		STEP_EXCEPTION_FILTER,
		STEP_EXCEPTION_HANDLER,
		STEP_INTERCEPT,
		STEP_EXIT
	}
	enum CorDebugThreadState {
		THREAD_RUN,
		THREAD_SUSPEND
	}
	enum CorDebugUnmappedStop {
		STOP_NONE,
		STOP_PROLOG,
		STOP_EPILOG,
		STOP_NO_MAPPING_INFO = 4,
		STOP_OTHER_UNMAPPED = 8,
		STOP_UNMANAGED = 16,
		STOP_ALL = 65535
	}
	[Flags]
	enum CorDebugUserState {
		USER_STOP_REQUESTED = 1,
		USER_SUSPEND_REQUESTED,
		USER_BACKGROUND = 4,
		USER_UNSTARTED = 8,
		USER_STOPPED = 16,
		USER_WAIT_SLEEP_JOIN = 32,
		USER_SUSPENDED = 64,
		USER_UNSAFE_POINT = 128,
		USER_THREADPOOL = 256
	}
	enum CorGCReferenceType {
		CorHandleStrong = 1,
		CorHandleStrongPinning,
		CorHandleWeakShort = 4,
		CorHandleWeakLong = 8,
		CorHandleWeakRefCount = 16,
		CorHandleStrongRefCount = 32,
		CorHandleStrongDependent = 64,
		CorHandleStrongAsyncPinned = 128,
		CorHandleStrongSizedByref = 256,
		CorHandleWeakWinRT = 512,
		CorReferenceStack = -2147483647,
		CorReferenceFinalizer = 80000002,
		CorHandleStrongOnly = 483,
		CorHandleWeakOnly = 540,
		CorHandleAll = 2147483647
	}
	[Guid("3D6F5F61-7538-11D3-8D5B-00104B35E7EF")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebug {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebug {
#endif
		void Initialize();
		[PreserveSig]
		int Terminate();
		void SetManagedHandler(ICorDebugManagedCallback pCallback);
		void SetUnmanagedHandler(ICorDebugUnmanagedCallback pCallback);
		void CreateProcess([MarshalAs(UnmanagedType.LPWStr)] string lpApplicationName, [MarshalAs(UnmanagedType.LPWStr)] string lpCommandLine, IntPtr lpProcessAttributes, IntPtr lpThreadAttributes, int bInheritHandles, ProcessCreationFlags dwCreationFlags, string lpEnvironment, [MarshalAs(UnmanagedType.LPWStr)] string lpCurrentDirectory, ref STARTUPINFO lpStartupInfo, ref PROCESS_INFORMATION lpProcessInformation, CorDebugCreateProcessFlags debuggingFlags, out ICorDebugProcess ppProcess);
		void DebugActiveProcess(int id, int win32Attach, out ICorDebugProcess ppProcess);
		void EnumerateProcesses(out ICorDebugProcessEnum ppProcess);
		void GetProcess(uint dwProcessId, out ICorDebugProcess ppProcess);
		void CanLaunchOrAttach(uint dwProcessId, int win32DebuggingEnabled);
	}
	[Guid("ECCCCF2E-B286-4B3E-A983-860A8793D105")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebug2 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebug2 {
#endif
	}
	[Guid("3D6F5F63-7538-11D3-8D5B-00104B35E7EF")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	unsafe partial interface ICorDebugAppDomain : ICorDebugController {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	unsafe partial interface ICorDebugAppDomain : ICorDebugController {
#endif
#if !DNSPY_COMWRAPPERS
		[PreserveSig]
		int Stop(uint dwTimeoutIgnored);
		[PreserveSig]
		int Continue(int fIsOutOfBand);
		[PreserveSig]
		int IsRunning(out int pbRunning);
		[PreserveSig]
		int HasQueuedCallbacks(ICorDebugThread pThread, out int pbQueued);
		[PreserveSig]
		int EnumerateThreads(out ICorDebugThreadEnum ppThreads);
		[PreserveSig]
		int SetAllThreadsDebugState(CorDebugThreadState state, ICorDebugThread pExceptThisThread);
		[PreserveSig]
		int Detach();
		[PreserveSig]
		int Terminate(uint exitCode);
		void CanCommitChanges(uint cSnapshots, ref ICorDebugEditAndContinueSnapshot pSnapshots, out ICorDebugErrorInfoEnum pError);
		void CommitChanges(uint cSnapshots, ref ICorDebugEditAndContinueSnapshot pSnapshots, out ICorDebugErrorInfoEnum pError);
#endif
		[PreserveSig]
		int GetProcess(out ICorDebugProcess ppProcess);
		[PreserveSig]
		int EnumerateAssemblies(out ICorDebugAssemblyEnum ppAssemblies);
		void GetModuleFromMetaDataInterface(IntPtr pIMetaData, out ICorDebugModule ppModule);
		void EnumerateBreakpoints(out ICorDebugBreakpointEnum ppBreakpoints);
		[PreserveSig]
		int EnumerateSteppers(out ICorDebugStepperEnum ppSteppers);
		[PreserveSig]
		int IsAttached(out int pbAttached);
		[PreserveSig]
		int GetName(uint cchName, out uint pcchName, char* szName);
		[PreserveSig]
		int GetObject(out ICorDebugValue ppObject);
		[PreserveSig]
		int Attach();
		[PreserveSig]
		int GetID(out int pId);
	}
	[Guid("096E81D5-ECDA-4202-83F5-C65980A9EF75")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugAppDomain2 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugAppDomain2 {
#endif
		[PreserveSig]
		int GetArrayOrPointerType(CorElementType elementType, uint nRank, ICorDebugType pTypeArg, out ICorDebugType ppType);
		[PreserveSig]
		int GetFunctionPointerType(int nTypeArgs, [MarshalAs(UnmanagedType.LPArray)] [In] ICorDebugType[] ppTypeArgs, out ICorDebugType ppType);
	}
	[Guid("8CB96A16-B588-42E2-B71C-DD849FC2ECCC")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugAppDomain3 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugAppDomain3 {
#endif
		void GetCachedWinRTTypesForIIDs(uint cReqTypes, ref Guid iidsToResolve, out ICorDebugTypeEnum ppTypesEnum);
		void GetCachedWinRTTypes(out ICorDebugGuidToTypeEnum ppGuidToTypeEnum);
	}
	[Guid("FB99CC40-83BE-4724-AB3B-768E796EBAC2")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugAppDomain4 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugAppDomain4 {
#endif
		void GetObjectForCCW(ulong ccwPointer, out ICorDebugValue ppManagedObject);
	}
	[Guid("63CA1B24-4359-4883-BD57-13F815F58744")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugAppDomainEnum : ICorDebugEnum {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugAppDomainEnum : ICorDebugEnum {
#endif
#if !DNSPY_COMWRAPPERS
		void Skip(uint celt);
		void Reset();
		void Clone(out ICorDebugEnum ppEnum);
		void GetCount(out uint pcelt);
#endif
		[PreserveSig]
		int Next(uint celt, out ICorDebugAppDomain values, out uint pceltFetched);
	}
	[Guid("0405B0DF-A660-11D2-BD02-0000F80849BD")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugArrayValue : ICorDebugHeapValue {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugArrayValue : ICorDebugHeapValue {
#endif
#if !DNSPY_COMWRAPPERS
		[PreserveSig]
		int GetType(out uint pType);
		[PreserveSig]
		int GetSize(out uint pSize);
		[PreserveSig]
		int GetAddress(out ulong pAddress);
		void CreateBreakpoint(out ICorDebugValueBreakpoint ppBreakpoint);
		void IsValid(out int pbValid);
		void CreateRelocBreakpoint(out ICorDebugValueBreakpoint ppBreakpoint);
#endif
		[PreserveSig]
		int GetElementType(out CorElementType pType);
		[PreserveSig]
		int GetRank(out uint pnRank);
		[PreserveSig]
		int GetCount(out uint pnCount);
		[PreserveSig]
		int GetDimensions(uint cdim, IntPtr dims);
		[PreserveSig]
		int HasBaseIndicies(out int pbHasBaseIndicies);
		[PreserveSig]
		int GetBaseIndicies(uint cdim, IntPtr indicies);
		[PreserveSig]
		int GetElement(uint cdim, IntPtr indices, out ICorDebugValue ppValue);
		[PreserveSig]
		int GetElementAtPosition(uint nPosition, out ICorDebugValue ppValue);
	}
	[Guid("DF59507C-D47A-459E-BCE2-6427EAC8FD06")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	unsafe partial interface ICorDebugAssembly {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	unsafe partial interface ICorDebugAssembly {
#endif
		[PreserveSig]
		int GetProcess(out ICorDebugProcess ppProcess);
		[PreserveSig]
		int GetAppDomain(out ICorDebugAppDomain ppAppDomain);
		[PreserveSig]
		int EnumerateModules(out ICorDebugModuleEnum ppModules);
		void GetCodeBase(uint cchName, out uint pcchName, ICorDebugAssembly szName);
		[PreserveSig]
		int GetName(uint cchName, out uint pcchName, char* szName);
	}
	[Guid("426D1F9E-6DD4-44C8-AEC7-26CDBAF4E398")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugAssembly2 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugAssembly2 {
#endif
		[PreserveSig]
		int IsFullyTrusted(out int pbFullyTrusted);
	}
	[Guid("76361AB2-8C86-4FE9-96F2-F73D8843570A")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugAssembly3 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugAssembly3 {
#endif
		void GetContainerAssembly(ref ICorDebugAssembly ppAssembly);
		void EnumerateContainedAssemblies(ref ICorDebugAssemblyEnum ppAssemblies);
	}
	[Guid("4A2A1EC9-85EC-4BFB-9F15-A89FDFE0FE83")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugAssemblyEnum : ICorDebugEnum {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugAssemblyEnum : ICorDebugEnum {
#endif
#if !DNSPY_COMWRAPPERS
		void Skip(uint celt);
		void Reset();
		void Clone(out ICorDebugEnum ppEnum);
		void GetCount(out uint pcelt);
#endif
		[PreserveSig]
		int Next(uint celt, out ICorDebugAssembly values, out uint pceltFetched);
	}
	[Guid("976A6278-134A-4A81-81A3-8F277943F4C3")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugBlockingObjectEnum : ICorDebugEnum {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugBlockingObjectEnum : ICorDebugEnum {
#endif
#if !DNSPY_COMWRAPPERS
		void Skip(uint celt);
		void Reset();
		void Clone(out ICorDebugEnum ppEnum);
		void GetCount(out uint pcelt);
#endif
		void Next(uint celt, out ICorDebugBlockingObjectEnum values, out uint pceltFetched);
	}
	[Guid("CC7BCAFC-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugBoxValue : ICorDebugHeapValue {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugBoxValue : ICorDebugHeapValue {
#endif
#if !DNSPY_COMWRAPPERS
		[PreserveSig]
		int GetType(out uint pType);
		[PreserveSig]
		int GetSize(out uint pSize);
		[PreserveSig]
		int GetAddress(out ulong pAddress);
		void CreateBreakpoint(out ICorDebugValueBreakpoint ppBreakpoint);
		void IsValid(out int pbValid);
		void CreateRelocBreakpoint(out ICorDebugValueBreakpoint ppBreakpoint);
#endif
		[PreserveSig]
		int GetObject(out ICorDebugObjectValue ppObject);
	}
	[Guid("CC7BCAE8-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugBreakpoint {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugBreakpoint {
#endif
		[PreserveSig]
		int Activate(int bActive);
		[PreserveSig]
		int IsActive(out int pbActive);
	}
	[Guid("CC7BCB03-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugBreakpointEnum : ICorDebugEnum {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugBreakpointEnum : ICorDebugEnum {
#endif
#if !DNSPY_COMWRAPPERS
		void Skip(uint celt);
		void Reset();
		void Clone(out ICorDebugEnum ppEnum);
		void GetCount(out uint pcelt);
#endif
		void Next(uint celt, out ICorDebugBreakpoint breakpoints, out uint pceltFetched);
	}
	[Guid("CC7BCAEE-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugChain {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugChain {
#endif
		[PreserveSig]
		int GetThread(out ICorDebugThread ppThread);
		[PreserveSig]
		int GetStackRange(out ulong pStart, out ulong pEnd);
		void GetContext(out ICorDebugContext ppContext);
		[PreserveSig]
		int GetCaller(out ICorDebugChain ppChain);
		[PreserveSig]
		int GetCallee(out ICorDebugChain ppChain);
		[PreserveSig]
		int GetPrevious(out ICorDebugChain ppChain);
		[PreserveSig]
		int GetNext(out ICorDebugChain ppChain);
		[PreserveSig]
		int IsManaged(out int pManaged);
		[PreserveSig]
		int EnumerateFrames(out ICorDebugFrameEnum ppFrames);
		[PreserveSig]
		int GetActiveFrame(out ICorDebugFrame ppFrame);
		void GetRegisterSet(out ICorDebugRegisterSet ppRegisters);
		[PreserveSig]
		int GetReason(out CorDebugChainReason pReason);
	}
	[Guid("CC7BCB08-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugChainEnum : ICorDebugEnum {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugChainEnum : ICorDebugEnum {
#endif
#if !DNSPY_COMWRAPPERS
		void Skip(uint celt);
		void Reset();
		void Clone(out ICorDebugEnum ppEnum);
		void GetCount(out uint pcelt);
#endif
		[PreserveSig]
		int Next(uint celt, out ICorDebugChain chains, out uint pceltFetched);
	}
	[Guid("CC7BCAF5-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugClass {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugClass {
#endif
		[PreserveSig]
		int GetModule(out ICorDebugModule pModule);
		[PreserveSig]
		int GetToken(out uint pTypeDef);
		[PreserveSig]
		int GetStaticFieldValue(uint fieldDef, ICorDebugFrame pFrame, out ICorDebugValue ppValue);
	}
	[Guid("B008EA8D-7AB1-43F7-BB20-FBB5A04038AE")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugClass2 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugClass2 {
#endif
		[PreserveSig]
		int GetParameterizedType(CorElementType elementType, int nTypeArgs, [MarshalAs(UnmanagedType.LPArray)] [In] ICorDebugType[] ppTypeArgs, out ICorDebugType ppType);
		[PreserveSig]
		int SetJMCStatus(int bIsJustMyCode);
	}
	[Guid("CC7BCAF4-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugCode {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugCode {
#endif
		[PreserveSig]
		int IsIL(out int pbIL);
		[PreserveSig]
		int GetFunction(out ICorDebugFunction ppFunction);
		[PreserveSig]
		int GetAddress(out ulong pStart);
		[PreserveSig]
		int GetSize(out uint pcBytes);
		[PreserveSig]
		int CreateBreakpoint(uint offset, out ICorDebugFunctionBreakpoint ppBreakpoint);
		void GetCode(uint startOffset, uint endOffset, uint cBufferAlloc, ICorDebugCode buffer, out uint pcBufferSize);
		[PreserveSig]
		int GetVersionNumber(out uint nVersion);
		[PreserveSig]
		int GetILToNativeMapping(uint cMap, out uint pcMap, IntPtr map);
		void GetEnCRemapSequencePoints(uint cMap, out uint pcMap, ICorDebugCode offsets);
	}
	[Guid("5F696509-452F-4436-A3FE-4D11FE7E2347")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugCode2 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugCode2 {
#endif
		[PreserveSig]
		int GetCodeChunks(uint cbufSize, out uint pcnumChunks, IntPtr chunks);
		[PreserveSig]
		int GetCompilerFlags(out CorDebugJITCompilerFlags pdwFlags);
	}
	[Guid("D13D3E88-E1F2-4020-AA1D-3D162DCBE966")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugCode3 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugCode3 {
#endif
		[PreserveSig]
		int GetReturnValueLiveOffset(uint ILoffset, uint bufferSize, out uint pFetched, [Out] [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 1)] uint[] pOffsets);
	}
	[Guid("18221FA4-20CB-40FA-B19D-9F91C4FA8C14")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugCode4 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugCode4 {
#endif
		[PreserveSig]
		int EnumerateVariableHomes(out ICorDebugVariableHomeEnum ppEnum);
	}
	[Guid("E76B7A57-4F7A-4309-85A7-5D918C3DEAF7")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugVariableHomeEnum : ICorDebugEnum {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugVariableHomeEnum : ICorDebugEnum {
#endif
#if !DNSPY_COMWRAPPERS
		void Skip(uint celt);
		void Reset();
		void Clone(out ICorDebugEnum ppEnum);
		void GetCount(out uint pcelt);
#endif
		[PreserveSig]
		int Next(uint celt, [Out] [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] ICorDebugVariableHome[] homes, out uint pceltFetched);
	};
	enum VariableLocationType {
		VLT_REGISTER,
		VLT_REGISTER_RELATIVE,
		VLT_INVALID
	}
	[Guid("50847B8D-F43F-41B0-924C-6383A5F2278B")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugVariableHome {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugVariableHome {
#endif
		[PreserveSig]
		int GetCode(out ICorDebugCode ppCode);
		[PreserveSig]
		int GetSlotIndex(out int pSlotIndex);
		[PreserveSig]
		int GetArgumentIndex(out int pArgumentIndex);
		[PreserveSig]
		int GetLiveRange(out uint pStartOffset, out uint pEndOffset);
		[PreserveSig]
		int GetLocationType(out VariableLocationType pLocationType);
		[PreserveSig]
		int GetRegister(out CorDebugRegister pRegister);
		[PreserveSig]
		int GetOffset(out int pOffset);
	}
	[Guid("55E96461-9645-45E4-A2FF-0367877ABCDE")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugCodeEnum : ICorDebugEnum {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugCodeEnum : ICorDebugEnum {
#endif
#if !DNSPY_COMWRAPPERS
		void Skip(uint celt);
		void Reset();
		void Clone(out ICorDebugEnum ppEnum);
		void GetCount(out uint pcelt);
#endif
		void Next(uint celt, out ICorDebugCode values, out uint pceltFetched);
	}
	[Guid("5F69C5E5-3E12-42DF-B371-F9D761D6EE24")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugComObjectValue {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugComObjectValue {
#endif
		void GetCachedInterfaceTypes(int bIInspectableOnly, out ICorDebugTypeEnum ppInterfacesEnum);
		void GetCachedInterfacePointers(int bIInspectableOnly, uint celt, out uint pceltFetched, out ulong ptrs);
	}
	[Guid("CC7BCB00-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugContext : ICorDebugObjectValue {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugContext : ICorDebugObjectValue {
#endif
#if !DNSPY_COMWRAPPERS
		[PreserveSig]
		int GetType(out uint pType);
		[PreserveSig]
		int GetSize(out uint pSize);
		[PreserveSig]
		int GetAddress(out ulong pAddress);
		void CreateBreakpoint(out ICorDebugValueBreakpoint ppBreakpoint);
		[PreserveSig]
		int GetClass(out ICorDebugClass ppClass);
		[PreserveSig]
		int GetFieldValue(ICorDebugClass pClass, uint fieldDef, out ICorDebugValue ppValue);
		void GetVirtualMethod(uint memberRef, out ICorDebugFunction ppFunction);
		void GetContext(out ICorDebugContext ppContext);
		[PreserveSig]
		int IsValueClass(out int pbIsValueClass);
		void GetManagedCopy(out IntPtr ppObject);
		void SetFromManagedCopy(IntPtr pObject);
#endif
	}
	[Guid("3D6F5F62-7538-11D3-8D5B-00104B35E7EF")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugController {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugController {
#endif
		[PreserveSig]
		int Stop(uint dwTimeoutIgnored);
		[PreserveSig]
		int Continue(int fIsOutOfBand);
		[PreserveSig]
		int IsRunning(out int pbRunning);
		[PreserveSig]
		int HasQueuedCallbacks(ICorDebugThread pThread, out int pbQueued);
		[PreserveSig]
		int EnumerateThreads(out ICorDebugThreadEnum ppThreads);
		[PreserveSig]
		int SetAllThreadsDebugState(CorDebugThreadState state, ICorDebugThread pExceptThisThread);
		[PreserveSig]
		int Detach();
		[PreserveSig]
		int Terminate(uint exitCode);
		void CanCommitChanges(uint cSnapshots, ref ICorDebugEditAndContinueSnapshot pSnapshots, out ICorDebugErrorInfoEnum pError);
		void CommitChanges(uint cSnapshots, ref ICorDebugEditAndContinueSnapshot pSnapshots, out ICorDebugErrorInfoEnum pError);
	}
	[Guid("FE06DC28-49FB-4636-A4A3-E80DB4AE116C")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugDataTarget {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugDataTarget {
#endif
		void GetPlatform(out CorDebugPlatform pTargetPlatform);
		void ReadVirtual(ulong address, out byte pBuffer, uint bytesRequested, out uint pBytesRead);
		void GetThreadContext(uint dwThreadId, uint contextFlags, uint contextSize, out byte pContext);
	}
	[Guid("2EB364DA-605B-4E8D-B333-3394C4828D41")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugDataTarget2 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugDataTarget2 {
#endif
		void GetImageFromPointer(ulong addr, out ulong pImageBase, out uint pSize);
		void GetImageLocation(ulong baseAddress, uint cchName, out uint pcchName, ICorDebugDataTarget2 szName);
		void GetSymbolProviderForImage(ulong imageBaseAddress, out ICorDebugSymbolProvider ppSymProvider);
		void EnumerateThreadIDs(uint cThreadIds, out uint pcThreadIds, ICorDebugDataTarget2 pThreadIds);
		void CreateVirtualUnwinder(uint nativeThreadID, uint contextFlags, uint cbContext, ref byte initialContext, out ICorDebugVirtualUnwinder ppUnwinder);
	}
	[Guid("D05E60C3-848C-4E7D-894E-623320FF6AFA")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugDataTarget3 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugDataTarget3 {
#endif
		void GetLoadedModules(uint cRequestedModules, out uint pcFetchedModules, ICorDebugDataTarget3 pLoadedModules);
	}
	[Guid("41BD395D-DE99-48F1-BF7A-CC0F44A6D281")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugDebugEvent {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugDebugEvent {
#endif
		void GetEventKind(out CorDebugDebugEventKind pDebugEventKind);
		void GetThread(out ICorDebugThread ppThread);
	}
	[Guid("8D600D41-F4F6-4CB3-B7EC-7BD164944036")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugEditAndContinueErrorInfo {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugEditAndContinueErrorInfo {
#endif
		void GetModule(out ICorDebugModule ppModule);
		void GetToken(out uint pToken);
		void GetErrorCode(out int pHr);
		void GetString(uint cchString, out uint pcchString, ICorDebugEditAndContinueErrorInfo szString);
	}
	[Guid("6DC3FA01-D7CB-11D2-8A95-0080C792E5D8")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugEditAndContinueSnapshot {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugEditAndContinueSnapshot {
#endif
		void CopyMetaData(IStream pIStream, out Guid pMvid);
		void GetMvid(out Guid pMvid);
		void GetRoDataRVA(out uint pRoDataRVA);
		void GetRwDataRVA(out uint pRwDataRVA);
		void SetPEBytes(IStream pIStream);
		void SetILMap(uint mdFunction, uint cMapSize, ref COR_IL_MAP map);
		void SetPESymbolBytes(IStream pIStream);
	}
	[Guid("CC7BCB01-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugEnum {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugEnum {
#endif
		void Skip(uint celt);
		void Reset();
		void Clone(out ICorDebugEnum ppEnum);
		void GetCount(out uint pcelt);
	}
	[Guid("F0E18809-72B5-11D2-976F-00A0C9B4D50C")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugErrorInfoEnum : ICorDebugEnum {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugErrorInfoEnum : ICorDebugEnum {
#endif
#if !DNSPY_COMWRAPPERS
		void Skip(uint celt);
		void Reset();
		void Clone(out ICorDebugEnum ppEnum);
		void GetCount(out uint pcelt);
#endif
		void Next(uint celt, out ICorDebugEditAndContinueErrorInfo errors, out uint pceltFetched);
	}
	[Guid("CC7BCAF6-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugEval {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugEval {
#endif
		[PreserveSig]
		int CallFunction(ICorDebugFunction pFunction, int nArgs, [MarshalAs(UnmanagedType.LPArray)] [In] ICorDebugValue[] ppArgs);
		[PreserveSig]
		int NewObject(ICorDebugFunction pConstructor, int nArgs, [MarshalAs(UnmanagedType.LPArray)] [In] ICorDebugValue[] ppArgs);
		[PreserveSig]
		int NewObjectNoConstructor(ICorDebugClass pClass);
		[PreserveSig]
		int NewString([MarshalAs(UnmanagedType.LPWStr)] string @string);
		[PreserveSig]
		int NewArray(CorElementType elementType, ICorDebugClass pElementClass, int rank, [MarshalAs(UnmanagedType.LPArray)] [In] uint[] dims, [MarshalAs(UnmanagedType.LPArray)] [In] int[] lowBounds);
		[PreserveSig]
		int IsActive(out int pbActive);
		[PreserveSig]
		int Abort();
		[PreserveSig]
		int GetResult(out ICorDebugValue ppResult);
		[PreserveSig]
		int GetThread(out ICorDebugThread ppThread);
		[PreserveSig]
		int CreateValue(CorElementType elementType, ICorDebugClass pElementClass, out ICorDebugValue ppValue);
	}
	[Guid("FB0D9CE7-BE66-4683-9D32-A42A04E2FD91")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugEval2 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugEval2 {
#endif
		[PreserveSig]
		int CallParameterizedFunction(ICorDebugFunction pFunction, int nTypeArgs, [MarshalAs(UnmanagedType.LPArray)] [In] ICorDebugType[] ppTypeArgs, int nArgs, [MarshalAs(UnmanagedType.LPArray)] [In] ICorDebugValue[] ppArgs);
		[PreserveSig]
		int CreateValueForType(ICorDebugType pType, out ICorDebugValue ppValue);
		[PreserveSig]
		int NewParameterizedObject(ICorDebugFunction pConstructor, int nTypeArgs, [MarshalAs(UnmanagedType.LPArray)] [In] ICorDebugType[] ppTypeArgs, int nArgs, [MarshalAs(UnmanagedType.LPArray)] [In] ICorDebugValue[] ppArgs);
		[PreserveSig]
		int NewParameterizedObjectNoConstructor(ICorDebugClass pClass, int nTypeArgs, [MarshalAs(UnmanagedType.LPArray)] [In] ICorDebugType[] ppTypeArgs);
		[PreserveSig]
		int NewParameterizedArray(ICorDebugType pElementType, int rank, [MarshalAs(UnmanagedType.LPArray)] [In] uint[] dims, [MarshalAs(UnmanagedType.LPArray)] [In] int[] lowBounds);
		[PreserveSig]
		int NewStringWithLength([MarshalAs(UnmanagedType.LPWStr)] string @string, int uiLength);
		[PreserveSig]
		int RudeAbort();
	}
	[Guid("AF79EC94-4752-419C-A626-5FB1CC1A5AB7")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugExceptionDebugEvent : ICorDebugDebugEvent {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugExceptionDebugEvent : ICorDebugDebugEvent {
#endif
#if !DNSPY_COMWRAPPERS
		void GetEventKind(out CorDebugDebugEventKind pDebugEventKind);
		void GetThread(out ICorDebugThread ppThread);
#endif
		void GetStackPointer(out ulong pStackPointer);
		void GetNativeIP(out ulong pIP);
		void GetFlags(out CorDebugExceptionFlags pdwFlags);
	}
	[Guid("ED775530-4DC4-41F7-86D0-9E2DEF7DFC66")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugExceptionObjectCallStackEnum : ICorDebugEnum {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugExceptionObjectCallStackEnum : ICorDebugEnum {
#endif
#if !DNSPY_COMWRAPPERS
		void Skip(uint celt);
		void Reset();
		void Clone(out ICorDebugEnum ppEnum);
		void GetCount(out uint pcelt);
#endif
		[PreserveSig]
		int Next(uint celt, out CorDebugExceptionObjectStackFrame values, out uint pceltFetched);
	}
	[Guid("AE4CA65D-59DD-42A2-83A5-57E8A08D8719")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugExceptionObjectValue {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugExceptionObjectValue {
#endif
		[PreserveSig]
		int EnumerateExceptionCallStack(out ICorDebugExceptionObjectCallStackEnum ppCallStackEnum);
	}
	[Guid("CC7BCAEF-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugFrame {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugFrame {
#endif
		[PreserveSig]
		int GetChain(out ICorDebugChain ppChain);
		[PreserveSig]
		int GetCode(out ICorDebugCode ppCode);
		[PreserveSig]
		int GetFunction(out ICorDebugFunction ppFunction);
		[PreserveSig]
		int GetFunctionToken(out uint pToken);
		[PreserveSig]
		int GetStackRange(out ulong pStart, out ulong pEnd);
		[PreserveSig]
		int GetCaller(out ICorDebugFrame ppFrame);
		[PreserveSig]
		int GetCallee(out ICorDebugFrame ppFrame);
		[PreserveSig]
		int CreateStepper(out ICorDebugStepper ppStepper);
	}
	[Guid("CC7BCB07-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugFrameEnum : ICorDebugEnum {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugFrameEnum : ICorDebugEnum {
#endif
#if !DNSPY_COMWRAPPERS
		void Skip(uint celt);
		void Reset();
		void Clone(out ICorDebugEnum ppEnum);
		void GetCount(out uint pcelt);
#endif
		[PreserveSig]
		int Next(uint celt, [Out] [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] ICorDebugFrame[] frames, out uint pceltFetched);
	}
	[Guid("CC7BCAF3-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugFunction {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugFunction {
#endif
		[PreserveSig]
		int GetModule(out ICorDebugModule ppModule);
		[PreserveSig]
		int GetClass(out ICorDebugClass ppClass);
		[PreserveSig]
		int GetToken(out uint pMethodDef);
		[PreserveSig]
		int GetILCode(out ICorDebugCode ppCode);
		[PreserveSig]
		int GetNativeCode(out ICorDebugCode ppCode);
		[PreserveSig]
		int CreateBreakpoint(out ICorDebugFunctionBreakpoint ppBreakpoint);
		[PreserveSig]
		int GetLocalVarSigToken(out uint pmdSig);
		[PreserveSig]
		int GetCurrentVersionNumber(out uint pnCurrentVersion);
	}
	[Guid("EF0C490B-94C3-4E4D-B629-DDC134C532D8")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugFunction2 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugFunction2 {
#endif
		[PreserveSig]
		int SetJMCStatus(int bIsJustMyCode);
		[PreserveSig]
		int GetJMCStatus(out int pbIsJustMyCode);
		void EnumerateNativeCode(out ICorDebugCodeEnum ppCodeEnum);
		[PreserveSig]
		int GetVersionNumber(out uint pnVersion);
	}
	[Guid("09B70F28-E465-482D-99E0-81A165EB0532")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugFunction3 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugFunction3 {
#endif
		[PreserveSig]
		int GetActiveReJitRequestILCode(out ICorDebugILCode ppReJitedILCode);
	}
	[Guid("CC7BCAE9-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugFunctionBreakpoint : ICorDebugBreakpoint {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugFunctionBreakpoint : ICorDebugBreakpoint {
#endif
#if !DNSPY_COMWRAPPERS
		[PreserveSig]
		int Activate(int bActive);
		[PreserveSig]
		int IsActive(out int pbActive);
#endif
		[PreserveSig]
		int GetFunction(out ICorDebugFunction ppFunction);
		[PreserveSig]
		int GetOffset(out uint pnOffset);
	}
	[Guid("7F3C24D3-7E1D-4245-AC3A-F72F8859C80C")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugGCReferenceEnum : ICorDebugEnum {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugGCReferenceEnum : ICorDebugEnum {
#endif
#if !DNSPY_COMWRAPPERS
		void Skip(uint celt);
		void Reset();
		void Clone(out ICorDebugEnum ppEnum);
		void GetCount(out uint pcelt);
#endif
		void Next(uint celt, ICorDebugGCReferenceEnum roots, out uint pceltFetched);
	}
	[Guid("CC7BCAF8-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugGenericValue : ICorDebugValue {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugGenericValue : ICorDebugValue {
#endif
#if !DNSPY_COMWRAPPERS
		[PreserveSig]
		int GetType(out uint pType);
		[PreserveSig]
		int GetSize(out uint pSize);
		[PreserveSig]
		int GetAddress(out ulong pAddress);
		void CreateBreakpoint(out ICorDebugValueBreakpoint ppBreakpoint);
#endif
		[PreserveSig]
		int GetValue(IntPtr pTo);
		[PreserveSig]
		int SetValue(IntPtr pFrom);
	}
	[Guid("6164D242-1015-4BD6-8CBE-D0DBD4B8275A")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugGuidToTypeEnum : ICorDebugEnum {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugGuidToTypeEnum : ICorDebugEnum {
#endif
#if !DNSPY_COMWRAPPERS
		void Skip(uint celt);
		void Reset();
		void Clone(out ICorDebugEnum ppEnum);
		void GetCount(out uint pcelt);
#endif
		void Next(uint celt, ICorDebugGuidToTypeEnum values, out uint pceltFetched);
	}
	[Guid("029596E8-276B-46A1-9821-732E96BBB00B")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugHandleValue : ICorDebugReferenceValue {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugHandleValue : ICorDebugReferenceValue {
#endif
#if !DNSPY_COMWRAPPERS
		[PreserveSig]
		int GetType(out uint pType);
		[PreserveSig]
		int GetSize(out uint pSize);
		[PreserveSig]
		int GetAddress(out ulong pAddress);
		void CreateBreakpoint(out ICorDebugValueBreakpoint ppBreakpoint);
		[PreserveSig]
		int IsNull(out int pbNull);
		[PreserveSig]
		int GetValue(out ulong pValue);
		[PreserveSig]
		int SetValue(ulong value);
		[PreserveSig]
		int Dereference(out ICorDebugValue ppValue);
		void DereferenceStrong(out ICorDebugValue ppValue);
#endif
		[PreserveSig]
		int GetHandleType(out CorDebugHandleType pType);
		[PreserveSig]
		int Dispose();
	}
	[Guid("76D7DAB8-D044-11DF-9A15-7E29DFD72085")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugHeapEnum : ICorDebugEnum {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugHeapEnum : ICorDebugEnum {
#endif
#if !DNSPY_COMWRAPPERS
		void Skip(uint celt);
		void Reset();
		void Clone(out ICorDebugEnum ppEnum);
		void GetCount(out uint pcelt);
#endif
		void Next(uint celt, ICorDebugHeapEnum objects, out uint pceltFetched);
	}
	[Guid("A2FA0F8E-D045-11DF-AC8E-CE2ADFD72085")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugHeapSegmentEnum : ICorDebugEnum {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugHeapSegmentEnum : ICorDebugEnum {
#endif
#if !DNSPY_COMWRAPPERS
		void Skip(uint celt);
		void Reset();
		void Clone(out ICorDebugEnum ppEnum);
		void GetCount(out uint pcelt);
#endif
		void Next(uint celt, ICorDebugHeapSegmentEnum segments, out uint pceltFetched);
	}
	[Guid("CC7BCAFA-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugHeapValue : ICorDebugValue {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugHeapValue : ICorDebugValue {
#endif
#if !DNSPY_COMWRAPPERS
		[PreserveSig]
		int GetType(out uint pType);
		[PreserveSig]
		int GetSize(out uint pSize);
		[PreserveSig]
		int GetAddress(out ulong pAddress);
		void CreateBreakpoint(out ICorDebugValueBreakpoint ppBreakpoint);
#endif
		void IsValid(out int pbValid);
		void CreateRelocBreakpoint(out ICorDebugValueBreakpoint ppBreakpoint);
	}
	[Guid("E3AC4D6C-9CB7-43E6-96CC-B21540E5083C")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugHeapValue2 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugHeapValue2 {
#endif
		[PreserveSig]
		int CreateHandle(CorDebugHandleType type, out ICorDebugHandleValue ppHandle);
	}
	[Guid("A69ACAD8-2374-46E9-9FF8-B1F14120D296")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugHeapValue3 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugHeapValue3 {
#endif
		[PreserveSig]
		int GetThreadOwningMonitorLock(out ICorDebugThread ppThread, out uint pAcquisitionCount);
		[PreserveSig]
		int GetMonitorEventWaitList(out ICorDebugThreadEnum ppThreadEnum);
	}
	[Guid("598D46C2-C877-42A7-89D2-3D0C7F1C1264")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugILCode {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugILCode {
#endif
		void GetEHClauses(uint cClauses, out uint pcClauses, ICorDebugILCode clauses);
	}
	[Guid("46586093-D3F5-4DB6-ACDB-955BCE228C15")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugILCode2 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugILCode2 {
#endif
		void GetLocalVarSigToken(out uint pmdSig);
		void GetInstrumentedILMap(uint cMap, out uint pcMap, ICorDebugILCode2 map);
	}
	[Guid("03E26311-4F76-11D3-88C6-006097945418")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugILFrame : ICorDebugFrame {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugILFrame : ICorDebugFrame {
#endif
#if !DNSPY_COMWRAPPERS
		[PreserveSig]
		int GetChain(out ICorDebugChain ppChain);
		[PreserveSig]
		int GetCode(out ICorDebugCode ppCode);
		[PreserveSig]
		int GetFunction(out ICorDebugFunction ppFunction);
		[PreserveSig]
		int GetFunctionToken(out uint pToken);
		[PreserveSig]
		int GetStackRange(out ulong pStart, out ulong pEnd);
		[PreserveSig]
		int GetCaller(out ICorDebugFrame ppFrame);
		[PreserveSig]
		int GetCallee(out ICorDebugFrame ppFrame);
		[PreserveSig]
		int CreateStepper(out ICorDebugStepper ppStepper);
#endif
		[PreserveSig]
		int GetIP(out uint pnOffset, out CorDebugMappingResult pMappingResult);
		[PreserveSig]
		int SetIP(uint nOffset);
		[PreserveSig]
		int EnumerateLocalVariables(out ICorDebugValueEnum ppValueEnum);
		[PreserveSig]
		int GetLocalVariable(uint dwIndex, out ICorDebugValue ppValue);
		[PreserveSig]
		int EnumerateArguments(out ICorDebugValueEnum ppValueEnum);
		[PreserveSig]
		int GetArgument(uint dwIndex, out ICorDebugValue ppValue);
		void GetStackDepth(out uint pDepth);
		void GetStackValue(uint dwIndex, out ICorDebugValue ppValue);
		[PreserveSig]
		int CanSetIP(uint nOffset);
	}
	[Guid("5D88A994-6C30-479B-890F-BCEF88B129A5")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugILFrame2 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugILFrame2 {
#endif
		void RemapFunction(uint newILOffset);
		[PreserveSig]
		int EnumerateTypeParameters(out ICorDebugTypeEnum ppTyParEnum);
	}
	[Guid("9A9E2ED6-04DF-4FE0-BB50-CAB64126AD24")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugILFrame3 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugILFrame3 {
#endif
		[PreserveSig]
		int GetReturnValueForILOffset(uint ILoffset, out ICorDebugValue ppReturnValue);
	}
	[Guid("AD914A30-C6D1-4AC5-9C5E-577F3BAA8A45")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugILFrame4 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugILFrame4 {
#endif
		[PreserveSig]
		int EnumerateLocalVariablesEx(ILCodeKind flags, out ICorDebugValueEnum ppValueEnum);
		[PreserveSig]
		int GetLocalVariableEx(ILCodeKind flags, uint dwIndex, out ICorDebugValue ppValue);
		[PreserveSig]
		int GetCodeEx(ILCodeKind flags, out ICorDebugCode ppCode);
	}
	[Guid("A074096B-3ADC-4485-81DA-68C7A4EA52DB")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	unsafe partial interface ICorDebugInstanceFieldSymbol {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	unsafe partial interface ICorDebugInstanceFieldSymbol {
#endif
		void GetName(uint cchName, out uint pcchName, char* szName);
		void GetSize(out uint pcbSize);
		void GetOffset(out uint pcbOffset);
	}
	[Guid("B92CC7F7-9D2D-45C4-BC2B-621FCC9DFBF4")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugInternalFrame : ICorDebugFrame {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugInternalFrame : ICorDebugFrame {
#endif
#if !DNSPY_COMWRAPPERS
		[PreserveSig]
		int GetChain(out ICorDebugChain ppChain);
		[PreserveSig]
		int GetCode(out ICorDebugCode ppCode);
		[PreserveSig]
		int GetFunction(out ICorDebugFunction ppFunction);
		[PreserveSig]
		int GetFunctionToken(out uint pToken);
		[PreserveSig]
		int GetStackRange(out ulong pStart, out ulong pEnd);
		[PreserveSig]
		int GetCaller(out ICorDebugFrame ppFrame);
		[PreserveSig]
		int GetCallee(out ICorDebugFrame ppFrame);
		[PreserveSig]
		int CreateStepper(out ICorDebugStepper ppStepper);
#endif
		[PreserveSig]
		int GetFrameType(out CorDebugInternalFrameType pType);
	}
	[Guid("C0815BDC-CFAB-447E-A779-C116B454EB5B")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugInternalFrame2 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugInternalFrame2 {
#endif
		void GetAddress(out ulong pAddress);
		void IsCloserToLeaf(ICorDebugFrame pFrameToCompare, out int pIsCloser);
	}
	[Guid("817F343A-6630-4578-96C5-D11BC0EC5EE2")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	unsafe partial interface ICorDebugLoadedModule {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	unsafe partial interface ICorDebugLoadedModule {
#endif
		void GetBaseAddress(out ulong pAddress);
		void GetName(uint cchName, out uint pcchName, char* szName);
		void GetSize(out uint pcBytes);
	}
	enum LoggingLevelEnum {
		LTraceLevel0 = 0,
		LTraceLevel1,
		LTraceLevel2,
		LTraceLevel3,
		LTraceLevel4,
		LStatusLevel0 = 20,
		LStatusLevel1,
		LStatusLevel2,
		LStatusLevel3,
		LStatusLevel4,
		LWarningLevel = 40,
		LErrorLevel = 50,
		LPanicLevel = 100
	}
	enum LogSwitchCallReason {
		SWITCH_CREATE,
		SWITCH_MODIFY,
		SWITCH_DELETE
	}
	[Guid("3D6F5F60-7538-11D3-8D5B-00104B35E7EF")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugManagedCallback {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugManagedCallback {
#endif
		void Breakpoint(IntPtr pAppDomain, IntPtr pThread, IntPtr pBreakpoint);
		void StepComplete(IntPtr pAppDomain, IntPtr pThread, IntPtr pStepper, CorDebugStepReason reason);
		void Break(IntPtr pAppDomain, IntPtr thread);
		void Exception(IntPtr pAppDomain, IntPtr pThread, int unhandled);
		void EvalComplete(IntPtr pAppDomain, IntPtr pThread, IntPtr pEval);
		void EvalException(IntPtr pAppDomain, IntPtr pThread, IntPtr pEval);
		void CreateProcess(IntPtr pProcess);
		void ExitProcess(IntPtr pProcess);
		void CreateThread(IntPtr pAppDomain, IntPtr thread);
		void ExitThread(IntPtr pAppDomain, IntPtr thread);
		void LoadModule(IntPtr pAppDomain, IntPtr pModule);
		void UnloadModule(IntPtr pAppDomain, IntPtr pModule);
		void LoadClass(IntPtr pAppDomain, IntPtr c);
		void UnloadClass(IntPtr pAppDomain, IntPtr c);
		void DebuggerError(IntPtr pProcess, int errorHR, uint errorCode);
		void LogMessage(IntPtr pAppDomain, IntPtr pThread, LoggingLevelEnum lLevel, [MarshalAs(UnmanagedType.LPWStr)] string pLogSwitchName, [MarshalAs(UnmanagedType.LPWStr)] string pMessage);
		void LogSwitch(IntPtr pAppDomain, IntPtr pThread, LoggingLevelEnum lLevel, LogSwitchCallReason ulReason, [MarshalAs(UnmanagedType.LPWStr)] string pLogSwitchName, [MarshalAs(UnmanagedType.LPWStr)] string pParentName);
		void CreateAppDomain(IntPtr pProcess, IntPtr pAppDomain);
		void ExitAppDomain(IntPtr pProcess, IntPtr pAppDomain);
		void LoadAssembly(IntPtr pAppDomain, IntPtr pAssembly);
		void UnloadAssembly(IntPtr pAppDomain, IntPtr pAssembly);
		void ControlCTrap(IntPtr pProcess);
		void NameChange(IntPtr pAppDomain, IntPtr pThread);
		void UpdateModuleSymbols(IntPtr pAppDomain, IntPtr pModule, IntPtr pSymbolStream);
		void EditAndContinueRemap(IntPtr pAppDomain, IntPtr pThread, IntPtr pFunction, int fAccurate);
		void BreakpointSetError(IntPtr pAppDomain, IntPtr pThread, IntPtr pBreakpoint, uint dwError);
	}
	[Guid("250E5EEA-DB5C-4C76-B6F3-8C46F12E3203")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugManagedCallback2 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugManagedCallback2 {
#endif
		void FunctionRemapOpportunity(IntPtr pAppDomain, IntPtr pThread, IntPtr pOldFunction, IntPtr pNewFunction, uint oldILOffset);
		void CreateConnection(IntPtr pProcess, uint dwConnectionId, [MarshalAs(UnmanagedType.LPWStr)] string pConnName);
		void ChangeConnection(IntPtr pProcess, uint dwConnectionId);
		void DestroyConnection(IntPtr pProcess, uint dwConnectionId);
		void Exception(IntPtr pAppDomain, IntPtr pThread, IntPtr pFrame, uint nOffset, CorDebugExceptionCallbackType dwEventType, CorDebugExceptionFlags dwFlags);
		void ExceptionUnwind(IntPtr pAppDomain, IntPtr pThread, CorDebugExceptionUnwindCallbackType dwEventType, CorDebugExceptionFlags dwFlags);
		void FunctionRemapComplete(IntPtr pAppDomain, IntPtr pThread, IntPtr pFunction);
		void MDANotification(IntPtr pController, IntPtr pThread, IntPtr pMDA);
	}
	[Guid("264EA0FC-2591-49AA-868E-835E6515323F")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugManagedCallback3 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugManagedCallback3 {
#endif
		void CustomNotification(IntPtr pThread, IntPtr pAppDomain);
	}
	[Guid("CC726F2F-1DB7-459B-B0EC-05F01D841B42")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	unsafe partial interface ICorDebugMDA {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	unsafe partial interface ICorDebugMDA {
#endif
		[PreserveSig]
		int GetName(uint cchName, out uint pcchName, char* szName);
		[PreserveSig]
		int GetDescription(uint cchName, out uint pcchName, char* szName);
		[PreserveSig]
		int GetXML(uint cchName, out uint pcchName, char* szName);
		[PreserveSig]
		int GetFlags(ref CorDebugMDAFlags pFlags);
		[PreserveSig]
		int GetOSThreadId(out uint pOsTid);
	}
	[Guid("677888B3-D160-4B8C-A73B-D79E6AAA1D13")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugMemoryBuffer {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugMemoryBuffer {
#endif
		void GetStartAddress(out IntPtr address);
		void GetSize(out uint pcbBufferLength);
	}
	[Guid("FAA8637B-3BBE-4671-8E26-3B59875B922A")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugMergedAssemblyRecord {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugMergedAssemblyRecord {
#endif
		void GetSimpleName(uint cchName, out uint pcchName, ICorDebugMergedAssemblyRecord szName);
		void GetVersion(out ushort pMajor, out ushort pMinor, out ushort pBuild, out ushort pRevision);
		void GetCulture(uint cchCulture, out uint pcchCulture, ICorDebugMergedAssemblyRecord szCulture);
		void GetPublicKey(uint cbPublicKey, out uint pcbPublicKey, ICorDebugMergedAssemblyRecord pbPublicKey);
		void GetPublicKeyToken(uint cbPublicKeyToken, out uint pcbPublicKeyToken, ICorDebugMergedAssemblyRecord pbPublicKeyToken);
		void GetIndex(out uint pIndex);
	}
	[Guid("7CEF8BA9-2EF7-42BF-973F-4171474F87D9")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugMetaDataLocator {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugMetaDataLocator {
#endif
		void GetMetaData([MarshalAs(UnmanagedType.LPWStr)] string wszImagePath, uint dwImageTimeStamp, uint dwImageSize, uint cchPathBuffer, out uint pcchPathBuffer, ICorDebugMetaDataLocator wszPathBuffer);
	}
	[Guid("DBA2D8C1-E5C5-4069-8C13-10A7C6ABF43D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	unsafe partial interface ICorDebugModule {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	unsafe partial interface ICorDebugModule {
#endif
		[PreserveSig]
		int GetProcess(out ICorDebugProcess ppProcess);
		[PreserveSig]
		int GetBaseAddress(out ulong pAddress);
		[PreserveSig]
		int GetAssembly(out ICorDebugAssembly ppAssembly);
		[PreserveSig]
		int GetName(uint cchName, out uint pcchName, char* szName);
		[PreserveSig]
		int EnableJITDebugging(int bTrackJITInfo, int bAllowJitOpts);
		[PreserveSig]
		int EnableClassLoadCallbacks(int bClassLoadCallbacks);
		[PreserveSig]
		int GetFunctionFromToken(uint methodDef, out ICorDebugFunction ppFunction);
		void GetFunctionFromRVA(ulong rva, out ICorDebugFunction ppFunction);
		[PreserveSig]
		int GetClassFromToken(uint typeDef, out ICorDebugClass ppClass);
		void CreateBreakpoint(out ICorDebugModuleBreakpoint ppBreakpoint);
		void GetEditAndContinueSnapshot(out ICorDebugEditAndContinueSnapshot ppEditAndContinueSnapshot);
		[PreserveSig]
		int GetMetaDataInterface(ref Guid riid, out IntPtr ppObj);
		[PreserveSig]
		int GetToken(out uint pToken);
		[PreserveSig]
		int IsDynamic(out int pDynamic);
		[PreserveSig]
		int GetGlobalVariableValue(uint fieldDef, out ICorDebugValue ppValue);
		[PreserveSig]
		int GetSize(out uint pcBytes);
		[PreserveSig]
		int IsInMemory(out int pInMemory);
	}
	[Guid("7FCC5FB5-49C0-41DE-9938-3B88B5B9ADD7")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugModule2 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugModule2 {
#endif
		[PreserveSig]
		int SetJMCStatus(int bIsJustMyCode, uint cTokens, IntPtr pTokens);
		void ApplyChanges(uint cbMetadata, IntPtr pbMetadata, uint cbIL, IntPtr pbIL);
		[PreserveSig]
		int SetJITCompilerFlags(CorDebugJITCompilerFlags dwFlags);
		[PreserveSig]
		int GetJITCompilerFlags(out CorDebugJITCompilerFlags pdwFlags);
		[PreserveSig]
		int ResolveAssembly(uint tkAssemblyRef, out ICorDebugAssembly ppAssembly);
	}
	[Guid("86F012BF-FF15-4372-BD30-B6F11CAAE1DD")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugModule3 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugModule3 {
#endif
		void CreateReaderForInMemorySymbols(ref Guid riid, out IntPtr ppObj);
	}
	[Guid("CC7BCAEA-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugModuleBreakpoint : ICorDebugBreakpoint {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugModuleBreakpoint : ICorDebugBreakpoint {
#endif
#if !DNSPY_COMWRAPPERS
		[PreserveSig]
		int Activate(int bActive);
		[PreserveSig]
		int IsActive(out int pbActive);
#endif
		void GetModule(out ICorDebugModule ppModule);
	}
	[Guid("51A15E8D-9FFF-4864-9B87-F4FBDEA747A2")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugModuleDebugEvent : ICorDebugDebugEvent {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugModuleDebugEvent : ICorDebugDebugEvent {
#endif
#if !DNSPY_COMWRAPPERS
		void GetEventKind(out CorDebugDebugEventKind pDebugEventKind);
		void GetThread(out ICorDebugThread ppThread);
#endif
		void GetModule(out ICorDebugModule ppModule);
	}
	[Guid("CC7BCB09-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugModuleEnum : ICorDebugEnum {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugModuleEnum : ICorDebugEnum {
#endif
#if !DNSPY_COMWRAPPERS
		void Skip(uint celt);
		void Reset();
		void Clone(out ICorDebugEnum ppEnum);
		void GetCount(out uint pcelt);
#endif
		[PreserveSig]
		int Next(uint celt, out ICorDebugModule modules, out uint pceltFetched);
	}
	[Guid("A1B8A756-3CB6-4CCB-979F-3DF999673A59")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugMutableDataTarget : ICorDebugDataTarget {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugMutableDataTarget : ICorDebugDataTarget {
#endif
#if !DNSPY_COMWRAPPERS
		void GetPlatform(out CorDebugPlatform pTargetPlatform);
		void ReadVirtual(ulong address, out byte pBuffer, uint bytesRequested, out uint pBytesRead);
		void GetThreadContext(uint dwThreadId, uint contextFlags, uint contextSize, out byte pContext);
#endif
		void WriteVirtual(ulong address, ref byte pBuffer, uint bytesRequested);
		void SetThreadContext(uint dwThreadId, uint contextSize, ref byte pContext);
		void ContinueStatusChanged(uint dwThreadId, uint continueStatus);
	}
	[Guid("03E26314-4F76-11D3-88C6-006097945418")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugNativeFrame : ICorDebugFrame {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugNativeFrame : ICorDebugFrame {
#endif
#if !DNSPY_COMWRAPPERS
		[PreserveSig]
		int GetChain(out ICorDebugChain ppChain);
		[PreserveSig]
		int GetCode(out ICorDebugCode ppCode);
		[PreserveSig]
		int GetFunction(out ICorDebugFunction ppFunction);
		[PreserveSig]
		int GetFunctionToken(out uint pToken);
		[PreserveSig]
		int GetStackRange(out ulong pStart, out ulong pEnd);
		[PreserveSig]
		int GetCaller(out ICorDebugFrame ppFrame);
		[PreserveSig]
		int GetCallee(out ICorDebugFrame ppFrame);
		[PreserveSig]
		int CreateStepper(out ICorDebugStepper ppStepper);
#endif
		[PreserveSig]
		int GetIP(out uint pnOffset);
		[PreserveSig]
		int SetIP(uint nOffset);
		void GetRegisterSet(out ICorDebugRegisterSet ppRegisters);
		void GetLocalRegisterValue(CorDebugRegister reg, uint cbSigBlob, UIntPtr pvSigBlob, out ICorDebugValue ppValue);
		void GetLocalDoubleRegisterValue(CorDebugRegister highWordReg, CorDebugRegister lowWordReg, uint cbSigBlob, UIntPtr pvSigBlob, out ICorDebugValue ppValue);
		void GetLocalMemoryValue(ulong address, uint cbSigBlob, UIntPtr pvSigBlob, out ICorDebugValue ppValue);
		void GetLocalRegisterMemoryValue(CorDebugRegister highWordReg, ulong lowWordAddress, uint cbSigBlob, UIntPtr pvSigBlob, out ICorDebugValue ppValue);
		void GetLocalMemoryRegisterValue(ulong highWordAddress, CorDebugRegister lowWordRegister, uint cbSigBlob, UIntPtr pvSigBlob, out ICorDebugValue ppValue);
		[PreserveSig]
		int CanSetIP(uint nOffset);
	}
	[Guid("35389FF1-3684-4C55-A2EE-210F26C60E5E")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugNativeFrame2 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugNativeFrame2 {
#endif
		void IsChild(out int pIsChild);
		void IsMatchingParentFrame(ICorDebugNativeFrame2 pPotentialParentFrame, out int pIsParent);
		void GetStackParameterSize(out uint pSize);
	}
	[Guid("CC7BCB02-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugObjectEnum : ICorDebugEnum {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugObjectEnum : ICorDebugEnum {
#endif
#if !DNSPY_COMWRAPPERS
		void Skip(uint celt);
		void Reset();
		void Clone(out ICorDebugEnum ppEnum);
		void GetCount(out uint pcelt);
#endif
		void Next(uint celt, ICorDebugObjectEnum objects, out uint pceltFetched);
	}
	[Guid("18AD3D6E-B7D2-11D2-BD04-0000F80849BD")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugObjectValue : ICorDebugValue {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugObjectValue : ICorDebugValue {
#endif
#if !DNSPY_COMWRAPPERS
		[PreserveSig]
		int GetType(out uint pType);
		[PreserveSig]
		int GetSize(out uint pSize);
		[PreserveSig]
		int GetAddress(out ulong pAddress);
		void CreateBreakpoint(out ICorDebugValueBreakpoint ppBreakpoint);
#endif
		[PreserveSig]
		int GetClass(out ICorDebugClass ppClass);
		[PreserveSig]
		int GetFieldValue(ICorDebugClass pClass, uint fieldDef, out ICorDebugValue ppValue);
		void GetVirtualMethod(uint memberRef, out ICorDebugFunction ppFunction);
		void GetContext(out ICorDebugContext ppContext);
		[PreserveSig]
		int IsValueClass(out int pbIsValueClass);
		void GetManagedCopy(out IntPtr ppObject);
		void SetFromManagedCopy(IntPtr pObject);
	}
	[Guid("49E4A320-4A9B-4ECA-B105-229FB7D5009F")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugObjectValue2 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugObjectValue2 {
#endif
		void GetVirtualMethodAndType(uint memberRef, out ICorDebugFunction ppFunction, out ICorDebugType ppType);
	}
	[Guid("3D6F5F64-7538-11D3-8D5B-00104B35E7EF")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugProcess : ICorDebugController {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugProcess : ICorDebugController {
#endif
#if !DNSPY_COMWRAPPERS
		[PreserveSig]
		int Stop(uint dwTimeoutIgnored);
		[PreserveSig]
		int Continue(int fIsOutOfBand);
		[PreserveSig]
		int IsRunning(out int pbRunning);
		[PreserveSig]
		int HasQueuedCallbacks(ICorDebugThread pThread, out int pbQueued);
		[PreserveSig]
		int EnumerateThreads(out ICorDebugThreadEnum ppThreads);
		[PreserveSig]
		int SetAllThreadsDebugState(CorDebugThreadState state, ICorDebugThread pExceptThisThread);
		[PreserveSig]
		int Detach();
		[PreserveSig]
		int Terminate(uint exitCode);
		void CanCommitChanges(uint cSnapshots, ref ICorDebugEditAndContinueSnapshot pSnapshots, out ICorDebugErrorInfoEnum pError);
		void CommitChanges(uint cSnapshots, ref ICorDebugEditAndContinueSnapshot pSnapshots, out ICorDebugErrorInfoEnum pError);
#endif
		[PreserveSig]
		int GetID(out int pdwProcessId);
		[PreserveSig]
		int GetHandle(out IntPtr phProcessHandle);
		[PreserveSig]
		int GetThread(uint dwThreadId, out ICorDebugThread ppThread);
		void EnumerateObjects(out ICorDebugObjectEnum ppObjects);
		[PreserveSig]
		int IsTransitionStub(ulong address, out int pbTransitionStub);
		[PreserveSig]
		int IsOSSuspended(uint threadID, out int pbSuspended);
		void GetThreadContext(uint threadID, uint contextSize, ICorDebugProcess context);
		void SetThreadContext(uint threadID, uint contextSize, ICorDebugProcess context);
		[PreserveSig]
		int ReadMemory(ulong address, uint size, IntPtr buffer, out IntPtr read);
		[PreserveSig]
		int WriteMemory(ulong address, uint size, IntPtr buffer, out IntPtr written);
		[PreserveSig]
		int ClearCurrentException(uint threadID);
		[PreserveSig]
		int EnableLogMessages(int fOnOff);
		void ModifyLogSwitch([MarshalAs(UnmanagedType.LPWStr)] string pLogSwitchName, int lLevel);
		[PreserveSig]
		int EnumerateAppDomains(out ICorDebugAppDomainEnum ppAppDomains);
		void GetObject(out ICorDebugValue ppObject);
		[PreserveSig]
		int ThreadForFiberCookie(uint fiberCookie, out ICorDebugThread ppThread);
		[PreserveSig]
		int GetHelperThreadID(out uint pThreadID);
	}
	[Guid("AD1B3588-0EF0-4744-A496-AA09A9F80371")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugProcess2 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugProcess2 {
#endif
		void GetThreadForTaskID(ulong taskid, out ICorDebugThread2 ppThread);
		[PreserveSig]
		int GetVersion(out COR_VERSION version);
		void SetUnmanagedBreakpoint(ulong address, uint bufsize, ICorDebugProcess2 buffer, out uint bufLen);
		void ClearUnmanagedBreakpoint(ulong address);
		[PreserveSig]
		int SetDesiredNGENCompilerFlags(CorDebugJITCompilerFlags pdwFlags);
		[PreserveSig]
		int GetDesiredNGENCompilerFlags(out CorDebugJITCompilerFlags pdwFlags);
		void GetReferenceValueFromGCHandle(UIntPtr handle, out ICorDebugReferenceValue pOutValue);
	}
	[Guid("2EE06488-C0D4-42B1-B26D-F3795EF606FB")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugProcess3 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugProcess3 {
#endif
		[PreserveSig]
		int SetEnableCustomNotification(ICorDebugClass pClass, int fEnable);
	}
	[Guid("21E9D9C0-FCB8-11DF-8CFF-0800200C9A66")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugProcess5 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugProcess5 {
#endif
		void GetGCHeapInformation(out COR_HEAPINFO pHeapInfo);
		void EnumerateHeap(out ICorDebugHeapEnum ppObjects);
		void EnumerateHeapRegions(out ICorDebugHeapSegmentEnum ppRegions);
		[PreserveSig]
		int GetObject(ulong addr, out ICorDebugObjectValue pObject);
		void EnumerateGCReferences(int enumerateWeakReferences, out ICorDebugGCReferenceEnum ppEnum);
		void EnumerateHandles(CorGCReferenceType types, out ICorDebugGCReferenceEnum ppEnum);
		void GetTypeID(ulong obj, out COR_TYPEID pId);
		void GetTypeForTypeID(COR_TYPEID id, out ICorDebugType ppType);
		void GetArrayLayout(COR_TYPEID id, out COR_ARRAY_LAYOUT pLayout);
		void GetTypeLayout(COR_TYPEID id, out COR_TYPE_LAYOUT pLayout);
		void GetTypeFields(COR_TYPEID id, uint celt, ref COR_FIELD fields, ref uint pceltNeeded);
		[PreserveSig]
		int EnableNGENPolicy(CorDebugNGENPolicy ePolicy);
	}
	[Guid("11588775-7205-4CEB-A41A-93753C3153E9")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugProcess6 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugProcess6 {
#endif
		void DecodeEvent(ICorDebugProcess6 pRecord, uint countBytes, CorDebugRecordFormat format, uint dwFlags, uint dwThreadId, out ICorDebugDebugEvent ppEvent);
		void ProcessStateChanged(CorDebugStateChange change);
		void GetCode(ulong codeAddress, out ICorDebugCode ppCode);
		void EnableVirtualModuleSplitting(int enableSplitting);
		void MarkDebuggerAttached(int fIsAttached);
		void GetExportStepInfo([MarshalAs(UnmanagedType.LPWStr)] string pszExportName, out CorDebugCodeInvokeKind pInvokeKind, out CorDebugCodeInvokePurpose pInvokePurpose);
	}
	[Guid("9B2C54E4-119F-4D6F-B402-527603266D69")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugProcess7 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugProcess7 {
#endif
		[PreserveSig]
		int SetWriteableMetadataUpdateMode(WriteableMetadataUpdateMode flags);
	}
	[Guid("2E6F28C1-85EB-4141-80AD-0A90944B9639")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugProcess8 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugProcess8 {
#endif
		[PreserveSig]
		int EnableExceptionCallbacksOutsideOfMyCode(int enableExceptionsOutsideOfJMC);
	}
	[Guid("CC7BCB05-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugProcessEnum : ICorDebugEnum {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugProcessEnum : ICorDebugEnum {
#endif
#if !DNSPY_COMWRAPPERS
		void Skip(uint celt);
		void Reset();
		void Clone(out ICorDebugEnum ppEnum);
		void GetCount(out uint pcelt);
#endif
		void Next(uint celt, out ICorDebugProcess processes, out uint pceltFetched);
	}
	[Guid("CC7BCAF9-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugReferenceValue : ICorDebugValue {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugReferenceValue : ICorDebugValue {
#endif
#if !DNSPY_COMWRAPPERS
		[PreserveSig]
		int GetType(out uint pType);
		[PreserveSig]
		int GetSize(out uint pSize);
		[PreserveSig]
		int GetAddress(out ulong pAddress);
		void CreateBreakpoint(out ICorDebugValueBreakpoint ppBreakpoint);
#endif
		[PreserveSig]
		int IsNull(out int pbNull);
		[PreserveSig]
		int GetValue(out ulong pValue);
		[PreserveSig]
		int SetValue(ulong value);
		[PreserveSig]
		int Dereference(out ICorDebugValue ppValue);
		void DereferenceStrong(out ICorDebugValue ppValue);
	}
	[Guid("CC7BCB0B-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugRegisterSet {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugRegisterSet {
#endif
		void GetRegistersAvailable(out ulong pAvailable);
		void GetRegisters(ulong mask, uint regCount, ICorDebugRegisterSet regBuffer);
		void SetRegisters(ulong mask, uint regCount, ref ulong regBuffer);
		void GetThreadContext(uint contextSize, ICorDebugRegisterSet context);
		void SetThreadContext(uint contextSize, ICorDebugRegisterSet context);
	}
	[Guid("6DC7BA3F-89BA-4459-9EC1-9D60937B468D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugRegisterSet2 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugRegisterSet2 {
#endif
		void GetRegistersAvailable(uint numChunks, out byte availableRegChunks);
		void GetRegisters(uint maskCount, ref byte mask, uint regCount, out ulong regBuffer);
		void SetRegisters(uint maskCount, ref byte mask, uint regCount, ref ulong regBuffer);
	}
	[Guid("D5EBB8E2-7BBE-4C1D-98A6-A3C04CBDEF64")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugRemote {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugRemote {
#endif
		void CreateProcessEx(ICorDebugRemoteTarget pRemoteTarget, [MarshalAs(UnmanagedType.LPWStr)] string lpApplicationName, [MarshalAs(UnmanagedType.LPWStr)] string lpCommandLine, IntPtr lpProcessAttributes, IntPtr lpThreadAttributes, int bInheritHandles, ProcessCreationFlags dwCreationFlags, IntPtr lpEnvironment, [MarshalAs(UnmanagedType.LPWStr)] string lpCurrentDirectory, ref STARTUPINFO lpStartupInfo, ref PROCESS_INFORMATION lpProcessInformation, CorDebugCreateProcessFlags debuggingFlags, out ICorDebugProcess ppProcess);
		void DebugActiveProcessEx(ICorDebugRemoteTarget pRemoteTarget, uint dwProcessId, int fWin32Attach, out ICorDebugProcess ppProcess);
	}
	[Guid("C3ED8383-5A49-4CF5-B4B7-01864D9E582D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugRemoteTarget {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugRemoteTarget {
#endif
		void GetHostName(uint cchHostName, out uint pcchHostName, ICorDebugRemoteTarget szHostName);
	}
	[Guid("879CAC0A-4A53-4668-B8E3-CB8473CB187F")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugRuntimeUnwindableFrame : ICorDebugFrame {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugRuntimeUnwindableFrame : ICorDebugFrame {
#endif
#if !DNSPY_COMWRAPPERS
		[PreserveSig]
		int GetChain(out ICorDebugChain ppChain);
		[PreserveSig]
		int GetCode(out ICorDebugCode ppCode);
		[PreserveSig]
		int GetFunction(out ICorDebugFunction ppFunction);
		[PreserveSig]
		int GetFunctionToken(out uint pToken);
		[PreserveSig]
		int GetStackRange(out ulong pStart, out ulong pEnd);
		[PreserveSig]
		int GetCaller(out ICorDebugFrame ppFrame);
		[PreserveSig]
		int GetCallee(out ICorDebugFrame ppFrame);
		[PreserveSig]
		int CreateStepper(out ICorDebugStepper ppStepper);
#endif
	}
	[Guid("A0647DE9-55DE-4816-929C-385271C64CF7")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugStackWalk {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugStackWalk {
#endif
		void GetContext(uint contextFlags, uint contextBufSize, out uint contextSize, out byte contextBuf);
		void SetContext(CorDebugSetContextFlag flag, uint contextSize, ref byte context);
		void Next();
		void GetFrame(out ICorDebugFrame pFrame);
	}
	[Guid("CBF9DA63-F68D-4BBB-A21C-15A45EAADF5B")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	unsafe partial interface ICorDebugStaticFieldSymbol {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	unsafe partial interface ICorDebugStaticFieldSymbol {
#endif
		void GetName(uint cchName, out uint pcchName, char* szName);
		void GetSize(out uint pcbSize);
		void GetAddress(out ulong pRVA);
	}
	[Guid("CC7BCAEC-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugStepper {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugStepper {
#endif
		[PreserveSig]
		int IsActive(out int pbActive);
		[PreserveSig]
		int Deactivate();
		[PreserveSig]
		int SetInterceptMask(CorDebugIntercept mask);
		[PreserveSig]
		int SetUnmappedStopMask(CorDebugUnmappedStop mask);
		[PreserveSig]
		int Step(int bStepIn);
		[PreserveSig]
		int StepRange(int bStepIn, [MarshalAs(UnmanagedType.LPArray)] [In] StepRange[] ranges, uint cRangeCount);
		[PreserveSig]
		int StepOut();
		[PreserveSig]
		int SetRangeIL(int bIL);
	}
	[Guid("C5B6E9C3-E7D1-4A8E-873B-7F047F0706F7")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugStepper2 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugStepper2 {
#endif
		[PreserveSig]
		int SetJMC(int fIsJMCStepper);
	}
	[Guid("CC7BCB04-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugStepperEnum : ICorDebugEnum {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugStepperEnum : ICorDebugEnum {
#endif
#if !DNSPY_COMWRAPPERS
		void Skip(uint celt);
		void Reset();
		void Clone(out ICorDebugEnum ppEnum);
		void GetCount(out uint pcelt);
#endif
		[PreserveSig]
		int Next(uint celt, out ICorDebugStepper steppers, out uint pceltFetched);
	}
	[Guid("CC7BCAFD-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugStringValue : ICorDebugHeapValue {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugStringValue : ICorDebugHeapValue {
#endif
#if !DNSPY_COMWRAPPERS
		[PreserveSig]
		int GetType(out uint pType);
		[PreserveSig]
		int GetSize(out uint pSize);
		[PreserveSig]
		int GetAddress(out ulong pAddress);
		void CreateBreakpoint(out ICorDebugValueBreakpoint ppBreakpoint);
		void IsValid(out int pbValid);
		void CreateRelocBreakpoint(out ICorDebugValueBreakpoint ppBreakpoint);
#endif
		[PreserveSig]
		int GetLength(out uint pcchString);
		[PreserveSig]
		int GetString(uint cchString, out uint pcchString, IntPtr szString);
	}
	[Guid("3948A999-FD8A-4C38-A708-8A71E9B04DBB")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugSymbolProvider {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugSymbolProvider {
#endif
		void GetStaticFieldSymbols(uint cbSignature, ref byte typeSig, uint cRequestedSymbols, out uint pcFetchedSymbols, ICorDebugSymbolProvider pSymbols);
		void GetInstanceFieldSymbols(uint cbSignature, ref byte typeSig, uint cRequestedSymbols, out uint pcFetchedSymbols, ICorDebugSymbolProvider pSymbols);
		void GetMethodLocalSymbols(uint nativeRVA, uint cRequestedSymbols, out uint pcFetchedSymbols, ICorDebugSymbolProvider pSymbols);
		void GetMethodParameterSymbols(uint nativeRVA, uint cRequestedSymbols, out uint pcFetchedSymbols, ICorDebugSymbolProvider pSymbols);
		void GetMergedAssemblyRecords(uint cRequestedRecords, out uint pcFetchedRecords, ICorDebugSymbolProvider pRecords);
		void GetMethodProps(uint codeRva, out uint pMethodToken, out uint pcGenericParams, uint cbSignature, out uint pcbSignature, ICorDebugSymbolProvider signature);
		void GetTypeProps(uint vtableRva, uint cbSignature, out uint pcbSignature, ICorDebugSymbolProvider signature);
		void GetCodeRange(uint codeRva, out uint pCodeStartAddress, ref uint pCodeSize);
		void GetAssemblyImageBytes(ulong rva, uint length, out ICorDebugMemoryBuffer ppMemoryBuffer);
		void GetObjectSize(uint cbSignature, ref byte typeSig, out uint pObjectSize);
		void GetAssemblyImageMetadata(out ICorDebugMemoryBuffer ppMemoryBuffer);
	}
	[Guid("F9801807-4764-4330-9E67-4F685094165E")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugSymbolProvider2 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugSymbolProvider2 {
#endif
		void GetGenericDictionaryInfo(out ICorDebugMemoryBuffer ppMemoryBuffer);
		void GetFrameProps(uint codeRva, out uint pCodeStartRva, out uint pParentFrameStartRva);
	}
	[Guid("938C6D66-7FB6-4F69-B389-425B8987329B")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugThread {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugThread {
#endif
		[PreserveSig]
		int GetProcess(out ICorDebugProcess ppProcess);
		[PreserveSig]
		int GetID(out int pdwThreadId);
		[PreserveSig]
		int GetHandle(out IntPtr phThreadHandle);
		[PreserveSig]
		int GetAppDomain(out ICorDebugAppDomain ppAppDomain);
		[PreserveSig]
		int SetDebugState(CorDebugThreadState state);
		[PreserveSig]
		int GetDebugState(out CorDebugThreadState pState);
		[PreserveSig]
		int GetUserState(out CorDebugUserState pState);
		[PreserveSig]
		int GetCurrentException(out ICorDebugValue ppExceptionObject);
		void ClearCurrentException();
		[PreserveSig]
		int CreateStepper(out ICorDebugStepper ppStepper);
		[PreserveSig]
		int EnumerateChains(out ICorDebugChainEnum ppChains);
		[PreserveSig]
		int GetActiveChain(out ICorDebugChain ppChain);
		[PreserveSig]
		int GetActiveFrame(out ICorDebugFrame ppFrame);
		void GetRegisterSet(out ICorDebugRegisterSet ppRegisters);
		[PreserveSig]
		int CreateEval(out ICorDebugEval ppEval);
		[PreserveSig]
		int GetObject(out ICorDebugValue ppObject);
	}
	[Guid("2BD956D9-7B07-4BEF-8A98-12AA862417C5")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugThread2 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugThread2 {
#endif
		void GetActiveFunctions(uint cFunctions, out uint pcFunctions, ICorDebugThread2 pFunctions);
		void GetConnectionID(out uint pdwConnectionId);
		[PreserveSig]
		int GetTaskID(out ulong pTaskId);
		[PreserveSig]
		int GetVolatileOSThreadID(out int pdwTid);
		[PreserveSig]
		int InterceptCurrentException(ICorDebugFrame pFrame);
	}
	[Guid("F8544EC3-5E4E-46C7-8D3E-A52B8405B1F5")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugThread3 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugThread3 {
#endif
		void CreateStackWalk(out ICorDebugStackWalk ppStackWalk);
		void GetActiveInternalFrames(uint cInternalFrames, out uint pcInternalFrames, ICorDebugThread3 ppInternalFrames);
	}
	[Guid("1A1F204B-1C66-4637-823F-3EE6C744A69C")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugThread4 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugThread4 {
#endif
		void HasUnhandledException();
		void GetBlockingObjects(out ICorDebugBlockingObjectEnum ppBlockingObjectEnum);
		[PreserveSig]
		int GetCurrentCustomDebuggerNotification(out ICorDebugValue ppNotificationObject);
	}
	[Guid("CC7BCB06-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugThreadEnum : ICorDebugEnum {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugThreadEnum : ICorDebugEnum {
#endif
#if !DNSPY_COMWRAPPERS
		void Skip(uint celt);
		void Reset();
		void Clone(out ICorDebugEnum ppEnum);
		void GetCount(out uint pcelt);
#endif
		[PreserveSig]
		int Next(uint celt, out ICorDebugThread threads, out uint pceltFetched);
	}
	[Guid("D613F0BB-ACE1-4C19-BD72-E4C08D5DA7F5")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugType {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugType {
#endif
		[PreserveSig]
		int GetType(out CorElementType ty);
		[PreserveSig]
		int GetClass(out ICorDebugClass ppClass);
		[PreserveSig]
		int EnumerateTypeParameters(out ICorDebugTypeEnum ppTyParEnum);
		[PreserveSig]
		int GetFirstTypeParameter(out ICorDebugType value);
		[PreserveSig]
		int GetBase(out ICorDebugType pBase);
		[PreserveSig]
		int GetStaticFieldValue(uint fieldDef, ICorDebugFrame pFrame, out ICorDebugValue ppValue);
		[PreserveSig]
		int GetRank(out uint pnRank);
	}
	[Guid("10F27499-9DF2-43CE-8333-A321D7C99CB4")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugTypeEnum : ICorDebugEnum {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugTypeEnum : ICorDebugEnum {
#endif
#if !DNSPY_COMWRAPPERS
		void Skip(uint celt);
		void Reset();
		void Clone(out ICorDebugEnum ppEnum);
		void GetCount(out uint pcelt);
#endif
		[PreserveSig]
		int Next(uint celt, out ICorDebugType values, out uint pceltFetched);
	}
	[Guid("5263E909-8CB5-11D3-BD2F-0000F80849BD")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugUnmanagedCallback {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugUnmanagedCallback {
#endif
		void DebugEvent(UIntPtr pDebugEvent, int fOutOfBand);
	}
	[Guid("CC7BCAF7-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugValue {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugValue {
#endif
		[PreserveSig]
		int GetType(out CorElementType pType);
		[PreserveSig]
		int GetSize(out uint pSize);
		[PreserveSig]
		int GetAddress(out ulong pAddress);
		void CreateBreakpoint(out ICorDebugValueBreakpoint ppBreakpoint);
	}
	[Guid("5E0B54E7-D88A-4626-9420-A691E0A78B49")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugValue2 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugValue2 {
#endif
		[PreserveSig]
		int GetExactType(out ICorDebugType ppType);
	}
	[Guid("565005FC-0F8A-4F3E-9EDB-83102B156595")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugValue3 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugValue3 {
#endif
		[PreserveSig]
		int GetSize64(out ulong pSize);
	}
	[Guid("CC7BCAEB-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugValueBreakpoint : ICorDebugBreakpoint {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugValueBreakpoint : ICorDebugBreakpoint {
#endif
#if !DNSPY_COMWRAPPERS
		[PreserveSig]
		int Activate(int bActive);
		[PreserveSig]
		int IsActive(out int pbActive);
#endif
		void GetValue(out ICorDebugValue ppValue);
	}
	[Guid("CC7BCB0A-8A68-11D2-983C-0000F808342D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugValueEnum : ICorDebugEnum {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugValueEnum : ICorDebugEnum {
#endif
#if !DNSPY_COMWRAPPERS
		void Skip(uint celt);
		void Reset();
		void Clone(out ICorDebugEnum ppEnum);
		void GetCount(out uint pcelt);
#endif
		[PreserveSig]
		int Next(uint celt, out ICorDebugValue values, out uint pceltFetched);
	}
	[Guid("707E8932-1163-48D9-8A93-F5B1F480FBB7")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	unsafe partial interface ICorDebugVariableSymbol {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	unsafe partial interface ICorDebugVariableSymbol {
#endif
		void GetName(uint cchName, out uint pcchName, char* szName);
		void GetSize(out uint pcbValue);
		void GetValue(uint offset, uint cbContext, ref byte context, uint cbValue, out uint pcbValue, ICorDebugVariableSymbol pValue);
		void SetValue(uint offset, uint threadID, uint cbContext, ref byte context, uint cbValue, ref byte pValue);
		void GetSlotIndex(out uint pSlotIndex);
	}
	[Guid("F69126B7-C787-4F6B-AE96-A569786FC670")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICorDebugVirtualUnwinder {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICorDebugVirtualUnwinder {
#endif
		void GetContext(uint contextFlags, uint cbContextBuf, out uint contextSize, out byte contextBuf);
		void Next();
	}
	enum ILCodeKind {
		ILCODE_ORIGINAL_IL = 1,
		ILCODE_REJIT_IL
	}
	[Guid("0C733A30-2A1C-11CE-ADE5-00AA0044773D")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ISequentialStream {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ISequentialStream {
#endif
		void RemoteRead(out byte pv, uint cb, out uint pcbRead);
		void RemoteWrite(ref byte pv, uint cb, out uint pcbWritten);
	}
	[Guid("0000000C-0000-0000-C000-000000000046")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface IStream : ISequentialStream {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface IStream : ISequentialStream {
#endif
#if !DNSPY_COMWRAPPERS
		void RemoteRead(out byte pv, uint cb, out uint pcbRead);
		void RemoteWrite(ref byte pv, uint cb, out uint pcbWritten);
#endif
		void RemoteSeek(LARGE_INTEGER dlibMove, uint dwOrigin, out ULARGE_INTEGER plibNewPosition);
		void SetSize(ULARGE_INTEGER libNewSize);
		void RemoteCopyTo(IStream pstm, ULARGE_INTEGER cb, out ULARGE_INTEGER pcbRead, out ULARGE_INTEGER pcbWritten);
		void Commit(uint grfCommitFlags);
		void Revert();
		void LockRegion(ULARGE_INTEGER libOffset, ULARGE_INTEGER cb, uint dwLockType);
		void UnlockRegion(ULARGE_INTEGER libOffset, ULARGE_INTEGER cb, uint dwLockType);
		void Stat(out tagSTATSTG pstatstg, uint grfStatFlag);
		void Clone(out IStream ppstm);
	}
	struct tagSTATSTG {
		// LPWSTR
		public IntPtr pwcsName;
		public uint type;
		public ULARGE_INTEGER cbSize;
		public FILETIME mtime;
		public FILETIME ctime;
		public FILETIME atime;
		public uint grfMode;
		public uint grfLocksSupported;
		public Guid clsid;
		public uint grfStateBits;
		public uint reserved;
	}
	enum WriteableMetadataUpdateMode {
		LegacyCompatPolicy,
		AlwaysShowUpdates
	}
}
#pragma warning restore CS0649
#pragma warning restore CS0108 // Member hides inherited member; missing new keyword
