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
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using dnlib.DotNet;
using dnSpy.Avalonia.Controls;
using dnSpy.Avalonia.Images;
using dnSpy.Contracts.Decompiler;
using dnSpy.Contracts.Documents;
using dnSpy.Contracts.Images;
using dnSpy.Contracts.Utilities;
using dnSpy.Search;

namespace dnSpy.Avalonia.Search {
	// A search result shown in the list
	sealed class SearchResultVM {
		public SearchMatch Match { get; }
		public ColoredText Name { get; }
		public ColoredText Location { get; }
		public Bitmap? Icon { get; }
		public Bitmap? LocationIcon { get; }
		public ColoredText ToolTip => toolTip ??= CreateToolTip();
		// The list is sorted by the name like the WPF search results
		public string SortKey { get; }

		readonly IDecompiler decompiler;
		ColoredText? toolTip;

		public SearchResultVM(SearchMatch match, IDecompiler decompiler) {
			Match = match;
			this.decompiler = decompiler;
			Name = new ColoredText();
			SearchMatchFormatter.WriteName(Name, decompiler, match);
			Location = new ColoredText();
			SearchMatchFormatter.WriteLocation(Location, decompiler, match);
			Icon = GetImage(SearchMatchFormatter.GetImageName(match.Object));
			LocationIcon = GetImage(SearchMatchFormatter.GetImageName(match.Location));
			SortKey = Name.ToString();
		}

		static Bitmap? GetImage(string? name) => name is null ? null : ImageCache.Get(name);

		ColoredText CreateToolTip() {
			var output = new ColoredText();
			SearchMatchFormatter.WriteToolTip(output, decompiler, match: Match);
			return output;
		}

		public override string ToString() => SortKey;
	}

	sealed class SearchTypeItem {
		public SearchType SearchType { get; }
		public string Name { get; }
		public string? ShortcutKey { get; }
		public Bitmap? Icon { get; }

		public SearchTypeItem(SearchType searchType, string name, string imageName, string? shortcutKey) {
			SearchType = searchType;
			Name = name;
			ShortcutKey = shortcutKey;
			Icon = ImageCache.Get(imageName);
		}

		public override string ToString() => Name;
	}

	// What can be searched, provided by the main window
	interface ISearchScope {
		// All top level documents
		IEnumerable<IDsDocument> AllDocuments { get; }
		// The top level documents of the selected tree nodes
		IEnumerable<IDsDocument> SelectedDocuments { get; }
		// The types of the selected tree nodes and their modules
		IEnumerable<(IDsDocument module, TypeDef type)> SelectedTypes { get; }
	}

	sealed class SearchResultActivatedEventArgs : EventArgs {
		public SearchMatch Match { get; }
		public bool NewTab { get; }

		public SearchResultActivatedEventArgs(SearchMatch match, bool newTab) {
			Match = match;
			NewTab = newTab;
		}
	}

	// The search tool panel: search text, search type and location, options and the results. The documents
	// are searched on a background thread and the search is restarted when the text or the options change.
	sealed class SearchPanel : DockPanel {
		const int DEFAULT_DELAY_SEARCH_MS = 500;

		static readonly string[] searchLocationNames = new string[(int)SearchLocation.Last] {
			"All Files",
			"Selected Files",
			"Files in Same Folder",
			"Selected Type",
		};

		readonly SearchSettings settings;
		readonly Func<IDecompiler> getDecompiler;
		readonly ISearchScope scope;
		readonly TextBox searchTextBox;
		readonly ComboBox searchTypeComboBox;
		readonly ComboBox searchLocationComboBox;
		readonly CheckBox matchWholeWordsCheckBox;
		readonly CheckBox caseSensitiveCheckBox;
		readonly CheckBox matchAnySearchTermCheckBox;
		readonly CheckBox searchFrameworkAssembliesCheckBox;
		readonly CheckBox searchCompilerGeneratedMembersCheckBox;
		readonly ListBox resultsListBox;
		readonly TextBlock statusTextBlock;
		readonly ObservableCollection<SearchResultVM> results = new ObservableCollection<SearchResultVM>();
		readonly List<SearchTypeItem> searchTypes = new List<SearchTypeItem>();
		// Set while waiting for the user to stop typing
		CancellationTokenSource? delayedSearchCancellation;
		BackgroundDocumentSearch? currentSearch;
		bool updatingControls;
		bool canSearch;

		public event EventHandler<SearchResultActivatedEventArgs>? ResultActivated;

		internal TextBox SearchTextBox => searchTextBox;
		internal ComboBox SearchTypeComboBox => searchTypeComboBox;
		internal ListBox ResultsListBox => resultsListBox;
		internal IReadOnlyList<SearchResultVM> Results => results;
		internal SearchSettings Settings => settings;
		internal string StatusText => statusTextBlock.Text ?? string.Empty;
		// true while the background search is running or waiting for the delay timer
		internal bool IsSearching => delayedSearchCancellation is not null || (currentSearch is not null && !currentSearch.IsCompleted);
		internal bool TooManyResults => currentSearch?.TooManyResults == true;

		public string SearchText {
			get => searchTextBox.Text ?? string.Empty;
			set => searchTextBox.Text = value;
		}

		// Set when the panel is shown. Nothing is searched while it's hidden.
		public bool CanSearch {
			get => canSearch;
			set {
				if (canSearch == value)
					return;
				canSearch = value;
				if (value)
					Restart();
				else
					Clear();
			}
		}

		public SearchPanel(SearchSettings settings, Func<IDecompiler> getDecompiler, ISearchScope scope) {
			this.settings = settings;
			this.getDecompiler = getDecompiler;
			this.scope = scope;

			AddSearchType(SearchType.AssemblyDef, "Assembly", DsImageStrings.Assembly, null);
			AddSearchType(SearchType.ModuleDef, "Module", DsImageStrings.ModulePublic, null);
			AddSearchType(SearchType.Namespace, "Namespace", DsImageStrings.Namespace, null);
			AddSearchType(SearchType.TypeDef, "Type", DsImageStrings.ClassPublic, "Ctrl+T");
			AddSearchType(SearchType.FieldDef, "Field", DsImageStrings.FieldPublic, "Ctrl+F");
			AddSearchType(SearchType.MethodDef, "Method", DsImageStrings.MethodPublic, "Ctrl+M");
			AddSearchType(SearchType.PropertyDef, "Property", DsImageStrings.Property, "Ctrl+P");
			AddSearchType(SearchType.EventDef, "Event", DsImageStrings.EventPublic, "Ctrl+E");
			AddSearchType(SearchType.ParamDef, "Parameter", DsImageStrings.Parameter, "Ctrl+J");
			AddSearchType(SearchType.Local, "Local", DsImageStrings.LocalVariable, "Ctrl+I");
			AddSearchType(SearchType.ParamLocal, "Parameter/Local", DsImageStrings.LocalVariable, "Ctrl+N");
			AddSearchType(SearchType.AssemblyRef, "AssemblyRef", DsImageStrings.Reference, null);
			AddSearchType(SearchType.ModuleRef, "ModuleRef", DsImageStrings.Reference, null);
			AddSearchType(SearchType.Resource, "Resource", DsImageStrings.Dialog, "Ctrl+R");
			AddSearchType(SearchType.GenericTypeDef, "Generic Type", DsImageStrings.Template, null);
			AddSearchType(SearchType.NonGenericTypeDef, "Non-Generic Type", DsImageStrings.ClassPublic, null);
			AddSearchType(SearchType.EnumTypeDef, "Enum", DsImageStrings.EnumerationPublic, null);
			AddSearchType(SearchType.InterfaceTypeDef, "Interface", DsImageStrings.InterfacePublic, null);
			AddSearchType(SearchType.ClassTypeDef, "Class", DsImageStrings.ClassPublic, null);
			AddSearchType(SearchType.StructTypeDef, "Struct", DsImageStrings.StructurePublic, null);
			AddSearchType(SearchType.DelegateTypeDef, "Delegate", DsImageStrings.DelegatePublic, null);
			AddSearchType(SearchType.Member, "Member", DsImageStrings.Property, "Ctrl+U");
			AddSearchType(SearchType.Any, "All of the Above", DsImageStrings.ClassPublic, "Ctrl+B");
			AddSearchType(SearchType.Literal, "Number/String", DsImageStrings.ConstantPublic, "Ctrl+L");

			searchTextBox = new TextBox { Watermark = "Search", Margin = new Thickness(2), VerticalAlignment = VerticalAlignment.Center };
			searchTextBox.TextChanged += (s, e) => DelayStartSearch();
			searchTypeComboBox = new ComboBox {
				Margin = new Thickness(2),
				MinWidth = 170,
				ItemsSource = searchTypes,
				ItemTemplate = new FuncDataTemplate<SearchTypeItem>((item, _) => new StackPanel {
					Orientation = Orientation.Horizontal,
					Spacing = 4,
					Children = {
						new Image { Width = 16, Height = 16, Source = item?.Icon },
						new TextBlock { Text = item?.Name, VerticalAlignment = VerticalAlignment.Center },
					},
				}),
			};
			ToolTip.SetTip(searchTypeComboBox, "Search for");
			searchTypeComboBox.SelectionChanged += (s, e) => {
				if (!updatingControls && searchTypeComboBox.SelectedItem is SearchTypeItem item)
					settings.SearchType = item.SearchType;
			};
			searchLocationComboBox = new ComboBox { Margin = new Thickness(2), MinWidth = 130, ItemsSource = searchLocationNames };
			ToolTip.SetTip(searchLocationComboBox, "Search in");
			searchLocationComboBox.SelectionChanged += (s, e) => {
				if (!updatingControls && searchLocationComboBox.SelectedIndex >= 0)
					settings.SearchLocation = (SearchLocation)searchLocationComboBox.SelectedIndex;
			};
			matchWholeWordsCheckBox = CreateCheckBox("Match Whole Words", v => settings.MatchWholeWords = v);
			caseSensitiveCheckBox = CreateCheckBox("Case Sensitive Search", v => settings.CaseSensitive = v);
			matchAnySearchTermCheckBox = CreateCheckBox("Match Any Search Term", v => settings.MatchAnySearchTerm = v);
			searchFrameworkAssembliesCheckBox = CreateCheckBox("Search in framework assemblies", v => settings.SearchFrameworkAssemblies = v);
			searchCompilerGeneratedMembersCheckBox = CreateCheckBox("Search compiler generated members", v => settings.SearchCompilerGeneratedMembers = v);

			var topGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
			Grid.SetColumn(searchTypeComboBox, 1);
			Grid.SetColumn(searchLocationComboBox, 2);
			topGrid.Children.Add(searchTextBox);
			topGrid.Children.Add(searchTypeComboBox);
			topGrid.Children.Add(searchLocationComboBox);
			SetDock(topGrid, Dock.Top);
			Children.Add(topGrid);

			var options = new WrapPanel {
				Margin = new Thickness(2, 0),
				Children = {
					matchWholeWordsCheckBox,
					caseSensitiveCheckBox,
					matchAnySearchTermCheckBox,
					searchFrameworkAssembliesCheckBox,
					searchCompilerGeneratedMembersCheckBox,
				},
			};
			SetDock(options, Dock.Top);
			Children.Add(options);

			statusTextBlock = new TextBlock { Margin = new Thickness(4, 2) };
			SetDock(statusTextBlock, Dock.Bottom);
			Children.Add(statusTextBlock);

			resultsListBox = new ListBox {
				SelectionMode = SelectionMode.Single,
				ItemsSource = results,
				ItemTemplate = new FuncDataTemplate<SearchResultVM>((vm, _) => CreateResultControl(vm)),
			};
			resultsListBox.DoubleTapped += ResultsListBox_DoubleTapped;
			// Before the list box items get it
			resultsListBox.AddHandler(KeyDownEvent, ResultsListBox_KeyDown, RoutingStrategies.Tunnel);
			Children.Add(resultsListBox);

			UpdateControls();
			settings.PropertyChanged += Settings_PropertyChanged;
		}

		void AddSearchType(SearchType searchType, string name, string imageName, string? shortcutKey) =>
			searchTypes.Add(new SearchTypeItem(searchType, name, imageName, shortcutKey));

		CheckBox CreateCheckBox(string text, Action<bool> setValue) {
			var checkBox = new CheckBox { Content = text, Margin = new Thickness(2, 0, 10, 0) };
			checkBox.IsCheckedChanged += (s, e) => {
				if (!updatingControls)
					setValue(checkBox.IsChecked == true);
			};
			return checkBox;
		}

		static Control CreateResultControl(SearchResultVM? vm) {
			var panel = new DockPanel { Background = global::Avalonia.Media.Brushes.Transparent };
			if (vm is null)
				return panel;
			var image = new Image { Width = 16, Height = 16, Margin = new Thickness(0, 0, 4, 0), Source = vm.Icon };
			SetDock(image, Dock.Left);
			panel.Children.Add(image);
			var location = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness(16, 0, 0, 0), Opacity = 0.8 };
			if (vm.LocationIcon is not null)
				location.Children.Add(new Image { Width = 16, Height = 16, Source = vm.LocationIcon });
			location.Children.Add(new ColoredTextBlock { ColoredText = vm.Location, VerticalAlignment = VerticalAlignment.Center });
			SetDock(location, Dock.Right);
			panel.Children.Add(location);
			panel.Children.Add(new ColoredTextBlock { ColoredText = vm.Name, VerticalAlignment = VerticalAlignment.Center, TextTrimming = global::Avalonia.Media.TextTrimming.CharacterEllipsis });
			// The tool tip is created when it's shown
			ToolTip.SetTip(panel, string.Empty);
			panel.AddHandler(ToolTip.ToolTipOpeningEvent, (s, e) => {
				if (ToolTip.GetTip(panel) is string)
					ToolTip.SetTip(panel, new ColoredTextBlock { ColoredText = vm.ToolTip, MaxWidth = 800, TextWrapping = global::Avalonia.Media.TextWrapping.Wrap });
			});
			return panel;
		}

		void UpdateControls() {
			updatingControls = true;
			try {
				searchTypeComboBox.SelectedItem = searchTypes.FirstOrDefault(a => a.SearchType == settings.SearchType) ?? searchTypes.First(a => a.SearchType == SearchType.Any);
				searchLocationComboBox.SelectedIndex = (int)settings.SearchLocation;
				matchWholeWordsCheckBox.IsChecked = settings.MatchWholeWords;
				caseSensitiveCheckBox.IsChecked = settings.CaseSensitive;
				matchAnySearchTermCheckBox.IsChecked = settings.MatchAnySearchTerm;
				searchFrameworkAssembliesCheckBox.IsChecked = settings.SearchFrameworkAssemblies;
				searchCompilerGeneratedMembersCheckBox.IsChecked = settings.SearchCompilerGeneratedMembers;
			}
			finally {
				updatingControls = false;
			}
		}

		void Settings_PropertyChanged(object? sender, PropertyChangedEventArgs e) {
			UpdateControls();
			Restart();
		}

		public void FocusSearchTextBox() {
			searchTextBox.SelectAll();
			searchTextBox.Focus();
		}

		protected override void OnKeyDown(KeyEventArgs e) {
			if (e.KeyModifiers == KeyModifiers.Control) {
				// Same shortcuts as the WPF search window
				var key = e.Key.ToString();
				var searchType = searchTypes.FirstOrDefault(a => a.ShortcutKey == "Ctrl+" + key);
				SearchLocation? location = e.Key switch {
					Key.G => SearchLocation.AllFiles,
					Key.S => SearchLocation.SelectedFiles,
					Key.D => SearchLocation.AllFilesInSameDir,
					Key.Q => SearchLocation.SelectedType,
					_ => null,
				};
				if (searchType is not null || location is not null) {
					if (searchType is not null)
						settings.SearchType = searchType.SearchType;
					if (location is not null)
						settings.SearchLocation = location.Value;
					if (!searchTextBox.IsKeyboardFocusWithin)
						FocusSearchTextBox();
					e.Handled = true;
					return;
				}
			}
			// Down arrow in the search box moves to the results
			if (e.Key == Key.Down && e.KeyModifiers == KeyModifiers.None && searchTextBox.IsKeyboardFocusWithin && results.Count > 0) {
				if (resultsListBox.SelectedIndex < 0)
					resultsListBox.SelectedIndex = 0;
				resultsListBox.ScrollIntoView(resultsListBox.SelectedIndex);
				resultsListBox.ContainerFromIndex(resultsListBox.SelectedIndex)?.Focus(NavigationMethod.Directional);
				e.Handled = true;
				return;
			}
			base.OnKeyDown(e);
		}

		void ResultsListBox_KeyDown(object? sender, KeyEventArgs e) {
			if (e.Key == Key.Enter && (e.KeyModifiers == KeyModifiers.None || e.KeyModifiers == KeyModifiers.Control || e.KeyModifiers == KeyModifiers.Shift)) {
				FollowSelectedResult(e.KeyModifiers != KeyModifiers.None);
				e.Handled = true;
			}
		}

		void ResultsListBox_DoubleTapped(object? sender, TappedEventArgs e) {
			if ((e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true) is null)
				return;
			FollowSelectedResult((e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Shift)) != 0);
			e.Handled = true;
		}

		public void FollowSelectedResult(bool newTab) {
			if (resultsListBox.SelectedItem is SearchResultVM vm)
				ResultActivated?.Invoke(this, new SearchResultActivatedEventArgs(vm.Match, newTab));
		}

		void DelayStartSearch() {
			CancelDelayedSearch();
			if (!canSearch)
				return;
			var cancellation = delayedSearchCancellation = new CancellationTokenSource();
			Task.Delay(DEFAULT_DELAY_SEARCH_MS, cancellation.Token).ContinueWith(t => Dispatcher.UIThread.Post(() => {
				if (delayedSearchCancellation == cancellation)
					Restart();
			}), CancellationToken.None, TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.Default);
		}

		void CancelDelayedSearch() {
			delayedSearchCancellation?.Cancel();
			delayedSearchCancellation = null;
		}

		// Cancels the current search and searches again
		public void Restart() {
			StopSearch();
			results.Clear();
			StartSearch();
		}

		// Cancels the search and clears the search text and results
		public void Clear() {
			StopSearch();
			searchTextBox.Text = string.Empty;
			// Changing the text started the delayed search
			CancelDelayedSearch();
			results.Clear();
			statusTextBlock.Text = string.Empty;
		}

		void StopSearch() {
			CancelDelayedSearch();
			if (currentSearch is not null) {
				currentSearch.Cancel();
				currentSearch.NewMatches -= Search_NewMatches;
				currentSearch.Completed -= Search_Completed;
				currentSearch = null;
			}
		}

		void StartSearch() {
			var text = SearchText;
			if (!canSearch || string.IsNullOrEmpty(text)) {
				statusTextBlock.Text = string.Empty;
				return;
			}

			var searchType = settings.SearchType;
			var comparer = SearchTypeUtils.CreateSearchComparer(searchType, text, settings.CaseSensitive, settings.MatchWholeWords, settings.MatchAnySearchTerm);
			var options = new DocumentSearchOptions(comparer, SearchTypeUtils.GetFlags(searchType), getDecompiler()) {
				SearchCompilerGeneratedMembers = settings.SearchCompilerGeneratedMembers,
			};
			var search = currentSearch = new BackgroundDocumentSearch(options, a => Dispatcher.UIThread.Post(a, DispatcherPriority.Background));
			search.NewMatches += Search_NewMatches;
			search.Completed += Search_Completed;
			statusTextBlock.Text = "Searching...";
			// The documents are read on the UI thread, the search runs on a thread pool thread
			if (settings.SearchLocation == SearchLocation.SelectedType)
				search.Start(scope.SelectedTypes.ToArray());
			else
				search.Start(GetDocumentsToSearch(settings.SearchLocation).ToArray());
		}

		IEnumerable<IDsDocument> GetDocumentsToSearch(SearchLocation location) {
			switch (location) {
			case SearchLocation.AllFiles:
				return scope.AllDocuments.Where(CanSearchDocument);
			case SearchLocation.SelectedFiles:
				return scope.SelectedDocuments.Where(CanSearchDocument).Distinct();
			case SearchLocation.AllFilesInSameDir:
				var dirs = new HashSet<string>(scope.SelectedDocuments.Select(a => GetDirectory(a)).OfType<string>(), StringComparer.OrdinalIgnoreCase);
				return scope.AllDocuments.Where(a => CanSearchDocument(a) && GetDirectory(a) is string dir && dirs.Contains(dir));
			default:
				throw new InvalidOperationException();
			}
		}

		static string? GetDirectory(IDsDocument document) {
			if (!File.Exists(document.Filename))
				return null;
			return Path.GetDirectoryName(document.Filename);
		}

		bool CanSearchDocument(IDsDocument document) =>
			settings.SearchFrameworkAssemblies || !FrameworkFileUtils.IsFrameworkAssembly(document.Filename, document.AssemblyDef?.Name);

		void Search_NewMatches(object? sender, SearchMatchesEventArgs e) {
			if (sender != currentSearch)
				return;
			var decompiler = getDecompiler();
			foreach (var match in e.Matches)
				Insert(new SearchResultVM(match, decompiler));
			statusTextBlock.Text = $"Searching... {results.Count:n0} result(s)";
		}

		void Insert(SearchResultVM vm) {
			int lo = 0, hi = results.Count - 1;
			while (lo <= hi) {
				int mid = lo + (hi - lo) / 2;
				if (StringComparer.CurrentCultureIgnoreCase.Compare(results[mid].SortKey, vm.SortKey) <= 0)
					lo = mid + 1;
				else
					hi = mid - 1;
			}
			results.Insert(lo, vm);
		}

		void Search_Completed(object? sender, EventArgs e) {
			if (sender != currentSearch || currentSearch is null)
				return;
			if (currentSearch.TooManyResults)
				statusTextBlock.Text = $"Search aborted, more than {currentSearch.MaxResults:n0} results found.";
			else
				statusTextBlock.Text = results.Count == 1 ? "1 result" : $"{results.Count:n0} results";
		}

		// The decompiler (language) changed: the names are written by the decompiler
		public void RefreshResults() {
			var decompiler = getDecompiler();
			var selected = resultsListBox.SelectedItem as SearchResultVM;
			var newResults = results.Select(a => new SearchResultVM(a.Match, decompiler)).OrderBy(a => a.SortKey, StringComparer.CurrentCultureIgnoreCase).ToArray();
			results.Clear();
			foreach (var vm in newResults)
				results.Add(vm);
			if (selected is not null)
				resultsListBox.SelectedItem = newResults.FirstOrDefault(a => a.Match == selected.Match);
		}
	}
}
