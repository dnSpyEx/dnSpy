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

namespace dnSpy.Contracts.Avalonia.Menus {
	/// <summary>
	/// A command in the main menu or in a context menu. Use <see cref="ExportMenuCommandAttribute"/> to export it.
	/// </summary>
	public interface IMenuCommand {
		/// <summary>
		/// Returns true if the menu item should be shown
		/// </summary>
		/// <param name="context">Context</param>
		/// <returns></returns>
		bool IsVisible(IMenuCommandContext context);

		/// <summary>
		/// Returns true if the command can be executed
		/// </summary>
		/// <param name="context">Context</param>
		/// <returns></returns>
		bool IsEnabled(IMenuCommandContext context);

		/// <summary>
		/// Executes the command
		/// </summary>
		/// <param name="context">Context</param>
		void Execute(IMenuCommandContext context);
	}

	/// <summary>
	/// A command that's always visible and enabled unless the methods are overridden
	/// </summary>
	public abstract class MenuCommandBase : IMenuCommand {
		/// <inheritdoc/>
		public virtual bool IsVisible(IMenuCommandContext context) => true;

		/// <inheritdoc/>
		public virtual bool IsEnabled(IMenuCommandContext context) => true;

		/// <inheritdoc/>
		public abstract void Execute(IMenuCommandContext context);
	}
}
