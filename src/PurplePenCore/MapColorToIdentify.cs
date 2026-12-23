using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

using PurplePen.MapModel;

namespace PurplePen
{
    // A palette color that the symbols of the maps of an event use, for the question which IOF color it is. The palette colors
    // with the same name and OCAD id in several maps are one, as they get one answer.
    public sealed class MapColorToIdentify
    {
        public MapColorToIdentify(PaletteColorKey key, Color shownColor, IReadOnlyList<string> symbolNumbers, MapColorSuggestion suggestion)
        {
            Key = key;
            ShownColor = shownColor;
            SymbolNumbers = symbolNumbers;
            Suggestion = suggestion;
        }

        // The name and the OCAD id, by which the event keeps the answer.
        public PaletteColorKey Key { get; }

        // The color in which the map display shows the palette color (MapDisplay.GetShownColor).
        public Color ShownColor { get; }

        // The numbers of the symbols that the palette color draws, each once, from the lowest to the highest.
        public IReadOnlyList<string> SymbolNumbers { get; }

        // The suggestion, or null.
        public MapColorSuggestion Suggestion { get; }

        // Find the names and the OCAD ids of the palette colors that FindAll finds, in the same order.
        // mapDisplay: the map display.
        public static IReadOnlyList<PaletteColorKey> FindKeys(MapDisplay mapDisplay)
        {
            bool IsUsed(SymColor color)
            {
                using (color.ContainingMap.Read())
                    return FindSymdefs(color).Any();
            }

            return mapDisplay.GetPaletteColorsOfMaps().Where(IsUsed).Select(PaletteColorKey.Of).Distinct().ToList();
        }

        // Find the palette colors that the symbols of the maps of a map display use, in the order of its palette stack from top to
        // bottom (MapDisplay.GetPaletteColorsOfMaps).
        // mapDisplay: the map display.
        // mapStandard: the map standard of the event (CourseAppearance.mapStandard).
        // memory: the answers that the user has confirmed before.
        public static IReadOnlyList<MapColorToIdentify> FindAll(MapDisplay mapDisplay, string mapStandard, MapColorMemory memory)
        {
            IReadOnlyList<SymColor> paletteColors = mapDisplay.GetPaletteColorsOfMaps();
            Dictionary<SymColor, MapColorToIdentify> found = new Dictionary<SymColor, MapColorToIdentify>();
            foreach (IGrouping<Map, SymColor> colorsOfMap in paletteColors.GroupBy(color => color.ContainingMap)) {
                using (colorsOfMap.Key.Read()) {
                    MapColorSuggester suggester = new MapColorSuggester(colorsOfMap.Key, mapStandard, memory);
                    foreach (SymColor color in colorsOfMap) {
                        List<SymDef> symdefs = FindSymdefs(color).ToList();
                        if (symdefs.Count > 0)
                            found.Add(color, new MapColorToIdentify(PaletteColorKey.Of(color), mapDisplay.GetShownColor(color), symdefs.Select(FormatSymbolNumber).ToList(), suggester.Suggest(color)));
                    }
                }
            }

            return paletteColors.Where(found.ContainsKey).Select(color => found[color]).GroupBy(color => color.Key).Select(Unite).ToList();
        }

        // The symbols of its map that a palette color draws. The map lets read.
        private static IEnumerable<SymDef> FindSymdefs(SymColor color)
        {
            return color.ContainingMap.AllSymdefs.Where(symdef => symdef.GetInkUses(color) != InkUse.None);
        }

        // Make one of the palette colors with the same name and OCAD id: the first one, with the symbols of all, and the
        // suggestion from the best source.
        private static MapColorToIdentify Unite(IGrouping<PaletteColorKey, MapColorToIdentify> colors)
        {
            return new MapColorToIdentify(colors.Key, colors.First().ShownColor,
                colors.SelectMany(color => color.SymbolNumbers).Where(number => number.Length > 0).Distinct().OrderBy(number => number, new SymbolNumberComparer()).ToList(),
                colors.Select(color => color.Suggestion).Where(suggestion => suggestion != null).OrderBy(suggestion => suggestion.Source).FirstOrDefault());
        }

        // The number of a symbol without a second part that is zero: "101.0" is "101". Empty for a symbol without a number.
        private static string FormatSymbolNumber(SymDef symdef)
        {
            string[] parts = (symdef.SymbolId ?? "").Split('.');
            return (parts.Length == 2 && parts[1].All(digit => digit == '0')) ? parts[0] : string.Join(".", parts);
        }

        // Compares symbol numbers part by part, "99" before "101", and "101.2" before "101.10".
        private sealed class SymbolNumberComparer : IComparer<string>
        {
            public int Compare(string x, string y)
            {
                int[] xParts = Parse(x), yParts = Parse(y);
                for (int index = 0; index < Math.Min(xParts.Length, yParts.Length); ++index) {
                    if (xParts[index] != yParts[index])
                        return xParts[index].CompareTo(yParts[index]);
                }
                return (xParts.Length != yParts.Length) ? xParts.Length.CompareTo(yParts.Length) : string.CompareOrdinal(x, y);
            }

            private static int[] Parse(string number)
            {
                return number.Split('.').Select(part => int.TryParse(part, out int value) ? value : int.MaxValue).ToArray();
            }
        }
    }
}
