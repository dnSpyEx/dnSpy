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
using System.ComponentModel.Composition;
using System.Linq;
using dnSpy.Contracts.Settings;

namespace dnSpy.Avalonia.UI {
	// A tab that's opened again the next time dnSpy is started
	sealed class SavedTab {
		public string Filename = string.Empty;
		public string? ModuleName;
		public string? Namespace;
		public uint Token;
		public int Caret;
		public bool IsActive;
	}

	// Settings that only this GUI uses
	[Export]
	sealed class AppSettings {
		static readonly Guid SETTINGS_GUID = new Guid("0C3E1A3E-5D0B-4F0E-8B5C-1F6E2B7A9D44");
		const string TabSection = "Tab";
		const string RecentFileSection = "RecentFile";
		const int MaxRecentFiles = 20;
		public const double DefaultFontSize = 13;
		public const double MinFontSize = 6;
		public const double MaxFontSize = 72;

		readonly ISettingsService settingsService;

		// System, Dark or Light
		public string Theme { get; set; } = "System";
		public string FontFamily { get; set; } = string.Empty;
		public double FontSize { get; set; } = DefaultFontSize;
		public bool WordWrap { get; set; }
		public bool ShowLineNumbers { get; set; } = true;
		public bool HighlightCurrentLine { get; set; } = true;
		public bool RestoreTabs { get; set; } = true;
		public bool ShowTokens { get; set; }
		public double WindowWidth { get; set; }
		public double WindowHeight { get; set; }
		public bool IsMaximized { get; set; }
		public List<SavedTab> Tabs { get; } = new List<SavedTab>();
		public List<string> RecentFiles { get; } = new List<string>();

		// Raised by OnChanged() when an option was changed
		public event EventHandler? Changed;
		public void OnChanged() => Changed?.Invoke(this, EventArgs.Empty);

		[ImportingConstructor]
		AppSettings(ISettingsService settingsService) {
			this.settingsService = settingsService;
			var sect = settingsService.GetOrCreateSection(SETTINGS_GUID);
			Theme = sect.Attribute<string>(nameof(Theme)) ?? Theme;
			FontFamily = sect.Attribute<string>(nameof(FontFamily)) ?? FontFamily;
			FontSize = Math.Clamp(sect.Attribute<double?>(nameof(FontSize)) ?? FontSize, MinFontSize, MaxFontSize);
			WordWrap = sect.Attribute<bool?>(nameof(WordWrap)) ?? WordWrap;
			ShowLineNumbers = sect.Attribute<bool?>(nameof(ShowLineNumbers)) ?? ShowLineNumbers;
			HighlightCurrentLine = sect.Attribute<bool?>(nameof(HighlightCurrentLine)) ?? HighlightCurrentLine;
			RestoreTabs = sect.Attribute<bool?>(nameof(RestoreTabs)) ?? RestoreTabs;
			ShowTokens = sect.Attribute<bool?>(nameof(ShowTokens)) ?? ShowTokens;
			WindowWidth = sect.Attribute<double?>(nameof(WindowWidth)) ?? 0;
			WindowHeight = sect.Attribute<double?>(nameof(WindowHeight)) ?? 0;
			IsMaximized = sect.Attribute<bool?>(nameof(IsMaximized)) ?? false;
			foreach (var tabSect in sect.SectionsWithName(TabSection)) {
				if (tabSect.Attribute<string>(nameof(SavedTab.Filename)) is not string filename)
					continue;
				Tabs.Add(new SavedTab {
					Filename = filename,
					ModuleName = tabSect.Attribute<string>(nameof(SavedTab.ModuleName)),
					Namespace = tabSect.Attribute<string>(nameof(SavedTab.Namespace)),
					Token = tabSect.Attribute<uint?>(nameof(SavedTab.Token)) ?? 0,
					Caret = tabSect.Attribute<int?>(nameof(SavedTab.Caret)) ?? 0,
					IsActive = tabSect.Attribute<bool?>(nameof(SavedTab.IsActive)) ?? false,
				});
			}
			RecentFiles.AddRange(sect.SectionsWithName(RecentFileSection).Select(a => a.Attribute<string>("Name")).OfType<string>().Take(MaxRecentFiles));
		}

		public void AddRecentFile(string filename) {
			RecentFiles.Remove(filename);
			RecentFiles.Insert(0, filename);
			if (RecentFiles.Count > MaxRecentFiles)
				RecentFiles.RemoveRange(MaxRecentFiles, RecentFiles.Count - MaxRecentFiles);
		}

		public void Save() {
			var sect = settingsService.RecreateSection(SETTINGS_GUID);
			sect.Attribute(nameof(Theme), Theme);
			sect.Attribute(nameof(FontFamily), FontFamily);
			sect.Attribute(nameof(FontSize), FontSize);
			sect.Attribute(nameof(WordWrap), WordWrap);
			sect.Attribute(nameof(ShowLineNumbers), ShowLineNumbers);
			sect.Attribute(nameof(HighlightCurrentLine), HighlightCurrentLine);
			sect.Attribute(nameof(RestoreTabs), RestoreTabs);
			sect.Attribute(nameof(ShowTokens), ShowTokens);
			sect.Attribute(nameof(WindowWidth), WindowWidth);
			sect.Attribute(nameof(WindowHeight), WindowHeight);
			sect.Attribute(nameof(IsMaximized), IsMaximized);
			foreach (var tab in Tabs) {
				var tabSect = sect.CreateSection(TabSection);
				tabSect.Attribute(nameof(SavedTab.Filename), tab.Filename);
				if (tab.ModuleName is not null)
					tabSect.Attribute(nameof(SavedTab.ModuleName), tab.ModuleName);
				if (tab.Namespace is not null)
					tabSect.Attribute(nameof(SavedTab.Namespace), tab.Namespace);
				if (tab.Token != 0)
					tabSect.Attribute(nameof(SavedTab.Token), tab.Token);
				tabSect.Attribute(nameof(SavedTab.Caret), tab.Caret);
				tabSect.Attribute(nameof(SavedTab.IsActive), tab.IsActive);
			}
			foreach (var filename in RecentFiles)
				sect.CreateSection(RecentFileSection).Attribute("Name", filename);
		}
	}
}
