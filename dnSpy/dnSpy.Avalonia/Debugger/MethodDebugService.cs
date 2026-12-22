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
using System.Linq;
using dnlib.DotNet;
using dnSpy.Contracts.Decompiler;
using dnSpy.Contracts.Documents.Tabs.DocViewer;
using dnSpy.Contracts.Metadata;
using dnSpy.Contracts.Text;

namespace dnSpy.Avalonia.Debugger {
	readonly struct MethodStatement {
		public MethodDef Method { get; }
		public SourceStatement Statement { get; }
		public MethodStatement(MethodDef method, SourceStatement statement) {
			Method = method;
			Statement = statement;
		}
	}

	// Finds the statements of the decompiled methods in a code viewer
	sealed class MethodDebugService {
		readonly DocumentViewerContent content;
		readonly Dictionary<ModuleTokenId, MethodDebugInfo> dict;

		public MethodDebugService(DocumentViewerContent content, IModuleIdProvider moduleIdProvider) {
			this.content = content;
			dict = new Dictionary<ModuleTokenId, MethodDebugInfo>();
			var moduleIds = new Dictionary<ModuleDef, ModuleId>();
			foreach (var info in content.MethodDebugInfos) {
				var module = info.Method.Module;
				if (module is null)
					continue;
				if (!moduleIds.TryGetValue(module, out var moduleId))
					moduleIds.Add(module, moduleId = moduleIdProvider.Create(module));
				var key = new ModuleTokenId(moduleId, info.Method.MDToken);
				// The same method can be decompiled more than once, use the one with most statements
				if (dict.TryGetValue(key, out var other) && info.Statements.Length < other.Statements.Length)
					continue;
				dict[key] = info;
			}
		}

		public MethodDebugInfo? TryGetMethodDebugInfo(ModuleTokenId key) => dict.TryGetValue(key, out var info) ? info : null;

		public SourceStatement? FindByCodeOffset(ModuleTokenId key, uint offset) => TryGetMethodDebugInfo(key)?.GetSourceStatementByCodeOffset(offset);

		// Gets the statements at a text position. If there's none at the position, the closest one on the same line
		// is used and then the next one in the document. There can be more than one if a statement is shared by many
		// methods, eg. a field initializer and all constructors.
		public MethodStatement[] FindByTextPosition(int position) {
			var text = content.Text;
			if ((uint)position > (uint)text.Length)
				return Array.Empty<MethodStatement>();
			int lineStart = position == 0 ? 0 : text.LastIndexOf('\n', position - 1) + 1;
			int lineEnd = text.IndexOf('\n', position);
			if (lineEnd < 0)
				lineEnd = text.Length;

			var all = new List<MethodStatement>();
			foreach (var info in dict.Values) {
				foreach (var statement in info.Statements)
					all.Add(new MethodStatement(info.Method, statement));
			}

			// Inner most statement, eg. a lambda body in a statement
			var candidates = all.Where(a => a.Statement.TextSpan.Contains(position)).ToArray();
			if (candidates.Length != 0) {
				int length = candidates.Min(a => a.Statement.TextSpan.Length);
				return Filter(candidates, candidates.First(a => a.Statement.TextSpan.Length == length).Statement.TextSpan);
			}

			candidates = all.Where(a => a.Statement.TextSpan.Start < lineEnd && a.Statement.TextSpan.End > lineStart).ToArray();
			if (candidates.Length != 0)
				return Filter(candidates, candidates.OrderBy(a => GetDistance(a.Statement.TextSpan, position)).ThenBy(a => a.Statement.TextSpan.Start).First().Statement.TextSpan);

			candidates = all.Where(a => a.Statement.TextSpan.Start >= position).ToArray();
			if (candidates.Length != 0)
				return Filter(candidates, candidates.OrderBy(a => a.Statement.TextSpan.Start).ThenBy(a => a.Statement.TextSpan.Length).First().Statement.TextSpan);

			return Array.Empty<MethodStatement>();
		}

		static int GetDistance(TextSpan span, int position) => Math.Min(Math.Abs(span.Start - position), Math.Abs(span.End - position));

		// One statement can have more than one IL span, use the first one in each method
		static MethodStatement[] Filter(MethodStatement[] statements, TextSpan span) =>
			statements.Where(a => a.Statement.TextSpan == span).GroupBy(a => a.Method).Select(a => a.OrderBy(b => b.Statement.ILSpan.Start).First()).ToArray();
	}
}
