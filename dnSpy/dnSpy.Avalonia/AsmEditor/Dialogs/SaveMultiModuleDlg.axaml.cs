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
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using dnSpy.AsmEditor.SaveModule;

namespace dnSpy.Avalonia.AsmEditor {
	// Save All when more than one module was modified. The dialog result is true if all modules were saved.
	sealed partial class SaveMultiModuleDlg : DialogWindow {
		public SaveMultiModuleDlg() {
			InitializeComponent();
			DataContextChanged += (s, e) => {
				if (DataContext is SaveMultiModuleVM data)
					data.SaveCompleted += Data_SaveCompleted;
			};
		}

		SaveMultiModuleVM? Data => DataContext as SaveMultiModuleVM;

		// The dialog stays open to show the errors
		void Data_SaveCompleted(object? sender, EventArgs e) {
			if (Data is SaveMultiModuleVM data && !data.HasSaveErrors)
				CloseDialog(data.AllSaved);
		}

		void optionsButton_Click(object? sender, RoutedEventArgs e) => ShowOptions(Data?.SelectedModule);

		void listBox_DoubleTapped(object? sender, TappedEventArgs e) {
			if ((e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true) is null)
				return;
			ShowOptions(Data?.SelectedModule);
		}

		void closeButton_Click(object? sender, RoutedEventArgs e) => CloseDialog(Data?.AllSaved == true);

		// Edits a copy of the module's options so Cancel doesn't change them
		internal void ShowOptions(SaveModuleOptionsVM? options) {
			if (options is null || Data is not SaveMultiModuleVM data || !data.IsLoaded)
				return;
			var clone = options.Clone();
			if (!new SaveModuleOptionsDlg { DataContext = clone }.ShowModal(this))
				return;
			clone.CopyTo(options);
			data.OnModuleSettingsSaved();
		}

		protected override void OnClosing(WindowClosingEventArgs e) {
			base.OnClosing(e);
			// The files are written on another thread, don't close the dialog until it's done
			if (Data is SaveMultiModuleVM data && data.IsSaving) {
				data.CancelSave();
				e.Cancel = true;
			}
		}
	}
}
