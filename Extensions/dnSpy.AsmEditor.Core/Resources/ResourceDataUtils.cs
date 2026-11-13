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
using System.Text;
using dnlib.DotNet;
using dnlib.DotNet.Resources;
using dnlib.IO;
using dnSpy.AsmEditor.Properties;
using dnSpy.Contracts.Documents.TreeView.Resources;
using dnSpy.Contracts.Utilities;

namespace dnSpy.AsmEditor.Resources {
	// The kind of a .resources file element. The WPF GUI has a tree node class for each of them.
	enum ResourceElementKind {
		// A string, number, etc or a byte array/stream that isn't an image
		BuiltIn,
		// A byte array/stream with an image file (png, bmp, ico, ...)
		Image,
		// A serialized System.Drawing.Bitmap or System.Drawing.Icon
		SerializedImage,
		// A serialized System.Windows.Forms.ImageListStreamer
		ImageListStreamer,
		// Any other serialized type
		Serialized,
	}

	// What the save resources commands save: the deserialized data (eg. the image file of a serialized image,
	// a string is saved as UTF-8) or the raw serialized data
	enum ResourceSaveDataKind {
		Deserialized,
		Serialized,
	}

	// A file that the save resources commands write
	sealed class ResourceFileData {
		// The resource name (unescaped), it's used to create the filename
		public string Name { get; }
		readonly Func<byte[]> getData;

		public ResourceFileData(string name, Func<byte[]> getData) {
			Name = Uri.UnescapeDataString(name);
			this.getData = getData;
		}

		public byte[] GetData() => getData();
	}

	// UI independent code shared by the Avalonia resource nodes and commands. It does the same thing as the WPF
	// resource tree nodes (dnSpy.Contracts.DnSpy/Documents/TreeView/Resources and dnSpy/Documents/TreeView/Resources).
	static class ResourceDataUtils {
		static readonly string[] imageFileExtensions = {
			".png",
			".gif",
			".bmp", ".dib",
			".jpg", ".jpeg", ".jpe", ".jif", ".jfif", ".jfi",
			".ico", ".cur",
		};

		// True if it's an image file: the name has an image extension or the data starts with an image header
		public static bool CouldBeImage(string name, byte[] data) {
			var reader = ByteArrayDataReaderFactory.CreateReader(data);
			return CouldBeImage(name, ref reader);
		}

		public static bool CouldBeImage(EmbeddedResource resource) {
			var reader = resource.CreateReader();
			return CouldBeImage(resource.Name, ref reader);
		}

		static bool CouldBeImage(string name, ref DataReader reader) {
			foreach (var ext in imageFileExtensions) {
				if (name.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
					return true;
			}
			return CouldBeImage(ref reader);
		}

		static bool CouldBeImage(ref DataReader reader) {
			reader.Position = 0;
			if (reader.Length < 0x16)
				return false;

			uint d = reader.ReadUInt32();
			if (unchecked((ushort)d) == 0x4D42) {
				// Possible BMP image
				reader.Position -= 2;
				uint size = reader.ReadUInt32();
				if (size > reader.Length)
					return false;
				reader.Position += 4;
				uint offs = reader.ReadUInt32();
				return offs < size;
			}

			// Check if GIF87a or GIF89a
			if (d == 0x38464947)
				return (d = reader.ReadUInt16()) == 0x6139 || d == 0x6137;

			// Check if PNG
			if (d == 0x474E5089)
				return reader.ReadUInt32() == 0x0A1A0A0D;

			// Check if ICO or CUR
			if (d == 0x00010000 || d == 0x00020000) {
				int num = reader.ReadUInt16();
				if (num <= 0)
					return false;

				reader.Position += 8;
				uint size = reader.ReadUInt32();
				uint offs = reader.ReadUInt32();
				uint end = unchecked(offs + size);
				return offs <= end && end <= reader.Length;
			}

			return false;
		}

		public static ResourceElementKind GetKind(ModuleDef? module, ResourceElement element) {
			switch (element.ResourceData) {
			case BuiltInResourceData builtIn when builtIn.Code == ResourceTypeCode.ByteArray || builtIn.Code == ResourceTypeCode.Stream:
				return CouldBeImage(element.Name, (byte[])builtIn.Data) ? ResourceElementKind.Image : ResourceElementKind.BuiltIn;
			case BinaryResourceData:
				if (GetSerializedImageData(module, element) is not null)
					return ResourceElementKind.SerializedImage;
				if (GetImageListStreamerData(module, element) is not null)
					return ResourceElementKind.ImageListStreamer;
				return ResourceElementKind.Serialized;
			default:
				return ResourceElementKind.BuiltIn;
			}
		}

		// The image file of a serialized System.Drawing.Bitmap/Icon or null if it's not one
		public static byte[]? GetSerializedImageData(ModuleDef? module, ResourceElement element) {
			if (element.ResourceData is not BinaryResourceData binData)
				return null;
			try {
				return SerializedImageUtilities.GetImageData(module, binData.TypeName, binData.Data, binData.Format, out var imageData) ? imageData : null;
			}
			catch (Exception ex) when (ex is not OutOfMemoryException) {
				// Invalid BinaryFormatter data
				return null;
			}
		}

		// The ImageListStreamer 'Data' field or null if it's not a serialized ImageListStreamer
		public static byte[]? GetImageListStreamerData(ModuleDef? module, ResourceElement element) =>
			element.ResourceData is BinaryResourceData binData && ImageListStreamerSerializer.TryGetData(module, binData.TypeName, binData.Data, out var data) ? data : null;

		// The image file of an image element (a byte array/stream element) or a serialized image
		public static byte[]? GetImageData(ModuleDef? module, ResourceElement element) =>
			GetKind(module, element) switch {
				ResourceElementKind.Image => (byte[])((BuiltInResourceData)element.ResourceData).Data,
				ResourceElementKind.SerializedImage => GetSerializedImageData(module, element),
				_ => null,
			};

		// Creates a raw image (byte array) element from an image or serialized image element so it can be edited
		public static ResourceElement GetAsRawImage(ModuleDef? module, ResourceElement element) {
			if (element.ResourceData is BuiltInResourceData builtIn && (builtIn.Code == ResourceTypeCode.ByteArray || builtIn.Code == ResourceTypeCode.Stream))
				return element;
			var data = GetSerializedImageData(module, element) ?? throw new InvalidOperationException();
			return new ResourceElement {
				Name = element.Name,
				ResourceData = new BuiltInResourceData(ResourceTypeCode.ByteArray, data),
			};
		}

		// Same as the WPF ResourceElementNode.ValueString
		public static string GetValueString(ResourceElement element) {
			var builtIn = element.ResourceData as BuiltInResourceData;
			switch (element.ResourceData.Code) {
			case ResourceTypeCode.Null:
				return "null";
			case ResourceTypeCode.String:
				return SimpleTypeConverter.ToString((string)builtIn!.Data, false);
			case ResourceTypeCode.Boolean:
				return SimpleTypeConverter.ToString((bool)builtIn!.Data);
			case ResourceTypeCode.Char:
				return SimpleTypeConverter.ToString((char)builtIn!.Data);
			case ResourceTypeCode.Byte:
				return SimpleTypeConverter.ToString((byte)builtIn!.Data);
			case ResourceTypeCode.SByte:
				return SimpleTypeConverter.ToString((sbyte)builtIn!.Data);
			case ResourceTypeCode.Int16:
				return SimpleTypeConverter.ToString((short)builtIn!.Data);
			case ResourceTypeCode.UInt16:
				return SimpleTypeConverter.ToString((ushort)builtIn!.Data);
			case ResourceTypeCode.Int32:
				return SimpleTypeConverter.ToString((int)builtIn!.Data);
			case ResourceTypeCode.UInt32:
				return SimpleTypeConverter.ToString((uint)builtIn!.Data);
			case ResourceTypeCode.Int64:
				return SimpleTypeConverter.ToString((long)builtIn!.Data);
			case ResourceTypeCode.UInt64:
				return SimpleTypeConverter.ToString((ulong)builtIn!.Data);
			case ResourceTypeCode.Single:
				return SimpleTypeConverter.ToString((float)builtIn!.Data);
			case ResourceTypeCode.Double:
				return SimpleTypeConverter.ToString((double)builtIn!.Data);
			case ResourceTypeCode.Decimal:
				return ((decimal)builtIn!.Data).ToString();
			case ResourceTypeCode.DateTime:
				return ((DateTime)builtIn!.Data).ToString();
			case ResourceTypeCode.TimeSpan:
				return ((TimeSpan)builtIn!.Data).ToString();
			case ResourceTypeCode.ByteArray:
			case ResourceTypeCode.Stream:
				return string.Format(dnSpy_AsmEditor_Core_Resources.XBytes, ((byte[])builtIn!.Data).Length);
			default:
				if (element.ResourceData is BinaryResourceData binData)
					return $"{string.Format(dnSpy_AsmEditor_Core_Resources.XBytes, binData.Data.Length)}, Type = {binData.TypeName}";
				return element.ResourceData.ToString() ?? string.Empty;
			}
		}

		// The element's data as it's stored in the .resources file (without the type code)
		public static byte[] GetSerializedData(ResourceElement element) {
			var outStream = new MemoryStream();
			var writer = new BinaryWriter(outStream);
			var builtIn = element.ResourceData as BuiltInResourceData;
			switch (element.ResourceData.Code) {
			case ResourceTypeCode.Null:
				break;
			case ResourceTypeCode.String:
				writer.Write((string)builtIn!.Data);
				break;
			case ResourceTypeCode.Boolean:
				writer.Write((bool)builtIn!.Data);
				break;
			case ResourceTypeCode.Char:
				writer.Write((ushort)(char)builtIn!.Data);
				break;
			case ResourceTypeCode.Byte:
				writer.Write((byte)builtIn!.Data);
				break;
			case ResourceTypeCode.SByte:
				writer.Write((sbyte)builtIn!.Data);
				break;
			case ResourceTypeCode.Int16:
				writer.Write((short)builtIn!.Data);
				break;
			case ResourceTypeCode.UInt16:
				writer.Write((ushort)builtIn!.Data);
				break;
			case ResourceTypeCode.Int32:
				writer.Write((int)builtIn!.Data);
				break;
			case ResourceTypeCode.UInt32:
				writer.Write((uint)builtIn!.Data);
				break;
			case ResourceTypeCode.Int64:
				writer.Write((long)builtIn!.Data);
				break;
			case ResourceTypeCode.UInt64:
				writer.Write((ulong)builtIn!.Data);
				break;
			case ResourceTypeCode.Single:
				writer.Write((float)builtIn!.Data);
				break;
			case ResourceTypeCode.Double:
				writer.Write((double)builtIn!.Data);
				break;
			case ResourceTypeCode.Decimal:
				writer.Write((decimal)builtIn!.Data);
				break;
			case ResourceTypeCode.DateTime:
				writer.Write(((DateTime)builtIn!.Data).ToBinary());
				break;
			case ResourceTypeCode.TimeSpan:
				writer.Write(((TimeSpan)builtIn!.Data).Ticks);
				break;
			case ResourceTypeCode.ByteArray:
			case ResourceTypeCode.Stream:
				// Don't write array length, just the data
				writer.Write((byte[])builtIn!.Data);
				break;
			default:
				writer.Write(((BinaryResourceData)element.ResourceData).Data);
				break;
			}
			writer.Flush();
			return outStream.ToArray();
		}

		// The element's value: the image file of a serialized image, the bytes of a byte array, a string as UTF-8, etc
		public static byte[] GetDeserializedData(ModuleDef? module, ResourceElement element) {
			switch (GetKind(module, element)) {
			case ResourceElementKind.SerializedImage:
				return GetSerializedImageData(module, element)!;
			case ResourceElementKind.ImageListStreamer:
				return GetImageListStreamerData(module, element)!;
			}
			switch (element.ResourceData) {
			case BuiltInResourceData builtIn when builtIn.Code == ResourceTypeCode.Null:
				return Array.Empty<byte>();
			case BuiltInResourceData builtIn when builtIn.Code == ResourceTypeCode.String:
				return StringToBytes((string)builtIn.Data);
			case BuiltInResourceData builtIn when builtIn.Code == ResourceTypeCode.ByteArray || builtIn.Code == ResourceTypeCode.Stream:
				return (byte[])builtIn.Data;
			case BinaryResourceData binData:
				return binData.Data;
			default:
				return StringToBytes(GetValueString(element));
			}
		}

		// UTF-8 with a BOM like the WPF GUI's ResourceUtilities.StringToStream()
		static byte[] StringToBytes(string s) {
			var outStream = new MemoryStream();
			using (var writer = new StreamWriter(outStream, Encoding.UTF8))
				writer.Write(s);
			return outStream.ToArray();
		}

		// The files the save resources commands save for a resource. A .resources file's deserialized data is its
		// elements' data.
		public static IEnumerable<ResourceFileData> GetFiles(ModuleDef module, Resource resource, ResourceElementSet? resourceSet, ResourceSaveDataKind kind) {
			if (resource is not EmbeddedResource er)
				yield break;
			if (kind == ResourceSaveDataKind.Deserialized && resourceSet is not null) {
				foreach (var element in resourceSet.ResourceElements)
					yield return GetFile(module, element, kind);
			}
			else
				yield return new ResourceFileData(resource.Name, () => er.CreateReader().ToArray());
		}

		public static ResourceFileData GetFile(ModuleDef module, ResourceElement element, ResourceSaveDataKind kind) =>
			kind == ResourceSaveDataKind.Serialized ?
				new ResourceFileData(element.Name, () => GetSerializedData(element)) :
				new ResourceFileData(element.Name, () => GetDeserializedData(module, element));

		static readonly HashSet<char> invalidFileNameChars = CreateInvalidFileNameChars();
		static HashSet<char> CreateInvalidFileNameChars() {
			var hash = new HashSet<char>();
			foreach (var c in Path.GetInvalidFileNameChars())
				hash.Add(c);
			foreach (var c in Path.GetInvalidPathChars())
				hash.Add(c);
			// Windows' invalid chars so the names are the same on all OSes
			foreach (var c in "\"<>|:*?\\/")
				hash.Add(c);
			return hash;
		}

		// The last part of a resource name with '/' or '\\' separators
		public static string GetFileName(string s) {
			int index = Math.Max(s.LastIndexOf('/'), s.LastIndexOf('\\'));
			return index < 0 ? s : s.Substring(index + 1);
		}

		public static string FixFileNamePart(string s) {
			var sb = new StringBuilder(s.Length);
			foreach (var c in s)
				sb.Append(invalidFileNameChars.Contains(c) || c < 0x20 ? '_' : c);
			var result = sb.ToString();
			return result == "." || result == ".." ? result.Replace('.', '_') : result;
		}

		// The relative filename of a resource, with sub dirs if the name has '/' or '\\' separators and useSubDirs is true
		public static string GetCleanedPath(string s, bool useSubDirs) {
			if (!useSubDirs)
				return FixFileNamePart(GetFileName(s));
			string res = string.Empty;
			foreach (var part in s.Replace('/', '\\').Split('\\')) {
				if (part.Length != 0)
					res = Path.Combine(res, FixFileNamePart(part));
			}
			return res.Length == 0 ? "_" : res;
		}
	}
}
