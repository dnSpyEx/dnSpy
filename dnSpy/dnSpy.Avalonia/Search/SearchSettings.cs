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
using System.ComponentModel;
using dnSpy.Contracts.Settings;
using dnSpy.Search;

namespace dnSpy.Avalonia.Search {
	// The search tool's options. Same settings as the WPF search window but saved in their own section.
	sealed class SearchSettings : INotifyPropertyChanged {
		static readonly Guid SETTINGS_GUID = new Guid("C7A2F1E4-5B39-4D8E-9A61-3E0F2B7D4C95");

		public event PropertyChangedEventHandler? PropertyChanged;

		readonly ISettingsService settingsService;
		SearchLocation searchLocation = SearchLocation.AllFiles;
		SearchType searchType = SearchType.Any;
		bool matchWholeWords;
		bool caseSensitive;
		bool matchAnySearchTerm;
		bool searchFrameworkAssemblies = true;
		bool searchCompilerGeneratedMembers = true;

		public SearchLocation SearchLocation {
			get => searchLocation;
			set => Set(ref searchLocation, value, nameof(SearchLocation));
		}

		public SearchType SearchType {
			get => searchType;
			set => Set(ref searchType, value, nameof(SearchType));
		}

		public bool MatchWholeWords {
			get => matchWholeWords;
			set => Set(ref matchWholeWords, value, nameof(MatchWholeWords));
		}

		public bool CaseSensitive {
			get => caseSensitive;
			set => Set(ref caseSensitive, value, nameof(CaseSensitive));
		}

		public bool MatchAnySearchTerm {
			get => matchAnySearchTerm;
			set => Set(ref matchAnySearchTerm, value, nameof(MatchAnySearchTerm));
		}

		public bool SearchFrameworkAssemblies {
			get => searchFrameworkAssemblies;
			set => Set(ref searchFrameworkAssemblies, value, nameof(SearchFrameworkAssemblies));
		}

		public bool SearchCompilerGeneratedMembers {
			get => searchCompilerGeneratedMembers;
			set => Set(ref searchCompilerGeneratedMembers, value, nameof(SearchCompilerGeneratedMembers));
		}

		public SearchSettings(ISettingsService settingsService) {
			this.settingsService = settingsService;
			var sect = settingsService.GetOrCreateSection(SETTINGS_GUID);
			var location = sect.Attribute<SearchLocation?>(nameof(SearchLocation)) ?? searchLocation;
			if (location >= 0 && location < SearchLocation.Last)
				searchLocation = location;
			var type = sect.Attribute<SearchType?>(nameof(SearchType)) ?? searchType;
			if (Enum.IsDefined(typeof(SearchType), type))
				searchType = type;
			matchWholeWords = sect.Attribute<bool?>(nameof(MatchWholeWords)) ?? matchWholeWords;
			caseSensitive = sect.Attribute<bool?>(nameof(CaseSensitive)) ?? caseSensitive;
			matchAnySearchTerm = sect.Attribute<bool?>(nameof(MatchAnySearchTerm)) ?? matchAnySearchTerm;
			searchFrameworkAssemblies = sect.Attribute<bool?>(nameof(SearchFrameworkAssemblies)) ?? searchFrameworkAssemblies;
			searchCompilerGeneratedMembers = sect.Attribute<bool?>(nameof(SearchCompilerGeneratedMembers)) ?? searchCompilerGeneratedMembers;
		}

		// Reads the saved settings again
		internal SearchSettings ReadSavedSettings() => new SearchSettings(settingsService);

		void Set<T>(ref T field, T value, string propertyName) {
			if (Equals(field, value))
				return;
			field = value;
			Save();
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
		}

		// The settings file is written when the app exits, see DnSpyHost.SaveSettings()
		void Save() {
			var sect = settingsService.RecreateSection(SETTINGS_GUID);
			sect.Attribute(nameof(SearchLocation), SearchLocation);
			sect.Attribute(nameof(SearchType), SearchType);
			sect.Attribute(nameof(MatchWholeWords), MatchWholeWords);
			sect.Attribute(nameof(CaseSensitive), CaseSensitive);
			sect.Attribute(nameof(MatchAnySearchTerm), MatchAnySearchTerm);
			sect.Attribute(nameof(SearchFrameworkAssemblies), SearchFrameworkAssemblies);
			sect.Attribute(nameof(SearchCompilerGeneratedMembers), SearchCompilerGeneratedMembers);
		}
	}
}
