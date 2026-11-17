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

using System.Resources;

namespace dnSpy.Debugger.DotNet.CorDebug.UI.Properties {
	// The strings are in dnSpy.Debugger.DotNet.CorDebug.Core. ResourceHelper looks for a class with a ResourceManager property in a
	// *.Properties namespace of the assembly that has the "res:" strings (eg. the menu item attributes in this assembly).
	static class ResourceManagerProvider {
		public static ResourceManager ResourceManager => dnSpy.Debugger.DotNet.CorDebug.Properties.dnSpy_Debugger_DotNet_CorDebug_Resources.ResourceManager;
	}
}
