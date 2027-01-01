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
using System.Text;
using dndbg.Engine;
using dnlib.DotNet.Emit;
using ILCode = dnlib.DotNet.Emit.Code;
using dnSpy.Contracts.App;
using dnSpy.Contracts.Debugger;
using dnSpy.Contracts.Debugger.Engine;
using dnSpy.Debugger.DotNet.CorDebug.Properties;
using dnSpy.Debugger.DotNet.Metadata;

namespace dnSpy.Debugger.DotNet.CorDebug.Impl {
	// Breaks before Environment.FailFast() / Environment.Exit() end the process, and lets the user
	// return from the current (void) method without running the rest of it, eg. to skip the exit.
	abstract partial class DbgEngineImpl {
		const string SkipRestOfMethodCommandName = "Debug > Skip Rest of Method (Return)";
		readonly List<DnILCodeBreakpoint> exitCallBreakpoints = new List<DnILCodeBreakpoint>();

		void CreateExitCallBreakpoints_CorDebug(DnModule module, DmdModule reflectionModule) {
			debuggerThread.VerifyAccess();
			if (!debuggerSettings.BreakOnFailFastAndExit)
				return;
			var type = reflectionModule.GetType("System.Environment");
			if (type is null)
				return;
			foreach (var method in type.DeclaredMethods) {
				// Only the entry points (public/internal), not the private helpers they call, so each call breaks once
				if (!method.IsStatic || method.IsPrivate)
					continue;
				if (method.Name != "FailFast" && method.Name != "Exit")
					continue;
				// Methods without an IL body (eg. QCalls) can't have IL breakpoints
				if (method.GetMethodBody() is null)
					continue;
				var m = method;
				var bp = dnDebugger.CreateBreakpoint(module.DnModuleId, (uint)method.MetadataToken, 0, ctx => {
					var corThread = ctx.E.CorThread;
					ctx.E.AddPauseState(new ExitCallBreakpointPauseState(corThread, GetExitCallMessage_CorDebug(m, corThread)));
					return false;
				});
				exitCallBreakpoints.Add(bp);
			}
		}

		static string GetExitCallMessage_CorDebug(DmdMethodBase method, CorThread? corThread) {
			var sb = new StringBuilder();
			sb.Append("Paused before System.Environment.");
			sb.Append(method.Name);
			sb.Append('(');
			var parameters = method.GetMethodSignature().GetParameterTypes();
			for (int i = 0; i < parameters.Count; i++) {
				if (i > 0)
					sb.Append(", ");
				sb.Append(parameters[i].Name);
			}
			sb.Append(") ends the process.");

			var detail = TryGetFirstArgument_CorDebug(corThread);
			if (detail is not null) {
				sb.AppendLine();
				sb.Append(method.Name == "Exit" ? "Exit code: " : "Message: ");
				sb.Append(detail);
			}
			sb.AppendLine();
			sb.AppendLine();
			sb.Append($"Use {SkipRestOfMethodCommandName} to return to the caller without exiting, or Continue to let the process end. ");
			sb.Append("Turn this off in Options > Debugger.");
			return sb.ToString();
		}

		static string? TryGetFirstArgument_CorDebug(CorThread? corThread) {
			try {
				var frame = corThread?.ActiveFrame;
				var value = frame?.GetILArgument(0, out _);
				if (value is null)
					return null;
				if (value.IsReference) {
					if (value.IsNull)
						return "null";
					value = value.GetDereferencedValue(out _);
				}
				if (value is null)
					return null;
				if (value.IsString)
					return "\"" + value.String + "\"";
				var data = value.ReadGenericValue();
				if (data is not null && data.Length == 4)
					return BitConverter.ToInt32(data, 0).ToString();
			}
			catch {
			}
			return null;
		}

		void OnExitCallBreakpoint_CorDebug(ExitCallBreakpointPauseState state, DbgThread? thread) {
			debuggerThread.VerifyAccess();
			// Shown in the Output window and pauses the process
			SendMessage(new DbgMessageProgramMessage(state.Message + Environment.NewLine, thread, GetMessageFlags(pause: true)));
			var message = state.Message;
			uiDispatcher.Value.UI(() => MsgBox.Instance.Show(message));
		}

		/// <summary>
		/// Sets the next statement of the top frame of <paramref name="thread"/> to its method's last <c>ret</c>,
		/// so the method returns to its caller without running the rest of its code
		/// </summary>
		internal void SkipRestOfMethod(DbgThread thread) => CorDebugThread(() => SkipRestOfMethod_CorDebug(thread));

		internal bool CanSkipRestOfMethod(DbgThread thread) =>
			InvokeCorDebugThread(() => TryGetSkipRestOfMethodTarget_CorDebug(thread, out _, out _) is null);

		void SkipRestOfMethod_CorDebug(DbgThread thread) {
			debuggerThread.VerifyAccess();
			if (TryGetSkipRestOfMethodTarget_CorDebug(thread, out var corFrame, out uint offset) is string error) {
				SendMessage(new DbgMessageSetIPComplete(thread, framesInvalidated: false, messageFlags: GetMessageFlags(), error: error));
				return;
			}
			bool failed = !corFrame!.SetILFrameIP(offset);
			SendMessage(new DbgMessageSetIPComplete(thread, framesInvalidated: true, messageFlags: GetMessageFlags(), error: failed ? dnSpy_Debugger_DotNet_CorDebug_Resources.Error_CouldNotSetNextStatement : null));
		}

		string? TryGetSkipRestOfMethodTarget_CorDebug(DbgThread thread, out CorFrame? corFrame, out uint offset) {
			debuggerThread.VerifyAccess();
			corFrame = null;
			offset = 0;

			if (dnDebugger.ProcessState != DebuggerProcessState.Paused)
				return "The process isn't paused.";
			if (!TryGetFrame(thread, out var frame))
				return "The current frame isn't a .NET method.";

			var module = TryGetModule(frame.Function?.Module);
			var reflectionModule = (module?.InternalModule as DbgCorDebugInternalModuleImpl)?.ReflectionModule;
			var method = reflectionModule?.ResolveMethod((int)frame.Token, DmdResolveOptions.None);
			if (method is null)
				return "Couldn't find the current method.";
			if (method is DmdMethodInfo methodInfo && methodInfo.ReturnType != methodInfo.AppDomain.System_Void)
				return "Only methods that return void can be skipped: there's no value to return.";

			byte[]? il;
			try {
				il = method.GetMethodBody()?.GetILAsByteArray();
			}
			catch {
				il = null;
			}
			if (il is null)
				return "The current method has no IL body.";
			var retOffset = FindLastReturnOffset(il);
			if (retOffset is null)
				return "The current method has no ret instruction.";
			if (!frame.CanSetILFrameIP(retOffset.Value))
				return "The debugger can't move to the end of this method (it may be optimized code, or the frame is in a try/catch/finally).";

			corFrame = frame;
			offset = retOffset.Value;
			return null;
		}

		/// <summary>
		/// Returns the IL offset of the last <c>ret</c> instruction or null if there's none or the IL is invalid
		/// </summary>
		internal static uint? FindLastReturnOffset(byte[] il) {
			uint? last = null;
			int i = 0;
			while (i < il.Length) {
				int start = i;
				OpCode opCode;
				byte b = il[i++];
				if (b == 0xFE) {
					if (i >= il.Length)
						return last;
					opCode = OpCodes.TwoByteOpCodes[il[i++]];
				}
				else
					opCode = OpCodes.OneByteOpCodes[b];
				if (opCode.Code == ILCode.UNKNOWN1 || opCode.Code == ILCode.UNKNOWN2)
					return last;

				switch (opCode.OperandType) {
				case OperandType.InlineNone:
				case OperandType.InlinePhi:
					break;
				case OperandType.ShortInlineBrTarget:
				case OperandType.ShortInlineI:
				case OperandType.ShortInlineVar:
					i += 1;
					break;
				case OperandType.InlineVar:
					i += 2;
					break;
				case OperandType.InlineBrTarget:
				case OperandType.InlineField:
				case OperandType.InlineI:
				case OperandType.InlineMethod:
				case OperandType.InlineSig:
				case OperandType.InlineString:
				case OperandType.InlineTok:
				case OperandType.InlineType:
				case OperandType.ShortInlineR:
					i += 4;
					break;
				case OperandType.InlineI8:
				case OperandType.InlineR:
					i += 8;
					break;
				case OperandType.InlineSwitch:
					if (i + 4 > il.Length)
						return last;
					uint count = BitConverter.ToUInt32(il, i);
					if (count > (uint)(il.Length - i) / 4)
						return last;
					i += 4 + (int)count * 4;
					break;
				default:
					return last;
				}
				if (i > il.Length)
					return last;
				if (opCode.Code == ILCode.Ret)
					last = (uint)start;
			}
			return last;
		}
	}
}
