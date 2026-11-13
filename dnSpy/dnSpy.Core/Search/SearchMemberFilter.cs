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

using System.Linq;
using dnlib.DotNet;
using dnSpy.Contracts.Search;

namespace dnSpy.Search {
	readonly struct SearchFilterResult {
		// The object and its children aren't searched
		public bool Hide { get; }
		// The object itself is checked
		public bool IsMatch { get; }

		public SearchFilterResult(bool hide, bool isMatch) {
			Hide = hide;
			IsMatch = isMatch;
		}
	}

	/// <summary>
	/// Decides what's searched. Same as the WPF FlagsDocumentTreeNodeFilter but it doesn't depend on tree nodes.
	/// </summary>
	sealed class SearchMemberFilter {
		readonly VisibleMembersFlags flags;

		public SearchMemberFilter(VisibleMembersFlags flags) => this.flags = flags;

		static SearchFilterResult Hide(bool isMatch) => new SearchFilterResult(true, isMatch);
		static SearchFilterResult Show(bool isMatch) => new SearchFilterResult(false, isMatch);

		SearchFilterResult Filter(VisibleMembersFlags thisFlag, VisibleMembersFlags visibleFlags) {
			bool isMatch = (flags & thisFlag) != 0;
			if ((flags & visibleFlags) == 0)
				return Hide(isMatch);
			return Show(isMatch);
		}

		SearchFilterResult FilterLeaf(VisibleMembersFlags thisFlag) {
			bool isMatch = (flags & thisFlag) != 0;
			return isMatch ? Show(isMatch) : Hide(isMatch);
		}

		const VisibleMembersFlags ModuleChildrenFlags =
				VisibleMembersFlags.Namespace | VisibleMembersFlags.AnyTypeDef |
				VisibleMembersFlags.FieldDef | VisibleMembersFlags.MethodDef |
				VisibleMembersFlags.InstanceConstructor | VisibleMembersFlags.PropertyDef |
				VisibleMembersFlags.EventDef | VisibleMembersFlags.AssemblyRef |
				VisibleMembersFlags.BaseTypes | VisibleMembersFlags.DerivedTypes |
				VisibleMembersFlags.ModuleRef | VisibleMembersFlags.ResourceList |
				VisibleMembersFlags.MethodBody | VisibleMembersFlags.ParamDefs |
				VisibleMembersFlags.ParamDef | VisibleMembersFlags.Locals |
				VisibleMembersFlags.Local | VisibleMembersFlags.Resource |
				VisibleMembersFlags.ResourceElement | VisibleMembersFlags.Other |
				VisibleMembersFlags.Attributes;

		public SearchFilterResult GetResult(AssemblyDef asm) =>
			Filter(VisibleMembersFlags.AssemblyDef, VisibleMembersFlags.AssemblyDef | VisibleMembersFlags.ModuleDef | ModuleChildrenFlags);

		public SearchFilterResult GetResult(ModuleDef mod) =>
			Filter(VisibleMembersFlags.ModuleDef, VisibleMembersFlags.ModuleDef | ModuleChildrenFlags);

		// A non-.NET file
		public SearchFilterResult GetResultNonNetFile() =>
			Filter(VisibleMembersFlags.NonNetFile, VisibleMembersFlags.NonNetFile | VisibleMembersFlags.Other | VisibleMembersFlags.Attributes);

		public SearchFilterResult GetResultReferences() =>
			new SearchFilterResult((flags & (VisibleMembersFlags.AssemblyRef | VisibleMembersFlags.ModuleRef)) == 0, false);

		public SearchFilterResult GetResult(AssemblyRef asmRef) => FilterLeaf(VisibleMembersFlags.AssemblyRef);
		public SearchFilterResult GetResult(ModuleRef modRef) => FilterLeaf(VisibleMembersFlags.ModuleRef);

		public SearchFilterResult GetResultResources() =>
			Filter(VisibleMembersFlags.ResourceList, VisibleMembersFlags.ResourceList | VisibleMembersFlags.Resource | VisibleMembersFlags.ResourceElement | VisibleMembersFlags.Attributes);

		public SearchFilterResult GetResult(Resource resource) =>
			Filter(VisibleMembersFlags.Resource, VisibleMembersFlags.Resource | VisibleMembersFlags.ResourceElement | VisibleMembersFlags.Attributes);

		public SearchFilterResult GetResultResourceElement() => FilterLeaf(VisibleMembersFlags.ResourceElement);

		public SearchFilterResult GetResultNamespace(string ns) =>
			Filter(VisibleMembersFlags.Namespace,
					VisibleMembersFlags.Namespace | VisibleMembersFlags.AnyTypeDef |
					VisibleMembersFlags.FieldDef | VisibleMembersFlags.MethodDef |
					VisibleMembersFlags.InstanceConstructor | VisibleMembersFlags.PropertyDef |
					VisibleMembersFlags.EventDef | VisibleMembersFlags.BaseTypes |
					VisibleMembersFlags.DerivedTypes | VisibleMembersFlags.MethodBody |
					VisibleMembersFlags.ParamDefs | VisibleMembersFlags.ParamDef |
					VisibleMembersFlags.Locals | VisibleMembersFlags.Local |
					VisibleMembersFlags.Attributes);

		public SearchFilterResult GetResult(TypeDef type) {
			var childrenFlags = VisibleMembersFlags.AnyTypeDef | VisibleMembersFlags.FieldDef |
					VisibleMembersFlags.MethodDef | VisibleMembersFlags.InstanceConstructor |
					VisibleMembersFlags.PropertyDef | VisibleMembersFlags.EventDef |
					VisibleMembersFlags.BaseTypes | VisibleMembersFlags.DerivedTypes |
					VisibleMembersFlags.MethodBody | VisibleMembersFlags.ParamDefs |
					VisibleMembersFlags.ParamDef | VisibleMembersFlags.Locals |
					VisibleMembersFlags.Local | VisibleMembersFlags.Attributes;
			if ((flags & childrenFlags) == 0)
				return Hide(false);
			if ((flags & VisibleMembersFlags.GenericTypeDef) != 0 && type.GenericParameters.Count > 0)
				return Show(true);
			else if ((flags & VisibleMembersFlags.NonGenericTypeDef) != 0 && type.GenericParameters.Count == 0)
				return Show(true);
			else if ((flags & VisibleMembersFlags.EnumTypeDef) != 0 && type.IsEnum)
				return Show(true);
			else if ((flags & VisibleMembersFlags.InterfaceTypeDef) != 0 && type.IsInterface)
				return Show(true);
			else if ((flags & VisibleMembersFlags.ClassTypeDef) != 0 && !type.IsValueType && !type.IsInterface)
				return Show(true);
			else if ((flags & VisibleMembersFlags.StructTypeDef) != 0 && type.IsValueType && !type.IsEnum)
				return Show(true);
			else if ((flags & VisibleMembersFlags.DelegateTypeDef) != 0 && IsDelegate(type))
				return Show(true);
			else if ((flags & VisibleMembersFlags.TypeDef) != 0)
				return Show(true);

			var defaultValue = Show(false);
			if (type.HasNestedTypes)
				return defaultValue;
			if ((flags & VisibleMembersFlags.FieldDef) != 0 && type.HasFields)
				return defaultValue;
			if ((flags & VisibleMembersFlags.MethodDef) != 0 && type.HasMethods)
				return defaultValue;
			if ((flags & VisibleMembersFlags.InstanceConstructor) != 0 && type.Methods.Any(m => m.IsInstanceConstructor))
				return defaultValue;
			if ((flags & VisibleMembersFlags.PropertyDef) != 0 && type.HasProperties)
				return defaultValue;
			if ((flags & VisibleMembersFlags.EventDef) != 0 && type.HasEvents)
				return defaultValue;
			if ((flags & VisibleMembersFlags.BaseTypes) != 0 || (flags & VisibleMembersFlags.DerivedTypes) != 0)
				return defaultValue;
			if ((flags & VisibleMembersFlags.MethodBody) != 0 && type.Methods.Any(m => m.Body is not null))
				return defaultValue;
			if ((flags & (VisibleMembersFlags.ParamDefs | VisibleMembersFlags.ParamDef)) != 0 && type.Methods.Any(m => m.HasParamDefs))
				return defaultValue;
			if ((flags & (VisibleMembersFlags.Locals | VisibleMembersFlags.Local)) != 0 && type.Methods.Any(m => m.Body is not null && m.Body.HasVariables))
				return defaultValue;

			return Hide(false);
		}

		static bool IsDelegate(TypeDef type) => type.BaseType is not null && type.BaseType.FullName == "System.MulticastDelegate" && type.BaseType.DefinitionAssembly.IsCorLib();

		public SearchFilterResult GetResult(MethodDef method) {
			var childrenFlags = VisibleMembersFlags.MethodBody | VisibleMembersFlags.ParamDefs |
								VisibleMembersFlags.ParamDef | VisibleMembersFlags.Locals |
								VisibleMembersFlags.Local | VisibleMembersFlags.Attributes;
			bool isMatch = (flags & VisibleMembersFlags.MethodDef) != 0 ||
							(method.IsInstanceConstructor && (flags & VisibleMembersFlags.InstanceConstructor) != 0);
			if (isMatch)
				return Show(isMatch);
			if ((flags & childrenFlags) == 0)
				return Hide(isMatch);
			return Show(isMatch);
		}

		public SearchFilterResult GetResult(FieldDef field) =>
			Filter(VisibleMembersFlags.FieldDef, VisibleMembersFlags.FieldDef | VisibleMembersFlags.Attributes);

		public SearchFilterResult GetResult(PropertyDef prop) =>
			Filter(VisibleMembersFlags.PropertyDef,
					VisibleMembersFlags.PropertyDef | VisibleMembersFlags.MethodDef |
					VisibleMembersFlags.MethodBody | VisibleMembersFlags.ParamDefs |
					VisibleMembersFlags.ParamDef | VisibleMembersFlags.Locals |
					VisibleMembersFlags.Local | VisibleMembersFlags.Attributes);

		public SearchFilterResult GetResult(EventDef evt) =>
			Filter(VisibleMembersFlags.EventDef,
					VisibleMembersFlags.EventDef | VisibleMembersFlags.MethodDef |
					VisibleMembersFlags.MethodBody | VisibleMembersFlags.ParamDefs |
					VisibleMembersFlags.ParamDef | VisibleMembersFlags.Locals |
					VisibleMembersFlags.Local | VisibleMembersFlags.Attributes);

		public SearchFilterResult GetResultParamDefs(MethodDef method) =>
			Filter(VisibleMembersFlags.ParamDefs, VisibleMembersFlags.ParamDefs | VisibleMembersFlags.ParamDef | VisibleMembersFlags.Attributes);

		public SearchFilterResult GetResult(MethodDef method, ParamDef param) =>
			Filter(VisibleMembersFlags.ParamDef, VisibleMembersFlags.ParamDef | VisibleMembersFlags.Attributes);

		public SearchFilterResult GetResultLocals(MethodDef method) =>
			Filter(VisibleMembersFlags.Locals, VisibleMembersFlags.Locals | VisibleMembersFlags.Local);

		public SearchFilterResult GetResultLocal() => FilterLeaf(VisibleMembersFlags.Local);
		public SearchFilterResult GetResultBody(MethodDef method) => FilterLeaf(VisibleMembersFlags.MethodBody);
		public SearchFilterResult GetResultAttributes(IHasCustomAttribute hca) => FilterLeaf(VisibleMembersFlags.Attributes);
	}
}
