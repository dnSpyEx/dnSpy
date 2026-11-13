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
using System.Threading;
using System.Threading.Tasks;
using dnlib.DotNet;
using dnSpy.Contracts.Documents;

namespace dnSpy.Search {
	sealed class SearchMatchesEventArgs : EventArgs {
		public IReadOnlyList<SearchMatch> Matches { get; }
		public SearchMatchesEventArgs(IReadOnlyList<SearchMatch> matches) => Matches = matches;
	}

	/// <summary>
	/// Searches documents on a thread pool thread. The events are raised on the UI thread (using the post
	/// delegate) and they're not raised after <see cref="Cancel"/> has been called.
	/// </summary>
	sealed class BackgroundDocumentSearch {
		readonly DocumentSearchOptions options;
		readonly Action<Action> postToUIThread;
		readonly CancellationTokenSource cancellationTokenSource;
		readonly object lockObj = new object();
		readonly List<SearchMatch> pendingMatches = new List<SearchMatch>();
		int totalMatches;
		bool hasStarted;

		/// <summary>
		/// Raised on the UI thread when new matches were found
		/// </summary>
		public event EventHandler<SearchMatchesEventArgs>? NewMatches;

		/// <summary>
		/// Raised on the UI thread when the search has completed (all matches have been reported)
		/// </summary>
		public event EventHandler? Completed;

		/// <summary>
		/// true if the search was stopped because it found more than <see cref="DocumentSearchOptions.MaxResults"/> matches
		/// </summary>
		public bool TooManyResults { get; private set; }

		public bool IsCompleted { get; private set; }
		public bool IsCanceled => cancellationTokenSource.IsCancellationRequested && !IsCompleted;
		public int MaxResults => options.MaxResults;

		public BackgroundDocumentSearch(DocumentSearchOptions options, Action<Action> postToUIThread) {
			this.options = options ?? throw new ArgumentNullException(nameof(options));
			this.postToUIThread = postToUIThread ?? throw new ArgumentNullException(nameof(postToUIThread));
			cancellationTokenSource = new CancellationTokenSource();
		}

		public void Cancel() {
			if (!IsCompleted)
				cancellationTokenSource.Cancel();
		}

		/// <summary>
		/// Searches top level documents (assemblies, modules, non-.NET files)
		/// </summary>
		public void Start(IEnumerable<IDsDocument> documents) {
			var array = documents.ToArray();
			Start(token => Parallel.ForEach(array, CreateParallelOptions(token), document => CreateEngine(token).SearchDocument(document)));
		}

		/// <summary>
		/// Searches types (and their members)
		/// </summary>
		public void Start(IEnumerable<(IDsDocument module, TypeDef type)> types) {
			var array = types.ToArray();
			Start(token => Parallel.ForEach(array, CreateParallelOptions(token), info => CreateEngine(token).SearchType(info.module, info.type)));
		}

		static ParallelOptions CreateParallelOptions(CancellationToken token) =>
			new ParallelOptions { CancellationToken = token, MaxDegreeOfParallelism = Environment.ProcessorCount };

		DocumentSearchEngine CreateEngine(CancellationToken token) => new DocumentSearchEngine(options, AddMatch, token);

		void Start(Action<CancellationToken> search) {
			if (hasStarted)
				throw new InvalidOperationException();
			hasStarted = true;
			var token = cancellationTokenSource.Token;
			Task.Run(() => {
				try {
					search(token);
				}
				catch (Exception ex) {
					// Other exceptions (eg. invalid metadata) and cancellation stop the search, the matches found so far are kept
					if (ex is TooManyResultsException || (ex is AggregateException aex && aex.Flatten().InnerExceptions.Any(a => a is TooManyResultsException)))
						TooManyResults = true;
				}
				finally {
					postToUIThread(SearchCompleted);
				}
			});
		}

		void SearchCompleted() {
			// Report the matches that were found just before the search ended
			EmptyMatchesQueue();
			if (cancellationTokenSource.IsCancellationRequested)
				return;
			IsCompleted = true;
			Completed?.Invoke(this, EventArgs.Empty);
		}

		sealed class TooManyResultsException : Exception {
		}

		void AddMatch(SearchMatch match) {
			cancellationTokenSource.Token.ThrowIfCancellationRequested();
			bool start;
			lock (lockObj) {
				if (totalMatches++ >= options.MaxResults)
					throw new TooManyResultsException();
				pendingMatches.Add(match);
				start = pendingMatches.Count == 1;
			}
			if (start)
				postToUIThread(EmptyMatchesQueue);
		}

		void EmptyMatchesQueue() {
			SearchMatch[] matches;
			lock (lockObj) {
				if (pendingMatches.Count == 0)
					return;
				matches = pendingMatches.ToArray();
				pendingMatches.Clear();
			}
			// If it was canceled, don't notify the owner
			if (cancellationTokenSource.IsCancellationRequested)
				return;
			NewMatches?.Invoke(this, new SearchMatchesEventArgs(matches));
		}
	}
}
