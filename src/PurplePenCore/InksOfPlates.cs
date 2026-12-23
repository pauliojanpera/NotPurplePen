using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace PurplePen
{
    using PurplePen.MapModel;

    // The inks of an end product whose map colors are IOF colors and whose colorants are spot colors. An IOF color, of a map or of a
    // course, is made of the printing inks of the IOF, whatever the numbers of the map are (IofPrintingInks). The other palette colors
    // have their own numbers, with the process colorants that they have a share of: the spot definition that the map gives them, the
    // CMYK value of the shade that the user has given to an own color, or their CMYK value. A spot colorant of the map that is an IOF
    // color is the printing ink of that color, so that the two are one plate.
    public sealed class InksOfPlates : IInkSource
    {
        private readonly MapColorAnswers answers;
        private readonly IReadOnlyDictionary<SymColor, InkUse> usesOfPaletteColors;
        private readonly Dictionary<Colorant, IofColor> iofColorsOfColorants = new Dictionary<Colorant, IofColor>();     // Of the spot colorants of the maps.
        private readonly Dictionary<SymColor, Ink> inks;

        // answers: the answers of the event for the palette colors of its maps.
        // usesOfPaletteColors: the palette colors that the drawing can draw, each with what it draws in the symbols of its map.
        public InksOfPlates(MapColorAnswers answers, IReadOnlyDictionary<SymColor, InkUse> usesOfPaletteColors)
        {
            this.answers = answers;
            this.usesOfPaletteColors = usesOfPaletteColors;
            foreach (SymColor color in usesOfPaletteColors.Keys) {
                if (GetSpotColorantAsSuch(color) is Colorant colorant && answers.GetIofColor(color) is IofColor iofColor)
                    iofColorsOfColorants.TryAdd(colorant, iofColor);
            }

            // A share of 0 erases a colorant only where the print has it, so that it does not name a plate without ink.
            Dictionary<SymColor, List<InkComponent>> components = usesOfPaletteColors.Keys.ToDictionary(color => color, color => GetComponents(color).ToList());
            HashSet<Colorant> printedColorants = components.Where(ofColor => usesOfPaletteColors[ofColor.Key] != InkUse.None).SelectMany(ofColor => ofColor.Value)
                .Where(component => component.Factor > 0).Select(component => component.Colorant).ToHashSet();
            inks = components.ToDictionary(ofColor => ofColor.Key, ofColor => MakeInk(ofColor.Key, ofColor.Value.Where(component => component.Factor > 0 || printedColorants.Contains(component.Colorant)).ToArray()));
        }

        public Ink GetInk(SymColor color)
        {
            return inks[color];
        }

        // An IOF color in full tone is printed over the colorants below it, as the IOF prints it, when it draws no areas, and the others
        // erase them, also white. A palette color to which the map gives a spot definition has the knockout of the map, and an own color
        // without one is printed over them only when it has the overprint flag.
        public bool HasKnockout(SymColor color)
        {
            if (HasSpotDefinitionOfMap(color))
                return color.Knockout;
            if (answers.GetIofColor(color) is IofColor iofColor)
                return !IofPrintingInks.IsOverprinted(iofColor) || usesOfPaletteColors[color].HasFlag(InkUse.Areas);
            return !color.OverPrint;
        }

        // Does the map give a palette color a spot definition? A color of a course can have that of the purple of the map, but the printing
        // inks take its place.
        private static bool HasSpotDefinitionOfMap(SymColor color)
        {
            return color.HasSpotDefinition && color.GetInk(ColoringTechnique.IofBaseColors) == null;
        }

        // The spot colorant of the map that a palette color is at full tone, or null.
        private static Colorant GetSpotColorantAsSuch(SymColor color)
        {
            IReadOnlyList<InkComponent> definition = HasSpotDefinitionOfMap(color) ? color.GetInk(ColoringTechnique.PlatePrinting).Components : null;
            return (definition?.Count == 1 && definition[0].Factor == 1) ? definition[0].Colorant : null;
        }

        // The colorants of a palette color with their shares, also those that its spot definition erases with the share 0.
        private IEnumerable<InkComponent> GetComponents(SymColor color)
        {
            IEnumerable<InkComponent> definition = HasSpotDefinitionOfMap(color) ? color.GetInk(ColoringTechnique.PlatePrinting).Components.SelectMany(GetPrintedComponents) : Enumerable.Empty<InkComponent>();
            if (answers.GetIofColor(color) is IofColor iofColor)
                return IofPrintingInks.GetInk(iofColor).Components.Concat(definition.Where(component => component.Factor == 0)).DistinctBy(component => component.Colorant);
            if (answers.GetAnswer(color)?.OwnShade is Color ownShade)
                return IofPrintingInks.GetComponents(Shade.FromRgb(ownShade).Cmyk);
            return definition.Any() ? definition.OrderByDescending(component => component.Factor).DistinctBy(component => component.Colorant) : IofPrintingInks.GetComponents(color.CmykColor);
        }

        // The colorants that print a component of a spot definition: the spot colorant of the map, or the printing inks of the IOF color
        // that it is.
        private IEnumerable<InkComponent> GetPrintedComponents(InkComponent component)
        {
            return iofColorsOfColorants.TryGetValue(component.Colorant, out IofColor iofColor)
                ? IofPrintingInks.GetInk(iofColor).Components.Select(printed => new InkComponent(printed.Colorant, printed.Factor * component.Factor)) : new[] { component };
        }

        // Make the ink of a palette color. A white that erases the colorants below it has the share 0 of black, as an ink without
        // colorants draws nothing.
        private Ink MakeInk(SymColor color, IReadOnlyList<InkComponent> components)
        {
            if (components.Count == 0 && HasKnockout(color))
                components = new[] { new InkComponent(Colorant.Black, 0) };
            return (answers.GetIofColor(color) is IofColor iofColor && IofPrintingInks.GetInk(iofColor) is Ink ink && ink.Components.Any(component => component.Colorant.IsSpotColorant))
                ? new Ink(color.Name ?? "", components, () => ink.OwnAppearance) : new Ink(color.Name ?? "", ColoringTechnique.PlatePrinting, components);
        }
    }
}
