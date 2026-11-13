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

using System.Collections.Generic;
using dnSpy.Contracts.Decompiler;
using dnSpy.Contracts.Documents;

namespace dnSpy.Contracts.Avalonia.Menus {
	/// <summary>
	/// Where a command was invoked from
	/// </summary>
	public enum MenuCommandSource {
		/// <summary>
		/// The main menu
		/// </summary>
		MainMenu,

		/// <summary>
		/// The tree view's context menu
		/// </summary>
		TreeViewContextMenu,

		/// <summary>
		/// The code viewer's context menu
		/// </summary>
		CodeViewerContextMenu,

		/// <summary>
		/// A keyboard shortcut (<see cref="ExportMenuCommandAttribute.InputGesture"/>)
		/// </summary>
		KeyboardShortcut,
	}

	/// <summary>
	/// The state of the main window that a <see cref="IMenuCommand"/> can use. It's created when a
	/// menu is opened or when the command is executed.
	/// </summary>
	public interface IMenuCommandContext {
		/// <summary>
		/// Where the command was invoked from
		/// </summary>
		MenuCommandSource Source { get; }

		/// <summary>
		/// The loaded documents
		/// </summary>
		IDsDocumentService DocumentService { get; }

		/// <summary>
		/// The selected decompiler
		/// </summary>
		IDecompiler Decompiler { get; }

		/// <summary>
		/// The selected tree node's reference or null if no node is selected or if the node has no
		/// reference (eg. a namespace or a folder). It's eg. a <see cref="IDsDocument"/>, a
		/// <c>dnlib.DotNet.TypeDef</c>, <c>MethodDef</c>, <c>FieldDef</c>, <c>PropertyDef</c>,
		/// <c>EventDef</c>, <c>AssemblyRef</c>, <c>ModuleRef</c> or <c>Resource</c>.
		/// </summary>
		object? SelectedReference { get; }

		/// <summary>
		/// The references of all selected tree nodes (the nodes without a reference are ignored)
		/// </summary>
		IReadOnlyList<object> SelectedReferences { get; }

		/// <summary>
		/// The document (assembly or module) that contains the selected tree node or null
		/// </summary>
		IDsDocument? SelectedDocument { get; }

		/// <summary>
		/// The selected tree node's text (eg. a namespace) or null if no node is selected
		/// </summary>
		string? SelectedNodeText { get; }

		/// <summary>
		/// The reference of the tree node that the active tab shows or null
		/// </summary>
		object? ActiveTabReference { get; }

		/// <summary>
		/// The active tab's decompiled code
		/// </summary>
		string ActiveTabText { get; }

		/// <summary>
		/// The caret offset in <see cref="ActiveTabText"/>
		/// </summary>
		int CaretOffset { get; }

		/// <summary>
		/// The reference at the caret (eg. a <c>dnlib.DotNet.IMemberRef</c>, a local or a parameter)
		/// or null
		/// </summary>
		object? CaretReference { get; }

		/// <summary>
		/// Shows a message box. It doesn't wait until it's closed.
		/// </summary>
		/// <param name="message">Message</param>
		/// <param name="title">Title or null</param>
		void ShowMessage(string message, string? title = null);

		/// <summary>
		/// Shows text or a UI control in the tool panel below the tabs
		/// </summary>
		/// <param name="id">Id of the tool panel. If it's already shown, its content is replaced.</param>
		/// <param name="header">Header</param>
		/// <param name="content">A <see cref="string"/> (shown read-only) or a UI control (an
		/// <c>Avalonia.Controls.Control</c>; the extension must reference Avalonia)</param>
		void ShowToolPanel(string id, string header, object content);

		/// <summary>
		/// Selects the tree node of a reference and decompiles it. Returns false if the reference
		/// wasn't found.
		/// </summary>
		/// <param name="reference">Reference, eg. a <c>dnlib.DotNet.IMemberRef</c> or a <see cref="IDsDocument"/></param>
		/// <param name="newTab">true to show it in a new tab</param>
		/// <returns></returns>
		bool GoToReference(object reference, bool newTab = false);
	}
}
