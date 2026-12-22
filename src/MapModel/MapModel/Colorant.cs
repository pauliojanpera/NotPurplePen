using System;
using System.Collections.ObjectModel;
using System.Drawing;
using System.Linq;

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

    // A colorant: a concrete colorant with which a coloring technique produces the colors. A print has a colorant
    // separation of each colorant. The colorants of laser printing, of the display and of PMS printing always exist, and
    // they are the same for all the maps. A map adds to them its spot colorants, the spot inks of the plates of plate
    // printing. A colorant does not change after it is made, so that maps can share it. Its identity is the object: two
    // colorants with the same name are two colorants.
    public sealed class Colorant
    {
        public static readonly Colorant Cyan = new Colorant("Cyan", CmykColor.FromCmyk(1, 0, 0, 0), null, ColoringTechnique.LaserPrinting);
        public static readonly Colorant Magenta = new Colorant("Magenta", CmykColor.FromCmyk(0, 1, 0, 0), null, ColoringTechnique.LaserPrinting);
        public static readonly Colorant Yellow = new Colorant("Yellow", CmykColor.FromCmyk(0, 0, 1, 0), null, ColoringTechnique.LaserPrinting);
        public static readonly Colorant Black = new Colorant("Black", CmykColor.FromCmyk(0, 0, 0, 1), null, ColoringTechnique.LaserPrinting);

        // The process colorants, in the order cyan, magenta, yellow, black.
        public static readonly ReadOnlyCollection<Colorant> ProcessColorants = Array.AsReadOnly(new Colorant[] { Cyan, Magenta, Yellow, Black });

        // The colorants of the display, which mix additively: white has each of them at full tone.
        public static readonly Colorant Red = new Colorant("Red", CmykColor.FromRgb(1, 0, 0), null, ColoringTechnique.Display);
        public static readonly Colorant Green = new Colorant("Green", CmykColor.FromRgb(0, 1, 0), null, ColoringTechnique.Display);
        public static readonly Colorant Blue = new Colorant("Blue", CmykColor.FromRgb(0, 0, 1), null, ColoringTechnique.Display);

        // The colorants of the display, in the order red, green, blue.
        public static readonly ReadOnlyCollection<Colorant> DisplayColorants = Array.AsReadOnly(new Colorant[] { Red, Green, Blue });

        // The colorants of PMS printing: the PMS colors of the IOF, in the order of ISOM 2017, section 2.12.1. How they
        // look in CMYK is a matter of the interpretation of the IOF colors, so they have no appearance.
        public static readonly ReadOnlyCollection<Colorant> PmsColorants = Array.AsReadOnly(
            new string[] { "Process black", "471", "136", "299", "361", "428", "Purple" }
                .Select(name => new Colorant(name, null, null, ColoringTechnique.PmsPrinting)).ToArray());

        private readonly string name;
        private readonly CmykColor appearance;
        private readonly ColorantScreen? screen;
        private readonly ColoringTechnique coloringTechnique;
        private readonly Lazy<DepthReductionMethod> depthReductionMethod;

        // Make a spot colorant.
        // name: the name of the colorant, which a format can use to refer to it.
        // appearance: the CMYK value that shows the colorant at full tone.
        // screen: the halftone screen of the colorant, or null where none is defined.
        public Colorant(string name, CmykColor appearance, ColorantScreen? screen)
            : this(name, appearance ?? throw new ArgumentNullException("appearance"), screen, ColoringTechnique.PlatePrinting)
        {
        }

        private Colorant(string name, CmykColor appearance, ColorantScreen? screen, ColoringTechnique coloringTechnique)
        {
            if (name == null)
                throw new ArgumentNullException("name");

            this.name = name;
            this.appearance = appearance;
            this.screen = screen;
            this.coloringTechnique = coloringTechnique;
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

        // The CMYK value that shows the colorant at full tone, or null for a colorant of PMS printing.
        public CmykColor Appearance
        {
            get { return appearance; }
        }

        // The halftone screen of the colorant, or null where none is defined.
        public ColorantScreen? Screen
        {
            get { return screen; }
        }

        // The coloring technique whose inks have the colorant.
        public ColoringTechnique ColoringTechnique
        {
            get { return coloringTechnique; }
        }

        // Is this one of the four process colorants?
        public bool IsProcessColorant
        {
            get { return coloringTechnique == ColoringTechnique.LaserPrinting; }
        }

        // Is this a spot colorant, a spot ink of a plate of plate printing, which a map adds to its colorants?
        public bool IsSpotColorant
        {
            get { return coloringTechnique == ColoringTechnique.PlatePrinting; }
        }

        // The tint of the colorant on a display: its CMYK appearance times a share, with a color converter.
        // share: the share of the colorant, from 0 to 255, as a colorant separation has it.
        // colorConverter: the color converter.
        public Color GetTint(byte share, IColorConverter colorConverter)
        {
            return colorConverter.ToColor(appearance.AtIntensity(share / 255F));
        }

        // The red, green or blue of a pixel where two tints overprint: their product.
        // first, second: the red, green or blue of the tints, from 0 to 255.
        public static int MultiplyLight(int first, int second)
        {
            return (first * second + 127) / 255;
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
