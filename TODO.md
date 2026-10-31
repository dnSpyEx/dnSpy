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

## Correctness

- [ ] Run the WPF app on Windows. It hasn't been launched since the code moved into the `*.Core` projects (dialogs, XAML resources, `CommandRequery`).
- [ ] Decompiler bug: `UTF8String.Contains(string)` decompiles to `utf8 == null`, which doesn't compile because the `==` overloads are ambiguous (CS9342).

## UI-independent core extraction

- [ ] Text spans, stage 3: remove the obsolete VS `Span` members and the `Microsoft.VisualStudio.Text.Data` reference from `dnSpy.Contracts.DnSpy.Core`. dnSpy 7.0 only.
- [ ] Optional: run `dnSpy.Console` on the shared MEF host.
- The rest of Settings (Groups, HexGroups, Fonts, CodeEditor, Repl) exposes WPF/VS editor types. It only moves if the Avalonia GUI gets its own versions.

## Avalonia GUI

- [ ] Tabs
- [ ] Search
- [ ] Analyzer
- [ ] Extension loading
- [ ] Image, icon and ImageListStreamer resource element dialogs (need a System.Drawing/WinForms replacement)
- [ ] Save Resources commands
- [ ] Options dialog for Save All (it uses the default options)
- [ ] Debugger: COM wrappers, then CoreCLR launch/attach, then Mono/Unity

## Console and CI

- [ ] A real `--help` option for `dnSpy.Console` (needs a string in every resx language)
- [ ] Find the WPF reference assemblies automatically for BAML on Linux/macOS, so `--asm-path` isn't needed
- [ ] Check that the macOS and Windows CI jobs, `build.ps1 console` and the Wine notes in the README work
