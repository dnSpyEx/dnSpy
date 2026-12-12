/*
    Copyright (C) 2014-2019 de4dot@gmail.com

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
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using dnSpy.Contracts.Controls;
using dnSpy.Contracts.Text.Editor;
using Microsoft.VisualStudio.Text.Editor.OptionsExtensionMethods;

namespace dnSpy.Controls {
	sealed class WpfCommands : IWpfCommands {
		readonly List<WeakReference> uiElements;
		readonly List<CommandBinding> commandBindings;
		readonly List<InputBinding> inputBindings;
		readonly HashSet<CMKKey> addedKeyModifiers;

		public Guid Guid => guid;
		readonly Guid guid;

		readonly struct CMKKey : IEquatable<CMKKey> {
			readonly ICommand command;
			readonly ModifierKeys modifiers;
			readonly Key key;

			public CMKKey(ICommand command, ModifierKeys modifiers, Key key) {
				this.command = command;
				this.modifiers = modifiers;
				this.key = key;
			}

			public bool Equals(CMKKey other) =>
				command == other.command && modifiers == other.modifiers && key == other.key;

			public override bool Equals(object? obj) {
				if (obj is CMKKey)
					return Equals((CMKKey)obj);
				return false;
			}

			public override int GetHashCode() =>
				(command?.GetHashCode() ?? 0) ^ modifiers.GetHashCode() ^ key.GetHashCode();
		}

		// Windows reports AltGr as Ctrl+Right Alt, so AltGr+key also matches Ctrl+Alt bindings.
		// Skip the binding when AltGr would type a character into a writable text control.
		sealed class AltGrAwareKeyGesture : KeyGesture {
			const uint DoNotChangeKeyboardState = 4;
			static readonly bool canCheckTextInput = Environment.OSVersion.Version >= new Version(10, 0, 14393);

			public AltGrAwareKeyGesture(Key key, ModifierKeys modifiers) : base(key, modifiers) { }

			public override bool Matches(object targetElement, InputEventArgs inputEventArgs) {
				if (!base.Matches(targetElement, inputEventArgs))
					return false;
				if (!(inputEventArgs.Device is KeyboardDevice keyboard))
					return true;
				if (!keyboard.IsKeyDown(Key.RightAlt) || keyboard.IsKeyDown(Key.LeftAlt))
					return true;
				if (keyboard.FocusedElement is TextBoxBase textBox) {
					if (textBox.IsReadOnly)
						return true;
				}
				else if (keyboard.FocusedElement is IDsWpfTextView textView) {
					if (textView.Options.DoesViewProhibitUserInput())
						return true;
				}
				else
					return true;

				if (!canCheckTextInput)
					return false;
				// Translate the key to text using the current modifier state and keyboard layout.
				var keyState = new byte[256];
				if (!GetKeyboardState(keyState))
					return true;
				var chars = new char[8];
				int count = ToUnicodeEx((uint)KeyInterop.VirtualKeyFromKey(Key), 0, keyState, chars,
					chars.Length, DoNotChangeKeyboardState, GetKeyboardLayout(0));
				// Negative: dead key. Positive: characters typed.
				if (count < 0)
					return false;
				if (count > 0 && !char.IsControl(chars[0]))
					return false;
				return true;
			}

			// Returns the active keyboard layout of a thread (0 = current thread).
			[DllImport("user32")]
			static extern IntPtr GetKeyboardLayout(uint idThread);

			// Copies the up/down state of all 256 virtual keys, including Ctrl and Alt.
			[DllImport("user32")]
			[return: MarshalAs(UnmanagedType.Bool)]
			static extern bool GetKeyboardState([Out] byte[] keyState);

			// Translates a virtual key and key state into the characters it types in the given layout.
			[DllImport("user32", CharSet = CharSet.Unicode)]
			static extern int ToUnicodeEx(uint virtualKey, uint scanCode, byte[] keyState, [Out] char[] chars,
				int charsLength, uint flags, IntPtr keyboardLayout);
		}

		public WpfCommands(Guid guid) {
			this.guid = guid;
			uiElements = new List<WeakReference>();
			commandBindings = new List<CommandBinding>();
			inputBindings = new List<InputBinding>();
			addedKeyModifiers = new HashSet<CMKKey>();
		}

		IEnumerable<UIElement> UIElements {
			get {
				foreach (var r in uiElements) {
					if (r.Target is UIElement u)
						yield return u;
				}
			}
		}

		static InputBinding Clone(InputBinding inputBinding) {
			// We must clone it since it contains a reference to the UIElement
			return (InputBinding)inputBinding.Clone();
		}

		public void Add(UIElement elem) {
			if (elem is null)
				throw new ArgumentNullException(nameof(elem));
			uiElements.Add(new WeakReference(elem));
			foreach (var c in commandBindings)
				elem.CommandBindings.Add(c);
			foreach (var i in inputBindings)
				elem.InputBindings.Add(Clone(i));
		}

		public void Remove(UIElement elem) {
			if (elem is null)
				throw new ArgumentNullException(nameof(elem));
			for (int i = uiElements.Count - 1; i >= 0; i--) {
				var t = uiElements[i].Target;
				if (t == elem || t is null)
					uiElements.RemoveAt(i);
			}
		}

		void Add(CommandBinding commandBinding) {
			commandBindings.Add(commandBinding);
			foreach (var u in UIElements)
				u.CommandBindings.Add(commandBinding);
		}

		void Add(InputBinding inputBinding) {
			inputBindings.Add(inputBinding);
			foreach (var u in UIElements)
				u.InputBindings.Add(Clone(inputBinding));
		}

		void AddIfNotAdded(ICommand command, ModifierKeys modifiers, Key key) {
			var commandKey = new CMKKey(command, modifiers, key);
			if (!addedKeyModifiers.Add(commandKey))
				return;
			const ModifierKeys ctrlAlt = ModifierKeys.Control | ModifierKeys.Alt;
			var gesture = (modifiers & ctrlAlt) == ctrlAlt ?
				new AltGrAwareKeyGesture(key, modifiers) : new KeyGesture(key, modifiers);
			Add(new KeyBinding(command, gesture));
		}

		public void Add(RoutedCommand command, ICommand realCommand, ModifierKeys modifiers = ModifierKeys.None, Key key = Key.None) =>
			Add(command, (s, e) => realCommand.Execute(e.Parameter), (s, e) => e.CanExecute = realCommand.CanExecute(e.Parameter), modifiers, key);

		public void Add(RoutedCommand command, ExecutedRoutedEventHandler exec, CanExecuteRoutedEventHandler canExec, ModifierKeys modifiers1 = ModifierKeys.None, Key key1 = Key.None, ModifierKeys modifiers2 = ModifierKeys.None, Key key2 = Key.None, ModifierKeys modifiers3 = ModifierKeys.None, Key key3 = Key.None) {
			Add(new CommandBinding(command, exec, canExec));
			if (key1 != Key.None)
				AddIfNotAdded(command, modifiers1, key1);
			if (key2 != Key.None)
				AddIfNotAdded(command, modifiers2, key2);
			if (key3 != Key.None)
				AddIfNotAdded(command, modifiers3, key3);
		}

		public void Add(ICommand command, ModifierKeys modifiers, Key key) {
			if (key != Key.None)
				AddIfNotAdded(command, modifiers, key);
		}
	}
}
