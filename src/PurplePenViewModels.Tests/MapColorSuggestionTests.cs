// MapColorSuggestionTests.cs
//
// Tests of the parts that suggest the IOF color of a palette color: the colors of the symbols of the map specifications
// (SymbolColorTable), the names of the palette colors (MapColorName), and the choice from most of the symbols
// (MapColorSuggester).

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Suggests the IOF colors of the palette colors of maps whose symbol definitions a test describes, for example
    /// "101 lines Contour; 301 areas Water lines Shore; 502 fill Road lines Edge". The palette colors get their names from it.
    /// </summary>
    [TestFixture, NonParallelizable]
    public class MapColorSuggestionTests
    {
        private UserSettingsOfTest settings = null!;

        /// <summary>Makes user settings of the test, beside which there is no memory of the answers.</summary>
        [SetUp]
        public void Initialize()
        {
            settings = new UserSettingsOfTest();
        }

        /// <summary>Puts the user settings of the other tests back.</summary>
        [TearDown]
        public void CleanUp()
        {
            settings.Dispose();
        }

        // ===== The colors of the symbols of the specifications =====

        /// <summary>
        /// A specification tells the colors of what a palette color draws in a symbol. The number of the symbol has the part that
        /// the maker of the symbol set adds, or a number of the specification with two parts.
        /// </summary>
        /// <param name="specification">The name of the specification.</param>
        /// <param name="symbol">The description of the symbol definition, in which the palette color is A.</param>
        /// <param name="iofColors">The names of the IOF colors.</param>
        [TestCase("ISOM 2000", "101.0 lines A", "Brown 100%")]
        [TestCase("ISOM 2000", "401 areas A", "Yellow 100%, Yellow 75%")]
        [TestCase("ISOM 2000", "304 areas A lines B", "Blue 50%")]
        [TestCase("ISSOM 2007", "101.3 lines A", "Brown 100%")]
        [TestCase("ISOM 2017-2", "203.100 points A", "Black 100%")]
        [TestCase("ISOM 2017-2", "203.201 points A", "Black 100%, White")]
        [TestCase("ISOM 2017-2", "408 areas B lines A", "White, Green 30%", Description = "the lines where the area is better runnable")]
        [TestCase("ISOM 2017-2", "502 fill A lines B", "Brown 50%")]
        [TestCase("ISOM 2017-2", "502 fill B lines A", "Black 100%")]
        [TestCase("ISOM 2017-2", "502 lines A", "Black 100%, Brown 50%", Description = "the edges or the fill as a definition of its own")]
        [TestCase("ISOM 2017-2", "110 points A points B", "", Description = "the symbol has one color of points")]
        [TestCase("ISOM 2017-2", "900 points A", "", Description = "the specification does not have the symbol")]
        [TestCase("ISSkiOM 2019", "101 lines A", "Brown 100%", Description = "a symbol of ISOM 2017-2")]
        [TestCase("ISSkiOM 2019", "413 areas A points B", "Yellow 75%, Yellow 50%")]
        [TestCase("ISSkiOM 2019", "416 lines A", "Black 100%")]
        [TestCase("ISSkiOM 2019", "808 lines A", "Green for Ski-O 100%, Green 100%")]
        [TestCase("ISSkiOM 2019", "813.1 fill A lines B", "Green for Ski-O 100%")]
        [TestCase("ISSkiOM 2019", "813.1 fill B lines A", "White")]
        [TestCase("ISMTBOM 2022", "214 areas A", "Black 35%")]
        [TestCase("ISMTBOM 2022", "301 areas A lines A", "Blue 100%", Description = "the color that the area and the line can have")]
        [TestCase("ISSprOM 2019-2", "501 fill A lines B", "Brown 30%, Brown 50%")]
        [TestCase("ISSprOM 2019-2", "714 areas A lines B", "Purple 50%")]
        public void SpecificationTellsTheColorsOfASymbol(string specification, string symbol, string iofColors)
        {
            using Map map = MakeMap(symbol);
            using (map.Read()) {
                SymbolColorTable table = SymbolColorTable.All.Single(candidate => candidate.Name == specification);
                Assert.That(string.Join(", ", table.GetIofColors(map.AllSymdefs.Single(), Find(map, "A"), null)), Is.EqualTo(iofColors));
            }
        }

        /// <summary>
        /// The symbols of a map tell its specification, and the map standard of the event decides between those that fit equally. The
        /// specification of ski orienteering is for a map with most of the symbols that it adds.
        /// </summary>
        /// <param name="symbols">The description of the symbol definitions of the map.</param>
        /// <param name="mapStandard">The map standard of the event.</param>
        /// <param name="specification">The name of the specification, or null.</param>
        [TestCase("101 lines A; 401 areas B", "2000", "ISOM 2000")]
        [TestCase("101 lines A; 401 areas B", "2017", "ISOM 2017-2")]
        [TestCase("101 lines A; 401 areas B", "Spr2019", "ISSprOM 2019-2")]
        [TestCase("101 lines A; 401 areas B; 501.3 areas C points D; 512.3 lines D", "2017", "ISSprOM 2019-2")]
        [TestCase("101 lines A; 401 areas B; 823 points C; 824 areas D; 827 lines D", "2000", "ISMTBOM 2022")]
        [TestCase("101 lines A; 301.2 areas B lines C", "2017", "ISOM 2017-2")]
        [TestCase("801.1 lines A; 802.1 lines A; 803.1 lines A; 804.1 lines A; 813.1 lines A; 801.2 lines A; 802.2 lines A; 803.2 lines A; 804.2 lines A; 805 lines A; 807 lines A", "2017", "ISSkiOM 2019")]
        [TestCase("1 lines A; 2 areas B", "2017", null)]
        [TestCase("101 areas A; 401 lines B", "2017", null, Description = "the numbers of other symbols")]
        public void SymbolsTellTheSpecificationOfTheMap(string symbols, string mapStandard, string? specification)
        {
            using Map map = MakeMap(symbols);
            using (map.Read())
                Assert.That(new MapColorSuggester(map, mapStandard, MapColorMemory.Read()).Table?.Name, Is.EqualTo(specification));
        }

        // ===== The names of the palette colors =====

        /// <summary>The name of a palette color tells its IOF color in English or in Finnish, or as a PMS color.</summary>
        /// <param name="name">The name, as the palettes of maps have them.</param>
        /// <param name="iofColor">The name of the IOF color.</param>
        [TestCase("Brown", "Brown 100%")]
        [TestCase("Lower brown 30%", "Brown 30%")]
        [TestCase("Blue 100 % line symbols", "Blue 100%")]
        [TestCase("Grey (bare rock)", "Grey 100%")]
        [TestCase("Harmaa. (musta 30%) Aluekohde", "Grey 100%")]
        [TestCase("Ruskea 30% - Tien täyttöväri", "Brown 30%")]
        [TestCase("Ylempi violetti ratapainatukselle", "Purple 100%")]
        [TestCase("PMS471_Ruskea", "Brown 100%")]
        [TestCase("PMS 354", "Green for Ski-O 100%")]
        [TestCase("50% black", "Black 50%")]
        [TestCase("Green 50% over Yellow", "Green 50%")]
        [TestCase("Green for Ski-O", "Green for Ski-O 100%")]
        [TestCase("Olive Green", "Olive green")]
        [TestCase("Yellow100%/Green 50%", "Olive green")]
        [TestCase("Yellow/Green 100/50%", "Olive green")]
        [TestCase("Green 50%, Yellow", "Olive green")]
        [TestCase("Yellow 50% + Green 20%", "Yellow 50% + Green 20%")]
        [TestCase("Vihreä 100% + 50% Musta Viivakohde", "Dark green")]
        [TestCase("Tumma vihreä - kielletty pensas", "Dark green")]
        [TestCase("Dark green - hedge", "Dark green")]
        [TestCase("White over light brown", "White")]
        [TestCase("Valkoinen vihreän päällä", "White")]
        public void NameTellsTheIofColor(string name, string iofColor)
        {
            Assert.That(MapColorName.Read(name)?.Name, Is.EqualTo(iofColor));
        }

        /// <summary>A name that tells no IOF color, or not which percentage, tells nothing.</summary>
        /// <param name="name">The name.</param>
        [TestCase(null)]
        [TestCase("")]
        [TestCase("Registration black (all printed colors)")]
        [TestCase("Brown 0-30% (paved area, urban)")]
        [TestCase("Black 120%")]
        [TestCase("Purple/White")]
        [TestCase("Royal blue")]
        [TestCase("Yellow for logo")]
        [TestCase("Street infill 30%")]
        [TestCase("Red 100%")]
        public void OtherNameTellsNothing(string? name)
        {
            Assert.That(MapColorName.Read(name), Is.Null);
        }

        /// <summary>
        /// A name can select one of the colors that the symbols of the palette color have by the base color or by the percentage alone.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <param name="iofColors">The names of the IOF colors.</param>
        /// <param name="selected">The name of the IOF color that the name selects, or null.</param>
        [TestCase("Street infill 30%", "Brown 30%, Brown 50%", "Brown 30%")]
        [TestCase("Lower brown 30%", "Brown 30%, Brown 50%", "Brown 30%")]
        [TestCase("Musta 20% - Aluekohde", "Black 20%, Grey 100%", "Black 20%")]
        [TestCase("Dark Blue", "Black 100%, Blue 100%", "Blue 100%")]
        [TestCase("White mask", "White, Green 30%", "White")]
        [TestCase("Brown", "Brown 30%, Brown 50%", null)]
        [TestCase("Brown 20-50% (paved area)", "Brown 30%, Brown 50%", null)]
        [TestCase("Street infill", "Brown 30%, Brown 50%", null)]
        [TestCase("Red", "Black 100%, Blue 100%", null)]
        public void NameSelectsFromTheColorsOfTheSymbols(string name, string iofColors, string? selected)
        {
            Assert.That(MapColorName.Select(name, iofColors.Split(", ").Select(IofColor.FromName).ToList())?.Name, Is.EqualTo(selected));
        }

        // ===== The choice from the symbols =====

        /// <summary>
        /// The color that more than half of the symbols of a palette color give is the suggestion. The name decides between several such
        /// colors, and it gives the suggestion when no color has more than half.
        /// </summary>
        /// <param name="symbols">The description of the symbol definitions of the map.</param>
        /// <param name="name">The name of the palette color.</param>
        /// <param name="suggestion">The suggested color and its source, or an empty text.</param>
        [TestCase("101 lines Line; 102 lines Line; 201 lines Line", "Line", "Brown 100% (Symbols)")]
        [TestCase("101 lines Line; 201 lines Line", "Line", "")]
        [TestCase("101 lines Black; 201 lines Black", "Black", "Black 100% (Name)")]
        [TestCase("101 lines Black; 102 lines Black", "Black", "Brown 100% (Symbols)")]
        [TestCase("401 areas Open", "Open", "")]
        [TestCase("401 areas Open 75%", "Open 75%", "Yellow 75% (Symbols)")]
        [TestCase("401 areas Open; 412 areas Open points Dot", "Open", "Yellow 100% (Symbols)")]
        [TestCase("302 areas Water lines Shore; 304 lines Shore; 312 points Shore", "Shore", "Blue 100% (Symbols)")]
        [TestCase("401 areas Open; 900 points Other", "Other", "")]
        public void MostOfTheSymbolsGiveTheSuggestion(string symbols, string name, string suggestion)
        {
            using Map map = MakeMap(symbols);
            using (map.Read())
                Assert.That(new MapColorSuggester(map, "2017", MapColorMemory.Read()).Suggest(Find(map, name))?.ToString() ?? "", Is.EqualTo(suggestion));
        }

        /// <summary>
        /// A color that an earlier edition of the specification gave to the symbols is the suggestion when the name of the palette
        /// color tells it. Otherwise, the present edition gives the suggestion.
        /// </summary>
        /// <param name="symbols">The description of the symbol definitions of the map.</param>
        /// <param name="mapStandard">The map standard of the event.</param>
        /// <param name="name">The name of the palette color.</param>
        /// <param name="suggestion">The suggested color.</param>
        [TestCase("214 areas Black 35%", "2017", "Black 35%", "Black 35%")]
        [TestCase("214 areas Black 30% for bare rock", "2017", "Black 30% for bare rock", "Black 30%")]
        [TestCase("214 areas Harmaa. (musta 25%) Aluekohde", "2017", "Harmaa. (musta 25%) Aluekohde", "Grey 100%")]
        [TestCase("214 areas Black 40%", "2017", "Black 40%", "Black 35%")]
        [TestCase("214 areas Rock", "2017", "Rock", "Black 35%")]
        [TestCase("406 areas Slow; 408 areas Green 50%; 402 areas Open points Green 50%", "2017", "Green 50%", "Green 50%")]
        [TestCase("406 areas Slow; 408 areas Walk; 402 areas Open points Walk", "2017", "Walk", "Green 60%")]
        [TestCase("509.2 lines Black 50%; 522.1 points Black", "Spr2019", "Black 50%", "Black 50%")]
        [TestCase("509.2 lines Rail; 522.1 points Black", "Spr2019", "Rail", "Black 100%")]
        public void NameTellsAColorOfAnEarlierEdition(string symbols, string mapStandard, string name, string suggestion)
        {
            using Map map = MakeMap(symbols);
            using (map.Read())
                Assert.That(new MapColorSuggester(map, mapStandard, MapColorMemory.Read()).Suggest(Find(map, name))?.ToString(), Is.EqualTo(suggestion + " (Symbols)"));
        }

        // ===== The maps =====

        // Makes a map with the symbol definitions of a description, and with a palette color of each name in it.
        // description: the definitions, each with its number and with what it draws in which palette color.
        private static Map MakeMap(string description)
        {
            Map map = new Map(new Skia_TextMetrics(), null);
            using (map.Write()) {
                Dictionary<string, SymColor> colors = new Dictionary<string, SymColor>();
                foreach (string symbol in description.Split("; ")) {
                    Match match = Regex.Match(symbol, @"^(?<number>\S+)( (?<use>points|lines|fill|areas) (?<color>.+?)(?= points | lines | fill | areas |$))+$");
                    List<(string Use, SymColor Color)> drawn = new List<(string, SymColor)>();
                    foreach ((Capture use, Capture name) in match.Groups["use"].Captures.Zip(match.Groups["color"].Captures)) {
                        if (!colors.ContainsKey(name.Value))
                            colors.Add(name.Value, map.AddColor(name.Value, (short)colors.Count, 0, 0, 0, 1, false));
                        drawn.Add((use.Value, colors[name.Value]));
                    }
                    map.AddSymdef(MakeSymdef(match.Groups["number"].Value, drawn.ToLookup(part => part.Use, part => part.Color)));
                }
            }
            return map;
        }

        // Makes a symbol definition. The points of an area are a pattern and its lines a hatching. The points of a line are glyphs
        // along it.
        // number: the number of the symbol.
        // colors: the palette colors by what they draw.
        private static SymDef MakeSymdef(string number, ILookup<string, SymColor> colors)
        {
            Glyph points = new Glyph();
            foreach (SymColor color in colors["points"])
                points.AddFilledCircle(color, new PointF(0, 0), 0.4F);
            points.ConstructionComplete();

            if (colors.Contains("areas")) {
                AreaSymDef area = new AreaSymDef("Area", number, colors["areas"].Single(), null);
                foreach (SymColor color in colors["lines"])
                    area.AddHatching(new AreaSymDef.HatchInfo { hatchColor = color, hatchWidth = 0.1F, hatchSpacing = 0.5F });
                if (colors.Contains("points"))
                    area.AddPattern(new AreaSymDef.PatternInfo { patternWidth = 1, patternHeight = 1, patternGlyph = points });
                return area;
            }
            if (!colors.Contains("lines") && !colors.Contains("fill"))
                return new PointSymDef("Point", number, points, false);

            LineSymDef line = new LineSymDef("Line", number, colors["lines"].Single(), 0.5F, LineJoinMode.Round, LineCapMode.Flat);
            if (colors.Contains("fill"))
                line.SetSecondLine(colors["fill"].Single(), 0.3F, LineJoinMode.Round, LineCapMode.Flat);
            if (colors.Contains("points"))
                line.SetGlyphs(new[] { new LineSymDef.GlyphInfo { glyph = points, location = LineSymDef.GlyphLocation.Start, number = 1 } });
            return line;
        }

        // Finds the palette color of a name.
        private static SymColor Find(Map map, string name)
        {
            return map.AllColors.Single(color => color.Name == name);
        }
    }
}
