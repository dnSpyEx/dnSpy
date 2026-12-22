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
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;
using dnSpy.Avalonia.Images;
using dnSpy.Avalonia.Themes;
using dnSpy.Contracts.Debugger.Breakpoints.Code;
using dnSpy.Contracts.Decompiler;
using dnSpy.Contracts.Text;

namespace dnSpy.Avalonia.Debugger {
	// A breakpoint, a bookmark, the current statement or the active stack frame's statement in a code viewer
	sealed class CodeMarker {
		public TextSpan Span { get; }
		public string ImageName { get; }
		// Theme color names, null if the text isn't highlighted
		public string? TextColorName { get; }
		public string? MarkerColorName { get; }
		// Null if it's not a breakpoint
		public DbgCodeBreakpoint? Breakpoint { get; }

		public CodeMarker(TextSpan span, string imageName, string? textColorName, string? markerColorName, DbgCodeBreakpoint? breakpoint) {
			Span = span;
			ImageName = imageName;
			TextColorName = textColorName;
			MarkerColorName = markerColorName;
			Breakpoint = breakpoint;
		}

		public static CodeMarker Create(TextSpan span, DbgCodeBreakpoint breakpoint) {
			var name = GetBreakpointName(breakpoint, out var imageName);
			return new CodeMarker(span, imageName, name.ToLowerInvariant() + "statement", name.ToLowerInvariant() + "statementmarker", breakpoint);
		}

		public static string GetImageName(DbgCodeBreakpoint breakpoint) {
			GetBreakpointName(breakpoint, out var imageName);
			return imageName;
		}

		static string GetBreakpointName(DbgCodeBreakpoint breakpoint, out string imageName) {
			var settings = breakpoint.Settings;
			var advanced = settings.Condition is not null || settings.HitCount is not null || settings.Filter is not null ? "Advanced" : string.Empty;
			var kind = settings.Trace?.Continue == true ? "Tracepoint" : "Breakpoint";
			switch (breakpoint.BoundBreakpointsMessage.Severity) {
			case DbgBoundCodeBreakpointSeverity.Warning:
				imageName = kind + "Warning";
				return advanced + kind + "Warning";
			case DbgBoundCodeBreakpointSeverity.Error:
				imageName = kind + "Error";
				return advanced + kind + "Error";
			default:
				imageName = advanced + kind + (settings.IsEnabled ? "Enabled" : "Disabled");
				return (settings.IsEnabled ? string.Empty : "Disabled") + advanced + kind;
			}
		}
	}

	// Draws the statements' background and border
	sealed class CodeMarkerBackgroundRenderer : IBackgroundRenderer {
		public CodeMarker[] Markers { get; set; } = Array.Empty<CodeMarker>();
		public KnownLayer Layer => KnownLayer.Selection;

		public void Draw(TextView textView, DrawingContext drawingContext) {
			if (Markers.Length == 0 || !textView.VisualLinesValid)
				return;
			var theme = TextColorTheme.Current;
			foreach (var marker in Markers) {
				if (marker.MarkerColorName is null)
					continue;
				var style = theme.GetByName(marker.MarkerColorName);
				if (style.Background is null && style.Foreground is null)
					continue;
				var builder = new BackgroundGeometryBuilder { AlignToWholePixels = true };
				builder.AddSegment(textView, new TextSegment { StartOffset = marker.Span.Start, EndOffset = marker.Span.End });
				if (builder.CreateGeometry() is Geometry geometry)
					drawingContext.DrawGeometry(style.Background, style.Foreground is null ? null : new Pen(style.Foreground), geometry);
			}
		}
	}

	// The margin left of the line numbers. It shows the breakpoints and the current statement, clicking it adds or
	// removes a breakpoint.
	sealed class GlyphMargin : AbstractMargin {
		const double MarginWidth = 18;
		CodeMarker[] markers = Array.Empty<CodeMarker>();

		public CodeMarker[] Markers {
			get => markers;
			set {
				markers = value;
				InvalidateVisual();
			}
		}

		// The argument is the offset of the start of the line, the markers are the breakpoints on that line
		public event Action<int, CodeMarker[]>? LineClicked;
		public event Action<int, CodeMarker[]>? ContextMenuRequested;

		protected override Size MeasureOverride(Size availableSize) => new Size(MarginWidth, 0);

		protected override void OnTextViewChanged(TextView? oldTextView, TextView? newTextView) {
			if (oldTextView is not null)
				oldTextView.VisualLinesChanged -= TextView_VisualLinesChanged;
			base.OnTextViewChanged(oldTextView, newTextView);
			if (newTextView is not null)
				newTextView.VisualLinesChanged += TextView_VisualLinesChanged;
		}

		void TextView_VisualLinesChanged(object? sender, EventArgs e) => InvalidateVisual();

		public override void Render(DrawingContext context) {
			// It must have a background to get pointer events
			context.FillRectangle(TextColorTheme.Current.GetByName("glyphmargin").Background ?? Brushes.Transparent, new Rect(Bounds.Size));
			var textView = TextView;
			if (textView is null || !textView.VisualLinesValid)
				return;
			foreach (var visualLine in textView.VisualLines) {
				var line = visualLine.FirstDocumentLine;
				double y = visualLine.GetTextLineVisualYPosition(visualLine.TextLines[0], VisualYPosition.TextTop) - textView.VerticalOffset;
				double size = Math.Min(16, visualLine.TextLines[0].Height);
				foreach (var marker in GetMarkers(line.Offset, visualLine.LastDocumentLine.EndOffset)) {
					if (ImageCache.Get(marker.ImageName) is { } image)
						context.DrawImage(image, new Rect((MarginWidth - size) / 2, y, size, size));
				}
			}
		}

		IEnumerable<CodeMarker> GetMarkers(int start, int end) => markers.Where(a => a.Span.Start >= start && a.Span.Start <= end);

		protected override void OnPointerPressed(PointerPressedEventArgs e) {
			base.OnPointerPressed(e);
			var props = e.GetCurrentPoint(this).Properties;
			if (e.Handled || TextView is null || !(props.IsLeftButtonPressed || props.IsRightButtonPressed))
				return;
			var visualLine = TextView.GetVisualLineFromVisualTop(e.GetPosition(TextView).Y + TextView.VerticalOffset);
			if (visualLine is null)
				return;
			int start = visualLine.FirstDocumentLine.Offset;
			var breakpoints = GetMarkers(start, visualLine.LastDocumentLine.EndOffset).Where(a => a.Breakpoint is not null).ToArray();
			if (props.IsLeftButtonPressed)
				LineClicked?.Invoke(start, breakpoints);
			else
				ContextMenuRequested?.Invoke(start, breakpoints);
			e.Handled = true;
		}
	}
}
