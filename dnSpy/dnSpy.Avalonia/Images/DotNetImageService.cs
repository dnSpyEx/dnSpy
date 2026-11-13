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

using dnlib.DotNet;
using dnlib.PE;
using dnSpy.Contracts.Images;
using dnSpy.Images;

namespace dnSpy.Avalonia.Images {
	// The image names are DsImageStrings names, see ImageCache. The images are in this assembly.
	sealed class DotNetImageService : IDotNetImageService {
		public static readonly DotNetImageService Instance = new DotNetImageService();
		static ImageReference Create(string name) => new ImageReference(typeof(DotNetImageService).Assembly, name);

		public ImageReference GetImageReference(IPEImage peImage) => Create(DotNetImageNames.GetName(peImage.ImageNTHeaders.FileHeader.Characteristics));
		public ImageReference GetNamespaceImageReference() => Create(DsImageStrings.Namespace);
		public ImageReference GetImageReference(ModuleDef module) => Create(DotNetImageNames.GetName(module));
		public ImageReference GetImageReference(TypeDef type) => Create(DotNetImageNames.GetName(type));
		public ImageReference GetImageReference(FieldDef field) => Create(DotNetImageNames.GetName(field));
		public ImageReference GetImageReference(MethodDef method) => Create(DotNetImageNames.GetName(method));
		public ImageReference GetImageReference(EventDef @event) => Create(DotNetImageNames.GetName(@event));
		public ImageReference GetImageReference(PropertyDef property) => Create(DotNetImageNames.GetName(property));
		public ImageReference GetImageReferenceModuleRef() => Create(DsImageStrings.Reference);
		public ImageReference GetImageReference(AssemblyDef assembly) => Create(DotNetImageNames.GetName(assembly));
		public ImageReference GetImageReferenceAssemblyRef() => Create(DsImageStrings.Reference);
		public ImageReference GetImageReferenceGenericParameter() => Create(DsImageStrings.Type);
		public ImageReference GetImageReferenceLocal() => Create(DsImageStrings.LocalVariable);
		public ImageReference GetImageReferenceParameter() => Create(DsImageStrings.LocalVariable);
		public ImageReference GetImageReferenceType() => Create(DsImageStrings.ClassPublic);
		public ImageReference GetImageReferenceMethod() => Create(DsImageStrings.MethodPublic);
		public ImageReference GetImageReferenceField() => Create(DsImageStrings.FieldPublic);
	}
}
