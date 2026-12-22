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
using System.IO;

namespace dnSpy.Avalonia.Hex {
	// The bytes of a file. Bytes can only be overwritten, the length never changes, same as the WPF hex editor.
	sealed class HexDocument : HexBuffer {
		readonly byte[] data;
		byte[] savedData;
		// Compared with Version to know if it's modified
		int savedVersion;

		public string? Filename { get; private set; }
		public string Name { get; }
		public override long Length => data.Length;
		public bool IsModified => Version != savedVersion;

		public HexDocument(string name, string? filename, byte[] data) {
			Name = name;
			Filename = filename;
			this.data = data;
			savedData = (byte[])data.Clone();
		}

		public static HexDocument Load(string filename) =>
			new HexDocument(Path.GetFileName(filename), filename, File.ReadAllBytes(filename));

		public override byte this[long offset] => data[offset];

		// Bytes that are different from the bytes on disk
		public override bool IsByteModified(long offset) => data[offset] != savedData[offset];

		public override byte[] Read(long offset, int count) {
			if (offset < 0 || offset > data.Length)
				throw new ArgumentOutOfRangeException(nameof(offset));
			count = (int)Math.Min(count, data.Length - offset);
			var result = new byte[count];
			Array.Copy(data, offset, result, 0, count);
			return result;
		}

		protected override void WriteCore(long offset, byte[] bytes) => Array.Copy(bytes, 0, data, offset, bytes.Length);

		public void Save(string filename) {
			// Write to a temp file first so a failed write doesn't destroy the original file
			var tempFilename = filename + ".tmp" + Guid.NewGuid().ToString("N").Substring(0, 8);
			File.WriteAllBytes(tempFilename, data);
			File.Move(tempFilename, filename, overwrite: true);
			Filename = filename;
			savedData = (byte[])data.Clone();
			savedVersion = Version;
			StopMerging();
			OnChanged();
		}
	}
}
