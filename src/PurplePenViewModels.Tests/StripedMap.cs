// StripedMap.cs
//
// The maps that the tests of the colors write.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;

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
        /// The names of the palette colors of the map with inks: one with an ink of the display that is given, one with an ink that is
        /// derived from the CMYK value, and one with an ink that is derived from two spot colorants.
        /// </summary>
        public static readonly IReadOnlyList<string> InkNames = new[] { "Given", "From CMYK", "From the plates" };

        /// <summary>The names of the spot colorants of the map with inks.</summary>
        public static readonly IReadOnlyList<string> SpotColorantNames = new[] { "BROWN", "GREEN" };

        /// <summary>The CMYK value of each palette color of the map with inks.</summary>
        public static readonly CmykColor CmykValueOfInks = CmykColor.FromCmyk(0.76F, 0, 0.91F, 0);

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

        /// <summary>
        /// Writes the map with inks, as a Mapper file.
        /// </summary>
        /// <param name="path">The path of the file.</param>
        public static void WriteWithInks(string path)
        {
            CmykColor value = CmykValueOfInks;
            SymColor[] colors = InkNames.Select((name, index) => new SymColor(name, (short)index, value.Cyan, value.Magenta, value.Yellow, value.Black, false)).ToArray();
            colors[0].SetInk(Ink.FromRgb(InkNames[0], 0.1F, 0.6F, 0.2F));
            Colorant brown = new Colorant(SpotColorantNames[0], CmykColor.FromCmyk(0, 0.56F, 1, 0.18F), null), green = new Colorant(SpotColorantNames[1], value, null);
            colors[2].SetSpotComposition(new[] { new InkComponent(brown, 0.5F), new InkComponent(green, 0.3F) });
            colors[2].DeriveInk(ColoringTechnique.Display, ColoringTechnique.PlatePrinting);
            Write(path, new MapFileFormat(MapFileFormatKind.OpenMapper, OpenMapperSubKind.OMap, 9), colors, brown, green);
        }

        /// <summary>
        /// Draws the map with inks far outside the course, and returns the colors of its stripes.
        /// </summary>
        /// <param name="view">The map display.</param>
        public static SKColor[] DrawInks(MapDisplay view)
        {
            return DrawStripes(view, InkNames.Count);
        }

        /// <summary>
        /// Draws a map with stripes far outside the course, and returns the color of each palette color.
        /// </summary>
        /// <param name="view">The map display.</param>
        /// <param name="count">The number of the palette colors.</param>
        public static SKColor[] DrawStripes(MapDisplay view, int count)
        {
            float period = (count + 1) * StripeWidth;
            SKColor[] pixels = OutputColors.DrawView(view, new RectangleF(Left, 450 - period / 2, period, period));
            int width = (int)Math.Sqrt(pixels.Length);
            return Enumerable.Range(0, count).Select(index => pixels[width / 2 * width + width * (2 * index + 1) / (2 * (count + 1))]).ToArray();
        }

        /// <summary>
        /// Reads the paint of the transparency group of each palette color of the map with inks from an SVG: the RGB value, and the CMYK
        /// value that the group has beside it, or null.
        /// </summary>
        /// <param name="svg">The document.</param>
        /// <param name="mapFile">The name of the file of the map.</param>
        public static IEnumerable<(SKColor Rgb, string? Cmyk)> ReadInksOfSvg(XElement svg, string mapFile)
        {
            XElement record = svg.Descendants().Single(element => element.Name.LocalName == "map" && (string?)element.Attribute("label") == mapFile);
            List<XElement> groups = svg.Descendants().Where(element => (string?)element.Attribute("data-m") == (string?)record.Attribute("n")).SelectMany(map => map.Descendants()).ToList();
            foreach (string name in InkNames) {
                string position = record.Elements().Single(element => element.Name.LocalName == "color" && (string?)element.Attribute("name") == name).Attribute("position")!.Value;
                yield return OutputColors.ReadSvg(groups.Single(group => (string?)group.Attribute("data-c") == position).Attribute("style")!.Value).Single();
            }
        }
    }
}
