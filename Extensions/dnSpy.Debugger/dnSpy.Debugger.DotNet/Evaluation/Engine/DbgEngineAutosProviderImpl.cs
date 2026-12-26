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
using System.Diagnostics;
using System.Linq;
using dnlib.DotNet;
using dnlib.DotNet.Emit;
using EmitCode = dnlib.DotNet.Emit.Code;
using dnSpy.Contracts.Debugger;
using dnSpy.Contracts.Debugger.DotNet.Code;
using dnSpy.Contracts.Debugger.DotNet.Evaluation;
using dnSpy.Contracts.Debugger.DotNet.Evaluation.ExpressionCompiler;
using dnSpy.Contracts.Debugger.DotNet.Evaluation.Formatters;
using dnSpy.Contracts.Debugger.DotNet.Text;
using dnSpy.Contracts.Debugger.Engine.Evaluation;
using dnSpy.Contracts.Debugger.Evaluation;
using dnSpy.Contracts.Debugger.Text;
using dnSpy.Contracts.Decompiler;
using dnSpy.Debugger.DotNet.Evaluation.Engine.Interpreter;
using dnSpy.Debugger.DotNet.Metadata;

namespace dnSpy.Debugger.DotNet.Evaluation.Engine {
	sealed class DbgEngineAutosProviderImpl : DbgEngineValueNodeProvider {
		readonly DbgModuleReferenceProvider dbgModuleReferenceProvider;
		readonly DbgDotNetExpressionCompiler expressionCompiler;
		readonly DbgDotNetEngineValueNodeFactory valueNodeFactory;
		readonly DbgDotNetILInterpreter dnILInterpreter;
		readonly DbgAliasProvider dbgAliasProvider;
		readonly DbgDotNetFormatter formatter;

		public DbgEngineAutosProviderImpl(DbgModuleReferenceProvider dbgModuleReferenceProvider, DbgDotNetExpressionCompiler expressionCompiler, DbgDotNetEngineValueNodeFactory valueNodeFactory, DbgDotNetILInterpreter dnILInterpreter, DbgAliasProvider dbgAliasProvider, DbgDotNetFormatter formatter) {
			this.dbgModuleReferenceProvider = dbgModuleReferenceProvider ?? throw new ArgumentNullException(nameof(dbgModuleReferenceProvider));
			this.expressionCompiler = expressionCompiler ?? throw new ArgumentNullException(nameof(expressionCompiler));
			this.valueNodeFactory = valueNodeFactory ?? throw new ArgumentNullException(nameof(valueNodeFactory));
			this.dnILInterpreter = dnILInterpreter ?? throw new ArgumentNullException(nameof(dnILInterpreter));
			this.dbgAliasProvider = dbgAliasProvider ?? throw new ArgumentNullException(nameof(dbgAliasProvider));
			this.formatter = formatter ?? throw new ArgumentNullException(nameof(formatter));
		}

		public override DbgEngineValueNode[] GetNodes(DbgEvaluationInfo evalInfo, DbgValueNodeEvaluationOptions options) {
			var dispatcher = evalInfo.Runtime.GetDotNetRuntime().Dispatcher;
			if (dispatcher.CheckAccess())
				return GetNodesCore(evalInfo, options);
			return GetNodes2(dispatcher, evalInfo, options);

			DbgEngineValueNode[] GetNodes2(DbgDotNetDispatcher dispatcher2, DbgEvaluationInfo evalInfo2, DbgValueNodeEvaluationOptions options2) {
				if (!dispatcher2.TryInvokeRethrow(() => GetNodesCore(evalInfo2, options2), out var result))
					result = Array.Empty<DbgEngineValueNode>();
				return result;
			}
		}

		sealed class GetNodesState {
			public readonly struct Key {
				readonly int debugInfoVersion;
				// NOTE: DbgModule isn't part of this struct because the state is attached to the module.
				readonly int methodToken;
				readonly int methodVersion;
				readonly DbgModuleReference[] moduleReferences;
				readonly DbgMethodDebugScope scope;
				readonly DbgValueNodeEvaluationOptions valueNodeEvaluationOptions;
				public Key(int debugInfoVersion, int methodToken, int methodVersion, DbgModuleReference[] moduleReferences, DbgMethodDebugScope scope, DbgValueNodeEvaluationOptions valueNodeEvaluationOptions) {
					this.debugInfoVersion = debugInfoVersion;
					this.methodToken = methodToken;
					this.methodVersion = methodVersion;
					this.moduleReferences = moduleReferences;
					this.scope = scope;
					this.valueNodeEvaluationOptions = valueNodeEvaluationOptions;
				}
				public bool Equals(in Key other) =>
					scope == other.scope &&
					moduleReferences == other.moduleReferences &&
					methodToken == other.methodToken &&
					methodVersion == other.methodVersion &&
					debugInfoVersion == other.debugInfoVersion &&
					valueNodeEvaluationOptions == other.valueNodeEvaluationOptions;
			}
			public Key CachedKey;
#pragma warning disable CS8618 // Non-nullable field is uninitialized.
			public DbgDotNetCompiledExpressionResult[] CachedCompiledExpressions;
			public byte[] CachedAssemblyBytes;
#pragma warning restore CS8618 // Non-nullable field is uninitialized.
			public DbgDotNetILInterpreterState? CachedILInterpreterState;
		}

		readonly struct MemberCandidate {
			public uint Token { get; }
			public bool ReceiverIsThis { get; }
			public MemberCandidate(uint token, bool receiverIsThis) {
				Token = token;
				ReceiverIsThis = receiverIsThis;
			}
		}

		sealed class AutosMembers {
			public readonly HashSet<int> UsedLocalIndices = new HashSet<int>();
			public readonly HashSet<int> UsedArgumentIndices = new HashSet<int>();
			public readonly List<MemberCandidate> ThisFieldCandidates = new List<MemberCandidate>();
			public readonly List<uint> StaticFieldTokens = new List<uint>();
			public readonly List<MemberCandidate> PropertyGetterCandidates = new List<MemberCandidate>();
		}

		DbgEngineValueNode[] GetNodesCore(DbgEvaluationInfo evalInfo, DbgValueNodeEvaluationOptions options) {
			List<DbgEngineValueNode>? valueNodes = null;
			try {
				var module = evalInfo.Frame.Module;
				if (module is null)
					return Array.Empty<DbgEngineValueNode>();
				var languageDebugInfo = evalInfo.Context.TryGetLanguageDebugInfo();
				if (languageDebugInfo is null)
					return Array.Empty<DbgEngineValueNode>();
				var methodDebugInfo = languageDebugInfo.MethodDebugInfo;

				// All the variables windows use the same cached module references so make sure we pass
				// in the same arguments so it won't get recreated every time the method gets called.
				var info = dbgAliasProvider.GetAliases(evalInfo);
				var refsResult = dbgModuleReferenceProvider.GetModuleReferences(evalInfo.Runtime, evalInfo.Frame, info.typeReferences);
				if (refsResult.ErrorMessage is not null)
					return new[] { CreateInternalErrorNode(evalInfo, refsResult.ErrorMessage) };
				Debug2.Assert(refsResult.ModuleReferences is not null);

				var autosMembers = GetAutosMembers(methodDebugInfo, languageDebugInfo.ILOffset);

				var evalOptions = DbgEvaluationOptions.None;
				if ((options & DbgValueNodeEvaluationOptions.NoFuncEval) != 0)
					evalOptions |= DbgEvaluationOptions.NoFuncEval;

				// Since we attach this to the module, the module doesn't have to be part of Key
				var state = StateWithKey<GetNodesState>.GetOrCreate(module, this);
				var key = new GetNodesState.Key(methodDebugInfo.DebugInfoVersion,
						methodDebugInfo.Method.MDToken.ToInt32(), languageDebugInfo.MethodVersion,
						refsResult.ModuleReferences, MethodDebugScopeUtils.GetScope(methodDebugInfo.Scope, NormalizeILOffset(languageDebugInfo.ILOffset)),
						options);

				DbgDotNetCompiledExpressionResult[]? compiledExpressions;
				byte[]? assemblyBytes;
				string? compilationErrorMessage = null;
				if (key.Equals(state.CachedKey) && state.CachedCompiledExpressions is not null) {
					compiledExpressions = state.CachedCompiledExpressions;
					assemblyBytes = state.CachedAssemblyBytes;
				}
				else {
					var compilationResult = expressionCompiler.CompileGetLocals(evalInfo, refsResult.ModuleReferences, evalOptions);
					evalInfo.CancellationToken.ThrowIfCancellationRequested();
					if (compilationResult.IsError) {
						compilationErrorMessage = compilationResult.ErrorMessage!;
						compiledExpressions = null;
						assemblyBytes = null;
					}
					else {
						compiledExpressions = compilationResult.CompiledExpressions!;
						assemblyBytes = compilationResult.Assembly!;
						state.CachedKey = key;
						state.CachedCompiledExpressions = compiledExpressions;
						state.CachedAssemblyBytes = assemblyBytes;
						state.CachedILInterpreterState = null;
					}
				}

				valueNodes = new List<DbgEngineValueNode>();
				if (compilationErrorMessage is not null) {
					valueNodes.Add(CreateInternalErrorNode(evalInfo, compilationErrorMessage));
				}
				else {
					Debug2.Assert(compiledExpressions is not null && assemblyBytes is not null);
					var exprs = compiledExpressions!;
					var valueCreator = new DbgDotNetValueCreator(valueNodeFactory, dnILInterpreter, evalInfo, options, evalOptions, assemblyBytes!);
					for (int i = 0; i < exprs.Length; i++) {
						evalInfo.CancellationToken.ThrowIfCancellationRequested();
						if (!ShouldShowAutosNode(exprs[i], autosMembers))
							continue;
						valueNodes.Add(valueCreator.CreateValueNode(ref state.CachedILInterpreterState, ref exprs[i]));
					}
				}

				AddMemberNodes(evalInfo, options, autosMembers, valueNodes);

				return valueNodes.Count == 0 ? Array.Empty<DbgEngineValueNode>() : valueNodes.ToArray();
			}
			catch (Exception ex) {
				if (valueNodes is not null)
					evalInfo.Runtime.Process.DbgManager.Close(valueNodes.Where(a => a is not null));
				if (!ExceptionUtils.IsInternalDebuggerError(ex))
					throw;
				return valueNodeFactory.CreateInternalErrorResult(evalInfo);
			}
		}

		static bool ShouldShowAutosNode(DbgDotNetCompiledExpressionResult compExpr, AutosMembers autosMembers) {
			if ((compExpr.ResultFlags & DbgDotNetCompiledExpressionResultFlags.CompilerGenerated) != 0)
				return false;
			var imageName = compExpr.ImageName;
			// `this` itself is not shown in the Autos window; the `this` fields and
			// properties that are used are shown instead (see AddMemberNodes).
			if (imageName == PredefinedDbgValueNodeImageNames.This || imageName == PredefinedDbgValueNodeImageNames.TypeVariables)
				return false;
			// Constants have no IL load instruction that could be scanned.
			if (imageName == PredefinedDbgValueNodeImageNames.Constant)
				return true;
			// Captured (closure/async) variables have no metadata local/parameter index that
			// could be matched against the IL, so show all in-scope variables of this kind.
			if (compExpr.Index < 0)
				return true;
			if (imageName == PredefinedDbgValueNodeImageNames.Parameter)
				return autosMembers.UsedArgumentIndices.Contains(compExpr.Index);
			if (imageName == PredefinedDbgValueNodeImageNames.Local)
				return autosMembers.UsedLocalIndices.Contains(compExpr.Index);
			return autosMembers.UsedLocalIndices.Contains(compExpr.Index) || autosMembers.UsedArgumentIndices.Contains(compExpr.Index);
		}

		static uint NormalizeILOffset(uint ilOffset) => ilOffset == uint.MaxValue ? 0 : ilOffset;

		// Collects everything that is referenced by the IL up to and including the current
		// statement: locals/parameters, `this` and static fields, and property getters.
		// Instructions in the current statement that haven't executed yet are included as
		// well, eg. when the breakpoint is hit in the middle of a statement.
		static AutosMembers GetAutosMembers(DbgMethodDebugInfo methodDebugInfo, uint ilOffset) {
			var res = new AutosMembers();
			var body = methodDebugInfo.Method.Body;
			if (body is null || body.Instructions.Count == 0)
				return res;

			uint offset = NormalizeILOffset(ilOffset);
			uint endOffset = offset + 1;
			var statement = methodDebugInfo.GetSourceStatementByCodeOffset(offset);
			if (statement is not null)
				endOffset = Math.Max(endOffset, statement.Value.ILSpan.End);

			var seenThisFields = new HashSet<uint>();
			var seenStaticFields = new HashSet<uint>();
			var seenPropertyGetters = new HashSet<uint>();

			Instruction? previousInstr = null;
			foreach (var instr in body.Instructions) {
				if ((uint)instr.Offset >= endOffset)
					break;

				switch (instr.OpCode.Code) {
				case EmitCode.Ldloc:
				case EmitCode.Ldloc_S:
				case EmitCode.Ldloca:
				case EmitCode.Ldloca_S:
				case EmitCode.Stloc:
				case EmitCode.Stloc_S:
					if (instr.Operand is Local local)
						res.UsedLocalIndices.Add(local.Index);
					break;

				case EmitCode.Ldloc_0:
				case EmitCode.Stloc_0:
					res.UsedLocalIndices.Add(0);
					break;
				case EmitCode.Ldloc_1:
				case EmitCode.Stloc_1:
					res.UsedLocalIndices.Add(1);
					break;
				case EmitCode.Ldloc_2:
				case EmitCode.Stloc_2:
					res.UsedLocalIndices.Add(2);
					break;
				case EmitCode.Ldloc_3:
				case EmitCode.Stloc_3:
					res.UsedLocalIndices.Add(3);
					break;

				case EmitCode.Ldarg:
				case EmitCode.Ldarg_S:
				case EmitCode.Ldarga:
				case EmitCode.Ldarga_S:
				case EmitCode.Starg:
				case EmitCode.Starg_S:
					if (instr.Operand is Parameter parameter)
						res.UsedArgumentIndices.Add(parameter.Index);
					break;

				case EmitCode.Ldarg_0:
					res.UsedArgumentIndices.Add(0);
					break;
				case EmitCode.Ldarg_1:
					res.UsedArgumentIndices.Add(1);
					break;
				case EmitCode.Ldarg_2:
					res.UsedArgumentIndices.Add(2);
					break;
				case EmitCode.Ldarg_3:
					res.UsedArgumentIndices.Add(3);
					break;

				case EmitCode.Ldfld:
				case EmitCode.Ldflda:
				case EmitCode.Stfld:
					if (instr.Operand is IField field) {
						uint token = ((IMDTokenProvider)field).MDToken.Raw;
						if (token != 0 && seenThisFields.Add(token))
							res.ThisFieldCandidates.Add(new MemberCandidate(token, IsLoadedFromThis(previousInstr)));
					}
					break;

				case EmitCode.Ldsfld:
				case EmitCode.Ldsflda:
				case EmitCode.Stsfld:
					if (instr.Operand is IField staticField) {
						uint token = ((IMDTokenProvider)staticField).MDToken.Raw;
						if (token != 0 && seenStaticFields.Add(token))
							res.StaticFieldTokens.Add(token);
					}
					break;

				case EmitCode.Call:
				case EmitCode.Callvirt:
					if (instr.Operand is IMethod method && IsPropertyGetter(method)) {
						uint token = ((IMDTokenProvider)method).MDToken.Raw;
						if (token != 0 && seenPropertyGetters.Add(token))
							res.PropertyGetterCandidates.Add(new MemberCandidate(token, IsLoadedFromThis(previousInstr)));
					}
					break;
				}

				if (instr.OpCode.Code != EmitCode.Nop)
					previousInstr = instr;
			}
			return res;
		}

		static bool IsPropertyGetter(IMethod method) {
			var name = method.Name?.ToString();
			if (string2.IsNullOrEmpty(name) || !name.StartsWith("get_", StringComparison.Ordinal))
				return false;
			var sig = method.MethodSig;
			return sig is not null && !sig.Generic && sig.Params.Count == 0;
		}

		static bool IsLoadedFromThis(Instruction? instr) {
			if (instr is null)
				return false;
			switch (instr.OpCode.Code) {
			case EmitCode.Ldarg_0:
				return true;
			case EmitCode.Ldarg:
			case EmitCode.Ldarg_S:
			case EmitCode.Ldarga:
			case EmitCode.Ldarga_S:
				return instr.Operand is Parameter parameter && parameter.Index == 0;
			default:
				return false;
			}
		}

		void AddMemberNodes(DbgEvaluationInfo evalInfo, DbgValueNodeEvaluationOptions options, AutosMembers autosMembers, List<DbgEngineValueNode> valueNodes) {
			if (autosMembers.ThisFieldCandidates.Count == 0 && autosMembers.StaticFieldTokens.Count == 0 && autosMembers.PropertyGetterCandidates.Count == 0)
				return;
			var runtime = evalInfo.Runtime.GetDotNetRuntime();
			var frameMethod = runtime.GetFrameMethod(evalInfo);
			if (frameMethod is null)
				return;

			DbgDotNetValue? thisValue = null;
			DbgDotNetValue? dereferencedThisValue = null;
			try {
				foreach (var candidate in autosMembers.ThisFieldCandidates) {
					evalInfo.CancellationToken.ThrowIfCancellationRequested();
					var field = ResolveField(frameMethod, candidate.Token);
					if (field is null || field.IsStatic)
						continue;
					// The receiver can't always be tracked with a single instruction look-behind
					// (eg. `this.x = SomeCall()`), so also accept fields declared on `this`.
					if (!candidate.ReceiverIsThis && !IsDeclaredInTypeHierarchy(frameMethod, field.DeclaringType))
						continue;
					if (!TryGetThisValue(evalInfo, runtime, ref thisValue, ref dereferencedThisValue))
						break;
					var thisObj = dereferencedThisValue ?? thisValue!;
					var expression = IdentifierEscaper.Escape(field.Name) ?? field.Name;
					var name = new DbgDotNetText(new DbgDotNetTextPart(GetFieldColor(field), expression));
					valueNodes.Add(CreateMemberNode(evalInfo, options, name, expression, GetFieldImageName(field), field.IsInitOnly, field.FieldType, expressionCompiler.CreateCustomTypeInfo(field), runtime.LoadField(evalInfo, thisObj, field)));
				}

				if ((options & DbgValueNodeEvaluationOptions.NoFuncEval) == 0) {
					foreach (var candidate in autosMembers.PropertyGetterCandidates) {
						evalInfo.CancellationToken.ThrowIfCancellationRequested();
						AddPropertyNode(evalInfo, options, frameMethod, runtime, candidate, valueNodes,
							ref thisValue, ref dereferencedThisValue);
					}
				}

				foreach (uint token in autosMembers.StaticFieldTokens) {
					evalInfo.CancellationToken.ThrowIfCancellationRequested();
					var field = ResolveField(frameMethod, token);
					if (field is null || !field.IsStatic)
						continue;
					AddStaticFieldNode(evalInfo, options, runtime, field, valueNodes);
				}
			}
			finally {
				dereferencedThisValue?.Dispose();
				thisValue?.Dispose();
			}
		}

		void AddPropertyNode(DbgEvaluationInfo evalInfo, DbgValueNodeEvaluationOptions options, DmdMethodBase frameMethod, IDbgDotNetRuntime runtime, MemberCandidate candidate, List<DbgEngineValueNode> valueNodes, ref DbgDotNetValue? thisValue, ref DbgDotNetValue? dereferencedThisValue) {
			var getter = ResolveMethod(frameMethod, candidate.Token);
			if (getter is null)
				return;
			var property = TryGetProperty(getter);
			if (property is null || property.GetIndexParameters().Count > 0)
				return;

			DbgDotNetValue? obj = null;
			DbgDotNetText name;
			string expression;
			if (getter.IsStatic) {
				var output = ObjectCache.AllocDotNetTextOutput();
				try {
					FormatQualifiedName(evalInfo, output, property.DeclaringType!, DbgTextColor.StaticProperty, property.Name);
					name = output.CreateAndReset();
				}
				finally {
					ObjectCache.Free(ref output);
				}
				expression = name.ToString();
			}
			else {
				if (!candidate.ReceiverIsThis && !IsDeclaredInTypeHierarchy(frameMethod, getter.DeclaringType))
					return;
				if (!TryGetThisValue(evalInfo, runtime, ref thisValue, ref dereferencedThisValue))
					return;
				obj = dereferencedThisValue ?? thisValue!;
				expression = IdentifierEscaper.Escape(property.Name) ?? property.Name;
				name = new DbgDotNetText(new DbgDotNetTextPart(DbgTextColor.InstanceProperty, expression));
			}

			bool isReadOnly = property.GetSetMethod(DmdGetAccessorOptions.All) is null;
			valueNodes.Add(CreateMemberNode(evalInfo, options, name, expression, PredefinedDbgValueNodeImageNames.Property, isReadOnly, property.PropertyType, expressionCompiler.CreateCustomTypeInfo(property), runtime.Call(evalInfo, obj, getter, Array.Empty<object>(), DbgDotNetInvokeOptions.None)));
		}

		void AddStaticFieldNode(DbgEvaluationInfo evalInfo, DbgValueNodeEvaluationOptions options, IDbgDotNetRuntime runtime, DmdFieldInfo field, List<DbgEngineValueNode> valueNodes) {
			DbgDotNetText name;
			var output = ObjectCache.AllocDotNetTextOutput();
			try {
				FormatQualifiedName(evalInfo, output, field.DeclaringType!, GetFieldColor(field), field.Name);
				name = output.CreateAndReset();
			}
			finally {
				ObjectCache.Free(ref output);
			}
			var expression = name.ToString();
			valueNodes.Add(CreateMemberNode(evalInfo, options, name, expression, GetFieldImageName(field), field.IsInitOnly, field.FieldType, expressionCompiler.CreateCustomTypeInfo(field), runtime.LoadField(evalInfo, null, field)));
		}

		void FormatQualifiedName(DbgEvaluationInfo evalInfo, DbgDotNetTextOutput output, DmdType declaringType, DbgTextColor memberColor, string memberName) {
			formatter.FormatType(evalInfo, output, declaringType, null, DbgValueFormatterTypeOptions.IntrinsicTypeKeywords | DbgValueFormatterTypeOptions.Namespaces, null);
			output.Write(DbgTextColor.Punctuation, ".");
			output.Write(memberColor, IdentifierEscaper.Escape(memberName) ?? memberName);
		}

		DbgEngineValueNode CreateMemberNode(DbgEvaluationInfo evalInfo, DbgValueNodeEvaluationOptions options, DbgDotNetText name, string expression, string imageName, bool isReadOnly, DmdType expectedType, DbgDotNetCustomTypeInfo? customTypeInfo, DbgDotNetValueResult valueResult) {
			if (valueResult.HasError)
				return valueNodeFactory.CreateError(evalInfo, name, valueResult.ErrorMessage!, expression, false);
			Debug2.Assert(valueResult.Value is not null);
			try {
				if (valueResult.ValueIsException)
					return valueNodeFactory.Create(evalInfo, name, valueResult.Value!, null, options, expression, PredefinedDbgValueNodeImageNames.Error, true, false, expectedType, customTypeInfo);
				return valueNodeFactory.Create(evalInfo, name, valueResult.Value!, null, options, expression, imageName, isReadOnly, false, expectedType, customTypeInfo);
			}
			catch {
				valueResult.Value?.Dispose();
				throw;
			}
		}

		static bool TryGetThisValue(DbgEvaluationInfo evalInfo, IDbgDotNetRuntime runtime, ref DbgDotNetValue? thisValue, ref DbgDotNetValue? dereferencedThisValue) {
			if (thisValue is not null)
				return true;
			var res = runtime.GetParameterValue(evalInfo, 0);
			if (!res.IsNormalResult || res.Value is null) {
				res.Value?.Dispose();
				return false;
			}
			thisValue = res.Value;
			if (thisValue.Type.IsByRef) {
				var dereferenced = thisValue.LoadIndirect();
				if (!dereferenced.IsNormalResult || dereferenced.Value is null) {
					dereferenced.Value?.Dispose();
					return false;
				}
				dereferencedThisValue = dereferenced.Value;
			}
			return true;
		}

		static DmdFieldInfo? ResolveField(DmdMethodBase frameMethod, uint token) =>
			frameMethod.Module.ResolveField((int)token, frameMethod.ReflectedType?.GetGenericArguments(), frameMethod.GetGenericArguments(), DmdResolveOptions.None);

		static DmdMethodBase? ResolveMethod(DmdMethodBase frameMethod, uint token) =>
			frameMethod.Module.ResolveMethod((int)token, frameMethod.ReflectedType?.GetGenericArguments(), frameMethod.GetGenericArguments(), DmdResolveOptions.None);

		static DmdPropertyInfo? TryGetProperty(DmdMethodBase getter) {
			var declaringType = getter.DeclaringType;
			if (declaringType is null)
				return null;
			foreach (var property in declaringType.Properties) {
				var getMethod = property.GetGetMethod(DmdGetAccessorOptions.All);
				if (getMethod is not null && DmdMemberInfoEqualityComparer.DefaultMember.Equals((DmdMethodBase)getMethod, getter))
					return property;
			}
			return null;
		}

		static bool IsDeclaredInTypeHierarchy(DmdMethodBase frameMethod, DmdType? declaringType) {
			if (declaringType is null)
				return false;
			for (var type = frameMethod.ReflectedType ?? frameMethod.DeclaringType; type is not null; type = type.BaseType) {
				if (type == declaringType)
					return true;
			}
			return false;
		}

		DbgEngineValueNode CreateInternalErrorNode(DbgEvaluationInfo evalInfo, string errorMessage) =>
			valueNodeFactory.CreateError(evalInfo, new DbgDotNetText(new DbgDotNetTextPart(DbgTextColor.Text, "<error>")), errorMessage, "<internal.error>", false);

		static DbgTextColor GetFieldColor(DmdFieldInfo field) {
			if (field.ReflectedType is not null && field.ReflectedType.IsEnum)
				return DbgTextColor.EnumField;
			if (field.IsLiteral)
				return DbgTextColor.LiteralField;
			if (field.IsStatic)
				return DbgTextColor.StaticField;
			return DbgTextColor.InstanceField;
		}

		static string GetFieldImageName(DmdFieldInfo field) {
			if (field.IsPrivate)
				return PredefinedDbgValueNodeImageNames.FieldPrivate;
			if (field.IsPublic)
				return PredefinedDbgValueNodeImageNames.FieldPublic;
			if (field.IsFamily)
				return PredefinedDbgValueNodeImageNames.FieldFamily;
			if (field.IsAssembly)
				return PredefinedDbgValueNodeImageNames.FieldAssembly;
			if (field.IsFamilyAndAssembly)
				return PredefinedDbgValueNodeImageNames.FieldFamilyAndAssembly;
			if (field.IsFamilyOrAssembly)
				return PredefinedDbgValueNodeImageNames.FieldFamilyOrAssembly;
			if (field.IsPrivateScope)
				return PredefinedDbgValueNodeImageNames.FieldCompilerControlled;
			return PredefinedDbgValueNodeImageNames.Field;
		}
	}
}
