using System;
using System.Collections.Generic;
using System.Text;
using PurplePen.Graphics2D;

namespace PurplePen.MapModel
{
    // The document of a vector file, npp:document: the records of the maps that the file draws, to which its drawn objects
    // refer. The graphics target of the channel keeps it while it draws, and writes it into the file: an SVG file has it in
    // its metadata, and a PDF file has it as an embedded file. It is the same in both, so its coordinates are steps of
    // 0.001 mm of map in both (SvgNumbers.StepsPerMillimetre).
    public sealed class VectorFileDocument
    {
        // The namespace of the document, which the records of the content of the maps share (MapContentWriter), and the
        // version of its format, which grows without breaking its readers (F-3). Version 2 names the record of a symbol
        // definition npp:symdef and the record of a symbol npp:symbol, and numbers the symbol definitions by their places
        // in the lists of their maps. Version 3 names the record of a colorant npp:colorant, and writes the inks of a
        // palette color as its records npp:ink, with their components. Version 4 writes the depth reduction method of an
        // ink and of a process colorant (npp:depth-reduction-method). Version 5 writes the coloring technique of each
        // colorant in place of whether it is a process colorant, the inks of the display and of PMS printing, and the
        // source of a derived ink. Version 6 writes the IOF ink of a palette color, whose colorants are the base colors of
        // the IOF, in place of the ink of PMS printing. Version 7 writes a depth reduction method for each use of the ink of
        // laser printing, with the use. Version 8 has the model-based error diffusion as a kind of the methods.
        public const string Namespace = MapContentWriter.Namespace;
        public const string FormatVersion = "8";

        // How far from its origin a map's coordinates reach, in steps: the 8 m within which the map model's 32-bit
        // floats still resolve a step (S-1), and over which a map's georeference keeps its digits (S-2).
        private const double MapReachInSteps = 8000 * SvgNumbers.StepsPerMillimetre;

        // The records of the maps, in the order the maps first begin, and the same by the keys of the maps.
        private readonly List<MapRecord> maps = new List<MapRecord>();
        private readonly Dictionary<object, MapRecord> mapsByKey = new Dictionary<object, MapRecord>(new IdentityComparer<object>());

        // Whether the document carries the content of each map whose palette colors or objects the file draws
        // (MapContentWriter), so that the file is a self-supporting vector file, and not only the tables of the palette
        // colors and the symbol definitions that it draws.
        public bool WritesMapContent { get; set; }

        // The IOF inks that the export gives to the palette colors of the maps, which the content of the maps keeps, or null.
        public IIofInkSource IofInks { get; set; }

        // The records of the maps, in the order the maps first began.
        public IReadOnlyList<MapRecord> Maps
        {
            get { return maps; }
        }

        // The record of a map that begins, made when the map first begins (M-5).
        // mapKey: the key of the map.
        // label: what the map is called.
        public MapRecord BeginMap(object mapKey, string label)
        {
            MapRecord map;
            if (!mapsByKey.TryGetValue(mapKey, out map)) {
                map = new MapRecord(maps.Count + 1, label);
                mapsByKey.Add(mapKey, map);
                maps.Add(map);
            }
            return map;
        }

        // The record of a map that has begun, which a call of a graphics target describes.
        // mapKey: the key of the map.
        // callName: the name of the call.
        public MapRecord GetMap(object mapKey, string callName)
        {
            MapRecord map;
            if (!mapsByKey.TryGetValue(mapKey, out map))
                throw new InvalidOperationException(callName + ": no map has begun with this key.");
            return map;
        }

        // Write the document: the version of its format and the record of each map, with the views of the pages that show it
        // in an SVG file, where it lies in the real world, the content of the map (MapContentWriter) or the tables of the
        // palette colors and the symbol definitions that the file draws, and the course it draws with its course objects
        // (F-3, G-1, G-2, M-7, CD-1 to CD-3).
        // text: the text to append to.
        // declaresNamespace: whether the document declares its namespace, as nothing around it does.
        // getViews: gives the views of the pages that show a map, separated by spaces, or null for no views.
        public void Write(StringBuilder text, bool declaresNamespace, Func<MapRecord, string> getViews)
        {
            text.Append("<npp:document");
            if (declaresNamespace)
                text.Append(" xmlns:npp=\"").Append(Namespace).Append('"');
            text.Append(" version=\"").Append(FormatVersion).Append("\">\n");
            Func<object, int> recordNumberOfMapKey = key => {
                MapRecord record;
                return mapsByKey.TryGetValue(key, out record) ? record.Number : 0;
            };
            foreach (MapRecord map in maps) {
                text.Append("<npp:map n=\"").Append(SvgNumbers.FormatInteger(map.Number)).Append("\" label=\"")
                    .Append(MapContentWriter.EscapeAttribute(map.Label)).Append('"');
                string views = (getViews != null) ? getViews(map) : null;
                if (!string.IsNullOrEmpty(views))
                    text.Append(" views=\"").Append(views).Append('"');
                bool writesContent = WritesMapContent && map.Map != null;
                if (writesContent)
                    MapContentWriter.WriteAttributes(text, map.Map);
                if (!map.HasContent && !writesContent) {
                    text.Append("/>\n");
                    continue;
                }

                text.Append(">\n");
                if (map.Georeference != null)
                    WriteGeoreferenceRecord(text, map.Georeference);
                if (writesContent) {
                    MapContentWriter.WriteRecords(text, map.Map, recordNumberOfMapKey, map.DepthReductionMethods, IofInks);
                }
                else {
                    foreach (PaletteColorRecord color in map.Colors)
                        WriteColorRecord(text, color);
                    foreach (SymdefRecord symbol in map.Symbols)
                        WriteSymbolRecord(text, symbol);
                }
                if (map.Course != null)
                    WriteCourseRecord(text, map.Course);
                if (map.ObjectDescriptions != null)
                    WriteObjectRecords(text, map);
                text.Append("</npp:map>\n");
            }
            text.Append("</npp:document>\n");
        }

        // Write the record of where a map lies in the real world: the transform from the coordinates its drawing is
        // written in, steps of map, to real-world coordinates, written as every transform is and so left out when it
        // moves nothing (S-8, S-9), with the digits that keep any point within the map's reach less than a step of map
        // from where the exact transform takes it (S-2); and each identification of the coordinate system that the map
        // has (G-1, G-2).
        // text: the text to append to.
        // georeference: where the map lies in the real world.
        private static void WriteGeoreferenceRecord(StringBuilder text, MapGeoreference georeference)
        {
            SvgTransform stepsToRealWorld = new SvgTransform(
                georeference.A / SvgNumbers.StepsPerMillimetre, georeference.B / SvgNumbers.StepsPerMillimetre,
                georeference.C / SvgNumbers.StepsPerMillimetre, georeference.D / SvgNumbers.StepsPerMillimetre,
                georeference.E, georeference.F);
            string transform = stepsToRealWorld.Format(MapReachInSteps, stepsToRealWorld.LengthScale);

            text.Append("<npp:georeference");
            if (transform != "")
                text.Append(" transform=\"").Append(transform).Append('"');
            if (georeference.EpsgCode != 0)
                text.Append(" epsg=\"").Append(SvgNumbers.FormatInteger(georeference.EpsgCode)).Append('"');
            if (!string.IsNullOrWhiteSpace(georeference.Proj4String))
                text.Append(" proj4=\"").Append(MapContentWriter.EscapeAttribute(georeference.Proj4String.Trim())).Append('"');
            if (georeference.OcadGridAndZone != 0)
                text.Append(" ocad-grid-zone=\"").Append(SvgNumbers.FormatInteger(georeference.OcadGridAndZone)).Append('"');
            text.Append("/>\n");
        }

        // Write the record of a color: its position, name and CMYK values, which carry the fewest digits that give the
        // map's own values back, and whether it overprints, when it does (M-7, COL-4).
        // text: the text to append to.
        // color: the record of the color.
        private static void WriteColorRecord(StringBuilder text, PaletteColorRecord color)
        {
            text.Append("<npp:color position=\"").Append(SvgNumbers.FormatInteger(color.Position)).Append('"');
            if (!string.IsNullOrEmpty(color.Name))
                text.Append(" name=\"").Append(MapContentWriter.EscapeAttribute(color.Name)).Append('"');
            text.Append(" cmyk=\"");
            float[] components = { color.Color.Cyan, color.Color.Magenta, color.Color.Yellow, color.Color.Black };
            for (int index = 0; index < components.Length; ++index) {
                if (index > 0)
                    text.Append(',');
                text.Append(SvgNumbers.FormatShortest(components[index]));
            }
            text.Append('"');
            if (color.Overprint)
                text.Append(" overprint=\"1\"");
            text.Append("/>\n");
        }

        // Write the record of the course a map draws, in the terms of the event's .ppen file: its id, name, part, variation
        // and print scale, and its controls in the order the course visits them, each with its place, its id, code and
        // kind, and its position in steps of map, as the drawing gives coordinates (CD-1).
        // text: the text to append to.
        // course: the course.
        private static void WriteCourseRecord(StringBuilder text, CourseRecord course)
        {
            text.Append("<npp:course");
            if (!string.IsNullOrEmpty(course.Id))
                text.Append(" id=\"").Append(MapContentWriter.EscapeAttribute(course.Id)).Append('"');
            if (!string.IsNullOrEmpty(course.Name))
                text.Append(" name=\"").Append(MapContentWriter.EscapeAttribute(course.Name)).Append('"');
            if (course.Part > 0)
                text.Append(" part=\"").Append(SvgNumbers.FormatInteger(course.Part)).Append('"');
            if (!string.IsNullOrEmpty(course.Variation))
                text.Append(" variation=\"").Append(MapContentWriter.EscapeAttribute(course.Variation)).Append('"');
            if (course.PrintScale > 0)
                text.Append(" print-scale=\"").Append(SvgNumbers.FormatShortest(course.PrintScale)).Append('"');
            if (course.Controls.Count == 0) {
                text.Append("/>\n");
                return;
            }
            text.Append(">\n");
            for (int index = 0; index < course.Controls.Count; ++index) {
                CourseControlRecord control = course.Controls[index];
                text.Append("<npp:control n=\"").Append(SvgNumbers.FormatInteger(index + 1)).Append('"');
                if (!string.IsNullOrEmpty(control.Id))
                    text.Append(" id=\"").Append(MapContentWriter.EscapeAttribute(control.Id)).Append('"');
                if (!string.IsNullOrEmpty(control.Code))
                    text.Append(" code=\"").Append(MapContentWriter.EscapeAttribute(control.Code)).Append('"');
                if (!string.IsNullOrEmpty(control.Kind))
                    text.Append(" kind=\"").Append(MapContentWriter.EscapeAttribute(control.Kind)).Append('"');
                text.Append(" x=\"").Append(SvgNumbers.FormatInteger(SvgNumbers.ToSteps(control.Position.X)))
                    .Append("\" y=\"").Append(SvgNumbers.FormatInteger(SvgNumbers.ToSteps(control.Position.Y))).Append("\"/>\n");
            }
            text.Append("</npp:course>\n");
        }

        // Write the record of each course object of a map that the course describes and whose symbols drew a drawn object,
        // in the order they first drew one: the text form of its key, on which the symbol keys of its drawn objects build,
        // its kind, and the places of the course's controls it belongs to (CD-2, CD-3). The symbol key of a symbol of a
        // course object is the key of the course object, a slash and the index of the symbol.
        // text: the text to append to.
        // map: the record of the map.
        private static void WriteObjectRecords(StringBuilder text, MapRecord map)
        {
            HashSet<string> written = new HashSet<string>(StringComparer.Ordinal);
            foreach (string symbolKey in map.SymbolKeys) {
                int slash = symbolKey.LastIndexOf('/');
                if (slash < 0)
                    continue;
                string objectKey = symbolKey.Substring(0, slash);
                CourseObjectRecord description;
                if (!map.ObjectDescriptions.TryGetValue(objectKey, out description) || description == null || !written.Add(objectKey))
                    continue;
                text.Append("<npp:object key=\"").Append(MapContentWriter.EscapeAttribute(objectKey)).Append('"');
                if (!string.IsNullOrEmpty(description.Kind))
                    text.Append(" kind=\"").Append(MapContentWriter.EscapeAttribute(description.Kind)).Append('"');
                if (description.Controls != null && description.Controls.Length > 0) {
                    text.Append(" controls=\"");
                    for (int index = 0; index < description.Controls.Length; ++index) {
                        if (index > 0)
                            text.Append(' ');
                        text.Append(SvgNumbers.FormatInteger(description.Controls[index]));
                    }
                    text.Append('"');
                }
                text.Append("/>\n");
            }
        }

        // Write the record of a symbol definition in the table of the drawn symbol definitions: its number, id and name,
        // and the positions of the palette colors its palette color coverages are written in, when they are written in
        // any (M-7). The content of a map writes the same element with the fields of the symbol definition.
        // text: the text to append to.
        // symbol: the record of the symbol definition.
        private static void WriteSymbolRecord(StringBuilder text, SymdefRecord symbol)
        {
            text.Append("<npp:symdef n=\"").Append(SvgNumbers.FormatInteger(symbol.Number)).Append('"');
            if (!string.IsNullOrEmpty(symbol.Id))
                text.Append(" id=\"").Append(MapContentWriter.EscapeAttribute(symbol.Id)).Append('"');
            if (!string.IsNullOrEmpty(symbol.Name))
                text.Append(" name=\"").Append(MapContentWriter.EscapeAttribute(symbol.Name)).Append('"');
            if (symbol.ColorPositions.Count > 0) {
                text.Append(" colors=\"");
                for (int index = 0; index < symbol.ColorPositions.Count; ++index) {
                    if (index > 0)
                        text.Append(' ');
                    text.Append(SvgNumbers.FormatInteger(symbol.ColorPositions[index]));
                }
                text.Append('"');
            }
            text.Append("/>\n");
        }
    }

    // A palette color of a map's color table, as the document of a vector file records it once its transparency group writes a palette
    // color coverage (M-3, M-7).
    public sealed class PaletteColorRecord
    {
        // The color's position in the map's color table, counting from 0 at the bottom, by which its transparency groups
        // refer to it.
        public readonly int Position;

        // The color's name.
        public readonly string Name;

        // The color's CMYK values, as the map stores them.
        public readonly CmykColor Color;

        // Whether the color overprints the colors below it.
        public readonly bool Overprint;

        // Create the record of a color.
        // position: its position in the color table.
        // name: its name.
        // color: its CMYK values.
        // overprint: whether it overprints.
        public PaletteColorRecord(int position, string name, CmykColor color, bool overprint)
        {
            Position = position;
            Name = name;
            Color = color;
            Overprint = overprint;
        }
    }

    // A symbol definition of a map, as the document of a vector file records it once a palette color coverage or an object of it is
    // written: its number, by which the groups of its palette color coverages and objects refer to it, its id and name,
    // and the palette colors its palette color coverages are written in (M-6, M-7).
    public sealed class SymdefRecord
    {
        // The number by which the symbol definition's groups refer to it: its place in the list of the symbol
        // definitions of its map, counting from 1, or, for a key that is in no map, its place in the order the keys
        // are first written.
        public readonly int Number;

        // The symbol's id, such as "101.0".
        public readonly string Id;

        // The symbol's name.
        public readonly string Name;

        // The positions of the palette colors its palette color coverages are written in, from the bottom up.
        public readonly List<int> ColorPositions = new List<int>();

        // Create the record of a symbol.
        // number: its number within its map.
        // id: its id.
        // name: its name.
        public SymdefRecord(int number, string id, string name)
        {
            Number = number;
            Id = id;
            Name = name;
        }

        // Record that a palette color coverage of the symbol definition is written in a palette color.
        // position: the color's position in the color table.
        public void AddColor(int position)
        {
            int index = ColorPositions.BinarySearch(position);
            if (index < 0)
                ColorPositions.Insert(~index, position);
        }
    }

    // A labeled map, as the document of a vector file records it: its number and label, and the tables of the palette colors and the
    // symbol definitions drawn in it, which its transparency groups and symbol groups refer to (M-5, M-7), or the content
    // of the map (MapContentWriter).
    public sealed class MapRecord
    {
        // The number by which the map's groups refer to it, counting from 1 in the order maps first begin.
        public readonly int Number;

        // What the map is called.
        public readonly string Label;

        // The map whose palette colors and symbol definitions the record's drawn objects are of, which gives the content
        // of the record, or null while the record holds none of them. The record knows it from its drawn objects, as each
        // palette color and symbol definition knows its map.
        public Map Map { get; private set; }

        // The number that the next symbol definition gets that is in no map, as only the tests draw: the order in which
        // the symbol definitions are first written.
        private int nextNumberWithoutMap = 1;

        // The palette colors of the map's transparency groups, from the bottom of the color table up, and the same by
        // their keys.
        public readonly List<PaletteColorRecord> Colors = new List<PaletteColorRecord>();
        private readonly Dictionary<SymColor, PaletteColorRecord> colorsByKey = new Dictionary<SymColor, PaletteColorRecord>();

        // The symbol definitions of the map's objects, in the order of their numbers, and the same by their keys.
        public readonly List<SymdefRecord> Symbols = new List<SymdefRecord>();
        private readonly Dictionary<object, SymdefRecord> symbolsByKey = new Dictionary<object, SymdefRecord>(new IdentityComparer<object>());

        // Where the map lies in the real world, or null when that is not known (G-1, G-2).
        public MapGeoreference Georeference;

        // The course the map draws, as an export describes it, or null (CD-1).
        public CourseRecord Course;

        // The depth reduction methods that the export gives to the inks of the palette colors of the map and to the
        // process colorants, which the content of the map keeps (MapContentWriter), or null.
        public IDepthReductionMethodSource DepthReductionMethods;

        // What each course object that a course added to the map draws, by the text form of the course object's key, or
        // null (CD-2, CD-3).
        public IReadOnlyDictionary<string, CourseObjectRecord> ObjectDescriptions;

        // The symbol keys that the drawn objects of the map carry (data-k), each once, in the order they were first
        // written.
        public readonly List<string> SymbolKeys = new List<string>();
        private readonly HashSet<string> symbolKeysSeen = new HashSet<string>(StringComparer.Ordinal);

        // Whether the metadata holds anything within the map's record: its georeference, a table, its course or the
        // descriptions of its course objects.
        public bool HasContent
        {
            get { return Georeference != null || Colors.Count > 0 || Symbols.Count > 0 || Course != null || ObjectDescriptions != null; }
        }

        // Note the map whose palette color or symbol definition a drawn object of the record is of. All the drawn objects
        // of a record are of one map.
        // map: the map, or null for a key that is in no map.
        private void NoteMap(Map map)
        {
            if (map == null)
                return;
            if (Map != null && Map != map)
                throw new InvalidOperationException("MapRecord: the drawn objects of the record of a map are of two maps.");
            Map = map;
        }

        // Record that a drawn object of the map carries a symbol key.
        // symbolKey: the text form of the symbol key.
        public void RecordSymbolKey(string symbolKey)
        {
            if (symbolKeysSeen.Add(symbolKey))
                SymbolKeys.Add(symbolKey);
        }

        // Create the record of a map.
        // number: its number.
        // label: what it is called.
        internal MapRecord(int number, string label)
        {
            Number = number;
            Label = label;
        }

        // Record that a palette color coverage of a symbol definition is written, with its palette color and the symbols
        // whose keys its drawn object carries, and return the record of the symbol definition.
        // color: the palette color.
        // symdef: the symbol definition.
        // symbolKeys: the text forms of the symbol keys.
        public SymdefRecord RecordCoverage(SymColor color, SymDef symdef, IEnumerable<string> symbolKeys)
        {
            foreach (string symbolKey in symbolKeys)
                RecordSymbolKey(symbolKey);
            SymdefRecord symdefRecord = RecordSymbol(symdef, symdef.SymbolId, symdef.Name);
            symdefRecord.AddColor(RecordColor(color).Position);
            return symdefRecord;
        }

        // The record of a palette color of the map, made when its transparency group first writes a palette color
        // coverage.
        // color: the palette color.
        public PaletteColorRecord RecordColor(SymColor color)
        {
            PaletteColorRecord record;
            if (!colorsByKey.TryGetValue(color, out record)) {
                NoteMap(color.ContainingMap);
                record = new PaletteColorRecord(color.PositionInColorTable, color.Name, color.CmykColor, color.OverPrint);
                colorsByKey.Add(color, record);
                int index = 0;
                while (index < Colors.Count && Colors[index].Position < record.Position)
                    ++index;
                Colors.Insert(index, record);
            }
            return record;
        }

        // The record of a symbol definition of the map, made when a palette color coverage or an object of it is first
        // written. A symbol definition of a map has the number of its place in the list of the symbol definitions of the
        // map, counting from 1 (MapContentWriter.NumberOfSymdef); a key that is in no map, as only the tests draw, is
        // numbered in the order the keys are first written.
        // symbolKey: the key that identifies the symbol within the map.
        // id: its id.
        // name: its name.
        public SymdefRecord RecordSymbol(object symbolKey, string id, string name)
        {
            SymdefRecord record;
            if (!symbolsByKey.TryGetValue(symbolKey, out record)) {
                SymDef symdef = symbolKey as SymDef;
                int number;
                if (symdef != null && symdef.ContainingMap != null) {
                    if (nextNumberWithoutMap > 1)
                        throw new InvalidOperationException("MapRecord: the record of a map draws symbol definitions of a map and keys in no map.");
                    NoteMap(symdef.ContainingMap);
                    number = MapContentWriter.NumberOfSymdef(symdef);
                }
                else {
                    if (Map != null)
                        throw new InvalidOperationException("MapRecord: the record of a map draws symbol definitions of a map and keys in no map.");
                    number = nextNumberWithoutMap++;
                }
                record = new SymdefRecord(number, id, name);
                symbolsByKey.Add(symbolKey, record);
                int index = 0;
                while (index < Symbols.Count && Symbols[index].Number < number)
                    ++index;
                Symbols.Insert(index, record);
            }
            return record;
        }
    }
}
