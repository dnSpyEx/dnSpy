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
using System.Linq;
using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using dnSpy.AsmEditor.DnlibDialogs;
using dnSpy.AsmEditor.Resources;
using dnSpy.AsmEditor.ViewHelpers;
using dnSpy.Contracts.MVVM;

namespace dnSpy.Avalonia.AsmEditor {
	// The WPF ImageListOptions without WinForms and WPF types
	sealed class ImageListOptions {
		public string Name { get; set; } = string.Empty;
		public ImageListColorDepth ColorDepth { get; set; } = ImageListColorDepth.Depth32Bit;
		public int ImageWidth { get; set; } = 16;
		public int ImageHeight { get; set; } = 16;
		public System.Drawing.Color TransparentColor { get; set; } = System.Drawing.Color.Transparent;
		public List<Bgra32Image> Images { get; } = new List<Bgra32Image>();

		public ImageListOptions() { }

		public ImageListOptions(string name, ImageListStreamerData data) {
			Name = name;
			ColorDepth = data.ColorDepth;
			ImageWidth = data.ImageWidth;
			ImageHeight = data.ImageHeight;
			Images.AddRange(data.Images);
		}

		public ImageListStreamerData CreateData() {
			var data = new ImageListStreamerData {
				ColorDepth = ColorDepth,
				ImageWidth = ImageWidth,
				ImageHeight = ImageHeight,
			};
			data.Images.AddRange(Images);
			return data;
		}

		// The color that's transparent or null if none (Color.Transparent, the default, like WinForms)
		public (byte r, byte g, byte b)? GetTransparentColor() =>
			TransparentColor.A == 0 ? null : (TransparentColor.R, TransparentColor.G, TransparentColor.B);
	}

	sealed class ImageVM : ViewModelBase {
		public Bgra32Image? Image {
			get => image;
			set {
				if (image != value) {
					image = value;
					bitmap = null;
					OnPropertyChanged(nameof(Image));
					OnPropertyChanged(nameof(Bitmap));
					OnPropertyChanged(nameof(SizeString));
				}
			}
		}
		Bgra32Image? image;

		public Bitmap? Bitmap => bitmap ??= image is null ? null : ImageUtils.ToBitmap(image);
		Bitmap? bitmap;

		public string SizeString => image is null ? string.Empty : $"{image.Width} x {image.Height}";

		public ImageVM(Bgra32Image? image) => this.image = image;
	}

	sealed class ImageListStreamerVM : ListVM<ImageVM, Bgra32Image> {
		public ImageListStreamerVM()
			: base(null, null, null!, null!, null, null) {
		}

		protected override ImageVM Clone(ImageVM obj) => new ImageVM(obj.Image);
		protected override ImageVM Create() => new ImageVM(null);
		protected override ImageVM Create(Bgra32Image model) => new ImageVM(model);
	}

	sealed class ImageListVM : ViewModelBase {
		readonly ImageListOptions origOptions;

		public ICommand ReinitializeCommand => new RelayCommand(a => Reinitialize());

		public string? Name {
			get => name;
			set {
				if (name != value) {
					name = value;
					OnPropertyChanged(nameof(Name));
				}
			}
		}
		string? name;

		static readonly EnumVM[] colorDepthList = new EnumVM[] {
			new EnumVM(ImageListColorDepth.Depth4Bit, "4-bit"),
			new EnumVM(ImageListColorDepth.Depth8Bit, "8-bit"),
			new EnumVM(ImageListColorDepth.Depth16Bit, "16-bit"),
			new EnumVM(ImageListColorDepth.Depth24Bit, "24-bit"),
			new EnumVM(ImageListColorDepth.Depth32Bit, "32-bit"),
		};
		public EnumListVM ColorDepthVM { get; } = new EnumListVM(colorDepthList);
		public Int32VM WidthVM { get; }
		public Int32VM HeightVM { get; }
		public DefaultConverterVM<System.Drawing.Color> TransparentColorVM { get; }
		public ImageListStreamerVM ImageListStreamerVM { get; }

		public ImageListVM(ImageListOptions options) {
			origOptions = options;
			ImageListStreamerVM = new ImageListStreamerVM();
			ImageListStreamerVM.Collection.CollectionChanged += (s, e) => HasErrorUpdated();
			WidthVM = new Int32VM(a => HasErrorUpdated(), true) {
				Min = 1,
				Max = 256,
			};
			HeightVM = new Int32VM(a => HasErrorUpdated(), true) {
				Min = 1,
				Max = 256,
			};
			TransparentColorVM = new DefaultConverterVM<System.Drawing.Color>(a => HasErrorUpdated());
			Reinitialize();
		}

		void Reinitialize() => InitializeFrom(origOptions);

		public ImageListOptions CreateImageListOptions() => CopyTo(new ImageListOptions());

		void InitializeFrom(ImageListOptions options) {
			Name = options.Name;
			WidthVM.Value = options.ImageWidth;
			HeightVM.Value = options.ImageHeight;
			TransparentColorVM.Value = options.TransparentColor;
			ColorDepthVM.SelectedItem = options.ColorDepth;
			ImageListStreamerVM.InitializeFrom(options.Images);
		}

		ImageListOptions CopyTo(ImageListOptions options) {
			options.Name = Name ?? string.Empty;
			options.ImageWidth = WidthVM.Value;
			options.ImageHeight = HeightVM.Value;
			options.TransparentColor = TransparentColorVM.Value;
			options.ColorDepth = (ImageListColorDepth)ColorDepthVM.SelectedItem!;
			options.Images.Clear();
			options.Images.AddRange(ImageListStreamerVM.Collection.Select(a => a.Image).OfType<Bgra32Image>());
			return options;
		}

		public override bool HasError =>
			ImageListStreamerVM.Collection.Count == 0 ||
			WidthVM.HasError ||
			HeightVM.HasError ||
			TransparentColorVM.HasError;
	}

	// Adds or replaces an image in the image list: the user picks an image file
	sealed class EditImage : ViewHelperBase, IEdit<ImageVM> {
		public EditImage(Control? owner) : base(owner) { }

		public ImageVM? Edit(string? title, ImageVM vm) {
			var filename = DialogUtils.PickOpenFilename(Owner, PickFilenameConstants.ImagesFilter);
			if (string.IsNullOrEmpty(filename))
				return null;
			try {
				vm.Image = ImageUtils.Decode(System.IO.File.ReadAllBytes(filename));
				return vm;
			}
			catch (Exception ex) {
				DialogUtils.ShowMessage(Owner, $"Could not open file or it's not an image. Error: {ex.Message}");
				return null;
			}
		}
	}
}
