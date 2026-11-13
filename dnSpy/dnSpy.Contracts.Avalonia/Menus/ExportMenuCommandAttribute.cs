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
using System.ComponentModel.Composition;

namespace dnSpy.Contracts.Avalonia.Menus {
	/// <summary>
	/// Context menus that a <see cref="IMenuCommand"/> can be shown in
	/// </summary>
	[Flags]
	public enum ContextMenus {
		/// <summary>
		/// No context menu
		/// </summary>
		None				= 0,

		/// <summary>
		/// The tree view's context menu
		/// </summary>
		TreeView			= 0x00000001,

		/// <summary>
		/// The code viewer's context menu
		/// </summary>
		CodeViewer			= 0x00000002,
	}

	/// <summary>Metadata</summary>
	public interface IMenuCommandMetadata {
		/// <summary>See <see cref="ExportMenuCommandAttribute.Header"/></summary>
		string? Header { get; }
		/// <summary>See <see cref="ExportMenuCommandAttribute.MainMenu"/></summary>
		string? MainMenu { get; }
		/// <summary>See <see cref="ExportMenuCommandAttribute.ContextMenus"/></summary>
		ContextMenus ContextMenus { get; }
		/// <summary>See <see cref="ExportMenuCommandAttribute.InputGesture"/></summary>
		string? InputGesture { get; }
		/// <summary>See <see cref="ExportMenuCommandAttribute.Group"/></summary>
		string? Group { get; }
		/// <summary>See <see cref="ExportMenuCommandAttribute.Order"/></summary>
		double Order { get; }
	}

	/// <summary>
	/// Exports a <see cref="IMenuCommand"/> instance
	/// </summary>
	[MetadataAttribute, AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
	public sealed class ExportMenuCommandAttribute : ExportAttribute, IMenuCommandMetadata {
		/// <summary>Constructor</summary>
		public ExportMenuCommandAttribute()
			: base(typeof(IMenuCommand)) {
		}

		/// <summary>
		/// Menu item header. An underscore marks the access key, eg. "_Count Types"
		/// </summary>
		public string? Header { get; set; }

		/// <summary>
		/// The top-level main menu that shows the command or null if it's not in the main menu, eg.
		/// <see cref="MenuConstants.MAIN_MENU_FILE"/>. A new top-level menu is created if it doesn't
		/// exist (the underscores aren't compared), eg. "_Example".
		/// </summary>
		public string? MainMenu { get; set; }

		/// <summary>
		/// The context menus that show the command
		/// </summary>
		public ContextMenus ContextMenus { get; set; }

		/// <summary>
		/// Keyboard shortcut or null, eg. "Ctrl+Alt+Q". It works when the main window is active.
		/// </summary>
		public string? InputGesture { get; set; }

		/// <summary>
		/// Group name. A separator is shown between commands in different groups.
		/// </summary>
		public string? Group { get; set; }

		/// <summary>
		/// Order of the command in its menu. Commands are sorted by <see cref="Group"/> (the group of the
		/// command with the lowest order comes first) and then by this value.
		/// </summary>
		public double Order { get; set; }
	}
}
