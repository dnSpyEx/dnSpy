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
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using dnlib.DotNet;
using dnlib.DotNet.Emit;
using dnlib.DotNet.Resources;
using dnSpy.Contracts.Decompiler;
using dnSpy.Contracts.Documents;
using dnSpy.Contracts.Documents.TreeView.Resources;
using dnSpy.Contracts.Search;

namespace dnSpy.Search {
	sealed class DocumentSearchOptions {
		public const int DEFAULT_MAX_RESULTS = 10000;

		public ISearchComparer SearchComparer { get; }
		public VisibleMembersFlags Flags { get; }
		// Used to check whether a member is compiler generated
		public IDecompiler Decompiler { get; }
		public int MaxResults { get; set; } = DEFAULT_MAX_RESULTS;
		public bool SearchCompilerGeneratedMembers { get; set; } = true;

		public DocumentSearchOptions(ISearchComparer searchComparer, VisibleMembersFlags flags, IDecompiler decompiler) {
			SearchComparer = searchComparer ?? throw new ArgumentNullException(nameof(searchComparer));
			Flags = flags;
			Decompiler = decompiler ?? throw new ArgumentNullException(nameof(decompiler));
		}
	}

	/// <summary>
	/// Searches documents and types for text. A filter decides which type/member/etc to check.
	/// It's the UI independent version of the WPF FilterSearcher: it only uses the documents and dnlib.
	/// </summary>
	sealed class DocumentSearchEngine {
		readonly DocumentSearchOptions options;
		readonly SearchMemberFilter filter;
		readonly Action<SearchMatch> onMatch;
		readonly CancellationToken cancellationToken;
		readonly StringBuilder sb;

		public DocumentSearchEngine(DocumentSearchOptions options, Action<SearchMatch> onMatch, CancellationToken cancellationToken) {
			this.options = options ?? throw new ArgumentNullException(nameof(options));
			this.onMatch = onMatch ?? throw new ArgumentNullException(nameof(onMatch));
			this.cancellationToken = cancellationToken;
			filter = new SearchMemberFilter(options.Flags);
			sb = new StringBuilder();
		}

		bool IsMatch(string? text, object? obj) => options.SearchComparer.IsMatch(text, obj);

		bool IsCompilerGenerated(IMemberRef member) {
			if (options.SearchCompilerGeneratedMembers)
				return false;
			return !options.Decompiler.ShowMember(member);
		}

		void OnMatch(object obj, object? location, IDsDocument document, SearchBodyMatch? body = null) =>
			onMatch(new SearchMatch(obj, location, document, body));

		/// <summary>
		/// Searches a top level document (an assembly, a module or a non-.NET file)
		/// </summary>
		public void SearchDocument(IDsDocument document) {
			cancellationToken.ThrowIfCancellationRequested();
			if (document.AssemblyDef is not null)
				SearchAssembly(document);
			else
				SearchModule(document);
		}

		/// <summary>
		/// Searches a type, its members and nested types
		/// </summary>
		public void SearchType(IDsDocument module, TypeDef type) {
			cancellationToken.ThrowIfCancellationRequested();
			if (type.DeclaringType is null)
				Search(module, type.Namespace, type);
			else
				Search(module, type);
		}

		void CheckCustomAttributes(IDsDocument document, IHasCustomAttribute hca, object? parent) {
			var res = filter.GetResultAttributes(hca);
			if (!res.IsMatch)
				return;
			foreach (var ca in hca.GetCustomAttributes()) {
				cancellationToken.ThrowIfCancellationRequested();
				foreach (var o in ca.ConstructorArguments) {
					cancellationToken.ThrowIfCancellationRequested();
					if (CheckCA(document, hca, parent, o))
						return;
				}
				foreach (var o in ca.NamedArguments) {
					cancellationToken.ThrowIfCancellationRequested();
					if (CheckCA(document, hca, parent, o.Argument))
						return;
				}
			}
		}

		bool CheckCA(IDsDocument document, IHasCustomAttribute hca, object? parent, CAArgument o) {
			var value = o.Value;
			if (value is IList<CAArgument> array) {
				foreach (var caArgument in array) {
					if (CheckCA(document, hca, parent, caArgument))
						return true;
				}
			}
			else if (value is CAArgument boxed) {
				if (CheckCA(document, hca, parent, boxed))
					return true;
			}
			else if (value is UTF8String u)
				value = u.String;
			if (!IsMatch(null, value))
				return false;
			OnMatch(hca, parent is string ns ? new NamespaceReference(document.AssemblyDef, ns) : parent, document);
			return true;
		}

		void SearchAssembly(IDsDocument document) {
			var asm = document.AssemblyDef;
			if (asm is null)
				return;
			var res = filter.GetResult(asm);
			if (res.Hide)
				return;
			CheckCustomAttributes(document, asm, null);

			if (res.IsMatch && (IsMatch(asm.FullName, document) || IsMatch(asm.Name, null)))
				OnMatch(asm, null, document);

			foreach (var module in document.Children.ToArray()) {
				cancellationToken.ThrowIfCancellationRequested();
				SearchModule(module);
			}
		}

		void SearchModule(IDsDocument module) {
			var mod = module.ModuleDef;
			if (mod is null) {
				SearchNonNetFile(module);
				return;
			}

			var res = filter.GetResult(mod);
			if (res.Hide)
				return;
			CheckCustomAttributes(module, mod, mod.Assembly);

			if (res.IsMatch && IsMatch(mod.FullName, module))
				OnMatch(mod, mod.Assembly, module);

			SearchModAsmReferences(module, mod);
			SearchResources(module, mod);

			foreach (var kv in GetNamespaces(mod)) {
				cancellationToken.ThrowIfCancellationRequested();
				Search(module, kv.Key, kv.Value);
			}
		}

		void SearchModAsmReferences(IDsDocument module, ModuleDef mod) {
			var res = filter.GetResultReferences();
			if (res.Hide)
				return;

			foreach (var asmRef in mod.GetAssemblyRefs()) {
				cancellationToken.ThrowIfCancellationRequested();
				res = filter.GetResult(asmRef);
				if (res.Hide)
					continue;
				if (res.IsMatch && (IsMatch(asmRef.FullName, asmRef) || IsMatch(asmRef.Name, null)))
					OnMatch(asmRef, mod, module);
			}

			foreach (var modRef in mod.GetModuleRefs()) {
				cancellationToken.ThrowIfCancellationRequested();
				res = filter.GetResult(modRef);
				if (res.Hide)
					continue;
				if (res.IsMatch && IsMatch(modRef.FullName, modRef))
					OnMatch(modRef, mod, module);
			}
		}

		void SearchResources(IDsDocument module, ModuleDef mod) {
			var res = filter.GetResultResources();
			if (res.Hide)
				return;

			foreach (var resource in mod.Resources.ToArray()) {
				cancellationToken.ThrowIfCancellationRequested();
				SearchResource(module, mod, resource);
			}
		}

		// Same as the WPF resource nodes' ToString(): the text if it's a text file
		static string? TryGetString(Stream stream) {
			if (GuessFileType.DetectFileType(stream) == FileType.Binary)
				return null;
			stream.Position = 0;
			return new StreamReader(stream, true).ReadToEnd();
		}

		string? ToString(Resource resource, ResourceElementSet? set) {
			if (set is not null || resource is not EmbeddedResource er)
				return null;
			try {
				return TryGetString(er.CreateReader().AsStream());
			}
			catch (OperationCanceledException) {
				throw;
			}
			catch {
			}
			return string.Empty;
		}

		static string? ToString(ResourceElement element) {
			try {
				if (element.ResourceData is BuiltInResourceData builtin && (builtin.Code == ResourceTypeCode.ByteArray || builtin.Code == ResourceTypeCode.Stream))
					return TryGetString(new MemoryStream((byte[])builtin.Data));
			}
			catch {
			}
			return null;
		}

		static ResourceElementSet? TryReadResourceSet(ModuleDef module, Resource resource) {
			if (resource is not EmbeddedResource er)
				return null;
			try {
				if (!ResourceReader.CouldBeResourcesFile(er.CreateReader()))
					return null;
				return ResourceReader.Read(module, er.CreateReader());
			}
			catch {
				return null;
			}
		}

		void SearchResource(IDsDocument module, ModuleDef mod, Resource resource) {
			var res = filter.GetResult(resource);
			if (res.Hide)
				return;

			var set = TryReadResourceSet(mod, resource);
			if (res.IsMatch && (IsMatch(resource.Name, resource) || IsMatch(ToString(resource, set), null)))
				OnMatch(resource, mod, module);

			if (set is null)
				return;
			res = filter.GetResultResourceElement();
			if (res.Hide)
				return;

			foreach (var element in set.ResourceElements) {
				cancellationToken.ThrowIfCancellationRequested();
				SearchResourceElement(module, resource, element);
			}
		}

		void SearchResourceElement(IDsDocument module, Resource resource, ResourceElement element) {
			var res = filter.GetResultResourceElement();
			if (res.Hide || !res.IsMatch)
				return;

			bool m = IsMatch(element.Name, element) || IsMatch(Uri.UnescapeDataString(element.Name), element);
			if (!m) {
				if (element.ResourceData is BuiltInResourceData builtin) {
					var val = builtin.Data;
					if (builtin.Code == ResourceTypeCode.TimeSpan)
						val = ((TimeSpan)val).Ticks;
					else if (builtin.Code == ResourceTypeCode.DateTime)
						val = ((DateTime)val).Ticks;
					m = IsMatch(val as string, val);
				}
			}
			if (!m)
				m = IsMatch(ToString(element), null);
			if (m)
				OnMatch(element, resource, module);
		}

		static Dictionary<string, List<TypeDef>> GetNamespaces(ModuleDef module) {
			var ns = new Dictionary<string, List<TypeDef>>(StringComparer.Ordinal);
			foreach (var type in module.Types) {
				if (!ns.TryGetValue(type.Namespace, out var list))
					ns.Add(type.Namespace, list = new List<TypeDef>());
				list.Add(type);
			}
			return ns;
		}

		void SearchNonNetFile(IDsDocument nonNetFile) {
			var res = filter.GetResultNonNetFile();
			if (res.Hide)
				return;
			if (res.IsMatch && IsMatch(nonNetFile.GetShortName(), nonNetFile))
				OnMatch(nonNetFile, null, nonNetFile);
		}

		void Search(IDsDocument ownerModule, string ns, List<TypeDef> types) {
			var res = filter.GetResultNamespace(ns);
			if (res.Hide)
				return;

			if (res.IsMatch && IsMatch(ns, ns))
				OnMatch(new NamespaceReference(ownerModule.AssemblyDef, ns), ownerModule.ModuleDef, ownerModule);

			foreach (var type in types) {
				cancellationToken.ThrowIfCancellationRequested();
				Search(ownerModule, ns, type);
			}
		}

		// A type in a namespace
		void Search(IDsDocument ownerModule, string nsOwner, TypeDef type) =>
			Search(ownerModule, type, nsOwner, new NamespaceReference(ownerModule.AssemblyDef, nsOwner), searchNestedTypes: true);

		// A nested type
		void Search(IDsDocument ownerModule, TypeDef type) =>
			Search(ownerModule, type, type.DeclaringType, type.DeclaringType, searchNestedTypes: false);

		void Search(IDsDocument ownerModule, TypeDef type, object? caParent, object? location, bool searchNestedTypes) {
			CheckCustomAttributes(ownerModule, type, caParent);

			var res = filter.GetResult(type);
			if (res.Hide)
				return;
			if (IsCompilerGenerated(type))
				return;

			sb.Clear();
			if (res.IsMatch && (IsMatch(FixTypeNameSB(FullNameFactory.FullNameSB(type, false, null, sb)), type) || IsMatch(FixTypeName(type.Name), type)))
				OnMatch(type, location, ownerModule);

			SearchMembers(ownerModule, type);

			// GetTypes() returns all nested types (recursively)
			if (searchNestedTypes) {
				foreach (var subType in type.GetTypes()) {
					cancellationToken.ThrowIfCancellationRequested();
					Search(ownerModule, subType);
				}
			}
		}

		string FixTypeName(string name) {
			int i;
			for (i = 0; i < name.Length; i++) {
				var c = name[i];
				if (c == '/' || c == '`')
					break;
			}
			if (i == name.Length)
				return name;
			sb.Clear();
			sb.Append(name, 0, i);
			for (; i < name.Length; i++) {
				var c = name[i];
				switch (c) {
				case '/':
					sb.Append('.');
					break;
				case '`':
					// Ignore `1, `2 etc (generic types)
					while (++i < name.Length && char.IsDigit(name[i]))
						;
					break;
				default:
					sb.Append(c);
					break;
				}
			}
			return sb.ToString();
		}

		static string FixTypeNameSB(StringBuilder nameBuilder) {
			for (int i = 0; i < nameBuilder.Length; i++) {
				switch (nameBuilder[i]) {
				case '/':
					nameBuilder[i] = '.';
					break;
				case '`':
					// Ignore `1, `2 etc (generic types)
					int startIndex = i;
					while (++i < nameBuilder.Length && char.IsDigit(nameBuilder[i]))
						;
					nameBuilder.Remove(startIndex, i - startIndex);
					break;
				}
			}
			return nameBuilder.ToString();
		}

		void SearchMembers(IDsDocument ownerModule, TypeDef type) {
			foreach (var method in type.Methods) {
				cancellationToken.ThrowIfCancellationRequested();
				Search(ownerModule, type, method);
			}
			foreach (var field in type.Fields) {
				cancellationToken.ThrowIfCancellationRequested();
				Search(ownerModule, type, field);
			}
			foreach (var prop in type.Properties) {
				cancellationToken.ThrowIfCancellationRequested();
				Search(ownerModule, type, prop);
			}
			foreach (var evt in type.Events) {
				cancellationToken.ThrowIfCancellationRequested();
				Search(ownerModule, type, evt);
			}
		}

		// Checks the name, Type.Name, Type::Name and the full name
		bool CheckMemberNames(IMemberDef member, Func<string, string> getFullName) {
			if (IsMatch(IdentifierEscaper.Escape(member.Name), member) ||
				IsMatch(member.Name, member))
				return true;

			sb.Clear();
			var declTypeFullName = FullNameFactory.FullName(member.DeclaringType, false, null, sb);
			string fixedTypeName = FixTypeName(declTypeFullName);
			if (IsMatch(fixedTypeName + "." + member.Name.String, member) ||
				IsMatch(fixedTypeName + "::" + member.Name.String, member))
				return true;

			sb.Clear();
			var fullName = getFullName(declTypeFullName);
			if (IsMatch(IdentifierEscaper.Escape(fullName, true), member) ||
				IsMatch(fullName, member))
				return true;

			return false;
		}

		bool CheckMatch(MethodDef method) {
			if (CheckMemberNames(method, declTypeFullName => FullNameFactory.MethodFullName(declTypeFullName, method.Name, method.MethodSig, null, null, method, sb)))
				return true;

			if (method.ImplMap is ImplMap im) {
				if (IsMatch(im.Name, im) || IsMatch(im.Module?.Name, null))
					return true;
			}

			return false;
		}

		void Search(IDsDocument ownerModule, TypeDef type, MethodDef method) {
			var res = filter.GetResult(method);
			if (res.Hide)
				return;
			if (IsCompilerGenerated(method))
				return;

			CheckCustomAttributes(ownerModule, method, type);

			if (res.IsMatch && CheckMatch(method)) {
				OnMatch(method, type, ownerModule);
				return;
			}

			res = filter.GetResultParamDefs(method);
			if (!res.Hide) {
				foreach (var pd in method.ParamDefs) {
					cancellationToken.ThrowIfCancellationRequested();
					CheckCustomAttributes(ownerModule, pd, method);
					res = filter.GetResult(method, pd);
					if (res.Hide)
						continue;
					if (res.IsMatch && IsMatch(pd.Name, pd)) {
						OnMatch(method, type, ownerModule);
						return;
					}
				}
			}

			SearchBody(ownerModule, type, method);
		}

		void SearchBody(IDsDocument ownerModule, TypeDef type, MethodDef method) {
			CilBody body;

			var res = filter.GetResultLocals(method);
			if (!res.Hide) {
				body = method.Body;
				if (body is null)
					return; // Return immediately. All code here depends on a non-null body

				foreach (var local in body.Variables) {
					cancellationToken.ThrowIfCancellationRequested();
					res = filter.GetResultLocal();
					if (res.Hide)
						continue;
					if (res.IsMatch && IsMatch(local.Name, local)) {
						OnMatch(method, type, ownerModule);
						return;
					}
				}
			}

			res = filter.GetResultBody(method);
			if (res.Hide || !res.IsMatch)
				return;

			body = method.Body;
			if (body is null)
				return;
			int counter = 0;
			foreach (var instr in body.Instructions) {
				if (counter++ > 1000) {
					cancellationToken.ThrowIfCancellationRequested();
					counter = 0;
				}
				object? operand;
				// Only check numbers and strings. Don't pass in any type of operand to IsMatch()
				switch (instr.OpCode.Code) {
				case Code.Ldc_I4_M1: operand = -1; break;
				case Code.Ldc_I4_0: operand = 0; break;
				case Code.Ldc_I4_1: operand = 1; break;
				case Code.Ldc_I4_2: operand = 2; break;
				case Code.Ldc_I4_3: operand = 3; break;
				case Code.Ldc_I4_4: operand = 4; break;
				case Code.Ldc_I4_5: operand = 5; break;
				case Code.Ldc_I4_6: operand = 6; break;
				case Code.Ldc_I4_7: operand = 7; break;
				case Code.Ldc_I4_8: operand = 8; break;
				case Code.Ldc_I4:
				case Code.Ldc_I4_S:
				case Code.Ldc_R4:
				case Code.Ldc_R8:
				case Code.Ldstr: operand = instr.Operand; break;
				default: operand = null; break;
				}
				if (operand is not null && IsMatch(null, operand)) {
					OnMatch(method, type, ownerModule, new SearchBodyMatch(instr.Offset, instr.OpCode, instr.Operand));
					break;
				}
			}
		}

		bool CheckMatch(FieldDef field) {
			if (CheckMemberNames(field, declTypeFullName => FullNameFactory.FieldFullName(declTypeFullName, field.Name, field.FieldSig, null, sb)))
				return true;

			if (field.ImplMap is ImplMap im) {
				if (IsMatch(im.Name, im) || IsMatch(im.Module?.Name, null))
					return true;
			}

			if (field.Constant is not null && IsMatch(null, field.Constant.Value))
				return true;

			return false;
		}

		void Search(IDsDocument ownerModule, TypeDef type, FieldDef field) {
			var res = filter.GetResult(field);
			if (res.Hide)
				return;
			if (IsCompilerGenerated(field))
				return;

			CheckCustomAttributes(ownerModule, field, type);

			if (res.IsMatch && CheckMatch(field))
				OnMatch(field, type, ownerModule);
		}

		bool CheckMatch(PropertyDef prop) {
			if (CheckMemberNames(prop, declTypeFullName => FullNameFactory.PropertyFullName(declTypeFullName, prop.Name, prop.Type, null, sb)))
				return true;

			if (prop.Constant is not null && IsMatch(null, prop.Constant.Value))
				return true;

			return false;
		}

		void Search(IDsDocument ownerModule, TypeDef type, PropertyDef prop) {
			var res = filter.GetResult(prop);
			if (res.Hide)
				return;
			if (IsCompilerGenerated(prop))
				return;

			CheckCustomAttributes(ownerModule, prop, type);

			if (res.IsMatch && CheckMatch(prop))
				OnMatch(prop, type, ownerModule);
		}

		bool CheckMatch(EventDef evt) =>
			CheckMemberNames(evt, declTypeFullName => FullNameFactory.EventFullName(declTypeFullName, evt.Name, evt.EventType, null, sb));

		void Search(IDsDocument ownerModule, TypeDef type, EventDef evt) {
			var res = filter.GetResult(evt);
			if (res.Hide)
				return;
			if (IsCompilerGenerated(evt))
				return;

			CheckCustomAttributes(ownerModule, evt, type);

			if (res.IsMatch && CheckMatch(evt))
				OnMatch(evt, type, ownerModule);
		}
	}
}
