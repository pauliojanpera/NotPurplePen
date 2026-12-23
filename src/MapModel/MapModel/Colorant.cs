using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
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
    // separation of each colorant. The colorants of laser printing and of the display and the base colors of the IOF always
    // exist, and they are the same for all the maps. A map adds to them its spot colorants, the spot inks of the plates of plate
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
        public static readonly Colorant Red = new Colorant("Red", CmykColor.FromCmyk(0, 1, 1, 0), null, ColoringTechnique.Display);
        public static readonly Colorant Green = new Colorant("Green", CmykColor.FromCmyk(1, 0, 1, 0), null, ColoringTechnique.Display);
        public static readonly Colorant Blue = new Colorant("Blue", CmykColor.FromCmyk(1, 1, 0, 0), null, ColoringTechnique.Display);

        // The colorants of the display, in the order red, green, blue.
        public static readonly ReadOnlyCollection<Colorant> DisplayColorants = Array.AsReadOnly(new Colorant[] { Red, Green, Blue });

        // The base colors of the IOF, from which the IOF makes the colors of its maps, with the names that the IOF gives
        // them. The first six are the printing colors of the traditional orienteering map (ISOM 2000, section 3.5.1), purple
        // is the color of the course, and orange is an auxiliary color. They have no appearance, because a base color tells
        // which color it is, and not with which values it is printed.
        public static readonly Colorant IofBlack = MakeIofBaseColor("Black");
        public static readonly Colorant IofBrown = MakeIofBaseColor("Brown");
        public static readonly Colorant IofYellow = MakeIofBaseColor("Yellow");
        public static readonly Colorant IofBlue = MakeIofBaseColor("Blue");
        public static readonly Colorant IofGreen = MakeIofBaseColor("Green");
        public static readonly Colorant IofGrey = MakeIofBaseColor("Grey");
        public static readonly Colorant IofGreenForSkiO = MakeIofBaseColor("Green for Ski-O");
        public static readonly Colorant IofPurple = MakeIofBaseColor("Purple");
        public static readonly Colorant IofOrange = MakeIofBaseColor("Orange");

        // The nine base colors of the IOF, in the order above.
        public static readonly ReadOnlyCollection<Colorant> IofBaseColors = Array.AsReadOnly(new Colorant[] {
            IofBlack, IofBrown, IofYellow, IofBlue, IofGreen, IofGrey, IofGreenForSkiO, IofPurple, IofOrange });

        private readonly string name;
        private readonly Lazy<IReadOnlyList<CmykColor>> appearances;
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

        // Make a spot colorant whose CMYK value does not grow evenly with its share.
        // name: the name of the colorant, which a format can use to refer to it.
        // stepCount: the number of the equal steps of the share, from 0 to the full tone, at which the CMYK value is given.
        // getAppearance: gives the CMYK value that shows the colorant at a share from 0 to 1. The first user of the appearances calls it
        //   for each step.
        public Colorant(string name, int stepCount, Func<float, CmykColor> getAppearance)
            : this(name, new Lazy<IReadOnlyList<CmykColor>>(() => Enumerable.Range(0, stepCount + 1).Select(step => getAppearance((float)step / stepCount)).ToArray()), null, ColoringTechnique.PlatePrinting)
        {
        }

        private Colorant(string name, CmykColor appearance, ColorantScreen? screen, ColoringTechnique coloringTechnique)
            : this(name, new Lazy<IReadOnlyList<CmykColor>>((appearance != null) ? new[] { appearance.AtIntensity(0), appearance } : null), screen, coloringTechnique)
        {
        }

        private Colorant(string name, Lazy<IReadOnlyList<CmykColor>> appearances, ColorantScreen? screen, ColoringTechnique coloringTechnique)
        {
            if (name == null)
                throw new ArgumentNullException("name");

            this.name = name;
            this.appearances = appearances;
            this.screen = screen;
            this.coloringTechnique = coloringTechnique;
            depthReductionMethod = new Lazy<DepthReductionMethod>(() => MethodOfScreen(screen));
        }

        // Make a base color of the IOF.
        // name: the name that the IOF gives it.
        private static Colorant MakeIofBaseColor(string name)
        {
            return new Colorant(name, (CmykColor)null, null, ColoringTechnique.IofBaseColors);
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

        // The CMYK value that shows the colorant at full tone, or null for a base color of the IOF.
        public CmykColor Appearance
        {
            get { return appearances.Value?[appearances.Value.Count - 1]; }
        }

        // The CMYK values that show the colorant at equal steps of its share, from 0 to the full tone, or null for a base color of the
        // IOF. The value of most colorants grows evenly with the share, so they have one step.
        public IReadOnlyList<CmykColor> Appearances
        {
            get { return appearances.Value; }
        }

        // The CMYK value that shows the colorant at a share. It grows evenly between the steps of the appearances.
        // share: the share, from 0 to 1.
        public CmykColor GetAppearance(float share)
        {
            IReadOnlyList<CmykColor> steps = Appearances;
            if (steps.Count == 2)
                return Appearance.AtIntensity(share);

            float place = InkComponent.BoundFactor(share) * (steps.Count - 1);
            int lower = Math.Min((int)place, steps.Count - 2);
            float Grow(Func<CmykColor, float> getShare) => getShare(steps[lower]) + (getShare(steps[lower + 1]) - getShare(steps[lower])) * (place - lower);
            return CmykColor.FromCmyk(Grow(color => color.Cyan), Grow(color => color.Magenta), Grow(color => color.Yellow), Grow(color => color.Black));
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
