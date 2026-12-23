using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using PurplePen.Graphics2D;

namespace PurplePen.MapModel
{
    // A part of a drawing, which the document defines once for every page that shows it (L-2, L-4).
    public sealed class SvgPart
    {
        // What the part holds; the group is written as the part's definition, with no attribute but its id.
        public readonly SvgGroup Content = new SvgGroup();

        // The maps the part holds, in the order they first begin within it.
        public readonly List<SvgMapRecord> Maps = new List<SvgMapRecord>();
    }

    // A clip: the union of paths in steps, each filled under its rule, that a group or a page clips to (D-2). Its clip
    // path holds an element for each path, and SVG clips to the union of what they fill.
    public sealed class SvgClip
    {
        // The data of the paths.
        public readonly IReadOnlyList<string> PathData;

        // Whether each path is filled under the even-odd rule rather than the nonzero one.
        public readonly IReadOnlyList<bool> EvenOdd;

        // Create a clip to the union of paths.
        // pathData: the data of the paths.
        // evenOdd: whether each path is filled under the even-odd rule.
        public SvgClip(IReadOnlyList<string> pathData, IReadOnlyList<bool> evenOdd)
        {
            PathData = pathData;
            EvenOdd = evenOdd;
        }
    }

    // A pattern: a tile repeated across the user space of what it paints. The document defines it once, however many
    // styles paint with it. A pattern is one of three:
    // - The tile of a pattern brush, its middle on the origin and turned by its angle, as the Skia target repeats the
    //   tile its brush target drew (D-7).
    // - The definition of a coverage prototype of a hatching or an area pattern, in one palette color: a tile of the
    //   coverage prototype in its own coordinates, origin-bound, painted in the color of the palette color, with its gaps
    //   unpainted.
    // - A configuration: the definition of a coverage prototype referred to with the transformation of a palette cutter,
    //   which places the tile in the user space of what the configuration paints (patternTransform).
    public sealed class SvgPattern
    {
        // What the tile holds, in the pattern's own coordinates, in steps. A configuration holds nothing: it repeats the
        // tile of its definition.
        public readonly SvgGroup Content = new SvgGroup();

        // The tile, in the pattern's own coordinates, in steps: its left and top edges and its size.
        public readonly float Left, Top, Width, Height;

        // The angle the pattern is turned by, in degrees from the x axis towards the y axis.
        public readonly float Angle;

        // The definition that a configuration refers to, or null for a pattern that holds its own tile.
        public readonly SvgPattern Definition;

        // The transform of a configuration from the pattern's own coordinates to those of what it paints, or null.
        public readonly SvgTransform Transform;

        // How far from the origin of the pattern's own coordinates the tile of a configuration and the areas that it
        // paints reach, which decides the digits of its transform (S-2). Each area that it paints extends the reach.
        public double Reach { get; private set; }

        // Create the pattern of a pattern brush, its tile still to be drawn, its middle on the origin.
        // width, height: the size of the tile, in steps.
        // angle: the angle it is turned by, in degrees.
        public SvgPattern(float width, float height, float angle)
            : this(-width / 2, -height / 2, width, height)
        {
            Angle = angle;
        }

        // Create the definition of a coverage prototype, its tile still to be drawn.
        // left, top, width, height: the tile, in steps.
        public SvgPattern(float left, float top, float width, float height)
        {
            Left = left;
            Top = top;
            Width = width;
            Height = height;
        }

        // Create a configuration, which refers to a definition with a transform. Its reach is that of the tile of the
        // definition, until it paints an area.
        // definition: the definition of the coverage prototype.
        // transform: the transform from the definition's coordinates to those of what the configuration paints.
        public SvgPattern(SvgPattern definition, SvgTransform transform)
        {
            Definition = definition;
            Transform = transform;
            SvgBounds tile = new SvgBounds();
            tile.Include(definition.Left, definition.Top);
            tile.Include(definition.Left + definition.Width, definition.Top + definition.Height);
            Reach = tile.ReachFromOrigin;
        }

        // Extend the reach of a configuration over an area that it paints.
        // bounds: the bounds of the area, in the user space of what the configuration paints.
        public void ExtendReachOver(SvgBounds bounds)
        {
            SvgBounds inPattern = new SvgBounds();
            inPattern.IncludeTransformed(bounds, Transform.Inverse());
            Reach = Math.Max(Reach, inPattern.ReachFromOrigin);
        }
    }

    // An image: a bitmap's written data, which the document holds once however often it is drawn, and the size in
    // pixels that the elements drawing it scale to their rectangles (B-3 to B-5).
    public sealed class SvgImage
    {
        // The size of the image, in pixels.
        public readonly int Width, Height;

        // The reference to the image's data: a data URI when embedded, or the reference to a linked file.
        public readonly string Href;

        // Create an image.
        // width, height: its size in pixels.
        // href: the reference to its data.
        public SvgImage(int width, int height, string href)
        {
            Width = width;
            Height = height;
            Href = href;
        }
    }

    // The filter that draws an image lighter, as at an intensity below 1: each color channel, from 0 to 1, becomes the
    // intensity times itself, plus 1 less the intensity, in sRGB, as the Skia target lightens a bitmap, and its alpha
    // stays as it is (B-6). The image keeps its own data, which the document holds once however lightly it is drawn.
    public sealed class SvgLighterFilter
    {
        // The slope and the intercept of each color channel's linear transfer, as written.
        public readonly string Slope, Intercept;

        // Create the filter of an intensity.
        // slope: the slope of each channel's transfer, the intensity, as written.
        // intercept: the intercept of each channel's transfer, 1 less the intensity, as written.
        public SvgLighterFilter(string slope, string intercept)
        {
            Slope = slope;
            Intercept = intercept;
        }
    }

    // A palette color of a map's color table, as the metadata records it once its transparency group writes a palette
    // color coverage (M-3, M-7).
    public sealed class SvgColorRecord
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
        public SvgColorRecord(int position, string name, CmykColor color, bool overprint)
        {
            Position = position;
            Name = name;
            Color = color;
            Overprint = overprint;
        }
    }

    // A symbol definition of a map, as the metadata records it once a palette color coverage or an object of it is
    // written: its number, by which the groups of its palette color coverages and objects refer to it, its id and name,
    // and the palette colors its palette color coverages are written in (M-6, M-7).
    public sealed class SvgSymbolRecord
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
        public SvgSymbolRecord(int number, string id, string name)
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

    // A labeled map, as the metadata records it: its number and label, and the tables of the palette colors and the
    // symbol definitions drawn in it, which its transparency groups and symbol groups refer to (M-5, M-7), or the content
    // of the map (MapContentWriter).
    public sealed class SvgMapRecord
    {
        // The number by which the map's groups refer to it, counting from 1 in the order maps first begin.
        public readonly int Number;

        // What the map is called.
        public readonly string Label;

        // The key with which the map began on the target, or null.
        public readonly object Key;

        // The map whose palette colors and symbol definitions the record's drawn objects are of, which gives the content
        // of the record, or null while the record holds none of them. The record knows it from its drawn objects, as each
        // palette color and symbol definition knows its map.
        public Map Map { get; private set; }

        // The number that the next symbol definition gets that is in no map, as only the tests draw: the order in which
        // the symbol definitions are first written.
        private int nextNumberWithoutMap = 1;

        // The palette colors of the map's transparency groups, from the bottom of the color table up, and the same by
        // their keys.
        public readonly List<SvgColorRecord> Colors = new List<SvgColorRecord>();
        private readonly Dictionary<object, SvgColorRecord> colorsByKey = new Dictionary<object, SvgColorRecord>(new IdentityComparer<object>());

        // The symbol definitions of the map's objects, in the order of their numbers, and the same by their keys.
        public readonly List<SvgSymbolRecord> Symbols = new List<SvgSymbolRecord>();
        private readonly Dictionary<object, SvgSymbolRecord> symbolsByKey = new Dictionary<object, SvgSymbolRecord>(new IdentityComparer<object>());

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
                throw new InvalidOperationException("SvgMapRecord: the drawn objects of the record of a map are of two maps.");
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
        public SvgMapRecord(int number, string label)
            : this(number, label, null)
        {
        }

        // Create the record of a map that began with a key.
        // number: its number.
        // label: what it is called.
        // key: the key with which it began on the target.
        public SvgMapRecord(int number, string label, object key)
        {
            Number = number;
            Label = label;
            Key = key;
        }

        // The record of a palette color of the map, made when its transparency group first writes a palette color
        // coverage.
        // colorKey: the key that identifies the color within the map.
        // position: its position in the color table.
        // name: its name.
        // color: its CMYK values.
        // overprint: whether it overprints.
        public SvgColorRecord RecordColor(object colorKey, int position, string name, CmykColor color, bool overprint)
        {
            SvgColorRecord record;
            if (!colorsByKey.TryGetValue(colorKey, out record)) {
                SymColor paletteColor = colorKey as SymColor;
                if (paletteColor != null)
                    NoteMap(paletteColor.ContainingMap);
                record = new SvgColorRecord(position, name, color.Clone(), overprint);
                colorsByKey.Add(colorKey, record);
                int index = 0;
                while (index < Colors.Count && Colors[index].Position < position)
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
        public SvgSymbolRecord RecordSymbol(object symbolKey, string id, string name)
        {
            SvgSymbolRecord record;
            if (!symbolsByKey.TryGetValue(symbolKey, out record)) {
                SymDef symdef = symbolKey as SymDef;
                int number;
                if (symdef != null && symdef.ContainingMap != null) {
                    if (nextNumberWithoutMap > 1)
                        throw new InvalidOperationException("SvgMapRecord: the record of a map draws symbol definitions of a map and keys in no map.");
                    NoteMap(symdef.ContainingMap);
                    number = MapContentWriter.NumberOfSymdef(symdef);
                }
                else {
                    if (Map != null)
                        throw new InvalidOperationException("SvgMapRecord: the record of a map draws symbol definitions of a map and keys in no map.");
                    number = nextNumberWithoutMap++;
                }
                record = new SvgSymbolRecord(number, id, name);
                symbolsByKey.Add(symbolKey, record);
                int index = 0;
                while (index < Symbols.Count && Symbols[index].Number < number)
                    ++index;
                Symbols.Insert(index, record);
            }
            return record;
        }
    }

    // A page: parts shown through a clip and a transform onto paper, with a view of its paper and an Inkscape page
    // that carry its name (L-3, L-6, F-4).
    public sealed class SvgPage
    {
        // What the page is called, or null for no name.
        public readonly string Name;

        // The id of the page's view: its name as an XML name, unique among the views (L-5).
        public readonly string ViewId;

        // The size of the paper in millimetres.
        public readonly double Width, Height;

        // Where the page lies on the document's canvas: the left edge, in millimetres.
        public readonly double Left;

        // The transform from the steps of the parts to the page's millimetres.
        public readonly SvgTransform StepsToPage;

        // The clip, in steps: the area of the map that the page shows.
        public readonly SvgClip Clip;

        // The bounds of the clip, in steps.
        public readonly SvgBounds ClipBounds;

        // The parts the page shows, from the bottom up.
        public readonly List<SvgPart> Parts;

        // Create a page.
        public SvgPage(string name, string viewId, double width, double height, double left, SvgTransform stepsToPage, SvgClip clip, SvgBounds clipBounds,
                       List<SvgPart> parts)
        {
            Name = name;
            ViewId = viewId;
            Width = width;
            Height = height;
            Left = left;
            StepsToPage = stepsToPage;
            Clip = clip;
            ClipBounds = clipBounds;
            Parts = parts;
        }
    }

    // The document being written: the parts it defines, the maps within them, and the pages that show them. Its text is
    // written at the end, when everything in it is known.
    public sealed class SvgDocument
    {
        // The namespace of the metadata, which the records of the content of the maps share (MapContentWriter), and the
        // version of its format, which grows without breaking its readers (F-3). Version 2 names the record of a symbol
        // definition npp:symdef and the record of a symbol npp:symbol, and numbers the symbol definitions by their places
        // in the lists of their maps. Version 3 names the record of a colorant npp:colorant, and writes the inks of a
        // palette color as its records npp:ink, with their components. Version 4 writes the depth reduction method of an
        // ink and of a process colorant (npp:depth-reduction-method). Version 5 writes the coloring technique of each
        // colorant in place of whether it is a process colorant, the inks of the display and of PMS printing, and the
        // source of a derived ink. Version 6 writes the IOF ink of a palette color, whose colorants are the base colors of
        // the IOF, in place of the ink of PMS printing.
        public const string MetadataNamespace = MapContentWriter.Namespace;
        public const string FormatVersion = "6";

        // The namespaces of Inkscape's elements and attributes, which mark the pages as Inkscape's own pages (L-6, F-3).
        public const string InkscapeNamespace = "http://www.inkscape.org/namespaces/inkscape";
        public const string SodipodiNamespace = "http://sodipodi.sourceforge.net/DTD/sodipodi-0.dtd";

        // The gap between pages laid side by side, in millimetres.
        private const double GapBetweenPages = 10;

        // How far from its origin a map's coordinates reach, in steps: the 8 m within which the map model's 32-bit
        // floats still resolve a step (S-1), and over which a map's georeference keeps its digits (S-2).
        private const double MapReachInSteps = 8000 * SvgNumbers.StepsPerMillimetre;

        // The paints of the document's styles.
        public readonly SvgPaints Paints;

        // The parts, in the order they began.
        public readonly List<SvgPart> Parts = new List<SvgPart>();

        // The maps, in the order they first began.
        public readonly List<SvgMapRecord> Maps = new List<SvgMapRecord>();

        // Whether the metadata carries the content of each map whose palette colors or objects the document draws
        // (MapContentWriter), and not only the tables of the palette colors and the symbol definitions that it draws.
        public bool WritesMapContent;

        // The IOF inks that the export gives to the palette colors of the maps, which the content of the maps keeps, or null.
        public IIofInkSource IofInks;

        // The pages, in the order they were added.
        private readonly List<SvgPage> pages = new List<SvgPage>();

        // The ids of the pages' views, which the ids the document names itself skip (L-5).
        private readonly HashSet<string> viewIds = new HashSet<string>(StringComparer.Ordinal);

        // The clips, by their rule and path data, so that equal clips share one definition.
        private readonly Dictionary<string, SvgClip> clips = new Dictionary<string, SvgClip>(StringComparer.Ordinal);

        // The shared shapes of the glyphs and the patterns, by the keys of what they define, so that each is defined
        // once.
        private readonly Dictionary<object, SvgSharedShapes> sharedShapes = new Dictionary<object, SvgSharedShapes>();
        private readonly Dictionary<object, SvgPattern> patterns = new Dictionary<object, SvgPattern>();

        // The images, by their written data, so that a bitmap drawn again, or its same part, is held once (B-5).
        private readonly Dictionary<string, SvgImage> images = new Dictionary<string, SvgImage>(StringComparer.Ordinal);

        // The faces that text is drawn in, in the order they are first drawn in, and by their family, weight and style.
        private readonly List<SvgFontFace> fontFaces = new List<SvgFontFace>();
        private readonly Dictionary<string, SvgFontFace> fontFacesByName = new Dictionary<string, SvgFontFace>(StringComparer.Ordinal);

        // What gives the font data the document embeds for its faces, or null when it embeds none (T-6, T-7).
        private readonly IFontSubsetProvider fontSubsets;

        // The calls whose drawing the document leaves out, each named once, in the order first left out (D-5).
        private readonly List<string> callsLeftOut = new List<string>();

        // The filters that draw images lighter, by the intensity they draw at as written, so that the images drawn at
        // one intensity share one definition (B-6).
        private readonly Dictionary<string, SvgLighterFilter> lighterFilters = new Dictionary<string, SvgLighterFilter>(StringComparer.Ordinal);

        // Whether the faces that draw the fonts' characters have been asked for and named.
        private bool fontFacesResolved;

        // Where the next page goes: the left edge, in millimetres.
        private double nextPageLeft;

        // Create a document that embeds no fonts.
        // paints: the paints of its styles.
        public SvgDocument(SvgPaints paints)
            : this(paints, null)
        {
        }

        // Create a document.
        // paints: the paints of its styles.
        // fontSubsets: what gives the font data it embeds for the faces its text is drawn in, or null to embed none.
        public SvgDocument(SvgPaints paints, IFontSubsetProvider fontSubsets)
        {
            Paints = paints;
            this.fontSubsets = fontSubsets;
        }

        // The face of a family, weight and style that text is drawn in, made when text is first drawn in it.
        // family: the family, as the map names it.
        // effects: the effects that ask for the weight and style.
        public SvgFontFace FontFaceOf(string family, TextEffects effects)
        {
            bool bold = (effects & TextEffects.Bold) != 0, italic = (effects & TextEffects.Italic) != 0;
            string name = (bold ? "b" : "-") + (italic ? "i" : "-") + family;
            SvgFontFace face;
            if (!fontFacesByName.TryGetValue(name, out face)) {
                face = new SvgFontFace(family, bold, italic);
                fontFacesByName.Add(name, face);
                fontFaces.Add(face);
            }
            return face;
        }

        // The clip of a path filled under a rule.
        // pathData: the data of the path, in steps.
        // evenOdd: whether the path is filled under the even-odd rule.
        public SvgClip ClipOf(string pathData, bool evenOdd)
        {
            return ClipOf(new string[] { pathData }, new bool[] { evenOdd });
        }

        // The clip of the union of paths, each filled under its rule. Equal clips are one, whose definition every group
        // that clips to it shares: a clip path is read in the user space of what refers to it, so the same data serves
        // every frame.
        // pathData: the data of the paths, in steps.
        // evenOdd: whether each path is filled under the even-odd rule.
        public SvgClip ClipOf(IReadOnlyList<string> pathData, IReadOnlyList<bool> evenOdd)
        {
            StringBuilder key = new StringBuilder();
            for (int index = 0; index < pathData.Count; ++index)
                key.Append(evenOdd[index] ? 'e' : 'n').Append(pathData[index]).Append('|');
            SvgClip clip;
            if (!clips.TryGetValue(key.ToString(), out clip)) {
                clip = new SvgClip(pathData, evenOdd);
                clips.Add(key.ToString(), clip);
            }
            return clip;
        }

        // The shared shapes of a key, made when the key is first asked for: the document defines each once.
        // key: the key of what the shapes are, with the equality of its kind.
        // make: makes the shapes.
        public SvgSharedShapes SharedShapesOf(object key, Func<SvgSharedShapes> make)
        {
            SvgSharedShapes shapes;
            if (!sharedShapes.TryGetValue(key, out shapes)) {
                shapes = make();
                sharedShapes.Add(key, shapes);
            }
            return shapes;
        }

        // The pattern of a key, made when the key is first asked for: the document defines each once.
        // key: the key of what the pattern is, with the equality of its kind.
        // make: makes the pattern.
        public SvgPattern PatternOf(object key, Func<SvgPattern> make)
        {
            SvgPattern pattern;
            if (!patterns.TryGetValue(key, out pattern)) {
                pattern = make();
                patterns.Add(key, pattern);
            }
            return pattern;
        }

        // The calls whose drawing the document leaves out, each named once, in the order first left out: the strokes of
        // pens of no width (D-5).
        public IReadOnlyList<string> CallsLeftOut
        {
            get { return callsLeftOut; }
        }

        // Record that the document leaves out what a call draws.
        // callName: the name of the call.
        public void LeaveOut(string callName)
        {
            if (!callsLeftOut.Contains(callName))
                callsLeftOut.Add(callName);
        }

        // The filter that draws an image at an intensity below 1, made when the intensity is first drawn at: each color
        // channel's linear transfer, whose slope is the intensity and whose intercept is 1 less it, each written with the
        // fewest decimals that give the single-precision value back (B-6, COL-4).
        // intensity: the intensity.
        public SvgLighterFilter LighterFilterOf(float intensity)
        {
            string slope = SvgNumbers.FormatShortest(intensity);
            SvgLighterFilter filter;
            if (!lighterFilters.TryGetValue(slope, out filter)) {
                float intercept = 1 - intensity;
                filter = new SvgLighterFilter(slope, SvgNumbers.FormatShortest(intercept));
                lighterFilters.Add(slope, filter);
            }
            return filter;
        }

        // The image of a bitmap's written data, made when the data is first seen: embedded as a data URI, or stored
        // through the options as a linked file, once whatever the number of bitmaps that write the same data (B-4, B-5).
        // data: the written data.
        // format: its format, PNG or JPEG.
        // width, height: the bitmap's size in pixels.
        // options: how bitmaps reach the document.
        public SvgImage ImageOf(byte[] data, GraphicsBitmapFormat format, int width, int height, SvgBitmapOptions options)
        {
            string base64 = Convert.ToBase64String(data);
            SvgImage image;
            if (!images.TryGetValue(base64, out image)) {
                string href = options.Handling == SvgBitmapHandling.Linked
                    ? options.StoreLinkedBitmap(data, format)
                    : "data:" + (format == GraphicsBitmapFormat.JPEG ? "image/jpeg" : "image/png") + ";base64," + base64;
                image = new SvgImage(width, height, href);
                images.Add(base64, image);
            }
            return image;
        }

        // Add a page, to the right of the pages before it; the first lies at the document's own view box. Its view is
        // named after it: its name as an XML name, followed by the first free of _2, _3 and so on when an earlier view
        // has that name, or the color profile has (L-6, L-5).
        // width, height: the size of the paper in millimetres.
        // stepsToPage: the transform from the steps of the parts to the page's millimetres.
        // clip: the clip, in steps.
        // clipBounds: the bounds of the clip.
        // parts: the parts the page shows, from the bottom up.
        // name: what the page is called, or null for no name, which names its view "page".
        public void AddPage(double width, double height, SvgTransform stepsToPage, SvgClip clip, SvgBounds clipBounds, List<SvgPart> parts, string name)
        {
            string baseId = XmlNameOf(string.IsNullOrEmpty(name) ? "page" : name);
            string viewId = baseId;
            for (int number = 2; IsIdTaken(viewId); ++number)
                viewId = baseId + "_" + SvgNumbers.FormatInteger(number);
            viewIds.Add(viewId);

            pages.Add(new SvgPage(name, viewId, width, height, nextPageLeft, stepsToPage, clip, clipBounds, parts));
            nextPageLeft = SvgNumbers.RoundHalfUp((nextPageLeft + width + GapBetweenPages) * SvgNumbers.StepsPerMillimetre) / SvgNumbers.StepsPerMillimetre;
        }

        // Whether an id is taken already: by a page's view, or, under the CMYK color model, by the color profile (L-5).
        // id: the id.
        private bool IsIdTaken(string id)
        {
            return viewIds.Contains(id) || (Paints.DeclaresCmykColors && id == SvgPaints.CmykProfileName);
        }

        // A name as an XML name, which an id must be: each run of characters that a name cannot hold becomes an
        // underscore, and one goes before a name that does not begin with a letter or an underscore, so that "Course
        // 5-2" becomes Course_5-2 and "1" _1. The characters are those of XML 1.0's names, without the colon.
        // name: the name, not empty.
        public static string XmlNameOf(string name)
        {
            StringBuilder xmlName = new StringBuilder(name.Length + 1);
            bool replacing = false;
            for (int index = 0; index < name.Length; ++index) {
                int length = 1;
                int codePoint = name[index];
                if (char.IsHighSurrogate(name[index]) && index + 1 < name.Length && char.IsLowSurrogate(name[index + 1])) {
                    codePoint = char.ConvertToUtf32(name[index], name[index + 1]);
                    length = 2;
                }
                if (IsNameCharacter(codePoint)) {
                    if (xmlName.Length == 0 && !IsNameStartCharacter(codePoint))
                        xmlName.Append('_');
                    xmlName.Append(name, index, length);
                    replacing = false;
                }
                else if (!replacing) {
                    xmlName.Append('_');
                    replacing = true;
                }
                index += length - 1;
            }
            return xmlName.ToString();
        }

        // Whether a character may begin an XML name without a colon: NameStartChar of XML 1.0, fifth edition.
        // codePoint: the character's code point.
        private static bool IsNameStartCharacter(int codePoint)
        {
            return (codePoint >= 'A' && codePoint <= 'Z') || codePoint == '_' || (codePoint >= 'a' && codePoint <= 'z') ||
                   (codePoint >= 0xC0 && codePoint <= 0xD6) || (codePoint >= 0xD8 && codePoint <= 0xF6) || (codePoint >= 0xF8 && codePoint <= 0x2FF) ||
                   (codePoint >= 0x370 && codePoint <= 0x37D) || (codePoint >= 0x37F && codePoint <= 0x1FFF) || (codePoint >= 0x200C && codePoint <= 0x200D) ||
                   (codePoint >= 0x2070 && codePoint <= 0x218F) || (codePoint >= 0x2C00 && codePoint <= 0x2FEF) || (codePoint >= 0x3001 && codePoint <= 0xD7FF) ||
                   (codePoint >= 0xF900 && codePoint <= 0xFDCF) || (codePoint >= 0xFDF0 && codePoint <= 0xFFFD) || (codePoint >= 0x10000 && codePoint <= 0xEFFFF);
        }

        // Whether a character may be part of an XML name without a colon: NameChar of XML 1.0, fifth edition.
        // codePoint: the character's code point.
        private static bool IsNameCharacter(int codePoint)
        {
            return IsNameStartCharacter(codePoint) || codePoint == '-' || codePoint == '.' || (codePoint >= '0' && codePoint <= '9') || codePoint == 0xB7 ||
                   (codePoint >= 0x300 && codePoint <= 0x36F) || (codePoint >= 0x203F && codePoint <= 0x2040);
        }

        // Write the document's text: the style block, the metadata, the definitions of clips, patterns, shared shapes,
        // parts and images, and then the pages. Each part's groups are tidied, and then the groups carry the styles their
        // elements share (S-8, S-4). Ids are named in the order they are first used (F-2); the images, whose data dwarfs
        // the rest, come last among the definitions.
        public string Write()
        {
            foreach (SvgPart part in Parts)
                part.Content.TidyChildren();
            foreach (SvgPart part in Parts)
                part.Content.ShareStyles();
            ResolveFontFaces();

            SvgWriter writer = new SvgWriter();
            foreach (string viewId in viewIds)
                writer.ReserveId(viewId);
            if (Paints.DeclaresCmykColors)
                writer.ReserveId(SvgPaints.CmykProfileName);
            foreach (SvgPart part in Parts) {
                writer.Text.Append("<g id=\"").Append(writer.IdOf(part)).Append("\">\n");
                part.Content.WriteChildren(writer);
                writer.Text.Append("</g>\n");
            }
            string partsText = writer.TakeText();

            foreach (SvgPage page in pages)
                WritePage(writer, page);
            string pagesText = writer.TakeText();

            // A tile may paint with further patterns, or use shared shapes, which join their lists as they are first
            // referred to; and the definition of a configuration joins the list of patterns.
            for (int index = 0; index < writer.PatternsReferredTo.Count; ++index)
                WritePattern(writer, writer.PatternsReferredTo[index]);
            string patternsText = writer.TakeText();

            for (int index = 0; index < writer.SharedShapesReferredTo.Count; ++index)
                writer.SharedShapesReferredTo[index].WriteDefinition(writer);
            string sharedShapesText = writer.TakeText();

            foreach (SvgImage image in writer.ImagesReferredTo) {
                writer.Text.Append("<image id=\"").Append(writer.IdOfImage(image)).Append("\" width=\"").Append(SvgNumbers.FormatInteger(image.Width))
                           .Append("\" height=\"").Append(SvgNumbers.FormatInteger(image.Height)).Append("\" xlink:href=\"")
                           .Append(EscapeAttribute(image.Href)).Append("\"/>\n");
            }
            string imagesText = writer.TakeText();

            foreach (SvgClip clip in writer.ClipsReferredTo) {
                writer.Text.Append("<clipPath id=\"").Append(writer.IdOfClip(clip)).Append("\">\n");
                for (int index = 0; index < clip.PathData.Count; ++index) {
                    writer.Text.Append("<path");
                    if (clip.EvenOdd[index])
                        writer.AppendStyle("clip-rule:evenodd");
                    writer.Text.Append(" d=\"").Append(clip.PathData[index]).Append("\"/>\n");
                }
                writer.Text.Append("</clipPath>\n");
            }
            string clipsText = writer.TakeText();

            // A filter works in linear RGB unless told otherwise; the Skia target lightens a bitmap in sRGB (B-6).
            foreach (SvgLighterFilter filter in writer.FiltersReferredTo) {
                writer.Text.Append("<filter id=\"").Append(writer.IdOfFilter(filter)).Append('"');
                writer.AppendStyle("color-interpolation-filters:sRGB");
                writer.Text.Append(">\n<feComponentTransfer>\n");
                foreach (string channel in new string[] { "R", "G", "B" }) {
                    writer.Text.Append("<feFunc").Append(channel).Append(" type=\"linear\" slope=\"").Append(filter.Slope)
                               .Append("\" intercept=\"").Append(filter.Intercept).Append("\"/>\n");
                }
                writer.Text.Append("</feComponentTransfer>\n</filter>\n");
            }
            string filtersText = writer.TakeText();

            StringBuilder text = new StringBuilder();
            WriteRootStartTag(text);
            WriteStyleBlock(text, WriteFontFaces());
            WriteMetadata(text);
            WriteInkscapePages(text);
            if (Paints.RefersToCmykProfile || clipsText.Length > 0 || filtersText.Length > 0 || patternsText.Length > 0 || sharedShapesText.Length > 0 ||
                partsText.Length > 0 || imagesText.Length > 0) {
                text.Append("<defs>\n");
                if (Paints.RefersToCmykProfile) {
                    text.Append("<color-profile id=\"").Append(SvgPaints.CmykProfileName).Append("\" name=\"").Append(SvgPaints.CmykProfileName)
                        .Append("\" xlink:href=\"").Append(SvgPaints.CmykProfileHref).Append("\"/>\n");
                }
                text.Append(clipsText).Append(filtersText).Append(patternsText).Append(sharedShapesText).Append(partsText).Append(imagesText).Append("</defs>\n");
            }
            text.Append(pagesText).Append("</svg>\n");
            return text.ToString();
        }

        // Write the root's start tag, sized to the first page (F-4), and, when the document draws text, naming the
        // language of its text as undetermined (T-11). A browser shapes text that names no language in the language of
        // the reader's locale, with the forms a font holds for that language, its locl feature: Caladea draws a
        // Romanian ş with a comma below. The application shapes every text with no language, as the HarfBuzz that
        // HarfBuzzSharp ships is built without the C library's locale, so a font draws the document's text in its
        // default forms wherever it is read, as in the application.
        // text: the text to append to.
        private void WriteRootStartTag(StringBuilder text)
        {
            text.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" xmlns:npp=\"")
                .Append(MetadataNamespace).Append('"');
            if (pages.Count > 0) {
                text.Append(" xmlns:inkscape=\"").Append(InkscapeNamespace).Append("\" xmlns:sodipodi=\"").Append(SodipodiNamespace).Append('"');
                string width = SvgNumbers.FormatShortest((float)pages[0].Width);
                string height = SvgNumbers.FormatShortest((float)pages[0].Height);
                text.Append(" width=\"").Append(width).Append("mm\" height=\"").Append(height)
                    .Append("mm\" viewBox=\"0 0 ").Append(width).Append(' ').Append(height).Append('"');
            }
            if (fontFaces.Count > 0)
                text.Append(" xml:lang=\"und\"");
            text.Append(">\n");
        }

        // Ask for the faces that draw the characters of each font, and name the family of each fallback face: the family
        // the face names itself with, and a number after it when a face of that family, weight and style is embedded
        // already. Every face is then embedded under a family of its own, and a text names the family of each run that a
        // fallback face draws, so that a viewer draws each character in the face the application drew it in, and never
        // in a font of its own (T-8). A face that may not be embedded keeps its own family, which an installed font may
        // answer to (T-9). The faces are resolved once, before the text that names them is written.
        private void ResolveFontFaces()
        {
            if (fontSubsets == null || fontFacesResolved)
                return;
            fontFacesResolved = true;
            HashSet<string> taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (SvgFontFace face in fontFaces)
                taken.Add(FamilyKey(face.Family, face.Bold, face.Italic));
            foreach (SvgFontFace face in fontFaces) {
                face.SetSubsets(fontSubsets.GetSubsets(face.Family, face.Effects, face.Characters), subset => {
                    if (subset.FontData == null)
                        return subset.FaceName;
                    string family = subset.FaceName;
                    for (int number = 2; !taken.Add(FamilyKey(family, face.Bold, face.Italic)); ++number)
                        family = subset.FaceName + " " + number.ToString(CultureInfo.InvariantCulture);
                    return family;
                });
            }
        }

        // The key of a family with a weight and style, which no two embedded faces share.
        // family: the family.
        // bold, italic: whether the face is bold, and whether it is italic.
        private static string FamilyKey(string family, bool bold, bool italic)
        {
            return (bold ? "b" : "-") + (italic ? "i" : "-") + family;
        }

        // Write the @font-face rules of the faces text is drawn in, in the order they were first drawn in, each font with
        // a rule for each face that draws its characters and may be embedded (T-6 to T-9); and, when there is text, the rule that
        // every text element follows: no kerning or ligatures of the browser's own, since the kerning is written with the
        // text and the application draws no ligatures; emoji in the faces embedded, as the application draws them, where
        // a browser would take a color emoji font of its own (T-8); and spaces kept as they are (T-3). Return the rules.
        private string WriteFontFaces()
        {
            StringBuilder rules = new StringBuilder();
            foreach (SvgFontFace face in fontFaces)
                face.AppendFontFaceRules(rules);
            if (fontFaces.Count > 0)
                rules.Append("text{font-kerning:none;font-variant-ligatures:none;font-variant-emoji:text;white-space:pre}\n");
            return rules.ToString();
        }

        // Write the style block, when there is text: the rules of the fonts and the rule of the text. The block holds
        // nothing else, since Scribus applies no rule of a style sheet: every other style is a style attribute (S-4).
        // text: the text to append to.
        // fontRules: the rules of the fonts and text, or nothing when there is no text.
        private static void WriteStyleBlock(StringBuilder text, string fontRules)
        {
            if (fontRules.Length == 0)
                return;
            text.Append("<style>\n").Append(fontRules).Append("</style>\n");
        }

        // Write the metadata: the version of its format and the record of each map, with the views of the pages that
        // show it, where it lies in the real world, the content of the map (MapContentWriter) or the tables of the palette
        // colors and the symbol definitions that the document draws, and the course it draws with its course objects
        // (F-3, G-1, G-2, M-7, CD-1 to CD-3).
        // text: the text to append to.
        private void WriteMetadata(StringBuilder text)
        {
            text.Append("<metadata>\n<npp:document version=\"").Append(FormatVersion).Append("\">\n");
            Func<object, int> recordNumberOfMapKey = key => {
                SvgMapRecord record = Maps.FirstOrDefault(candidate => candidate.Key != null && candidate.Key == key);
                return record == null ? 0 : record.Number;
            };
            foreach (SvgMapRecord map in Maps) {
                text.Append("<npp:map n=\"").Append(SvgNumbers.FormatInteger(map.Number)).Append("\" label=\"")
                    .Append(EscapeAttribute(map.Label)).Append('"');
                string views = string.Join(" ", pages.Where(page => page.Parts.Any(part => part.Maps.Contains(map))).Select(page => page.ViewId));
                if (views.Length > 0)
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
                    foreach (SvgColorRecord color in map.Colors)
                        WriteColorRecord(text, color);
                    foreach (SvgSymbolRecord symbol in map.Symbols)
                        WriteSymbolRecord(text, symbol);
                }
                if (map.Course != null)
                    WriteCourseRecord(text, map.Course);
                if (map.ObjectDescriptions != null)
                    WriteObjectRecords(text, map);
                text.Append("</npp:map>\n");
            }
            text.Append("</npp:document>\n</metadata>\n");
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
                text.Append(" proj4=\"").Append(EscapeAttribute(georeference.Proj4String.Trim())).Append('"');
            if (georeference.OcadGridAndZone != 0)
                text.Append(" ocad-grid-zone=\"").Append(SvgNumbers.FormatInteger(georeference.OcadGridAndZone)).Append('"');
            text.Append("/>\n");
        }

        // Write the record of a color: its position, name and CMYK values, which carry the fewest digits that give the
        // map's own values back, and whether it overprints, when it does (M-7, COL-4).
        // text: the text to append to.
        // color: the record of the color.
        private static void WriteColorRecord(StringBuilder text, SvgColorRecord color)
        {
            text.Append("<npp:color position=\"").Append(SvgNumbers.FormatInteger(color.Position)).Append('"');
            if (!string.IsNullOrEmpty(color.Name))
                text.Append(" name=\"").Append(EscapeAttribute(color.Name)).Append('"');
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
                text.Append(" id=\"").Append(EscapeAttribute(course.Id)).Append('"');
            if (!string.IsNullOrEmpty(course.Name))
                text.Append(" name=\"").Append(EscapeAttribute(course.Name)).Append('"');
            if (course.Part > 0)
                text.Append(" part=\"").Append(SvgNumbers.FormatInteger(course.Part)).Append('"');
            if (!string.IsNullOrEmpty(course.Variation))
                text.Append(" variation=\"").Append(EscapeAttribute(course.Variation)).Append('"');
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
                    text.Append(" id=\"").Append(EscapeAttribute(control.Id)).Append('"');
                if (!string.IsNullOrEmpty(control.Code))
                    text.Append(" code=\"").Append(EscapeAttribute(control.Code)).Append('"');
                if (!string.IsNullOrEmpty(control.Kind))
                    text.Append(" kind=\"").Append(EscapeAttribute(control.Kind)).Append('"');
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
        private static void WriteObjectRecords(StringBuilder text, SvgMapRecord map)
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
                text.Append("<npp:object key=\"").Append(EscapeAttribute(objectKey)).Append('"');
                if (!string.IsNullOrEmpty(description.Kind))
                    text.Append(" kind=\"").Append(EscapeAttribute(description.Kind)).Append('"');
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
        private static void WriteSymbolRecord(StringBuilder text, SvgSymbolRecord symbol)
        {
            text.Append("<npp:symdef n=\"").Append(SvgNumbers.FormatInteger(symbol.Number)).Append('"');
            if (!string.IsNullOrEmpty(symbol.Id))
                text.Append(" id=\"").Append(EscapeAttribute(symbol.Id)).Append('"');
            if (!string.IsNullOrEmpty(symbol.Name))
                text.Append(" name=\"").Append(EscapeAttribute(symbol.Name)).Append('"');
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

        // Write the pages as Inkscape's own pages, in the element Inkscape reads them from, each at its paper on the
        // canvas and labeled with its name, so that the first lies at the document's own view box (L-6).
        // text: the text to append to.
        private void WriteInkscapePages(StringBuilder text)
        {
            if (pages.Count == 0)
                return;
            text.Append("<sodipodi:namedview>\n");
            foreach (SvgPage page in pages) {
                text.Append("<inkscape:page x=\"").Append(SvgNumbers.FormatShortest((float)page.Left)).Append("\" y=\"0\" width=\"")
                    .Append(SvgNumbers.FormatShortest((float)page.Width)).Append("\" height=\"").Append(SvgNumbers.FormatShortest((float)page.Height)).Append('"');
                if (!string.IsNullOrEmpty(page.Name))
                    text.Append(" inkscape:label=\"").Append(EscapeAttribute(page.Name)).Append('"');
                text.Append("/>\n");
            }
            text.Append("</sodipodi:namedview>\n");
        }

        // Write a page: the view of its paper on the canvas, named after it, and a group that clips the parts to the area
        // the page shows and transforms them onto its paper (L-3, L-6).
        // writer: the writer of the document.
        // page: the page.
        private static void WritePage(SvgWriter writer, SvgPage page)
        {
            writer.Text.Append("<view id=\"").Append(page.ViewId).Append("\" viewBox=\"").Append(SvgNumbers.FormatShortest((float)page.Left))
                       .Append(" 0 ").Append(SvgNumbers.FormatShortest((float)page.Width)).Append(' ').Append(SvgNumbers.FormatShortest((float)page.Height))
                       .Append("\"/>\n");

            SvgTransform stepsToCanvas = new SvgTransform(1, 0, 0, 1, page.Left, 0).After(page.StepsToPage);
            SvgBounds reached = new SvgBounds();
            reached.Include(page.ClipBounds);
            foreach (SvgPart part in page.Parts)
                reached.Include(part.Content.GetBoundsOfChildren());

            writer.Text.Append("<g transform=\"").Append(stepsToCanvas.Format(reached.ReachFromOrigin, stepsToCanvas.LengthScale))
                       .Append("\" clip-path=\"url(#").Append(writer.IdOfClip(page.Clip)).Append(")\">\n");
            foreach (SvgPart part in page.Parts)
                new SvgPartReference(part).Write(writer);
            writer.Text.Append("</g>\n");
        }

        // Write a pattern: a configuration as a reference to its definition with its transform, which repeats the tile of
        // the definition (patternTransform); and any other pattern as its tile, in the user space of what it paints,
        // turned by its angle, with a view box that keeps the tile's own coordinates (D-7).
        // writer: the writer of the document.
        // pattern: the pattern.
        private static void WritePattern(SvgWriter writer, SvgPattern pattern)
        {
            if (pattern.Definition != null) {
                writer.Text.Append("<pattern id=\"").Append(writer.IdOfPattern(pattern)).Append("\" xlink:href=\"#")
                           .Append(writer.IdOfPattern(pattern.Definition)).Append('"');
                string transform = pattern.Transform.Format(pattern.Reach, 1);
                if (transform.Length > 0)
                    writer.Text.Append(" patternTransform=\"").Append(transform).Append('"');
                writer.Text.Append("/>\n");
                return;
            }

            pattern.Content.TidyChildren();
            pattern.Content.ShareStyles();
            string left = SvgNumbers.FormatShortest(pattern.Left), top = SvgNumbers.FormatShortest(pattern.Top);
            string width = SvgNumbers.FormatShortest(pattern.Width), height = SvgNumbers.FormatShortest(pattern.Height);
            writer.Text.Append("<pattern id=\"").Append(writer.IdOfPattern(pattern)).Append("\" patternUnits=\"userSpaceOnUse\" x=\"")
                       .Append(left).Append("\" y=\"").Append(top).Append("\" width=\"").Append(width).Append("\" height=\"").Append(height)
                       .Append("\" viewBox=\"").Append(left).Append(' ').Append(top).Append(' ').Append(width).Append(' ').Append(height).Append('"');
            if (pattern.Angle != 0)
                writer.Text.Append(" patternTransform=\"rotate(").Append(SvgNumbers.FormatShortest(pattern.Angle)).Append(")\"");
            writer.Text.Append(">\n");
            pattern.Content.WriteChildren(writer);
            writer.Text.Append("</pattern>\n");
        }

        // Escape text for an attribute's value.
        // value: the text.
        public static string EscapeAttribute(string value)
        {
            return value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
        }

        // Escape text for an element's content, such as the style element's.
        // value: the text.
        public static string EscapeText(string value)
        {
            return value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
        }
    }

    // Writes a document's text, and names its ids in the order they are first used (F-2, L-5).
    public sealed class SvgWriter
    {
        // The text being written.
        public StringBuilder Text = new StringBuilder();

        // The names of the ids, and what each was named for.
        private readonly SvgNames ids = new SvgNames();
        private readonly Dictionary<object, string> idOfDefinition = new Dictionary<object, string>(new IdentityComparer<object>());

        // The clips, the patterns, the shared shapes, the images and the filters referred to, each in the order they were
        // first referred to, which the definitions then hold.
        public readonly List<SvgClip> ClipsReferredTo = new List<SvgClip>();
        public readonly List<SvgPattern> PatternsReferredTo = new List<SvgPattern>();
        public readonly List<SvgSharedShapes> SharedShapesReferredTo = new List<SvgSharedShapes>();
        public readonly List<SvgImage> ImagesReferredTo = new List<SvgImage>();
        public readonly List<SvgLighterFilter> FiltersReferredTo = new List<SvgLighterFilter>();

        // Return the text written so far, and start anew.
        public string TakeText()
        {
            string text = Text.ToString();
            Text = new StringBuilder();
            return text;
        }

        // Append a style attribute, its declarations escaped for XML (S-4).
        // declarations: the declarations.
        public void AppendStyle(string declarations)
        {
            Text.Append(" style=\"").Append(SvgDocument.EscapeAttribute(declarations)).Append('"');
        }

        // Keep an id from being named for a definition: an element names it otherwise, as a page's view does.
        // id: the id.
        public void ReserveId(string id)
        {
            ids.Reserve(id);
        }

        // The id of a definition, named when it is first used.
        // definition: what the id identifies.
        public string IdOf(object definition)
        {
            string id;
            if (!idOfDefinition.TryGetValue(definition, out id)) {
                id = ids.Next();
                idOfDefinition.Add(definition, id);
            }
            return id;
        }

        // The id of a clip, which the definitions then hold.
        // clip: the clip.
        public string IdOfClip(SvgClip clip)
        {
            if (!idOfDefinition.ContainsKey(clip))
                ClipsReferredTo.Add(clip);
            return IdOf(clip);
        }

        // The id of a pattern, which the definitions then hold.
        // pattern: the pattern.
        public string IdOfPattern(SvgPattern pattern)
        {
            if (!idOfDefinition.ContainsKey(pattern))
                PatternsReferredTo.Add(pattern);
            return IdOf(pattern);
        }

        // The id of shared shapes, which the definitions then hold.
        // shapes: the shared shapes.
        public string IdOfSharedShapes(SvgSharedShapes shapes)
        {
            if (!idOfDefinition.ContainsKey(shapes))
                SharedShapesReferredTo.Add(shapes);
            return IdOf(shapes);
        }

        // The id of an image, which the definitions then hold.
        // image: the image.
        public string IdOfImage(SvgImage image)
        {
            if (!idOfDefinition.ContainsKey(image))
                ImagesReferredTo.Add(image);
            return IdOf(image);
        }

        // The id of a filter that lightens images, which the definitions then hold.
        // filter: the filter.
        public string IdOfFilter(SvgLighterFilter filter)
        {
            if (!idOfDefinition.ContainsKey(filter))
                FiltersReferredTo.Add(filter);
            return IdOf(filter);
        }
    }
}
