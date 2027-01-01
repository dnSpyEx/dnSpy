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
using System.Threading;
using dndbg.COM.CorDebug;
using dndbg.Engine;
using dnSpy.Contracts.Debugger;
using dnSpy.Contracts.Debugger.Engine;
using dnSpy.Debugger.DotNet.Metadata;

namespace dnSpy.Debugger.DotNet.CorDebug.Impl {
	// Ferrite (the engine Rust's server runs on): hides the time the process spends paused in the debugger.
	//
	// While .NET code is paused, native threads keep running, so RakNet keeps the client connected and queues
	// its packets. On resume (1) the game's real-time clocks jump by the pause and (2) the whole backlog is
	// handled in a burst, which trips the packet flood kicks. So when the process resumes:
	//	- the start timestamps of Ferrite's real-time clocks (Ferrite.Time, EngineHost, Network.TimeEx) move
	//	  forward by the paused time, as if the pause never happened. All of them count Stopwatch/QPC ticks,
	//	  which are the same in this process.
	//	- after a long pause the packet flood limits are raised for a few seconds while the backlog drains,
	//	  then the debugger stops the process for a moment and puts the original limits back.
	abstract partial class DbgEngineImpl {
		static readonly long minPauseToCompensate = Stopwatch.Frequency / 10;	// 100ms
		static readonly long minPauseToRelaxFloodLimits = Stopwatch.Frequency * 2;
		static readonly TimeSpan floodLimitsRelaxedTime = TimeSpan.FromSeconds(10);

		readonly Dictionary<string, (DnModule dnModule, DmdModule reflectionModule)> ferriteModules = new Dictionary<string, (DnModule, DmdModule)>(StringComparer.Ordinal);
		long pauseStartTimestamp;
		// ICorDebug values are only valid until the process runs again, so save how to find each field
		List<(Func<CorValue?> getValue, byte[] original)>? relaxedFloodLimits;
		Timer? restoreFloodLimitsTimer;
		int floodLimitsGeneration;

		static readonly string[] ferriteModuleNames = new[] { "Ferrite.Host", "Facepunch.Network", "Assembly-CSharp", "System.Private.CoreLib" };

		void OnModuleAddedForFerritePauses_CorDebug(DnModule dnModule, DmdModule reflectionModule) {
			debuggerThread.VerifyAccess();
			var name = reflectionModule.Assembly.GetName().Name;
			if (name is null || Array.IndexOf(ferriteModuleNames, name) < 0)
				return;
			ferriteModules[name] = (dnModule, reflectionModule);
		}

		bool IsFerriteProcess => ferriteModules.ContainsKey("Ferrite.Host");

		void OnPausedForFerritePauses_CorDebug() {
			debuggerThread.VerifyAccess();
			if (pauseStartTimestamp == 0 && !dnDebugger.IsEvaluating)
				pauseStartTimestamp = Stopwatch.GetTimestamp();
		}

		// Called while the process is still paused, right before it's resumed (continue, step, detach)
		void OnResumingForFerritePauses_CorDebug() {
			debuggerThread.VerifyAccess();
			if (dnDebugger.IsEvaluating)
				return;
			long start = pauseStartTimestamp;
			pauseStartTimestamp = 0;
			if (start == 0 || !IsFerriteProcess || !debuggerSettings.CompensateFerritePauses)
				return;
			long paused = Stopwatch.GetTimestamp() - start;
			if (paused < minPauseToCompensate)
				return;
			double seconds = (double)paused / Stopwatch.Frequency;
			try {
				int shifted = ShiftFerriteClocks_CorDebug(paused);
				var msg = $"Ferrite: hid the {seconds:0.0} s pause from {shifted} game clock(s)";
				if (paused >= minPauseToRelaxFloodLimits) {
					int relaxed = RelaxFloodLimits_CorDebug();
					msg += $", packet flood limits ({relaxed}) relaxed for {floodLimitsRelaxedTime.TotalSeconds:0} s while the network backlog drains";
				}
				WriteFerriteMessage(msg);
			}
			catch (Exception ex) {
				WriteFerriteMessage("Ferrite: couldn't hide the pause from the game: " + ex.Message);
			}
		}

		void WriteFerriteMessage(string message) =>
			SendMessage(new DbgMessageAsyncProgramMessage(AsyncProgramMessageSource.Other, message + Environment.NewLine));

		int ShiftFerriteClocks_CorDebug(long ticks) {
			int count = 0;
			if (ferriteModules.TryGetValue("Ferrite.Host", out var host)) {
				// Ferrite.Time.realtimeSinceStartup, unscaledTime: measured from Time.Start
				var start = host.reflectionModule.GetType("Ferrite.Time")?.GetNestedType("Start", DmdBindingFlags.NonPublic | DmdBindingFlags.Public);
				if (start is not null) {
					var raw = GetStaticFieldValue_CorDebug(host.dnModule, start, "Raw");
					// Raw is -1 when the game runs on a test clock instead of the real one
					if (raw is not null && ReadInt64(raw) is long rawValue && rawValue >= 0) {
						if (AddToInt64(raw, ticks) & AddToInt64(GetStaticFieldValue_CorDebug(host.dnModule, start, "Timestamp"), ticks))
							count++;
					}
				}
				// EngineHost: uptime, frame interval stats and the next frame's deadline
				var engineHostType = host.reflectionModule.GetType("Ferrite.Host.EngineHost");
				if (engineHostType is not null) {
					var engineHost = Dereference(GetStaticFieldValue_CorDebug(host.dnModule, engineHostType, "_current"));
					if (engineHost is not null) {
						bool ok = true;
						foreach (var name in new[] { "_realStart", "_lastFrameRealStart", "_nextFrameDeadline" })
							ok &= AddToInt64(GetInstanceFieldValue_CorDebug(host.dnModule, engineHostType, engineHost, name), ticks);
						if (ok)
							count++;
					}
				}
			}

			// Network.TimeEx.realtimeSinceStartup (Facepunch.Network): packet rate counters, connection times
			if (ferriteModules.TryGetValue("Facepunch.Network", out var net) && ferriteModules.TryGetValue("System.Private.CoreLib", out var corlib)) {
				var timeEx = net.reflectionModule.GetType("Network.TimeEx");
				var stopwatchType = corlib.reflectionModule.GetType("System.Diagnostics.Stopwatch");
				if (timeEx is not null && stopwatchType is not null) {
					var stopwatch = Dereference(GetStaticFieldValue_CorDebug(net.dnModule, timeEx, "stopwatch"));
					if (stopwatch is not null) {
						var isRunning = GetInstanceFieldValue_CorDebug(corlib.dnModule, stopwatchType, stopwatch, "_isRunning")?.ReadGenericValue();
						if (isRunning is not null && isRunning.Length == 1 && isRunning[0] != 0 &&
							AddToInt64(GetInstanceFieldValue_CorDebug(corlib.dnModule, stopwatchType, stopwatch, "_startTimeStamp"), ticks))
							count++;
					}
				}
			}
			return count;
		}

		int RelaxFloodLimits_CorDebug() {
			int count = 0;
			var limits = new List<Func<CorValue?>>();
			if (ferriteModules.TryGetValue("Facepunch.Network", out var net)) {
				var server = net.reflectionModule.GetType("Network.Server");
				if (server is not null)
					limits.Add(() => GetStaticFieldValue_CorDebug(net.dnModule, server, "MaxPacketsPerSecond"));
			}
			if (ferriteModules.TryGetValue("Assembly-CSharp", out var game)) {
				var serverConVars = game.reflectionModule.GetType("ConVar.Server");
				if (serverConVars is not null) {
					foreach (var field in serverConVars.DeclaredFields) {
						if (field.IsStatic && field.Name.StartsWith("maxpacketspersecond", StringComparison.Ordinal)) {
							var name = field.Name;
							limits.Add(() => GetStaticFieldValue_CorDebug(game.dnModule, serverConVars, name));
						}
					}
				}
			}

			// Keep the first saved values if it's paused again before they're restored
			bool save = relaxedFloodLimits is null;
			if (save)
				relaxedFloodLimits = new List<(Func<CorValue?>, byte[])>();
			foreach (var getLimit in limits) {
				var limit = getLimit();
				var original = limit?.ReadGenericValue();
				if (original is null || (original.Length != 4 && original.Length != 8))
					continue;
				if (save)
					relaxedFloodLimits!.Add((getLimit, original));
				var max = new byte[original.Length];
				for (int i = 0; i < max.Length; i++)
					max[i] = 0xFF;
				max[max.Length - 1] = 0x7F;	// int.MaxValue / long.MaxValue
				if (limit!.WriteGenericValue(max, dnDebugger.Processes.Length > 0 ? dnDebugger.Processes[0].CorProcess : null) >= 0)
					count++;
			}

			int generation = ++floodLimitsGeneration;
			restoreFloodLimitsTimer?.Dispose();
			restoreFloodLimitsTimer = new Timer(_ => CorDebugThread(() => {
				if (generation == floodLimitsGeneration)
					RestoreFloodLimits_CorDebug(stopProcess: true);
			}), null, floodLimitsRelaxedTime, Timeout.InfiniteTimeSpan);
			return count;
		}

		void RestoreFloodLimits_CorDebug(bool stopProcess) {
			debuggerThread.VerifyAccess();
			restoreFloodLimitsTimer?.Dispose();
			restoreFloodLimitsTimer = null;
			var saved = relaxedFloodLimits;
			relaxedFloodLimits = null;
			if (saved is null || saved.Count == 0)
				return;
			if (dnDebugger.ProcessState == DebuggerProcessState.Terminated || dnDebugger.Processes.Length == 0)
				return;
			var process = dnDebugger.Processes[0].CorProcess;

			// Values can only be written while the process is stopped. If it's running, stop it for a moment
			// without telling anyone; the user never sees this pause.
			bool stopped = false;
			if (stopProcess && dnDebugger.ProcessState == DebuggerProcessState.Running) {
				if (process.RawObject.Stop(uint.MaxValue) < 0)
					return;
				stopped = true;
			}
			int count = 0;
			try {
				foreach (var (getValue, original) in saved) {
					if (getValue()?.WriteGenericValue(original, process) >= 0)
						count++;
				}
			}
			finally {
				if (stopped)
					process.RawObject.Continue(0);
			}
			WriteFerriteMessage($"Ferrite: packet flood limits restored ({count}/{saved.Count})");
		}

		CorValue? GetStaticFieldValue_CorDebug(DnModule module, DmdType type, string fieldName) {
			var field = type.GetField(fieldName, DmdBindingFlags.Static | DmdBindingFlags.Public | DmdBindingFlags.NonPublic | DmdBindingFlags.DeclaredOnly);
			if (field is null)
				return null;
			var cls = module.CorModule.GetClassFromToken((uint)type.MetadataToken);
			var corType = cls?.GetParameterizedType(type.IsValueType ? CorElementType.ValueType : CorElementType.Class);
			return corType?.GetStaticFieldValue((uint)field.MetadataToken, null!, out _);
		}

		static CorValue? GetInstanceFieldValue_CorDebug(DnModule module, DmdType type, CorValue obj, string fieldName) {
			var field = type.GetField(fieldName, DmdBindingFlags.Instance | DmdBindingFlags.Public | DmdBindingFlags.NonPublic | DmdBindingFlags.DeclaredOnly);
			if (field is null)
				return null;
			var cls = module.CorModule.GetClassFromToken((uint)type.MetadataToken);
			return obj.GetFieldValue(cls, (uint)field.MetadataToken);
		}

		static CorValue? Dereference(CorValue? value) {
			if (value is null)
				return null;
			if (value.IsReference) {
				if (value.IsNull)
					return null;
				return value.GetDereferencedValue(out _);
			}
			return value;
		}

		static long? ReadInt64(CorValue? value) {
			var data = value?.ReadGenericValue();
			return data is not null && data.Length == 8 ? BitConverter.ToInt64(data, 0) : null;
		}

		bool AddToInt64(CorValue? value, long ticks) {
			if (ReadInt64(value) is not long current)
				return false;
			return value!.WriteGenericValue(BitConverter.GetBytes(current + ticks), dnDebugger.Processes.Length > 0 ? dnDebugger.Processes[0].CorProcess : null) >= 0;
		}
	}
}
