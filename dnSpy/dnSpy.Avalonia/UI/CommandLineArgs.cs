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
using System.Globalization;
using dnSpy.Search;

namespace dnSpy.Avalonia.UI {
	// The options have the same names as the WPF app's
	sealed class CommandLineArgs {
		public const string Help = @"Usage: dnSpy.Avalonia [options] [files]

  --select <member>       select a member: a metadata token (0x06001234) or an XML doc ID (T:System.String, N:System)
  --new-tab               show the file or the member in a new tab
  --search <text>         search for text
  --search-for <type>     what to search for, eg. type, method, field, literal, any
  --search-in <location>  where to search: all, selected, same-dir or selected-type
  -l, --language <name>   decompiler language, eg. C#, IL or a language GUID
  --theme <name>          system, dark or light
  --full-screen           show the window in full screen
  --no-load-files         don't load the files and tabs that were open the last time
  -p, --pid <id>          attach to a process
  -pn, --process-name <name>
                          attach to the process with this name, * and ? are wildcards
  --settings-file <file>  read and write this settings file instead of the default one
  --culture <name>        language of the texts that are translated, eg. de or fr
  --extension-directory <dir>
                          also load the extensions in this directory
  -h, --help              show this text
  --                      the rest of the arguments are files
";

		public List<string> Filenames { get; } = new List<string>();
		public string? SelectMember { get; private set; }
		public bool NewTab { get; private set; }
		public string? SearchText { get; private set; }
		public SearchType? SearchType { get; private set; }
		public SearchLocation? SearchLocation { get; private set; }
		public string? Language { get; private set; }
		public string? Theme { get; private set; }
		public bool FullScreen { get; private set; }
		public bool LoadFiles { get; private set; } = true;
		public int? ProcessId { get; private set; }
		public string? ProcessName { get; private set; }
		public string? SettingsFilename { get; private set; }
		public CultureInfo? Culture { get; private set; }
		public string? ExtensionDirectory { get; private set; }
		public bool ShowHelp { get; private set; }
		// Null if the arguments are valid
		public string? Error { get; private set; }

		public CommandLineArgs(string[] args) {
			for (int i = 0; i < args.Length; i++) {
				var arg = args[i];
				string? Next() {
					if (i + 1 < args.Length)
						return args[++i];
					Error = $"{arg}: missing value";
					return null;
				}
				switch (arg) {
				case "--":
					Filenames.AddRange(args.AsSpan(i + 1).ToArray());
					return;
				case "--select": SelectMember = Next(); break;
				case "--new-tab": NewTab = true; break;
				case "--search": SearchText = Next(); break;
				case "--search-for":
					if (Next() is string searchFor && (SearchType = SearchCommandLineArgs.GetSearchType(searchFor)) is null)
						Error = $"{arg}: unknown type: {searchFor}";
					break;
				case "--search-in":
					if (Next() is string searchIn && (SearchLocation = SearchCommandLineArgs.GetSearchLocation(searchIn)) is null)
						Error = $"{arg}: unknown location: {searchIn}";
					break;
				case "-pn" or "--process-name": ProcessName = Next(); break;
				case "--settings-file": SettingsFilename = GetFullPath(arg, Next()); break;
				case "--extension-directory": ExtensionDirectory = GetFullPath(arg, Next()); break;
				case "--culture":
					if (Next() is string culture) {
						try {
							// Unknown names don't throw on all platforms
							Culture = CultureInfo.GetCultureInfo(culture, predefinedOnly: true);
						}
						catch (CultureNotFoundException) {
							Error = $"{arg}: unknown language: {culture}";
						}
					}
					break;
				case "-l" or "--language": Language = Next(); break;
				case "--theme":
					Theme = Next()?.ToLowerInvariant() switch {
						"dark" => "Dark",
						"light" => "Light",
						"system" => "System",
						null => null,
						_ => SetError($"{arg}: unknown theme"),
					};
					break;
				case "--full-screen": FullScreen = true; break;
				case "--no-load-files" or "--dont-load-files": LoadFiles = false; break;
				case "-p" or "--pid":
					if (Next() is string text) {
						if (TryParse(text, out int pid))
							ProcessId = pid;
						else
							Error = $"{arg}: invalid process ID";
					}
					break;
				case "-h" or "--help": ShowHelp = true; break;
				default:
					if (arg.StartsWith('-') && arg.Length > 1 && !System.IO.File.Exists(arg))
						Error = $"Unknown option: {arg}";
					else
						Filenames.Add(arg);
					break;
				}
			}
		}

		string? GetFullPath(string arg, string? path) {
			if (path is null)
				return null;
			try {
				return System.IO.Path.GetFullPath(path);
			}
			catch (ArgumentException) {
				return SetError($"{arg}: invalid path");
			}
		}

		string? SetError(string message) {
			Error = message;
			return null;
		}

		static bool TryParse(string text, out int value) => text.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ?
			int.TryParse(text.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value) :
			int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
	}
}
