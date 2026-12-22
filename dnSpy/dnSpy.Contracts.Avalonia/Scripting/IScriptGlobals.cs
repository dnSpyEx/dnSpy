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
using System.Collections.Generic;
using System.Threading;
using dnlib.DotNet;
using dnSpy.Contracts.Decompiler;
using dnSpy.Contracts.Documents;
using dnSpy.Contracts.Text;

namespace dnSpy.Contracts.Scripting {
	/// <summary>
	/// The globals of the scripts in dnSpy.Avalonia's C# Interactive window
	/// </summary>
	public interface IScriptGlobals {
		/// <summary>
		/// Raised when the script gets reset
		/// </summary>
		event EventHandler? ScriptResetting;

		/// <summary>
		/// Canceled when the script gets reset
		/// </summary>
		CancellationToken Token { get; }

		/// <summary>
		/// Loaded files
		/// </summary>
		IDsDocumentService DocumentService { get; }

		/// <summary>
		/// All loaded .NET modules
		/// </summary>
		IEnumerable<ModuleDef> Modules { get; }

		/// <summary>
		/// The definition or reference that's shown in the active tab or null
		/// </summary>
		object? Current { get; }

		/// <summary>
		/// The selected decompiler
		/// </summary>
		IDecompiler Decompiler { get; }

		/// <summary>
		/// Prints text
		/// </summary>
		/// <param name="value">Value</param>
		/// <param name="color">Color</param>
		void Print(object? value, TextColor color = TextColor.ReplScriptOutputText);

		/// <summary>
		/// Prints text and a new line
		/// </summary>
		/// <param name="value">Value</param>
		/// <param name="color">Color</param>
		void PrintLine(object? value = null, TextColor color = TextColor.ReplScriptOutputText);

		/// <summary>
		/// Shows a definition, eg. a type or a method. Returns false if it wasn't found.
		/// </summary>
		/// <param name="reference">Reference</param>
		/// <param name="newTab">true to show it in a new tab</param>
		/// <returns></returns>
		bool GoTo(object reference, bool newTab = false);

		/// <summary>
		/// Decompiles a type, method, field, property or event
		/// </summary>
		/// <param name="member">Member</param>
		/// <returns></returns>
		string Decompile(IMemberDef member);

		/// <summary>
		/// Executes code on the UI thread
		/// </summary>
		/// <param name="action">Code</param>
		void UI(Action action);

		/// <summary>
		/// Executes code on the UI thread
		/// </summary>
		/// <typeparam name="T">Return type</typeparam>
		/// <param name="func">Code</param>
		/// <returns></returns>
		T UI<T>(Func<T> func);

		/// <summary>
		/// Resolves an exported service
		/// </summary>
		/// <typeparam name="T">Type of the service</typeparam>
		/// <returns></returns>
		T Resolve<T>() where T : class;
	}
}
