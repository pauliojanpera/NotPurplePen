using System;
using System.Drawing;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

using PurplePen.MapModel;
using PurplePen.Graphics2D;

namespace PurplePen
{
    // The light of the pixels of a view of a page: each gets the mean light of the part of the page that it covers. The process colorants
    // take from the light of the paper, which is white, so a part of the page without colorants needs no calculation.
    internal abstract class LightOfPixels
    {
        private const int StepsOfLight = 1 << 14;

        private readonly Vector4[] lightTaken;          // By pixel of the view, from the top left, times the area of a pixel.

        // Make the light of a view without colorants.
        // size: the pixels of the view, across and down.
        // areaInPixels: the area of the view, in result pixels from the top left corner of the page.
        // colorConverter: gives the color of each combination of the process colorants at full tone.
        protected LightOfPixels(Size size, RectangleF areaInPixels, IColorConverter colorConverter)
        {
            Size = size;
            Left = areaInPixels.Left;
            Top = areaInPixels.Top;
            PixelsAcross = (double)areaInPixels.Width / size.Width;
            PixelsDown = (double)areaInPixels.Height / size.Height;
            lightTaken = new Vector4[size.Width * size.Height];

            LightTakenByCombination = new Vector4[1 << Colorant.ProcessColorants.Count];
            for (int combination = 1; combination < LightTakenByCombination.Length; ++combination) {
                Color color = colorConverter.ToColor(CmykColor.FromCmyk(combination & 1, (combination >> 1) & 1, (combination >> 2) & 1, (combination >> 3) & 1));
                LightTakenByCombination[combination] = Vector4.One - new Vector4(ToLight(color.R), ToLight(color.G), ToLight(color.B), 1);
            }
        }

        // The pixels of the view, across and down.
        public Size Size { get; }

        // The place of the first pixel of the view, in result pixels of the page.
        public double Left { get; }
        public double Top { get; }

        // The result pixels that a pixel of the view covers, across and down.
        public double PixelsAcross { get; }
        public double PixelsDown { get; }

        // The light that each combination of the process colorants takes, by the bits of the colorants, the first in the lowest bit.
        protected Vector4[] LightTakenByCombination { get; }

        // The result pixels beside those of the view, across and down, that change its light.
        public virtual Size Reach
        {
            get { return Size.Empty; }
        }

        // Add a band of result pixels. The bands come in their order down the page, one next to the other.
        // band: the result pixels, from the top left corner of the page.
        // bits: for each row of the band, the bits of each process colorant.
        public abstract void Add(Rectangle band, byte[][][] bits);

        // Add what the last band leaves.
        public virtual void Finish()
        {
        }

        // The light that is taken from a row of the pixels of the view, to which a band adds.
        // y: the row.
        protected Span<Vector4> GetLightTaken(int y)
        {
            return lightTaken.AsSpan(y * Size.Width, Size.Width);
        }

        // The view as a bitmap, whose rows go down the page.
        public IGraphicsBitmap ToBitmap()
        {
            byte[] codes = new byte[StepsOfLight + 1];
            for (int i = 0; i < codes.Length; ++i)
                codes[i] = ToCode((float)i / StepsOfLight);

            IGraphicsBitmap bitmap = Services.BitmapLoader.CreateEmptyBitmap(Size.Width, Size.Height);
            float area = (float)(PixelsAcross * PixelsDown);
            byte[] rgb = new byte[3 * Size.Width];
            for (int y = 0; y < Size.Height; ++y) {
                for (int x = 0; x < Size.Width; ++x) {
                    Vector4 steps = Vector4.Clamp(Vector4.One - lightTaken[y * Size.Width + x] / area, Vector4.Zero, Vector4.One) * StepsOfLight + new Vector4(0.5F);
                    rgb[3 * x] = codes[(int)steps.X];
                    rgb[3 * x + 1] = codes[(int)steps.Y];
                    rgb[3 * x + 2] = codes[(int)steps.Z];
                }
                bitmap.SetRowRgb(y, rgb);
            }
            return bitmap;
        }

        // The light of a component of sRGB, from 0 to 1 (IEC 61966-2-1).
        private static float ToLight(byte code)
        {
            double component = code / 255.0;
            return (float)((component <= 0.04045) ? component / 12.92 : Math.Pow((component + 0.055) / 1.055, 2.4));
        }

        // The component of sRGB of a light, from 0 to 1 (IEC 61966-2-1).
        private static byte ToCode(float light)
        {
            return (byte)Math.Round(255 * ((light <= 0.0031308) ? 12.92 * light : 1.055 * Math.Pow(light, 1 / 2.4) - 0.055));
        }
    }

    // The light of the bits that a device gets: a result pixel has the color of its bits over its whole area.
    internal sealed class LightOfBits : LightOfPixels
    {
        // For each byte of bits of a colorant, eight bytes with the bits: 1 for an inked result pixel, otherwise 0.
        private static readonly ulong[] bytesOfBits = MakeBytesOfBits();

        // size, areaInPixels, colorConverter: as of any light.
        public LightOfBits(Size size, RectangleF areaInPixels, IColorConverter colorConverter)
            : base(size, areaInPixels, colorConverter)
        {
        }

        public override void Add(Rectangle band, byte[][][] bits)
        {
            int firstRow = Math.Max(0, (int)Math.Floor((band.Top - Top) / PixelsDown)), endRow = Math.Min(Size.Height, (int)Math.Ceiling((band.Bottom - Top) / PixelsDown));
            Overlap[] overlapsAcross = new Overlap[Size.Width];
            for (int x = 0; x < Size.Width; ++x)
                overlapsAcross[x] = new Overlap(Left + x * PixelsAcross - band.Left, PixelsAcross, band.Width);

            Parallel.For(firstRow, endRow, () => new ulong[(band.Width + 7) / 8], (y, state, combinationsOfBytes) => {
                ReadOnlySpan<byte> combinations = MemoryMarshal.AsBytes(combinationsOfBytes.AsSpan());
                Span<Vector4> lightTakenOfRow = GetLightTaken(y);
                Overlap down = new Overlap(Top + y * PixelsDown - band.Top, PixelsDown, band.Height);
                for (int row = down.First; row <= down.Last; ++row) {
                    if (!ReadCombinations(bits[row], combinationsOfBytes))
                        continue;
                    float areaDown = down.GetLength(row);
                    for (int x = 0; x < overlapsAcross.Length; ++x) {
                        Overlap across = overlapsAcross[x];
                        if (across.Last < across.First)
                            continue;
                        Vector4 taken = LightTakenByCombination[combinations[across.First]] * across.LengthOfFirst;
                        for (int column = across.First + 1; column < across.Last; ++column)
                            taken += LightTakenByCombination[combinations[column]];
                        if (across.Last > across.First)
                            taken += LightTakenByCombination[combinations[across.Last]] * across.LengthOfLast;
                        lightTakenOfRow[x] += taken * areaDown;
                    }
                }
                return combinationsOfBytes;
            }, combinationsOfBytes => { });
        }

        // Read the combinations of the process colorants in a row of result pixels from their bits. Returns false, and
        // reads nothing, for a row without colorants.
        // bits: the bits of each process colorant.
        // combinationsOfBytes: gets for each byte of the bits the combinations of its eight result pixels, each a byte.
        private static bool ReadCombinations(byte[][] bits, ulong[] combinationsOfBytes)
        {
            if (Array.TrueForAll(bits, bitsOfColorant => bitsOfColorant.AsSpan().IndexOfAnyExcept((byte)0) < 0))
                return false;

            Array.Clear(combinationsOfBytes);
            for (int k = 0; k < bits.Length; ++k) {
                byte[] bitsOfColorant = bits[k];
                for (int i = 0; i < combinationsOfBytes.Length; ++i)
                    combinationsOfBytes[i] |= bytesOfBits[bitsOfColorant[i]] << k;
            }
            return true;
        }

        private static ulong[] MakeBytesOfBits()
        {
            ulong[] bytesOfBits = new ulong[256];
            Span<byte> bytes = MemoryMarshal.AsBytes(bytesOfBits.AsSpan());
            for (int i = 0; i < bytes.Length; ++i)
                bytes[i] = (byte)((i / 8 >> (7 - i % 8)) & 1);
            return bytesOfBits;
        }

        // The part of a row or a column of result pixels that a pixel of the view covers: the first and the last result
        // pixel, and the length that it covers of each. It covers the result pixels between them whole.
        private readonly struct Overlap
        {
            public readonly int First, Last;
            public readonly float LengthOfFirst, LengthOfLast;

            // start, length: the place and the length of the pixel of the view, in result pixels.
            // count: the number of the result pixels.
            public Overlap(double start, double length, int count)
            {
                double end = start + length;
                First = Math.Max(0, (int)Math.Floor(start));
                Last = Math.Min(count, (int)Math.Ceiling(end)) - 1;
                LengthOfFirst = (float)(Math.Min(end, First + 1) - Math.Max(start, First));
                LengthOfLast = (float)(Math.Min(end, Last + 1) - Math.Max(start, Last));
            }

            public float GetLength(int pixel)
            {
                return (pixel == First) ? LengthOfFirst : (pixel == Last) ? LengthOfLast : 1;
            }
        }
    }
}
