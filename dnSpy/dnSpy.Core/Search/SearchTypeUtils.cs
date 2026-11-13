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

using dnSpy.Contracts.Search;

namespace dnSpy.Search {
	static class SearchTypeUtils {
		// Same flags as the WPF search window's search types
		public static VisibleMembersFlags GetFlags(SearchType searchType) {
			switch (searchType) {
			case SearchType.AssemblyDef:		return VisibleMembersFlags.AssemblyDef;
			case SearchType.ModuleDef:			return VisibleMembersFlags.ModuleDef;
			case SearchType.Namespace:			return VisibleMembersFlags.Namespace;
			case SearchType.TypeDef:			return VisibleMembersFlags.TypeDef;
			case SearchType.FieldDef:			return VisibleMembersFlags.FieldDef;
			case SearchType.MethodDef:			return VisibleMembersFlags.MethodDef;
			case SearchType.PropertyDef:		return VisibleMembersFlags.PropertyDef;
			case SearchType.EventDef:			return VisibleMembersFlags.EventDef;
			case SearchType.ParamDef:			return VisibleMembersFlags.ParamDef;
			case SearchType.Local:				return VisibleMembersFlags.Local;
			case SearchType.ParamLocal:			return VisibleMembersFlags.ParamDef | VisibleMembersFlags.Local;
			case SearchType.AssemblyRef:		return VisibleMembersFlags.AssemblyRef;
			case SearchType.ModuleRef:			return VisibleMembersFlags.ModuleRef;
			case SearchType.Resource:			return VisibleMembersFlags.Resource | VisibleMembersFlags.ResourceElement;
			case SearchType.GenericTypeDef:		return VisibleMembersFlags.GenericTypeDef;
			case SearchType.NonGenericTypeDef:	return VisibleMembersFlags.NonGenericTypeDef;
			case SearchType.EnumTypeDef:		return VisibleMembersFlags.EnumTypeDef;
			case SearchType.InterfaceTypeDef:	return VisibleMembersFlags.InterfaceTypeDef;
			case SearchType.ClassTypeDef:		return VisibleMembersFlags.ClassTypeDef;
			case SearchType.StructTypeDef:		return VisibleMembersFlags.StructTypeDef;
			case SearchType.DelegateTypeDef:	return VisibleMembersFlags.DelegateTypeDef;
			case SearchType.Member:				return VisibleMembersFlags.MethodDef | VisibleMembersFlags.FieldDef | VisibleMembersFlags.PropertyDef | VisibleMembersFlags.EventDef;
			case SearchType.Literal:			return VisibleMembersFlags.MethodBody | VisibleMembersFlags.FieldDef | VisibleMembersFlags.ParamDef | VisibleMembersFlags.PropertyDef | VisibleMembersFlags.Resource | VisibleMembersFlags.ResourceElement | VisibleMembersFlags.Attributes;
			case SearchType.Any:
			default:							return VisibleMembersFlags.TreeViewAll | VisibleMembersFlags.ParamDef | VisibleMembersFlags.Local;
			}
		}

		public static ISearchComparer CreateSearchComparer(SearchType searchType, string searchText, bool caseSensitive, bool matchWholeWords, bool matchAnySearchTerm) {
			if (searchType == SearchType.Literal)
				return SearchComparerFactory.CreateLiteral(searchText, caseSensitive, matchWholeWords, matchAnySearchTerm);
			return SearchComparerFactory.Create(searchText, caseSensitive, matchWholeWords, matchAnySearchTerm);
		}
	}
}
