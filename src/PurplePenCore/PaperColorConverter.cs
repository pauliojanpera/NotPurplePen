using System;
using System.Drawing;
using System.IO;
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
            return (cmykColor.Black > FullBlack) ? Color.FromArgb(alpha, Color.Black) : Color.FromArgb(alpha, ToCielab(cmykColor).ToRgb());
        }

        // The CMYK value that prints a color on the paper, or the nearest one that the paper has (CmykProfile.FindNearest).
        // color: the color, relative to the white of the paper.
        // isGrey: whether the color is grey or black, which prints with black alone.
        public CmykColor FindCmyk(CielabColor color, bool isGrey)
        {
            return Profile.FindNearest(color, isGrey);
        }
    }
}
