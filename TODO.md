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

## Correctness

- [ ] Run the WPF app on Windows. It hasn't been launched since the code moved into the `*.Core` projects (dialogs, XAML resources, `CommandRequery`).
- [ ] Decompiler bug: `UTF8String.Contains(string)` decompiles to `utf8 == null`, which doesn't compile because the `==` overloads are ambiguous (CS9342).

## UI-independent core extraction

- [ ] Text spans, stage 3: remove the obsolete VS `Span` members and the `Microsoft.VisualStudio.Text.Data` reference from `dnSpy.Contracts.DnSpy.Core`. dnSpy 7.0 only.
- [ ] Optional: run `dnSpy.Console` on the shared MEF host.
- The rest of Settings (Groups, HexGroups, Fonts, CodeEditor, Repl) exposes WPF/VS editor types. It only moves if the Avalonia GUI gets its own versions.

## Avalonia GUI

- [ ] Debugger: CoreCLR launch/attach in the GUI, then Mono/Unity
  - [x] COM wrappers: the `dndbg/COM` interfaces compile with `[GeneratedComInterface]` when `DNSPY_COMWRAPPERS` is defined (`dnSpy.Debugger.DotNet.CorDebug.Core`, net10.0) and with `[ComImport]` in the WPF debugger. Linux/macOS launch via dbgshim's `CreateProcessForLaunch`/`RegisterForRuntimeStartup`. `./build.sh debugger-test` launches a .NET program, hits a breakpoint and reads an argument.
  - [ ] Attach on Linux/macOS (`CoreCLRHelper.CreateCorDebug`, untested), console output redirection when launching (the debuggee uses the debugger's stdout)
  - [ ] In generator mode, value and frame getters that a derived interface redeclared as `void` (eg. `ICorDebugObjectValue.GetSize()`) return the HRESULT instead of throwing like `[ComImport]` does
  - [ ] The four debugger projects are WPF projects (`UseWPF`), the rest of the engine (`dnSpy.Debugger`, `dnSpy.Debugger.DotNet`, the `Impl` parts of `dnSpy.Debugger.DotNet.CorDebug`) needs to be split from the UI like the `*.Core` projects, then the Avalonia GUI needs its own debugger windows (breakpoints, call stack, locals, threads, modules).
  - [ ] Run the WPF debugger on Windows after the COM declaration changes (`StringBuilder` -> `char*`, `IUnknown` objects -> `IntPtr`, `ComHelpers`)

## Console and CI

- [ ] Check that the macOS and Windows CI jobs, `build.ps1 console` and the Wine notes in the README work
