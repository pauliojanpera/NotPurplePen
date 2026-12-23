using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace PurplePen
{
    using PurplePen.Graphics2D;
    using PurplePen.MapModel;

    // A shade table, which gives each IOF color its shade. An end product selects one of the tables (All). A new table is a new class and
    // a member of All.
    public abstract class ShadeTable
    {
        // The old published colors of the IOF, which are PMS colors.
        public static readonly PmsShadeTable Pms = new PmsShadeTable();

        // The CMYK values of the present guide of the IOF.
        public static readonly ShadeTable Iof2024 = new Iof2024ShadeTable();

        // The shade tables. The first is the default.
        public static readonly IReadOnlyList<ShadeTable> All = new ShadeTable[] { Pms, Iof2024 };

        private readonly ConcurrentDictionary<IofColor, Shade> shades = new ConcurrentDictionary<IofColor, Shade>();

        // Make a shade table.
        // id: the identifier of the table in the files and the settings.
        protected ShadeTable(string id)
        {
            Id = id;
        }

        // The identifier of the table in the files and the settings.
        public string Id { get; }

        // The shade table of an identifier, or null when there is none.
        // id: the identifier.
        public static ShadeTable Find(string id)
        {
            return All.FirstOrDefault(table => table.Id == id);
        }

        // The shade of an IOF color.
        // color: the IOF color.
        public Shade GetShade(IofColor color)
        {
            return shades.GetOrAdd(color, MakeShade);
        }

        // Make the shade of an IOF color.
        // color: the IOF color.
        protected abstract Shade MakeShade(IofColor color);

        public override string ToString()
        {
            return Id;
        }
    }

    // The shade table PMS. The full tones are the PMS colors that the IOF gave for spot color printing (ISOM 2017, section 2.12.1), and
    // PMS 354 for the green for Ski-O (ISOM 2000). The percentages are screens on the paper with the dot gain of offset printing, and the
    // mixtures are overprints. The IOF gave no PMS color for orange, so it has its present CMYK value. The printing inks of the IOF have the
    // same colors on a display (IofPrintingInkConverter).
    public sealed class PmsShadeTable : ShadeTable
    {
        // The CIELAB values of the PMS colors, relative to a white that reflects all the light, from the color book PANTONE+ Solid
        // Coated-V3 of Adobe.
        private static readonly Dictionary<Colorant, CielabColor> pantoneColors = new Dictionary<Colorant, CielabColor> {
            { Colorant.IofBrown, new CielabColor(51.4F, 34, 49) },             // 471
            { Colorant.IofYellow, new CielabColor(82.4F, 17, 70) },            // 136
            { Colorant.IofBlue, new CielabColor(60.8F, -25, -45) },            // 299
            { Colorant.IofGreen, new CielabColor(62.7F, -51, 52) },            // 361
            { Colorant.IofGrey, new CielabColor(79.2F, -2, -3) },              // 428
            { Colorant.IofPurple, new CielabColor(47.5F, 68, -43) },           // Purple
            { Colorant.IofGreenForSkiO, new CielabColor(60.4F, -77, 39) },     // 354
        };

        // The dot gain of offset printing on coated paper: 16 % at the share 50 % (ISO 12647-2).
        private const float DotGain = 4 * 0.16F;

        // The tristimulus values of the base colors at full tone, each divided by that of the paper.
        private readonly Dictionary<Colorant, Vector3> fullTones;

        internal PmsShadeTable()
            : base("pms")
        {
            Vector3 paper = PaperColorConverter.Instance.Profile.Paper.ToXyz();
            fullTones = pantoneColors.ToDictionary(pair => pair.Key, pair => pair.Value.ToXyz() / paper);
            fullTones.Add(Colorant.IofBlack, PaperColorConverter.Instance.ToCielab(CmykColor.FromCmyk(0, 0, 0, 1)).ToXyz());
            fullTones.Add(Colorant.IofOrange, PaperColorConverter.Instance.ToCielab(CmykColor.FromCmyk(0, 0.6F, 1, 0)).ToXyz());
        }

        // The color of a mixture is the paper as the parts filter its light one after another. A color of black and grey is grey.
        protected override Shade MakeShade(IofColor color)
        {
            Vector3 light = color.Parts.Aggregate(Vector3.One, (light, part) => light * GetLight(part.BaseColor, part.Percentage / 100F));
            return Shade.FromColor(CielabColor.FromXyz(light), isGrey: color.Parts.All(part => part.BaseColor == Colorant.IofBlack || part.BaseColor == Colorant.IofGrey));
        }

        // The light that a share of a base color leaves of the light of the paper: that of the paper between the dots, and that of the
        // full tone in the dots, which have grown. It has the tristimulus values X, Y and Z, each divided by that of the paper.
        // baseColor: the base color.
        // share: the share of its full tone, from 0 to 1.
        internal Vector3 GetLight(Colorant baseColor, float share)
        {
            return Vector3.Lerp(Vector3.One, fullTones[baseColor], share + DotGain * share * (1 - share));
        }
    }

    // The shade table IOF 2024. The shades are the CMYK values of the present guide of the IOF on the paper (IOF Printing and Colour
    // Definitions, revision 4, chapter 6). Another percentage has the values between those of the nearest percentages of the guide, and
    // another mixture is the overprint of its parts. The guide has no grey, which has the value of ISOM 2000.
    internal sealed class Iof2024ShadeTable : ShadeTable
    {
        // The CMYK values in percents of the colors that are not a base color with a percentage.
        private static readonly Dictionary<IofColor, CmykColor> mixtures = new Dictionary<IofColor, CmykColor> {
            { IofColor.White, Cmyk(0, 0, 0, 0) },
            { IofColor.OliveGreen, Cmyk(38, 27, 100, 0) },
            { IofColor.DarkGreen, Cmyk(100, 0, 80, 30) },
        };

        // The CMYK values in percents of the base colors by their percentages, from the lowest to the highest.
        private static readonly Dictionary<Colorant, (int Percentage, CmykColor Value)[]> tints = new Dictionary<Colorant, (int, CmykColor)[]> {
            { Colorant.IofBlack, new[] { (0, Cmyk(0, 0, 0, 0)), (20, Cmyk(0, 0, 0, 20)), (35, Cmyk(0, 0, 0, 35)), (50, Cmyk(0, 0, 0, 50)), (60, Cmyk(0, 0, 0, 60)), (100, Cmyk(0, 0, 0, 100)) } },
            { Colorant.IofBrown, new[] { (0, Cmyk(0, 0, 0, 0)), (30, Cmyk(6, 23, 33, 0)), (50, Cmyk(10, 35, 50, 0)), (100, Cmyk(25, 75, 100, 0)) } },
            { Colorant.IofYellow, new[] { (0, Cmyk(0, 0, 0, 0)), (50, Cmyk(0, 14, 40, 0)), (75, Cmyk(0, 20, 59, 0)), (100, Cmyk(0, 27, 79, 0)) } },
            { Colorant.IofBlue, new[] { (0, Cmyk(0, 0, 0, 0)), (30, Cmyk(30, 0, 0, 0)), (50, Cmyk(50, 0, 0, 0)), (70, Cmyk(70, 0, 0, 0)), (100, Cmyk(100, 0, 0, 0)) } },
            { Colorant.IofGreen, new[] { (0, Cmyk(0, 0, 0, 0)), (30, Cmyk(24, 0, 30, 0)), (60, Cmyk(48, 0, 60, 0)), (100, Cmyk(80, 0, 100, 0)) } },
            { Colorant.IofGrey, new[] { (0, Cmyk(0, 0, 0, 0)), (100, Cmyk(0, 0, 0, 23)) } },
            { Colorant.IofGreenForSkiO, new[] { (0, Cmyk(0, 0, 0, 0)), (100, Cmyk(91, 0, 83, 0)) } },
            { Colorant.IofPurple, new[] { (0, Cmyk(0, 0, 0, 0)), (50, Cmyk(18, 43, 0, 0)), (100, Cmyk(35, 85, 0, 0)) } },
            { Colorant.IofOrange, new[] { (0, Cmyk(0, 0, 0, 0)), (100, Cmyk(0, 60, 100, 0)) } },
        };

        public Iof2024ShadeTable()
            : base("iof-2024")
        {
        }

        protected override Shade MakeShade(IofColor color)
        {
            return Shade.FromCmyk(mixtures.TryGetValue(color, out CmykColor value) ? value : color.Parts.Select(GetTint).Aggregate(Overprint));
        }

        // The CMYK value of a base color with a percentage, on the line between the nearest percentages of the guide.
        // part: the base color and its percentage.
        private static CmykColor GetTint(IofColorPart part)
        {
            (int Percentage, CmykColor Value)[] given = tints[part.BaseColor];
            int upper = Array.FindIndex(given, tint => tint.Percentage >= part.Percentage);
            (int Percentage, CmykColor Value) low = given[upper - 1], high = given[upper];
            float place = (float)(part.Percentage - low.Percentage) / (high.Percentage - low.Percentage);
            return Combine(low.Value, high.Value, (a, b) => a + (b - a) * place);
        }

        // Two CMYK values on top of each other: the paper that shows is the product of the papers that they leave.
        private static CmykColor Overprint(CmykColor lower, CmykColor upper)
        {
            return Combine(lower, upper, (a, b) => 1 - (1 - a) * (1 - b));
        }

        private static CmykColor Combine(CmykColor first, CmykColor second, Func<float, float, float> combine)
        {
            return CmykColor.FromCmyk(combine(first.Cyan, second.Cyan), combine(first.Magenta, second.Magenta), combine(first.Yellow, second.Yellow), combine(first.Black, second.Black));
        }

        private static CmykColor Cmyk(int cyan, int magenta, int yellow, int black)
        {
            return CmykColor.FromCmyk(cyan / 100F, magenta / 100F, yellow / 100F, black / 100F);
        }
    }
}
