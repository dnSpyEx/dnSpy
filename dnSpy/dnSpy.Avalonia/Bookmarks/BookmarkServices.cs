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
using dnSpy.Bookmarks.Impl;
using dnSpy.Contracts.Bookmarks;
using dnSpy.Contracts.Bookmarks.DotNet;
using dnSpy.Contracts.Settings;

namespace dnSpy.Avalonia.Bookmarks {
	// The bookmark services used by the UI. They must only be used by the UI thread.
	[Export(typeof(BookmarkServices))]
	sealed class BookmarkServices {
		readonly Lazy<BookmarksService> bookmarks;
		readonly Lazy<BookmarkLocationFormatterService> formatters;
		readonly Lazy<DotNetBookmarkFactory> factory;
		readonly Lazy<BookmarkLocationSerializerService> locationSerializer;
		readonly Lazy<ISettingsServiceFactory> settingsServiceFactory;

		public BookmarksService Bookmarks => bookmarks.Value;
		public BookmarkLocationFormatterService Formatters => formatters.Value;
		public DotNetBookmarkFactory Factory => factory.Value;

		[ImportingConstructor]
		BookmarkServices(Lazy<BookmarksService> bookmarks, Lazy<BookmarkLocationFormatterService> formatters, Lazy<DotNetBookmarkFactory> factory, Lazy<BookmarkLocationSerializerService> locationSerializer, Lazy<ISettingsServiceFactory> settingsServiceFactory) {
			this.bookmarks = bookmarks;
			this.formatters = formatters;
			this.factory = factory;
			this.locationSerializer = locationSerializer;
			this.settingsServiceFactory = settingsServiceFactory;
		}

		// Throws if the file can't be written
		public void Export(string filename, Bookmark[] bookmarks) {
			var settingsService = settingsServiceFactory.Value.Create();
			new BookmarksSerializer(settingsService, locationSerializer.Value).Save(bookmarks);
			settingsService.Save(filename);
		}

		// Throws if the file can't be read
		public void Import(string filename) {
			var settingsService = settingsServiceFactory.Value.Create();
			settingsService.Open(filename);
			Bookmarks.Add(new BookmarksSerializer(settingsService, locationSerializer.Value).Load());
		}
	}
}
