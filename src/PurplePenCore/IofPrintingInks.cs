using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace PurplePen
{
    using PurplePen.MapModel;

    // The printing inks of the IOF: the colorants with which plate printing prints the base colors of the IOF (ISOM 2017, section
    // 2.12.1). Black is the process colorant black, and the others are spot inks with the names by which a print house knows them. The
    // IOF gave no printing ink for orange, which the process colorants print.
    public static class IofPrintingInks
    {
        // The steps from the paper to the full tone at which a spot ink has the CMYK value of its tint. The percentages of the IOF
        // colors are among them.
        private const int StepsOfTints = 20;

        // The printing inks with their base colors, in the order in which they are printed. The green for Ski-O is the last ink of a
        // map (ISOM 2000, section 5.1), and the purple of the courses is printed on the map.
        private static readonly (Colorant BaseColor, Colorant PrintingInk)[] inksOfBaseColors = {
            (Colorant.IofYellow, MakeSpotInk(Colorant.IofYellow, "PANTONE 136 C")),
            (Colorant.IofGreen, MakeSpotInk(Colorant.IofGreen, "PANTONE 361 C")),
            (Colorant.IofGrey, MakeSpotInk(Colorant.IofGrey, "PANTONE 428 C")),
            (Colorant.IofBrown, MakeSpotInk(Colorant.IofBrown, "PANTONE 471 C")),
            (Colorant.IofBlue, MakeSpotInk(Colorant.IofBlue, "PANTONE 299 C")),
            (Colorant.IofBlack, Colorant.Black),
            (Colorant.IofGreenForSkiO, MakeSpotInk(Colorant.IofGreenForSkiO, "PANTONE 354 C")),
            (Colorant.IofPurple, MakeSpotInk(Colorant.IofPurple, "PANTONE Purple C")),
        };

        // The base colors whose full tone is printed over the colorants below it: those of ISOM 2017 (section 2.12.2), and the green
        // for Ski-O, through which a path must show (ISOM 2000, section 5.1).
        private static readonly HashSet<Colorant> overprintedBaseColors = new HashSet<Colorant> {
            Colorant.IofPurple, Colorant.IofBlack, Colorant.IofBrown, Colorant.IofBlue, Colorant.IofGreen, Colorant.IofGreenForSkiO
        };

        // The inks of the IOF colors that have been asked for.
        private static readonly ConcurrentDictionary<IofColor, Ink> inksOfIofColors = new ConcurrentDictionary<IofColor, Ink>();

        // Make the spot ink of a base color. On a device without it, each of its tints shows as the CMYK value of its shade.
        // baseColor: the base color.
        // name: the name of the ink.
        private static Colorant MakeSpotInk(Colorant baseColor, string name)
        {
            return new Colorant(name, StepsOfTints, share => {
                int percentage = (int)Math.Round(100 * share);
                return ShadeTable.Pms.GetShade((percentage > 0) ? new IofColor(new[] { new IofColorPart(baseColor, percentage) }) : IofColor.White).Cmyk;
            });
        }

        // The base color that a colorant prints, or null for a colorant that is no printing ink of the IOF.
        // colorant: the colorant.
        public static Colorant FindBaseColor(Colorant colorant)
        {
            return inksOfBaseColors.FirstOrDefault(ink => ink.PrintingInk == colorant).BaseColor;
        }

        // The ink that prints an IOF color: the printing ink of each of its base colors, with the percentage as its share. On a device
        // without the spot inks, it shows as the CMYK value of its shade. White, which is the paper, has no colorants.
        // color: the IOF color.
        public static Ink GetInk(IofColor color)
        {
            return inksOfIofColors.GetOrAdd(color, MakeInk);
        }

        private static Ink MakeInk(IofColor color)
        {
            // Orange can have a process colorant that another base color has too.
            InkComponent[] components = color.Parts.SelectMany(GetComponents).GroupBy(component => component.Colorant)
                .Select(ofColorant => ofColorant.Aggregate((first, second) => new InkComponent(first.Colorant, 1 - (1 - first.Factor) * (1 - second.Factor)))).ToArray();
            return components.Any(component => component.Colorant.IsSpotColorant) ? new Ink(color.Name, components, () => ShadeTable.Pms.GetShade(color).Cmyk)
                                                                                  : new Ink(color.Name, ColoringTechnique.PlatePrinting, components);
        }

        // The colorants that print a base color with its percentage. Orange has the process colorants of the CMYK value of its shade.
        // part: the base color and its percentage.
        private static IEnumerable<InkComponent> GetComponents(IofColorPart part)
        {
            Colorant printingInk = inksOfBaseColors.FirstOrDefault(ink => ink.BaseColor == part.BaseColor).PrintingInk;
            return (printingInk != null) ? new[] { new InkComponent(printingInk, part.Percentage / 100F) } : GetComponents(ShadeTable.Pms.GetShade(new IofColor(new[] { part })).Cmyk);
        }

        // The process colorants that print a CMYK value: those of which it has a share.
        // cmyk: the CMYK value.
        public static IEnumerable<InkComponent> GetComponents(Graphics2D.CmykColor cmyk)
        {
            return Ink.ComponentsOfCmyk(cmyk.Cyan, cmyk.Magenta, cmyk.Yellow, cmyk.Black).Where(component => component.Factor > 0);
        }

        // Is an IOF color printed over the colorants below it where it draws lines and points? The full tones are, and a tint and a
        // mixture erase them, as an area does.
        // color: the IOF color.
        public static bool IsOverprinted(IofColor color)
        {
            return color.Parts.Count == 1 && color.Parts[0].Percentage == 100 && overprintedBaseColors.Contains(color.Parts[0].BaseColor);
        }

        // Put the colorants of a print in the order in which they are printed: first the printing inks of the IOF, whose order the IOF
        // gives, and then those that the IOF does not print with, the process colorants and the spot colorants of the map.
        // colorants: the colorants.
        public static IReadOnlyList<Colorant> Sort(IReadOnlyCollection<Colorant> colorants)
        {
            return inksOfBaseColors.Select(ink => ink.PrintingInk).Intersect(colorants).Union(Colorant.ProcessColorants.Intersect(colorants)).Union(colorants).ToList();
        }
    }
}
