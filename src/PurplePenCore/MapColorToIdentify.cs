using System;
using System.Collections.Generic;
using System.Linq;

using PurplePen.Graphics2D;
using PurplePen.MapModel;

namespace PurplePen
{
    // A palette color that the symbols of the maps of an event use, for the question which IOF color it is. The palette colors
    // with the same name and OCAD id in several maps are one, as they get one answer.
    public sealed class MapColorToIdentify
    {
        public MapColorToIdentify(PaletteColorKey key, CmykColor colorValue, IReadOnlyList<string> symbolNumbers, MapColorSuggestion suggestion)
        {
            Key = key;
            ColorValue = colorValue;
            SymbolNumbers = symbolNumbers;
            Suggestion = suggestion;
        }

        // The name and the OCAD id, by which the event keeps the answer.
        public PaletteColorKey Key { get; }

        // The color that shows the palette color to the user.
        public CmykColor ColorValue { get; }

        // The numbers of the symbols that the palette color draws, each once, from the lowest to the highest.
        public IReadOnlyList<string> SymbolNumbers { get; }

        // The suggestion, or null.
        public MapColorSuggestion Suggestion { get; }

        // Find the palette colors that the symbols of their maps use, in the order given.
        // paletteColors: the palette colors of the maps.
        // mapStandard: the map standard of the event (CourseAppearance.mapStandard).
        // memory: the answers that the user has confirmed before.
        public static IReadOnlyList<MapColorToIdentify> FindAll(IReadOnlyCollection<SymColor> paletteColors, string mapStandard, MapColorMemory memory)
        {
            Dictionary<SymColor, MapColorToIdentify> found = new Dictionary<SymColor, MapColorToIdentify>();
            foreach (IGrouping<Map, SymColor> colorsOfMap in paletteColors.GroupBy(color => color.ContainingMap)) {
                using (colorsOfMap.Key.Read()) {
                    MapColorSuggester suggester = new MapColorSuggester(colorsOfMap.Key, mapStandard, memory);
                    foreach (SymColor color in colorsOfMap) {
                        List<SymDef> symdefs = colorsOfMap.Key.AllSymdefs.Where(symdef => symdef.GetInkUses(color) != InkUse.None).ToList();
                        if (symdefs.Count > 0)
                            found.Add(color, new MapColorToIdentify(PaletteColorKey.Of(color), color.ColorValue, symdefs.Select(FormatSymbolNumber).ToList(), suggester.Suggest(color)));
                    }
                }
            }

            return paletteColors.Where(found.ContainsKey).Select(color => found[color]).GroupBy(color => color.Key).Select(Unite).ToList();
        }

        // Make one of the palette colors with the same name and OCAD id: the first one, with the symbols of all, and the
        // suggestion from the best source.
        private static MapColorToIdentify Unite(IGrouping<PaletteColorKey, MapColorToIdentify> colors)
        {
            return new MapColorToIdentify(colors.Key, colors.First().ColorValue,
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
