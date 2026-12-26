using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using PurplePen.Graphics2D;

using PointF = System.Drawing.PointF;
using RectangleF = System.Drawing.RectangleF;

namespace PurplePen.MapModel
{
    // Writes the content of a map (Map) as the records of a self-supporting vector file: the SVG export and, in the PDF
    // export, the same records, which the drawn objects of the file refer to (data-m, data-c, data-s, data-k, data-g).
    // The records reflect the classes of Map. Each part of Map is one record: an element named after its class, in
    // lowercase with hyphens, whose attributes are the fields of the class named the same way. A record of a struct
    // or of a class that a field holds is a child element named after its type. The map itself is the record npp:map,
    // which the vector file writes, and this writer gives its attributes and its children:
    // - the georeferencing (npp:real-world-coords, npp:gps-reference-info),
    // - the colorants (npp:colorant) and the palette colors (npp:color), each with its position in its list, and the
    //   inks of each palette color (npp:ink), given or derived, with the depth reduction method of an ink and of a
    //   process colorant (npp:depth-reduction-method),
    // - the symbol definitions (npp:symdef), each with its number, its place in the list of the symbol definitions of
    //   the map counting from 1,
    // - the symbols (npp:symbol), each with its symbol key (Symbol.Key), and the holes of an area with theirs,
    // - the templates (npp:template).
    // A part that other parts use is one record, which they refer to and do not copy: a palette color by its position,
    // a symbol definition by its number and a colorant by its position. A symbol definition that is not in the list of the
    // map, as the component of a combination can be, is written where its user refers to it. The numbers are written
    // with the fewest decimals that give the value back (SvgNumbers.FormatShortest), so the records carry the values of
    // Map as they are. The content is what Map keeps of the map as its source; the state of the editing and of the
    // drawing is not content. The order of the records is the order of the lists of Map, so the same map gives the same
    // text every time.
    public sealed class MapContentWriter
    {
        // The namespace of the metadata of the vector files, in which the records are, and its prefix.
        public const string Namespace = "https://pauliojanpera.github.io/NotPurplePen/svg";
        public const string Prefix = "npp:";

        // The letters with which the kinds of the points of a path are written, in the order of PointKind.
        private const string PointKindLetters = "NBCDI";

        // The text that gets the records.
        private readonly StringBuilder text;

        // The map whose content is written.
        private readonly Map map;

        // The number of the record of a map that the vector file holds, by the key with which the map began on the
        // graphics target, or 0 when the file holds no record of it.
        private readonly Func<object, int> recordNumberOfMapKey;

        // The depth reduction methods that the drawing gives to the inks of the palette colors and to the process
        // colorants, or null.
        private readonly IDepthReductionMethodSource depthReductionMethods;

        // The IOF inks of the palette colors.
        private readonly IIofInkSource iofInks;

        // The colorants of the map, and then the colorants of the display and the base colors of the IOF that the inks of its
        // palette colors have, each once.
        private readonly List<Colorant> colorants;

        // The positions of the colorants, the positions of the palette colors and the numbers of the symbol definitions
        // of the map.
        private readonly Dictionary<Colorant, int> positionsOfColorants = new Dictionary<Colorant, int>();
        private readonly Dictionary<SymColor, int> positionsOfColors = new Dictionary<SymColor, int>();
        private readonly Dictionary<SymDef, int> numbersOfSymdefs = new Dictionary<SymDef, int>();

        // Make a writer of the content of a map, which the map lets read.
        // text: the text that gets the records.
        // map: the map.
        // recordNumberOfMapKey: the number of the record of a map in the vector file by the key of the map, or null.
        // depthReductionMethods: the depth reduction methods of the drawing, or null.
        // iofInks: the IOF inks of the drawing, or null.
        private MapContentWriter(StringBuilder text, Map map, Func<object, int> recordNumberOfMapKey, IDepthReductionMethodSource depthReductionMethods, IIofInkSource iofInks)
        {
            this.text = text;
            this.map = map;
            this.recordNumberOfMapKey = recordNumberOfMapKey;
            this.depthReductionMethods = depthReductionMethods;
            this.iofInks = iofInks ?? MapColorIdentification.None.ForMaps(Enumerable.Empty<Map>());

            colorants = map.AllColorants.Union(map.AllColors.SelectMany(color => Ink.ColoringTechniques.Select(coloringTechnique => GetInk(color, coloringTechnique)))
                .Where(ink => ink != null).SelectMany(ink => ink.Components).Select(component => component.Colorant)).ToList();
            int position = 0;
            foreach (Colorant colorant in colorants)
                positionsOfColorants[colorant] = position++;
            position = 0;
            foreach (SymColor color in map.AllColors)
                positionsOfColors[color] = position++;
            int number = 1;
            foreach (SymDef symdef in map.AllSymdefs)
                numbersOfSymdefs[symdef] = number++;
        }

        // Write the attributes that the content of a map gives to its record (npp:map): the scale, the print scale, the
        // print area, the metric, whether the templates and the layout layer are hidden, the file information and the
        // last value of the counter of the symbol keys.
        // text: the text, within the start tag of the record of the map.
        // map: the map.
        public static void WriteAttributes(StringBuilder text, Map map)
        {
            if (text == null)
                throw new ArgumentNullException(nameof(text));
            if (map == null)
                throw new ArgumentNullException(nameof(map));

            using (map.Read()) {
                MapContentWriter writer = new MapContentWriter(text, map, null, null, null);
                writer.WriteMapAttributes();
            }
        }

        // Write the records of the content of a map, the children of its record (npp:map), each element on a line of its
        // own.
        // text: the text, within the record of the map.
        // map: the map.
        // recordNumberOfMapKey: the number of the record of a map in the vector file by the key with which the map began
        // on the graphics target (IStructuredGraphicsTarget.BeginMap), or 0; the record of a template that the file
        // draws refers to the record of its map with it. Null when the file holds no maps of templates.
        // depthReductionMethods: the depth reduction methods that the drawing gives to the inks of the palette colors and
        // to the process colorants, which the records keep with the methods that the inks carry, or null.
        // iofInks: the IOF inks that the drawing gives to the palette colors that have none of their own, or null.
        public static void WriteRecords(StringBuilder text, Map map, Func<object, int> recordNumberOfMapKey, IDepthReductionMethodSource depthReductionMethods = null, IIofInkSource iofInks = null)
        {
            if (text == null)
                throw new ArgumentNullException(nameof(text));
            if (map == null)
                throw new ArgumentNullException(nameof(map));

            using (map.Read()) {
                MapContentWriter writer = new MapContentWriter(text, map, recordNumberOfMapKey, depthReductionMethods, iofInks);
                writer.WriteMapRecords();
            }
        }

        // The number of a symbol definition in the records of its map and in the references of the drawn objects (data-s):
        // its place in the list of the symbol definitions of the map, counting from 1, or 0 when it is in no map.
        // symdef: the symbol definition.
        public static int NumberOfSymdef(SymDef symdef)
        {
            if (symdef == null)
                throw new ArgumentNullException(nameof(symdef));

            Map containingMap = symdef.ContainingMap;
            if (containingMap == null)
                return 0;

            using (containingMap.Read()) {
                int number = 1;
                foreach (SymDef other in containingMap.AllSymdefs) {
                    if (other == symdef)
                        return number;
                    ++number;
                }
            }
            return 0;
        }

        // Write the attributes of the record of the map.
        private void WriteMapAttributes()
        {
            Attribute("map-scale", Number(map.MapScale));
            Attribute("print-scale", Number(map.PrintScale));
            RectangleF printArea = map.PrintArea;
            if (printArea != RectangleF.Empty)
                Attribute("print-area", Number(printArea.X) + " " + Number(printArea.Y) + " " + Number(printArea.Width) + " " + Number(printArea.Height));
            Attribute("use-euclidean-metric", Flag(map.UseEuclideanMetric));
            if (map.HideTemplates)
                Attribute("templates-hidden", Flag(true));
            if (map.HideLayout)
                Attribute("layout-hidden", Flag(true));
            if (!string.IsNullOrEmpty(map.FileInformation))
                Attribute("file-information", map.FileInformation);
            Attribute("symbol-key-counter", SvgNumbers.FormatInteger(map.SymbolKeyCounter));
        }

        // Write the records of the content of the map.
        private void WriteMapRecords()
        {
            WriteRealWorldCoords(map.RealWorldCoords);
            WriteGpsReferenceInfo(map.GpsReferenceInfo);
            foreach (Colorant colorant in colorants)
                WriteColorant(colorant);
            foreach (SymColor color in map.AllColors)
                WriteColor(color);
            foreach (SymDef symdef in map.AllSymdefs)
                WriteSymdef(symdef, numbersOfSymdefs[symdef]);
            foreach (Symbol symbol in map.AllSymbols)
                WriteSymbol(symbol);
            IList<TemplateInfo> templates = map.Templates;
            if (templates != null) {
                for (int index = 0; index < templates.Count; ++index)
                    WriteTemplate(templates[index], index);
            }
        }

        // Write the record of the georeferencing of the map: the fields of its real-world coordinates.
        // coords: the real-world coordinates.
        private void WriteRealWorldCoords(RealWorldCoords coords)
        {
            if (coords == null)
                return;

            Begin("real-world-coords");
            Attribute("real-world-on", Flag(coords.RealWorldOn));
            Attribute("real-world-offset-x", Number(coords.RealWorldOffsetX));
            Attribute("real-world-offset-y", Number(coords.RealWorldOffsetY));
            Attribute("real-world-local-offset-x", Number(coords.RealWorldLocalOffsetX));
            Attribute("real-world-local-offset-y", Number(coords.RealWorldLocalOffsetY));
            Attribute("real-world-angle", Number(coords.RealWorldAngle));
            Attribute("real-world-grid-distance", Number(coords.RealWorldGridDistance));
            Attribute("paper-grid-distance", Number(coords.PaperGridDistance));
            Attribute("grid-scale-factor", Number(coords.GridScaleFactor));
            Attribute("real-world-grid-and-zone", SvgNumbers.FormatInteger(coords.RealWorldGridAndZone));
            Attribute("epsg", SvgNumbers.FormatInteger(coords.Epsg));
            if (!string.IsNullOrEmpty(coords.Proj4String))
                Attribute("proj4", coords.Proj4String);
            EndEmpty();
        }

        // Write the record of the GPS reference of the map, when it has one, with its reference points.
        // info: the GPS reference.
        private void WriteGpsReferenceInfo(GpsReferenceInfo info)
        {
            if (info == null || (!info.GpsReferenceOn && info.Angle == 0 && info.ReferencePoints.Count == 0))
                return;

            Begin("gps-reference-info");
            Attribute("gps-reference-on", Flag(info.GpsReferenceOn));
            Attribute("angle", Number(info.Angle));
            if (info.ReferencePoints.Count == 0) {
                EndEmpty();
                return;
            }

            EndStart();
            foreach (GpsReferencePoint point in info.ReferencePoints) {
                Begin("gps-reference-point");
                if (point.Name != null)
                    Attribute("name", point.Name);
                Attribute("map-coord", Point(point.MapCoord));
                Attribute("longitude", Number(point.Longitude));
                Attribute("latitude", Number(point.Latitude));
                Attribute("active", Flag(point.Active));
                EndEmpty();
            }
            End("gps-reference-info");
        }

        // Write the record of a colorant (npp:colorant): its position, name and coloring technique, its CMYK appearance and
        // its screen where it has them. The colorants of the other coloring techniques than plate printing are the same
        // for all the maps. The screen of a spot colorant is its depth reduction method, and a process colorant has the
        // record of the method that the drawing gives to it.
        // colorant: the colorant.
        private void WriteColorant(Colorant colorant)
        {
            DepthReductionMethod method = (colorant.IsProcessColorant && depthReductionMethods != null) ? depthReductionMethods.GetMethodOfProcessColorant(colorant) : null;
            Begin("colorant");
            Attribute("position", SvgNumbers.FormatInteger(positionsOfColorants[colorant]));
            Attribute("name", colorant.Name);
            Attribute("coloring-technique", Name(colorant.ColoringTechnique));
            if (colorant.Appearance != null)
                Attribute("appearance", Cmyk(colorant.Appearance));
            if (colorant.Screen.HasValue) {
                Attribute("screen-frequency", Number(colorant.Screen.Value.Frequency));
                Attribute("screen-angle", Number(colorant.Screen.Value.Angle));
            }
            if (method == null) {
                EndEmpty();
                return;
            }
            EndStart();
            WriteDepthReductionMethod(method);
            End("colorant");
        }

        // Write the record of a palette color: its position, name and OCAD id, whether it overprints and whether it has
        // the knockout, its opacity and blend mode where they are not the defaults, the spot colorant that it is as
        // such, and the records of its inks.
        // color: the palette color.
        private void WriteColor(SymColor color)
        {
            Begin("color");
            Attribute("position", SvgNumbers.FormatInteger(positionsOfColors[color]));
            if (!string.IsNullOrEmpty(color.Name))
                Attribute("name", color.Name);
            Attribute("ocad-id", SvgNumbers.FormatInteger(color.OcadId));
            if (color.OverPrint)
                Attribute("overprint", Flag(true));
            if (color.Knockout)
                Attribute("knockout", Flag(true));
            if (color.Opacity != 1)
                Attribute("opacity", Number(color.Opacity));
            if (color.BlendMode != ColorBlendMode.Normal)
                Attribute("blend-mode", Name(color.BlendMode));
            if (color.SpotColorant != null)
                Attribute("spot-colorant", SvgNumbers.FormatInteger(positionsOfColorants[color.SpotColorant]));
            EndStart();
            foreach (ColoringTechnique coloringTechnique in Ink.ColoringTechniques)
                WriteInk(color, coloringTechnique);
            End("color");
        }

        // The ink of a palette color of a coloring technique, or null. The IOF ink can come from the drawing.
        // color: the palette color.
        // coloringTechnique: the coloring technique.
        private Ink GetInk(SymColor color, ColoringTechnique coloringTechnique)
        {
            return (coloringTechnique == ColoringTechnique.IofBaseColors) ? iofInks.GetIofInk(color) : color.GetInk(coloringTechnique);
        }

        // Write the record of an ink (npp:ink), when the palette color has it: its coloring technique, the coloring
        // technique of the ink from which it is derived (source), unless it is given, and its name, the record of each of
        // its components (npp:ink-component): the position of its colorant and its share, and the records of its depth
        // reduction methods: for the ink of the CMYK process colorants of laser printing the method that the drawing gives
        // to each use that the palette color has in the map, and then the method that the ink carries, which the uses
        // without a method of their own have. A derived ink of the display has no components, as a drawing converts its
        // source.
        // color: the palette color.
        // coloringTechnique: the coloring technique of the ink.
        private void WriteInk(SymColor color, ColoringTechnique coloringTechnique)
        {
            Ink ink = GetInk(color, coloringTechnique);
            ColoringTechnique? source = color.GetInkSource(coloringTechnique);
            if (ink == null && source == null)
                return;

            Begin("ink");
            Attribute("coloring-technique", Name(coloringTechnique));
            if (source != null)
                Attribute("source", Name(source.Value));
            if (ink == null) {
                EndEmpty();
                return;
            }

            if (!string.IsNullOrEmpty(ink.Name))
                Attribute("name", ink.Name);
            EndStart();
            foreach (InkComponent component in ink.Components) {
                Begin("ink-component");
                Attribute("colorant", SvgNumbers.FormatInteger(positionsOfColorants[component.Colorant]));
                Attribute("factor", Number(component.Factor));
                EndEmpty();
            }
            if (coloringTechnique == ColoringTechnique.LaserPrinting && depthReductionMethods != null) {
                InkUse uses = map.AllSymdefs.Aggregate(InkUse.None, (all, symdef) => all | symdef.GetInkUses(color));
                foreach (InkUse use in InkUses.All.Where(use => (uses & use) != 0)) {
                    DepthReductionMethod methodOfUse = depthReductionMethods.GetMethodOfUse(new PaletteColorUse(color, use));
                    if (methodOfUse != null)
                        WriteDepthReductionMethod(methodOfUse, use);
                }
            }
            if (ink.DepthReductionMethod != null)
                WriteDepthReductionMethod(ink.DepthReductionMethod);
            End("ink");
        }

        // Write the record of a depth reduction method (npp:depth-reduction-method): the use of the ink whose method it is,
        // its name and its kind, which is the name of its class without Method, and the fields of its kind. A threshold
        // method is an AM screen with its frequency, angle and spot function, or an array of thresholds with its size, whose
        // thresholds, row by row, are base64 text in npp:embedded-data. The model-based error diffusion has no fields.
        // method: the method.
        // use: the use, or None for the method of a colorant and the method that an ink carries.
        private void WriteDepthReductionMethod(DepthReductionMethod method, InkUse use = InkUse.None)
        {
            ThresholdMethod thresholdMethod = method as ThresholdMethod;
            if (thresholdMethod == null && method is not ModelBasedErrorDiffusion)
                throw new NotSupportedException("The records do not keep a " + method.GetType().Name + ".");

            Begin("depth-reduction-method");
            if (use != InkUse.None)
                Attribute("use", Name(use));
            Attribute("name", method.Name);
            Attribute("kind", (thresholdMethod != null) ? "threshold" : "model-based-error-diffusion");
            if (thresholdMethod == null) {
                EndEmpty();
                return;
            }
            if (thresholdMethod.IsAmScreen) {
                Attribute("is-am-screen", Flag(true));
                Attribute("frequency", Number(thresholdMethod.Frequency));
                Attribute("angle", Number(thresholdMethod.Angle));
                Attribute("spot-function", Name(thresholdMethod.SpotFunction));
                EndEmpty();
                return;
            }
            Attribute("tile-width", SvgNumbers.FormatInteger(thresholdMethod.TileWidth));
            Attribute("tile-height", SvgNumbers.FormatInteger(thresholdMethod.TileHeight));
            EndStart();
            Begin("embedded-data");
            text.Append('>').Append(Convert.ToBase64String(thresholdMethod.GetThresholds()));
            End("embedded-data");
            End("depth-reduction-method");
        }

        // Write the record of a symbol definition: its number, unless it is not in the list of the map, its kind, its
        // id and name, whether it is hidden, and the fields of its kind.
        // symdef: the symbol definition.
        // number: its number, or 0 for a symbol definition that is not in the list of the map.
        private void WriteSymdef(SymDef symdef, int number)
        {
            Begin("symdef");
            if (number > 0)
                Attribute("n", SvgNumbers.FormatInteger(number));
            Attribute("kind", KindOfSymdef(symdef));
            if (symdef.SymbolId != null)
                Attribute("id", symdef.SymbolId);
            if (symdef.Name != null)
                Attribute("name", symdef.Name);
            if (number > 0 && !map.IsSymdefVisible(symdef))
                Attribute("visible", Flag(false));

            if (symdef is PointSymDef)
                WritePointSymdef((PointSymDef)symdef);
            else if (symdef is LineSymDef)
                WriteLineSymdef((LineSymDef)symdef);
            else if (symdef is LineComboSymDef)
                WriteComponents(((LineComboSymDef)symdef).Components);
            else if (symdef is AreaSymDef)
                WriteAreaSymdef((AreaSymDef)symdef);
            else if (symdef is AreaComboSymDef)
                WriteComponents(((AreaComboSymDef)symdef).Components);
            else if (symdef is TextSymDef)
                WriteTextSymdef((TextSymDef)symdef);
            else if (symdef is RectangleSymDef)
                WriteRectangleSymdef((RectangleSymDef)symdef);
            else if (symdef is ImageSymDef) {
                Attribute("layer", Name(((ImageSymDef)symdef).Layer));
                EndEmpty();
            }
            else if (symdef is GraphicsSymDef)
                EndEmpty();
            else
                throw new InvalidOperationException(string.Format("MapContentWriter: the kind of the symbol definition '{0}' has no record.", symdef.GetType().Name));
        }

        // The kind of a symbol definition: the name of its class without "SymDef", in lowercase with hyphens.
        // symdef: the symbol definition.
        private static string KindOfSymdef(SymDef symdef)
        {
            string className = symdef.GetType().Name;
            if (className.EndsWith("SymDef", StringComparison.Ordinal))
                className = className.Substring(0, className.Length - "SymDef".Length);
            return Kebab(className);
        }

        // Write the fields of a point symbol definition, and end its record: whether its glyph turns with the map, and
        // the glyph.
        // symdef: the symbol definition.
        private void WritePointSymdef(PointSymDef symdef)
        {
            Attribute("allow-rotation", Flag(symdef.AllowRotation));
            EndStart();
            WriteGlyph(symdef.Glyph);
            End("symdef");
        }

        // Write the fields of a line symbol definition, and end its record: the main line, the second line, the dashes,
        // the double line, the shortening and the glyphs along the line.
        // symdef: the symbol definition.
        private void WriteLineSymdef(LineSymDef symdef)
        {
            ColorAttribute("line-color", symdef.LineColor);
            Attribute("thickness", Number(symdef.LineThickness));
            Attribute("line-cap", Name(symdef.MainLineCap));
            Attribute("line-join", Name(symdef.MainLineJoin));
            if (symdef.SecondLineColor != null) {
                ColorAttribute("second-line-color", symdef.SecondLineColor);
                Attribute("second-thickness", Number(symdef.SecondThickness));
                Attribute("second-line-join", Name(symdef.SecondLineJoin));
                Attribute("second-line-cap", Name(symdef.SecondLineCap));
            }

            LineSymDef.DashInfo dashes = symdef.Dashes;
            bool hasDashes = !dashes.Equals(default(LineSymDef.DashInfo));
            LineSymDef.ShortenInfo shortening = symdef.Shortening;
            bool hasShortening = !shortening.Equals(default(LineSymDef.ShortenInfo));
            LineSymDef.GlyphInfo[] glyphs = symdef.Glyphs;
            bool hasGlyphs = glyphs != null && glyphs.Length > 0;
            if (!hasDashes && !symdef.IsDoubleLine && !hasShortening && !hasGlyphs) {
                EndEmpty();
                return;
            }

            EndStart();
            if (hasDashes)
                WriteDashInfo(dashes);
            if (symdef.IsDoubleLine)
                WriteDoubleLineInfo(symdef.DoubleLines);
            if (hasShortening) {
                Begin("shorten-info");
                Attribute("shorten-beginning", Number(shortening.shortenBeginning));
                Attribute("shorten-end", Number(shortening.shortenEnd));
                Attribute("pointy-ends", Flag(shortening.pointyEnds));
                EndEmpty();
            }
            if (hasGlyphs) {
                foreach (LineSymDef.GlyphInfo glyphInfo in glyphs)
                    WriteGlyphInfo(glyphInfo);
            }
            End("symdef");
        }

        // Write the record of the dashes of a line.
        // dashes: the dashes.
        private void WriteDashInfo(LineSymDef.DashInfo dashes)
        {
            Begin("dash-info");
            Attribute("dash-length", Number(dashes.dashLength));
            Attribute("first-dash-length", Number(dashes.firstDashLength));
            Attribute("last-dash-length", Number(dashes.lastDashLength));
            Attribute("half-end-dash-length-when-closed", Flag(dashes.halfEndDashLengthWhenClosed));
            Attribute("gap-length", Number(dashes.gapLength));
            Attribute("min-gaps", SvgNumbers.FormatInteger(dashes.minGaps));
            Attribute("secondary-middle-gaps", SvgNumbers.FormatInteger(dashes.secondaryMiddleGaps));
            Attribute("secondary-middle-length", Number(dashes.secondaryMiddleLength));
            Attribute("secondary-end-gaps", SvgNumbers.FormatInteger(dashes.secondaryEndGaps));
            Attribute("secondary-end-length", Number(dashes.secondaryEndLength));
            Attribute("spacing-method", Name(dashes.spacingMethod));
            EndEmpty();
        }

        // Write the record of the double line of a line, with the dashes of the double line.
        // doubleLines: the double line.
        private void WriteDoubleLineInfo(LineSymDef.DoubleLineInfo doubleLines)
        {
            Begin("double-line-info");
            ColorAttribute("double-fill-color", doubleLines.doubleFillColor);
            ColorAttribute("double-left-color", doubleLines.doubleLeftColor);
            ColorAttribute("double-right-color", doubleLines.doubleRightColor);
            Attribute("double-thick", Number(doubleLines.doubleThick));
            Attribute("double-left-width", Number(doubleLines.doubleLeftWidth));
            Attribute("double-right-width", Number(doubleLines.doubleRightWidth));
            Attribute("double-fill-dashed", Flag(doubleLines.doubleFillDashed));
            Attribute("double-left-dashed", Flag(doubleLines.doubleLeftDashed));
            Attribute("double-right-dashed", Flag(doubleLines.doubleRightDashed));
            if (doubleLines.doubleDashes.Equals(default(LineSymDef.DashInfo))) {
                EndEmpty();
                return;
            }

            EndStart();
            WriteDashInfo(doubleLines.doubleDashes);
            End("double-line-info");
        }

        // Write the record of the glyphs along a line at one kind of location, with the glyph.
        // glyphInfo: the glyphs.
        private void WriteGlyphInfo(LineSymDef.GlyphInfo glyphInfo)
        {
            Begin("glyph-info");
            Attribute("location", Name(glyphInfo.location));
            Attribute("distance", Number(glyphInfo.distance));
            Attribute("first-distance", Number(glyphInfo.firstDistance));
            Attribute("last-distance", Number(glyphInfo.lastDistance));
            Attribute("minimum", SvgNumbers.FormatInteger(glyphInfo.minimum));
            Attribute("number", SvgNumbers.FormatInteger(glyphInfo.number));
            Attribute("spacing", Number(glyphInfo.spacing));
            Attribute("offset", Number(glyphInfo.offset));
            Attribute("decrease-limit", Number(glyphInfo.decreaseLimit));
            Attribute("decrease-both-ends", Flag(glyphInfo.decreaseBothEnds));
            Attribute("no-scale-at-corners", Flag(glyphInfo.noScaleAtCorners));
            Attribute("spacing-method", Name(glyphInfo.spacingMethod));
            EndStart();
            WriteGlyph(glyphInfo.glyph);
            End("glyph-info");
        }

        // Write the components of a combination, and end its record: a component in the list of the map by its number,
        // and another as a record of its own within the component.
        // components: the component definitions.
        private void WriteComponents(IEnumerable<SymDef> components)
        {
            EndStart();
            foreach (SymDef component in components) {
                Begin("component");
                if (SymdefReference("symdef", component)) {
                    EndEmpty();
                    continue;
                }
                EndStart();
                WriteSymdef(component, 0);
                End("component");
            }
            End("symdef");
        }

        // Write the fields of an area symbol definition, and end its record: the fill, the border, the hatchings and the
        // area patterns.
        // symdef: the symbol definition.
        private void WriteAreaSymdef(AreaSymDef symdef)
        {
            ColorAttribute("fill-color", symdef.FillColor);
            LineSymDef border = symdef.BorderSymdef;
            bool borderOfItsOwn = border != null && !SymdefReference("border-symdef", border);
            ICollection<AreaSymDef.HatchInfo> hatchings = symdef.GetHatchings();
            ICollection<AreaSymDef.PatternInfo> patterns = symdef.GetPatterns();
            if (!borderOfItsOwn && hatchings.Count == 0 && patterns.Count == 0) {
                EndEmpty();
                return;
            }

            EndStart();
            if (borderOfItsOwn) {
                Begin("border-symdef");
                EndStart();
                WriteSymdef(border, 0);
                End("border-symdef");
            }
            foreach (AreaSymDef.HatchInfo hatching in hatchings) {
                Begin("hatch-info");
                ColorAttribute("hatch-color", hatching.hatchColor);
                Attribute("hatch-width", Number(hatching.hatchWidth));
                Attribute("hatch-spacing", Number(hatching.hatchSpacing));
                Attribute("hatch-offset", Number(hatching.hatchOffset));
                Attribute("hatch-angle", Number(hatching.hatchAngle));
                Attribute("hatch-rotate-mode", Name(hatching.hatchRotateMode));
                EndEmpty();
            }
            foreach (AreaSymDef.PatternInfo pattern in patterns) {
                Begin("pattern-info");
                Attribute("offset-rows", Flag(pattern.offsetRows));
                Attribute("pattern-width", Number(pattern.patternWidth));
                Attribute("pattern-height", Number(pattern.patternHeight));
                Attribute("pattern-angle", Number(pattern.patternAngle));
                Attribute("pattern-offset-x", Number(pattern.patternOffsetX));
                Attribute("pattern-offset-y", Number(pattern.patternOffsetY));
                Attribute("pattern-rotate-mode", Name(pattern.patternRotateMode));
                Attribute("pattern-fill-mode", Name(pattern.patternFillMode));
                Attribute("irregular", Flag(pattern.irregular));
                Attribute("irregular-var-x", Number(pattern.irregularVarX));
                Attribute("irregular-var-y", Number(pattern.irregularVarY));
                Attribute("irregular-min-dist", Number(pattern.irregularMinDist));
                if (pattern.patternGlyph == null) {
                    EndEmpty();
                    continue;
                }
                EndStart();
                WriteGlyph(pattern.patternGlyph);
                End("pattern-info");
            }
            End("symdef");
        }

        // Write the fields of a text symbol definition, and end its record: the kind of symbol it prefers, its center
        // point, its font and its paragraphs, its framing and its underlining.
        // symdef: the symbol definition.
        private void WriteTextSymdef(TextSymDef symdef)
        {
            Attribute("preferred-symbol-kind", Name(symdef.SymbolKind));
            PointSymDef centerPoint = symdef.CenterPointSymdef;
            bool centerPointOfItsOwn = centerPoint != null && !SymdefReference("center-point-symdef", centerPoint);
            if (symdef.FontName != null)
                Attribute("font-name", symdef.FontName);
            Attribute("font-size", Number(symdef.FontEmHeight));
            if (symdef.TextEffects != TextEffects.Regular)
                Attribute("effects", Effects(symdef.TextEffects));
            ColorAttribute("font-color", symdef.FontColor);
            Attribute("line-spacing", Number(symdef.LineSpacing));
            Attribute("para-spacing", Number(symdef.ParaSpacing));
            Attribute("first-indent", Number(symdef.FirstIndent));
            Attribute("rest-indent", Number(symdef.RestIndent));
            if (symdef.Tabs != null)
                Attribute("tabs", Numbers(symdef.Tabs));
            Attribute("char-spacing", Number(symdef.CharSpacing));
            Attribute("word-spacing", Number(symdef.WordSpacing));
            Attribute("default-horiz-align", Name(symdef.FontAlignment));
            Attribute("default-vert-align", Name(symdef.VertAlignment));

            TextSymDef.Framing framing = symdef.FramingInfo;
            bool hasFraming = !framing.Equals(default(TextSymDef.Framing));
            TextSymDef.Underlining underline = symdef.Underline;
            bool hasUnderline = underline != null && (underline.underlineOn || underline.underlineColor != null ||
                                                       underline.underlineWidth != 0 || underline.underlineDistance != 0);
            if (!centerPointOfItsOwn && !hasFraming && !hasUnderline) {
                EndEmpty();
                return;
            }

            EndStart();
            if (centerPointOfItsOwn) {
                Begin("center-point-symdef");
                EndStart();
                WriteSymdef(centerPoint, 0);
                End("center-point-symdef");
            }
            if (hasFraming) {
                Begin("framing");
                Attribute("framing-style", Name(framing.framingStyle));
                ColorAttribute("framing-color", framing.framingColor);
                Attribute("line-width", Number(framing.lineWidth));
                Attribute("line-style", Name(framing.lineStyle));
                Attribute("shadow-x", Number(framing.shadowX));
                Attribute("shadow-y", Number(framing.shadowY));
                Attribute("rect-border-left", Number(framing.rectBorderLeft));
                Attribute("rect-border-top", Number(framing.rectBorderTop));
                Attribute("rect-border-right", Number(framing.rectBorderRight));
                Attribute("rect-border-bottom", Number(framing.rectBorderBottom));
                EndEmpty();
            }
            if (hasUnderline) {
                Begin("underlining");
                Attribute("underline-on", Flag(underline.underlineOn));
                ColorAttribute("underline-color", underline.underlineColor);
                Attribute("underline-width", Number(underline.underlineWidth));
                Attribute("underline-distance", Number(underline.underlineDistance));
                EndEmpty();
            }
            End("symdef");
        }

        // Write the fields of a rectangle symbol definition, and end its record: its line, its corners and its grid.
        // symdef: the symbol definition.
        private void WriteRectangleSymdef(RectangleSymDef symdef)
        {
            ColorAttribute("line-color", symdef.LineColor);
            Attribute("thickness", Number(symdef.LineThickness));
            Attribute("corner-radius", Number(symdef.CornerRadius));
            Attribute("grid-flags", SvgNumbers.FormatInteger(symdef.GridFlags));
            Attribute("cell-width", Number(symdef.CellWidth));
            Attribute("cell-height", Number(symdef.CellHeight));
            Attribute("text-size", Number(symdef.TextSize));
            Attribute("unnumbered-cells", SvgNumbers.FormatInteger(symdef.UnnumberedCells));
            if (symdef.UnnnumberedText != null)
                Attribute("unnumbered-text", symdef.UnnnumberedText);
            EndEmpty();
        }

        // Write the record of a glyph, with its parts in their order.
        // glyph: the glyph.
        private void WriteGlyph(Glyph glyph)
        {
            Glyph.GlyphPart[] parts = glyph.GetParts();
            Begin("glyph");
            if (parts.Length == 0) {
                EndEmpty();
                return;
            }

            EndStart();
            foreach (Glyph.GlyphPart part in parts) {
                Begin("glyph-part");
                Attribute("kind", Name(part.kind));
                ColorAttribute("color", part.color);
                switch (part.kind) {
                    case GlyphPartKind.Line:
                        Attribute("line-width", Number(part.lineWidth));
                        Attribute("line-cap", Name(part.lineCap));
                        Attribute("line-join", Name(part.lineJoin));
                        PathAttributes(part.path);
                        EndEmpty();
                        break;

                    case GlyphPartKind.Area:
                        PathAttributes(part.areaPath.MainPath);
                        if (part.areaPath.Holes == null) {
                            EndEmpty();
                            break;
                        }
                        EndStart();
                        foreach (SymPath hole in part.areaPath.Holes) {
                            Begin("hole");
                            PathAttributes(hole);
                            EndEmpty();
                        }
                        End("glyph-part");
                        break;

                    case GlyphPartKind.Circle:
                        Attribute("point", Point(part.point));
                        Attribute("line-width", Number(part.lineWidth));
                        Attribute("circle-diam", Number(part.circleDiam));
                        EndEmpty();
                        break;

                    case GlyphPartKind.FilledCircle:
                        Attribute("point", Point(part.point));
                        Attribute("circle-diam", Number(part.circleDiam));
                        EndEmpty();
                        break;

                    default:
                        throw new InvalidOperationException("MapContentWriter: a glyph part of an unknown kind.");
                }
            }
            End("glyph");
        }

        // Write the record of a symbol: its symbol key, the number of its symbol definition, its kind and the fields of its
        // kind.
        // symbol: the symbol.
        private void WriteSymbol(Symbol symbol)
        {
            Begin("symbol");
            if (symbol.Key != null)
                Attribute("key", symbol.Key.Text);
            int number;
            if (numbersOfSymdefs.TryGetValue(symbol.Definition, out number))
                Attribute("symdef", SvgNumbers.FormatInteger(number));
            Attribute("kind", KindOfSymbol(symbol));

            if (symbol is PointSymbol) {
                PointSymbol point = (PointSymbol)symbol;
                Attribute("location", Point(point.Location));
                if (point.Rotation != 0)
                    Attribute("rotation", Number(point.Rotation));
                if (point.Gaps != null)
                    Attribute("gaps", Numbers(point.Gaps));
                EndEmpty();
            }
            else if (symbol is LineTextSymbol) {
                LineTextSymbol lineText = (LineTextSymbol)symbol;
                PathAttributes(lineText.Path);
                if (lineText.Text != null)
                    Attribute("text", lineText.Text);
                AlignmentAttributes(lineText.HorizontalAlignment, lineText.VerticalAlignment);
                EndEmpty();
            }
            else if (symbol is LineSymbol) {
                PathAttributes(((LineSymbol)symbol).Path);
                EndEmpty();
            }
            else if (symbol is AreaSymbol) {
                AreaSymbol area = (AreaSymbol)symbol;
                PathAttributes(area.Path.MainPath);
                if (area.Angle != 0)
                    Attribute("angle", Number(area.Angle));
                if (area.RotationCenter.X != 0 || area.RotationCenter.Y != 0)
                    Attribute("rotation-center", Point(area.RotationCenter));
                EndWithHoles(area);
            }
            else if (symbol is TextSymbol) {
                TextSymbol textSymbol = (TextSymbol)symbol;
                Attribute("location", Point(textSymbol.Location));
                if (textSymbol.Rotation != 0)
                    Attribute("rotation", Number(textSymbol.Rotation));
                if (textSymbol.Width != 0)
                    Attribute("width", Number(textSymbol.Width));
                AlignmentAttributes(textSymbol.HorizontalAlignment, textSymbol.VerticalAlignment);
                EndWithTextLines(textSymbol.Text);
            }
            else if (symbol is GraphicsAreaSymbol) {
                GraphicsAreaSymbol area = (GraphicsAreaSymbol)symbol;
                PathAttributes(area.Path.MainPath);
                ColorAttribute("fill-color", area.FillColor);
                EndWithHoles(area);
            }
            else if (symbol is GraphicsLineSymbol) {
                GraphicsLineSymbol line = (GraphicsLineSymbol)symbol;
                PathAttributes(line.Path);
                ColorAttribute("line-color", line.LineColor);
                Attribute("thickness", Number(line.Thickness));
                Attribute("line-join", Name(line.LineJoinMode));
                Attribute("line-cap", Name(line.LineCapMode));
                EndEmpty();
            }
            else if (symbol is ImageAreaSymbol) {
                ImageAreaSymbol area = (ImageAreaSymbol)symbol;
                PathAttributes(area.Path.MainPath);
                Attribute("fill-color", Cmyk(area.FillColor));
                VisibilityAttributes(area);
                EndWithHoles(area);
            }
            else if (symbol is ImageLineSymbol) {
                ImageLineSymbol line = (ImageLineSymbol)symbol;
                PathAttributes(line.Path);
                Attribute("line-color", Cmyk(line.LineColor));
                Attribute("thickness", Number(line.Thickness));
                Attribute("line-join", Name(line.LineJoinMode));
                Attribute("line-cap", Name(line.LineCapMode));
                VisibilityAttributes(line);
                EndEmpty();
            }
            else if (symbol is ImageTextSymbol) {
                ImageTextSymbol imageText = (ImageTextSymbol)symbol;
                Attribute("text-color", Cmyk(imageText.TextColor));
                if (imageText.FontName != null)
                    Attribute("font-name", imageText.FontName);
                Attribute("font-size", Number(imageText.FontSize));
                Attribute("location", Point(imageText.Location));
                if (imageText.Rotation != 0)
                    Attribute("rotation", Number(imageText.Rotation));
                if (imageText.Width != 0)
                    Attribute("width", Number(imageText.Width));
                VisibilityAttributes(imageText);
                EndWithTextLines(imageText.Text);
            }
            else if (symbol is ImageBitmapSymbol) {
                ImageBitmapSymbol bitmap = (ImageBitmapSymbol)symbol;
                if (bitmap.FileName != null)
                    Attribute("file-name", Util.FileNameWithoutFolder(bitmap.FileName));
                Attribute("location", Point(bitmap.Location));
                Attribute("mm-per-pix-x", Number(bitmap.MmPerPixX));
                Attribute("mm-per-pix-y", Number(bitmap.MmPerPixY));
                VisibilityAttributes(bitmap);
                if (bitmap.EmbeddedData == null) {
                    EndEmpty();
                    return;
                }
                EndStart();
                Begin("embedded-data");
                text.Append('>').Append(Convert.ToBase64String(bitmap.EmbeddedData));
                End("embedded-data");
                End("symbol");
            }
            else if (symbol is RectangleSymbol) {
                RectangleSymbol rectangle = (RectangleSymbol)symbol;
                Attribute("location", Point(rectangle.Location));
                Attribute("size", Number(rectangle.Size.Width) + "," + Number(rectangle.Size.Height));
                if (rectangle.Rotation != 0)
                    Attribute("rotation", Number(rectangle.Rotation));
                EndEmpty();
            }
            else
                throw new InvalidOperationException(string.Format("MapContentWriter: the kind of the symbol '{0}' has no record.", symbol.GetType().Name));
        }

        // The kind of a symbol: the name of its class without "Symbol", in lowercase with hyphens.
        // symbol: the symbol.
        private static string KindOfSymbol(Symbol symbol)
        {
            string className = symbol.GetType().Name;
            if (className.EndsWith("Symbol", StringComparison.Ordinal))
                className = className.Substring(0, className.Length - "Symbol".Length);
            return Kebab(className);
        }

        // Write the alignments of a text, where they are not the defaults of its symbol definition.
        // horizontal: the horizontal alignment.
        // vertical: the vertical alignment.
        private void AlignmentAttributes(TextSymDefHorizAlignment horizontal, TextSymDefVertAlignment vertical)
        {
            if (horizontal != TextSymDefHorizAlignment.Default)
                Attribute("horizontal-alignment", Name(horizontal));
            if (vertical != TextSymDefVertAlignment.Default)
                Attribute("vertical-alignment", Name(vertical));
        }

        // Write whether an object of the image layer or of the layout layer is visible, and its place in the order of
        // the drawing, where they are not the defaults.
        // symbol: the object.
        private void VisibilityAttributes(Symbol symbol)
        {
            if (!symbol.IsVisible)
                Attribute("is-visible", Flag(false));
            if (symbol.SortOrder != 0)
                Attribute("sort-order", SvgNumbers.FormatInteger(symbol.SortOrder));
        }

        // End the record of an area: with the record of each hole, its symbol key and its path, or as an empty element
        // when it has none.
        // area: the area.
        private void EndWithHoles(AreaLikeSymbol area)
        {
            if (area.HoleCount == 0) {
                EndEmpty();
                return;
            }

            EndStart();
            for (int index = 0; index < area.HoleCount; ++index) {
                HoleSymbol hole = area.GetHole(index);
                Begin("hole");
                if (hole.Key != null)
                    Attribute("key", hole.Key.Text);
                PathAttributes(hole.HolePath);
                EndEmpty();
            }
            End("symbol");
        }

        // End the record of a text: with an element for each of its lines, whose attribute holds the line, so that a
        // line of spaces stays as it is.
        // lines: the lines of the text.
        private void EndWithTextLines(string[] lines)
        {
            if (lines == null || lines.Length == 0) {
                EndEmpty();
                return;
            }

            EndStart();
            foreach (string line in lines) {
                Begin("text-line");
                Attribute("text", line ?? "");
                EndEmpty();
            }
            End("symbol");
        }

        // Write the record of a template: the name of its file without the folder, its placement, whether it is visible
        // and above the map, and the record of its map when the vector file draws the template as a map of its own.
        // template: the template.
        // index: its index in the templates of the map.
        private void WriteTemplate(TemplateInfo template, int index)
        {
            Begin("template");
            if (template.absoluteFileName != null)
                Attribute("file-name", Util.FileNameWithoutFolder(template.absoluteFileName));
            Attribute("center-point", Point(template.centerPoint));
            Attribute("dpi", Number(template.dpi));
            Attribute("angle", Number(template.angle));
            Attribute("scale-x", Number(template.scaleX));
            Attribute("scale-y", Number(template.scaleY));
            Attribute("shear-angle", Number(template.shearAngle));
            Attribute("visible", Flag(template.visible));
            Attribute("draw-above-map", Flag(template.drawAboveMap));
            if (recordNumberOfMapKey != null) {
                object key = map.GetLoadedTemplateKey(index);
                int number = key == null ? 0 : recordNumberOfMapKey(key);
                if (number > 0)
                    Attribute("map", SvgNumbers.FormatInteger(number));
            }
            EndEmpty();
        }

        // Write the attributes of a path: its points, the kinds of its points, its start and stop flags where it has
        // them, and whether its last point was added to close it.
        // path: the path.
        private void PathAttributes(SymPath path)
        {
            PointF[] points = path.Points;
            StringBuilder pointsText = new StringBuilder();
            for (int index = 0; index < points.Length; ++index) {
                if (index > 0)
                    pointsText.Append(' ');
                pointsText.Append(Point(points[index]));
            }
            Attribute("points", pointsText.ToString());

            PointKind[] kinds = path.PointKinds;
            char[] letters = new char[kinds.Length];
            for (int index = 0; index < kinds.Length; ++index)
                letters[index] = PointKindLetters[(int)kinds[index]];
            Attribute("kinds", new string(letters));

            byte[] flags = path.StartStopFlags;
            if (flags != null) {
                StringBuilder flagsText = new StringBuilder();
                for (int index = 0; index < flags.Length; ++index) {
                    if (index > 0)
                        flagsText.Append(' ');
                    flagsText.Append(SvgNumbers.FormatInteger(flags[index]));
                }
                Attribute("start-stop-flags", flagsText.ToString());
            }
            if (path.LastPointSynthesized)
                Attribute("last-point-synthesized", Flag(true));
        }

        // Write a reference to a symbol definition in the list of the map by its number, when it is in the list.
        // name: the name of the attribute.
        // symdef: the symbol definition.
        // Returns whether the symbol definition is in the list of the map and the reference was written.
        private bool SymdefReference(string name, SymDef symdef)
        {
            int number;
            if (!numbersOfSymdefs.TryGetValue(symdef, out number))
                return false;
            Attribute(name, SvgNumbers.FormatInteger(number));
            return true;
        }

        // Write a reference to a palette color of the map by its position, unless there is no palette color.
        // name: the name of the attribute.
        // color: the palette color, or null.
        private void ColorAttribute(string name, SymColor color)
        {
            if (color == null)
                return;

            int position;
            if (!positionsOfColors.TryGetValue(color, out position))
                throw new InvalidOperationException(string.Format("MapContentWriter: the color '{0}' is not in the color table of the map.", color.Name));
            Attribute(name, SvgNumbers.FormatInteger(position));
        }

        // Begin an element of the namespace of the records.
        // name: the name of the element without the prefix.
        private void Begin(string name)
        {
            text.Append('<').Append(Prefix).Append(name);
        }

        // Write an attribute of the element that is open.
        // name: the name of the attribute.
        // value: its value, which is escaped.
        private void Attribute(string name, string value)
        {
            text.Append(' ').Append(name).Append("=\"").Append(EscapeAttribute(value)).Append('"');
        }

        // End the start tag of the element that is open, which has children.
        private void EndStart()
        {
            text.Append(">\n");
        }

        // End the element that is open as an empty element.
        private void EndEmpty()
        {
            text.Append("/>\n");
        }

        // Write the end tag of an element.
        // name: the name of the element without the prefix.
        private void End(string name)
        {
            text.Append("</").Append(Prefix).Append(name).Append(">\n");
        }

        // A single-precision value with the fewest decimals that give it back.
        // value: the value.
        private static string Number(float value)
        {
            return SvgNumbers.FormatShortest(value);
        }

        // A double-precision value with the fewest decimals that give it back.
        // value: the value.
        private static string Number(double value)
        {
            return SvgNumbers.FormatShortestDouble(value);
        }

        // Values separated by spaces.
        // values: the values.
        private static string Numbers(float[] values)
        {
            StringBuilder numbers = new StringBuilder();
            for (int index = 0; index < values.Length; ++index) {
                if (index > 0)
                    numbers.Append(' ');
                numbers.Append(Number(values[index]));
            }
            return numbers.ToString();
        }

        // A point: its coordinates, separated by a comma.
        // point: the point.
        private static string Point(PointF point)
        {
            return Number(point.X) + "," + Number(point.Y);
        }

        // A CMYK color: its four components, separated by commas, as the table of the drawn palette colors writes them.
        // color: the color.
        private static string Cmyk(CmykColor color)
        {
            return Number(color.Cyan) + "," + Number(color.Magenta) + "," + Number(color.Yellow) + "," + Number(color.Black);
        }

        // A truth value: 1 or 0.
        // value: the value.
        private static string Flag(bool value)
        {
            return value ? "1" : "0";
        }

        // The value of an enumeration: the name of the value in lowercase with hyphens.
        // value: the value.
        private static string Name(Enum value)
        {
            return Kebab(value.ToString());
        }

        // The effects of a font: the names of its effects, in lowercase, separated by spaces.
        // effects: the effects.
        private static string Effects(TextEffects effects)
        {
            List<string> names = new List<string>();
            foreach (TextEffects effect in new TextEffects[] { TextEffects.Bold, TextEffects.Italic, TextEffects.Underline, TextEffects.Strikeout }) {
                if ((effects & effect) != 0)
                    names.Add(Name(effect));
            }
            return string.Join(" ", names);
        }

        // A name in the form of the code, for example a class, a field or a value of an enumeration, in lowercase with a
        // hyphen before each word that began with a capital letter: SpacedOffset is spaced-offset.
        // name: the name.
        public static string Kebab(string name)
        {
            StringBuilder kebab = new StringBuilder();
            for (int index = 0; index < name.Length; ++index) {
                char character = name[index];
                if (char.IsUpper(character)) {
                    if (index > 0 && !char.IsUpper(name[index - 1]))
                        kebab.Append('-');
                    else if (index > 0 && index + 1 < name.Length && char.IsLower(name[index + 1]))
                        kebab.Append('-');
                    kebab.Append(char.ToLowerInvariant(character));
                }
                else
                    kebab.Append(character);
            }
            return kebab.ToString();
        }

        // Escape text for the value of an attribute, so that a reader gets it back as it is: the characters of the
        // markup, and the white space that a reader of XML would turn into spaces in an attribute.
        // value: the text.
        internal static string EscapeAttribute(string value)
        {
            StringBuilder escaped = new StringBuilder(value.Length);
            foreach (char character in value) {
                switch (character) {
                    case '&': escaped.Append("&amp;"); break;
                    case '<': escaped.Append("&lt;"); break;
                    case '>': escaped.Append("&gt;"); break;
                    case '"': escaped.Append("&quot;"); break;
                    case '\t': escaped.Append("&#9;"); break;
                    case '\n': escaped.Append("&#10;"); break;
                    case '\r': escaped.Append("&#13;"); break;
                    default: escaped.Append(character); break;
                }
            }
            return escaped.ToString();
        }
    }
}
