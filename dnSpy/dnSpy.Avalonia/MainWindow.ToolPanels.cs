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

using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Layout;

namespace dnSpy.Avalonia {
	// The tool panel below the document tabs (search, analyzer). Each tool is a tab; the panel is
	// hidden when all tools are closed.
	sealed partial class MainWindow {
		const double DefaultToolPanelHeight = 250;
		const double ToolPanelSplitterHeight = 4;
		readonly List<TabItem> toolTabs = new List<TabItem>();
		double toolPanelHeight = DefaultToolPanelHeight;

		// Creates a tool tab. It's not shown until ShowToolPanel() is called.
		internal TabItem CreateToolPanel(string header, Control content) {
			var title = new TextBlock { Text = header, VerticalAlignment = VerticalAlignment.Center };
			var closeButton = new Button { Content = "✕", Padding = new global::Avalonia.Thickness(4, 0), Margin = new global::Avalonia.Thickness(6, 0, 0, 0), FontSize = 10 };
			var tab = new TabItem {
				Header = new StackPanel { Orientation = Orientation.Horizontal, Children = { title, closeButton } },
				Content = content,
			};
			closeButton.Click += (s, e) => HideToolPanel(tab);
			return tab;
		}

		internal bool IsToolPanelVisible(TabItem tab) => toolTabs.Contains(tab);
		internal TabItem? ActiveToolPanel => toolTabControl.IsVisible ? toolTabControl.SelectedItem as TabItem : null;

		internal void ShowToolPanel(TabItem tab) {
			if (!toolTabs.Contains(tab)) {
				toolTabs.Add(tab);
				toolTabControl.Items.Add(tab);
			}
			toolTabControl.SelectedItem = tab;
			if (!toolTabControl.IsVisible) {
				toolTabControl.IsVisible = true;
				toolPanelSplitter.IsVisible = true;
				rightGrid.RowDefinitions[1].Height = new GridLength(ToolPanelSplitterHeight);
				rightGrid.RowDefinitions[2].Height = new GridLength(toolPanelHeight);
			}
		}

		internal void HideToolPanel(TabItem tab) {
			if (!toolTabs.Remove(tab))
				return;
			toolTabControl.Items.Remove(tab);
			if (toolTabs.Count == 0) {
				// Remember the height the user picked with the splitter
				if (rightGrid.RowDefinitions[2].ActualHeight > 0)
					toolPanelHeight = rightGrid.RowDefinitions[2].ActualHeight;
				toolTabControl.IsVisible = false;
				toolPanelSplitter.IsVisible = false;
				rightGrid.RowDefinitions[1].Height = new GridLength(0);
				rightGrid.RowDefinitions[2].Height = new GridLength(0);
			}
			else if (toolTabControl.SelectedItem is null)
				toolTabControl.SelectedItem = toolTabs.Last();
		}
	}
}
