// DisplayColorToBrushConverter.cs
//
// Converts a color of the display, as a view model gives it, into a brush. A view model names no type of Avalonia.

using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media.Immutable;

namespace AvPurplePen
{
    /// <summary>
    /// Converts a System.Drawing.Color into a brush of that color.
    /// </summary>
    public class DisplayColorToBrushConverter : IValueConverter
    {
        /// <summary>The converter, which has no state.</summary>
        public static readonly DisplayColorToBrushConverter Instance = new DisplayColorToBrushConverter();

        /// <summary>
        /// Gives the brush of a color.
        /// </summary>
        /// <param name="value">The color.</param>
        /// <param name="targetType">Not used.</param>
        /// <param name="parameter">Not used.</param>
        /// <param name="culture">Not used.</param>
        /// <returns>The brush, or null if the value is no color.</returns>
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            return (value is System.Drawing.Color color) ? new ImmutableSolidColorBrush(Avalonia.Media.Color.FromArgb(color.A, color.R, color.G, color.B)) : null;
        }

        /// <summary>
        /// Not supported: a brush does not convert back into a color.
        /// </summary>
        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
