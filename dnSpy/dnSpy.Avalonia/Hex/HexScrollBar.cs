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
using Avalonia.Controls.Primitives;
using Avalonia.Layout;

namespace dnSpy.Avalonia.Hex {
	// The vertical scroll bar of a hex editor
	sealed class HexScrollBar : ScrollBar {
		readonly HexEditor editor;
		bool isUpdating;

		protected override Type StyleKeyOverride => typeof(ScrollBar);

		public HexScrollBar(HexEditor editor) {
			this.editor = editor;
			Orientation = Orientation.Vertical;
			AllowAutoHide = false;
			SmallChange = 1;
			ValueChanged += (s, e) => {
				if (!isUpdating)
					editor.TopLine = (long)Math.Round(e.NewValue);
			};
			editor.ScrollChanged += (s, e) => Update();
		}

		void Update() {
			isUpdating = true;
			try {
				// The scroll bar uses doubles, the line count is small enough (size / 16)
				Maximum = editor.MaxTopLine;
				ViewportSize = editor.VisibleLineCount;
				LargeChange = Math.Max(1, editor.VisibleLineCount - 1);
				Value = editor.TopLine;
			}
			finally {
				isUpdating = false;
			}
		}
	}
}
