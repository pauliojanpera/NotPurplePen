using System;
using System.Drawing;
using System.IO;
using System.Numerics;
using System.Reflection;

namespace PurplePen
{
    using PurplePen.Graphics2D;
    using PurplePen.MapModel;

    // The conversion of the paper: a CMYK value has the color that offset printing on coated paper gives it, as the
    // characterization data FOGRA51 of Fogra has it, relative to the white of the paper. The profile is
    // Resources/FOGRA51.icc, and Resources/FOGRA51.txt names its source.
    public sealed class PaperColorConverter : IColorConverter
    {
        // The rows of the matrix from the tristimulus values under D50, each divided by that of the white, to the linear red, green
        // and blue of sRGB. The matrix has the chromatic adaptation of Bradford from D50 to the white of sRGB, D65.
        private static readonly Vector3 red = new Vector3(3.0216640F, -1.6168667F, -0.4047080F), green = new Vector3(-0.9437285F, 1.9161415F, 0.0275962F),
                                        blue = new Vector3(0.0693697F, -0.2289914F, 1.1591847F);

        // The share of black from which the display shows full black, which the paper does not have.
        private const float FullBlack = 0.999F;

        private PaperColorConverter()
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("PurplePen.Resources.FOGRA51.icc")) {
                byte[] data = new byte[stream.Length];
                stream.ReadExactly(data);
                Profile = new CmykProfile(data);
            }
        }

        public static PaperColorConverter Instance { get; } = new PaperColorConverter();

        // The profile of the printing condition FOGRA51.
        public CmykProfile Profile { get; }

        // The color of a CMYK value on the paper, relative to the white of the paper.
        // cmykColor: the CMYK value.
        public CielabColor ToCielab(CmykColor cmykColor)
        {
            return Profile.GetColor(InkComponent.BoundFactor(cmykColor.Cyan), InkComponent.BoundFactor(cmykColor.Magenta), InkComponent.BoundFactor(cmykColor.Yellow),
                                    InkComponent.BoundFactor(cmykColor.Black));
        }

        // The color of a CMYK value on the paper as a display shows it, whose white is the white of the paper. A value with all the
        // black is black.
        // cmykColor: the CMYK value.
        public Color ToColor(CmykColor cmykColor)
        {
            int alpha = InkComponent.ToByte(cmykColor.Alpha);
            return (cmykColor.Black > FullBlack) ? Color.FromArgb(alpha, Color.Black) : Color.FromArgb(alpha, ToDisplayColor(ToCielab(cmykColor)));
        }

        // A color in sRGB, or the nearest one in each of red, green and blue where sRGB does not have it.
        // color: the color, relative to the white of the paper.
        private static Color ToDisplayColor(CielabColor color)
        {
            Vector3 xyz = color.ToXyz();
            return Color.FromArgb(Encode(Vector3.Dot(red, xyz)), Encode(Vector3.Dot(green, xyz)), Encode(Vector3.Dot(blue, xyz)));

            static byte Encode(float light) => InkComponent.ToByte((light <= 0.0031308F) ? 12.92F * light : 1.055F * MathF.Pow(light, 1 / 2.4F) - 0.055F);
        }
    }
}
