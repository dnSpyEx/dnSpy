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

using Avalonia.Input;
using dnSpy.AsmEditor.Resources;

namespace dnSpy.Avalonia.AsmEditor {
	// Edits an image element (an image file in a byte array or stream element) or a serialized
	// System.Drawing.Bitmap/Icon (it's edited as an image file)
	sealed partial class ImageResourceElementDlg : DialogWindow {
		public ImageResourceElementDlg() {
			InitializeComponent();
			DataContextChanged += (s, e) => {
				if (DataContext is ImageResourceElementVM data)
					data.OpenFile = new OpenFile(this);
			};
			Opened += (s, e) => nameTextBox.Focus(NavigationMethod.Tab);
		}
	}
}
