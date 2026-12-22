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
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace dnSpy.Avalonia.SmokeTest {
	// The program that TestDebugger debugs, it's this assembly started with '-debuggee'
	public static class Debuggee {
		public sealed class Person {
			public string Name;
			public int Age { get; set; }
			public Person(string name, int age) {
				Name = name;
				Age = age;
			}
		}

		public const int ExitCode = 41;

		public static int Run(string[] args) {
			Console.WriteLine("debuggee: started");
			if (args.Contains("-wait")) {
				Wait();
				return ExitCode;
			}
			int result = Calculate(new Person("dnSpy", 40), Enumerable.Range(1, 3).ToList());
			Console.WriteLine("debuggee: calculated " + result);
			result += CalculateAsync(result).Result;
			Console.WriteLine("debuggee: async " + result);
			CallGeneratedCode(result);
			Throw();
			return ExitCode;
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		public static void Wait() {
			for (int i = 0; i < 600; i++)
				Thread.Sleep(100);
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		public static int Calculate(Person person, List<int> numbers) {
			int sum = 0;
			foreach (int number in numbers)
				sum += number;
			int total = Add(sum, person.Age);
			// Use it more than once so it's still a local in the decompiled code
			numbers.Add(total);
			person.Age = total;
			return total;
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		public static int Add(int a, int b) {
			int result = a + b;
			return result;
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		public static async Task<int> CalculateAsync(int value) {
			await Task.Yield();
			Console.WriteLine("debuggee: in async method " + value);
			return value * 2;
		}

		// Calls a method in an assembly that only exists in memory
		static void CallGeneratedCode(int value) {
			var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("GeneratedAssembly"), AssemblyBuilderAccess.Run);
			var type = assembly.DefineDynamicModule("GeneratedModule").DefineType("GeneratedType", TypeAttributes.Public);
			var method = type.DefineMethod("GeneratedMethod", MethodAttributes.Public | MethodAttributes.Static, typeof(int), new[] { typeof(int) });
			var il = method.GetILGenerator();
			il.Emit(OpCodes.Ldarg_0);
			il.Emit(OpCodes.Call, typeof(Debuggee).GetMethod(nameof(CalledByGeneratedCode))!);
			il.Emit(OpCodes.Ret);
			type.CreateType().GetMethod("GeneratedMethod")!.Invoke(null, new object[] { value });
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		public static int CalledByGeneratedCode(int value) {
			Console.WriteLine("debuggee: called by generated code " + value);
			return value;
		}

		static void Throw() {
			try {
				throw new InvalidOperationException("Test exception");
			}
			catch (InvalidOperationException) {
				Console.WriteLine("debuggee: caught");
			}
		}
	}
}
