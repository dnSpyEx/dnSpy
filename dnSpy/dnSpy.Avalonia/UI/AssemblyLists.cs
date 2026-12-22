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
using dnSpy.Contracts.Documents;
using dnSpy.Contracts.Settings;

namespace dnSpy.Avalonia.UI {
	// Named lists of files. The files of the current list are the ones in the tree view, they're
	// copied to the list when another list is opened and when the settings are saved.
	[Export]
	sealed class AssemblyLists {
		static readonly Guid SETTINGS_GUID = new Guid("7B0D8C3F-3C0A-4C39-A6E5-6A6B1D0E2F15");
		const string ListSection = "List";
		const string FileSection = "File";
		public const string DefaultName = "Default";

		readonly ISettingsService settingsService;

		public SortedDictionary<string, List<DsDocumentInfo>> Lists { get; } = new SortedDictionary<string, List<DsDocumentInfo>>(StringComparer.CurrentCultureIgnoreCase);
		public string CurrentName { get; set; }

		[ImportingConstructor]
		AssemblyLists(ISettingsService settingsService) {
			this.settingsService = settingsService;
			var sect = settingsService.GetOrCreateSection(SETTINGS_GUID);
			CurrentName = sect.Attribute<string>(nameof(CurrentName)) ?? DefaultName;
			foreach (var listSect in sect.SectionsWithName(ListSection)) {
				if (listSect.Attribute<string>("Name") is not string name)
					continue;
				var files = new List<DsDocumentInfo>();
				foreach (var fileSect in listSect.SectionsWithName(FileSection)) {
					if (fileSect.Attribute<string>("Name") is string filename)
						files.Add(new DsDocumentInfo(filename, fileSect.Attribute<Guid?>("Type") ?? DocumentConstants.DOCUMENTTYPE_FILE));
				}
				Lists[name] = files;
			}
			if (!Lists.ContainsKey(CurrentName))
				Lists[CurrentName] = new List<DsDocumentInfo>();
		}

		public void Save() {
			var sect = settingsService.RecreateSection(SETTINGS_GUID);
			sect.Attribute(nameof(CurrentName), CurrentName);
			foreach (var (name, files) in Lists) {
				var listSect = sect.CreateSection(ListSection);
				listSect.Attribute("Name", name);
				foreach (var info in files) {
					var fileSect = listSect.CreateSection(FileSection);
					fileSect.Attribute("Name", info.Name);
					fileSect.Attribute("Type", info.Type);
				}
			}
		}
	}
}
