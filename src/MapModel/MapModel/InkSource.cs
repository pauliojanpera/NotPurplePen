using System;

namespace PurplePen.MapModel
{
    // Gives the inks with which a drawing draws the palette colors of its maps. The source of a drawing in the palette color
    // order gives inks of the display and of laser printing, and that of a drawing in the rendering mode Colorants gives inks of
    // a print.
    public interface IInkSource
    {
        // The ink with which the drawing draws a palette color.
        // color: the palette color.
        Ink GetInk(SymColor color);
    }

    // The inks that the maps themselves give to their palette colors, of a coloring technique.
    public sealed class InksOfMaps : IInkSource
    {
        // The ink of the display, given or derived (SymColor.GetDisplayInk).
        public static readonly InksOfMaps Display = new InksOfMaps(color => color.GetDisplayInk());

        // The ink of the CMYK process colorants of laser printing, which is the CMYK value.
        public static readonly InksOfMaps LaserPrinting = new InksOfMaps(color => color.GetInk(ColoringTechnique.LaserPrinting));

        // The ink of the spot colorants of plate printing, or that of laser printing for a palette color that has none.
        public static readonly InksOfMaps PlatePrinting = new InksOfMaps(color => color.GetInk(ColoringTechnique.PlatePrinting) ?? color.GetInk(ColoringTechnique.LaserPrinting));

        private readonly Func<SymColor, Ink> getInk;

        private InksOfMaps(Func<SymColor, Ink> getInk)
        {
            this.getInk = getInk;
        }

        public Ink GetInk(SymColor color)
        {
            return getInk(color);
        }
    }
}
