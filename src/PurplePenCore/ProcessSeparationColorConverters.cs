using PurplePen.Graphics2D;
using System;
using System.Drawing;

namespace PurplePen
{
    // Color converters that draw the ink separations of the process inks into the channels of an RGB drawing: each
    // channel holds the share s of one ink as the lightness 1 - s. A separable blend mode then applies to each ink as
    // the blending of a CMYK group applies it to the complements of the shares of its inks (ISO 32000-2, 11.3.3), so
    // the drawing composites the palette colors in the blending space of the process inks.
    public static class ProcessSeparationColorConverters
    {
        // Cyan, magenta and yellow in the red, green and blue channels. A bitmap keeps its colors, so its red, green and
        // blue give the shares of cyan, magenta and yellow, and it adds no black.
        public static IColorConverter CyanMagentaYellow { get; } = new CyanMagentaYellowConverter();

        // Black in each channel. A bitmap draws as paper with the alpha of its pixels, as it adds no black.
        public static IColorConverter Black { get; } = new BlackConverter();

        // The lightness of a share of ink, from 0 to 255.
        private static int Lightness(float share)
        {
            return 255 - (int)Math.Round(255 * Math.Max(0F, Math.Min(1F, share)));
        }

        private static int Alpha(CmykColor cmykColor)
        {
            return (int)Math.Round(255 * Math.Max(0F, Math.Min(1F, cmykColor.Alpha)));
        }

        private sealed class CyanMagentaYellowConverter : IColorConverter
        {
            public Color ToColor(CmykColor cmykColor)
            {
                return Color.FromArgb(Alpha(cmykColor), Lightness(cmykColor.Cyan), Lightness(cmykColor.Magenta), Lightness(cmykColor.Yellow));
            }
        }

        private sealed class BlackConverter : IBitmapColorConverter
        {
            private static readonly float[] paperWithAlpha = {
                0, 0, 0, 0, 1,
                0, 0, 0, 0, 1,
                0, 0, 0, 0, 1,
                0, 0, 0, 1, 0,
            };

            public Color ToColor(CmykColor cmykColor)
            {
                int lightness = Lightness(cmykColor.Black);
                return Color.FromArgb(Alpha(cmykColor), lightness, lightness, lightness);
            }

            public float[] BitmapColorMatrix
            {
                get { return paperWithAlpha; }
            }
        }
    }
}
