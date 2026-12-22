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
using System.Text;

namespace dnSpy.Avalonia.Hex {
	enum HexSearchKind {
		Hex,
		Utf8,
		Utf16,
	}

	// Finds bytes in a hex buffer
	static class HexSearch {
		const int ChunkSize = 1024 * 1024;

		// Returns null if it's invalid. ?? matches any byte in hex patterns.
		public static byte?[]? TryParse(string text, HexSearchKind kind) {
			if (text.Length == 0)
				return null;
			if (kind != HexSearchKind.Hex)
				return Array.ConvertAll((kind == HexSearchKind.Utf8 ? Encoding.UTF8 : Encoding.Unicode).GetBytes(text), a => (byte?)a);
			var digits = new StringBuilder();
			for (int i = 0; i < text.Length; i++) {
				char c = text[i];
				if (c == '0' && i + 1 < text.Length && (text[i + 1] == 'x' || text[i + 1] == 'X'))
					i++;
				else if (Uri.IsHexDigit(c) || c == '?')
					digits.Append(c);
				else if (!char.IsWhiteSpace(c) && c != ',' && c != '-')
					return null;
			}
			if (digits.Length == 0 || digits.Length % 2 != 0)
				return null;
			var pattern = new List<byte?>();
			for (int i = 0; i < digits.Length; i += 2) {
				var s = digits.ToString(i, 2);
				if (s == "??")
					pattern.Add(null);
				else if (s.Contains('?'))
					return null;
				else
					pattern.Add(Convert.ToByte(s, 16));
			}
			return pattern.TrueForAll(a => a is null) ? null : pattern.ToArray();
		}

		// Finds the first match that starts in [start, end), or the last one if forward is false
		public static long? Find(HexBuffer buffer, byte?[] pattern, long start, long end, bool forward) {
			end = Math.Min(end, buffer.Length - pattern.Length + 1);
			start = Math.Max(0, start);
			if (start >= end)
				return null;
			int anchor = Array.FindIndex(pattern, a => a is not null);
			byte anchorValue = pattern[anchor]!.Value;
			for (long pos = forward ? start : end; forward ? pos < end : pos > start;) {
				long chunkStart = forward ? pos : Math.Max(start, pos - ChunkSize);
				long chunkEnd = forward ? Math.Min(end, pos + ChunkSize) : pos;
				var data = buffer.Read(chunkStart, (int)(chunkEnd - chunkStart) + pattern.Length - 1);
				int count = data.Length - pattern.Length + 1;
				var anchors = count <= 0 ? default : data.AsSpan(anchor, count);
				int index = forward ? 0 : count;
				while (true) {
					int found = forward ? anchors.Slice(index).IndexOf(anchorValue) : anchors.Slice(0, index).LastIndexOf(anchorValue);
					if (found < 0)
						break;
					int match = forward ? index + found : found;
					if (IsMatch(data, match, pattern))
						return chunkStart + match;
					index = forward ? match + 1 : match;
				}
				pos = forward ? chunkEnd : chunkStart;
			}
			return null;
		}

		static bool IsMatch(byte[] data, int index, byte?[] pattern) {
			for (int i = 0; i < pattern.Length; i++) {
				if (pattern[i] is byte b && data[index + i] != b)
					return false;
			}
			return true;
		}
	}
}
