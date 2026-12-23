using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;

namespace PurplePen
{
    using PurplePen.Graphics2D;
    using PurplePen.MapModel;

    // The conversion of a print with the printing inks of the IOF. The colorants of a place of the print take the light of the paper one
    // after another, as in the shade table PMS, so an IOF color has its shade of the table. A CMYK value has its color on the paper.
    public sealed class IofPrintingInkConverter : IOverprintConverter
    {
        private IofPrintingInkConverter()
        {
        }

        public static IofPrintingInkConverter Instance { get; } = new IofPrintingInkConverter();

        public Color ToColor(CmykColor cmykColor)
        {
            return PaperColorConverter.Instance.ToColor(cmykColor);
        }

        public OverprintColors MakeOverprintColors(IReadOnlyList<Colorant> colorants)
        {
            return new ColorsOfPrint(colorants);
        }

        // The colors of the colorants of a print on each other. The light is the tristimulus values, each divided by that of the paper.
        private sealed class ColorsOfPrint : OverprintColors
        {
            private readonly int[] shiftsOfProcessShares;     // The place of each colorant in the shares of the process colorants, in bits, or -1.
            private readonly Vector3[][] lightOfTints;        // The light that each spot colorant leaves by its share, or null for a process colorant.
            private readonly ConcurrentDictionary<uint, Vector3> lightOfProcessShares = new ConcurrentDictionary<uint, Vector3>();

            // colorants: the colorants.
            public ColorsOfPrint(IReadOnlyList<Colorant> colorants)
            {
                shiftsOfProcessShares = colorants.Select(colorant => colorant.IsProcessColorant ? 8 * Colorant.ProcessColorants.IndexOf(colorant) : -1).ToArray();
                lightOfTints = colorants.Select(colorant => colorant.IsProcessColorant ? null : Enumerable.Range(0, 256).Select(share => GetLight(colorant, ToShare((byte)share))).ToArray()).ToArray();
            }

            public override Color GetColor(ReadOnlySpan<byte> shares)
            {
                const uint fullBlack = 0xFF000000;

                uint processShares = 0;
                Vector3 light = Vector3.One;
                for (int i = 0; i < shares.Length; ++i) {
                    if (shiftsOfProcessShares[i] >= 0)
                        processShares |= (uint)shares[i] << shiftsOfProcessShares[i];
                    else if (shares[i] != 0)
                        light *= lightOfTints[i][shares[i]];
                }

                if (processShares >= fullBlack)
                    return Color.FromArgb(0, 0, 0);
                if (processShares != 0)
                    light *= lightOfProcessShares.GetOrAdd(processShares, GetLightOfProcessShares);
                return (light == Vector3.One) ? Color.White : CielabColor.FromXyz(light).ToRgb();
            }

            // The light that a spot colorant leaves: that of a printing ink of the IOF, as the shade table has it, or that of the CMYK value
            // that shows a spot colorant of the map.
            // colorant: the colorant.
            // share: its share, from 0 to 1.
            private static Vector3 GetLight(Colorant colorant, float share)
            {
                Colorant baseColor = IofPrintingInks.FindBaseColor(colorant);
                return (baseColor != null) ? ShadeTable.Pms.GetLight(baseColor, share) : PaperColorConverter.Instance.ToCielab(colorant.GetAppearance(share)).ToXyz();
            }

            // The light that the process colorants leave: that of their CMYK value on the paper, or that of black alone as the shade table has
            // it.
            // processShares: the shares of cyan, magenta, yellow and black, one byte each, from the lowest.
            private static Vector3 GetLightOfProcessShares(uint processShares)
            {
                float[] shares = Enumerable.Range(0, 4).Select(index => ToShare((byte)(processShares >> 8 * index))).ToArray();
                return ((processShares & 0xFFFFFF) == 0) ? ShadeTable.Pms.GetLight(Colorant.IofBlack, shares[3])
                                                         : PaperColorConverter.Instance.ToCielab(CmykColor.FromCmyk(shares[0], shares[1], shares[2], shares[3])).ToXyz();
            }

            // The share that a byte stands for. The byte of a whole percent is that percent, so that a tint has the light of its percentage.
            private static float ToShare(byte share)
            {
                float percentage = MathF.Round(share / 2.55F) / 100;
                return (InkComponent.ToByte(percentage) == share) ? percentage : share / 255F;
            }
        }
    }
}
