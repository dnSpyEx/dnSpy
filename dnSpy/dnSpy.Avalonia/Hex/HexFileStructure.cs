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
using System.IO;
using System.Linq;
using dnlib.DotNet;
using dnlib.DotNet.MD;
using dnlib.IO;
using dnlib.PE;

namespace dnSpy.Avalonia.Hex {
	// A PE or .NET metadata structure, a table column or a method body
	readonly struct HexStructure {
		public string Name { get; }
		public long Start { get; }
		public long Length { get; }
		// Where the field's value points to or null
		public long? Target { get; }

		public HexStructure(string name, long start, long length, long? target = null) {
			Name = name;
			Start = start;
			Length = length;
			Target = target;
		}
	}

	// Finds the PE and .NET metadata structures in a file
	sealed class HexFileStructure {
		readonly IPEImage peImage;
		readonly ModuleDefMD? module;
		// Sorted by start
		readonly (long start, long end, MethodDef method)[] bodies;

		HexFileStructure(IPEImage peImage, ModuleDefMD? module) {
			this.peImage = peImage;
			this.module = module;
			bodies = module is null ? Array.Empty<(long, long, MethodDef)>() : GetBodies(module);
		}

		// Returns null if it's not a PE file
		public static HexFileStructure? TryCreate(byte[] data) {
			try {
				var module = ModuleDefMD.Load(data);
				return new HexFileStructure(module.Metadata.PEImage, module);
			}
			catch (Exception ex) when (IsBadFile(ex)) {
			}
			try {
				return new HexFileStructure(new PEImage(data), null);
			}
			catch (Exception ex) when (IsBadFile(ex)) {
				return null;
			}
		}

		static bool IsBadFile(Exception ex) => ex is BadImageFormatException || ex is IOException || ex is ArgumentException || ex is InvalidOperationException || ex is IndexOutOfRangeException || ex is OverflowException || ex is NullReferenceException;

		static (long start, long end, MethodDef method)[] GetBodies(ModuleDefMD module) {
			var list = new List<(long start, long end, MethodDef method)>();
			var peImage = module.Metadata.PEImage;
			var reader = peImage.CreateReader();
			foreach (var method in module.GetTypes().SelectMany(a => a.Methods)) {
				if (method.RVA == 0 || method.IsNative)
					continue;
				long offset = (long)peImage.ToFileOffset(method.RVA);
				if (offset + 1 > reader.Length)
					continue;
				reader.Position = (uint)offset;
				byte b = reader.ReadByte();
				if ((b & 3) == 2)
					list.Add((offset, offset + 1 + (b >> 2), method));
				else if (offset + 12 <= reader.Length) {
					reader.Position = (uint)offset + 4;
					list.Add((offset, offset + 12 + reader.ReadUInt32(), method));
				}
			}
			return list.OrderBy(a => a.start).ToArray();
		}

		public uint? ToRva(long offset) => offset <= uint.MaxValue ? (uint)peImage.ToRVA((FileOffset)offset) : null;

		public long? FromRva(uint rva) {
			foreach (var section in peImage.ImageSectionHeaders) {
				if (rva >= (uint)section.VirtualAddress && rva < (uint)section.VirtualAddress + Math.Max(section.VirtualSize, section.SizeOfRawData))
					return rva - (uint)section.VirtualAddress < section.SizeOfRawData ? (long)peImage.ToFileOffset((RVA)rva) : null;
			}
			return null;
		}

		// The file offset of a metadata table row
		public long? FromToken(uint token) {
			if (module is null || GetTable((Table)(token >> 24)) is not MDTable table)
				return null;
			uint rid = token & 0x00FFFFFF;
			return rid == 0 || rid > table.Rows ? null : (long)table.StartOffset + (rid - 1) * (long)table.RowSize;
		}

		MDTable? GetTable(Table table) => module!.TablesStream.Get(table);

		// The method whose body is at the offset, and the IL offset
		public (MethodDef method, uint ilOffset)? FindMethod(long offset) {
			int lo = 0, hi = bodies.Length - 1;
			while (lo <= hi) {
				int mid = (lo + hi) / 2;
				var (start, end, method) = bodies[mid];
				if (offset < start)
					hi = mid - 1;
				else if (offset >= end)
					lo = mid + 1;
				else {
					long headerSize = (method.Module as ModuleDefMD)!.Metadata.PEImage.CreateReader((FileOffset)start).ReadByte() is byte b && (b & 3) == 2 ? 1 : 12;
					return (method, (uint)Math.Max(0, offset - start - headerSize));
				}
			}
			return null;
		}

		// Creates a new body for the method at the offset: it returns true, false or, if it's null, nothing.
		// Returns null if there's no method, it has another return type or its body is too small.
		public (long offset, byte[] body)? CreateMethodBody(long offset, bool? returnValue) {
			if (FindMethod(offset) is not { } info)
				return null;
			var elementType = info.method.MethodSig.RetType.RemovePinnedAndModifiers().GetElementType();
			if (elementType != (returnValue is null ? ElementType.Void : ElementType.Boolean))
				return null;
			// Tiny header, ldc.i4.1 or ldc.i4.0, ret
			var body = returnValue is bool b ? new byte[] { 0x0A, (byte)(b ? 0x17 : 0x16), 0x2A } : new byte[] { 0x06, 0x2A };
			var (start, end, _) = bodies.First(a => a.method == info.method);
			return end - start < body.Length ? null : (start, body);
		}

		// The token of the table row or the method at the offset, or 0
		public uint FindToken(long offset) {
			if (FindMethod(offset) is { } info)
				return info.method.MDToken.Raw;
			return FindRow(offset) is { } row ? new MDToken(row.table.Table, row.rid).Raw : 0;
		}

		(MDTable table, uint rid)? FindRow(long offset) {
			if (module is null)
				return null;
			foreach (var table in module.TablesStream.MDTables) {
				if (table.Rows != 0 && offset >= (long)table.StartOffset && offset < (long)table.StartOffset + table.Rows * (long)table.RowSize)
					return (table, (uint)((offset - (long)table.StartOffset) / table.RowSize) + 1);
			}
			return null;
		}

		static HexStructure? Find(IFileSection? section, string name, long offset) =>
			section is not null && offset >= (long)section.StartOffset && offset < (long)section.EndOffset ?
				new HexStructure(name, (long)section.StartOffset, (long)section.EndOffset - (long)section.StartOffset) : null;

		// Finds the smallest structure at the offset
		public HexStructure? FindStructure(long offset) {
			if (FindMethod(offset) is { } info) {
				var body = bodies.First(a => a.method == info.method);
				return new HexStructure($"{info.method.FullName} IL_{info.ilOffset:X4}", body.start, body.end - body.start);
			}
			if (FindRow(offset) is { } row)
				return GetColumn(row.table, row.rid, offset);
			if (module is not null) {
				var metadata = module.Metadata;
				foreach (var stream in metadata.AllStreams) {
					if (offset >= (long)stream.StartOffset && offset < (long)stream.EndOffset)
						return new HexStructure($"{stream.Name} stream +0x{offset - (long)stream.StartOffset:X}", (long)stream.StartOffset, stream.StreamLength);
				}
				if ((Find(metadata.MetadataHeader, "Metadata header", offset) ?? Find(metadata.ImageCor20Header, "COR20 header", offset)) is HexStructure header)
					return header;
			}
			var nt = peImage.ImageNTHeaders;
			if ((Find(peImage.ImageDosHeader, "DOS header", offset) ?? Find(nt.FileHeader, "PE file header", offset) ??
				Find(nt.OptionalHeader, "PE optional header", offset) ?? Find(nt, "NT headers", offset)) is HexStructure peHeader)
				return peHeader;
			foreach (var section in peImage.ImageSectionHeaders) {
				if (Find(section, $"Section header {section.DisplayName}", offset) is HexStructure sectionHeader)
					return sectionHeader;
			}
			foreach (var section in peImage.ImageSectionHeaders) {
				if (offset >= section.PointerToRawData && offset < (long)section.PointerToRawData + section.SizeOfRawData)
					return new HexStructure($"Section {section.DisplayName}", section.PointerToRawData, section.SizeOfRawData);
			}
			return null;
		}

		HexStructure GetColumn(MDTable table, uint rid, long offset) {
			long rowOffset = (long)table.StartOffset + (rid - 1) * (long)table.RowSize;
			var column = table.Columns.Last(a => rowOffset + a.Offset <= offset);
			var reader = peImage.CreateReader((FileOffset)(rowOffset + column.Offset));
			uint value = column.Size switch {
				1 => reader.ReadByte(),
				2 => reader.ReadUInt16(),
				_ => reader.ReadUInt32(),
			};
			var name = $"{table.Name} 0x{new MDToken(table.Table, rid).Raw:X8} {column.Name} = 0x{value:X}";
			var metadata = module!.Metadata;
			long? target = null;
			switch (column.ColumnSize) {
			case ColumnSize.Strings:
				name += $" \"{Truncate(metadata.StringsStream.ReadNoNull(value).String)}\"";
				target = GetHeapOffset(metadata.StringsStream, value);
				break;
			case ColumnSize.Blob:
				target = GetHeapOffset(metadata.BlobStream, value);
				break;
			case ColumnSize.GUID:
				target = value == 0 ? null : GetHeapOffset(metadata.GuidStream, (value - 1) * 16);
				break;
			default:
				if (column.Name == "RVA" && value != 0)
					target = FromRva(value);
				else if (GetToken(column.ColumnSize, value) is uint token && token != 0) {
					name += $" (0x{token:X8})";
					target = FromToken(token);
				}
				break;
			}
			return new HexStructure(name, rowOffset + column.Offset, column.Size, target);
		}

		static string Truncate(string s) => s.Length <= 100 ? s : s.Substring(0, 100) + "...";

		static long? GetHeapOffset(DotNetStream stream, uint offset) => offset < stream.StreamLength ? (long)stream.StartOffset + offset : null;

		static uint? GetToken(ColumnSize size, uint value) {
			// The first values are table indexes
			if (size <= ColumnSize.CustomDebugInformation)
				return value == 0 ? null : new MDToken((Table)size, value).Raw;
			var codedToken = size switch {
				ColumnSize.TypeDefOrRef => CodedToken.TypeDefOrRef,
				ColumnSize.HasConstant => CodedToken.HasConstant,
				ColumnSize.HasCustomAttribute => CodedToken.HasCustomAttribute,
				ColumnSize.HasFieldMarshal => CodedToken.HasFieldMarshal,
				ColumnSize.HasDeclSecurity => CodedToken.HasDeclSecurity,
				ColumnSize.MemberRefParent => CodedToken.MemberRefParent,
				ColumnSize.HasSemantic => CodedToken.HasSemantic,
				ColumnSize.MethodDefOrRef => CodedToken.MethodDefOrRef,
				ColumnSize.MemberForwarded => CodedToken.MemberForwarded,
				ColumnSize.Implementation => CodedToken.Implementation,
				ColumnSize.CustomAttributeType => CodedToken.CustomAttributeType,
				ColumnSize.ResolutionScope => CodedToken.ResolutionScope,
				ColumnSize.TypeOrMethodDef => CodedToken.TypeOrMethodDef,
				_ => null,
			};
			return codedToken is not null && codedToken.Decode(value, out uint token) && (token & 0x00FFFFFF) != 0 ? token : null;
		}
	}
}
