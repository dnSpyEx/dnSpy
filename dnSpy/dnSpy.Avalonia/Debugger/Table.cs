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
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using dnSpy.Avalonia.Controls;
using dnSpy.Avalonia.Images;
using dnSpy.Contracts.Debugger.Text;
using dnSpy.Contracts.Debugger.Text.DnSpy;

namespace dnSpy.Avalonia.Debugger {
	// Writes colorized debugger text
	sealed class DbgColoredTextWriter : IDbgTextWriter {
		public ColoredText Text { get; } = new ColoredText();
		public void Write(DbgTextColor color, string? text) => Text.Write(ColorConverter.ToDnSpyColor(color), text);
	}

	sealed class TableColumn {
		public string Header { get; }
		public double Width { get; set; }
		public TableColumn(string header, double width) {
			Header = header;
			Width = width;
		}
	}

	sealed class TableColumns {
		public TableColumn[] Columns { get; }
		public event EventHandler? WidthChanged;
		public TableColumns(TableColumn[] columns) => Columns = columns;
		public void SetWidth(TableColumn column, double width) {
			column.Width = Math.Max(20, width);
			WidthChanged?.Invoke(this, EventArgs.Empty);
		}
	}

	// Arranges its children (the cells) in the table's columns
	sealed class TableRowPanel : Panel {
		readonly TableColumns columns;

		public TableRowPanel(TableColumns columns, IEnumerable<Control> cells) {
			this.columns = columns;
			Children.AddRange(cells);
		}

		protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) {
			base.OnAttachedToVisualTree(e);
			columns.WidthChanged += Columns_WidthChanged;
		}

		protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) {
			base.OnDetachedFromVisualTree(e);
			columns.WidthChanged -= Columns_WidthChanged;
		}

		void Columns_WidthChanged(object? sender, EventArgs e) => InvalidateMeasure();

		protected override Size MeasureOverride(Size availableSize) {
			double width = 0, height = 0;
			for (int i = 0; i < Children.Count; i++) {
				Children[i].Measure(new Size(columns.Columns[i].Width, double.PositiveInfinity));
				width += columns.Columns[i].Width;
				height = Math.Max(height, Children[i].DesiredSize.Height);
			}
			return new Size(width, height);
		}

		protected override Size ArrangeOverride(Size finalSize) {
			double x = 0;
			for (int i = 0; i < Children.Count; i++) {
				Children[i].Arrange(new Rect(x, 0, columns.Columns[i].Width, finalSize.Height));
				x += columns.Columns[i].Width;
			}
			return finalSize;
		}
	}

	// A list with resizable columns
	sealed class Table : DockPanel {
		public TableColumns Columns { get; }
		public ListBox List { get; }
		readonly Panel header;

		// The user double clicked a row or pressed Enter
		public event Action<object>? ItemActivated;

		public Table(TableColumn[] columns, Func<object, Control[]> createCells) {
			Columns = new TableColumns(columns);
			header = new TableRowPanel(Columns, columns.Select(CreateHeaderCell)) { HorizontalAlignment = HorizontalAlignment.Left };
			// It's scrolled horizontally with the list
			var headerCanvas = new Panel { ClipToBounds = true, Children = { header } };
			SetDock(headerCanvas, Dock.Top);
			List = new ListBox {
				SelectionMode = SelectionMode.Multiple,
				Padding = new Thickness(0),
				ItemTemplate = new FuncDataTemplate<object>((item, scope) => item is null ? null : new TableRowPanel(Columns, createCells(item)) { Background = Brushes.Transparent }),
			};
			List.Styles.Add(new global::Avalonia.Styling.Style(a => global::Avalonia.Styling.Selectors.OfType<ListBoxItem>(a)) {
				Setters = {
					new global::Avalonia.Styling.Setter(global::Avalonia.Controls.Primitives.TemplatedControl.PaddingProperty, new Thickness(0, 1)),
					new global::Avalonia.Styling.Setter(MinHeightProperty, 20.0),
				},
			});
			ScrollViewer.SetHorizontalScrollBarVisibility(List, ScrollBarVisibility.Auto);
			List.AddHandler(ScrollViewer.ScrollChangedEvent, (s, e) => {
				if (List.Scroll is IScrollable scroll)
					header.Margin = new Thickness(-scroll.Offset.X, 0, 0, 0);
			});
			List.DoubleTapped += (s, e) => {
				if ((e.Source as StyledElement)?.DataContext is object item && List.Items.Contains(item))
					ItemActivated?.Invoke(item);
			};
			List.KeyDown += (s, e) => {
				if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None && List.SelectedItem is object item) {
					e.Handled = true;
					ItemActivated?.Invoke(item);
				}
			};
			Children.Add(headerCanvas);
			Children.Add(List);
		}

		Control CreateHeaderCell(TableColumn column) {
			var thumb = new Thumb { Width = 6, Cursor = new Cursor(StandardCursorType.SizeWestEast), Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Right };
			// The Fluent theme's Thumb has no visible or hit testable template at this size
			thumb.Template = new FuncControlTemplate<Thumb>((t, scope) => new Border {
				Background = Brushes.Transparent,
				Child = new Border { Width = 1, Background = Brushes.Gray, Opacity = 0.5, HorizontalAlignment = HorizontalAlignment.Center },
			});
			thumb.DragDelta += (s, e) => Columns.SetWidth(column, column.Width + e.Vector.X);
			return new Panel {
				Children = {
					new TextBlock { Text = column.Header, FontWeight = FontWeight.SemiBold, FontSize = 12, Margin = new Thickness(4, 2, 8, 2), TextTrimming = TextTrimming.CharacterEllipsis },
					thumb,
				},
			};
		}

		public T[] GetSelectedItems<T>() => (List.SelectedItems ?? (IList)Array.Empty<object>()).OfType<T>().ToArray();

		// Shows new items and selects the ones that equal the old selected items
		public void SetItems<T>(IList<T> items, Func<T, object?> getKey) where T : class {
			var selected = new HashSet<object>(GetSelectedItems<T>().Select(getKey).OfType<object>());
			var focused = List.IsKeyboardFocusWithin;
			List.ItemsSource = items;
			foreach (var item in items) {
				if (getKey(item) is object key && selected.Contains(key))
					List.SelectedItems!.Add(item);
			}
			if (focused)
				List.Focus();
		}

		public static Control Text(string? text) =>
			new TextBlock { Text = text, Margin = new Thickness(4, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, [ToolTip.TipProperty] = string.IsNullOrEmpty(text) ? null : text };

		public static Control Text(ColoredText? text) =>
			new ColoredTextBlock { ColoredText = text, Margin = new Thickness(4, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };

		public static Control Image(string? imageName) =>
			new Image { Source = imageName is null ? null : ImageCache.Get(imageName), Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center };

		public static MenuItem AddMenuItem(ItemCollection items, string header, Action execute, string? imageName = null, KeyGesture? gesture = null) {
			var menuItem = new MenuItem { Header = header, InputGesture = gesture };
			if (imageName is not null)
				menuItem.Icon = Image(imageName);
			menuItem.Click += (s, e) => execute();
			items.Add(menuItem);
			return menuItem;
		}

		public static Button CreateButton(string imageName, string toolTip, Action execute) {
			var button = new Button { Content = Image(imageName), Padding = new Thickness(4, 3), Background = Brushes.Transparent, Focusable = false };
			ToolTip.SetTip(button, toolTip);
			button.Click += (s, e) => execute();
			// The theme shows disabled buttons with a background
			button.PropertyChanged += (s, e) => {
				if (e.Property == InputElement.IsEffectivelyEnabledProperty)
					button.Opacity = button.IsEffectivelyEnabled ? 1 : 0.35;
			};
			button.Styles.Add(new global::Avalonia.Styling.Style(a => global::Avalonia.Styling.Selectors.Name(global::Avalonia.Styling.Selectors.OfType<global::Avalonia.Controls.Presenters.ContentPresenter>(global::Avalonia.Styling.Selectors.Template(global::Avalonia.Styling.Selectors.Class(global::Avalonia.Styling.Selectors.OfType<Button>(a), ":disabled"))), "PART_ContentPresenter")) {
				Setters = { new global::Avalonia.Styling.Setter(global::Avalonia.Controls.Presenters.ContentPresenter.BackgroundProperty, Brushes.Transparent) },
			});
			return button;
		}
	}
}
