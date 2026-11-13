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
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using dnlib.DotNet;
using dnlib.DotNet.Resources;
using dnSpy.AsmEditor.Commands;
using dnSpy.AsmEditor.Properties;
using dnSpy.AsmEditor.Resources;
using dnSpy.Avalonia.AsmEditor;
using dnSpy.Avalonia.Dialogs;
using dnSpy.Avalonia.TreeNodes;
using dnSpy.Contracts.Documents.TreeView.Resources;
using dnSpy.Contracts.MVVM;

namespace dnSpy.Avalonia {
	// The AsmEditor resource commands: create, edit, delete and save resources and the elements of .resources
	// files, including images, serialized System.Drawing.Bitmap/Icon and System.Windows.Forms.ImageListStreamer
	// elements. WPF uses System.Drawing, WinForms and WIC for the images, Skia and ImageListStreamerSerializer
	// are used here.
	sealed partial class MainWindow {
		// The module whose resources are changed: the selected Resources folder or resource, or like WPF, a module
		// without resources (it has no Resources folder)
		ModuleDef? GetResourcesTarget() => treeView.SelectedItem switch {
			ResourcesFolderNode folderNode => folderNode.Module,
			ResourceNode resourceNode => resourceNode.Module,
			ModuleDocumentNode modNode when modNode.Module.Resources.Count == 0 => modNode.Module,
			_ => null,
		};

		// The .resources file that gets new elements: the selected .resources file or element
		ResourceNode? GetResourceSetTarget() => treeView.SelectedItem switch {
			ResourceNode resourceNode when resourceNode.IsResourceSet && resourceNode.Resource is EmbeddedResource => resourceNode,
			ResourceElementNode elementNode => elementNode.ResourceNode,
			_ => null,
		};

		// Applies a resource change and selects the resource or element
		void ApplyResourceChange(ModuleDef module, SettingsChange change, string? resourceName, string? elementName) {
			ApplyChange(module, change, null);
			if (resourceName is not null && FindResourceNode(module, resourceName, elementName) is TreeNode node)
				SelectNode(node);
		}

		TreeNode? FindResourceNode(ModuleDef module, string resourceName, string? elementName) {
			if (treeModel.FindNode(module) is not ModuleDocumentNode modNode)
				return null;
			var folder = modNode.GetChildren().OfType<ResourcesFolderNode>().FirstOrDefault();
			var resourceNode = folder?.GetChildren().OfType<ResourceNode>().FirstOrDefault(a => a.Resource.Name == resourceName);
			if (resourceNode is null || elementName is null)
				return resourceNode;
			return resourceNode.GetChildren().OfType<ResourceElementNode>().FirstOrDefault(a => a.ResourceElement.Name == elementName);
		}

		internal void CreateFileResources() {
			if (GetResourcesTarget() is not ModuleDef module)
				return;
			var filenames = DialogUtils.PickOpenFilenames(this, null);
			if (filenames.Length == 0)
				return;
			Resource[] resources;
			try {
				resources = filenames.Select(a => (Resource)new EmbeddedResource(Path.GetFileName(a), File.ReadAllBytes(a), ManifestResourceAttributes.Public)).ToArray();
			}
			catch (Exception ex) {
				DialogUtils.ShowMessage(this, string.Format(dnSpy_AsmEditor_Core_Resources.Error_ReadingFiles, ex.Message));
				return;
			}
			ApplyResourceChange(module, ResourceChanges.AddResources(module, resources), resources[0].Name, null);
		}

		internal void CreateResource(ResourceType resourceType) {
			if (GetResourcesTarget() is not ModuleDef module)
				return;
			var options = new ResourceOptions {
				ResourceType = resourceType,
				Attributes = ManifestResourceAttributes.Public,
			};
			string title;
			switch (resourceType) {
			case ResourceType.Embedded:
				options.Name = "my.resources";
				title = dnSpy_AsmEditor_Core_Resources.CreateMultiFileResourceCommand2;
				break;
			case ResourceType.AssemblyLinked:
				options.Name = "asmlinked";
				options.Assembly = module.CorLibTypes.AssemblyRef;
				title = dnSpy_AsmEditor_Core_Resources.CreateAssemblyLinkedResourceCommand2;
				break;
			default:
				options.Name = "filelinked";
				options.File = new FileDefUser("somefile", dnlib.DotNet.FileAttributes.ContainsNoMetadata, Array.Empty<byte>());
				title = dnSpy_AsmEditor_Core_Resources.CreateFileLinkedResourceCommand2;
				break;
			}
			var vm = new ResourceVM(options, module, host.DecompilerService);
			if (!ShowCreateDialog(new ResourceDlg(), vm, title))
				return;
			var opts = vm.CreateResourceOptions();
			Resource resource = resourceType switch {
				ResourceType.Embedded => ResourceChanges.CreateEmptyResourceSet(module, opts.Name, opts.Attributes),
				ResourceType.AssemblyLinked => new AssemblyLinkedResource(opts.Name, opts.Assembly, opts.Attributes),
				_ => new LinkedResource(opts.Name, opts.File, opts.Attributes),
			};
			foreach (var ca in opts.CustomAttributes)
				resource.CustomAttributes.Add(ca);
			ApplyResourceChange(module, ResourceChanges.AddResources(module, new[] { resource }), resource.Name, null);
		}

		void EditResource(ResourceNode resourceNode) {
			var vm = new ResourceVM(new ResourceOptions(resourceNode.Resource), resourceNode.Module, host.DecompilerService);
			if (!ShowSettingsDialog(new ResourceDlg(), vm))
				return;
			var options = vm.CreateResourceOptions();
			ApplyResourceChange(resourceNode.Module, ResourceChanges.Edit(resourceNode.Resource, options), options.Name, null);
		}

		void EditResourceElement(ResourceElementNode elementNode) {
			// Like WPF, images and image lists have their own dialogs
			switch (elementNode.Kind) {
			case ResourceElementKind.Image:
			case ResourceElementKind.SerializedImage:
				EditImageResourceElement(elementNode);
				return;
			case ResourceElementKind.ImageListStreamer:
				EditImageListResourceElement(elementNode);
				return;
			}

			var resourceNode = elementNode.ResourceNode;
			if (resourceNode.Resource is not EmbeddedResource resource)
				return;
			var vm = new ResourceElementVM(new ResourceElementOptions(elementNode.ResourceElement), resourceNode.Module) { CanChangeType = false };
			var dialog = new ResourceElementDlg();
			dialog.Title = dnSpy_AsmEditor_Core_Resources.EditResourceCommand2;
			if (!ShowSettingsDialog(dialog, vm))
				return;
			ReplaceResourceElement(elementNode, vm.CreateResourceElementOptions().Create());
		}

		void ReplaceResourceElement(ResourceElementNode elementNode, ResourceElement newElement) {
			var resourceNode = elementNode.ResourceNode;
			if (resourceNode.Resource is not EmbeddedResource resource)
				return;
			SettingsChange change;
			try {
				change = ResourceChanges.ReplaceElement(resourceNode.Module, resource, elementNode.ResourceElement.Name, newElement, out _);
			}
			catch (Exception ex) {
				DialogUtils.ShowMessage(this, string.Format(dnSpy_AsmEditor_Core_Resources.Error_InvalidResourceData, ex.Message));
				return;
			}
			ApplyResourceChange(resourceNode.Module, change, resource.Name, newElement.Name);
		}

		// An image file in a byte array/stream element or a serialized System.Drawing.Bitmap/Icon. The serialized
		// image is edited as an image file and serialized again with the same format.
		void EditImageResourceElement(ResourceElementNode elementNode) {
			var module = elementNode.ResourceNode.Module;
			var element = elementNode.ResourceElement;
			var vm = new ImageResourceElementVM(new ResourceElementOptions(ResourceDataUtils.GetAsRawImage(module, element)));
			if (!ShowSettingsDialog(new ImageResourceElementDlg { Title = dnSpy_AsmEditor_Core_Resources.EditResourceCommand2 }, vm))
				return;
			var newElement = vm.CreateResourceElementOptions().Create();
			try {
				// Throws if it's not an image
				ImageUtils.Decode((byte[])((BuiltInResourceData)newElement.ResourceData).Data);
				if (element.ResourceData is BinaryResourceData binData)
					newElement = SerializedImageUtilities.Serialize(newElement, binData.Format);
			}
			catch (Exception ex) {
				DialogUtils.ShowMessage(this, string.Format(dnSpy_AsmEditor_Core_Resources.Error_NewResourceDataMustBeImage, ex.Message));
				return;
			}
			ReplaceResourceElement(elementNode, newElement);
		}

		void EditImageListResourceElement(ResourceElementNode elementNode) {
			var module = elementNode.ResourceNode.Module;
			var element = elementNode.ResourceElement;
			var data = ImageListStreamerSerializer.TryRead(module, element);
			if (data is null) {
				DialogUtils.ShowMessage(this, "The resource isn't a valid image list");
				return;
			}
			var vm = new ImageListVM(new ImageListOptions(element.Name, data));
			if (!ShowSettingsDialog(new ImageListDlg { Title = dnSpy_AsmEditor_Core_Resources.EditResourceCommand2 }, vm))
				return;
			if (CreateImageListElement(module, vm.CreateImageListOptions()) is ResourceElement newElement)
				ReplaceResourceElement(elementNode, newElement);
		}

		// Serializes the image list or shows an error message and returns null
		ResourceElement? CreateImageListElement(ModuleDef module, ImageListOptions options) {
			if (options.Images.Count == 0) {
				DialogUtils.ShowMessage(this, dnSpy_AsmEditor_Core_Resources.Error_EmptyImageList);
				return null;
			}
			try {
				var element = ImageListStreamerSerializer.CreateResourceElement(options.Name, options.CreateData(), options.GetTransparentColor());
				// Make sure it can be read
				if (ImageListStreamerSerializer.TryRead(module, element) is null)
					throw new InvalidOperationException("The serialized image list can't be read");
				return element;
			}
			catch (Exception ex) {
				DialogUtils.ShowMessage(this, string.Format(dnSpy_AsmEditor_Core_Resources.Error_CouldNotSerializeImages, ex.Message));
				return null;
			}
		}

		// Adds serialized System.Drawing.Bitmaps and Icons (*.ico) created from image files to the .resources file
		internal void CreateImageResourceElements() {
			if (GetResourceSetTarget() is not ResourceNode resourceNode || resourceNode.Resource is not EmbeddedResource resource)
				return;
			var filenames = DialogUtils.PickOpenFilenames(this, PickFilenameConstants.ImagesFilter);
			if (filenames.Length == 0)
				return;
			CreateImageResourceElements(resourceNode, resource, filenames);
		}

		// Used by the create command and the smoke test
		internal void CreateImageResourceElements(ResourceNode resourceNode, EmbeddedResource resource, string[] filenames) {
			var elements = new List<ResourceElement>();
			string? error = null;
			foreach (var filename in filenames) {
				try {
					// Throws if it's not an image
					ImageUtils.Decode(File.ReadAllBytes(filename));
					elements.Add(SerializedImageUtilities.CreateSerializedImage(filename));
				}
				catch (Exception ex) {
					error ??= string.Format(dnSpy_AsmEditor_Core_Resources.Error_ReadingFiles, ex.Message);
				}
			}
			if (error is not null)
				DialogUtils.ShowMessage(this, error);
			if (elements.Count != 0)
				AddResourceElements(resourceNode, resource, elements.ToArray());
		}

		internal void CreateImageListResourceElement() {
			if (GetResourceSetTarget() is not ResourceNode resourceNode || resourceNode.Resource is not EmbeddedResource resource)
				return;
			var vm = new ImageListVM(new ImageListOptions { Name = "my.ImageStream" });
			if (!ShowCreateDialog(new ImageListDlg(), vm, dnSpy_AsmEditor_Core_Resources.CreateImageListStreamerResourceCommand2))
				return;
			if (CreateImageListElement(resourceNode.Module, vm.CreateImageListOptions()) is ResourceElement element)
				AddResourceElements(resourceNode, resource, new[] { element });
		}

		internal void CreateResourceElement() {
			if (GetResourceSetTarget() is not ResourceNode resourceNode || resourceNode.Resource is not EmbeddedResource resource)
				return;
			var vm = new ResourceElementVM(new ResourceElementOptions(new ResourceElement {
				Name = string.Empty,
				ResourceData = new BuiltInResourceData(ResourceTypeCode.String, string.Empty),
			}), resourceNode.Module);
			if (!ShowCreateDialog(new ResourceElementDlg(), vm, dnSpy_AsmEditor_Core_Resources.CreateResourceCommand2))
				return;
			AddResourceElements(resourceNode, resource, new[] { vm.CreateResourceElementOptions().Create() });
		}

		void CreateFileResourceElements(ResourceTypeCode typeCode) {
			if (GetResourceSetTarget() is not ResourceNode resourceNode || resourceNode.Resource is not EmbeddedResource resource)
				return;
			var filenames = DialogUtils.PickOpenFilenames(this, null);
			if (filenames.Length == 0)
				return;
			ResourceElement[] elements;
			try {
				elements = filenames.Select(a => new ResourceElement {
					Name = Path.GetFileName(a),
					ResourceData = new BuiltInResourceData(typeCode, File.ReadAllBytes(a)),
				}).ToArray();
			}
			catch (Exception ex) {
				DialogUtils.ShowMessage(this, string.Format(dnSpy_AsmEditor_Core_Resources.Error_ReadingFiles, ex.Message));
				return;
			}
			AddResourceElements(resourceNode, resource, elements);
		}

		// Used by the create commands and the smoke test
		internal void AddResourceElements(ResourceNode resourceNode, EmbeddedResource resource, ResourceElement[] elements) {
			SettingsChange change;
			try {
				change = ResourceChanges.AddElements(resourceNode.Module, resource, elements, out _);
			}
			catch (Exception ex) {
				DialogUtils.ShowMessage(this, string.Format(dnSpy_AsmEditor_Core_Resources.Error_InvalidResourceData, ex.Message));
				return;
			}
			ApplyResourceChange(resourceNode.Module, change, resource.Name, elements[0].Name);
		}

		bool CanDeleteResources() => GetDeleteResourceTargets() is not null;

		// The selected resources, or the selected elements of one .resources file
		(ModuleDef module, Resource[]? resources, ResourceNode? resourceNode, string[]? elementNames)? GetDeleteResourceTargets() {
			var nodes = treeView.SelectedItems.OfType<TreeNode>().ToArray();
			if (nodes.Length == 0)
				return null;
			if (nodes.All(a => a is ResourceNode)) {
				var resourceNodes = nodes.Cast<ResourceNode>().ToArray();
				var module = resourceNodes[0].Module;
				if (resourceNodes.All(a => a.Module == module))
					return (module, resourceNodes.Select(a => a.Resource).ToArray(), null, null);
			}
			if (nodes.All(a => a is ResourceElementNode)) {
				var elementNodes = nodes.Cast<ResourceElementNode>().ToArray();
				var resourceNode = elementNodes[0].ResourceNode;
				if (elementNodes.All(a => a.ResourceNode == resourceNode) && resourceNode.Resource is EmbeddedResource)
					return (resourceNode.Module, null, resourceNode, elementNodes.Select(a => a.ResourceElement.Name).ToArray());
			}
			return null;
		}

		internal void DeleteResources() {
			if (GetDeleteResourceTargets() is not var (module, resources, resourceNode, elementNames))
				return;
			var parent = (treeView.SelectedItem as TreeNode)?.Parent;
			if (resources is not null)
				ApplyChange(module, ResourceChanges.DeleteResources(module, resources), null);
			else if (resourceNode?.Resource is EmbeddedResource resource && elementNames is not null)
				ApplyResourceChange(module, ResourceChanges.DeleteElements(module, resource, elementNames, out _), resource.Name, null);
			if (resources is not null && parent is not null && IsInTree(parent))
				SelectNode(parent);
		}

		// Adds the resource commands to a menu, they're only visible if they can be used
		void AddResourceMenuItems(ItemCollection items, List<Action> updaters) {
			void Add(string header, Action action, Func<bool> canExecute) {
				var menuItem = new MenuItem { Header = header };
				menuItem.Click += (s, e) => action();
				items.Add(menuItem);
				updaters.Add(() => menuItem.IsVisible = menuItem.IsEnabled = canExecute());
			}
			Add(dnSpy_AsmEditor_Core_Resources.CreateFileResourceCommand, CreateFileResources, () => GetResourcesTarget() is not null);
			Add(dnSpy_AsmEditor_Core_Resources.CreateMultiFileResourceCommand, () => CreateResource(ResourceType.Embedded), () => GetResourcesTarget() is not null);
			Add(dnSpy_AsmEditor_Core_Resources.CreateAssemblyLinkedResourceCommand, () => CreateResource(ResourceType.AssemblyLinked), () => GetResourcesTarget() is not null);
			Add(dnSpy_AsmEditor_Core_Resources.CreateFileLinkedResourceCommand, () => CreateResource(ResourceType.Linked), () => GetResourcesTarget() is not null);
			Add(dnSpy_AsmEditor_Core_Resources.CreateResourceCommand, CreateResourceElement, () => GetResourceSetTarget() is not null);
			Add(dnSpy_AsmEditor_Core_Resources.CreateByteArrayResourceCommand, () => CreateFileResourceElements(ResourceTypeCode.ByteArray), () => GetResourceSetTarget() is not null);
			Add(dnSpy_AsmEditor_Core_Resources.CreateStreamResourceCommand, () => CreateFileResourceElements(ResourceTypeCode.Stream), () => GetResourceSetTarget() is not null);
			Add(dnSpy_AsmEditor_Core_Resources.CreateBitMapIconResourceCommand2 + "...", CreateImageResourceElements, () => GetResourceSetTarget() is not null);
			Add(dnSpy_AsmEditor_Core_Resources.CreateImageListStreamerResourceCommand2 + "...", CreateImageListResourceElement, () => GetResourceSetTarget() is not null);
		}

		// Save Resources

		// The resources that the save resources commands save: the selected resources and resource elements or the
		// selected Resources folder's resources. The code viewer uses the resource that it shows.
		internal List<ResourceFileData> GetSaveResourceFiles(bool fromCodeViewer, ResourceSaveDataKind kind) {
			var nodes = fromCodeViewer ?
				(CurrentNode is TreeNode current ? new[] { current } : Array.Empty<TreeNode>()) :
				treeView.SelectedItems.OfType<TreeNode>().ToArray();
			if (nodes.Length == 1 && nodes[0] is ResourcesFolderNode folderNode)
				nodes = folderNode.GetChildren().ToArray();
			var files = new List<ResourceFileData>();
			foreach (var node in nodes) {
				switch (node) {
				case ResourceNode resourceNode:
					files.AddRange(ResourceDataUtils.GetFiles(resourceNode.Module, resourceNode.Resource, resourceNode.GetResourceElementSet(), kind));
					break;
				case ResourceElementNode elementNode:
					files.Add(ResourceDataUtils.GetFile(elementNode.ResourceNode.Module, elementNode.ResourceElement, kind));
					break;
				}
			}
			return files;
		}

		static bool HasSubDirs(List<ResourceFileData> files) => files.Count > 1 && files.Any(a => a.Name.Contains('/') || a.Name.Contains('\\'));

		// Avalonia uses '_' for access keys
		static string EscapeMenuHeader(string s) => s.Replace("_", "__");

		// Save, Save (sub dirs), Raw Save, Raw Save (sub dirs). They're only visible if there's something to save.
		Action AddSaveResourceMenuItems(ItemCollection items, bool fromCodeViewer) {
			var updaters = new List<Action>();
			void Add(ResourceSaveDataKind kind, bool useSubDirs) {
				var menuItem = new MenuItem();
				menuItem.Click += (s, e) => _ = SaveResourcesAsync(GetSaveResourceFiles(fromCodeViewer, kind), useSubDirs);
				items.Add(menuItem);
				updaters.Add(() => {
					var files = GetSaveResourceFiles(fromCodeViewer, kind);
					menuItem.IsVisible = menuItem.IsEnabled = files.Count > 0 && (!useSubDirs || HasSubDirs(files));
					if (!menuItem.IsVisible)
						return;
					bool raw = kind == ResourceSaveDataKind.Serialized;
					if (useSubDirs)
						menuItem.Header = string.Format(raw ? dnSpy_AsmEditor_Core_Resources.RawSaveResourcesSubDirectoriesCommand : dnSpy_AsmEditor_Core_Resources.SaveResourcesSubDirectoriesCommand, files.Count) + "...";
					else if (files.Count == 1)
						menuItem.Header = string.Format(raw ? dnSpy_AsmEditor_Core_Resources.RawSaveResourceCommand : dnSpy_AsmEditor_Core_Resources.SaveResourceCommand, EscapeMenuHeader(files[0].Name)) + "...";
					else
						menuItem.Header = string.Format(raw ? dnSpy_AsmEditor_Core_Resources.RawSaveResourcesCommand : dnSpy_AsmEditor_Core_Resources.SaveResourcesCommand, files.Count) + "...";
				});
			}
			Add(ResourceSaveDataKind.Deserialized, useSubDirs: false);
			Add(ResourceSaveDataKind.Deserialized, useSubDirs: true);
			Add(ResourceSaveDataKind.Serialized, useSubDirs: false);
			Add(ResourceSaveDataKind.Serialized, useSubDirs: true);
			return () => {
				foreach (var updater in updaters)
					updater();
			};
		}

		// Asks for a filename (one resource) or a folder and saves the resources
		async Task SaveResourcesAsync(List<ResourceFileData> files, bool useSubDirs) {
			if (files.Count == 0)
				return;
			if (files.Count == 1) {
				var name = ResourceDataUtils.FixFileNamePart(ResourceDataUtils.GetFileName(files[0].Name));
				var ext = Path.GetExtension(name);
				var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions {
					Title = "Save Resource",
					SuggestedFileName = name,
					DefaultExtension = string.IsNullOrEmpty(ext) ? null : ext.Substring(1),
					ShowOverwritePrompt = true,
				});
				if (file?.TryGetLocalPath() is not string filename)
					return;
				await WriteResourceFilesAsync(new[] { (files[0], filename) });
			}
			else {
				var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions {
					Title = "Save Resources",
					AllowMultiple = false,
				});
				if (folders.FirstOrDefault()?.TryGetLocalPath() is not string dir)
					return;
				await SaveResourcesToDirectoryAsync(files, dir, useSubDirs);
			}
		}

		// Used by the save command and the smoke test
		internal Task<bool> SaveResourcesToDirectoryAsync(List<ResourceFileData> files, string dir, bool useSubDirs) =>
			WriteResourceFilesAsync(files.Select(a => (a, Path.Combine(dir, ResourceDataUtils.GetCleanedPath(a.Name, useSubDirs)))).ToArray());

		async Task<bool> WriteResourceFilesAsync((ResourceFileData data, string filename)[] files) {
			try {
				await Task.Run(() => {
					foreach (var (data, filename) in files) {
						var dir = Path.GetDirectoryName(filename);
						if (!string.IsNullOrEmpty(dir))
							Directory.CreateDirectory(dir);
						File.WriteAllBytes(filename, data.GetData());
					}
				});
				return true;
			}
			catch (Exception ex) {
				await MessageBox.ShowAsync(this, $"An error occurred:\n\n{ex.Message}", files.Length == 1 ? "Save Resource" : "Save Resources");
				return false;
			}
		}
	}
}
