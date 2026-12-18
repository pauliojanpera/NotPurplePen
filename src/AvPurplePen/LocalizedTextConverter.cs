// LocalizedTextConverter.cs
//
// Converts the key of a text of the user interface (UIText) into the text in the language of the user interface.
// A view model holds no localized text, so it names a text by its key, as the title of a section of the settings
// window does (SettingsSectionViewModel.TitleKey).

using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace AvPurplePen
{
    /// <summary>
    /// Converts the key of a text of UIText into the text in the current language of the user interface.
    /// </summary>
    public class LocalizedTextConverter : IValueConverter
    {
        /// <summary>The converter, which has no state.</summary>
        public static readonly LocalizedTextConverter Instance = new LocalizedTextConverter();

        /// <summary>
        /// Gives the text of a key (LocalizedString.Value).
        /// </summary>
        /// <param name="value">The key.</param>
        /// <param name="targetType">Not used.</param>
        /// <param name="parameter">Not used.</param>
        /// <param name="culture">Not used: the text is in the language of the user interface.</param>
        /// <returns>The text, or null if the value is not a key.</returns>
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            return (value is string key) ? LocalizedStringManager.Instance.GetLocalizedString(key).Value : null;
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
