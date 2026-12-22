# Cross-platform TODO

Work to make dnSpy run on Linux and macOS: the cross-platform `dnSpy.Console`, the UI-independent `*.Core` projects and the `dnSpy.Avalonia` GUI.

## Done

- [x] Cross-platform `dnSpy.Console` (`net10.0`), self-contained publishing for Linux/macOS/Windows (`./build.sh publish`, `./build.ps1 console`) and CI for each runtime identifier
- [x] BAML/XAML output in the CLI (`dnSpy.BamlDecompiler.Core`)
- [x] UI-independent core extraction, phases 1-5 (contracts, implementations, headless MEF host, decompiler MEF glue, decompiler output)
- [x] Phase 5b: debug info, brace pair, block structure, line separator and reference data without the UI
- [x] Phase 6: UI-free settings contracts moved to `dnSpy.Contracts.DnSpy.Core`
- [x] `dnSpy.Avalonia` browser, code editing, hex editor and most AsmEditor dialogs, with a headless smoke test (`./build.sh avalonia-test`)
- [x] Edit-code compile fix (CS8055, `SourceText` needs an encoding for PDB emit)
- [x] Shared Rider run configurations in `.run/`
- [x] `dnSpy.Avalonia` tabs, search, analyzer and extension loading (`*.ax.dll`, `dnSpy.Contracts.Avalonia` menu commands, `Example3.Avalonia.Extension`)
- [x] `-h`/`--help` option for `dnSpy.Console`, with a string in every resx language
- [x] `dnSpy.Console` finds the WPF reference assemblies and installed .NET runtime assemblies automatically, so BAML doesn't need `--asm-path` on Linux/macOS
- [x] `dnSpy.Avalonia` image, icon and ImageListStreamer resource element dialogs without System.Drawing/WinForms (Skia decodes the images, `ImageListStreamerSerializer` reads and writes comctl32 image lists)
- [x] `dnSpy.Avalonia` Save Resources commands (Save, Raw Save, with or without sub dirs)
- [x] `dnSpy.Avalonia` Save All shows the Save Module dialog (one module) or the Save Modules dialog with each module's options (several modules)
- [x] Decompiler bug: null comparisons of types with user-defined `==`/`!=` (eg. `UTF8String`) decompiled to an ambiguous `utf8 == null` (CS9342). They're now `(object)utf8 == null`.
- [x] `dnSpy.Console` runs on the shared MEF host (no MEF cache, ~0.2-0.4 s slower startup)
- [x] README documents the cross-platform debugger engine and `./build.sh debugger-test`
- [x] Decompiler submodule points at the fork with the null-comparison fix (README explains `git submodule sync` for existing clones)
- [x] Text spans, stage 3: the obsolete VS `Span` members (`TextReference.Span`, `SpanData.Span`, the `Span` constructors and `Find`/`Add`/`ToTextReference` overloads) and the `Microsoft.VisualStudio.Text.Data` reference are gone from `dnSpy.Contracts.DnSpy.Core`. Breaking change for extensions; WPF code converts with `ToVsSpan()`/`ToDsTextSpan()` from `dnSpy.Contracts.DnSpy`.

## Correctness

- [ ] Run the WPF app on Windows. It hasn't been launched since the code moved into the `*.Core` projects (dialogs, XAML resources, `CommandRequery`, bookmarks, disassembly).

## UI-independent core extraction

- The rest of Settings (Groups, HexGroups, Fonts, CodeEditor, Repl) exposes WPF/VS editor types. It only moves if the Avalonia GUI gets its own versions.

## Avalonia GUI

- [x] Debugger: launch/attach, breakpoints, stepping and evaluation in `dnSpy.Avalonia` (see its `Debugger` folder)
  - [x] COM wrappers: the `dndbg/COM` interfaces compile with `[GeneratedComInterface]` when `DNSPY_COMWRAPPERS` is defined (`dnSpy.Debugger.DotNet.CorDebug.Core`, net10.0) and with `[ComImport]` in the WPF debugger. Linux/macOS launch via dbgshim's `CreateProcessForLaunch`/`RegisterForRuntimeStartup`.
  - [x] Engine split from the UI: `dnSpy.Debugger.Core`, `dnSpy.Debugger.DotNet.Core`, `dnSpy.Debugger.DotNet.CorDebug.Core`, `dnSpy.Debugger.DotNet.Mono.Core` and `dnSpy.Roslyn.Core` (net48, net10.0-windows, net10.0) have the engines and the C#/VB evaluators, the WPF projects only have the UI and export the engine with `ExtensionPartsAssembly`
  - [x] `./build.sh debugger-test` runs the engine without a UI: launch, attach, detach, breakpoints, stepping, call stack, locals and C# expressions. It also debugs a Mono program if `DNSPY_TEST_MONO` is the path of a `mono` executable (it's skipped in the CI).
  - [x] GUI: start and attach dialogs, breakpoints (conditions, hit counts, filters, tracepoints), Locals, Autos, Watch, Static Fields, Call Stack, Threads, Modules, Processes, Exception Settings, Output and the debugger options. `./build.sh avalonia-test` debugs a .NET program with the real window.
  - [x] In-memory and dynamic modules are added to the document tree (`DbgInMemoryModuleServiceImpl`)
  - [x] ClrMD 3 (the DAC features work on Linux) and reading the debuggee's memory through the debug engine when the OS doesn't allow it (macOS)
  - [x] Module Breakpoints, Memory 1-4 and Watch 1-4 windows, breakpoint import/export and object ids
  - [x] Disassembly tabs. The disassembler (`dnSpy.Core/Disassembly`) and its contracts are shared with the WPF app.
- [x] Bookmarks: View > Bookmarks and the Ctrl+K shortcuts. The bookmarks service (`dnSpy.Core/Bookmarks`) and its contracts are shared with the WPF app, and the settings and exported files have the same format.
- [x] Options, export to project, assembly lists, find, go to line/token, saved tabs, base/derived types and command line options
- [x] Hex editor: find, PE/metadata structures, go to code, follow references, special copy/paste, write method bodies
- [x] Strings window and C# Interactive. Scripts use `IScriptGlobals` in `dnSpy.Contracts.Avalonia`; the WPF app's interface has WPF types, so its scripts need small changes.
- Not ported from the WPF app: tab groups (side by side tabs), movable tool windows, saved tool window layout, the hex editor's tree nodes and metadata table views (the structure at the caret replaces them), translations of the GUI's own texts (`--culture` only changes the texts of the shared projects), Visual Basic Interactive (it's disabled in the WPF app too), the Windows-only JIT debugging options (`-e`, `--jdinfo`). `--show-tool-window`/`--hide-tool-window` use the IDs of the WPF tool windows and move them, `--multiple`/`--no-activate` are about sharing one running instance (it always starts a new one) and `--show-startup-time` is a developer option
- [ ] Test the debugger on macOS (it has only been run on Linux x64). Unity games use the Mono engine, starting and connecting to one has not been tested outside Windows.
- [ ] Linux/macOS: the exit code of threads is always 0 and the exit code of an attached process is -1, the runtime doesn't report them
- [ ] Run the WPF debugger on Windows after the COM declaration changes (`StringBuilder` -> `char*`, `IUnknown` objects -> `IntPtr`, `ComHelpers`) and the engine split (MEF parts and string resources moved to the `*.Core` assemblies, `"res:"` strings use `ResourceManagerProvider`)

## Console and CI

- [ ] Check that the macOS and Windows CI jobs (including the new `test-cross-platform` job), `build.ps1 console` and the Wine notes in the README work
