using PurplePen.MapModel;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PurplePen
{
    // A depth reduction method: it reduces the colorant separation of a colorant from a share of 8 bits to 1 bit in
    // each sample. A share of 0 leaves a sample blank, and a share of 255 inks it.
    public abstract class DepthReductionMethod
    {
        // The default methods of the process colorants: clustered-dot screens at 0, 18.4, 45 and 71.6 degrees, 95 to
        // 106 lines to an inch. On the device of the print queue, a lone device pixel takes little toner, and a blank
        // half of a device pixel beside an inked half fills with toner (brother-revisited, FINE_RASTER.md, section
        // 5.4), so a screen that grows its dots in clusters keeps the tones better than one that scatters single
        // samples.
        private static readonly Dictionary<Colorant, DepthReductionMethod> defaultMethods = new Dictionary<Colorant, DepthReductionMethod> {
            { Colorant.Cyan, ThresholdMethod.ClusteredDotScreen(6, 2) },
            { Colorant.Magenta, ThresholdMethod.ClusteredDotScreen(2, 6) },
            { Colorant.Yellow, ThresholdMethod.ClusteredDotScreen(6, 0) },
            { Colorant.Black, ThresholdMethod.ClusteredDotScreen(4, 4) },
        };

        // Reduce a row of shares, from 0 to 255, to bits: one bit to a sample, the first sample in the high bit of the
        // first byte, as a row of a TIFF of 1 bit holds them. A bit of 1 inks its sample.
        // row: the row of the image, from 0 at the top.
        // shares: the share of the colorant in each sample of the row.
        // width: the number of samples of the row.
        // bits: the bits of the row, at least (width + 7) / 8 bytes.
        public abstract void ReduceRow(int row, byte[] shares, int width, byte[] bits);

        // The method of a process colorant. No colorant carries a method of its own (NotPurplePen's draft 031), so each
        // process colorant has its default method.
        public static DepthReductionMethod OfProcessColorant(Colorant colorant)
        {
            DepthReductionMethod method;
            if (!defaultMethods.TryGetValue(colorant, out method))
                throw new ArgumentException("A process colorant has a depth reduction method; " + colorant + " is not one.", nameof(colorant));
            return method;
        }
    }

    // A threshold method: a sample is inked when its share reaches the threshold of its place in an array of
    // thresholds that tiles the image.
    public sealed class ThresholdMethod : DepthReductionMethod
    {
        private readonly int tileWidth, tileHeight;
        private readonly byte[] thresholds;   // tileWidth × tileHeight, row by row, each from 1 to 255

        // Make a threshold method from an array of thresholds.
        // tileWidth, tileHeight: the size of the array, in samples.
        // thresholds: the thresholds, row by row, each from 1 to 255.
        public ThresholdMethod(int tileWidth, int tileHeight, byte[] thresholds)
        {
            if (tileWidth <= 0 || tileHeight <= 0 || thresholds.Length != tileWidth * tileHeight)
                throw new ArgumentException("The thresholds fill an array of tileWidth × tileHeight samples.");
            if (thresholds.Any(threshold => threshold == 0))
                throw new ArgumentException("A threshold of 0 would ink a blank sample.");

            this.tileWidth = tileWidth;
            this.tileHeight = tileHeight;
            this.thresholds = (byte[])thresholds.Clone();
        }

        public int TileWidth
        {
            get { return tileWidth; }
        }

        public int TileHeight
        {
            get { return tileHeight; }
        }

        // The threshold of a sample of the image.
        public byte ThresholdAt(int x, int y)
        {
            return thresholds[(y % tileHeight) * tileWidth + x % tileWidth];
        }

        public override void ReduceRow(int row, byte[] shares, int width, byte[] bits)
        {
            Array.Clear(bits, 0, (width + 7) / 8);
            int rowStart = (row % tileHeight) * tileWidth;
            int column = 0;
            for (int x = 0; x < width; ++x) {
                if (shares[x] >= thresholds[rowStart + column])
                    bits[x >> 3] |= (byte)(0x80 >> (x & 7));
                if (++column == tileWidth)
                    column = 0;
            }
        }

        // A clustered-dot screen of round dots, with the Euclidean spot function, on the grid of 1200 × 600 samples to an
        // inch: two samples across to each device pixel of 1/600 in. The centers of the dots are the lattice of the
        // vectors (a, b) and (-b, a), in device pixels, x to the right and y down. So the screen has 600 / sqrt(a² + b²)
        // lines to an inch at the angle atan(b / a), and a cell of the lattice holds 2 (a² + b²) samples, which give its
        // levels. A dot grows from the center of its cell, one sample at a time; past half its cell, the dots join at the
        // corners of the cells.
        // a, b: the vector of the lattice, a > 0 and b >= 0.
        public static ThresholdMethod ClusteredDotScreen(int a, int b)
        {
            if (a <= 0 || b < 0)
                throw new ArgumentException("The vector of the lattice has a > 0 and b >= 0.");

            int squaredLength = a * a + b * b;
            int divisor = GreatestCommonDivisor(a, b);
            int tileWidth = 2 * squaredLength / divisor;
            int tileHeight = squaredLength / divisor;
            int samplesInCell = 2 * squaredLength;

            // The place of a sample in its cell, in steps of 1 / (4 (a² + b²)) of the cell along each vector: the center
            // of sample (i, j) is at ((2i + 1) / 4, (4j + 2) / 4) device pixels. Each cell is a translation of the others
            // by whole samples, so the samples of each cell have the same places.
            int steps = 4 * squaredLength;
            var placeOfSample = new (int along, int across)[tileWidth * tileHeight];
            for (int j = 0; j < tileHeight; ++j) {
                for (int i = 0; i < tileWidth; ++i) {
                    int along = Modulo((2 * i + 1) * a + (4 * j + 2) * b, steps);
                    int across = Modulo(-(2 * i + 1) * b + (4 * j + 2) * a, steps);
                    placeOfSample[j * tileWidth + i] = (along, across);
                }
            }

            // The places in the order that the dot inks them: by the spot function, highest first.
            List<(int along, int across)> order = placeOfSample.Distinct()
                .OrderByDescending(place => EuclideanSpot(place.along, place.across, steps))
                .ThenBy(place => place.across)
                .ThenBy(place => place.along)
                .ToList();
            if (order.Count != samplesInCell)
                throw new InvalidOperationException("A cell of the screen holds " + order.Count + " places, not " + samplesInCell + ".");

            // The k-th place to be inked has the threshold at which the share passes (k + 1/2) / n of 255.
            var thresholdOfPlace = new Dictionary<(int, int), byte>();
            for (int k = 0; k < order.Count; ++k)
                thresholdOfPlace[order[k]] = (byte)((2 * k + 1) * 255 / (2 * samplesInCell) + 1);

            byte[] thresholds = placeOfSample.Select(place => thresholdOfPlace[place]).ToArray();
            return new ThresholdMethod(tileWidth, tileHeight, thresholds);
        }

        // The Euclidean spot function at a place of a cell: 1 at the center, falling to -1 at the corners, and higher
        // inside the square whose corners are the middles of the sides of the cell than outside it.
        private static double EuclideanSpot(int along, int across, int steps)
        {
            double x = Math.Abs(2.0 * along / steps - 1);
            double y = Math.Abs(2.0 * across / steps - 1);
            if (x + y <= 1)
                return 1 - (x * x + y * y);
            else
                return (x - 1) * (x - 1) + (y - 1) * (y - 1) - 1;
        }

        private static int GreatestCommonDivisor(int a, int b)
        {
            while (b != 0) {
                int remainder = a % b;
                a = b;
                b = remainder;
            }
            return a;
        }

        private static int Modulo(int value, int divisor)
        {
            int remainder = value % divisor;
            return (remainder < 0) ? remainder + divisor : remainder;
        }
    }
}
