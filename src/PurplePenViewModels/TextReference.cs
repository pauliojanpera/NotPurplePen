// TextReference.cs
//
// A text of the user interface that a view model names. A view model holds no localized text, so it gives the key of a
// text of the view (UIText) and the values that fill the text, and LocalizedTextConverter of the view makes the text.

using System;
using System.Collections.Generic;
using System.Linq;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The key of a text of the view and the values that fill its placeholders, or a text that needs no translation.
    /// </summary>
    public sealed class TextReference : IEquatable<TextReference>
    {
        /// <summary>
        /// Refers to a text of the view.
        /// </summary>
        /// <param name="key">The key of the text, or null for a text that needs no translation, which is the first argument.</param>
        /// <param name="arguments">The values of its placeholders.</param>
        public TextReference(string? key, params object[] arguments)
        {
            Key = key;
            Arguments = arguments;
        }

        /// <summary>The key of the text, or null for a text that needs no translation, which is the first argument.</summary>
        public string? Key { get; }

        /// <summary>The values of the placeholders of the text.</summary>
        public IReadOnlyList<object> Arguments { get; }

        /// <summary>
        /// Makes a reference of a text that needs no translation, as a name.
        /// </summary>
        /// <param name="text">The text.</param>
        public static TextReference Literal(string text)
        {
            return new TextReference(null, text);
        }

        /// <inheritdoc/>
        public bool Equals(TextReference? other)
        {
            return other != null && Key == other.Key && Arguments.SequenceEqual(other.Arguments);
        }

        /// <inheritdoc/>
        public override bool Equals(object? obj)
        {
            return Equals(obj as TextReference);
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            return Arguments.Aggregate(HashCode.Combine(Key), HashCode.Combine);
        }

        /// <inheritdoc/>
        public override string ToString()
        {
            return (Key == null) ? (string)Arguments[0] : (Arguments.Count == 0) ? Key : Key + "(" + string.Join(", ", Arguments) + ")";
        }
    }
}
