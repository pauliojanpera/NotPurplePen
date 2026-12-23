using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace PurplePen.MapModel
{
    using PurplePen.Graphics2D;

    // A color conversion that gives a color also to the colorants of a print where they lie on each other, and not only to a CMYK
    // value.
    public interface IOverprintConverter : IColorConverter
    {
        // Make the colors of colorants on each other.
        // colorants: the colorants, in the order in which the colors take their shares.
        OverprintColors MakeOverprintColors(IReadOnlyList<Colorant> colorants);
    }

    // The colors in which a display shows the colorants of a print on each other, by the share of each colorant. Several threads can
    // use them at the same time.
    public abstract class OverprintColors
    {
        // The colors of colorants on each other with a color conversion: those that the conversion gives (IOverprintConverter), or the
        // products of the tints of the colorants.
        // colorants: the colorants, in the order in which the colors take their shares.
        // colorConverter: the color conversion of the drawing.
        public static OverprintColors Create(IReadOnlyList<Colorant> colorants, IColorConverter colorConverter)
        {
            return (colorConverter as IOverprintConverter)?.MakeOverprintColors(colorants) ?? new ProductsOfTints(colorants, colorConverter);
        }

        // The color of a place of the print. White is the paper.
        // shares: the share of each colorant, from 0 to 255, as a colorant separation has it.
        public abstract Color GetColor(ReadOnlySpan<byte> shares);

        // The products of the tints of colorants. The process colorants give one tint together, that of their CMYK value.
        private sealed class ProductsOfTints : OverprintColors
        {
            private readonly IReadOnlyList<Colorant> colorants;
            private readonly IColorConverter colorConverter;
            private readonly int[] shiftsOfProcessShares;     // The place of each colorant in the shares of the process colorants, in bits, or -1.
            private readonly ConcurrentDictionary<uint, Color> tintsOfProcessShares = new ConcurrentDictionary<uint, Color>();
            private readonly int[][] tintsOfSpotColorants;    // The ARGB values of the tints of each spot colorant by its share, or 0 before the first use.

            public ProductsOfTints(IReadOnlyList<Colorant> colorants, IColorConverter colorConverter)
            {
                this.colorants = colorants;
                this.colorConverter = colorConverter;
                shiftsOfProcessShares = colorants.Select(colorant => colorant.IsProcessColorant ? 8 * Colorant.ProcessColorants.IndexOf(colorant) : -1).ToArray();
                tintsOfSpotColorants = colorants.Select(colorant => colorant.IsProcessColorant ? null : new int[256]).ToArray();
            }

            public override Color GetColor(ReadOnlySpan<byte> shares)
            {
                uint processShares = 0;
                for (int i = 0; i < shares.Length; ++i) {
                    if (shiftsOfProcessShares[i] >= 0)
                        processShares |= (uint)shares[i] << shiftsOfProcessShares[i];
                }

                Color color = (processShares == 0) ? Color.White : tintsOfProcessShares.GetOrAdd(processShares, ConvertProcessShares);
                for (int i = 0; i < shares.Length; ++i) {
                    if (shiftsOfProcessShares[i] < 0 && shares[i] != 0) {
                        Color tint = GetTint(i, shares[i]);
                        color = Color.FromArgb(MultiplyLight(color.R, tint.R), MultiplyLight(color.G, tint.G), MultiplyLight(color.B, tint.B));
                    }
                }
                return color;
            }

            // The tint of the process colorants.
            // processShares: the shares of cyan, magenta, yellow and black, one byte each, from the lowest.
            private Color ConvertProcessShares(uint processShares)
            {
                return colorConverter.ToColor(CmykColor.FromCmyk((processShares & 0xFF) / 255F, (processShares >> 8 & 0xFF) / 255F, (processShares >> 16 & 0xFF) / 255F, (processShares >> 24) / 255F));
            }

            // The tint of a spot colorant.
            // index: the index of the colorant.
            // share: its share.
            private Color GetTint(int index, byte share)
            {
                int argb = tintsOfSpotColorants[index][share];
                if (argb == 0)
                    tintsOfSpotColorants[index][share] = argb = colorConverter.ToColor(colorants[index].GetAppearance(share / 255F)).ToArgb();
                return Color.FromArgb(argb);
            }

            // The red, green or blue of a place where two tints overprint: their product.
            // first, second: the red, green or blue of the tints, from 0 to 255.
            private static int MultiplyLight(int first, int second)
            {
                return (first * second + 127) / 255;
            }
        }
    }
}
