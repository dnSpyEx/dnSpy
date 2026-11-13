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
using System.Diagnostics.CodeAnalysis;
using System.IO;
using dnlib.DotNet;
using dnlib.DotNet.Resources;
using dnSpy.Contracts.Documents.TreeView.Resources;

namespace dnSpy.AsmEditor.Resources {
	// Same values as System.Windows.Forms.ColorDepth and the comctl32 ILC_COLORxx flags
	enum ImageListColorDepth {
		Depth4Bit = 4,
		Depth8Bit = 8,
		Depth16Bit = 16,
		Depth24Bit = 24,
		Depth32Bit = 32,
	}

	// The images in a System.Windows.Forms.ImageListStreamer
	sealed class ImageListStreamerData {
		public ImageListColorDepth ColorDepth { get; set; } = ImageListColorDepth.Depth32Bit;
		public int ImageWidth { get; set; } = 16;
		public int ImageHeight { get; set; } = 16;
		public List<Bgra32Image> Images { get; } = new List<Bgra32Image>();
	}

	// Reads and writes System.Windows.Forms.ImageListStreamer data without WinForms or comctl32 so it works on
	// all OSes. The serialized 'Data' field is "MSFt" followed by the run length encoded comctl32 image list stream
	// that ImageList_Write() creates (ILP_DOWNLEVEL format): a 28 byte ILHEAD, the image bitmap and the mask bitmap
	// (BITMAPFILEHEADER, BITMAPINFOHEADER, palette, bits). The images are stored in a grid that's 4 images wide.
	static class ImageListStreamerSerializer {
		static readonly AssemblyRef SystemWindowsForms = new AssemblyRefUser(new AssemblyNameInfo("System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089"));
		static readonly TypeRef SystemWindowsFormsImageListStreamer = new TypeRefUser(null, "System.Windows.Forms", "ImageListStreamer", SystemWindowsForms);
		const string ImageListStreamerTypeFullName = "System.Windows.Forms.ImageListStreamer";

		static readonly byte[] headerMagic = { (byte)'M', (byte)'S', (byte)'F', (byte)'t' };
		const ushort ILHEAD_MAGIC = 0x4C49;// "IL"
		const ushort ILHEAD_VERSION = 0x101;
		const int ILC_MASK = 1;
		const int TILE_COUNT = 4;
		const uint CLR_NONE = 0xFFFFFFFF;
		const uint BI_RGB = 0;
		const uint BI_BITFIELDS = 3;

		// Gets the ImageListStreamer's 'Data' field if it's a serialized ImageListStreamer
		public static bool TryGetData(ModuleDef? module, string typeName, byte[] serializedData, [NotNullWhen(true)] out byte[]? data) {
			data = null;
			if (!SerializedImageUtilities.CheckType(module, typeName, SystemWindowsFormsImageListStreamer))
				return false;
			try {
				data = SerializationUtilities.DeserializeToByteArray(serializedData, ImageListStreamerTypeFullName, "Data");
			}
			catch (Exception ex) when (ex is not OutOfMemoryException) {
				return false;
			}
			return data is not null;
		}

		// Reads a serialized ImageListStreamer resource element or returns null if it's not one
		public static ImageListStreamerData? TryRead(ModuleDef? module, ResourceElement element) {
			if (element.ResourceData is not BinaryResourceData binData || !TryGetData(module, binData.TypeName, binData.Data, out var data))
				return null;
			try {
				return Read(data);
			}
			catch (Exception ex) when (ex is InvalidDataException || ex is EndOfStreamException || ex is ArgumentException || ex is OverflowException) {
				return null;
			}
		}

		// Creates a resource element with a serialized ImageListStreamer
		public static ResourceElement CreateResourceElement(string name, ImageListStreamerData list, (byte r, byte g, byte b)? transparentColor) {
			var blob = SerializationUtilities.SerializeImageListStreamer(Write(list, transparentColor), SystemWindowsForms.FullName);
			return new ResourceElement {
				Name = name,
				ResourceData = new BinaryResourceData(new UserResourceType(SystemWindowsFormsImageListStreamer.AssemblyQualifiedName, ResourceTypeCode.UserTypes), blob, SerializationFormat.BinaryFormatter),
			};
		}

		public static ImageListStreamerData Read(byte[] data) {
			var reader = new BinaryReader(new MemoryStream(Decompress(data)));
			if (reader.ReadUInt16() != ILHEAD_MAGIC)
				throw new InvalidDataException("Not an image list");
			ushort version = reader.ReadUInt16();
			if (version != ILHEAD_VERSION)
				throw new InvalidDataException($"Unsupported image list version 0x{version:X}");
			int curImage = reader.ReadInt16();
			reader.ReadInt16();// cMaxImage
			reader.ReadInt16();// cGrow
			int cx = reader.ReadInt16();
			int cy = reader.ReadInt16();
			reader.ReadUInt32();// clrBk
			int flags = reader.ReadUInt16();
			reader.ReadBytes(4 * 2);// overlay indexes
			if (cx <= 0 || cy <= 0 || curImage < 0)
				throw new InvalidDataException("Invalid image list header");

			var image = ReadBitmap(reader);
			var mask = (flags & ILC_MASK) != 0 ? ReadBitmap(reader) : null;

			var result = new ImageListStreamerData {
				ImageWidth = cx,
				ImageHeight = cy,
				// Like WinForms' ImageList.ImageStream setter, the color depth is the image bitmap's bpp
				ColorDepth = GetColorDepth(image.BitCount) ?? GetColorDepth(flags & 0xFE) ?? ImageListColorDepth.Depth8Bit,
			};
			int columns = Math.Max(1, image.Width / cx);
			for (int i = 0; i < curImage; i++) {
				int x0 = (i % columns) * cx;
				int y0 = (i / columns) * cy;
				if (x0 + cx > image.Width || y0 + cy > image.Height)
					throw new InvalidDataException("The image list bitmap is too small");
				var img = new Bgra32Image(cx, cy);
				bool hasAlpha = false;
				for (int y = 0; y < cy; y++) {
					Buffer.BlockCopy(image.Pixels, ((y0 + y) * image.Width + x0) * 4, img.Pixels, y * cx * 4, cx * 4);
					if (image.BitCount == 32) {
						for (int x = 0; x < cx && !hasAlpha; x++)
							hasAlpha = img.Pixels[(y * cx + x) * 4 + 3] != 0;
					}
				}
				// 32-bit images have an alpha channel. If all alpha values are 0 (or it's not a 32-bit image), the
				// mask is used, a set bit (white) is a transparent pixel.
				if (!hasAlpha) {
					for (int y = 0; y < cy; y++) {
						for (int x = 0; x < cx; x++) {
							bool transparent = mask is not null && x0 + x < mask.Width && y0 + y < mask.Height && mask.Pixels[((y0 + y) * mask.Width + x0 + x) * 4] != 0;
							img.Pixels[(y * cx + x) * 4 + 3] = transparent ? (byte)0 : (byte)0xFF;
						}
					}
				}
				result.Images.Add(img);
			}
			return result;
		}

		static ImageListColorDepth? GetColorDepth(int bits) =>
			bits switch {
				4 => ImageListColorDepth.Depth4Bit,
				8 => ImageListColorDepth.Depth8Bit,
				16 => ImageListColorDepth.Depth16Bit,
				24 => ImageListColorDepth.Depth24Bit,
				32 => ImageListColorDepth.Depth32Bit,
				_ => null,
			};

		// A decoded bitmap, top-down BGRA pixels
		sealed class DecodedBitmap {
			public int Width;
			public int Height;
			public int BitCount;
			public byte[] Pixels = Array.Empty<byte>();
		}

		static DecodedBitmap ReadBitmap(BinaryReader reader) {
			// BITMAPFILEHEADER
			if (reader.ReadUInt16() != 0x4D42)
				throw new InvalidDataException("Expected a bitmap");
			reader.ReadUInt32();// bfSize
			reader.ReadUInt32();// bfReserved1, bfReserved2
			reader.ReadUInt32();// bfOffBits

			// BITMAPINFOHEADER (or a V4/V5 header)
			var headerStart = reader.BaseStream.Position;
			uint headerSize = reader.ReadUInt32();
			if (headerSize < 40)
				throw new InvalidDataException("Unsupported bitmap header");
			int width = reader.ReadInt32();
			int height = reader.ReadInt32();
			reader.ReadUInt16();// biPlanes
			int bitCount = reader.ReadUInt16();
			uint compression = reader.ReadUInt32();
			reader.ReadUInt32();// biSizeImage
			reader.ReadInt32();// biXPelsPerMeter
			reader.ReadInt32();// biYPelsPerMeter
			uint clrUsed = reader.ReadUInt32();
			reader.ReadUInt32();// biClrImportant
			uint redMask = 0, greenMask = 0, blueMask = 0;
			if (compression == BI_BITFIELDS) {
				// The masks follow a BITMAPINFOHEADER and are part of the V4/V5 headers
				redMask = reader.ReadUInt32();
				greenMask = reader.ReadUInt32();
				blueMask = reader.ReadUInt32();
			}
			else if (compression != BI_RGB)
				throw new InvalidDataException("Compressed bitmaps aren't supported");
			if (headerSize > 40)
				reader.BaseStream.Position = headerStart + headerSize;
			if (width <= 0 || height == 0 || width > 0x10000 || Math.Abs((long)height) > 0x10000)
				throw new InvalidDataException("Invalid bitmap size");
			if (bitCount != 1 && bitCount != 4 && bitCount != 8 && bitCount != 16 && bitCount != 24 && bitCount != 32)
				throw new InvalidDataException($"Unsupported bitmap bit count {bitCount}");
			if (compression == BI_BITFIELDS && bitCount != 16 && bitCount != 32)
				throw new InvalidDataException("Invalid bitmap");

			uint[]? palette = null;
			if (bitCount <= 8) {
				int count = clrUsed != 0 && clrUsed < (1U << bitCount) ? (int)clrUsed : 1 << bitCount;
				palette = new uint[count];
				for (int i = 0; i < palette.Length; i++)
					palette[i] = reader.ReadUInt32();
			}
			if (compression == BI_RGB && bitCount == 16) {
				redMask = 0x7C00;
				greenMask = 0x03E0;
				blueMask = 0x001F;
			}

			bool bottomUp = height > 0;
			height = Math.Abs(height);
			long bitsSize = ((long)width * bitCount + 31) / 32 * 4 * height;
			// Don't allocate more than what's left in the stream (invalid sizes)
			if (bitsSize > reader.BaseStream.Length - reader.BaseStream.Position)
				throw new EndOfStreamException();
			int stride = (width * bitCount + 31) / 32 * 4;
			var bits = reader.ReadBytes((int)bitsSize);

			var pixels = new byte[checked(width * height * 4)];
			for (int y = 0; y < height; y++) {
				int row = (bottomUp ? height - 1 - y : y) * stride;
				for (int x = 0; x < width; x++) {
					int d = (y * width + x) * 4;
					uint bgra;
					switch (bitCount) {
					case 1:
					case 4:
					case 8:
						int bitOffset = x * bitCount;
						int index = (bits[row + bitOffset / 8] >> (8 - bitCount - bitOffset % 8)) & ((1 << bitCount) - 1);
						bgra = (index < palette!.Length ? palette[index] : 0) | 0xFF000000;
						break;
					case 16:
						uint v16 = (uint)(bits[row + x * 2] | bits[row + x * 2 + 1] << 8);
						bgra = FromMasks(v16, redMask, greenMask, blueMask) | 0xFF000000;
						break;
					case 24:
						int i24 = row + x * 3;
						bgra = (uint)(bits[i24] | bits[i24 + 1] << 8 | bits[i24 + 2] << 16) | 0xFF000000;
						break;
					default:
						uint v32 = BitConverter.ToUInt32(bits, row + x * 4);
						if (compression == BI_BITFIELDS)
							bgra = FromMasks(v32, redMask, greenMask, blueMask) | (v32 & 0xFF000000 & ~(redMask | greenMask | blueMask));
						else
							bgra = v32;
						break;
					}
					pixels[d] = (byte)bgra;
					pixels[d + 1] = (byte)(bgra >> 8);
					pixels[d + 2] = (byte)(bgra >> 16);
					pixels[d + 3] = (byte)(bgra >> 24);
				}
			}
			return new DecodedBitmap { Width = width, Height = height, BitCount = bitCount, Pixels = pixels };
		}

		static uint FromMasks(uint value, uint redMask, uint greenMask, uint blueMask) =>
			Extract(value, redMask) << 16 | Extract(value, greenMask) << 8 | Extract(value, blueMask);

		static uint Extract(uint value, uint mask) {
			if (mask == 0)
				return 0;
			int shift = 0;
			while ((mask & (1U << shift)) == 0)
				shift++;
			uint max = mask >> shift;
			return ((value & mask) >> shift) * 255 / max;
		}

		// Creates the ImageListStreamer 'Data' field. Images that don't have the image list's size are scaled like
		// WinForms does. Pixels with the transparent color are transparent.
		public static byte[] Write(ImageListStreamerData list, (byte r, byte g, byte b)? transparentColor) {
			int cx = list.ImageWidth, cy = list.ImageHeight;
			if (cx <= 0 || cy <= 0 || cx > 256 || cy > 256)
				throw new ArgumentException("Invalid image size");
			if (list.Images.Count > short.MaxValue - TILE_COUNT)
				throw new ArgumentException("Too many images");
			int bitCount = (int)list.ColorDepth;
			if (GetColorDepth(bitCount) is null)
				throw new ArgumentException("Invalid color depth");

			// Like comctl32, the bitmaps have room for cMaxImage images
			int maxImage = Math.Max(TILE_COUNT, (list.Images.Count + TILE_COUNT - 1) / TILE_COUNT * TILE_COUNT);
			int width = cx * TILE_COUNT;
			int height = cy * (maxImage / TILE_COUNT);
			// Top-down BGRA, transparent pixels are black (like comctl32 does), mask: true if transparent
			var pixels = new byte[checked(width * height * 4)];
			var mask = new bool[width * height];
			for (int i = 0; i < mask.Length; i++)
				mask[i] = true;
			for (int i = 0; i < list.Images.Count; i++) {
				var img = list.Images[i].Resize(cx, cy);
				int x0 = (i % TILE_COUNT) * cx;
				int y0 = (i / TILE_COUNT) * cy;
				for (int y = 0; y < cy; y++) {
					for (int x = 0; x < cx; x++) {
						int s = (y * cx + x) * 4;
						byte b = img.Pixels[s], g = img.Pixels[s + 1], r = img.Pixels[s + 2], a = img.Pixels[s + 3];
						if (transparentColor is (byte tr, byte tg, byte tb) && r == tr && g == tg && b == tb)
							a = 0;
						// Only 32-bit images have an alpha channel
						bool transparent = bitCount == 32 ? a == 0 : a < 0x80;
						int pos = (y0 + y) * width + x0 + x;
						mask[pos] = transparent;
						if (!transparent) {
							int d = pos * 4;
							pixels[d] = b;
							pixels[d + 1] = g;
							pixels[d + 2] = r;
							pixels[d + 3] = bitCount == 32 ? a : (byte)0xFF;
						}
					}
				}
			}

			var stream = new MemoryStream();
			var writer = new BinaryWriter(stream);
			// ILHEAD
			writer.Write(ILHEAD_MAGIC);
			writer.Write(ILHEAD_VERSION);
			writer.Write((short)list.Images.Count);
			writer.Write((short)maxImage);
			writer.Write((short)TILE_COUNT);// cGrow
			writer.Write((short)cx);
			writer.Write((short)cy);
			writer.Write(CLR_NONE);
			writer.Write((ushort)(ILC_MASK | bitCount));
			for (int i = 0; i < 4; i++)
				writer.Write((short)-1);
			WriteBitmap(writer, width, height, bitCount, pixels, mask);
			WriteMask(writer, width, height, mask);
			writer.Flush();
			return Compress(stream.ToArray());
		}

		static void WriteBitmapHeaders(BinaryWriter writer, int width, int height, int bitCount, int stride, uint[]? palette) {
			int paletteSize = palette is null ? 0 : palette.Length * 4;
			int offBits = 14 + 40 + paletteSize;
			int sizeImage = stride * height;
			// BITMAPFILEHEADER
			writer.Write((ushort)0x4D42);
			writer.Write(offBits + sizeImage);
			writer.Write(0);
			writer.Write(offBits);
			// BITMAPINFOHEADER, bottom-up
			writer.Write(40);
			writer.Write(width);
			writer.Write(height);
			writer.Write((ushort)1);
			writer.Write((ushort)bitCount);
			writer.Write(BI_RGB);
			writer.Write(sizeImage);
			writer.Write(0);
			writer.Write(0);
			writer.Write(0);
			writer.Write(0);
			if (palette is not null) {
				foreach (var color in palette)
					writer.Write(color);
			}
		}

		static void WriteBitmap(BinaryWriter writer, int width, int height, int bitCount, byte[] pixels, bool[] mask) {
			int stride = (width * bitCount + 31) / 32 * 4;
			Func<uint, int>? getIndex = null;
			uint[]? palette = bitCount <= 8 ? CreatePalette(pixels, mask, 1 << bitCount, out getIndex) : null;
			WriteBitmapHeaders(writer, width, height, bitCount, stride, palette);
			var row = new byte[stride];
			for (int y = height - 1; y >= 0; y--) {
				Array.Clear(row, 0, row.Length);
				for (int x = 0; x < width; x++) {
					int s = (y * width + x) * 4;
					uint bgr = (uint)(pixels[s] | pixels[s + 1] << 8 | pixels[s + 2] << 16);
					switch (bitCount) {
					case 4:
						row[x / 2] |= (byte)(getIndex!(bgr) << ((x & 1) == 0 ? 4 : 0));
						break;
					case 8:
						row[x] = (byte)getIndex!(bgr);
						break;
					case 16:
						int v = (pixels[s + 2] >> 3) << 10 | (pixels[s + 1] >> 3) << 5 | pixels[s] >> 3;
						row[x * 2] = (byte)v;
						row[x * 2 + 1] = (byte)(v >> 8);
						break;
					case 24:
						row[x * 3] = pixels[s];
						row[x * 3 + 1] = pixels[s + 1];
						row[x * 3 + 2] = pixels[s + 2];
						break;
					default:
						Buffer.BlockCopy(pixels, s, row, x * 4, 4);
						break;
					}
				}
				writer.Write(row);
			}
		}

		static void WriteMask(BinaryWriter writer, int width, int height, bool[] mask) {
			int stride = (width + 31) / 32 * 4;
			WriteBitmapHeaders(writer, width, height, 1, stride, new uint[] { 0x000000, 0xFFFFFF });
			var row = new byte[stride];
			for (int y = height - 1; y >= 0; y--) {
				Array.Clear(row, 0, row.Length);
				for (int x = 0; x < width; x++) {
					if (mask[y * width + x])
						row[x / 8] |= (byte)(0x80 >> (x % 8));
				}
				writer.Write(row);
			}
		}

		// Uses the image's colors if there aren't too many, else a fixed palette (VGA or a color cube)
		static uint[] CreatePalette(byte[] pixels, bool[] mask, int maxColors, out Func<uint, int> getIndex) {
			// Black is first, it's used by the transparent pixels
			var indexes = new Dictionary<uint, int> { [0] = 0 };
			var colors = new List<uint> { 0 };
			bool tooManyColors = false;
			for (int i = 0; i < mask.Length && !tooManyColors; i++) {
				if (mask[i])
					continue;
				int s = i * 4;
				uint bgr = (uint)(pixels[s] | pixels[s + 1] << 8 | pixels[s + 2] << 16);
				if (indexes.ContainsKey(bgr))
					continue;
				if (colors.Count == maxColors)
					tooManyColors = true;
				else {
					indexes.Add(bgr, colors.Count);
					colors.Add(bgr);
				}
			}
			if (tooManyColors) {
				colors = maxColors == 16 ? new List<uint>(vgaPalette) : CreateColorCube();
				var cache = new Dictionary<uint, int>();
				var palette = colors;
				getIndex = bgr => {
					if (!cache.TryGetValue(bgr, out int index))
						cache.Add(bgr, index = GetNearestColor(palette, bgr));
					return index;
				};
			}
			else
				getIndex = bgr => indexes[bgr];
			while (colors.Count < maxColors)
				colors.Add(0);
			return colors.ToArray();
		}

		static readonly uint[] vgaPalette = {
			0x000000, 0x800000, 0x008000, 0x808000, 0x000080, 0x800080, 0x008080, 0x808080,
			0xC0C0C0, 0xFF0000, 0x00FF00, 0xFFFF00, 0x0000FF, 0xFF00FF, 0x00FFFF, 0xFFFFFF,
		};

		// 6x6x6 color cube and 40 grays
		static List<uint> CreateColorCube() {
			var colors = new List<uint>(256);
			for (int r = 0; r < 6; r++) {
				for (int g = 0; g < 6; g++) {
					for (int b = 0; b < 6; b++)
						colors.Add((uint)(r * 51 << 16 | g * 51 << 8 | b * 51));
				}
			}
			for (int i = 0; i < 40; i++) {
				uint v = (uint)((i + 1) * 255 / 41);
				colors.Add(v << 16 | v << 8 | v);
			}
			return colors;
		}

		static int GetNearestColor(List<uint> palette, uint bgr) {
			int best = 0;
			long bestDist = long.MaxValue;
			for (int i = 0; i < palette.Count; i++) {
				long db = (int)(palette[i] & 0xFF) - (int)(bgr & 0xFF);
				long dg = (int)(palette[i] >> 8 & 0xFF) - (int)(bgr >> 8 & 0xFF);
				long dr = (int)(palette[i] >> 16 & 0xFF) - (int)(bgr >> 16 & 0xFF);
				long dist = dr * dr * 3 + dg * dg * 4 + db * db * 2;
				if (dist < bestDist) {
					bestDist = dist;
					best = i;
				}
			}
			return best;
		}

		// Same as WinForms' ImageListStreamer: "MSFt" and (count, value) pairs
		internal static byte[] Compress(byte[] input) {
			var output = new MemoryStream(headerMagic.Length + input.Length / 2);
			output.Write(headerMagic, 0, headerMagic.Length);
			int index = 0;
			while (index < input.Length) {
				byte current = input[index++];
				byte runLength = 1;
				while (index < input.Length && input[index] == current && runLength < 0xFF) {
					runLength++;
					index++;
				}
				output.WriteByte(runLength);
				output.WriteByte(current);
			}
			return output.ToArray();
		}

		// The data is returned as is if it's not compressed (doesn't start with "MSFt")
		internal static byte[] Decompress(byte[] input) {
			if (input.Length < headerMagic.Length)
				return input;
			for (int i = 0; i < headerMagic.Length; i++) {
				if (input[i] != headerMagic[i])
					return input;
			}
			if ((input.Length - headerMagic.Length) % 2 != 0)
				throw new InvalidDataException("Invalid compressed image list");
			int length = 0;
			for (int i = headerMagic.Length; i < input.Length; i += 2)
				length += input[i];
			var output = new byte[length];
			int outIndex = 0;
			for (int i = headerMagic.Length; i < input.Length; i += 2) {
				int runLength = input[i];
				byte value = input[i + 1];
				for (int j = 0; j < runLength; j++)
					output[outIndex++] = value;
			}
			return output;
		}
	}
}
