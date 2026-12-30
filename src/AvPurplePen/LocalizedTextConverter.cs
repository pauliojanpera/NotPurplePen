// LocalizedTextConverter.cs
//
// Converts the key of a text of the user interface (UIText) into the text in the language of the user interface.
// A view model holds no localized text, so it names a text by its key, as the title of a section of the settings
// window does (SettingsSectionViewModel.TitleKey), or by its key and the values in it (TextReference).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia.Data.Converters;
using PurplePen.ViewModels;

namespace AvPurplePen
{
    /// <summary>
    /// Converts the key of a text of UIText, a reference to such a text or a list of references into the text in the current
    /// language of the user interface.
    /// </summary>
    public class LocalizedTextConverter : IValueConverter
    {
        private readonly bool beginsWithCapital;

        // beginsWithCapital: whether a text of the user interface begins with a capital letter also when its first word does not.
        private LocalizedTextConverter(bool beginsWithCapital)
        {
            this.beginsWithCapital = beginsWithCapital;
        }

        /// <summary>The converter that gives the texts as they are.</summary>
        public static readonly LocalizedTextConverter Instance = new LocalizedTextConverter(beginsWithCapital: false);

        /// <summary>
        /// The converter that gives a text that begins with a capital letter, for a line whose first text can be any of several. A text that needs no
        /// translation, as the path of a folder, stays as it is.
        /// </summary>
        public static readonly LocalizedTextConverter WithCapital = new LocalizedTextConverter(beginsWithCapital: true);

        /// <summary>
        /// Gives the text of a key or of a reference, or the texts of a list of references in one line.
        /// </summary>
        /// <param name="value">The key, the reference or the list.</param>
        /// <param name="targetType">Not used.</param>
        /// <param name="parameter">Not used.</param>
        /// <param name="culture">Not used: the text is in the language of the user interface.</param>
        /// <returns>The text, or null if the value names no text.</returns>
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            string? text = value switch {
                string key => GetText(key),
                TextReference reference => GetText(reference),
                IEnumerable<TextReference> references => GetText(TextReference.Line(references)),
                _ => null,
            };
            return (beginsWithCapital && !string.IsNullOrEmpty(text) && (value is string || BeginsWithKey(value))) ? char.ToUpper(text[0], CultureInfo.CurrentUICulture) + text[1..] : text;
        }

        // Is the first text of a reference or of a list of references one of UIText?
        private static bool BeginsWithKey(object? value)
        {
            return value switch {
                TextReference reference => reference.Key != null || BeginsWithKey(reference.Arguments.FirstOrDefault()),
                IEnumerable<TextReference> references => BeginsWithKey(references.FirstOrDefault()),
                _ => false,
            };
        }

        /// <summary>
        /// Gives the text of a key (LocalizedString.Value).
        /// </summary>
        /// <param name="key">The key.</param>
        private static string GetText(string key)
        {
            return LocalizedStringManager.Instance.GetLocalizedString(key).Value;
        }

        /// <summary>
        /// Gives the text of a reference, with its values. The texts of a line have a middle dot between them.
        /// </summary>
        /// <param name="reference">The reference.</param>
        private static string GetText(TextReference reference)
        {
            object[] values = reference.Arguments.Select(value => (value is TextReference text) ? GetText(text) : value).ToArray();
            return (reference.Key == null) ? string.Join(" · ", values) : (values.Length == 0) ? GetText(reference.Key) : string.Format(GetText(reference.Key), values);
        }

        /// <summary>
        /// Not supported: a text does not convert back into its key.
        /// </summary>
        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
