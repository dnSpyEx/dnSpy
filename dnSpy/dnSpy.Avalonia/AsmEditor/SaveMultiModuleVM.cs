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
using System.Collections.ObjectModel;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;
using dnSpy.AsmEditor.SaveModule;
using dnSpy.Contracts.MVVM;

namespace dnSpy.Avalonia.AsmEditor {
	// The Save All dialog when more than one module was modified: the files that will be saved, each one's options
	// can be edited (Options... button) before they're saved. Like WPF's SaveMultiModuleVM but the modules are
	// saved by a delegate (it writes the file on another thread).
	sealed class SaveMultiModuleVM : ViewModelBase {
		enum SaveState {
			// The user can change the options
			Loaded,
			Saving,
			// Final state even if some files weren't saved
			Saved,
		}

		SaveState State {
			get => state;
			set {
				if (state == value)
					return;
				state = value;
				OnPropertyChanged(nameof(IsLoaded));
				OnPropertyChanged(nameof(IsSaving));
				OnPropertyChanged(nameof(IsSaved));
				OnPropertyChanged(nameof(CanSave));
				OnModuleSettingsSaved();
				if (state == SaveState.Saved)
					SaveCompleted?.Invoke(this, EventArgs.Empty);
			}
		}
		SaveState state = SaveState.Loaded;

		public ICommand SaveCommand => new RelayCommand(a => _ = SaveAsync(), a => CanExecuteSave);
		public ICommand CancelSaveCommand => new RelayCommand(a => CancelSave(), a => IsSaving && !cancelRequested);

		// Raised when all files have been saved or the save was canceled or failed
		public event EventHandler? SaveCompleted;

		public bool IsLoaded => State == SaveState.Loaded;
		public bool IsSaving => State == SaveState.Saving;
		public bool IsSaved => State == SaveState.Saved;
		public bool CanSave => IsLoaded;
		public bool CanExecuteSave => IsLoaded && CanExecuteSaveError is null;
		public bool CanShowModuleErrors => IsLoaded && CanExecuteSaveError is not null;

		public string? CanExecuteSaveError {
			get {
				for (int i = 0; i < Modules.Count; i++) {
					var module = Modules[i];
					if (module.HasError)
						return $"File #{i + 1} ({(module.FileName.Trim() == string.Empty ? "<empty filename>" : module.FileName)}) has errors -- Fix the errors by editing the options.";
				}
				return null;
			}
		}

		// Called after a module's options were edited
		public void OnModuleSettingsSaved() {
			OnPropertyChanged(nameof(CanExecuteSaveError));
			OnPropertyChanged(nameof(CanExecuteSave));
			OnPropertyChanged(nameof(CanShowModuleErrors));
		}

		public bool HasSaveErrors => ErrorCount != 0;
		public int ErrorCount {
			get => errorCount;
			private set {
				if (errorCount != value) {
					errorCount = value;
					OnPropertyChanged(nameof(ErrorCount));
					OnPropertyChanged(nameof(HasSaveErrors));
				}
			}
		}
		int errorCount;

		public string LogMessage => logMessage.ToString();
		readonly StringBuilder logMessage = new StringBuilder();

		public double TotalProgress {
			get => totalProgress;
			private set {
				if (totalProgress != value) {
					totalProgress = value;
					OnPropertyChanged(nameof(TotalProgress));
				}
			}
		}
		double totalProgress;

		public string CurrentFileName {
			get => currentFileName;
			private set {
				if (currentFileName != value) {
					currentFileName = value;
					OnPropertyChanged(nameof(CurrentFileName));
				}
			}
		}
		string currentFileName = string.Empty;

		public ObservableCollection<SaveModuleOptionsVM> Modules { get; }

		public SaveModuleOptionsVM? SelectedModule {
			get => selectedModule;
			set {
				if (selectedModule != value) {
					selectedModule = value;
					OnPropertyChanged(nameof(SelectedModule));
				}
			}
		}
		SaveModuleOptionsVM? selectedModule;

		// The modules that were saved
		public IReadOnlyCollection<SaveModuleOptionsVM> SavedModules => savedModules;
		readonly HashSet<SaveModuleOptionsVM> savedModules = new HashSet<SaveModuleOptionsVM>();
		public bool AllSaved => savedModules.Count == Modules.Count;

		// Saves a module, returns an error message or null if it was saved
		readonly Func<SaveModuleOptionsVM, Task<string?>> saveModule;
		bool cancelRequested;

		public SaveMultiModuleVM(IEnumerable<SaveModuleOptionsVM> modules, Func<SaveModuleOptionsVM, Task<string?>> saveModule) {
			Modules = new ObservableCollection<SaveModuleOptionsVM>(modules);
			selectedModule = Modules.Count == 0 ? null : Modules[0];
			this.saveModule = saveModule;
			foreach (var module in Modules)
				module.PropertyChanged += (s, e) => OnModuleSettingsSaved();
		}

		public async Task SaveAsync() {
			if (!CanExecuteSave)
				return;
			State = SaveState.Saving;
			var modules = new List<SaveModuleOptionsVM>(Modules);
			for (int i = 0; i < modules.Count; i++) {
				if (cancelRequested) {
					AddMessage("Save was canceled by user.", isError: true);
					break;
				}
				var module = modules[i];
				CurrentFileName = module.FileName;
				AddMessage($"Writing {module.FileName}...", isError: false);
				string? error;
				try {
					error = await saveModule(module);
				}
				catch (Exception ex) {
					error = ex.Message;
				}
				if (error is null)
					savedModules.Add(module);
				else
					AddMessage(error, isError: true);
				TotalProgress = 100.0 * (i + 1) / modules.Count;
			}
			if (AllSaved)
				AddMessage("All files written to disk.", isError: false);
			CurrentFileName = string.Empty;
			State = SaveState.Saved;
		}

		// The file that's being written isn't interrupted, the remaining files aren't saved
		public void CancelSave() {
			if (IsSaving)
				cancelRequested = true;
		}

		void AddMessage(string message, bool isError) {
			logMessage.AppendLine(message);
			OnPropertyChanged(nameof(LogMessage));
			if (isError)
				ErrorCount++;
		}
	}
}
