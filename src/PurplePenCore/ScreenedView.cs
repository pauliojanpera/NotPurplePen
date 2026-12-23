using System;
using System.Drawing;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

using PurplePen.MapModel;
using PurplePen.Graphics2D;
using Matrix = PurplePen.Graphics2D.Matrix;

namespace PurplePen
{
    // The screened view of a map display (PresentationDrawing.ScreenedView): it shows the bits that a target device gets when it
    // prints a page, and not the colorants on paper. The view draws its area at the resolution of the device on the
    // four-color route (FourColorRoute), so its bits are those that the route gives to the device. Where a pixel of the view
    // covers several result pixels, it shows the mean of their light, as the eye joins the dots of a print into a tone. A
    // screened view does not change after it is made, and two are equal when they show the same.
    public sealed class ScreenedView : IEquatable<ScreenedView>
    {
        // The most result pixels that a pixel of the view covers when the view shows the exact bits. Beyond it, they cannot
        // be told apart, and the input of the reduction follows the resolution of the view.
        private const double MaxExactPixels = 1;

        // The subsamples of a coarse input to a pixel of the view. The time of a drawing follows the pixels of the view, and a
        // map that fills only a part of the view is drawn finer.
        private const int CoarseSubsamplesOfPixel = 16;

        // Make a screened view.
        // targetDevice: the device.
        // page: the page on the map, whose top left corner is the place of the first result pixel, unless the page is turned.
        // scaleRatio: the ratio of the print scale to the map scale (CourseView.ScaleRatio).
        // isTurned: whether the device gets the page turned a quarter turn clockwise. The view does not turn, but its bits are
        //   those of the turned page.
        // methods: the depth reduction methods of the event.
        public ScreenedView(DeviceProfile targetDevice, RectangleF page, float scaleRatio, bool isTurned, DepthReductionMethods methods)
        {
            TargetDevice = targetDevice;
            Page = page;
            ScaleRatio = scaleRatio;
            IsTurned = isTurned;
            Methods = methods;
        }

        public DeviceProfile TargetDevice { get; }
        public RectangleF Page { get; }
        public float ScaleRatio { get; }
        public bool IsTurned { get; }
        public DepthReductionMethods Methods { get; }

        // Draw an area of the map onto a graphics target.
        // mapDisplay: the map display.
        // target: the graphics target.
        // area: the area, in map coordinates.
        // pixelSize: the size of a pixel of the view, in map coordinates.
        // colorConverter: gives the color of each combination of the process colorants at full tone.
        // throwOnCancel: called now and then to throw if the drawing is to stop, or null.
        public void Draw(MapDisplay mapDisplay, IGraphicsTarget target, RectangleF area, float pixelSize, IColorConverter colorConverter, Action throwOnCancel)
        {
            using (DrawingTurn turn = new DrawingTurn(GetOrder(area, mapDisplay.Bounds, pixelSize), throwOnCancel))
            using (IGraphicsBitmap bitmap = DrawBitmap(mapDisplay, area, pixelSize, colorConverter, turn, throwOnCancel))
                target.DrawBitmap(bitmap, area, BitmapScaling.NearestNeighbor);
        }

        // The order of the turn of a drawing. A viewer draws the visible area, its surroundings and the whole map at the same
        // time, and shows the last two until the next visible area is ready. So the smallest area goes first, and the whole
        // map last, as the visible area can be larger than it.
        // area: the area of the drawing.
        // bounds: the bounds of the map.
        // pixelSize: the size of a pixel of the view.
        private static float GetOrder(RectangleF area, RectangleF bounds, float pixelSize)
        {
            bool isWholeMap = Math.Abs(area.Left - bounds.Left) < pixelSize && Math.Abs(area.Top - bounds.Top) < pixelSize
                              && Math.Abs(area.Right - bounds.Right) < pixelSize && Math.Abs(area.Bottom - bounds.Bottom) < pixelSize;
            return isWholeMap ? float.MaxValue : area.Width * area.Height;
        }

        // Draw an area of the map into a bitmap with the pixels of the view.
        // mapDisplay, area, pixelSize, colorConverter, throwOnCancel: as in the drawing onto a graphics target.
        // turn: the turn of the drawing, which gives way after each band.
        private IGraphicsBitmap DrawBitmap(MapDisplay mapDisplay, RectangleF area, float pixelSize, IColorConverter colorConverter, DrawingTurn turn, Action throwOnCancel)
        {
            Size size = new Size(Math.Max(1, (int)Math.Round(area.Width / pixelSize)), Math.Max(1, (int)Math.Round(area.Height / pixelSize)));
            if (IsTurned)
                size = new Size(size.Height, size.Width);
            FourColorRoute route = new FourColorRoute(mapDisplay, TargetDevice, Page, ScaleRatio, IsTurned, mapDisplay.GetDepthReductionMethodSource(Methods));
            RectangleF areaInPixels = Geometry.TransformRectangle(route.MapToPixels, area);
            LightOfPixels light = new LightOfPixels(size, areaInPixels, colorConverter);
            Action<Rectangle, byte[][][]> receiveBand = (band, bits) => {
                light.Add(band, bits);
                turn.GiveWay();
            };

            // Outside the map and the course, the page is blank.
            RectangleF drawn = Geometry.TransformRectangle(route.MapToPixels, RectangleF.Inflate(mapDisplay.Bounds, 5, 5));
            drawn.Intersect(areaInPixels);
            if (!drawn.IsEmpty) {
                Rectangle pixels = Rectangle.FromLTRB((int)Math.Floor(drawn.Left), (int)Math.Floor(drawn.Top), (int)Math.Ceiling(drawn.Right), (int)Math.Ceiling(drawn.Bottom));
                if (light.PixelsAcross * light.PixelsDown <= MaxExactPixels)
                    route.Reduce(pixels, receiveBand, throwOnCancel);
                else
                    route.ReduceCoarsely(pixels, CoarseSubsamplesOfPixel * size.Width * size.Height, receiveBand, throwOnCancel);
            }
            return light.ToBitmap(IsTurned);
        }

        public bool Equals(ScreenedView other)
        {
            return other != null && TargetDevice.Equals(other.TargetDevice) && Page == other.Page && ScaleRatio == other.ScaleRatio && IsTurned == other.IsTurned && Methods.Equals(other.Methods);
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as ScreenedView);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(TargetDevice, Page, ScaleRatio, IsTurned, Methods);
        }

        // The light of the pixels of a view: each gets the mean light of the result pixels that it covers, by the area that
        // it covers of each. A combination of the process colorants takes from the light of the paper, which is white, so a
        // result pixel without colorants needs no calculation.
        private sealed class LightOfPixels
        {
            private const int StepsOfLight = 1 << 14;

            // For each byte of bits of a colorant, eight bytes with the bits: 1 for an inked result pixel, otherwise 0.
            private static readonly ulong[] bytesOfBits = MakeBytesOfBits();

            private readonly Size size;                              // The pixels of the view, turned as the page.
            private readonly double left, top;                       // The first pixel of the view, in result pixels of the page.
            private readonly Vector4[] lightTakenByCombination;      // By the bits of the process colorants, the first in the lowest bit.
            private readonly Vector4[] lightTaken;                   // By pixel of the view, from the top left, times the area of a pixel.

            // Make the light of a view without colorants.
            // size: the pixels of the view, across and down the page as the device gets it.
            // areaInPixels: the area of the view, in result pixels from the top left corner of the page.
            // colorConverter: gives the color of each combination.
            public LightOfPixels(Size size, RectangleF areaInPixels, IColorConverter colorConverter)
            {
                this.size = size;
                left = areaInPixels.Left;
                top = areaInPixels.Top;
                PixelsAcross = (double)areaInPixels.Width / size.Width;
                PixelsDown = (double)areaInPixels.Height / size.Height;
                lightTaken = new Vector4[size.Width * size.Height];

                lightTakenByCombination = new Vector4[1 << Colorant.ProcessColorants.Count];
                for (int combination = 1; combination < lightTakenByCombination.Length; ++combination) {
                    Color color = colorConverter.ToColor(CmykColor.FromCmyk(combination & 1, (combination >> 1) & 1, (combination >> 2) & 1, (combination >> 3) & 1));
                    lightTakenByCombination[combination] = Vector4.One - new Vector4(ToLight(color.R), ToLight(color.G), ToLight(color.B), 1);
                }
            }

            // The result pixels that a pixel of the view covers, across and down.
            public double PixelsAcross { get; }
            public double PixelsDown { get; }

            // Add a band of result pixels.
            // band: the result pixels, from the top left corner of the page.
            // bits: for each row of the band, the bits of each process colorant.
            public void Add(Rectangle band, byte[][][] bits)
            {
                int firstRow = Math.Max(0, (int)Math.Floor((band.Top - top) / PixelsDown)), endRow = Math.Min(size.Height, (int)Math.Ceiling((band.Bottom - top) / PixelsDown));
                Overlap[] overlapsAcross = new Overlap[size.Width];
                for (int x = 0; x < size.Width; ++x)
                    overlapsAcross[x] = new Overlap(left + x * PixelsAcross - band.Left, PixelsAcross, band.Width);

                Parallel.For(firstRow, endRow, () => new ulong[(band.Width + 7) / 8], (y, state, combinationsOfBytes) => {
                    ReadOnlySpan<byte> combinations = MemoryMarshal.AsBytes(combinationsOfBytes.AsSpan());
                    Span<Vector4> lightTakenOfRow = lightTaken.AsSpan(y * size.Width, size.Width);
                    Overlap down = new Overlap(top + y * PixelsDown - band.Top, PixelsDown, band.Height);
                    for (int row = down.First; row <= down.Last; ++row) {
                        if (!ReadCombinations(bits[row], combinationsOfBytes))
                            continue;
                        float areaDown = down.GetLength(row);
                        for (int x = 0; x < overlapsAcross.Length; ++x) {
                            Overlap across = overlapsAcross[x];
                            if (across.Last < across.First)
                                continue;
                            Vector4 taken = lightTakenByCombination[combinations[across.First]] * across.LengthOfFirst;
                            for (int column = across.First + 1; column < across.Last; ++column)
                                taken += lightTakenByCombination[combinations[column]];
                            if (across.Last > across.First)
                                taken += lightTakenByCombination[combinations[across.Last]] * across.LengthOfLast;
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

            // The view as a bitmap, whose rows go up the map, as the rows of the map coordinates.
            // isTurned: whether the page is turned a quarter turn clockwise, which the bitmap turns back.
            public IGraphicsBitmap ToBitmap(bool isTurned)
            {
                byte[] codes = new byte[StepsOfLight + 1];
                for (int i = 0; i < codes.Length; ++i)
                    codes[i] = ToCode((float)i / StepsOfLight);

                Size bitmapSize = isTurned ? new Size(size.Height, size.Width) : size;
                IGraphicsBitmap bitmap = Services.BitmapLoader.CreateEmptyBitmap(bitmapSize.Width, bitmapSize.Height);
                float area = (float)(PixelsAcross * PixelsDown);
                byte[] rgb = new byte[3 * bitmapSize.Width];
                for (int y = 0; y < bitmapSize.Height; ++y) {
                    for (int x = 0; x < bitmapSize.Width; ++x) {
                        int pixel = isTurned ? x * size.Width + size.Width - 1 - y : y * size.Width + x;
                        Vector4 steps = Vector4.Clamp(Vector4.One - lightTaken[pixel] / area, Vector4.Zero, Vector4.One) * StepsOfLight + new Vector4(0.5F);
                        rgb[3 * x] = codes[(int)steps.X];
                        rgb[3 * x + 1] = codes[(int)steps.Y];
                        rgb[3 * x + 2] = codes[(int)steps.Z];
                    }
                    bitmap.SetRowRgb(bitmapSize.Height - 1 - y, rgb);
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
}
