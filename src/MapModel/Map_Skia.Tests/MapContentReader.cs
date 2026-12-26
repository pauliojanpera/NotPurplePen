using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace Map_Skia.Tests
{
    using PurplePen.Graphics2D;
    using PurplePen.MapModel;

    // Reads the records of the content of a map, as MapContentWriter writes them, back into a map: the reader with which
    // the tests check that a vector file carries the content of a map (ticket 035). It reads the record of the map
    // (npp:map) with its attributes and its records, in their order, and gives each part of the map the values of its
    // record: the georeferencing, the colorants, the palette colors, the symbol definitions, the symbols with their
    // symbol keys, and the templates. The application does not open the vector files: this reader is in the tests only.
    public static class MapContentReader
    {
        // The names of the elements of the records, with the prefix of their namespace.
        private const string MapElement = MapContentWriter.Prefix + "map";
        private const string RealWorldCoordsElement = MapContentWriter.Prefix + "real-world-coords";
        private const string GpsReferenceInfoElement = MapContentWriter.Prefix + "gps-reference-info";
        private const string GpsReferencePointElement = MapContentWriter.Prefix + "gps-reference-point";
        private const string ColorantElement = MapContentWriter.Prefix + "colorant";
        private const string ColorElement = MapContentWriter.Prefix + "color";
        private const string InkElement = MapContentWriter.Prefix + "ink";
        private const string InkComponentElement = MapContentWriter.Prefix + "ink-component";
        private const string DepthReductionMethodElement = MapContentWriter.Prefix + "depth-reduction-method";
        private const string SymdefElement = MapContentWriter.Prefix + "symdef";
        private const string SymbolElement = MapContentWriter.Prefix + "symbol";
        private const string TemplateElement = MapContentWriter.Prefix + "template";
        private const string GlyphElement = MapContentWriter.Prefix + "glyph";
        private const string GlyphPartElement = MapContentWriter.Prefix + "glyph-part";
        private const string HoleElement = MapContentWriter.Prefix + "hole";
        private const string DashInfoElement = MapContentWriter.Prefix + "dash-info";
        private const string DoubleLineInfoElement = MapContentWriter.Prefix + "double-line-info";
        private const string ShortenInfoElement = MapContentWriter.Prefix + "shorten-info";
        private const string GlyphInfoElement = MapContentWriter.Prefix + "glyph-info";
        private const string ComponentElement = MapContentWriter.Prefix + "component";
        private const string BorderSymdefElement = MapContentWriter.Prefix + "border-symdef";
        private const string HatchInfoElement = MapContentWriter.Prefix + "hatch-info";
        private const string PatternInfoElement = MapContentWriter.Prefix + "pattern-info";
        private const string CenterPointSymdefElement = MapContentWriter.Prefix + "center-point-symdef";
        private const string FramingElement = MapContentWriter.Prefix + "framing";
        private const string UnderliningElement = MapContentWriter.Prefix + "underlining";
        private const string TextLineElement = MapContentWriter.Prefix + "text-line";
        private const string EmbeddedDataElement = MapContentWriter.Prefix + "embedded-data";

        // The letters with which the kinds of the points of a path are written, in the order of PointKind.
        private const string PointKindLetters = "NBCDI";

        // Read the content of a map from the record of the map.
        // mapRecord: the record of the map as an XML element, which declares the namespace of its prefix.
        // textMetrics: the metrics with which the map measures its texts.
        // fileLoader: the loader with which the map loads its templates and its bitmaps.
        // pathGeometry: the geometric conversions of the map, or null.
        public static Map Read(string mapRecord, ITextMetrics textMetrics, IFileLoader fileLoader, IPathGeometry pathGeometry)
        {
            RecordedDepthReductionMethods methods;
            return Read(mapRecord, textMetrics, fileLoader, pathGeometry, out methods);
        }

        // Read the content of a map from the record of the map, and the depth reduction methods that the records of the inks
        // and of the process colorants keep.
        // mapRecord, textMetrics, fileLoader, pathGeometry: as Read takes them.
        // methods: gets the methods.
        public static Map Read(string mapRecord, ITextMetrics textMetrics, IFileLoader fileLoader, IPathGeometry pathGeometry, out RecordedDepthReductionMethods methods)
        {
            Map map = new Map(textMetrics, fileLoader, pathGeometry);
            using (XmlInput input = new XmlInput(new StringReader(mapRecord), "map content"))
            using (map.Write()) {
                input.CheckElement(MapElement);
                Reading reading = new Reading(input, map, fileLoader);
                reading.ReadMap();
                methods = reading.Methods;
            }
            return map;
        }

        // The depth reduction methods that the records of a map keep.
        public sealed class RecordedDepthReductionMethods : IDepthReductionMethodSource
        {
            public readonly Dictionary<PaletteColorUse, DepthReductionMethod> OfUses = new Dictionary<PaletteColorUse, DepthReductionMethod>();
            public readonly Dictionary<Colorant, DepthReductionMethod> OfProcessColorants = new Dictionary<Colorant, DepthReductionMethod>();

            public DepthReductionMethod GetMethodOfUse(PaletteColorUse use)
            {
                return OfUses.GetValueOrDefault(use);
            }

            public DepthReductionMethod GetMethodOfProcessColorant(Colorant colorant)
            {
                return OfProcessColorants.GetValueOrDefault(colorant);
            }
        }

        // The state of the reading of one record of a map: the parts read so far, by the numbers and the positions with
        // which the records refer to them.
        private sealed class Reading
        {
            private readonly XmlInput input;
            private readonly Map map;
            private readonly IFileLoader fileLoader;
            private readonly List<Colorant> colorants = new List<Colorant>();
            private readonly List<SymColor> colors = new List<SymColor>();
            private readonly Dictionary<int, SymDef> symdefsByNumber = new Dictionary<int, SymDef>();
            private readonly List<TemplateInfo> templates = new List<TemplateInfo>();

            // The depth reduction methods that the records keep.
            public readonly RecordedDepthReductionMethods Methods = new RecordedDepthReductionMethods();

            // Make the state of the reading of a record of a map.
            // input: the input, on the start of the record of the map.
            // map: the map that gets the content, which the reading writes.
            // fileLoader: the loader of the bitmaps of the map.
            public Reading(XmlInput input, Map map, IFileLoader fileLoader)
            {
                this.input = input;
                this.map = map;
                this.fileLoader = fileLoader;
            }

            // Read the record of the map: its attributes and its records.
            public void ReadMap()
            {
                map.MapScale = Float("map-scale", map.MapScale);
                map.PrintScale = Float("print-scale", map.PrintScale);
                string printArea = Text("print-area");
                if (printArea != null) {
                    float[] values = Floats(printArea, ' ');
                    map.PrintArea = new RectangleF(values[0], values[1], values[2], values[3]);
                }
                map.UseEuclideanMetric = Flag("use-euclidean-metric", false);
                map.HideTemplates = Flag("templates-hidden", false);
                map.HideLayout = Flag("layout-hidden", false);
                string fileInformation = Text("file-information");
                if (fileInformation != null)
                    map.FileInformation = fileInformation;
                long counter = long.Parse(Text("symbol-key-counter") ?? "0", CultureInfo.InvariantCulture);

                foreach (string name in Children(RealWorldCoordsElement, GpsReferenceInfoElement, ColorantElement, ColorElement, SymdefElement,
                                                 SymbolElement, TemplateElement)) {
                    switch (name) {
                        case RealWorldCoordsElement: ReadRealWorldCoords(); break;
                        case GpsReferenceInfoElement: ReadGpsReferenceInfo(); break;
                        case ColorantElement: ReadColorant(); break;
                        case ColorElement: ReadColor(); break;
                        case SymdefElement: ReadSymdefOfMap(); break;
                        case SymbolElement: ReadSymbol(); break;
                        case TemplateElement: ReadTemplate(); break;
                    }
                }

                if (templates.Count > 0)
                    map.Templates = templates;
                map.SymbolKeyCounter = counter;
            }

            // Read the record of the real-world coordinates of the map. The three fields that name the coordinate system
            // are given as the record has them, as their setters would make one from another.
            private void ReadRealWorldCoords()
            {
                RealWorldCoords coords = new RealWorldCoords();
                coords.RealWorldOn = Flag("real-world-on", false);
                coords.RealWorldOffsetX = Double("real-world-offset-x", 0);
                coords.RealWorldOffsetY = Double("real-world-offset-y", 0);
                coords.RealWorldLocalOffsetX = Double("real-world-local-offset-x", 0);
                coords.RealWorldLocalOffsetY = Double("real-world-local-offset-y", 0);
                coords.RealWorldAngle = Double("real-world-angle", 0);
                coords.RealWorldGridDistance = Double("real-world-grid-distance", 0);
                coords.PaperGridDistance = Double("paper-grid-distance", 0);
                coords.GridScaleFactor = Double("grid-scale-factor", 1);
                SetField(coords, "realWorldGridAndZone", Int("real-world-grid-and-zone", 0));
                SetField(coords, "epsg", Int("epsg", 0));
                SetField(coords, "proj4", Text("proj4"));
                SkipRecord();
                map.RealWorldCoords = coords;
            }

            // Read the record of the GPS reference of the map, with its reference points.
            private void ReadGpsReferenceInfo()
            {
                bool gpsReferenceOn = Flag("gps-reference-on", false);
                float angle = Float("angle", 0);
                List<GpsReferencePoint> points = new List<GpsReferencePoint>();
                foreach (string name in Children(GpsReferencePointElement)) {
                    points.Add(new GpsReferencePoint(Text("name"), Point("map-coord"), Double("longitude", 0), Double("latitude", 0),
                                                     Flag("active", false)));
                    SkipRecord();
                }
                map.GpsReferenceInfo = new GpsReferenceInfo(gpsReferenceOn, angle, points);
            }

            // Read the record of a colorant. A colorant of laser printing or of the display, or a base color of the IOF, is the
            // colorant of its name, as these are the same for all the maps, and a spot colorant is added to the map.
            private void ReadColorant()
            {
                int position = Int("position", colorants.Count);
                if (position != colorants.Count)
                    throw new InvalidDataException("The colorants are not in the order of their positions.");
                ColoringTechnique coloringTechnique = Enumeration("coloring-technique", ColoringTechnique.PlatePrinting);
                if (coloringTechnique != ColoringTechnique.PlatePrinting) {
                    string name = Text("name");
                    Colorant colorantOfAllMaps = Colorant.ProcessColorants.Concat(Colorant.DisplayColorants).Concat(Colorant.IofBaseColors)
                        .Single(colorant => colorant.ColoringTechnique == coloringTechnique && colorant.Name == name);
                    colorants.Add(colorantOfAllMaps);
                    foreach (string child in Children(DepthReductionMethodElement))
                        Methods.OfProcessColorants.Add(colorantOfAllMaps, ReadDepthReductionMethod());
                    return;
                }
                else {
                    ColorantScreen? screen = null;
                    if (Text("screen-frequency") != null)
                        screen = new ColorantScreen(Float("screen-frequency", 0), Float("screen-angle", 0));
                    Colorant colorant = new Colorant(Text("name"), Cmyk("appearance"), screen);
                    map.AddSpotColorant(colorant);
                    colorants.Add(colorant);
                }
                SkipRecord();
            }

            // Read the record of a palette color, with the records of its inks, and add it to the map. Its ink of the CMYK
            // process colorants of laser printing gives its CMYK value, and its ink of the spot colorants of plate printing
            // its spot definition: the spot colorant that it is as such, or the components of the ink. The derived inks are
            // derived from their sources after all the inks are read.
            private void ReadColor()
            {
                int position = Int("position", colors.Count);
                if (position != colors.Count)
                    throw new InvalidDataException("The palette colors are not in the order of their positions.");
                string name = Text("name");
                short ocadId = (short)Int("ocad-id", 0);
                bool overprint = Flag("overprint", false);
                float opacity = Float("opacity", 1);
                ColorBlendMode blendMode = Enumeration("blend-mode", ColorBlendMode.Normal);
                bool knockout = Flag("knockout", false);
                string spotColorant = Text("spot-colorant");

                Dictionary<ColoringTechnique, List<InkComponent>> componentsOfInks = new Dictionary<ColoringTechnique, List<InkComponent>>();
                Dictionary<InkUse, DepthReductionMethod> methodsOfUses = new Dictionary<InkUse, DepthReductionMethod>();
                Dictionary<ColoringTechnique, ColoringTechnique> sourcesOfInks = new Dictionary<ColoringTechnique, ColoringTechnique>();
                Dictionary<ColoringTechnique, string> namesOfInks = new Dictionary<ColoringTechnique, string>();
                foreach (string child in Children(InkElement)) {
                    List<InkComponent> components = new List<InkComponent>();
                    ColoringTechnique coloringTechnique = Enumeration("coloring-technique", ColoringTechnique.LaserPrinting);
                    if (Text("source") != null)
                        sourcesOfInks.Add(coloringTechnique, Enumeration("source", ColoringTechnique.LaserPrinting));
                    namesOfInks.Add(coloringTechnique, Text("name") ?? "");
                    componentsOfInks.Add(coloringTechnique, components);
                    foreach (string inner in Children(InkComponentElement, DepthReductionMethodElement)) {
                        if (inner == DepthReductionMethodElement) {
                            InkUse use = Enumeration("use", InkUse.None);
                            methodsOfUses.Add(use, ReadDepthReductionMethod());
                            continue;
                        }
                        components.Add(new InkComponent(colorants[Int("colorant", 0)], Float("factor", 0)));
                        SkipRecord();
                    }
                }

                Ink cmykInk = new Ink(name ?? "", ColoringTechnique.LaserPrinting,
                                      componentsOfInks[ColoringTechnique.LaserPrinting]);
                SymColor color = new SymColor(name, ocadId, cmykInk.ShareOf(Colorant.Cyan), cmykInk.ShareOf(Colorant.Magenta),
                                              cmykInk.ShareOf(Colorant.Yellow), cmykInk.ShareOf(Colorant.Black), overprint);
                color.Opacity = opacity;
                color.BlendMode = blendMode;
                color.Knockout = knockout;
                List<InkComponent> componentsOfSpotColorants;
                if (spotColorant != null)
                    color.SetSpotColorant(colorants[int.Parse(spotColorant, CultureInfo.InvariantCulture)]);
                else if (componentsOfInks.TryGetValue(ColoringTechnique.PlatePrinting, out componentsOfSpotColorants))
                    color.SetSpotComposition(componentsOfSpotColorants);
                foreach (ColoringTechnique coloringTechnique in new ColoringTechnique[] { ColoringTechnique.Display, ColoringTechnique.IofBaseColors }) {
                    List<InkComponent> components;
                    if (componentsOfInks.TryGetValue(coloringTechnique, out components) && !sourcesOfInks.ContainsKey(coloringTechnique))
                        color.SetInk(new Ink(namesOfInks[coloringTechnique], coloringTechnique, components));
                }
                foreach (KeyValuePair<InkUse, DepthReductionMethod> pair in methodsOfUses)
                    Methods.OfUses.Add(new PaletteColorUse(color, pair.Key), pair.Value);

                // The ink of the display first, as that of laser printing can be derived from it.
                foreach (ColoringTechnique derived in sourcesOfInks.Keys.OrderByDescending(coloringTechnique => coloringTechnique == ColoringTechnique.Display))
                    color.DeriveInk(derived, sourcesOfInks[derived]);

                map.AddColor(color);
                colors.Add(color);
            }

            // Read the record of a depth reduction method: a threshold method, which is an AM screen or an array of
            // thresholds, or the model-based error diffusion.
            private DepthReductionMethod ReadDepthReductionMethod()
            {
                string name = Text("name") ?? "";
                string kind = Text("kind");
                if (kind == "model-based-error-diffusion") {
                    SkipRecord();
                    return ModelBasedErrorDiffusion.Instance;
                }
                if (kind != "threshold")
                    throw new InvalidDataException(string.Format("A depth reduction method of the unknown kind '{0}'.", kind));
                if (Flag("is-am-screen", false)) {
                    DepthReductionMethod screen = ThresholdMethod.AmScreen(name, Float("frequency", 0), Float("angle", 0), Enumeration("spot-function", SpotFunction.Euclidean));
                    SkipRecord();
                    return screen;
                }
                int tileWidth = Int("tile-width", 0);
                int tileHeight = Int("tile-height", 0);
                byte[] thresholds = null;
                foreach (string child in Children(EmbeddedDataElement))
                    thresholds = input.GetContentBase64().ToArray();
                return new ThresholdMethod(name, tileWidth, tileHeight, thresholds);
            }

            // Read the record of a symbol definition in the list of the map, add it to the map, and keep it by its number.
            private void ReadSymdefOfMap()
            {
                int number = Int("n", 0);
                if (number != symdefsByNumber.Count + 1)
                    throw new InvalidDataException("The symbol definitions are not in the order of their numbers.");
                bool visible = Flag("visible", true);
                SymDef symdef = ReadSymdef(true);
                if (!visible)
                    map.SetSymdefVisible(symdef, false);
                symdefsByNumber.Add(number, symdef);
            }

            // Read the record of a symbol definition of any kind, on whose start the input is.
            // addToMap: whether the symbol definition is in the list of the map, so that it is added to the map, or is the
            // component, the border or the center point of another symbol definition only.
            private SymDef ReadSymdef(bool addToMap)
            {
                string kind = Text("kind");
                string id = Text("id");
                string name = Text("name");
                SymDef symdef;
                switch (kind) {
                    case "point":
                        symdef = ReadPointSymdef(name, id);
                        break;
                    case "line":
                        symdef = ReadLineSymdef(name, id);
                        break;
                    case "line-combo":
                        symdef = new LineComboSymDef(name, id, ReadComponents().Cast<LineSymDef>());
                        break;
                    case "area":
                        symdef = ReadAreaSymdef(name, id);
                        break;
                    case "area-combo":
                        symdef = new AreaComboSymDef(name, id, ReadComponents());
                        break;
                    case "text":
                        symdef = ReadTextSymdef(name, id);
                        break;
                    case "rectangle":
                        symdef = new RectangleSymDef(name, id, ColorReference("line-color"), Float("thickness", 0), Float("corner-radius", 0),
                                                     (ushort)Int("grid-flags", 0), Float("cell-width", 0), Float("cell-height", 0),
                                                     Float("text-size", 0), Int("unnumbered-cells", 0), Text("unnumbered-text"));
                        SkipRecord();
                        break;
                    case "graphics":
                        SkipRecord();
                        if (!addToMap)
                            return new GraphicsSymDef();
                        symdef = new GraphicsSymDef();
                        break;
                    case "image":
                        SymLayer layer = Enumeration("layer", SymLayer.Image);
                        SkipRecord();
                        return layer == SymLayer.Layout ? map.GetLayoutSymDef() : map.GetImageSymDef();
                    default:
                        throw new InvalidDataException(string.Format("A symbol definition of the unknown kind '{0}'.", kind));
                }

                if (addToMap)
                    map.AddSymdef(symdef);
                return symdef;
            }

            // Read the fields of a point symbol definition and its glyph.
            // name: its name.
            // id: its id.
            private SymDef ReadPointSymdef(string name, string id)
            {
                bool allowRotation = Flag("allow-rotation", false);
                Glyph glyph = null;
                foreach (string child in Children(GlyphElement))
                    glyph = ReadGlyph();
                return new PointSymDef(name, id, glyph ?? EmptyGlyph(), allowRotation);
            }

            // Read the fields of a line symbol definition: its main and its second line, its dashes, its double line,
            // its shortening and its glyphs.
            // name: its name.
            // id: its id.
            private SymDef ReadLineSymdef(string name, string id)
            {
                LineSymDef symdef = new LineSymDef(name, id, ColorReference("line-color"), Float("thickness", 0),
                                                   Enumeration("line-join", LineJoinMode.Miter), Enumeration("line-cap", LineCapMode.Flat));
                SymColor secondLineColor = ColorReference("second-line-color");
                if (secondLineColor != null) {
                    symdef.SetSecondLine(secondLineColor, Float("second-thickness", 0), Enumeration("second-line-join", LineJoinMode.Miter),
                                         Enumeration("second-line-cap", LineCapMode.Flat));
                }

                List<LineSymDef.GlyphInfo> glyphs = new List<LineSymDef.GlyphInfo>();
                foreach (string child in Children(DashInfoElement, DoubleLineInfoElement, ShortenInfoElement, GlyphInfoElement)) {
                    switch (child) {
                        case DashInfoElement:
                            symdef.SetDashInfo(ReadDashInfo());
                            break;
                        case DoubleLineInfoElement:
                            symdef.SetDoubleLines(ReadDoubleLineInfo());
                            break;
                        case ShortenInfoElement:
                            LineSymDef.ShortenInfo shortening = new LineSymDef.ShortenInfo();
                            shortening.shortenBeginning = Float("shorten-beginning", 0);
                            shortening.shortenEnd = Float("shorten-end", 0);
                            shortening.pointyEnds = Flag("pointy-ends", false);
                            SkipRecord();
                            symdef.SetShortening(shortening);
                            break;
                        case GlyphInfoElement:
                            glyphs.Add(ReadGlyphInfo());
                            break;
                    }
                }
                if (glyphs.Count > 0)
                    symdef.SetGlyphs(glyphs.ToArray());
                return symdef;
            }

            // Read the record of the dashes of a line.
            private LineSymDef.DashInfo ReadDashInfo()
            {
                LineSymDef.DashInfo dashes = new LineSymDef.DashInfo();
                dashes.dashLength = Float("dash-length", 0);
                dashes.firstDashLength = Float("first-dash-length", 0);
                dashes.lastDashLength = Float("last-dash-length", 0);
                dashes.halfEndDashLengthWhenClosed = Flag("half-end-dash-length-when-closed", false);
                dashes.gapLength = Float("gap-length", 0);
                dashes.minGaps = Int("min-gaps", 0);
                dashes.secondaryMiddleGaps = Int("secondary-middle-gaps", 0);
                dashes.secondaryMiddleLength = Float("secondary-middle-length", 0);
                dashes.secondaryEndGaps = Int("secondary-end-gaps", 0);
                dashes.secondaryEndLength = Float("secondary-end-length", 0);
                dashes.spacingMethod = Enumeration("spacing-method", LineSymDef.SpacingMethod.OCAD);
                SkipRecord();
                return dashes;
            }

            // Read the record of the double line of a line, with its dashes.
            private LineSymDef.DoubleLineInfo ReadDoubleLineInfo()
            {
                LineSymDef.DoubleLineInfo doubleLines = new LineSymDef.DoubleLineInfo();
                doubleLines.doubleFillColor = ColorReference("double-fill-color");
                doubleLines.doubleLeftColor = ColorReference("double-left-color");
                doubleLines.doubleRightColor = ColorReference("double-right-color");
                doubleLines.doubleThick = Float("double-thick", 0);
                doubleLines.doubleLeftWidth = Float("double-left-width", 0);
                doubleLines.doubleRightWidth = Float("double-right-width", 0);
                doubleLines.doubleFillDashed = Flag("double-fill-dashed", false);
                doubleLines.doubleLeftDashed = Flag("double-left-dashed", false);
                doubleLines.doubleRightDashed = Flag("double-right-dashed", false);
                foreach (string child in Children(DashInfoElement))
                    doubleLines.doubleDashes = ReadDashInfo();
                return doubleLines;
            }

            // Read the record of the glyphs along a line at one kind of location, with the glyph.
            private LineSymDef.GlyphInfo ReadGlyphInfo()
            {
                LineSymDef.GlyphInfo glyphInfo = new LineSymDef.GlyphInfo();
                glyphInfo.location = Enumeration("location", LineSymDef.GlyphLocation.Start);
                glyphInfo.distance = Float("distance", 0);
                glyphInfo.firstDistance = Float("first-distance", 0);
                glyphInfo.lastDistance = Float("last-distance", 0);
                glyphInfo.minimum = Int("minimum", 0);
                glyphInfo.number = Int("number", 0);
                glyphInfo.spacing = Float("spacing", 0);
                glyphInfo.offset = Float("offset", 0);
                glyphInfo.decreaseLimit = Float("decrease-limit", 0);
                glyphInfo.decreaseBothEnds = Flag("decrease-both-ends", false);
                glyphInfo.noScaleAtCorners = Flag("no-scale-at-corners", false);
                glyphInfo.spacingMethod = Enumeration("spacing-method", LineSymDef.SpacingMethod.OCAD);
                foreach (string child in Children(GlyphElement))
                    glyphInfo.glyph = ReadGlyph();
                return glyphInfo;
            }

            // Read the components of a combination: a component in the list of the map by its number, and another from the
            // record within the component.
            private List<SymDef> ReadComponents()
            {
                List<SymDef> components = new List<SymDef>();
                foreach (string child in Children(ComponentElement)) {
                    SymDef component = SymdefReference("symdef");
                    if (component != null) {
                        SkipRecord();
                        components.Add(component);
                        continue;
                    }
                    foreach (string inner in Children(SymdefElement))
                        component = ReadSymdef(false);
                    components.Add(component);
                }
                return components;
            }

            // Read the fields of an area symbol definition: its fill, its border, its hatchings and its area patterns.
            // name: its name.
            // id: its id.
            private SymDef ReadAreaSymdef(string name, string id)
            {
                SymColor fillColor = ColorReference("fill-color");
                LineSymDef border = (LineSymDef)SymdefReference("border-symdef");
                List<AreaSymDef.HatchInfo> hatchings = new List<AreaSymDef.HatchInfo>();
                List<AreaSymDef.PatternInfo> patterns = new List<AreaSymDef.PatternInfo>();
                foreach (string child in Children(BorderSymdefElement, HatchInfoElement, PatternInfoElement)) {
                    switch (child) {
                        case BorderSymdefElement:
                            foreach (string inner in Children(SymdefElement))
                                border = (LineSymDef)ReadSymdef(false);
                            break;
                        case HatchInfoElement:
                            AreaSymDef.HatchInfo hatching = new AreaSymDef.HatchInfo();
                            hatching.hatchColor = ColorReference("hatch-color");
                            hatching.hatchWidth = Float("hatch-width", 0);
                            hatching.hatchSpacing = Float("hatch-spacing", 0);
                            hatching.hatchOffset = Float("hatch-offset", 0);
                            hatching.hatchAngle = Float("hatch-angle", 0);
                            hatching.hatchRotateMode = Enumeration("hatch-rotate-mode", AreaSymDef.RotateMode.Always);
                            SkipRecord();
                            hatchings.Add(hatching);
                            break;
                        case PatternInfoElement:
                            AreaSymDef.PatternInfo pattern = new AreaSymDef.PatternInfo();
                            pattern.offsetRows = Flag("offset-rows", false);
                            pattern.patternWidth = Float("pattern-width", 0);
                            pattern.patternHeight = Float("pattern-height", 0);
                            pattern.patternAngle = Float("pattern-angle", 0);
                            pattern.patternOffsetX = Float("pattern-offset-x", 0);
                            pattern.patternOffsetY = Float("pattern-offset-y", 0);
                            pattern.patternRotateMode = Enumeration("pattern-rotate-mode", AreaSymDef.RotateMode.Always);
                            pattern.patternFillMode = Enumeration("pattern-fill-mode", AreaSymDef.PatternFillMode.Clip);
                            pattern.irregular = Flag("irregular", false);
                            pattern.irregularVarX = Float("irregular-var-x", 0);
                            pattern.irregularVarY = Float("irregular-var-y", 0);
                            pattern.irregularMinDist = Float("irregular-min-dist", 0);
                            foreach (string inner in Children(GlyphElement))
                                pattern.patternGlyph = ReadGlyph();
                            patterns.Add(pattern);
                            break;
                    }
                }

                AreaSymDef symdef = new AreaSymDef(name, id, fillColor, border);
                foreach (AreaSymDef.HatchInfo hatching in hatchings)
                    symdef.AddHatching(hatching);
                foreach (AreaSymDef.PatternInfo pattern in patterns)
                    symdef.AddPattern(pattern);
                return symdef;
            }

            // Read the fields of a text symbol definition: the kind of symbol it prefers, its center point, its font and its
            // paragraphs, its framing and its underlining.
            // name: its name.
            // id: its id.
            private SymDef ReadTextSymdef(string name, string id)
            {
                TextSymDef.PreferredSymbolKind preferredKind = Enumeration("preferred-symbol-kind", TextSymDef.PreferredSymbolKind.NormalText);
                PointSymDef centerPoint = (PointSymDef)SymdefReference("center-point-symdef");
                string fontName = Text("font-name");
                float fontSize = Float("font-size", 0);
                TextEffects effects = Effects(Text("effects"));
                SymColor fontColor = ColorReference("font-color");
                float lineSpacing = Float("line-spacing", 0);
                float paraSpacing = Float("para-spacing", 0);
                float firstIndent = Float("first-indent", 0);
                float restIndent = Float("rest-indent", 0);
                string tabsText = Text("tabs");
                float[] tabs = tabsText == null ? null : Floats(tabsText, ' ');
                float charSpacing = Float("char-spacing", 0);
                float wordSpacing = Float("word-spacing", 0);
                TextSymDefHorizAlignment horizAlign = Enumeration("default-horiz-align", TextSymDefHorizAlignment.Default);
                TextSymDefVertAlignment vertAlign = Enumeration("default-vert-align", TextSymDefVertAlignment.Default);

                TextSymDef.Framing? framing = null;
                TextSymDef.Underlining underline = null;
                foreach (string child in Children(CenterPointSymdefElement, FramingElement, UnderliningElement)) {
                    switch (child) {
                        case CenterPointSymdefElement:
                            foreach (string inner in Children(SymdefElement))
                                centerPoint = (PointSymDef)ReadSymdef(false);
                            break;
                        case FramingElement:
                            TextSymDef.Framing framingRead = new TextSymDef.Framing();
                            framingRead.framingStyle = Enumeration("framing-style", TextSymDef.FramingStyle.None);
                            framingRead.framingColor = ColorReference("framing-color");
                            framingRead.lineWidth = Float("line-width", 0);
                            framingRead.lineStyle = Enumeration("line-style", LineStyle.Rounded);
                            framingRead.shadowX = Float("shadow-x", 0);
                            framingRead.shadowY = Float("shadow-y", 0);
                            framingRead.rectBorderLeft = Float("rect-border-left", 0);
                            framingRead.rectBorderTop = Float("rect-border-top", 0);
                            framingRead.rectBorderRight = Float("rect-border-right", 0);
                            framingRead.rectBorderBottom = Float("rect-border-bottom", 0);
                            SkipRecord();
                            framing = framingRead;
                            break;
                        case UnderliningElement:
                            underline = new TextSymDef.Underlining();
                            underline.underlineOn = Flag("underline-on", false);
                            underline.underlineColor = ColorReference("underline-color");
                            underline.underlineWidth = Float("underline-width", 0);
                            underline.underlineDistance = Float("underline-distance", 0);
                            SkipRecord();
                            break;
                    }
                }

                TextSymDef symdef = new TextSymDef(name, id, preferredKind, centerPoint);
                symdef.SetFont(fontName, fontSize, effects, fontColor, lineSpacing, paraSpacing, firstIndent, restIndent, tabs, charSpacing,
                               wordSpacing, horizAlign, vertAlign);
                if (framing.HasValue)
                    symdef.SetFraming(framing.Value);
                if (underline != null)
                    symdef.SetUnderline(underline);
                return symdef;
            }

            // Read the record of a glyph, with its parts in their order.
            private Glyph ReadGlyph()
            {
                Glyph glyph = new Glyph();
                foreach (string child in Children(GlyphPartElement)) {
                    string kind = Text("kind");
                    SymColor color = ColorReference("color");
                    switch (kind) {
                        case "line":
                            float lineWidth = Float("line-width", 0);
                            LineCapMode lineCap = Enumeration("line-cap", LineCapMode.Flat);
                            LineJoinMode lineJoin = Enumeration("line-join", LineJoinMode.Miter);
                            SymPath path = Path();
                            SkipRecord();
                            glyph.AddLine(color, path, lineWidth, lineJoin, lineCap);
                            break;
                        case "area":
                            glyph.AddArea(color, PathWithHoles(null));
                            break;
                        case "circle":
                            PointF center = Point("point");
                            float width = Float("line-width", 0);
                            float diameter = Float("circle-diam", 0);
                            SkipRecord();
                            glyph.AddCircle(color, center, width, diameter);
                            break;
                        case "filled-circle":
                            PointF filledCenter = Point("point");
                            float filledDiameter = Float("circle-diam", 0);
                            SkipRecord();
                            glyph.AddFilledCircle(color, filledCenter, filledDiameter);
                            break;
                        default:
                            throw new InvalidDataException(string.Format("A glyph part of the unknown kind '{0}'.", kind));
                    }
                }
                glyph.ConstructionComplete();
                return glyph;
            }

            // A glyph without parts, for a record without one.
            private static Glyph EmptyGlyph()
            {
                Glyph glyph = new Glyph();
                glyph.ConstructionComplete();
                return glyph;
            }

            // Read the record of a symbol, give it its symbol key and the keys of its holes, and add it to the map.
            private void ReadSymbol()
            {
                string key = Text("key");
                SymDef symdef = SymdefReference("symdef");
                string kind = Text("kind");
                Symbol symbol;
                List<string> holeKeys = new List<string>();
                switch (kind) {
                    case "point":
                        symbol = new PointSymbol((PointSymDef)symdef, Point("location"), Float("rotation", 0), FloatsOrNull("gaps"));
                        SkipRecord();
                        break;
                    case "line":
                        symbol = new LineSymbol((LineLikeSymDef)symdef, Path());
                        SkipRecord();
                        break;
                    case "line-text":
                        symbol = new LineTextSymbol((TextSymDef)symdef, Path(), Text("text"),
                                                    Enumeration("horizontal-alignment", TextSymDefHorizAlignment.Default),
                                                    Enumeration("vertical-alignment", TextSymDefVertAlignment.Default));
                        SkipRecord();
                        break;
                    case "area":
                        float angle = Float("angle", 0);
                        PointF rotationCenter = Point("rotation-center");
                        symbol = new AreaSymbol((AreaLikeSymDef)symdef, PathWithHoles(holeKeys), angle, rotationCenter);
                        break;
                    case "text":
                        PointF location = Point("location");
                        float rotation = Float("rotation", 0);
                        float width = Float("width", 0);
                        TextSymDefHorizAlignment horizontal = Enumeration("horizontal-alignment", TextSymDefHorizAlignment.Default);
                        TextSymDefVertAlignment vertical = Enumeration("vertical-alignment", TextSymDefVertAlignment.Default);
                        symbol = new TextSymbol((TextSymDef)symdef, TextLines(), location, rotation, width, horizontal, vertical);
                        break;
                    case "graphics-area":
                        SymColor fillColor = ColorReference("fill-color");
                        symbol = new GraphicsAreaSymbol((GraphicsSymDef)symdef, PathWithHoles(holeKeys), fillColor);
                        break;
                    case "graphics-line":
                        symbol = new GraphicsLineSymbol((GraphicsSymDef)symdef, Path(), ColorReference("line-color"), Float("thickness", 0),
                                                        Enumeration("line-join", LineJoinMode.Miter), Enumeration("line-cap", LineCapMode.Flat));
                        SkipRecord();
                        break;
                    case "image-area":
                        CmykColor areaColor = Cmyk("fill-color");
                        bool areaVisible = Flag("is-visible", true);
                        int areaSortOrder = Int("sort-order", 0);
                        symbol = new ImageAreaSymbol((ImageSymDef)symdef, PathWithHoles(holeKeys), areaColor, areaVisible, areaSortOrder);
                        break;
                    case "image-line":
                        symbol = new ImageLineSymbol((ImageSymDef)symdef, Path(), Cmyk("line-color"), Float("thickness", 0),
                                                     Enumeration("line-join", LineJoinMode.Miter), Enumeration("line-cap", LineCapMode.Flat),
                                                     Flag("is-visible", true), Int("sort-order", 0));
                        SkipRecord();
                        break;
                    case "image-text":
                        CmykColor textColor = Cmyk("text-color");
                        string fontName = Text("font-name");
                        float fontSize = Float("font-size", 0);
                        PointF textLocation = Point("location");
                        float textRotation = Float("rotation", 0);
                        float textWidth = Float("width", 0);
                        bool textVisible = Flag("is-visible", true);
                        int textSortOrder = Int("sort-order", 0);
                        symbol = new ImageTextSymbol((ImageSymDef)symdef, TextLines(), textColor, fontName, fontSize, textLocation, textRotation,
                                                     textWidth, textVisible, textSortOrder);
                        break;
                    case "image-bitmap":
                        string fileName = Text("file-name");
                        PointF bitmapLocation = Point("location");
                        float mmPerPixX = Float("mm-per-pix-x", 0);
                        float mmPerPixY = Float("mm-per-pix-y", 0);
                        bool bitmapVisible = Flag("is-visible", true);
                        int bitmapSortOrder = Int("sort-order", 0);
                        byte[] data = null;
                        foreach (string child in Children(EmbeddedDataElement))
                            data = input.GetContentBase64().ToArray();
                        symbol = new ImageBitmapSymbol((ImageSymDef)symdef, fileName, bitmapLocation, mmPerPixX, mmPerPixY, data, bitmapVisible,
                                                       bitmapSortOrder, fileLoader);
                        break;
                    case "rectangle":
                        float[] size = Floats(Text("size"), ',');
                        symbol = new RectangleSymbol((RectangleSymDef)symdef, Point("location"), new SizeF(size[0], size[1]), Float("rotation", 0));
                        SkipRecord();
                        break;
                    default:
                        throw new InvalidDataException(string.Format("A symbol of the unknown kind '{0}'.", kind));
                }

                if (key != null)
                    symbol.Key = new SymbolKey(key);
                AreaLikeSymbol area = symbol as AreaLikeSymbol;
                if (area != null) {
                    for (int index = 0; index < holeKeys.Count; ++index) {
                        if (holeKeys[index] != null)
                            area.GetHole(index).Key = new SymbolKey(holeKeys[index]);
                    }
                }
                map.AddSymbol(symbol);
            }

            // Read the lines of a text from the elements of the record that the input is on.
            private string[] TextLines()
            {
                List<string> lines = new List<string>();
                foreach (string child in Children(TextLineElement)) {
                    lines.Add(Text("text") ?? "");
                    SkipRecord();
                }
                return lines.ToArray();
            }

            // Read the record of a template.
            private void ReadTemplate()
            {
                templates.Add(new TemplateInfo(Text("file-name"), Point("center-point"), Float("dpi", 0), Float("angle", 0), Float("scale-x", 1),
                                               Float("scale-y", 1), Float("shear-angle", 0), Flag("visible", false), null,
                                               Flag("draw-above-map", false)));
                SkipRecord();
            }

            // Read the path of the record that the input is on, and the paths of its holes from its elements: a path with
            // holes. The record is read to its end.
            // holeKeys: the list that gets the symbol key of each hole, in their order, or null when the holes have none.
            private SymPathWithHoles PathWithHoles(List<string> holeKeys)
            {
                SymPath mainPath = Path();
                List<SymPath> holes = new List<SymPath>();
                foreach (string child in Children(HoleElement)) {
                    if (holeKeys != null)
                        holeKeys.Add(Text("key"));
                    holes.Add(Path());
                    SkipRecord();
                }
                return new SymPathWithHoles(mainPath, holes.Count > 0 ? holes.ToArray() : null);
            }

            // The path that the attributes of the record give: its points, the kinds of its points, its start and stop
            // flags, and whether its last point was added to close it.
            private SymPath Path()
            {
                string[] pointTexts = Text("points").Split(' ');
                PointF[] points = new PointF[pointTexts.Length];
                for (int index = 0; index < pointTexts.Length; ++index)
                    points[index] = ParsePoint(pointTexts[index]);

                string letters = Text("kinds");
                PointKind[] kinds = new PointKind[letters.Length];
                for (int index = 0; index < letters.Length; ++index)
                    kinds[index] = (PointKind)PointKindLetters.IndexOf(letters[index]);

                byte[] flags = null;
                string flagsText = Text("start-stop-flags");
                if (flagsText != null)
                    flags = flagsText.Split(' ').Select(flag => byte.Parse(flag, CultureInfo.InvariantCulture)).ToArray();

                return new SymPath(points, kinds, flags, Flag("last-point-synthesized", false));
            }

            // The names of the elements within the record that the input is on, which have one of the given names; the
            // caller reads each before it asks for the next. The record is read to its end.
            // names: the names of the elements.
            private IEnumerable<string> Children(params string[] names)
            {
                bool first = true;
                while (input.FindSubElement(first, names)) {
                    first = false;
                    yield return input.Name;
                }
            }

            // Read past the record that the input is on, which has no elements that the reading needs.
            private void SkipRecord()
            {
                input.Skip();
            }

            // The palette color to which an attribute refers by its position, or null without the attribute.
            // name: the name of the attribute.
            private SymColor ColorReference(string name)
            {
                string value = Text(name);
                return value == null ? null : colors[int.Parse(value, CultureInfo.InvariantCulture)];
            }

            // The symbol definition of the map to which an attribute refers by its number, or null without the attribute.
            // name: the name of the attribute.
            private SymDef SymdefReference(string name)
            {
                string value = Text(name);
                return value == null ? null : symdefsByNumber[int.Parse(value, CultureInfo.InvariantCulture)];
            }

            // The value of an attribute of the record that the input is on, or null without the attribute.
            // name: the name of the attribute.
            private string Text(string name)
            {
                return input.Reader.GetAttribute(name);
            }

            // A single-precision attribute, or its default.
            private float Float(string name, float defaultValue)
            {
                string value = Text(name);
                return value == null ? defaultValue : float.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
            }

            // A double-precision attribute, or its default.
            private double Double(string name, double defaultValue)
            {
                string value = Text(name);
                return value == null ? defaultValue : double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
            }

            // An integer attribute, or its default.
            private int Int(string name, int defaultValue)
            {
                string value = Text(name);
                return value == null ? defaultValue : int.Parse(value, CultureInfo.InvariantCulture);
            }

            // A truth value, 1 or 0, or its default.
            private bool Flag(string name, bool defaultValue)
            {
                string value = Text(name);
                return value == null ? defaultValue : value == "1";
            }

            // A point attribute, its coordinates separated by a comma, or the origin without the attribute.
            private PointF Point(string name)
            {
                string value = Text(name);
                return value == null ? new PointF() : ParsePoint(value);
            }

            // A CMYK color attribute, its four components separated by commas.
            private CmykColor Cmyk(string name)
            {
                float[] components = Floats(Text(name), ',');
                return CmykColor.FromCmyk(components[0], components[1], components[2], components[3]);
            }

            // An attribute of values separated by spaces, or null without the attribute.
            private float[] FloatsOrNull(string name)
            {
                string value = Text(name);
                return value == null ? null : Floats(value, ' ');
            }

            // A value of an enumeration, written as its name in lowercase with hyphens, or its default.
            private T Enumeration<T>(string name, T defaultValue) where T : struct
            {
                string value = Text(name);
                return value == null ? defaultValue : (T)Enum.Parse(typeof(T), value.Replace("-", ""), true);
            }
        }

        // The effects of a font from the names of its effects, separated by spaces.
        // names: the names, or null for none.
        private static TextEffects Effects(string names)
        {
            TextEffects effects = TextEffects.Regular;
            if (names == null)
                return effects;
            foreach (string name in names.Split(' '))
                effects |= (TextEffects)Enum.Parse(typeof(TextEffects), name, true);
            return effects;
        }

        // A point from its coordinates, separated by a comma.
        // value: the text of the point.
        private static PointF ParsePoint(string value)
        {
            float[] coordinates = Floats(value, ',');
            return new PointF(coordinates[0], coordinates[1]);
        }

        // Values separated by a separator.
        // value: the text of the values.
        // separator: the separator.
        private static float[] Floats(string value, char separator)
        {
            return value.Split(separator).Select(part => float.Parse(part, NumberStyles.Float, CultureInfo.InvariantCulture)).ToArray();
        }

        // Set a field of an object that its properties set only with other fields, as the record gives it.
        // target: the object.
        // fieldName: the name of the field.
        // value: the value.
        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (field == null)
                throw new MissingFieldException(target.GetType().Name, fieldName);
            field.SetValue(target, value);
        }
    }
}
