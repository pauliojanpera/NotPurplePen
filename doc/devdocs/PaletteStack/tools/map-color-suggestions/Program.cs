// Prints which IOF colors MapColorSuggester suggests for the palette colors of map files, without a memory.
//
//   MapColorSuggestions [--all | --none] <folder or file>...
//
// It reads each OCAD and Mapper file of the folders. Of the maps with the same palette (the names, the OCAD ids and the CMYK
// values), it takes the one with the most symbol definitions. For each palette, it prints the specification whose symbols the
// suggestions come from, and the palette colors whose symbols and name tell different IOF colors, each with its symbols and
// what it draws in them: p points, l lines, f the fill of a line, a areas. --all prints each palette color that a symbol
// definition draws, and --none also those without a suggestion. The last lines are the totals.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;

static class Program
{
    static readonly string[] extensions = { ".ocd", ".omap", ".xmap" };

    static int Main(string[] args)
    {
        bool isPrintingAll = args.Contains("--all"), isPrintingNone = args.Contains("--none");
        List<string> files = args.Where(arg => !arg.StartsWith("--", StringComparison.Ordinal)).SelectMany(ListMaps).Distinct().ToList();

        ConcurrentBag<string> unread = new ConcurrentBag<string>();
        ConcurrentDictionary<string, PaletteReport> reports = new ConcurrentDictionary<string, PaletteReport>();
        Parallel.ForEach(files, file => {
            Map map = new Map(new Skia_TextMetrics(), new Skia_FileLoader(Path.GetDirectoryName(Path.GetFullPath(file))));
            try {
                InputOutput.ReadFile(file, map);
            }
            catch (Exception e) {
                unread.Add(string.Format("{0}: {1}", file, e.Message.Split('\n')[0]));
                return;
            }
            using (map.Read()) {
                PaletteReport report = new PaletteReport(file, map);
                reports.AddOrUpdate(report.Palette, report, (_, other) => report.IsBetterThan(other) ? report : other);
            }
        });

        List<PaletteReport> sorted = reports.Values.OrderBy(report => report.File, StringComparer.Ordinal).ToList();
        foreach (PaletteReport report in sorted) {
            Console.WriteLine("{0} [{1}]: {2} symbol definitions, {3} of {4} palette colors drawn", report.File, report.Table, report.SymdefCount, report.Colors.Count, report.PaletteSize);
            foreach (ColorReport color in report.Colors.Where(color => isPrintingAll || color.IsDisagreement || (isPrintingNone && color.IsWithout)))
                Console.WriteLine("  {0} {1}", color.IsDisagreement ? "!" : " ", color);
        }

        List<ColorReport> colors = sorted.SelectMany(report => report.Colors).ToList();
        Console.WriteLine();
        Console.WriteLine("map files: {0}, of which not read {1}", files.Count, unread.Count);
        foreach (string file in unread.OrderBy(file => file, StringComparer.Ordinal))
            Console.WriteLine("  " + file);
        Console.WriteLine("palettes: {0}, of which {1} have palette colors that a symbol definition draws", sorted.Count, sorted.Count(report => report.Colors.Count > 0));
        foreach (IGrouping<string, PaletteReport> table in sorted.Where(report => report.Colors.Count > 0).GroupBy(report => report.Table).OrderBy(table => table.Key, StringComparer.Ordinal))
            Console.WriteLine("  {0}: {1}", table.Key, table.Count());
        Console.WriteLine("palette colors drawn: {0}", colors.Count);
        Console.WriteLine("  suggestion from the symbols: {0}", colors.Count(color => color.FromSymbols is not null));
        Console.WriteLine("  suggestion from the name:    {0}", colors.Count(color => color.FromSymbols is null && color.FromName is not null));
        Console.WriteLine("  no suggestion:               {0}", colors.Count(color => color.IsWithout));
        Console.WriteLine("the symbols and the name tell the same: {0}", colors.Count(color => color.FromSymbols is not null && color.FromName is not null && !color.IsDisagreement));
        Console.WriteLine("the symbols and the name tell different IOF colors: {0}", colors.Count(color => color.IsDisagreement));
        foreach (IGrouping<(string, string), ColorReport> pair in colors.Where(color => color.IsDisagreement).GroupBy(color => (color.FromSymbols.Name, color.FromName.Name)).OrderByDescending(pair => pair.Count()))
            Console.WriteLine("  {0,3}  symbols {1,-24} name {2,-24} {3}", pair.Count(), pair.Key.Item1, pair.Key.Item2, string.Join(", ", pair.Select(color => color.Name).Distinct()));
        return 0;
    }

    // The map files of a folder with its subfolders, or the file itself.
    static IEnumerable<string> ListMaps(string path)
    {
        return Directory.Exists(path)
            ? Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories).Where(file => extensions.Contains(Path.GetExtension(file).ToLowerInvariant())
                && !file.Split(Path.DirectorySeparatorChar).Any(folder => folder == "bin" || folder == "obj"))
            : new string[] { path };
    }
}

// The suggestions for the palette of a map.
class PaletteReport
{
    public readonly string File, Palette, Table;
    public readonly int SymdefCount, PaletteSize;
    public readonly List<ColorReport> Colors;

    public PaletteReport(string file, Map map)
    {
        File = file;
        Palette = string.Join("\n", map.AllColors.Select(color => FormattableString.Invariant(
            $"{color.OcadId}\t{color.Name}\t{color.CmykColor.Cyan} {color.CmykColor.Magenta} {color.CmykColor.Yellow} {color.CmykColor.Black}")));
        SymdefCount = map.AllSymdefs.Count;
        PaletteSize = map.AllColors.Count;
        MapColorSuggester suggester = new MapColorSuggester(map, null, MapColorMemory.Read());
        Table = suggester.Table?.Name ?? "none";
        Colors = map.AllColors.Reverse().Where(color => map.AllSymdefs.Any(symdef => symdef.GetInkUses(color) != InkUse.None)).Select(color => new ColorReport(map, suggester, color)).ToList();
    }

    // Is this map a better example of the palette than another? The file name decides between maps with as many definitions.
    public bool IsBetterThan(PaletteReport other)
    {
        return SymdefCount > other.SymdefCount || (SymdefCount == other.SymdefCount && string.CompareOrdinal(File, other.File) < 0);
    }
}

// The suggestions for a palette color.
class ColorReport
{
    public readonly string Name;
    public readonly IofColor FromSymbols, FromName;
    readonly short ocadId;
    readonly string symbols;

    public ColorReport(Map map, MapColorSuggester suggester, SymColor color)
    {
        Name = color.Name;
        ocadId = color.OcadId;
        FromSymbols = suggester.SuggestFromSymbols(color);
        FromName = MapColorName.Read(color.Name);
        symbols = string.Join(", ", map.AllSymdefs.Where(symdef => symdef.GetInkUses(color) != InkUse.None).Select(symdef => symdef.SymbolId + " " + FormatUses(symdef, color)));
    }

    public bool IsDisagreement
    {
        get { return FromSymbols is not null && FromName is not null && !FromSymbols.Equals(FromName); }
    }

    public bool IsWithout
    {
        get { return FromSymbols is null && FromName is null; }
    }

    public override string ToString()
    {
        return string.Format("{0,-4} {1,-44} symbols: {2,-22} name: {3,-22} {4}", ocadId, Name, FromSymbols?.Name ?? "-", FromName?.Name ?? "-", symbols);
    }

    static string FormatUses(SymDef symdef, SymColor color)
    {
        InkUse uses = symdef.GetInkUses(color);
        return (uses.HasFlag(InkUse.Points) ? "p" : "") + (uses.HasFlag(InkUse.Lines) ? (symdef.IsFillOfLine(color) ? "f" : "l") : "") + (uses.HasFlag(InkUse.Areas) ? "a" : "");
    }
}
