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
using System.Globalization;
using System.IO;
using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using dnSpy.AsmEditor.Resources;
using SkiaSharp;

namespace dnSpy.Avalonia.AsmEditor {
	// Decodes image files (png, gif, bmp, jpg, ico, cur, ...) with Skia, the renderer Avalonia uses. WPF uses WIC
	// and System.Drawing which only exist on Windows.
	static class ImageUtils {
		// Throws if it's not an image
		public static Bgra32Image Decode(byte[] data) {
			// Skia only knows about icons, a cursor has the same format except for the type and the hotspot
			if (data.Length >= 4 && BitConverter.ToUInt32(data, 0) == 0x00020000) {
				data = (byte[])data.Clone();
				data[2] = 1;
			}
			using var stream = new SKMemoryStream(data);
			using var codec = SKCodec.Create(stream) ?? throw new InvalidDataException("Unknown image format");
			var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
			if (info.Width <= 0 || info.Height <= 0)
				throw new InvalidDataException("Invalid image size");
			var pixels = new byte[info.BytesSize];
			SKCodecResult result;
			unsafe {
				fixed (byte* p = pixels)
					result = codec.GetPixels(info, (IntPtr)p);
			}
			if (result != SKCodecResult.Success && result != SKCodecResult.IncompleteInput)
				throw new InvalidDataException($"Couldn't decode the image: {result}");
			return new Bgra32Image(info.Width, info.Height, pixels);
		}

		public static Bgra32Image? TryDecode(byte[]? data) {
			if (data is null)
				return null;
			try {
				return Decode(data);
			}
			catch (Exception ex) when (ex is not OutOfMemoryException) {
				return null;
			}
		}

		public static Bitmap ToBitmap(Bgra32Image image) {
			unsafe {
				fixed (byte* p = image.Pixels)
					return new Bitmap(PixelFormat.Bgra8888, AlphaFormat.Unpremul, (IntPtr)p, new PixelSize(image.Width, image.Height), new Vector(96, 96), image.Width * 4);
			}
		}

		public static Bitmap? TryCreateBitmap(byte[]? data) => TryDecode(data) is Bgra32Image image ? ToBitmap(image) : null;
	}

	// Image file bytes -> Bitmap
	sealed class ImageDataToBitmapConverter : IValueConverter {
		public static readonly ImageDataToBitmapConverter Instance = new ImageDataToBitmapConverter();

		public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => ImageUtils.TryCreateBitmap(value as byte[]);
		public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
	}
}
