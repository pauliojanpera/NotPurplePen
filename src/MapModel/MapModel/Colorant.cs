using System;
using System.Collections.ObjectModel;

namespace PurplePen.MapModel
{
    using PurplePen.Graphics2D;

    // The halftone screen of a colorant: its frequency in lines per inch, and its angle in degrees.
    public struct ColorantScreen : IEquatable<ColorantScreen>
    {
        public readonly float Frequency;
        public readonly float Angle;

        public ColorantScreen(float frequency, float angle)
        {
            Frequency = frequency;
            Angle = angle;
        }

        public bool Equals(ColorantScreen other)
        {
            return Frequency == other.Frequency && Angle == other.Angle;
        }

        public override bool Equals(object obj)
        {
            return obj is ColorantScreen && Equals((ColorantScreen) obj);
        }

        public override int GetHashCode()
        {
            return Frequency.GetHashCode() ^ (Angle.GetHashCode() * 31);
        }

        public override string ToString()
        {
            return string.Format("{0} lpi at {1} degrees", Frequency, Angle);
        }
    }

    // A colorant: a concrete colorant that a printing method uses in its job. A print has a colorant separation of each
    // colorant. The four process colorants of the ideal laser printer always exist, and a map adds to them its spot
    // colorants, the spot inks of the plates of plate printing. A colorant does not change after it is made, so that
    // maps can share it. Its identity is the object: two colorants with the same name are two colorants.
    public sealed class Colorant
    {
        public static readonly Colorant Cyan = new Colorant("Cyan", CmykColor.FromCmyk(1, 0, 0, 0), null, true);
        public static readonly Colorant Magenta = new Colorant("Magenta", CmykColor.FromCmyk(0, 1, 0, 0), null, true);
        public static readonly Colorant Yellow = new Colorant("Yellow", CmykColor.FromCmyk(0, 0, 1, 0), null, true);
        public static readonly Colorant Black = new Colorant("Black", CmykColor.FromCmyk(0, 0, 0, 1), null, true);

        // The process colorants, in the order cyan, magenta, yellow, black.
        public static readonly ReadOnlyCollection<Colorant> ProcessColorants = Array.AsReadOnly(new Colorant[] { Cyan, Magenta, Yellow, Black });

        private readonly string name;
        private readonly CmykColor appearance;
        private readonly ColorantScreen? screen;
        private readonly bool isProcessColorant;
        private readonly Lazy<DepthReductionMethod> depthReductionMethod;

        // Make a spot colorant.
        // name: the name of the colorant, which a format can use to refer to it.
        // appearance: the CMYK value that shows the colorant at full tone.
        // screen: the halftone screen of the colorant, or null where none is defined.
        public Colorant(string name, CmykColor appearance, ColorantScreen? screen)
            : this(name, appearance, screen, false)
        {
        }

        private Colorant(string name, CmykColor appearance, ColorantScreen? screen, bool isProcessColorant)
        {
            if (name == null)
                throw new ArgumentNullException("name");
            if (appearance == null)
                throw new ArgumentNullException("appearance");

            this.name = name;
            this.appearance = appearance;
            this.screen = screen;
            this.isProcessColorant = isProcessColorant;
            depthReductionMethod = new Lazy<DepthReductionMethod>(() => MethodOfScreen(screen));
        }

        // The depth reduction method of a screen: an AM screen of its frequency and angle with the Euclidean spot function,
        // or null for no screen or a screen without a frequency.
        // screen: the screen, or null.
        private static DepthReductionMethod MethodOfScreen(ColorantScreen? screen)
        {
            if (!screen.HasValue || !(screen.Value.Frequency > 0) || float.IsInfinity(screen.Value.Frequency) || float.IsNaN(screen.Value.Angle) || float.IsInfinity(screen.Value.Angle))
                return null;
            return ThresholdMethod.AmScreen(ThresholdMethod.NameOfAmScreen(screen.Value.Frequency, screen.Value.Angle), screen.Value.Frequency, screen.Value.Angle, SpotFunction.Euclidean);
        }

        public string Name
        {
            get { return name; }
        }

        // The CMYK value that shows the colorant at full tone.
        public CmykColor Appearance
        {
            get { return appearance; }
        }

        // The halftone screen of the colorant, or null where none is defined.
        public ColorantScreen? Screen
        {
            get { return screen; }
        }

        // Is this one of the four process colorants?
        public bool IsProcessColorant
        {
            get { return isProcessColorant; }
        }

        // The depth reduction method of the colorant: the threshold method of its screen, or null when it has no screen.
        // The process colorants have none, and an export gives them its default (DepthReductionMethod.SelectMethods).
        public DepthReductionMethod DepthReductionMethod
        {
            get { return depthReductionMethod.Value; }
        }

        public override string ToString()
        {
            return name;
        }
    }
}
