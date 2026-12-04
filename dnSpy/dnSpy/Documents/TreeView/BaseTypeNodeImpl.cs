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
using dnlib.DotNet;
using dnSpy.Contracts.Decompiler;
using dnSpy.Contracts.Documents.TreeView;
using dnSpy.Contracts.Images;
using dnSpy.Contracts.Text;
using dnSpy.Contracts.TreeView;

namespace dnSpy.Documents.TreeView {
	sealed class BaseTypeNodeImpl : BaseTypeNode {
		public override Guid Guid => new Guid(DocumentTreeViewConstants.BASETYPE_NODE_GUID);
		public override NodePathName NodePathName => new NodePathName(Guid, TypeDefOrRef.FullName);
		public override ITreeNodeGroup? TreeNodeGroup { get; }

		protected override ImageReference GetIcon(IDotNetImageService dnImgMgr) {
			var td = TryGetTypeDef();
			if (td is not null)
				return dnImgMgr.GetImageReference(td);
			return isBaseType ? DsImages.ClassPublic : DsImages.InterfacePublic;
		}

		ITypeDefOrRef? TryGetTypeDefOrRef() => (ITypeDefOrRef?)weakRefTypeDefOrRef.Target;
		public override ITypeDefOrRef TypeDefOrRef => TryGetTypeDefOrRef() ?? new TypeRefUser(new ModuleDefUser("???"), "???");

		TypeDef? TryGetTypeDef() {
			var td = (TypeDef?)weakRefResolvedTypeDef.Target;
			if (td is not null)
				return td;
			td = TryGetTypeDefOrRef().ResolveTypeDef();
			if (td is not null)
				weakRefResolvedTypeDef = new WeakReference(td);
			return td;
		}

		readonly bool isBaseType;
		WeakReference weakRefResolvedTypeDef;
		readonly WeakReference weakRefTypeDefOrRef;

		public BaseTypeNodeImpl(ITreeNodeGroup treeNodeGroup, ITypeDefOrRef typeDefOrRef, bool isBaseType) {
			TreeNodeGroup = treeNodeGroup;
			this.isBaseType = isBaseType;
			// Keep weak refs to them so we won't prevent removed modules from being GC'd.
			weakRefTypeDefOrRef = new WeakReference(typeDefOrRef);
			weakRefResolvedTypeDef = new WeakReference(null);
		}

		public override void Initialize() => TreeNode.LazyLoading = true;

		protected override void WriteCore(ITextColorWriter output, IDecompiler decompiler, DocumentNodeWriteOptions options) {
			var tdr = TryGetTypeDefOrRef();
			if ((options & DocumentNodeWriteOptions.ToolTip) != 0) {
				if (tdr is null)
					output.Write(BoxedTextColor.Error, "???");
				else
					WriteMemberRef(output, decompiler, tdr);
				output.WriteLine();
				WriteFilename(output);
			}
			else {
				if (tdr is null)
					output.Write(BoxedTextColor.Error, "???");
				else
					new NodeFormatter().Write(output, decompiler, tdr, GetShowToken(options));
			}
		}

		public override IEnumerable<TreeNodeData> CreateChildren() {
			var td = TryGetTypeDef();
			if (td is null)
				yield break;

			var visitedTypeDefs = new HashSet<TypeDef> { td };
			var visitedTypeRefs = new HashSet<ITypeDefOrRef>();
			if (TryGetTypeDefOrRef() is ITypeDefOrRef selfRef)
				visitedTypeRefs.Add(selfRef);
			for (var parent = TreeNode?.Parent; parent is not null; parent = parent.Parent) {
				if (parent.Data is BaseTypeNodeImpl baseTypeNode) {
					if (baseTypeNode.TryGetTypeDef() is TypeDef parentTd)
						visitedTypeDefs.Add(parentTd);
					if (baseTypeNode.TryGetTypeDefOrRef() is ITypeDefOrRef parentRef)
						visitedTypeRefs.Add(parentRef);
				}
				else if (parent.Data is BaseTypeNode btn) {
					if (btn.TypeDefOrRef.ResolveTypeDef() is TypeDef btnTd)
						visitedTypeDefs.Add(btnTd);
					visitedTypeRefs.Add(btn.TypeDefOrRef);
				}
				else if (parent.Data is BaseTypeFolderNodeImpl folderNode) {
					visitedTypeDefs.Add(folderNode.TypeDef);
					visitedTypeRefs.Add(folderNode.TypeDef);
					break;
				}
				else
					break;
			}

			if (td.BaseType is not null && !IsVisited(td.BaseType, visitedTypeDefs, visitedTypeRefs))
				yield return new BaseTypeNodeImpl(Context.DocumentTreeView.DocumentTreeNodeGroups.GetGroup(DocumentTreeNodeGroupType.BaseTypeTreeNodeGroupBaseType), td.BaseType, true);
			foreach (var iface in td.Interfaces) {
				var ifaceType = iface?.Interface;
				if (ifaceType is not null && !IsVisited(ifaceType, visitedTypeDefs, visitedTypeRefs))
					yield return new BaseTypeNodeImpl(Context.DocumentTreeView.DocumentTreeNodeGroups.GetGroup(DocumentTreeNodeGroupType.InterfaceBaseTypeTreeNodeGroupBaseType), ifaceType, false);
			}
		}

		static bool IsVisited(ITypeDefOrRef typeRef, HashSet<TypeDef> visitedTypeDefs, HashSet<ITypeDefOrRef> visitedTypeRefs) {
			if (!visitedTypeRefs.Add(typeRef))
				return true;
			var resolved = typeRef.ResolveTypeDef();
			return resolved is not null && visitedTypeDefs.Contains(resolved);
		}

		public override FilterType GetFilterType(IDocumentTreeNodeFilter filter) => filter.GetResult(this).FilterType;
	}
}
