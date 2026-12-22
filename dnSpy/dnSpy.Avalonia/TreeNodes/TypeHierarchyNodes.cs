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
using System.Linq;
using dnlib.DotNet;
using dnSpy.Avalonia.Controls;
using dnSpy.Contracts.Decompiler;
using dnSpy.Contracts.Documents.TreeView;
using dnSpy.Contracts.Images;
using dnSpy.Contracts.Text;
using dnSpy.Images;

namespace dnSpy.Avalonia.TreeNodes {
	// The Base Types and Derived Types nodes below a type
	sealed class TypeHierarchyFolderNode : TreeNode {
		readonly TypeDef type;
		readonly bool isDerived;

		public TypeHierarchyFolderNode(TreeNodeContext context, TypeDef type, bool isDerived) : base(context) {
			this.type = type;
			this.isDerived = isDerived;
		}

		public override object? Reference => null;
		protected override object? ReuseKey => (type, isDerived);
		protected override string ImageName => DsImageStrings.FolderClosed;
		protected override string? ExpandedImageName => DsImageStrings.FolderOpened;
		protected override bool HasChildren => true;
		protected override IEnumerable<TreeNode> CreateChildren() => TypeHierarchyNode.Create(Context, type, isDerived);
		protected override void WriteText(ColoredText output, IDecompiler decompiler) => output.Write(BoxedTextColor.Text, isDerived ? "Derived Types" : "Base Types");

		public override void Decompile(in DecompileContext ctx) {
			foreach (var item in TypeHierarchyNode.GetTypes(Context, type, isDerived))
				ctx.Decompiler.WriteCommentLine(ctx.Output, item.FullName);
		}
	}

	// A base type or a derived type
	sealed class TypeHierarchyNode : TreeNode {
		readonly ITypeDefOrRef type;
		readonly TypeDef? typeDef;
		readonly bool isDerived;

		TypeHierarchyNode(TreeNodeContext context, ITypeDefOrRef type, bool isDerived) : base(context) {
			this.type = type;
			typeDef = type.ScopeType.ResolveTypeDef();
			this.isDerived = isDerived;
		}

		public static IEnumerable<TreeNode> Create(TreeNodeContext context, TypeDef type, bool isDerived) =>
			GetTypes(context, type, isDerived).Select(a => new TypeHierarchyNode(context, a, isDerived));

		// The direct base types and interfaces, or the types in all loaded modules that derive from or implement it
		public static IEnumerable<ITypeDefOrRef> GetTypes(TreeNodeContext context, TypeDef type, bool isDerived) {
			if (!isDerived)
				return (type.BaseType is ITypeDefOrRef baseType ? new[] { baseType } : Array.Empty<ITypeDefOrRef>()).Concat(type.Interfaces.Select(a => a.Interface));
			if (!CanHaveDerivedTypes(type))
				return Array.Empty<ITypeDefOrRef>();
			var comparer = new SigComparer();
			bool IsType(ITypeDefOrRef? other) => other?.ScopeType is ITypeDefOrRef scopeType && scopeType.Name == type.Name && comparer.Equals(type, scopeType);
			return context.DocumentService.GetDocuments().SelectMany(a => a.AssemblyDef?.Modules.ToArray() ?? (a.ModuleDef is ModuleDef module ? new[] { module } : Array.Empty<ModuleDef>())).
				SelectMany(a => a.GetTypes()).Where(a => type.IsInterface ? a.Interfaces.Any(b => IsType(b.Interface)) : IsType(a.BaseType)).ToArray();
		}

		public static bool CanHaveDerivedTypes(TypeDef type) => type.IsInterface || !type.IsSealed;

		// The definition is in another module or in another place of the tree, so it's not this node's reference
		public override object? Reference => null;
		public object Type => typeDef ?? (object)type;
		protected override object? ReuseKey => type;
		protected override string ImageName => typeDef is null ? DsImageStrings.ClassPublic : DotNetImageNames.GetName(typeDef);
		protected override bool HasChildren => typeDef is not null && (isDerived ? CanHaveDerivedTypes(typeDef) : typeDef.BaseType is not null || typeDef.Interfaces.Count != 0);
		protected override IEnumerable<TreeNode> CreateChildren() => typeDef is null ? Array.Empty<TreeNode>() : Create(Context, typeDef, isDerived);
		protected override void WriteText(ColoredText output, IDecompiler decompiler) => new NodeFormatter().Write(output, decompiler, type, showToken: false);

		public override void Decompile(in DecompileContext ctx) {
			if (typeDef is not null)
				ctx.Decompiler.Decompile(typeDef, ctx.Output, ctx.DecompilationContext);
			else
				ctx.Decompiler.WriteCommentLine(ctx.Output, type.FullName);
		}
	}
}
