using System;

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
}
