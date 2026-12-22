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
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;

namespace dnSpy.Avalonia.Images {
	// Loads the dnSpy.Images 16x16 PNGs. The names are DsImageStrings names.
	// The images were made for a light background. They're converted if a dark theme is used, see ThemedImageCreator.
	static class ImageCache {
		sealed class CachedImage {
			public WriteableBitmap Bitmap { get; }
			readonly byte[] pixels;
			readonly bool isRgba;

			public CachedImage(WriteableBitmap bitmap) {
				Bitmap = bitmap;
				using (var buffer = bitmap.Lock()) {
					isRgba = buffer.Format == PixelFormat.Rgba8888;
					pixels = new byte[buffer.RowBytes * buffer.Size.Height];
					Marshal.Copy(buffer.Address, pixels, 0, pixels.Length);
				}
			}

			public void Update(bool isDark) {
				using (var buffer = Bitmap.Lock()) {
					var newPixels = isDark ? ThemedImageCreator.CreateDark(pixels, isRgba, buffer.AlphaFormat == AlphaFormat.Premul) : pixels;
					Marshal.Copy(newPixels, 0, buffer.Address, newPixels.Length);
				}
			}
		}

		static readonly Dictionary<string, CachedImage?> cache = new Dictionary<string, CachedImage?>(StringComparer.Ordinal);
		static bool isDark;
		static bool isInitialized;

		static bool IsDarkTheme => Application.Current?.ActualThemeVariant == ThemeVariant.Dark;

		public static Bitmap? Get(string name) {
			if (cache.TryGetValue(name, out var image))
				return image?.Bitmap;
			if (!isInitialized && Application.Current is Application app) {
				isInitialized = true;
				isDark = IsDarkTheme;
				// The controls that show the images don't have to be updated since the pixels are replaced
				app.ActualThemeVariantChanged += (s, e) => {
					if (isDark == IsDarkTheme)
						return;
					isDark = IsDarkTheme;
					foreach (var cachedImage in cache.Values)
						cachedImage?.Update(isDark);
				};
			}
			try {
				using (var stream = AssetLoader.Open(new Uri($"avares://dnSpy.Avalonia/Images/{name}.16.16.png")))
					image = new CachedImage(WriteableBitmap.Decode(stream));
				if (isDark)
					image.Update(isDark);
			}
			catch (Exception ex) when (ex is System.IO.FileNotFoundException || ex is ArgumentException) {
				image = null;
			}
			cache[name] = image;
			return image?.Bitmap;
		}
	}
}
