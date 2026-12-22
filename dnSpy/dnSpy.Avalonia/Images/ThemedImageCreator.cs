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
using Avalonia.Media;

namespace dnSpy.Avalonia.Images {
	// Converts images that were made for a light background to images that can be shown on a dark background.
	// It uses the same formula as the WPF app's ThemedImageCreator.
	static class ThemedImageCreator {
		const double Halo = 0.96470588235294119;
		static readonly HslColor background = Color.FromRgb(0x1E, 0x1E, 0x1E).ToHsl();

		// 4 bytes per pixel
		public static byte[] CreateDark(byte[] pixels, bool isRgba, bool isPremultiplied) {
			var newPixels = new byte[pixels.Length];
			int redIndex = isRgba ? 0 : 2;
			int blueIndex = 2 - redIndex;
			for (int i = 0; i + 4 <= pixels.Length; i += 4) {
				byte alpha = pixels[i + 3];
				newPixels[i + 3] = alpha;
				if (alpha == 0)
					continue;
				double scale = isPremultiplied ? alpha / 255.0 : 1;
				byte Read(int index) => (byte)Math.Min(255, pixels[i + index] / scale + 0.5);
				var color = Convert(Color.FromRgb(Read(redIndex), Read(1), Read(blueIndex)));
				newPixels[i + redIndex] = (byte)(color.R * scale + 0.5);
				newPixels[i + 1] = (byte)(color.G * scale + 0.5);
				newPixels[i + blueIndex] = (byte)(color.B * scale + 0.5);
			}
			return newPixels;
		}

		static Color Convert(Color color) {
			var hsl = color.ToHsl();
			double n1 = Math.Abs(Halo - hsl.L);
			double n3 = Math.Max(0, 1 - hsl.S * 4);
			double n2 = n3 * Math.Max(0, 1 - n1 * 4);
			double luminosity = TransformLuminosity(hsl.H, hsl.S, hsl.L);
			double hue = hsl.H * (1 - n3) + background.H * n3;
			double saturation = hsl.S * (1 - n2) + background.S * n2;
			return new HslColor(1, hue, saturation, Math.Clamp(luminosity, 0, 1)).ToRgb();
		}

		static double TransformLuminosity(double hue, double saturation, double luminosity) {
			// Almost white pixels (the halo around the images) get the background color
			if (luminosity >= Halo)
				return background.L * (luminosity - 1) / (Halo - 1);
			double gray = saturation < 0.2 ? 1 : saturation > 0.3 ? 0 : 1 - (saturation - 0.2) / 0.1;
			// The luminosity of orange pixels is changed less
			double n1 = Math.Max(Math.Min(1, Math.Abs(hue - 37) / 20), gray);
			double n2 = ((background.L - 1) * 0.66 / Halo + 1) * n1 + 0.66 * (1 - n1);
			return luminosity < 0.66 ?
				(n2 - 1) / 0.66 * luminosity + 1 :
				(n2 - background.L) / (0.66 - Halo) * (luminosity - Halo) + background.L;
		}
	}
}
