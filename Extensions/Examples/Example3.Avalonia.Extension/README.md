This extension shows how to extend the cross-platform dnSpy.Avalonia GUI. It:

- Adds an "_Example" menu with a Ctrl+Alt+Q keyboard shortcut and a command that shows text in a tool panel, and adds a command to the View menu (MenuCommands.cs)
- Adds tree view and code viewer context menu commands (MenuCommands.cs)
- Adds a decompiler that lists the members of a type (MemberListDecompiler.cs)
- Gets the extension events (TheExtension.cs)

dnSpy.Avalonia extensions are net10.0 assemblies whose filenames end in `.ax.dll`. They're loaded from dnSpy.Avalonia's directory, its `Extensions` directory and its subdirectories, and from the user's `Extensions` directory (eg. `~/.config/dnSpy/Extensions` on Linux) and its subdirectories. The UI is added with the UI-independent contracts in dnSpy.Contracts.Avalonia (menu commands). The other parts use the same UI-independent contracts as the WPF extensions (dnSpy.Contracts.DnSpy.Core, dnSpy.Contracts.Logic), eg. `IDecompilerCreator`, `IDsDocumentProvider`, `ISettingsService`, `IAutoLoaded`, `IExtension`. WPF extensions (`*.x.dll`) can't be loaded.

`./build.sh avalonia` builds it into dnSpy.Avalonia's `Extensions/Example3.Avalonia.Extension` directory. Delete that directory to unload it.
