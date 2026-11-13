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
using System.Globalization;
using dnlib.DotNet;
using dnlib.DotNet.Resources;
using dnSpy.Contracts.Decompiler;
using dnSpy.Contracts.Documents;
using dnSpy.Contracts.Images;
using dnSpy.Contracts.Text;
using dnSpy.Images;

namespace dnSpy.Search {
	/// <summary>
	/// Writes the text shown in the search results (same as the WPF search results) and picks their icons
	/// </summary>
	static class SearchMatchFormatter {
		const FormatterOptions DefaultFormatterOptions = FormatterOptions.Default & ~(FormatterOptions.ShowParameterNames | FormatterOptions.ShowDeclaringTypes | FormatterOptions.ShowFieldLiteralValues);

		public static void WriteName(ITextColorWriter output, IDecompiler decompiler, SearchMatch match) => Write(output, decompiler, match.Object, false);
		public static void WriteLocation(ITextColorWriter output, IDecompiler decompiler, SearchMatch match) => Write(output, decompiler, match.Location, true);

		public static void Write(ITextColorWriter output, IDecompiler decompiler, object? o, bool includeNamespace) {
			switch (o) {
			case NamespaceReference ns:
				output.WriteNamespace(ns.Namespace);
				break;
			case TypeDef td:
				decompiler.WriteType(output, td, includeNamespace);
				break;
			case MethodDef md:
				decompiler.Write(output, md, DefaultFormatterOptions);
				if (md.ImplMap is ImplMap implMap && !UTF8String.IsNullOrEmpty(implMap.Name) && implMap.Name != md.Name) {
					output.WriteSpace();
					output.Write(BoxedTextColor.Punctuation, "(");
					output.Write(decompiler.MetadataTextColorProvider.GetColor(md), IdentifierEscaper.Escape(implMap.Name));
					output.Write(BoxedTextColor.Punctuation, ")");
				}
				break;
			// It's an IMemberDef
			case GenericParam gp:
				output.Write(gp.Owner is MethodDef ? BoxedTextColor.MethodGenericParameter : BoxedTextColor.TypeGenericParameter, IdentifierEscaper.Escape(gp.Name));
				break;
			case IMemberDef memberDef:
				decompiler.Write(output, memberDef, DefaultFormatterOptions);
				break;
			case AssemblyDef asm:
				output.Write(asm);
				break;
			case ModuleDef mod:
				output.WriteModule(mod.FullName);
				break;
			case AssemblyRef asmRef:
				output.Write(asmRef);
				break;
			case ModuleRef modRef:
				output.WriteModule(modRef.FullName);
				break;
			case ParamDef paramDef:
				output.Write(BoxedTextColor.Parameter, IdentifierEscaper.Escape(paramDef.Name));
				break;
			case IDsDocument document: // non-.NET file
				output.Write(BoxedTextColor.Text, document.GetShortName());
				break;
			case Resource resource:
				output.WriteFilename(resource.Name);
				break;
			case ResourceElement element:
				output.WriteFilename(element.Name);
				break;
			}
		}

		public static void WriteToolTip(ITextColorWriter output, IDecompiler decompiler, SearchMatch match) {
			var o = match.Object;
			if (o is IMemberDef md && !(o is TypeDef)) {
				decompiler.WriteToolTip(output, md, md.DeclaringType);
				if (match.Body is SearchBodyMatch body) {
					output.WriteLine();
					output.Write(BoxedTextColor.Label, "IL_");
					output.Write(BoxedTextColor.Label, body.ILOffset.ToString("X4"));
					output.Write(BoxedTextColor.Punctuation, ":");
					output.WriteSpace();
					output.Write(BoxedTextColor.OpCode, body.OpCode.Name);
					output.WriteSpace();
					WriteOperand(output, decompiler, body.Operand);
				}
			}
			else
				Write(output, decompiler, o, false);

			var asmLocation = GetAssemblyLocation(match.Document);
			if (asmLocation is not null) {
				output.WriteLine();
				output.WriteFilename(asmLocation);
			}
		}

		static void WriteOperand(ITextColorWriter output, IDecompiler decompiler, object? operand) {
			if (operand is null)
				return;
			if (operand is string str)
				output.Write(BoxedTextColor.String, "\"" + IdentifierEscaper.Escape(str, true) + "\"");
			else if (operand is float floatVal) {
				if (floatVal == 0) {
					// negative zero is a special case
					output.Write(BoxedTextColor.Number, 1 / floatVal == float.NegativeInfinity ? "-0.0" : "0.0");
				}
				else if (float.IsInfinity(floatVal) || float.IsNaN(floatVal))
					WriteBytes(output, BitConverter.GetBytes(floatVal));
				else
					output.Write(BoxedTextColor.Number, floatVal.ToString("R", CultureInfo.InvariantCulture));
			}
			else if (operand is double doubleVal) {
				if (doubleVal == 0) {
					// negative zero is a special case
					output.Write(BoxedTextColor.Number, 1 / doubleVal == double.NegativeInfinity ? "-0.0" : "0.0");
				}
				else if (double.IsInfinity(doubleVal) || double.IsNaN(doubleVal))
					WriteBytes(output, BitConverter.GetBytes(doubleVal));
				else
					output.Write(BoxedTextColor.Number, doubleVal.ToString("R", CultureInfo.InvariantCulture));
			}
			else
				output.Write(decompiler.MetadataTextColorProvider.GetColor(operand), operand.ToString());
		}

		static void WriteBytes(ITextColorWriter output, byte[] data) {
			for (int i = 0; i < data.Length; i++) {
				if (i > 0)
					output.WriteSpace();
				output.Write(BoxedTextColor.Number, data[i].ToString("X2"));
			}
		}

		static string? GetAssemblyLocation(IDsDocument? document) {
			if (document is null)
				return null;
			var module = document.ModuleDef;
			if (module is null)
				return document.Filename;
			if (!string.IsNullOrWhiteSpace(module.Location))
				return module.Location;
			if (!string.IsNullOrWhiteSpace(module.Name))
				return module.Name;
			if (module.Assembly is not null && !string.IsNullOrWhiteSpace(module.Assembly.Name))
				return module.Assembly.Name;
			return null;
		}

		/// <summary>
		/// Gets the <see cref="DsImageStrings"/> name of the object's icon or null if it has no icon
		/// </summary>
		public static string? GetImageName(object? o) {
			switch (o) {
			case AssemblyDef asm:		return DotNetImageNames.GetName(asm);
			case ModuleDef mod:			return DotNetImageNames.GetName(mod);
			case NamespaceReference:	return DsImageStrings.Namespace;
			case TypeDef td:			return DotNetImageNames.GetName(td);
			case MethodDef md:			return DotNetImageNames.GetName(md);
			case FieldDef fd:			return DotNetImageNames.GetName(fd);
			case PropertyDef pd:		return DotNetImageNames.GetName(pd);
			case EventDef ed:			return DotNetImageNames.GetName(ed);
			case ParamDef:				return DsImageStrings.LocalVariable;
			case GenericParam:			return DsImageStrings.Type;
			case AssemblyRef:			return DsImageStrings.Reference;
			case ModuleRef:				return DsImageStrings.Reference;
			case EmbeddedResource er:	return IsResourceSet(er) ? DsImageStrings.SourceFileGroup : DsImageStrings.BinaryFile;
			case Resource:				return DsImageStrings.Reference;
			case ResourceElement element:
				return element.ResourceData.Code switch {
					ResourceTypeCode.String => DsImageStrings.String,
					ResourceTypeCode.ByteArray or ResourceTypeCode.Stream => DsImageStrings.BinaryFile,
					var code when code >= ResourceTypeCode.UserTypes => DsImageStrings.UserDefinedDataType,
					_ => DsImageStrings.FieldPublic,
				};
			case IDsDocument document:
				return document.PEImage is not null ? DotNetImageNames.GetName(document.PEImage.ImageNTHeaders.FileHeader.Characteristics) : DsImageStrings.BinaryFile;
			default:
				return null;
			}
		}

		static bool IsResourceSet(EmbeddedResource er) {
			try {
				return ResourceReader.CouldBeResourcesFile(er.CreateReader());
			}
			catch {
				return false;
			}
		}
	}
}
