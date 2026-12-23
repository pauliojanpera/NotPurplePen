using System;
using System.Collections.Generic;

namespace PurplePen.MapModel
{
    // What a palette color draws, and so what its ink is used for: points, lines or areas. The drawn shape gives the use,
    // and not the kind of the symbol. A palette color can have several uses, also in one symbol definition.
    [Flags]
    public enum InkUse
    {
        None = 0,
        Points = 1,     // A point symbol, or an element of an area pattern or of a line.
        Lines = 2,      // A line symbol of any width, the border line of an area, a hatching or a text.
        Areas = 4,      // The fill of an area symbol.
    }

    // The uses one by one.
    public static class InkUses
    {
        // Each use, in the order in which a drawing puts them one above another in a palette color, from the lowest.
        public static readonly IReadOnlyList<InkUse> All = Array.AsReadOnly(new[] { InkUse.Points, InkUse.Lines, InkUse.Areas });
    }

    // One use of the ink of a palette color. The context layer of a drawing gives the topmost of them in each pixel
    // (ColorantSeparations.Context), and the depth reduction takes the method of the pixel from it.
    // Color: the palette color.
    // Use: Points, Lines or Areas.
    public readonly record struct PaletteColorUse(SymColor Color, InkUse Use);

    // One use of the ink of an IOF color, which can have a depth reduction method of its own (DepthReductionMethods).
    // IofColor: the IOF color. Brown 100 % and brown 50 % are different inks.
    // Use: Points, Lines or Areas.
    public readonly record struct IofColorUse(IofColor IofColor, InkUse Use);
}
