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
using System.Runtime.InteropServices;
using System.Text;
using dndbg.COM.CorDebug;
using dndbg.COM.MetaHost;
using dnSpy.Debugger.DotNet.CorDebug.Utilities;

namespace dndbg.Engine {
	static class DebuggeeVersionDetector {
		public static string GetVersion(string filename) => TryGetVersion(filename) ??
															DotNetHelpers.GetLatestInstalledFrameworkVersion() ??
#if NETFRAMEWORK
															RuntimeEnvironment.GetSystemVersion();
#else
															"v4.0.30319";
#endif

		public static string? TryGetVersion(string filename) {
			try {
				var clsid = new Guid("2EBCD49A-1B47-4A61-B13A-4A03701E594B");
				var mhp = ComHelpers.CLRCreateInstance<ICLRMetaHostPolicy>(clsid);
				Guid riid;

				// GetRequestedRuntime() automatically reads the *.config file if it exists so
				// we don't need to send in a stream with its contents.
				const IStream? configStream = null;
				const int STRING_LEN = 1024;
				var version = new char[STRING_LEN];
				uint versionLength = (uint)version.Length;
				var imageVersion = new char[STRING_LEN];
				uint imageVersionLength = (uint)imageVersion.Length;
				riid = typeof(ICLRRuntimeInfo).GUID;

				unsafe {
					fixed (char* pVersion = version)
					fixed (char* pImageVersion = imageVersion) {
						var rt = mhp.GetRequestedRuntime(
								METAHOST_POLICY_FLAGS.METAHOST_POLICY_HIGHCOMPAT,
								filename,
								configStream,
								pVersion,
								ref versionLength,
								pImageVersion,
								ref imageVersionLength,
								out uint configFlags,
								ref riid);
						if (rt != IntPtr.Zero)
							Marshal.Release(rt);
					}
				}

				int len = Array.IndexOf(version, '\0');
				return new string(version, 0, len < 0 ? version.Length : len);
			}
			catch (COMException) {
			}

			return null;
		}
	}
}
