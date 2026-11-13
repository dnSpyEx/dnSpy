using System.Collections.Generic;
using System.ComponentModel.Composition;
using dnSpy.Contracts.Extension;

// Each extension should export one class implementing IExtension

namespace Example3.Extension {
	// It's also exported as TheExtension so the menu commands can import it
	[ExportExtension, Export]
	sealed class TheExtension : IExtension {
		readonly List<ExtensionEvent> events = new List<ExtensionEvent>();

		// The events it got, the Show Selection Info command shows them
		public IReadOnlyList<ExtensionEvent> Events => events;

		// dnSpy.Avalonia ignores them, they're WPF resource dictionaries
		public IEnumerable<string> MergedResourceDictionaries {
			get { yield break; }
		}

		public ExtensionInfo ExtensionInfo => new ExtensionInfo {
			ShortDescription = "Example3 Avalonia extension",
		};

		// Loaded: all extensions have been loaded
		// AppLoaded: the main window has been shown
		// AppExit: the app is closing
		public void OnEvent(ExtensionEvent @event, object? obj) => events.Add(@event);
	}
}
