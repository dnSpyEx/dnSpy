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
using System.Runtime.CompilerServices;

namespace dnSpy.Debugger.DotNet.CorDebug.SmokeTest {
	// The program that DbgSessionTest debugs. It's also compiled for Mono (see DbgSessionTest) so it can't use
	// anything that's not in the .NET Framework.
	public static class EvalDebuggee {
		public sealed class Person {
			public string Name;
			public int Age { get; set; }
			public Person(string name, int age) {
				Name = name;
				Age = age;
			}
			public int AgeIn(int years) { return Age + years; }
		}

		public const int ExitCode = 39;

		public static int Main() {
			Console.WriteLine("evaluee: started");
			int result = Calculate(new Person("dnSpy", 40), new List<int> { 1, 2, 3 });
			Console.WriteLine("evaluee: done " + result);
			return ExitCode;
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
	}
}
