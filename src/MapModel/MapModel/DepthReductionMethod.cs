using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace PurplePen.MapModel
{
    // The spot function of an AM screen: it gives the order in which a dot inks the places of its cell, from the place
    // with the highest value.
    public enum SpotFunction
    {
        Euclidean,      // Round dots, which join at the corners of the cells past half their cell.
    }

    // A depth reduction method: it reduces the colorant separation of a colorant from a share of 8 bits to 1 bit in
    // each sample. A share of 0 leaves a sample blank, and a share of 255 inks it. An ink and a colorant can carry a
    // method (Ink.DepthReductionMethod, Colorant.DepthReductionMethod). A method does not change after it is made, so
    // that inks can share it.
    public abstract class DepthReductionMethod
    {
        // The default methods of the process colorants in an export: clustered-dot screens at 0, 18.4, 45 and 71.6
        // degrees, 95 to 106 lines to an inch.
        private static readonly Dictionary<Colorant, DepthReductionMethod> defaultMethods = new Dictionary<Colorant, DepthReductionMethod> {
            { Colorant.Cyan, ThresholdMethod.ClusteredDotScreen(6, 2) },
            { Colorant.Magenta, ThresholdMethod.ClusteredDotScreen(2, 6) },
            { Colorant.Yellow, ThresholdMethod.ClusteredDotScreen(6, 0) },
            { Colorant.Black, ThresholdMethod.ClusteredDotScreen(4, 4) },
        };

        private readonly string name;

        // Make a method.
        // name: the name of the method.
        protected DepthReductionMethod(string name)
        {
            if (name == null)
                throw new ArgumentNullException(nameof(name));
            this.name = name;
        }

        // The name of the method.
        public string Name
        {
            get { return name; }
        }

        // The method on the grid of a device: an AM screen with its array for that grid (ThresholdMethod). Other methods
        // are the same on each grid.
        // samplesPerInchAcross, samplesPerInchDown: the samples to an inch of the grid.
        public virtual DepthReductionMethod OnGrid(int samplesPerInchAcross, int samplesPerInchDown)
        {
            return this;
        }

        // The default method of a process colorant in an export, which the colorant gets when neither its ink nor it has
        // a method (SelectMethods).
        // colorant: the process colorant.
        public static DepthReductionMethod OfProcessColorant(Colorant colorant)
        {
            DepthReductionMethod method;
            if (!defaultMethods.TryGetValue(colorant, out method))
                throw new ArgumentException("A process colorant has a default depth reduction method; " + colorant + " is not one.", nameof(colorant));
            return method;
        }

        // The methods that reduce colorants of an ink, one for each colorant in the order given: the method of the ink for
        // all of them. Without it, the method of each colorant, and without that, the default method of the export for
        // the colorant.
        // ink: the ink, or null for colorants without an ink.
        // colorants: the colorants.
        // defaultOfExport: gives the default method of the export for a colorant, or null where the export has none. Null
        //   for an export without defaults.
        // Throws MissingDepthReductionMethodException for a colorant that gets no method.
        public static DepthReductionMethod[] SelectMethods(Ink ink, IReadOnlyList<Colorant> colorants, Func<Colorant, DepthReductionMethod> defaultOfExport)
        {
            DepthReductionMethod[] methods = new DepthReductionMethod[colorants.Count];
            for (int i = 0; i < methods.Length; ++i) {
                DepthReductionMethod method = (ink != null) ? ink.DepthReductionMethod : null;
                if (method == null)
                    method = colorants[i].DepthReductionMethod;
                if (method == null && defaultOfExport != null)
                    method = defaultOfExport(colorants[i]);
                if (method == null)
                    throw new MissingDepthReductionMethodException(colorants[i], ink);
                methods[i] = method;
            }
            return methods;
        }

        public override string ToString()
        {
            return name;
        }
    }

    // The failure of an export in which a colorant gets no depth reduction method: neither its ink nor the colorant has
    // one, and the export has no default for it (DepthReductionMethod.SelectMethods).
    public sealed class MissingDepthReductionMethodException : Exception
    {
        // Make the failure.
        // colorant: the colorant without a method.
        // ink: the ink of the colorant, or null.
        public MissingDepthReductionMethodException(Colorant colorant, Ink ink)
            : base((ink != null) ? string.Format("The colorant '{0}' of the ink '{1}' has no depth reduction method, and the ink and the export have none.", colorant.Name, ink.Name)
                                 : string.Format("The colorant '{0}' has no depth reduction method, and the export has none for it.", colorant.Name))
        {
            Colorant = colorant;
            Ink = ink;
        }

        // The colorant without a method.
        public Colorant Colorant { get; }

        // The ink of the colorant, or null.
        public Ink Ink { get; }
    }

    // A threshold method: a sample is inked when its share reaches the threshold of its place in an array of
    // thresholds that tiles the image. The array is given as such, or an AM screen makes it from its frequency, angle
    // and spot function on the grid of the device, of 1200 × 600 samples to an inch (AmScreen) or of another device
    // (OnGrid). Two threshold methods are equal when their names are equal and they have the same parameters: the same
    // AM screen on the same grid, or the same array.
    public sealed class ThresholdMethod : DepthReductionMethod, IEquatable<ThresholdMethod>
    {
        // The samples to an inch of the grid of the device, across and down, when no other grid is given.
        public const int SamplesPerInchAcross = 1200, SamplesPerInchDown = 600;

        private readonly int tileWidth, tileHeight;
        private readonly byte[] thresholds;   // tileWidth × tileHeight, row by row, each from 1 to 255
        private readonly bool isAmScreen;
        private readonly float frequency, angle;
        private readonly SpotFunction spotFunction;
        private readonly int samplesPerInchAcross, samplesPerInchDown;   // of the grid of an AM screen, or 0

        // Make a threshold method from an array of thresholds.
        // name: the name of the method.
        // tileWidth, tileHeight: the size of the array, in samples.
        // thresholds: the thresholds, row by row, each from 1 to 255.
        public ThresholdMethod(string name, int tileWidth, int tileHeight, byte[] thresholds)
            : this(name, tileWidth, tileHeight, thresholds, false, 0, 0, SpotFunction.Euclidean, 0, 0)
        {
        }

        private ThresholdMethod(string name, int tileWidth, int tileHeight, byte[] thresholds, bool isAmScreen, float frequency, float angle, SpotFunction spotFunction,
                                int samplesPerInchAcross, int samplesPerInchDown)
            : base(name)
        {
            if (thresholds == null)
                throw new ArgumentNullException(nameof(thresholds));
            if (tileWidth <= 0 || tileHeight <= 0 || thresholds.Length != tileWidth * tileHeight)
                throw new ArgumentException("The thresholds fill an array of tileWidth × tileHeight samples.");
            if (thresholds.Any(threshold => threshold == 0))
                throw new ArgumentException("A threshold of 0 would ink a blank sample.");

            this.tileWidth = tileWidth;
            this.tileHeight = tileHeight;
            this.thresholds = (byte[])thresholds.Clone();
            this.isAmScreen = isAmScreen;
            this.frequency = frequency;
            this.angle = angle;
            this.spotFunction = spotFunction;
            this.samplesPerInchAcross = samplesPerInchAcross;
            this.samplesPerInchDown = samplesPerInchDown;
        }

        // The width of the array of thresholds, in samples.
        public int TileWidth
        {
            get { return tileWidth; }
        }

        // The height of the array of thresholds, in samples.
        public int TileHeight
        {
            get { return tileHeight; }
        }

        // Whether an AM screen made the array (AmScreen), so that the method is its frequency, angle and spot function.
        public bool IsAmScreen
        {
            get { return isAmScreen; }
        }

        // The frequency of the AM screen, in lines to an inch, or 0 for an array that is given as such.
        public float Frequency
        {
            get { return frequency; }
        }

        // The angle of the AM screen, in degrees, or 0 for an array that is given as such.
        public float Angle
        {
            get { return angle; }
        }

        // The spot function of the AM screen.
        public SpotFunction SpotFunction
        {
            get { return spotFunction; }
        }

        // The threshold of a sample of the image, whose place can be negative: the array tiles the plane.
        public byte ThresholdAt(int x, int y)
        {
            return thresholds[Modulo(y, tileHeight) * tileWidth + Modulo(x, tileWidth)];
        }

        // Copy the thresholds of consecutive samples of a row of the image.
        // x, y: the place of the first sample, which can be negative.
        // row: gets the thresholds, as many as it holds.
        public void CopyThresholds(int x, int y, Span<byte> row)
        {
            ReadOnlySpan<byte> rowOfTile = thresholds.AsSpan(Modulo(y, tileHeight) * tileWidth, tileWidth);
            int column = Modulo(x, tileWidth);
            while (row.Length > 0) {
                int count = Math.Min(row.Length, tileWidth - column);
                rowOfTile.Slice(column, count).CopyTo(row);
                row = row.Slice(count);
                column = 0;
            }
        }

        // The thresholds of the array, row by row.
        public byte[] GetThresholds()
        {
            return (byte[])thresholds.Clone();
        }

        // Reduce a row of shares, from 0 to 255, to bits: one bit to a sample, the first sample in the high bit of the
        // first byte, as a row of a TIFF of 1 bit holds them. A bit of 1 inks its sample.
        // row: the row of the image, from 0 at the top.
        // shares: the share of the colorant in each sample of the row.
        // width: the number of samples of the row.
        // bits: the bits of the row, at least (width + 7) / 8 bytes.
        public void ReduceRow(int row, byte[] shares, int width, byte[] bits)
        {
            byte[] thresholdsOfRow = new byte[width];
            CopyThresholds(0, row, thresholdsOfRow);
            BitRows.Reduce(shares.AsSpan(0, width), thresholdsOfRow, bits.AsSpan(0, (width + 7) / 8));
        }

        // The threshold method on the grid of a device: an AM screen makes its array for the grid, and an array that is
        // given as such has a threshold for each sample of any grid.
        public override DepthReductionMethod OnGrid(int samplesPerInchAcross, int samplesPerInchDown)
        {
            if (!isAmScreen || (samplesPerInchAcross == this.samplesPerInchAcross && samplesPerInchDown == this.samplesPerInchDown))
                return this;
            return AmScreen(Name, frequency, angle, spotFunction, samplesPerInchAcross, samplesPerInchDown);
        }

        // Make the AM screen of a frequency, an angle and a spot function on the grid of a device. The centers of its
        // dots are the lattice of the grid nearest to them: the lattice of the vectors (a, b) and (-b, a), in device
        // pixels, x to the right and y down, whose length is nearest to that of a line of the screen and whose angle is
        // nearest to the angle, as the angle turned into the range from 0 to 90 degrees gives it: a lattice turned by 90
        // degrees is the same lattice. A device pixel is the smallest square of whole samples, 1/600 in on the grid of
        // 1200 × 600 samples to an inch.
        // name: the name of the method.
        // frequency: the lines to an inch, a finite number more than 0.
        // angle: the angle of the screen, in degrees.
        // spotFunction: the spot function.
        // samplesPerInchAcross, samplesPerInchDown: the samples to an inch of the grid.
        public static ThresholdMethod AmScreen(string name, float frequency, float angle, SpotFunction spotFunction,
                                               int samplesPerInchAcross = SamplesPerInchAcross, int samplesPerInchDown = SamplesPerInchDown)
        {
            if (!(frequency > 0) || float.IsInfinity(frequency))
                throw new ArgumentOutOfRangeException(nameof(frequency), frequency, "The frequency of an AM screen is a finite number of lines to an inch, more than 0.");
            if (float.IsNaN(angle) || float.IsInfinity(angle))
                throw new ArgumentOutOfRangeException(nameof(angle), angle, "The angle of an AM screen is a finite number of degrees.");
            if (samplesPerInchAcross <= 0 || samplesPerInchDown <= 0)
                throw new ArgumentException("The grid of a device has samples across and down.");

            double length = GreatestCommonDivisor(samplesPerInchAcross, samplesPerInchDown) / (double)frequency;
            double turned = angle % 90.0;
            if (turned < 0)
                turned += 90;
            int a = (int)Math.Round(length * Math.Cos(turned * Math.PI / 180), MidpointRounding.AwayFromZero);
            int b = (int)Math.Round(length * Math.Sin(turned * Math.PI / 180), MidpointRounding.AwayFromZero);
            if (a == 0) {
                a = Math.Max(b, 1);
                b = 0;
            }
            return MakeClusteredDotScreen(name, a, b, frequency, angle, spotFunction, samplesPerInchAcross, samplesPerInchDown);
        }

        // The AM screen of the lattice of the vectors (a, b) and (-b, a), in device pixels of the grid of 1200 × 600 samples
        // to an inch: 600 / sqrt(a² + b²) lines to an inch at the angle atan(b / a), with the Euclidean spot function. Its
        // name tells its frequency and its angle (NameOfAmScreen).
        // a, b: the vector of the lattice, a > 0 and b >= 0.
        public static ThresholdMethod ClusteredDotScreen(int a, int b)
        {
            if (a <= 0 || b < 0)
                throw new ArgumentException("The vector of the lattice has a > 0 and b >= 0.");

            float frequency = (float)(GreatestCommonDivisor(SamplesPerInchAcross, SamplesPerInchDown) / Math.Sqrt(a * a + b * b));
            float angle = (float)(Math.Atan2(b, a) * 180 / Math.PI);
            return MakeClusteredDotScreen(NameOfAmScreen(frequency, angle), a, b, frequency, angle, SpotFunction.Euclidean, SamplesPerInchAcross, SamplesPerInchDown);
        }

        // The name of an AM screen by its frequency and angle, for example "AM 141.4 lpi 45°".
        // frequency: the lines to an inch.
        // angle: the angle, in degrees.
        public static string NameOfAmScreen(float frequency, float angle)
        {
            return string.Format(CultureInfo.InvariantCulture, "AM {0:0.#} lpi {1:0.#}°", frequency, angle);
        }

        // A clustered-dot screen on the grid of a device, with m × n samples across and down in each device pixel, the
        // smallest square of whole samples: 2 × 1 on the grid of 1200 × 600 samples to an inch. The centers of the dots are
        // the lattice of the vectors (a, b) and (-b, a), in device pixels, x to the right and y down. So a cell of the
        // lattice holds m n (a² + b²) samples, which give its levels. A dot grows from the place with the highest value of
        // the spot function, one sample at a time.
        // name: the name of the method.
        // a, b: the vector of the lattice, a > 0 and b >= 0.
        // frequency, angle, spotFunction: the parameters of the screen, as the method keeps them.
        // samplesPerInchAcross, samplesPerInchDown: the samples to an inch of the grid.
        private static ThresholdMethod MakeClusteredDotScreen(string name, int a, int b, float frequency, float angle, SpotFunction spotFunction,
                                                              int samplesPerInchAcross, int samplesPerInchDown)
        {
            int devicePixelsPerInch = GreatestCommonDivisor(samplesPerInchAcross, samplesPerInchDown);
            int m = samplesPerInchAcross / devicePixelsPerInch, n = samplesPerInchDown / devicePixelsPerInch;
            int squaredLength = a * a + b * b;
            int divisor = GreatestCommonDivisor(a, b);
            int tileWidth = m * squaredLength / divisor;
            int tileHeight = n * squaredLength / divisor;
            int samplesInCell = m * n * squaredLength;

            // The place of a sample in its cell, in steps of 1 / (2 m n (a² + b²)) of the cell along each vector: the center
            // of sample (i, j) is at ((2i + 1) / 2m, (2j + 1) / 2n) device pixels. Each cell is a translation of the others
            // by whole samples, so the samples of each cell have the same places.
            int steps = 2 * samplesInCell;
            var placeOfSample = new (int along, int across)[tileWidth * tileHeight];
            for (int j = 0; j < tileHeight; ++j) {
                for (int i = 0; i < tileWidth; ++i) {
                    int along = Modulo((2 * i + 1) * n * a + (2 * j + 1) * m * b, steps);
                    int across = Modulo(-(2 * i + 1) * n * b + (2 * j + 1) * m * a, steps);
                    placeOfSample[j * tileWidth + i] = (along, across);
                }
            }

            // The places in the order that the dot inks them: by the spot function, highest first.
            List<(int along, int across)> order = placeOfSample.Distinct()
                .OrderByDescending(place => SpotValue(spotFunction, place.along, place.across, steps))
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
            return new ThresholdMethod(name, tileWidth, tileHeight, thresholds, true, frequency, angle, spotFunction, samplesPerInchAcross, samplesPerInchDown);
        }

        // The value of a spot function at a place of a cell.
        // spotFunction: the spot function.
        // along, across: the place, in steps of the cell along each vector of the lattice.
        // steps: the steps of the cell along each vector.
        private static double SpotValue(SpotFunction spotFunction, int along, int across, int steps)
        {
            switch (spotFunction) {
                case SpotFunction.Euclidean:
                    return EuclideanSpot(along, across, steps);
                default:
                    throw new ArgumentOutOfRangeException(nameof(spotFunction), spotFunction, "The spot function is a value of SpotFunction.");
            }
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

        public bool Equals(ThresholdMethod other)
        {
            if (other == null)
                return false;
            if (ReferenceEquals(this, other))
                return true;
            if (Name != other.Name || isAmScreen != other.isAmScreen)
                return false;
            if (isAmScreen)
                return frequency == other.frequency && angle == other.angle && spotFunction == other.spotFunction
                    && samplesPerInchAcross == other.samplesPerInchAcross && samplesPerInchDown == other.samplesPerInchDown;
            return tileWidth == other.tileWidth && tileHeight == other.tileHeight && thresholds.AsSpan().SequenceEqual(other.thresholds);
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as ThresholdMethod);
        }

        public override int GetHashCode()
        {
            return isAmScreen ? HashCode.Combine(Name, frequency, angle, spotFunction) : HashCode.Combine(Name, tileWidth, tileHeight, thresholds.Length);
        }
    }

    // The model-based error diffusion: a depth reduction method that makes each dot by the paper that it covers when its colorant has spread
    // (ColorantDiffusion). It has no parameters, as the spread belongs to the device and its paper.
    public sealed class ModelBasedErrorDiffusion : DepthReductionMethod
    {
        public static readonly ModelBasedErrorDiffusion Instance = new ModelBasedErrorDiffusion();

        private ModelBasedErrorDiffusion()
            : base("Model-Based Error Diffusion")
        {
        }
    }
}
