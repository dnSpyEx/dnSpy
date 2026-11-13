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
using dnlib.DotNet.Emit;
using dnSpy.Contracts.Documents;

namespace dnSpy.Search {
	/// <summary>
	/// A search match. <see cref="Object"/> is the matched object: an <see cref="AssemblyDef"/>, <see cref="ModuleDef"/>,
	/// <see cref="dnSpy.Contracts.Decompiler.NamespaceReference"/>, <see cref="TypeDef"/>, other member or <see cref="ParamDef"/>
	/// (custom attributes), <see cref="AssemblyRef"/>, <see cref="ModuleRef"/>, <see cref="Resource"/>,
	/// <see cref="dnlib.DotNet.Resources.ResourceElement"/> or a non-.NET <see cref="IDsDocument"/>.
	/// </summary>
	sealed class SearchMatch {
		public object Object { get; }

		/// <summary>
		/// Where it was found, eg. the declaring type or namespace (a <see cref="dnSpy.Contracts.Decompiler.NamespaceReference"/>)
		/// </summary>
		public object? Location { get; }

		/// <summary>
		/// The module (or non-.NET file) that contains the match
		/// </summary>
		public IDsDocument Document { get; }

		/// <summary>
		/// The matched instruction if a literal was found in a method body
		/// </summary>
		public SearchBodyMatch? Body { get; }

		public SearchMatch(object @object, object? location, IDsDocument document, SearchBodyMatch? body = null) {
			Object = @object;
			Location = location;
			Document = document;
			Body = body;
		}
	}

	sealed class SearchBodyMatch {
		public uint ILOffset { get; }
		public OpCode OpCode { get; }
		public object? Operand { get; }

		public SearchBodyMatch(uint ilOffset, OpCode opCode, object? operand) {
			ILOffset = ilOffset;
			OpCode = opCode;
			Operand = operand;
		}
	}
}
