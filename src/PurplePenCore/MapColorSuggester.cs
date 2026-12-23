using System;
using System.Collections.Generic;
using System.Linq;

using PurplePen.MapModel;

namespace PurplePen
{
    // What a suggestion for a palette color comes from.
    public enum MapColorSuggestionSource
    {
        Memory,         // The palette color of the same name and OCAD id in another palette, which the user has identified.
        Symbols,        // The numbers of the symbols that the palette color draws.
        Name,           // The name of the palette color.
    }

    // A suggestion which IOF color a palette color is. The user confirms it, or gives another answer.
    public sealed class MapColorSuggestion
    {
        public MapColorSuggestion(MapColorAnswer answer, MapColorSuggestionSource source)
        {
            Answer = answer;
            Source = source;
        }

        public MapColorAnswer Answer { get; }

        public MapColorSuggestionSource Source { get; }

        public override string ToString()
        {
            return string.Format("{0} ({1})", Answer, Source);
        }
    }

    // Suggests which IOF colors the palette colors of a map are. The CMYK values take no part, as they can be anything.
    public sealed class MapColorSuggester
    {
        private readonly IReadOnlyList<SymDef> symdefs;
        private readonly SymbolColorTable table;
        private readonly MapColorMemory memory;

        // Make the suggester of a map, which the map lets read.
        // map: the map.
        // mapStandard: the map standard of the event (CourseAppearance.mapStandard).
        // memory: the answers that the user has confirmed before.
        public MapColorSuggester(Map map, string mapStandard, MapColorMemory memory)
        {
            symdefs = map.AllSymdefs.ToList();
            table = SymbolColorTable.SelectFor(symdefs, mapStandard);
            this.memory = memory;
        }

        // The map specification whose symbols the suggestions come from, the one that fits the map best, or null when the
        // symbols of the map follow none.
        public SymbolColorTable Table
        {
            get { return table; }
        }

        // Suggest an answer for a palette color, from the first of these that gives one: the memory, the symbols and the name.
        // Null when none of them does.
        // color: the palette color.
        public MapColorSuggestion Suggest(SymColor color)
        {
            MapColorAnswer remembered = memory.FindAnswer(PaletteColorKey.Of(color));
            if (remembered != null)
                return new MapColorSuggestion(remembered, MapColorSuggestionSource.Memory);

            IofColor iofColor = SuggestFromSymbols(color);
            if (iofColor is not null)
                return new MapColorSuggestion(new MapColorAnswer(iofColor), MapColorSuggestionSource.Symbols);

            iofColor = MapColorName.Read(color.Name);
            return (iofColor is not null) ? new MapColorSuggestion(new MapColorAnswer(iofColor), MapColorSuggestionSource.Name) : null;
        }

        // The IOF color that most of the symbols of a palette color give it for what it draws in them, or null when no color
        // has most of them. Among several such colors, the name of the palette color decides.
        // color: the palette color.
        public IofColor SuggestFromSymbols(SymColor color)
        {
            if (table == null)
                return null;

            IofColor named = MapColorName.Read(color.Name);
            List<IReadOnlyCollection<IofColor>> colorsOfSymbols = symdefs.Where(symdef => symdef.GetInkUses(color) != InkUse.None).Select(symdef => table.GetIofColors(symdef, color, named)).ToList();
            List<IGrouping<IofColor, IofColor>> votes = colorsOfSymbols.SelectMany(colors => colors).GroupBy(iofColor => iofColor).ToList();
            int most = (votes.Count > 0) ? votes.Max(vote => vote.Count()) : 0;
            if (2 * most <= colorsOfSymbols.Count)
                return null;

            List<IofColor> suggested = votes.Where(vote => vote.Count() == most).Select(vote => vote.Key).ToList();
            return (suggested.Count == 1) ? suggested[0] : MapColorName.Select(color.Name, suggested);
        }
    }
}
