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
using System.ComponentModel.Composition;
using dnSpy.Contracts.App;
using dnSpy.Contracts.ToolWindows.App;

namespace dnSpy.Search {
	[Export(typeof(IAppCommandLineArgsHandler))]
	sealed class AppCommandLineArgsHandler : IAppCommandLineArgsHandler {
		readonly IDsToolWindowService toolWindowService;
		readonly Lazy<ISearchService> searchService;

		[ImportingConstructor]
		AppCommandLineArgsHandler(IDsToolWindowService toolWindowService, Lazy<ISearchService> searchService) {
			this.toolWindowService = toolWindowService;
			this.searchService = searchService;
		}

		public double Order => 1000;

		public void OnNewArgs(IAppCommandLineArgs args) {
			bool show = false;

			var loc = SearchCommandLineArgs.GetSearchLocation(args.SearchIn);
			var typ = SearchCommandLineArgs.GetSearchType(args.SearchFor);

			if (loc is not null) {
				show = true;
				searchService.Value.SearchLocation = loc.Value;
			}

			if (typ is not null) {
				show = true;
				searchService.Value.SearchType = typ.Value;
			}

			if (args.SearchText is not null) {
				show = true;
				searchService.Value.SearchText = args.SearchText;
			}

			if (show)
				toolWindowService.Show(SearchToolWindowContent.THE_GUID);
		}
	}
}
