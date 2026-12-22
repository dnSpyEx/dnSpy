# dnSpyEx

dnSpyEx is an unofficial continuation of the [dnSpy](https://github.com/dnSpy/dnSpy) project which is a debugger and .NET assembly editor. You can use it to edit and debug assemblies even if you don't have any source code available. Main features:

- Debug .NET and Unity assemblies
- Edit .NET and Unity assemblies
- Light and dark themes

See below for more features

![debug-animated](images/debug-animated.gif)

![edit-code-animated](images/edit-code-animated.gif)

## Binaries

Latest stable release: https://github.com/dnSpyEx/dnSpy/releases

If you like living on the edge you can use the latest "beta" builds from:
[![](https://github.com/dnSpyEx/dnSpy/workflows/GitHub%20CI/badge.svg)](https://github.com/dnSpyEx/dnSpy/actions)

## Building

```PS
git clone --recursive https://github.com/dnSpyEx/dnSpy.git
cd dnSpy
# or dotnet build
./build.ps1 -NoMsbuild
```

The `ICSharpCode.Decompiler` submodule points at a fork with a local decompiler fix (null comparisons of types with user-defined `==`/`!=`). In a clone made before that change, update the submodule URL:

```sh
git submodule sync Extensions/ILSpy.Decompiler/ICSharpCode.Decompiler
git submodule update --init Extensions/ILSpy.Decompiler/ICSharpCode.Decompiler
```

### Linux / macOS

The GUI requires Windows (see [Running the GUI with Wine](#running-the-gui-with-wine) and the [cross-platform GUI preview](#cross-platform-gui-preview)), but the command line decompiler (`dnSpy.Console`) also targets `net10.0` and runs on Windows, Linux and macOS. You need the .NET 10 SDK.

```sh
git clone --recursive https://github.com/dnSpyEx/dnSpy.git
cd dnSpy
./build.sh
dnSpy/dnSpy/bin/Release/net10.0/dnSpy.Console -o out MyApp.dll
```

`./build.sh` builds a framework dependent `dnSpy.Console` that needs the .NET 10 runtime. If that runtime isn't in your default .NET install (eg. you installed the SDK to `~/.dotnet`), run it with `DOTNET_ROOT` pointing at that install.

To get a self-contained build that runs without .NET installed, publish it for one or more [runtime identifiers](https://learn.microsoft.com/dotnet/core/rid-catalog). With no runtime identifier it publishes for the current OS and architecture.

```sh
./build.sh publish                      # current OS/arch, eg. linux-x64
./build.sh publish linux-arm64 osx-arm64 win-x64
dnSpy/dnSpy/bin/Release/net10.0/linux-x64/publish/dnSpy.Console -o out MyApp.dll
```

On Windows use `./build.ps1 console -Rid win-x64,win-arm64`. Publish `osx-*` on macOS, the SDK can only sign the executable there and macOS on Apple silicon won't run unsigned executables. On Linux the self-contained build needs `libstdc++` and ICU (eg. `apk add libstdc++ icu-libs` on Alpine, use the `linux-musl-*` runtime identifiers there). The CI uploads self-contained builds as `dnSpy-console-<rid>` artifacts, and a framework dependent build as `dnSpy-console-net`.

`./build.sh all` builds the whole solution, including the Windows-only GUI targets (they compile on Linux but don't run there).

Decompiling BAML to XAML needs the WPF assemblies (`PresentationFramework`, `PresentationCore`, `WindowsBase`), which aren't installed on Linux or macOS. `dnSpy.Console` finds their reference assemblies automatically in the .NET SDK's `packs/Microsoft.WindowsDesktop.App.Ref` folder or the NuGet cache (`microsoft.windowsdesktop.app.ref`, and `microsoft.netframework.referenceassemblies.net4*` for .NET Framework assemblies), which are there after building dnSpy. It also resolves the installed .NET runtime assemblies. If they're somewhere else, use `--asm-path`:

```sh
refs=~/.nuget/packages/microsoft.netframework.referenceassemblies.net48/1.0.3/build/.NETFramework/v4.8
dnSpy/dnSpy/bin/Release/net10.0/dnSpy.Console --asm-path "$refs:$refs/Facades" -o out MyWpfApp.dll
```

To work in JetBrains Rider, open `dnSpy.slnx` and use the shared `dnSpy.Console (net10.0)` run configuration. If Rider picks up an older SDK, point *Settings | Build, Execution, Deployment | Toolset and Build | .NET CLI executable path* at a .NET 10 `dotnet`.

### Cross-platform GUI (preview)

`dnSpy.Avalonia` is an early [Avalonia](https://avaloniaui.net/) port of the GUI that runs on Windows, Linux and macOS. Open assemblies (File menu, command line or drag and drop), browse the assembly tree and read the decompiled code in any of the decompiler languages, in several tabs. Click a reference to go to its definition, `Alt+Left` / `Alt+Right` go back and forward. It has search, the analyzer, the hex editor, extensions and most of the editing features: edit code with C#/VB, the assembly/type/member and IL dialogs, and resources, including images, serialized `System.Drawing.Bitmap`/`Icon` and `ImageListStreamer` resources. Save Module and Save All have the WPF GUI's options dialogs, and resources can be saved to files. It can debug .NET and Mono programs, see [Cross-platform debugger](#cross-platform-debugger-preview). It remembers the open assemblies in the same settings file as the WPF GUI, and the open tabs.

- File: export to a Visual Studio project, assembly lists, open an assembly of an installed .NET runtime
- Edit: find in the code (`Ctrl+F`), go to a line (`Ctrl+G`) or metadata token (`Ctrl+D`)
- View: options (fonts, theme, decompiler), all strings in the selected modules, and C# Interactive (`Ctrl+Alt+N`), which runs C# scripts that can use the loaded assemblies (see `IScriptGlobals` in `dnSpy.Contracts.Avalonia`)
- Hex editor: find bytes (`Ctrl+F`, `??` matches any byte), the PE or .NET metadata structure at the caret, `F12` goes to the code and `Ctrl+F12` follows a metadata reference. Right click for more commands.

`dnSpy.Avalonia --help` lists the command line options, eg. `--select T:MyApp.Program MyApp.dll`.

```sh
./build.sh avalonia
dnSpy/dnSpy/bin/Release/net10.0/dnSpy.Avalonia MyApp.dll
./build.sh avalonia-publish             # self-contained, eg. dnSpy/dnSpy/bin/Release/net10.0/linux-x64/publish/dnSpy.Avalonia
```

`dnSpy.Avalonia` loads its own extensions, not the WPF ones (`*.x.dll`). An extension is a `net10.0` class library whose filename ends in `.ax.dll` (eg. `<AssemblyName>MyExtension.ax</AssemblyName>`) that doesn't reference WPF or `dnSpy.Contracts.DnSpy`. Put it (and its dependencies that aren't in the app dir) in the app dir's `Extensions` dir or a subdir of it, or in the user's `Extensions` dir (eg. `~/.config/dnSpy/Extensions` on Linux). It can export the UI-independent MEF parts from `dnSpy.Contracts.DnSpy.Core` / `dnSpy.Contracts.Logic` (eg. `IDecompilerCreator`, `IDsDocumentProvider`, `IExtension`, `IAutoLoaded`, settings) and add commands to the main menu and the tree view / code viewer context menus with `[ExportMenuCommand]` and `IMenuCommand` from `dnSpy.Contracts.Avalonia`. Extensions that fail to load are listed in a message box and on stderr. See [Example3.Avalonia.Extension](Extensions/Examples/Example3.Avalonia.Extension); `./build.sh avalonia` builds it into `dnSpy/dnSpy/bin/Release/net10.0/Extensions`.

### Cross-platform debugger (preview)

`dnSpy.Avalonia` can debug .NET programs, and Mono programs if Mono is installed. Select the program's assembly and press `F5` to start it, or use Debug > Attach to Process to debug a running .NET program. The keyboard shortcuts are the same as in the WPF GUI: `F9` toggles a breakpoint (or click the margin to the left of the code), `F10` / `F11` / `Shift+F11` step and `Ctrl+Shift+F10` sets the next statement. The Debug > Windows menu has the breakpoints, module breakpoints, locals, watch, memory, call stack, threads, modules, processes, exception settings and output windows, and `Ctrl+Alt+D` shows the disassembly of the current method. C# and VB expressions can be used in the Watch window and in breakpoint conditions, and modules that only exist in memory can be decompiled. Right click a variable to create an object ID or to show it in a memory window.

Bookmarks (View > Bookmarks) work without the debugger: `Ctrl+K, Ctrl+K` adds or removes one, `Ctrl+K, Ctrl+N` and `Ctrl+K, Ctrl+P` go to the next and previous one.

It has been tested on Linux x64. macOS and Unity games haven't been tested, see [TODO.md](TODO.md) for the current status. If you can't attach to a program on Linux, check `/proc/sys/kernel/yama/ptrace_scope`: you can only debug programs started by the same user, and some distributions also only allow it for child processes.

The engine is split from the WPF UI into the `dnSpy.Debugger*.Core` projects and `dnSpy.Roslyn.Core`, which also target `net10.0`. On `net10.0` the CorDebug COM interfaces use source generated COM (`[GeneratedComInterface]`) instead of `[ComImport]`, and .NET programs are launched on Linux and macOS through dbgshim. The engine (`DbgManager`) also runs without a UI:

```sh
./build.sh debugger-test
```

This launches .NET programs under the debugger, attaches to a running program, hits breakpoints, steps and evaluates C# expressions. Set `DNSPY_TEST_MONO` to the path of a `mono` executable to also test the Mono engine. CI runs it too, without Mono.

### Running the GUI with Wine

The GUI is WPF and only runs on Windows, but it can be run on Linux and macOS with [Wine](https://www.winehq.org/). This isn't officially supported and hasn't been tested much, expect rendering glitches.

- Use the self-contained `dnSpy-net-win64` build, it doesn't need .NET to be installed in the Wine prefix. The `dnSpy-netframework` build needs .NET Framework 4.8 (`winetricks -q dotnet48`) and replaces Wine Mono.
- Use a 64-bit prefix and a recent Wine version.
- Install the core fonts if text is missing or looks wrong: `winetricks -q corefonts`
- If windows are black or don't redraw, disable WPF hardware acceleration:

  ```sh
  wine reg add 'HKCU\Software\Microsoft\Avalon.Graphics' /v DisableHWAcceleration /t REG_DWORD /d 1 /f
  ```

- Debugging .NET programs depends on Windows debugging APIs and is unlikely to work under Wine.

If you only need to decompile, prefer the native `dnSpy.Console` builds above.

To debug Unity games, you need this repo too: https://github.com/dnSpyEx/dnSpy-Unity-mono

# Debugger

- Debug .NET Framework, .NET and Unity game assemblies, no source code required
- Set breakpoints and step into any assembly
- Locals, watch, autos windows
- Variables windows support saving variables (eg. decrypted byte arrays) to disk or view them in the hex editor (memory window)
- Object IDs
- Multiple processes can be debugged at the same time
- Break on module load
- Tracepoints and conditional breakpoints
- Export/import breakpoints and tracepoints
- Optional Just My Code (JMC) stepping filters for system libraries
- Call stack, threads, modules, processes windows
- Break on thrown exceptions (1st chance)
- Variables windows support evaluating C# / Visual Basic expressions
- Dynamic modules can be debugged (but not dynamic methods due to CLR limitations)
- Output window logs various debugging events, and it shows timestamps by default :)
- Assemblies that decrypt themselves at runtime can be debugged, dnSpy will use the in-memory image. You can also force dnSpy to always use in-memory images instead of disk files.
- Bypasses for common debugger detection techniques
- Public API, you can write an extension or use the C# Interactive window to control the debugger

# Assembly Editor

- All metadata can be edited
- Edit methods and classes in C# or Visual Basic with IntelliSense, no source code required
- Add new methods, classes or members in C# or Visual Basic
- IL editor for low-level IL method body editing
- Low-level metadata tables can be edited. This uses the hex editor internally.

# Hex Editor

- Click on an address in the decompiled code to go to its IL code in the hex editor
- The reverse of the above, press F12 in an IL body in the hex editor to go to the decompiled code or other high-level representation of the bits. It's great to find out which statement a patch modified.
- Highlights .NET metadata structures and PE structures
- Tooltips show more info about the selected .NET metadata / PE field
- Go to position, file, RVA
- Go to .NET metadata token, method body, #Blob / #Strings / #US heap offset or #GUID heap index
- Follow references (Ctrl+F12)

# Other

- BAML decompiler and disassembler
- Blue, light and dark themes (and a dark high contrast theme)
- Bookmarks
- C# Interactive window can be used to script dnSpy
- Search assemblies for classes, methods, strings, etc
- Analyze class and method usage, find callers, etc
- Multiple tabs and tab groups
- References are highlighted, use Tab / Shift+Tab to move to the next reference
- Go to the entry point and module initializer commands
- Go to metadata token or metadata row commands
- Code tooltips (C# and Visual Basic)
- Export to project

# List of other open source libraries used by dnSpy

- [ILSpy decompiler engine](https://github.com/icsharpcode/ILSpy) (C# and Visual Basic decompilers)
- [Roslyn](https://github.com/dotnet/roslyn) (C# and Visual Basic compilers)
- [dnlib](https://github.com/0xd4d/dnlib) (.NET metadata reader/writer which can also read obfuscated assemblies)
- [VS MEF](https://github.com/microsoft/vs-mef) (Faster MEF equals faster startup)
- [ClrMD](https://github.com/microsoft/clrmd) (Access to lower level debugging info not provided by the CorDebug API)
- [Iced](https://github.com/icedland/iced) (x86/x64 disassembler)
- [Newtonsoft.Json](https://github.com/JamesNK/Newtonsoft.Json) (JSON serializer & deserializer)
- [NuGet.Configuration](https://github.com/NuGet/NuGet.Client) (NuGet configuration file reader)

# Translating dnSpy

[Click here](https://crowdin.com/project/dnspy) if you want to help with translating dnSpy to your native language.

# Wiki

See the [Wiki](https://github.com/dnSpyEx/dnSpy/wiki) for build instructions and other documentation.

# License

dnSpy is licensed under [GPLv3](dnSpy/dnSpy/LicenseInfo/GPLv3.txt).

# [Credits](dnSpy/dnSpy/LicenseInfo/CREDITS.txt)
