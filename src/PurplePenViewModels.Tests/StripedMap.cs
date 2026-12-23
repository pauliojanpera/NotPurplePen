// StripedMap.cs
//
// The maps that the tests of the colors write.

using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using PurplePen.MapModel;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// A map with stripes, one after another in each of its palette colors, and then a stripe of paper. They go on far outside a
    /// course, so each page and each part of the view shows them.
    /// </summary>
    internal static class StripedMap
    {
        /// <summary>The width of a stripe, in the coordinates of the map.</summary>
        public const float StripeWidth = 10;

        /// <summary>The left edge of the stripes, at which the first palette color has its first stripe.</summary>
        public const float Left = -500;

        private const float Right = 500, Bottom = -500, Top = 500;

        /// <summary>
        /// Writes a map with stripes.
        /// </summary>
        /// <param name="path">The path of the file.</param>
        /// <param name="format">The format of the file.</param>
        /// <param name="colors">The palette colors.</param>
        /// <param name="spotColorants">The spot colorants of their inks.</param>
        public static void Write(string path, MapFileFormat format, IReadOnlyList<SymColor> colors, params Colorant[] spotColorants)
        {
            using Map map = new Map(new Skia_TextMetrics(), null);
            using (map.Write()) {
                map.MapScale = 10000;
                foreach (Colorant colorant in spotColorants)
                    map.AddSpotColorant(colorant);

                for (int index = 0; index < colors.Count; ++index) {
                    AreaSymDef stripes = new AreaSymDef(colors[index].Name, (index + 1).ToString(CultureInfo.InvariantCulture) + ".0", map.AddColor(colors[index]), null);
                    map.AddSymdef(stripes);
                    for (float left = Left + index * StripeWidth; left < Right; left += (colors.Count + 1) * StripeWidth) {
                        PointF[] outline = { new PointF(left, Bottom), new PointF(left + StripeWidth, Bottom), new PointF(left + StripeWidth, Top), new PointF(left, Top), new PointF(left, Bottom) };
                        map.AddSymbol(new AreaSymbol(stripes, new SymPathWithHoles(new SymPath(outline), null), 0, new PointF()));
                    }
                }
            }
            InputOutput.WriteFile(path, map, format);
        }
    }
}
