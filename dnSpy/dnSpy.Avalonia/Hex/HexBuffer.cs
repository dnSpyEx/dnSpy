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

namespace dnSpy.Avalonia.Hex {
	// The bytes shown by a hex editor: a file (HexDocument) or a process' memory. The length never changes when
	// it's edited.
	abstract class HexBuffer {
		public abstract long Length { get; }

		// Raised when the bytes were changed
		public event EventHandler? Changed;
		protected void OnChanged() => Changed?.Invoke(this, EventArgs.Empty);

		public abstract byte this[long offset] { get; }
		// Modified bytes are shown in another color
		public abstract bool IsByteModified(long offset);
		public abstract byte[] Read(long offset, int count);
		// Overwrites bytes. Bytes after the end are ignored. If merge is true and the bytes are next to the
		// previous write, it's undone together with it.
		public abstract void Write(long offset, byte[] bytes, bool merge = false);
		// Returns the offset of the change or null if there was nothing to undo or redo
		public abstract long? Undo();
		public abstract long? Redo();
	}
}
