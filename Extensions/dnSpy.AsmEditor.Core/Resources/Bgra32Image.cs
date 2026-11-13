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

namespace dnSpy.AsmEditor.Resources {
	// A UI independent 32-bit image: 4 bytes per pixel (blue, green, red, alpha), the alpha isn't premultiplied
	// and the first row is the top row
	sealed class Bgra32Image {
		public int Width { get; }
		public int Height { get; }
		public byte[] Pixels { get; }

		public Bgra32Image(int width, int height)
			: this(width, height, new byte[checked(width * height * 4)]) {
		}

		public Bgra32Image(int width, int height, byte[] pixels) {
			if (width <= 0)
				throw new ArgumentOutOfRangeException(nameof(width));
			if (height <= 0)
				throw new ArgumentOutOfRangeException(nameof(height));
			if (pixels is null)
				throw new ArgumentNullException(nameof(pixels));
			if (pixels.Length != checked(width * height * 4))
				throw new ArgumentException("Invalid pixel buffer length", nameof(pixels));
			Width = width;
			Height = height;
			Pixels = pixels;
		}

		public bool IsTransparent(int x, int y) => Pixels[(y * Width + x) * 4 + 3] == 0;

		// Bilinear scaling, the colors are weighted by their alpha so transparent pixels don't darken the edges
		public Bgra32Image Resize(int newWidth, int newHeight) {
			if (newWidth == Width && newHeight == Height)
				return this;
			var result = new Bgra32Image(newWidth, newHeight);
			var dst = result.Pixels;
			double scaleX = (double)Width / newWidth;
			double scaleY = (double)Height / newHeight;
			for (int y = 0; y < newHeight; y++) {
				double sy = Math.Max(0, (y + 0.5) * scaleY - 0.5);
				int y0 = Math.Min((int)sy, Height - 1);
				int y1 = Math.Min(y0 + 1, Height - 1);
				double fy = sy - y0;
				for (int x = 0; x < newWidth; x++) {
					double sx = Math.Max(0, (x + 0.5) * scaleX - 0.5);
					int x0 = Math.Min((int)sx, Width - 1);
					int x1 = Math.Min(x0 + 1, Width - 1);
					double fx = sx - x0;
					double b = 0, g = 0, r = 0, a = 0;
					void Add(int px, int py, double weight) {
						int i = (py * Width + px) * 4;
						double w = weight * Pixels[i + 3];
						b += Pixels[i] * w;
						g += Pixels[i + 1] * w;
						r += Pixels[i + 2] * w;
						a += w;
					}
					Add(x0, y0, (1 - fx) * (1 - fy));
					Add(x1, y0, fx * (1 - fy));
					Add(x0, y1, (1 - fx) * fy);
					Add(x1, y1, fx * fy);
					int d = (y * newWidth + x) * 4;
					if (a > 0) {
						dst[d] = ToByte(b / a);
						dst[d + 1] = ToByte(g / a);
						dst[d + 2] = ToByte(r / a);
						dst[d + 3] = ToByte(a);
					}
				}
			}
			return result;
		}

		static byte ToByte(double value) => value <= 0 ? (byte)0 : value >= 255 ? (byte)255 : (byte)Math.Round(value);
	}
}
