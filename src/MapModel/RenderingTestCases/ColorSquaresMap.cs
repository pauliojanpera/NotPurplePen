using System.Drawing;
using PurplePen.Graphics2D;
using PurplePen.MapModel;

namespace RenderingTestCases
{
    // Builds maps of squares of one palette color each, for the tests of how the channels composite the colorants.
    public static class ColorSquaresMap
    {
        // The spot colorants of the tests, whose appearances are black.
        public static readonly Colorant SpotA = new Colorant("Spot A", CmykColor.FromCmyk(0, 0, 0, 1), null);
        public static readonly Colorant SpotB = new Colorant("Spot B", CmykColor.FromCmyk(0, 0, 0, 1), null);

        // An empty map that measures text with Skia, with the spot colorants of the tests.
        public static Map CreateMap()
        {
            Map map = new Map(new Skia_TextMetrics(), null);
            using (map.Write()) {
                map.AddSpotColorant(SpotA);
                map.AddSpotColorant(SpotB);
            }
            return map;
        }

        // Add a palette color without a spot definition on top of a map.
        public static SymColor AddProcessColor(Map map, string name, float cyan, float magenta, float yellow, float black,
                                               ColorBlendMode blendMode = ColorBlendMode.Normal, float opacity = 1)
        {
            SymColor color = new SymColor(name, (short)(map.AllColors.Count + 1), cyan, magenta, yellow, black, false);
            color.BlendMode = blendMode;
            color.Opacity = opacity;
            return map.AddColor(color);
        }

        // Add a palette color of spot colorants on top of a map, with the knockout when its name says so.
        public static SymColor AddSpotColor(Map map, string name, params InkComponent[] components)
        {
            return AddSpotColor(map, name, ColorBlendMode.Normal, components);
        }

        // Add a palette color of spot colorants with a blend mode on top of a map, with the knockout when its name says
        // so.
        public static SymColor AddSpotColor(Map map, string name, ColorBlendMode blendMode, params InkComponent[] components)
        {
            SymColor color = new SymColor(name, (short)(map.AllColors.Count + 1), 0, 0, 0, 1, false);
            color.SetSpotComposition(components);
            color.BlendMode = blendMode;
            color.Knockout = name.Contains("knockout");
            return map.AddColor(color);
        }

        // Add an area symbol definition of a fill without a border, and a square of 4 mm of it at a corner, to a map.
        public static AreaSymDef AddArea(Map map, SymColor color, float left, float bottom)
        {
            AreaSymDef symdef = new AreaSymDef(color.Name, (map.AllSymdefs.Count + 1).ToString(), color, null);
            map.AddSymdef(symdef);
            map.AddSymbol(new AreaSymbol(symdef, new SymPathWithHoles(CreateSquarePath(left, bottom, 4), null), 0, new PointF()));
            return symdef;
        }

        // Add a text symbol of the letter W, 4 mm high and wide, to a map. The letter goes beyond the bounding box of a symbol that is
        // narrower.
        // symbolWidth: the width of the symbol, or 0 for that of the letter.
        public static void AddLetter(Map map, SymColor color, float left, float top, float symbolWidth)
        {
            TextSymDef symdef = new TextSymDef(color.Name, (map.AllSymdefs.Count + 1).ToString(), TextSymDef.PreferredSymbolKind.NormalText, null);
            symdef.SetFont("Roboto", 4, TextEffects.Regular, color, 4, 0, 0, 0, null, 0, 1, TextSymDefHorizAlignment.Left, TextSymDefVertAlignment.TopAscent);
            map.AddSymdef(symdef);
            map.AddSymbol(new TextSymbol(symdef, new string[] { "W" }, new PointF(left, top), 0, symbolWidth, TextSymDefHorizAlignment.Default, TextSymDefVertAlignment.Default));
        }

        // The closed path of a square.
        public static SymPath CreateSquarePath(float left, float bottom, float size)
        {
            return new SymPath(new PointF[] {
                new PointF(left, bottom), new PointF(left + size, bottom), new PointF(left + size, bottom + size),
                new PointF(left, bottom + size), new PointF(left, bottom) });
        }
    }
}
