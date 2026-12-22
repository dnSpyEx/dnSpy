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
using System.Collections.Generic;

namespace dnSpy.Avalonia.Hex {
	// The bytes shown by a hex editor: a file (HexDocument) or a process' memory. The length never changes when
	// it's edited.
	abstract class HexBuffer {
		readonly List<Change> undoList = new List<Change>();
		readonly List<Change> redoList = new List<Change>();
		int lastVersionNumber;
		// The change that the next write can be merged with. Undo, redo and save stop the merging.
		Change? mergeableChange;

		sealed class Change {
			public long Offset { get; }
			public byte[] OldData { get; private set; }
			public byte[] NewData { get; private set; }
			public int Version { get; set; }

			public Change(long offset, byte[] oldData, byte[] newData) {
				Offset = offset;
				OldData = oldData;
				NewData = newData;
			}

			// Typing more bytes right after (or over) this change's bytes extends it so it's undone in one step
			public bool TryMerge(long offset, byte[] oldData, byte[] newData) {
				if (offset < Offset || offset > Offset + NewData.Length)
					return false;
				int start = (int)(offset - Offset);
				int newLength = Math.Max(NewData.Length, start + newData.Length);
				var mergedOld = new byte[newLength];
				var mergedNew = new byte[newLength];
				Array.Copy(OldData, mergedOld, OldData.Length);
				Array.Copy(NewData, mergedNew, NewData.Length);
				for (int i = 0; i < newData.Length; i++) {
					if (start + i >= OldData.Length)
						mergedOld[start + i] = oldData[i];
					mergedNew[start + i] = newData[i];
				}
				OldData = mergedOld;
				NewData = mergedNew;
				return true;
			}
		}

		// Each change gets a new version number. It's the version of the last change that hasn't been undone (0 if none).
		protected int Version { get; private set; }
		public abstract long Length { get; }
		public bool CanUndo => undoList.Count > 0;
		public bool CanRedo => redoList.Count > 0;

		// Raised when the bytes were changed
		public event EventHandler? Changed;
		protected void OnChanged() => Changed?.Invoke(this, EventArgs.Empty);

		public abstract byte this[long offset] { get; }
		// Modified bytes are shown in another color
		public abstract bool IsByteModified(long offset);
		// Unreadable bytes are shown as ?? and can't be changed
		public virtual bool IsReadable(long offset) => true;
		public abstract byte[] Read(long offset, int count);
		// Overwrites bytes, all of them are inside the buffer
		protected abstract void WriteCore(long offset, byte[] bytes);

		// Overwrites bytes. Bytes after the end are ignored. If merge is true and the bytes are next to the
		// previous write, it's undone together with it.
		public virtual void Write(long offset, byte[] bytes, bool merge = false) {
			if (offset < 0 || offset >= Length)
				return;
			int count = (int)Math.Min(bytes.Length, Length - offset);
			if (count <= 0)
				return;
			var oldData = Read(offset, count);
			var newData = bytes.AsSpan(0, count).ToArray();
			WriteCore(offset, newData);
			redoList.Clear();
			var last = mergeableChange;
			if (!merge || last is null || !last.TryMerge(offset, oldData, newData))
				undoList.Add(last = new Change(offset, oldData, newData));
			last.Version = Version = ++lastVersionNumber;
			mergeableChange = last;
			OnChanged();
		}

		protected void StopMerging() => mergeableChange = null;

		protected void ClearUndo() {
			undoList.Clear();
			redoList.Clear();
			StopMerging();
		}

		// Returns the offset of the undone change or null if there was nothing to undo
		public virtual long? Undo() {
			if (undoList.Count == 0)
				return null;
			var change = undoList[undoList.Count - 1];
			undoList.RemoveAt(undoList.Count - 1);
			StopMerging();
			WriteCore(change.Offset, change.OldData);
			redoList.Add(change);
			Version = undoList.Count == 0 ? 0 : undoList[undoList.Count - 1].Version;
			OnChanged();
			return change.Offset;
		}

		public virtual long? Redo() {
			if (redoList.Count == 0)
				return null;
			var change = redoList[redoList.Count - 1];
			redoList.RemoveAt(redoList.Count - 1);
			StopMerging();
			WriteCore(change.Offset, change.NewData);
			undoList.Add(change);
			Version = change.Version;
			OnChanged();
			return change.Offset;
		}
	}
}
