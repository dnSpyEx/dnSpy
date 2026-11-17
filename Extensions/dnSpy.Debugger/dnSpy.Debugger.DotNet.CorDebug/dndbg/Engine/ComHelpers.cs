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
#if DNSPY_COMWRAPPERS
using System.Runtime.InteropServices.Marshalling;
#endif

namespace dndbg.Engine {
	// COM helpers that work with built-in COM interop ([ComImport], Windows only) and with source generated
	// COM interfaces (DNSPY_COMWRAPPERS, all OSes). The generated marshallers' ComWrappers instance is used so
	// the same native object always gets the same RCW like built-in COM (COMObject<T>.Equals() depends on it).
	static unsafe class ComHelpers {
		// Calls a method that copies a string to a buffer: first to get the length, then to get the string
		public delegate int GetStringFunc(uint cchBuffer, out uint pcchString, char* buffer);

		// Returns null if it failed
		public static string? GetString(GetStringFunc func) {
			int hr = func(0, out uint cch, null);
			if (hr < 0)
				return null;
			if (cch == 0)
				return string.Empty;
			var buffer = new char[cch];
			fixed (char* p = buffer)
				hr = func(cch, out cch, p);
			if (hr < 0)
				return null;
			// The length includes the terminating zero
			int len = Array.IndexOf(buffer, '\0');
			return new string(buffer, 0, len < 0 ? buffer.Length : len);
		}

		// Gets the RCW of a COM pointer that the caller doesn't own (eg. a callback argument)
		public static T? GetObject<T>(IntPtr ptr) where T : class {
			if (ptr == IntPtr.Zero)
				return null;
#if DNSPY_COMWRAPPERS
			return ComInterfaceMarshaller<T>.ConvertToManaged((void*)ptr);
#else
			return (T)Marshal.GetObjectForIUnknown(ptr);
#endif
		}

		// Gets the RCW of a COM pointer the caller owns (eg. an out parameter) and releases the pointer
		public static T? GetObjectAndRelease<T>(IntPtr ptr) where T : class {
			if (ptr == IntPtr.Zero)
				return null;
			try {
				return GetObject<T>(ptr);
			}
			finally {
				Marshal.Release(ptr);
			}
		}

		// Calls a method that copies a string to a buffer and updates the length (it includes the terminating zero)
		public delegate int GetStringFunc2(char* buffer, ref uint pcchBuffer);

		public static string? GetString(GetStringFunc2 func) {
			uint cch = 0;
			// Fails with ERROR_INSUFFICIENT_BUFFER and updates the length
			func(null, ref cch);
			if (cch == 0)
				return null;
			var buffer = new char[cch];
			int hr;
			fixed (char* p = buffer)
				hr = func(p, ref cch);
			if (hr < 0)
				return null;
			int len = Array.IndexOf(buffer, '\0');
			return new string(buffer, 0, len < 0 ? buffer.Length : len);
		}

		// Creates a .NET Framework (mscoree.dll) CLR hosting object
		public static T CLRCreateInstance<T>(Guid clsid) where T : class {
			var riid = typeof(T).GUID;
			Marshal.ThrowExceptionForHR(dnSpy.Debugger.DotNet.CorDebug.Native.NativeMethods.CLRCreateInstance(ref clsid, ref riid, out var ptr));
			return GetObjectAndRelease<T>(ptr) ?? throw new InvalidOperationException();
		}

		// Gets a COM pointer (interface T) of a managed object, eg. a callback. The caller must release it.
		public static IntPtr GetComPointer<T>(T obj) where T : class {
#if DNSPY_COMWRAPPERS
			return (IntPtr)ComInterfaceMarshaller<T>.ConvertToUnmanaged(obj);
#else
			return Marshal.GetComInterfaceForObject(obj, typeof(T));
#endif
		}
	}
}
