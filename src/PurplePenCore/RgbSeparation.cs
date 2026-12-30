using System;
using System.Drawing;
using System.Linq;
using System.Numerics;

namespace PurplePen
{
    using PurplePen.Graphics2D;

    // The separation of RGB colors into the process colorants, as a device makes it of the pixels that it prints: a color has the CMYK value whose color
    // on the paper is the nearest one, and grey has black alone (PaperColorConverter.FindCmyk). The search of the nearest value is slow, so the values are
    // searched at equal steps of red, green and blue, each when a color needs it first, and the others are between them.
    internal static class RgbSeparation
    {
        private const int Steps = 9;

        // The shares of cyan, magenta, yellow and black from 0 to 255, by the steps of red, green and blue, of which blue changes fastest.
        private static readonly Lazy<Vector4>[] sharesOfSteps =
            Enumerable.Range(0, Steps * Steps * Steps).Select(i => new Lazy<Vector4>(() => FindShares(i / Steps / Steps, i / Steps % Steps, i % Steps))).ToArray();

        // Separate an RGB color, whose red, green and blue are from 0 to 255. Returns the shares of cyan, magenta, yellow and black from 0 to 255. A color
        // between the steps is in the tetrahedron of the four nearest ones that has the axis of the greys as an edge, so the greys have black alone.
        public static Vector4 Separate(Vector3 rgb)
        {
            Vector3 place = rgb * ((Steps - 1) / 255F);
            (int r, int g, int b) = (Math.Min((int)place.X, Steps - 2), Math.Min((int)place.Y, Steps - 2), Math.Min((int)place.Z, Steps - 2));
            (float Fraction, int Next) x = (place.X - r, Steps * Steps), y = (place.Y - g, Steps), z = (place.Z - b, 1);
            if (x.Fraction < y.Fraction)
                (x, y) = (y, x);
            if (y.Fraction < z.Fraction)
                (y, z) = (z, y);
            if (x.Fraction < y.Fraction)
                (x, y) = (y, x);

            int lowest = (r * Steps + g) * Steps + b, second = lowest + x.Next, third = second + y.Next;
            return Weigh(1 - x.Fraction, lowest) + Weigh(x.Fraction - y.Fraction, second) + Weigh(y.Fraction - z.Fraction, third) + Weigh(z.Fraction, third + z.Next);

            static Vector4 Weigh(float weight, int step) => (weight > 0) ? weight * sharesOfSteps[step].Value : Vector4.Zero;
        }

        // Find the shares at a step of red, green and blue.
        private static Vector4 FindShares(int red, int green, int blue)
        {
            Color color = Color.FromArgb(255 * red / (Steps - 1), 255 * green / (Steps - 1), 255 * blue / (Steps - 1));
            CmykColor cmyk = PaperColorConverter.Instance.FindCmyk(CielabColor.FromRgb(color), isGrey: red == green && green == blue);
            return 255 * new Vector4(cmyk.Cyan, cmyk.Magenta, cmyk.Yellow, cmyk.Black);
        }
    }
}
