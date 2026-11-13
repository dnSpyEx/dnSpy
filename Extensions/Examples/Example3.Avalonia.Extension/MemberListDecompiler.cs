using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using dnlib.DotNet;
using dnSpy.Contracts.Decompiler;
using dnSpy.Contracts.Text;
using dnSpy.Decompiler;

// A UI-independent part: a decompiler that's shown in the decompiler combo box. It lists the
// members of a type, the names can be clicked.

namespace Example3.Extension {
	[Export(typeof(IDecompilerCreator))]
	sealed class MemberListDecompilerCreator : IDecompilerCreator {
		public IEnumerable<IDecompiler> Create() {
			yield return new MemberListDecompiler();
		}
	}

	sealed class MemberListDecompiler : DecompilerBase {
		//TODO: Use your own guid
		static readonly Guid guid = new Guid("4B1C0C5E-7E1F-4F4D-9A55-3B6C6D0B7A11");

		public override string ContentTypeString => ContentTypes.PlainText;
		public override string GenericNameUI => "Member List";
		public override string UniqueNameUI => "Member List";
		// After the other decompilers
		public override double OrderUI => 100000;
		public override Guid GenericGuid => guid;
		public override Guid UniqueGuid => guid;
		public override DecompilerSettingsBase Settings { get; } = new MemberListDecompilerSettings();
		public override string FileExtension => ".txt";

		public override void Decompile(TypeDef type, IDecompilerOutput output, DecompilationContext ctx) {
			this.WriteCommentLine(output, $"Members of {type.FullName}");
			output.WriteLine();
			foreach (var nestedType in type.NestedTypes)
				Write(output, "type", nestedType, BoxedTextColor.Type);
			foreach (var field in type.Fields)
				Write(output, "field", field, BoxedTextColor.InstanceField);
			foreach (var property in type.Properties)
				Write(output, "property", property, BoxedTextColor.InstanceProperty);
			foreach (var ev in type.Events)
				Write(output, "event", ev, BoxedTextColor.InstanceEvent);
			foreach (var method in type.Methods)
				Write(output, "method", method, BoxedTextColor.InstanceMethod);
		}

		static void Write(IDecompilerOutput output, string kind, IMemberDef member, object color) {
			output.Write(kind, BoxedTextColor.Keyword);
			output.Write(" ", BoxedTextColor.Text);
			// A reference to the member so it can be clicked
			output.Write(member.Name, member, DecompilerReferenceFlags.None, color);
			output.WriteLine();
		}
	}

	sealed class MemberListDecompilerSettings : DecompilerSettingsBase {
		public override DecompilerSettingsBase Clone() => new MemberListDecompilerSettings();
		public override int Version => 0;
		public override event EventHandler? VersionChanged { add { } remove { } }

		public override IEnumerable<IDecompilerOption> Options {
			get { yield break; }
		}

		public override bool Equals(object? obj) => obj is MemberListDecompilerSettings;
		public override int GetHashCode() => 0;
	}
}
