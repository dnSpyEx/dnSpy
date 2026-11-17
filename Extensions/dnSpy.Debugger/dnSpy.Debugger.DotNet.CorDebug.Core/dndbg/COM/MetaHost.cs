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
using dndbg.COM.CorDebug;

namespace dndbg.COM.MetaHost {
	enum METAHOST_POLICY_FLAGS {
		METAHOST_POLICY_HIGHCOMPAT,
		METAHOST_POLICY_APPLY_UPGRADE_POLICY = 8,
		METAHOST_POLICY_EMULATE_EXE_LAUNCH = 16,
		METAHOST_POLICY_SHOW_ERROR_DIALOG = 32,
		METAHOST_POLICY_USE_PROCESS_IMAGE_PATH = 64,
		METAHOST_POLICY_ENSURE_SKU_SUPPORTED = 128,
		METAHOST_POLICY_IGNORE_ERROR_MODE = 4096
	}
	[Guid("00000100-0000-0000-C000-000000000046")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface IEnumUnknown {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface IEnumUnknown {
#endif
		[PreserveSig]
		int Next(uint celt, out IntPtr rgelt, out uint pceltFetched);
		void Skip(uint celt);
		void Reset();
		void Clone(out IEnumUnknown ppenum);
	}
	[Guid("D332DB9E-B9B3-4125-8207-A14884F53216")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	unsafe partial interface ICLRMetaHost {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	unsafe partial interface ICLRMetaHost {
#endif
		IntPtr GetRuntime([MarshalAs(UnmanagedType.LPWStr)] string pwzVersion, ref Guid riid);
		void GetVersionFromFile([MarshalAs(UnmanagedType.LPWStr)] string pwzFilePath, char* pwzBuffer, ref uint pcchBuffer);
		[PreserveSig]
		int EnumerateInstalledRuntimes(out IEnumUnknown ppEnumerator);
		[PreserveSig]
		int EnumerateLoadedRuntimes(IntPtr hndProcess, out IEnumUnknown ppEnumerator);
		void RequestRuntimeLoadedNotification(ICLRMetaHost pCallbackFunction);
		IntPtr QueryLegacyV2RuntimeBinding(ref Guid riid);
		void ExitProcess(int iExitCode);
	}
	[Guid("BD39D1D2-BA2F-486A-89B0-B4B0CB466891")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	unsafe partial interface ICLRRuntimeInfo {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	unsafe partial interface ICLRRuntimeInfo {
#endif
		[PreserveSig]
		int GetVersionString(char* pwzBuffer, ref uint pcchBuffer);
		[PreserveSig]
		int GetRuntimeDirectory(char* pwzBuffer, ref uint pcchBuffer);
		int IsLoaded(IntPtr hndProcess);
		void LoadErrorString(uint iResourceID, char* pwzBuffer, ref uint pcchBuffer, int iLocaleID);
		IntPtr LoadLibrary([MarshalAs(UnmanagedType.LPWStr)] string pwzDllName);
		IntPtr GetProcAddress([MarshalAs(UnmanagedType.LPStr)] string pszProcName);
		IntPtr GetInterface(ref Guid rclsid, ref Guid riid);
		int IsLoadable();
		void SetDefaultStartupFlags(uint dwStartupFlags, [MarshalAs(UnmanagedType.LPWStr)] string pwzHostConfigFile);
		void GetDefaultStartupFlags(out uint pdwStartupFlags, char* pwzHostConfigFile, ref uint pcchHostConfigFile);
		void BindAsLegacyV2Runtime();
		void IsStarted(out int pbStarted, out uint pdwStartupFlags);
	}
	[Guid("E2190695-77B2-492E-8E14-C4B3A7FDD593")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	unsafe partial interface ICLRMetaHostPolicy {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	unsafe partial interface ICLRMetaHostPolicy {
#endif
		IntPtr GetRequestedRuntime(METAHOST_POLICY_FLAGS dwPolicyFlags, [MarshalAs(UnmanagedType.LPWStr)] string pwzBinary, IStream pCfgStream, char* pwzVersion, ref uint pcchVersion, char* pwzImageVersion, ref uint pcchImageVersion, out uint pdwConfigFlags, ref Guid riid);
	}
	[Guid("E04E2FF1-DCFD-45D5-BCD1-16FFF2FAF7BA")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICLRDebuggingLibraryProvider2 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICLRDebuggingLibraryProvider2 {
#endif
		[PreserveSig]
		int ProvideLibrary2([MarshalAs(UnmanagedType.LPWStr)] string pwszFileName, int dwTimestamp, int dwSizeOfImage, out IntPtr ppResolvedModulePath);
	}
	[Guid("DE3AAB18-46A0-48B4-BF0D-2C336E69EA1B")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface ICLRDebuggingLibraryProvider3 {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface ICLRDebuggingLibraryProvider3 {
#endif
		[PreserveSig]
		int ProvideWindowsLibrary([MarshalAs(UnmanagedType.LPWStr)] string pwszFileName, [MarshalAs(UnmanagedType.LPWStr)] string pwszRuntimeModule, LIBRARY_PROVIDER_INDEX_TYPE indexType, int dwTimestamp, int dwSizeOfImage, out IntPtr ppResolvedModulePath);
		[PreserveSig]
		int ProvideUnixLibrary([MarshalAs(UnmanagedType.LPWStr)] string pwszFileName, [MarshalAs(UnmanagedType.LPWStr)] string pwszRuntimeModule, LIBRARY_PROVIDER_INDEX_TYPE indexType, [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 4)] [In] byte[] pbBuildId, int iBuildIdSize, out IntPtr ppResolvedModulePath);
	}
	enum LIBRARY_PROVIDER_INDEX_TYPE {
		Unknown,
		Identity,
		Runtime,
	}
}
