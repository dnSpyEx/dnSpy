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

using dnlib.DotNet;
using dnSpy.Contracts.Debugger;

namespace dnSpy.Debugger.DotNet.Metadata {
	// Loads modules from the debugged process' memory. The WPF GUI implements it (the modules are added to the
	// document tree view), it's optional in hosts without a UI.
	abstract class DbgInMemoryModuleService {
		public abstract ModuleDef? LoadModule(DbgModule module);
		public abstract ModuleDef? FindModule(DbgModule module);
		// Called by MemoryModuleDefDocument.UpdateMemory() on the UI thread
		public abstract void UpdateModuleMemory(MemoryModuleDefDocument document);
	}
}
