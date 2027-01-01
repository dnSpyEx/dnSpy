// Copyright (c) 2011 AlphaSierraPapa for the SharpDevelop Team
//
// Permission is hereby granted, free of charge, to any person obtaining a copy of this
// software and associated documentation files (the "Software"), to deal in the Software
// without restriction, including without limitation the rights to use, copy, modify, merge,
// publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons
// to whom the Software is furnished to do so, subject to the following conditions:
//
// The above copyright notice and this permission notice shall be included in all copies or
// substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED,
// INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR
// PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE
// FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR
// OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER
// DEALINGS IN THE SOFTWARE.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using dnlib.DotNet;
using dnSpy.Contracts.Decompiler;
using ICSharpCode.Decompiler.Ast;
using ICSharpCode.NRefactory.TypeSystem;
using ICSharpCode.NRefactory.VB.Visitors;

namespace dnSpy.Decompiler.ILSpy.Core.VisualBasic {
	sealed class ILSpyEnvironmentProvider : IEnvironmentProvider {
		public string RootNamespace => "";

		readonly StringBuilder sb;

		public ILSpyEnvironmentProvider(StringBuilder? sb = null) => this.sb = sb ?? new StringBuilder();

		public string GetTypeNameForAttribute(ICSharpCode.NRefactory.CSharp.Attribute attribute) {
			var mr = attribute.Type.Annotations
				.OfType<IMemberRef>()
				.FirstOrDefault();
			return mr is null ? string.Empty : mr.FullName;
		}

		public TypeKind GetTypeKindForAstType(ICSharpCode.NRefactory.CSharp.AstType type) {
			var annotation = type.Annotation<ITypeDefOrRef>();
			if (annotation is null)
				return TypeKind.Unknown;

			var definition = annotation.ResolveTypeDef();
			if (definition is null)
				return TypeKind.Unknown;
			if (definition.IsInterface)
				return TypeKind.Interface;
			if (definition.IsEnum)
				return TypeKind.Enum;
			if (definition.IsDelegate)
				return TypeKind.Delegate;
			if (definition.IsValueType)
				return TypeKind.Struct;
			if (definition.IsClass)
				return TypeKind.Class;

			return TypeKind.Unknown;
		}

		public TypeCode ResolveExpression(ICSharpCode.NRefactory.CSharp.Expression expression) {
			if (expression is ICSharpCode.NRefactory.CSharp.NullReferenceExpression)
				return TypeCode.Object;

			var type = GetInferredType(expression);
			if (type is null)
				return TypeCode.Object;

			return type.ElementType switch {
				ElementType.Boolean => TypeCode.Boolean,
				ElementType.Char => TypeCode.Char,
				ElementType.I1 => TypeCode.SByte,
				ElementType.U1 => TypeCode.Byte,
				ElementType.I2 => TypeCode.Int16,
				ElementType.U2 => TypeCode.UInt16,
				ElementType.I4 => TypeCode.Int32,
				ElementType.U4 => TypeCode.UInt32,
				ElementType.I8 => TypeCode.Int64,
				ElementType.U8 => TypeCode.UInt64,
				ElementType.R4 => TypeCode.Single,
				ElementType.R8 => TypeCode.Double,
				ElementType.String => TypeCode.String,
				ElementType.Class => type.FullName == "System.String" ? TypeCode.String : TypeCode.Object,
				_ => TypeCode.Object
			};
		}

		public bool? IsReferenceType(ICSharpCode.NRefactory.CSharp.Expression expression) {
			if (expression is ICSharpCode.NRefactory.CSharp.NullReferenceExpression)
				return true;

			var type = GetInferredType(expression);
			if (type is null)
				return null;

			switch (type.ElementType) {
			case ElementType.Void:
			case ElementType.Boolean:
			case ElementType.Char:
			case ElementType.I1:
			case ElementType.U1:
			case ElementType.I2:
			case ElementType.U2:
			case ElementType.I4:
			case ElementType.U4:
			case ElementType.I8:
			case ElementType.U8:
			case ElementType.R4:
			case ElementType.R8:
			case ElementType.ValueType:
			case ElementType.TypedByRef:
			case ElementType.I:
			case ElementType.U:
			case ElementType.FnPtr:
			case ElementType.Ptr:
				return false;
			case ElementType.String:
			case ElementType.Class:
			case ElementType.Array:
			case ElementType.Object:
			case ElementType.SZArray:
				return true;
			case ElementType.GenericInst:
				return ((GenericInstSig)type).GenericType.RemovePinnedAndModifiers().ElementType switch {
					ElementType.Class => true,
					ElementType.ValueType => false,
					_ => null
				};
			}
			return null;
		}

		static TypeSig? GetInferredType(ICSharpCode.NRefactory.CSharp.Expression expression) => expression.Annotations
			.OfType<TypeInformation>().FirstOrDefault()?.InferredType.RemovePinnedAndModifiers();

		public bool HasEvent(ICSharpCode.NRefactory.VB.Ast.Expression expression) => expression.Annotation<EventDef>() is not null;

		public bool IsMethodGroup(ICSharpCode.NRefactory.CSharp.Expression expression) {
			var annotation = expression.Annotation<MethodDef>();
			if (annotation is null)
				return false;
			return expression.Annotation<PropertyDef>() is null && expression.Annotation<EventDef>() is null;
		}

		public ICSharpCode.NRefactory.CSharp.ParameterDeclaration[] GetParametersForProperty(ICSharpCode.NRefactory.CSharp.PropertyDeclaration property) {
			var propInfo = property.Annotation<PropertyDef>();

			if (propInfo is null)
				return Array.Empty<ICSharpCode.NRefactory.CSharp.ParameterDeclaration>();

			sb.Clear();
			var getMethod = propInfo.GetMethod;
			if (getMethod is not null)
				return getMethod.Parameters.Where(p => p.IsNormalMethodParameter).Select(p => new ICSharpCode.NRefactory.CSharp.ParameterDeclaration(AstBuilder.ConvertType(p.Type, sb), p.Name, GetModifiers(p))).ToArray();
			var setMethod = propInfo.SetMethod;
			if (setMethod is not null) {
				var ps = setMethod.Parameters.Where(p => p.IsNormalMethodParameter).ToArray();
				if (ps.Length > 1)
					return ps.Take(ps.Length - 1).Select(p => new ICSharpCode.NRefactory.CSharp.ParameterDeclaration(AstBuilder.ConvertType(p.Type, sb), p.Name, GetModifiers(p))).ToArray();
			}

			return Array.Empty<ICSharpCode.NRefactory.CSharp.ParameterDeclaration>();
		}

		ICSharpCode.NRefactory.CSharp.ParameterModifier GetModifiers(Parameter p) {
			var pd = p.ParamDef;
			if (pd is not null) {
				if (pd.IsOut && pd.IsIn)
					return ICSharpCode.NRefactory.CSharp.ParameterModifier.Ref;
				if (pd.IsOut)
					return ICSharpCode.NRefactory.CSharp.ParameterModifier.Out;
			}

			return ICSharpCode.NRefactory.CSharp.ParameterModifier.None;
		}
	}
}
