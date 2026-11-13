using System.ComponentModel.Composition;
using System.Linq;
using System.Text;
using dnlib.DotNet;
using dnSpy.Contracts.Avalonia.Menus;
using dnSpy.Contracts.Documents;

// Adds an "_Example" menu to the main menu, a command to the View menu and commands to the tree view
// and code viewer context menus. The commands only use UI-independent contracts. A command that needs
// Avalonia controls (eg. to show them with IMenuCommandContext.ShowToolPanel()) can reference Avalonia.

namespace Example3.Extension {
	// The menu is created by the first command that uses it. Ctrl+Alt+Q executes it too.
	[ExportMenuCommand(MainMenu = "_Example", Header = "Show _Selection Info", InputGesture = "Ctrl+Alt+Q", Group = "0,Info", Order = 0)]
	sealed class ShowSelectionInfoCommand : MenuCommandBase {
		readonly TheExtension extension;

		[ImportingConstructor]
		ShowSelectionInfoCommand(TheExtension extension) => this.extension = extension;

		public override void Execute(IMenuCommandContext context) {
			var sb = new StringBuilder();
			sb.AppendLine($"Selected node: {context.SelectedNodeText ?? "(none)"}");
			sb.AppendLine($"Selected reference: {Describe(context.SelectedReference)}");
			sb.AppendLine($"Document: {context.SelectedDocument?.Filename ?? "(none)"}");
			sb.AppendLine($"Decompiler: {context.Decompiler.UniqueNameUI}");
			int lines = context.ActiveTabText.Split('\n').Length;
			sb.AppendLine($"Active tab: {lines} lines, caret offset {context.CaretOffset}, reference at the caret: {Describe(context.CaretReference)}");
			sb.Append($"Extension events: {string.Join(", ", extension.Events)}");
			context.ShowMessage(sb.ToString(), "Example3");
		}

		internal static string Describe(object? reference) =>
			reference switch {
				null => "(none)",
				IDsDocument document => $"document {document.Filename}",
				IFullName fullName => $"{reference.GetType().Name} {fullName.FullName}",
				_ => $"{reference.GetType().Name} {reference}",
			};
	}

	[ExportMenuCommand(MainMenu = "_Example", Header = "List _Types in a Tool Panel", Group = "0,Info", Order = 10)]
	sealed class ListTypesCommand : MenuCommandBase {
		public override bool IsEnabled(IMenuCommandContext context) => context.SelectedDocument?.ModuleDef is not null;

		public override void Execute(IMenuCommandContext context) {
			var module = context.SelectedDocument?.ModuleDef;
			if (module is null)
				return;
			var text = string.Join("\n", module.GetTypes().Select(a => a.FullName).OrderBy(a => a));
			context.ShowToolPanel("Example3.Types", $"Types in {module.Name}", text);
		}
	}

	// Adds a command to an existing menu
	[ExportMenuCommand(MainMenu = MenuConstants.MAIN_MENU_VIEW, Header = "Example: Go to _Entry Point", Group = "Example", Order = 0)]
	sealed class GoToEntryPointCommand : MenuCommandBase {
		public override bool IsEnabled(IMenuCommandContext context) => context.SelectedDocument?.ModuleDef?.EntryPoint is not null;

		public override void Execute(IMenuCommandContext context) {
			if (context.SelectedDocument?.ModuleDef?.EntryPoint is MethodDef entryPoint)
				context.GoToReference(entryPoint);
		}
	}

	// Only shown when a type is selected
	[ExportMenuCommand(ContextMenus = ContextMenus.TreeView, Header = "Example: Count Members", Group = "Example", Order = 0)]
	sealed class CountMembersCommand : MenuCommandBase {
		public override bool IsVisible(IMenuCommandContext context) => context.SelectedReference is TypeDef;

		public override void Execute(IMenuCommandContext context) {
			if (context.SelectedReference is not TypeDef type)
				return;
			context.ShowMessage($"{type.FullName} has {type.Methods.Count} methods, {type.Fields.Count} fields, {type.Properties.Count} properties, {type.Events.Count} events and {type.NestedTypes.Count} nested types", "Example3");
		}
	}

	[ExportMenuCommand(ContextMenus = ContextMenus.CodeViewer, Header = "Example: Show Reference at Caret", Group = "Example", Order = 0)]
	sealed class ShowCaretReferenceCommand : MenuCommandBase {
		public override bool IsEnabled(IMenuCommandContext context) => context.CaretReference is not null;

		public override void Execute(IMenuCommandContext context) =>
			context.ShowMessage(ShowSelectionInfoCommand.Describe(context.CaretReference), "Example3");
	}
}
