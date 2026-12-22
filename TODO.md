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

- [ ] Run the WPF app on Windows. It hasn't been launched since the code moved into the `*.Core` projects (dialogs, XAML resources, `CommandRequery`).

## UI-independent core extraction

- The rest of Settings (Groups, HexGroups, Fonts, CodeEditor, Repl) exposes WPF/VS editor types. It only moves if the Avalonia GUI gets its own versions.

## Avalonia GUI

- [ ] Debugger: CoreCLR launch/attach in the GUI, then Mono/Unity
  - [x] COM wrappers: the `dndbg/COM` interfaces compile with `[GeneratedComInterface]` when `DNSPY_COMWRAPPERS` is defined (`dnSpy.Debugger.DotNet.CorDebug.Core`, net10.0) and with `[ComImport]` in the WPF debugger. Linux/macOS launch via dbgshim's `CreateProcessForLaunch`/`RegisterForRuntimeStartup`. `./build.sh debugger-test` launches a .NET program, hits a breakpoint and reads an argument.
  - [x] Attach on Linux (dbgshim needed the libmscordbi path), console output redirection when launching. `./build.sh debugger-test` attaches, hits a breakpoint, detaches and checks the exit code.
  - [ ] Attach through `DbgManager` (only tested at the dndbg level), listing attachable processes on Linux/macOS, testing attach on macOS
  - [x] `[ComImport]` redeclarations in `CorDebug.cs` now match their base declarations (`[PreserveSig] int`), so both modes behave the same
  - [x] Engine split from the UI: `dnSpy.Debugger.Core`, `dnSpy.Debugger.DotNet.Core` and `dnSpy.Debugger.DotNet.CorDebug.Core` (net48, net10.0-windows, net10.0) have the engine, the WPF projects only have the UI and export the engine with `ExtensionPartsAssembly`. The debugger contracts, `dnSpy.Debugger.DotNet.Metadata` and `.Interpreter` also target net10.0. `./build.sh debugger-test` composes `DbgManager` with the headless MEF host, launches a program, hits a code breakpoint and runs it to the end.
  - [ ] The Avalonia GUI needs its own debugger windows and commands (start/attach dialogs, breakpoints, call stack, locals/watch, threads, modules) on top of `DbgManager`. Evaluating C#/VB expressions needs the Roslyn expression compiler (`dnSpy.Roslyn` is a WPF project).
  - [ ] Linux/macOS: thread exit codes are -1 (launched processes now report their exit code, attached ones -1; macOS untested), ClrMD's DAC (`ClrDacProviderImpl`) fails with "Mismatched dac" so the DAC features are off, macOS can't read the debuggee's memory (`ProcessAccess`, Linux uses `/proc/<pid>/mem`)
  - [ ] In-memory and dynamic modules need `DbgInMemoryModuleService`, which only the WPF GUI implements (it adds them to the document tree)
  - [ ] `dnSpy.Debugger.DotNet.Mono` is still a WPF project
  - [ ] Run the WPF debugger on Windows after the COM declaration changes (`StringBuilder` -> `char*`, `IUnknown` objects -> `IntPtr`, `ComHelpers`) and the engine split (MEF parts moved to the `*.Core` assemblies, string resources moved to the `*.Core` assemblies, `"res:"` strings use `ResourceManagerProvider`)

## Console and CI

- [ ] Check that the macOS and Windows CI jobs, `build.ps1 console` and the Wine notes in the README work
