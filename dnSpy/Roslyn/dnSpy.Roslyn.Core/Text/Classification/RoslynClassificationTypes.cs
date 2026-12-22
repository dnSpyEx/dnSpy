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
using dnSpy.Contracts.Text;

namespace dnSpy.Roslyn.Text.Classification {
	/// <summary>
	/// Classification types used by <see cref="RoslynClassifier"/>
	/// </summary>
	public sealed class RoslynClassificationTypes {
#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member
		public readonly object Comment;
		public readonly object Delegate;
		public readonly object Enum;
		public readonly object EnumField;
		public readonly object ExcludedCode;
		public readonly object ExtensionMethod;
		public readonly object InstanceEvent;
		public readonly object InstanceField;
		public readonly object InstanceMethod;
		public readonly object InstanceProperty;
		public readonly object Interface;
		public readonly object Keyword;
		public readonly object Label;
		public readonly object LiteralField;
		public readonly object Local;
		public readonly object MethodGenericParameter;
		public readonly object Module;
		public readonly object Namespace;
		public readonly object Number;
		public readonly object Operator;
		public readonly object Parameter;
		public readonly object PreprocessorKeyword;
		public readonly object PreprocessorText;
		public readonly object Punctuation;
		public readonly object SealedType;
		public readonly object StaticEvent;
		public readonly object StaticField;
		public readonly object StaticMethod;
		public readonly object StaticProperty;
		public readonly object StaticType;
		public readonly object String;
		public readonly object Text;
		public readonly object Type;
		public readonly object TypeGenericParameter;
		public readonly object ValueType;
		public readonly object VerbatimString;
		public readonly object XmlDocCommentAttributeName;
		public readonly object XmlDocCommentAttributeQuotes;
		public readonly object XmlDocCommentAttributeValue;
		public readonly object XmlDocCommentCDataSection;
		public readonly object XmlDocCommentComment;
		public readonly object XmlDocCommentDelimiter;
		public readonly object XmlDocCommentEntityReference;
		public readonly object XmlDocCommentName;
		public readonly object XmlDocCommentProcessingInstruction;
		public readonly object XmlDocCommentText;
		public readonly object XmlLiteralAttributeName;
		public readonly object XmlLiteralAttributeQuotes;
		public readonly object XmlLiteralAttributeValue;
		public readonly object XmlLiteralCDataSection;
		public readonly object XmlLiteralComment;
		public readonly object XmlLiteralDelimiter;
		public readonly object XmlLiteralEmbeddedExpression;
		public readonly object XmlLiteralEntityReference;
		public readonly object XmlLiteralName;
		public readonly object XmlLiteralProcessingInstruction;
		public readonly object XmlLiteralText;
#pragma warning restore CS1591 // Missing XML comment for publicly visible type or member

		/// <summary>
		/// Gets the default instance
		/// </summary>
		public static readonly RoslynClassificationTypes Default = new RoslynClassificationTypes(a => a.Box());

		/// <summary>
		/// Constructor
		/// </summary>
		/// <param name="getColor">Returns the value used for a color</param>
		public RoslynClassificationTypes(Func<TextColor, object> getColor) {
			Comment = getColor(TextColor.Comment);
			Delegate = getColor(TextColor.Delegate);
			Enum = getColor(TextColor.Enum);
			EnumField = getColor(TextColor.EnumField);
			ExcludedCode = getColor(TextColor.ExcludedCode);
			ExtensionMethod = getColor(TextColor.ExtensionMethod);
			InstanceEvent = getColor(TextColor.InstanceEvent);
			InstanceField = getColor(TextColor.InstanceField);
			InstanceMethod = getColor(TextColor.InstanceMethod);
			InstanceProperty = getColor(TextColor.InstanceProperty);
			Interface = getColor(TextColor.Interface);
			Keyword = getColor(TextColor.Keyword);
			Label = getColor(TextColor.Label);
			LiteralField = getColor(TextColor.LiteralField);
			Local = getColor(TextColor.Local);
			MethodGenericParameter = getColor(TextColor.MethodGenericParameter);
			Module = getColor(TextColor.Module);
			Namespace = getColor(TextColor.Namespace);
			Number = getColor(TextColor.Number);
			Operator = getColor(TextColor.Operator);
			Parameter = getColor(TextColor.Parameter);
			PreprocessorKeyword = getColor(TextColor.PreprocessorKeyword);
			PreprocessorText = getColor(TextColor.PreprocessorText);
			Punctuation = getColor(TextColor.Punctuation);
			SealedType = getColor(TextColor.SealedType);
			StaticEvent = getColor(TextColor.StaticEvent);
			StaticField = getColor(TextColor.StaticField);
			StaticMethod = getColor(TextColor.StaticMethod);
			StaticProperty = getColor(TextColor.StaticProperty);
			StaticType = getColor(TextColor.StaticType);
			String = getColor(TextColor.String);
			Text = getColor(TextColor.Text);
			Type = getColor(TextColor.Type);
			TypeGenericParameter = getColor(TextColor.TypeGenericParameter);
			ValueType = getColor(TextColor.ValueType);
			VerbatimString = getColor(TextColor.VerbatimString);
			XmlDocCommentAttributeName = getColor(TextColor.XmlDocCommentAttributeName);
			XmlDocCommentAttributeQuotes = getColor(TextColor.XmlDocCommentAttributeQuotes);
			XmlDocCommentAttributeValue = getColor(TextColor.XmlDocCommentAttributeValue);
			XmlDocCommentCDataSection = getColor(TextColor.XmlDocCommentCDataSection);
			XmlDocCommentComment = getColor(TextColor.XmlDocCommentComment);
			XmlDocCommentDelimiter = getColor(TextColor.XmlDocCommentDelimiter);
			XmlDocCommentEntityReference = getColor(TextColor.XmlDocCommentEntityReference);
			XmlDocCommentName = getColor(TextColor.XmlDocCommentName);
			XmlDocCommentProcessingInstruction = getColor(TextColor.XmlDocCommentProcessingInstruction);
			XmlDocCommentText = getColor(TextColor.XmlDocCommentText);
			XmlLiteralAttributeName = getColor(TextColor.XmlLiteralAttributeName);
			XmlLiteralAttributeQuotes = getColor(TextColor.XmlLiteralAttributeQuotes);
			XmlLiteralAttributeValue = getColor(TextColor.XmlLiteralAttributeValue);
			XmlLiteralCDataSection = getColor(TextColor.XmlLiteralCDataSection);
			XmlLiteralComment = getColor(TextColor.XmlLiteralComment);
			XmlLiteralDelimiter = getColor(TextColor.XmlLiteralDelimiter);
			XmlLiteralEmbeddedExpression = getColor(TextColor.XmlLiteralEmbeddedExpression);
			XmlLiteralEntityReference = getColor(TextColor.XmlLiteralEntityReference);
			XmlLiteralName = getColor(TextColor.XmlLiteralName);
			XmlLiteralProcessingInstruction = getColor(TextColor.XmlLiteralProcessingInstruction);
			XmlLiteralText = getColor(TextColor.XmlLiteralText);
		}
	}
}
