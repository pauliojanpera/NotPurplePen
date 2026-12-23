using System.Collections.Concurrent;
using System.Drawing;

namespace PurplePen
{
    using PurplePen.Graphics2D;

    // A shade: the color that a color of the map must have in an end product, with the RGB value that shows it and the CMYK value that
    // prints it. The color does not depend on the values that make it. A shade does not change after it is made.
    public sealed class Shade
    {
        // The color difference ΔE2000 up to which the paper reaches a shade.
        private const double ReachedDifference = 5;

        // The shades of RGB values that have been asked for.
        private static readonly ConcurrentDictionary<int, Shade> shadesOfRgb = new ConcurrentDictionary<int, Shade>();

        private Shade(CielabColor color, Color rgb, CmykColor cmyk)
        {
            Color = color;
            Rgb = rgb;
            Cmyk = cmyk;
            DifferenceOfCmyk = color.GetDifference(PaperColorConverter.Instance.ToCielab(cmyk));
        }

        // The shade that a CMYK value has on the paper.
        // cmyk: the CMYK value.
        public static Shade FromCmyk(CmykColor cmyk)
        {
            return new Shade(PaperColorConverter.Instance.ToCielab(cmyk), PaperColorConverter.Instance.ToColor(cmyk), cmyk);
        }

        // The shade of a color. Its CMYK value is the nearest one that the paper has (PaperColorConverter.FindCmyk). A shade that prints
        // with all the black shows as 0, 0, 0, as such a CMYK value of a map does.
        // color: the color, relative to the white of the paper.
        // isGrey: whether the shade is grey or black, which prints with black alone.
        public static Shade FromColor(CielabColor color, bool isGrey)
        {
            CmykColor cmyk = PaperColorConverter.Instance.FindCmyk(color, isGrey);
            return new Shade(color, (cmyk.Black == 1) ? System.Drawing.Color.FromArgb(0, 0, 0) : color.ToRgb(), cmyk);
        }

        // The shade of an RGB value in sRGB, for example of an own color. An RGB value with equal shares is grey.
        // rgb: the RGB value.
        public static Shade FromRgb(Color rgb)
        {
            return shadesOfRgb.GetOrAdd(rgb.ToArgb(), _ => {
                CielabColor color = CielabColor.FromRgb(rgb);
                return new Shade(color, rgb, PaperColorConverter.Instance.FindCmyk(color, isGrey: rgb.R == rgb.G && rgb.G == rgb.B));
            });
        }

        // The color, relative to the white of the paper.
        public CielabColor Color { get; }

        // The RGB value of the color in sRGB, or the nearest one in each of red, green and blue where sRGB does not have the color.
        public Color Rgb { get; }

        // The CMYK value that prints the color on the paper, or the nearest one where the paper does not have the color.
        public CmykColor Cmyk { get; }

        // The color difference ΔE2000 between the color and that of its CMYK value on the paper.
        public double DifferenceOfCmyk { get; }

        // Does the CMYK value print the color, near enough? The purple of the PMS colors, for example, is outside the colors of the paper.
        public bool IsReachedByCmyk
        {
            get { return DifferenceOfCmyk <= ReachedDifference; }
        }
    }
}
