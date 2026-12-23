using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using PurplePen.MapModel;

namespace PurplePen
{
    // The colors of the symbols of a map specification of the IOF: the IOF colors that the specification gives to the
    // number of a symbol, for each use that they have in it. The tables of the specifications are in the resource
    // SymbolColors.txt, which names its sources.
    public sealed class SymbolColorTable
    {
        private const string ResourceName = "PurplePen.Resources.SymbolColors.txt";
        private const string EarlierPrefix = "earlier ";

        private static readonly Lazy<IReadOnlyList<SymbolColorTable>> tables = new Lazy<IReadOnlyList<SymbolColorTable>>(ReadTables);

        private readonly Dictionary<string, SymbolColors> symbols = new Dictionary<string, SymbolColors>();
        private readonly Dictionary<string, SymbolColors> earlierSymbols = new Dictionary<string, SymbolColors>();     // Those that earlier editions gave other colors.
        private readonly HashSet<string> addedNumbers = new HashSet<string>();      // The numbers that the table adds to the one that it includes.

        private SymbolColorTable(string name, string mapStandard)
        {
            Name = name;
            MapStandard = mapStandard;
        }

        // The tables of all the specifications, in the order in which they are considered.
        public static IReadOnlyList<SymbolColorTable> All
        {
            get { return tables.Value; }
        }

        // The name of the specification.
        public string Name { get; }

        // The map standard of the events whose maps can have the specification (CourseAppearance.mapStandard).
        public string MapStandard { get; }

        // The table that fits the symbol definitions of a map best, or null when the symbols follow no specification. The map
        // standard of the event decides between tables that fit equally. A table that includes another one is for the maps of
        // a discipline, which have most of the symbols that it adds.
        // symdefs: the symbol definitions of the map.
        // mapStandard: the map standard of the event.
        public static SymbolColorTable SelectFor(IReadOnlyCollection<SymDef> symdefs, string mapStandard)
        {
            return All.Where(table => table.addedNumbers.Count == 0 || 2 * table.CountAddedNumbersIn(symdefs) > table.addedNumbers.Count)
                .Select(table => (Table: table, Fit: symdefs.Sum(table.GetFit))).Where(candidate => candidate.Fit > 0)
                .OrderByDescending(candidate => candidate.Fit).ThenByDescending(candidate => candidate.Table.MapStandard == mapStandard)
                .Select(candidate => candidate.Table).FirstOrDefault();
        }

        // The IOF colors that the specification gives to what a palette color draws in the symbols of a definition: one, or
        // several of which it is one. None when the specification does not tell, and when it does not have the number of the
        // symbol. A color of an earlier edition is one of them when the name of the palette color tells it.
        // symdef: the symbol definition.
        // color: the palette color.
        // named: the IOF color that the name of the palette color tells, or null.
        public IReadOnlyCollection<IofColor> GetIofColors(SymDef symdef, SymColor color, IofColor named)
        {
            string number = FindNumber(symdef);
            if (number == null)
                return Array.Empty<IofColor>();

            IReadOnlyCollection<IofColor> colors = symbols[number].GetIofColors(symdef, color);
            SymbolColors earlier;
            bool isOfEarlierEdition = earlierSymbols.TryGetValue(number, out earlier) && earlier.GetIofColors(symdef, color).Contains(named);
            return isOfEarlierEdition ? colors.Append(named).Distinct().ToArray() : colors;
        }

        // How a symbol definition fits the table: more than 0 when its number is in the table and it draws areas, or points and
        // lines, as the specification tells, less than 0 when it draws something else, and 0 when its number is not in the
        // table. A number of the specification with two parts tells more than its first part alone.
        private int GetFit(SymDef symdef)
        {
            string number = FindNumber(symdef);
            return (number == null) ? 0 : !symbols[number].Fits(symdef) ? -1 : number.Contains('.') ? 2 : 1;
        }

        // The number of the symbols that the table adds to the one that it includes and that a map has.
        private int CountAddedNumbersIn(IEnumerable<SymDef> symdefs)
        {
            return symdefs.SelectMany(symdef => GetNumbers(symdef.SymbolId)).Where(addedNumbers.Contains).Distinct().Count();
        }

        // The number of the table that a symbol definition has, or null.
        // symdef: the symbol definition.
        private string FindNumber(SymDef symdef)
        {
            string[] numbers = GetNumbers(symdef.SymbolId).Where(symbols.ContainsKey).ToArray();
            return numbers.FirstOrDefault(number => symbols[number].Fits(symdef)) ?? numbers.LastOrDefault();
        }

        // The numbers of a specification that the number of a symbol definition can mean, the most exact first. The makers of
        // the symbol sets add their own part to the number of the specification: OCAD writes 203.1 of the specification as
        // 203.100, 203.101 and so on, and 203.1 of a symbol set can be a variant of 203.
        // symbolId: the number of the symbol definition, or null.
        private static IEnumerable<string> GetNumbers(string symbolId)
        {
            string[] parts = (symbolId ?? "").Split('.');
            if (parts.Length > 1 && parts[1].Length > 0)
                yield return parts[0] + "." + ((parts[1].Length == 3) ? parts[1].Substring(0, 1) : parts[1]);
            yield return parts[0];
        }

        // Read the tables of the resource, whose comment lines tell its form.
        private static IReadOnlyList<SymbolColorTable> ReadTables()
        {
            List<SymbolColorTable> read = new List<SymbolColorTable>();
            bool isIncluding = false;
            using (StreamReader reader = new StreamReader(typeof(SymbolColorTable).Assembly.GetManifestResourceStream(ResourceName))) {
                for (string line = reader.ReadLine(); line != null; line = reader.ReadLine()) {
                    if (line.Length == 0 || line[0] == '#')
                        continue;

                    int colon = line.IndexOf(": ", StringComparison.Ordinal);
                    string key = line.Substring(0, colon), content = line.Substring(colon + 2);
                    if (key == "specification") {
                        string[] nameAndStandard = content.Split(" = ");
                        read.Add(new SymbolColorTable(nameAndStandard[0], nameAndStandard[1]));
                        isIncluding = false;
                    }
                    else if (key == "include") {
                        isIncluding = true;
                        SymbolColorTable included = read.First(table => table.Name == content);
                        foreach (KeyValuePair<string, SymbolColors> pair in included.symbols)
                            read[read.Count - 1].symbols.Add(pair.Key, pair.Value);
                        foreach (KeyValuePair<string, SymbolColors> pair in included.earlierSymbols)
                            read[read.Count - 1].earlierSymbols.Add(pair.Key, pair.Value);
                    }
                    else if (key.StartsWith(EarlierPrefix, StringComparison.Ordinal)) {
                        foreach (string number in key.Substring(EarlierPrefix.Length).Split(", "))
                            read[read.Count - 1].earlierSymbols[number] = SymbolColors.Read(content);
                    }
                    else {
                        SymbolColorTable table = read[read.Count - 1];
                        SymbolColors symbol = SymbolColors.Read(content);
                        foreach (string number in key.Split(", ")) {
                            if (isIncluding && !table.symbols.ContainsKey(number))
                                table.addedNumbers.Add(number);
                            table.symbols[number] = symbol;
                        }
                    }
                }
            }
            return read.AsReadOnly();
        }

        public override string ToString()
        {
            return Name;
        }

        // The IOF colors of a symbol of a specification by what they draw.
        private sealed class SymbolColors
        {
            private IReadOnlyList<IofColor> points = Array.Empty<IofColor>();
            private IReadOnlyList<IofColor> lines = Array.Empty<IofColor>();
            private IReadOnlyList<IofColor> fillOfLine = Array.Empty<IofColor>();
            private IReadOnlyList<IofColor> stripes = Array.Empty<IofColor>();
            private IReadOnlyList<IofColor> areas = Array.Empty<IofColor>();

            // Read the colors of a symbol from their text: "lines Black 100%; fill Brown 30% or Brown 50%".
            public static SymbolColors Read(string text)
            {
                SymbolColors symbol = new SymbolColors();
                foreach (string useText in text.Split("; ")) {
                    int space = useText.IndexOf(' ');
                    IofColor[] colors = useText.Substring(space + 1).Split(" or ").Select(name => IofColor.FromName(name) ?? throw new InvalidDataException(string.Format("'{0}' is no IOF color.", name))).ToArray();
                    switch (useText.Substring(0, space)) {
                        case "points": symbol.points = colors; break;
                        case "lines": symbol.lines = colors; break;
                        case "fill": symbol.fillOfLine = colors; break;
                        case "stripes": symbol.stripes = colors; break;
                        case "areas": symbol.areas = colors; break;
                        default: throw new InvalidDataException(string.Format("'{0}' names no use.", useText));
                    }
                }
                return symbol;
            }

            // Does a symbol definition draw an area when the symbol has one, and points or lines only when the symbol has them?
            public bool Fits(SymDef symdef)
            {
                InkUse uses = symdef.ContainingMap.AllColors.Aggregate(InkUse.None, (all, color) => all | symdef.GetInkUses(color));
                bool hasPointsOrLines = points.Count > 0 || lines.Count > 0 || stripes.Count > 0;
                return ((uses & InkUse.Areas) != 0) == (areas.Count > 0) && (hasPointsOrLines || (uses & (InkUse.Points | InkUse.Lines)) == 0);
            }

            // The colors of the symbol for what a palette color draws in a symbol definition. A palette color that draws areas and
            // also lines or points has a color that the symbol gives to both, when there is one.
            public IReadOnlyCollection<IofColor> GetIofColors(SymDef symdef, SymColor color)
            {
                InkUse uses = symdef.GetInkUses(color);
                IReadOnlyCollection<IofColor> colorsOfAreas = ((uses & InkUse.Areas) != 0) ? SelectWhenTold(areas, CountColors(symdef, InkUse.Areas)) : Array.Empty<IofColor>();
                IReadOnlyCollection<IofColor> colorsOfLines = ((uses & (InkUse.Points | InkUse.Lines)) != 0) ? GetColorsOfPointsAndLines(symdef, color, uses) : Array.Empty<IofColor>();
                IofColor[] shared = colorsOfAreas.Intersect(colorsOfLines).ToArray();
                return (shared.Length > 0) ? shared : colorsOfAreas.Union(colorsOfLines).ToArray();
            }

            // The colors of the symbol for the points and the lines that a palette color draws in a symbol definition. The makers of
            // the symbol sets draw some lines of a specification as points along a line, and its small areas as points and lines.
            private IReadOnlyCollection<IofColor> GetColorsOfPointsAndLines(SymDef symdef, SymColor color, InkUse uses)
            {
                if (symdef.IsFillOfLine(color))
                    return fillOfLine;

                InkUse use = ((uses & InkUse.Lines) != 0) ? InkUse.Lines : InkUse.Points;
                IReadOnlyList<IofColor> colors = (use == InkUse.Lines) ? lines : points;
                int count = CountColors(symdef, use);
                if (use == InkUse.Lines && CountColors(symdef, InkUse.Areas) > 0)
                    colors = colors.Concat(stripes).ToList();
                if (colors.Count == 0) {
                    colors = (use == InkUse.Lines) ? points : lines;
                    count = CountColors(symdef, InkUse.Points | InkUse.Lines);
                }
                if (count == 1 && !symdef.ContainingMap.AllColors.Any(symdef.IsFillOfLine))
                    colors = colors.Concat(fillOfLine).ToList();        // The edges of a line, or its fill, as a definition of their own.
                if (colors.Count == 0)
                    colors = areas;
                return SelectWhenTold(colors, count);
            }

            // The colors, or none when a symbol definition has more palette colors for the same thing than the symbol has colors, as
            // the symbol does not tell which of them is which.
            private static IReadOnlyCollection<IofColor> SelectWhenTold(IReadOnlyCollection<IofColor> colors, int paletteColorCount)
            {
                return (paletteColorCount <= colors.Count) ? colors : Array.Empty<IofColor>();
            }

            // The number of the palette colors with a use in a symbol definition, without those that fill its lines.
            private static int CountColors(SymDef symdef, InkUse use)
            {
                return symdef.ContainingMap.AllColors.Count(color => (symdef.GetInkUses(color) & use) != 0 && !symdef.IsFillOfLine(color));
            }
        }
    }
}
