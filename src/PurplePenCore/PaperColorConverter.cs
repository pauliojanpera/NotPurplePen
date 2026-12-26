using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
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
        // The share of black from which the display shows full black, which the paper does not have.
        private const float FullBlack = 0.999F;

        private PaperColorConverter()
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("PurplePen.Resources.FOGRA51.icc")) {
                byte[] data = new byte[stream.Length];
                stream.ReadExactly(data);
                Profile = new CmykProfile(data);
            }
            coveragesOfColorants = Colorant.ProcessColorants.ToDictionary(colorant => colorant, FindCoverages);
        }

        public static PaperColorConverter Instance { get; } = new PaperColorConverter();

        private readonly Dictionary<Colorant, IReadOnlyList<double>> coveragesOfColorants;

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

        // The part of the paper, from 0 to 1, that a process colorant covers at full tone when the paper has the color of a share of the
        // colorant, for each share from 0 to 255.
        // colorant: the process colorant.
        public IReadOnlyList<double> GetCoverages(Colorant colorant)
        {
            return coveragesOfColorants[colorant];
        }

        // Find the coverages of the shares of a process colorant. The light of the paper is the mean of the light of the blank paper and of the
        // full tone by their areas. Cyan takes the most of the tristimulus value X, magenta and black of Y, and yellow of Z.
        private IReadOnlyList<double> FindCoverages(Colorant colorant)
        {
            double takenByFullTone = TakeLight(255);
            return Enumerable.Range(0, 256).Select(share => Math.Clamp(TakeLight(share) / takenByFullTone, 0, 1)).ToList().AsReadOnly();

            double TakeLight(int share)
            {
                float factor = share / 255F;
                Vector3 light = ToCielab(CmykColor.FromCmyk((colorant == Colorant.Cyan) ? factor : 0, (colorant == Colorant.Magenta) ? factor : 0,
                                                            (colorant == Colorant.Yellow) ? factor : 0, (colorant == Colorant.Black) ? factor : 0)).ToXyz();
                return 1 - ((colorant == Colorant.Cyan) ? light.X : (colorant == Colorant.Yellow) ? light.Z : light.Y);
            }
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
