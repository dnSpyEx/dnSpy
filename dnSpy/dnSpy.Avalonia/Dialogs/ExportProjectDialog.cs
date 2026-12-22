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
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using dnlib.DotNet;
using dnlib.PE;
using dnSpy.Avalonia.AsmEditor;
using dnSpy.Avalonia.Debugger;
using dnSpy.Contracts.Decompiler;
using dnSpy.Contracts.Documents;
using dnSpy.Decompiler.MSBuild;

namespace dnSpy.Avalonia.Dialogs {
	// Decompiles modules to Visual Studio projects
	sealed class ExportProjectDialog : DialogWindow, IMSBuildProjectWriterLogger, IMSBuildProgressListener {
		readonly ModuleDef[] modules;
		readonly IDsDocumentService documentService;
		readonly IBamlDecompiler? bamlDecompiler;
		readonly IXamlOutputOptionsProvider? xamlOutputOptionsProvider;
		readonly CancellationTokenSource cancellation = new CancellationTokenSource();
		readonly ProgressBar progressBar = new ProgressBar { IsVisible = false, MinHeight = 8 };
		readonly TextBox log = new TextBox { IsReadOnly = true, AcceptsReturn = true, IsVisible = false, Height = 140, TextWrapping = TextWrapping.Wrap };
		readonly Button exportButton = new Button { Content = "_Export", IsDefault = true };
		readonly Button closeButton = new Button { Content = "Cancel", IsCancel = true };
		readonly StackPanel options;
		readonly TextBox solution;
		readonly CheckBox createSolution, sdkStyle, unpackResources, createResX, decompileXaml, dontReferenceStdLib;
		readonly ComboBox language, version;
		readonly IDecompiler[] decompilers;

		public TextBox Directory { get; }
		public CheckBox SdkStyle => sdkStyle;
		public bool IsExporting { get; private set; }
		public bool IsComplete { get; private set; }
		public string Log => log.Text ?? string.Empty;

		public ExportProjectDialog(ModuleDef[] modules, IDsDocumentService documentService, IDecompilerService decompilerService, IBamlDecompiler? bamlDecompiler, IXamlOutputOptionsProvider? xamlOutputOptionsProvider) {
			this.modules = modules;
			this.documentService = documentService;
			this.bamlDecompiler = bamlDecompiler;
			this.xamlOutputOptionsProvider = xamlOutputOptionsProvider;
			Title = "Export to Project";
			Width = 620;
			SizeToContent = SizeToContent.Height;
			exportButton.Classes.Add("dialog");
			closeButton.Classes.Add("dialog");

			decompilers = decompilerService.AllDecompilers.Where(a => a.ProjectFileExtension is not null).OrderBy(a => a.OrderUI).ToArray();
			language = new ComboBox { ItemsSource = decompilers.Select(a => a.UniqueNameUI).ToArray(), SelectedIndex = Math.Max(0, Array.IndexOf(decompilers, decompilerService.Decompiler)), MinWidth = 180 };
			var versions = Enum.GetValues<ProjectVersion>();
			version = new ComboBox { ItemsSource = versions, SelectedItem = ProjectVersion.VS2022, MinWidth = 180 };
			Directory = new TextBox();
			var browse = new Button { Content = "...", Margin = new Thickness(4, 0, 0, 0) };
			browse.Click += async (s, e) => {
				var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Export to Project" });
				if (folders.FirstOrDefault()?.TryGetLocalPath() is string dir)
					Directory.Text = dir;
			};
			DockPanel.SetDock(browse, Dock.Right);
			solution = new TextBox { Text = GetSolutionFilename(modules) };
			createSolution = new CheckBox { Content = "_Create a solution", IsChecked = true };
			solution.Bind(IsEnabledProperty, createSolution.GetObservable(CheckBox.IsCheckedProperty, a => a == true));
			sdkStyle = new CheckBox { Content = "Use the _SDK-style project format" };
			// .NET Core modules can only be compiled by the SDK
			sdkStyle.IsChecked = modules.All(a => a.Assembly?.CustomAttributes.Find("System.Runtime.Versioning.TargetFrameworkAttribute") is CustomAttribute ca &&
				ca.ConstructorArguments.Count > 0 && ca.ConstructorArguments[0].Value?.ToString()?.StartsWith(".NETFramework", StringComparison.Ordinal) == false);
			unpackResources = new CheckBox { Content = "_Unpack resources", IsChecked = true };
			createResX = new CheckBox { Content = "Create ._resx files", IsChecked = true };
			decompileXaml = new CheckBox { Content = "Decompile _BAML", IsChecked = bamlDecompiler is not null };
			createResX.Bind(IsEnabledProperty, unpackResources.GetObservable(CheckBox.IsCheckedProperty, a => a == true));
			decompileXaml.Bind(IsEnabledProperty, unpackResources.GetObservable(CheckBox.IsCheckedProperty, a => a == true && bamlDecompiler is not null));
			dontReferenceStdLib = new CheckBox { Content = "_Don't reference mscorlib", IsChecked = modules.Any(a => a.Assembly.IsCorLib()) };

			var form = DialogControls.CreateForm();
			DialogControls.AddRow(form, "Directory", new DockPanel { Children = { browse, Directory } });
			DialogControls.AddRow(form, "Solution", solution);
			DialogControls.AddRow(form, "Language", language);
			DialogControls.AddRow(form, "Visual Studio", version);
			options = new StackPanel {
				Children = {
					new TextBlock { Text = modules.Length == 1 ? $"1 file will be exported: {modules[0].Name}" : $"{modules.Length} files will be exported", Margin = new Thickness(0, 0, 0, 6) },
					form, createSolution, sdkStyle, unpackResources, createResX, decompileXaml, dontReferenceStdLib,
				},
			};
			exportButton.Click += (s, e) => _ = ExportAsync();
			closeButton.Click += (s, e) => CloseDialog(IsComplete);
			Closed += (s, e) => cancellation.Cancel();
			Content = new StackPanel {
				Margin = new Thickness(12),
				Spacing = 8,
				Children = {
					options, progressBar, log,
					new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Right, Children = { exportButton, closeButton } },
				},
			};
		}

		static string GetSolutionFilename(ModuleDef[] modules) {
			foreach (var module in modules.OrderBy(a => (a.Characteristics & Characteristics.Dll) == 0 ? 0 : 1)) {
				var name = module.IsManifestModule && module.Assembly is not null ? module.Assembly.Name.String : Path.GetFileNameWithoutExtension(module.Name.String);
				if (!string.IsNullOrWhiteSpace(name))
					return name + ".sln";
			}
			return "solution.sln";
		}

		internal async Task ExportAsync() {
			if (IsExporting || IsComplete)
				return;
			var dir = Directory.Text?.Trim();
			bool hasSolution = createSolution.IsChecked == true;
			if (string.IsNullOrEmpty(dir) || hasSolution && string.IsNullOrWhiteSpace(solution.Text)) {
				AppendLog(string.IsNullOrEmpty(dir) ? "Select a directory" : "The solution filename is missing");
				return;
			}
			IsExporting = true;
			log.Text = string.Empty;
			log.IsVisible = false;
			options.IsEnabled = exportButton.IsEnabled = false;
			progressBar.IsVisible = true;

			var decompiler = decompilers[language.SelectedIndex];
			var token = cancellation.Token;
			var projectOptions = new ProjectCreatorOptions(Path.GetFullPath(dir), token) {
				ProjectVersion = (ProjectVersion)version.SelectedItem!,
				GenerateSDKStyleProjects = sdkStyle.IsChecked == true,
				Logger = this,
				ProgressListener = this,
			};
			if (hasSolution)
				projectOptions.SolutionFilename = solution.Text!.Trim();
			var context = new DecompilationContext {
				CancellationToken = token,
				GetDisableAssemblyLoad = () => documentService.DisableAssemblyLoad(),
				AsyncMethodBodyDecompilation = false,
			};
			foreach (var module in modules.OrderBy(a => a.Location, StringComparer.InvariantCultureIgnoreCase)) {
				var moduleOptions = new ProjectModuleOptions(module, decompiler, context) {
					DontReferenceStdLib = dontReferenceStdLib.IsChecked == true,
					UnpackResources = unpackResources.IsChecked == true,
					CreateResX = createResX.IsChecked == true,
					DecompileXaml = decompileXaml.IsChecked == true,
				};
				if (bamlDecompiler is not null) {
					var bamlOptions = BamlDecompilerOptions.Create(decompiler);
					var outputOptions = xamlOutputOptionsProvider?.Default ?? new XamlOutputOptions();
					moduleOptions.DecompileBamlTypeName = (a, b, c) => bamlDecompiler.DecompileTypeName(a, b, c, bamlOptions);
					moduleOptions.DecompileBaml = (a, b, c, d) => bamlDecompiler.Decompile(a, b, c, bamlOptions, d, outputOptions);
				}
				projectOptions.ProjectModules.Add(moduleOptions);
			}

			try {
				await Task.Run(() => new MSBuildProjectCreator(projectOptions).Create(), token);
			}
			catch (OperationCanceledException) {
				return;
			}
			catch (Exception ex) {
				AppendLog($"An error occurred: {ex}");
			}
			// Show the queued messages
			await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
			IsExporting = false;
			IsComplete = true;
			progressBar.Value = progressBar.Maximum;
			AppendLog($"Exported to {dir}");
			closeButton.Content = "Close";
		}

		void AppendLog(string message) {
			log.IsVisible = true;
			log.Text = string.IsNullOrEmpty(log.Text) ? message : log.Text + Environment.NewLine + message;
		}

		// Called on other threads
		void IMSBuildProjectWriterLogger.Error(string message) => Dispatcher.UIThread.Post(() => AppendLog(message));
		void IMSBuildProgressListener.SetMaxProgress(int maxProgress) => Dispatcher.UIThread.Post(() => progressBar.Maximum = maxProgress);
		int lastProgress;
		void IMSBuildProgressListener.SetProgress(int progress) {
			// It's called by several threads for each file, only update the UI once until it's been shown
			int old = Interlocked.Exchange(ref lastProgress, Math.Max(progress, 1));
			if (old == 0)
				Dispatcher.UIThread.Post(() => progressBar.Value = Math.Max(progressBar.Value, Interlocked.Exchange(ref lastProgress, 0)), DispatcherPriority.Background);
		}
	}
}
