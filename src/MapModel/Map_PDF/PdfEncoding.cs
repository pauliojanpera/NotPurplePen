using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

using Map_SkiaStd;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;
using PurplePen.Graphics2D;
using SkiaSharp;

using PointF = System.Drawing.PointF;
using RectangleF = System.Drawing.RectangleF;
using SizeF = System.Drawing.SizeF;

namespace PurplePen.MapModel
{
    // The PDF encoding: it writes the transparency groups of the palette colors that pass 2 makes (Map.Draw) on the page of
    // a PDF graphics target (Pdf_GraphicsTarget), where the target draws now. It writes PDF operators and objects in the
    // coordinates of the map:
    // - The transparency group of a palette color is a form XObject with a transparency group dictionary, which the page
    //   paints once with a graphics state that gives its blend mode B (/BM) and its opacity α (/ca and /CA).
    // - A clipping object at the resolution of the drawing is a path with its fill rule or its pen, or a text in the fonts
    //   of the target. A run of dashes is one path with the dash pattern of its pen. The dashes of a run on an offset path,
    //   whose pattern measures the base path, and those of a pattern with a dash of length 0 are expanded.
    // - The shared shapes of a glyph are a form XObject without a color, which each placement and each pose of a repeated
    //   placement paints.
    // - A hatching or a regular area pattern is an uncolored tiling pattern when the group uses pattern brushes, and the
    //   union of an area cluster is filled with it once. Otherwise the expansion of the coverage prototype is written
    //   within the clip of the union.
    // The drawn objects of a map that has begun on the target refer to its record in the embedded document of the file
    // (VectorFileDocument) by marked content (PdfContentStream.BeginReferences).
    //
    // In the rendering mode PaletteColorOrder, the color of a group is a color of the color model of the document. In the
    // rendering mode Colorants, it is a color of the color space of the colorants of its ink: Separation for one colorant,
    // and DeviceN for several. A device without a colorant shows its CMYK appearance, or that of the ink when the ink has one
    // of its own. The colorants composite in CMYK, so a document in RGB has each mode in the palette color order.
    //
    // A colorant that the color of a group does not name stays as it is below the group. With B = Normal, the group
    // overprints, and it is not isolated, as the colorants that an isolated group does not paint have the share 0 in it,
    // which Normal sets. With Darken and Multiply, the share 0 leaves the colorant as it is, so the group is isolated and
    // does not overprint: the group would blend a colorant of its backdrop with itself. A group with the knockout erases
    // the colorants that its color does not name: it is isolated and does not overprint (ISO 32000-1, 11.7.4).
    //
    // The objects that the groups refer to are shared in the document (PdfSharedObjects).
    public sealed class PdfEncoding : IPaletteStackEncoding
    {
        // The width of the margin around the bounds of a form XObject, in millimetres, so that its bounding box does not cut
        // what a reader draws at the bounds.
        private const float BoundsMargin = 0.5F;

        // The least size of the cell of an area pattern, in millimetres, and the most cells of its pattern tile along one side of
        // it. A reader can draw the cell as a bitmap of whole pixels, whose rounding is smaller in a large cell, and it draws the
        // elements of one cell as one path.
        private const float LeastPatternCellSize = 5;
        private const int MostTilesAcrossPatternCell = 16;

        // The most entries of the table of a tint transformation, which are few unless an ink has several uneven shares.
        private const int MostEntriesOfTintTable = 20000;

        private readonly Pdf_GraphicsTarget target;
        private readonly PdfSharedObjects sharedObjects;
        private readonly Dictionary<(string, float, TextEffects), SkiaFont> fonts = new Dictionary<(string, float, TextEffects), SkiaFont>();

        // Make the encoding of a PDF graphics target.
        // target: the graphics target, on whose page the encoding writes.
        // sharedObjects: the shared objects of the document of the page.
        internal PdfEncoding(Pdf_GraphicsTarget target, PdfSharedObjects sharedObjects)
        {
            this.target = target;
            this.sharedObjects = sharedObjects;
        }

        // Write the transparency group of a palette color on the page. A group that draws nothing is left out.
        // group: the transparency group.
        public void WriteTransparencyGroup(TransparencyGroup group)
        {
            if (group == null)
                throw new ArgumentNullException(nameof(group));

            GroupColor color = new GroupColor(this, group);
            PdfContentStream content = new PdfContentStream();
            if (color.Overprints)
                content.SetGraphicsState(ShareOverprintState());
            color.SetOn(content);
            RectangleF? bounds = WriteCoverages(content, group, color);
            if (!bounds.HasValue)
                return;

            RectangleF boundingBox = RectangleF.Inflate(bounds.Value, BoundsMargin, BoundsMargin);
            PdfNamedObject form = sharedObjects.ShareForm("G", content, boundingBox, (target.DeviceColorSpace, !color.Overprints));
            PdfContentStream page = new PdfContentStream();
            if (target.OpenMap != null)
                page.BeginReferences(('c', group.Color.PositionInColorTable));
            page.Save();
            target.TransformToWorld(page);
            page.SetGraphicsState(target.NameOnPage(ShareGroupState(group)));
            page.Paint(target.NameOnPage(form));
            page.Restore();
            if (target.OpenMap != null)
                page.EndReferences();
            target.WriteOnPage(page);
        }

        // Write the palette color coverages of a transparency group in their order, the pattern of an area cluster once, at
        // its first coverage that the group gives. When the drawing began the map, the coverages refer to its record: the
        // consecutive coverages of one symbol definition to the symbol definition, and each coverage to its symbols, and a
        // pattern to its coverage prototype. Returns the bounds of what is written, or null when it is nothing.
        // content: the content stream of the group.
        // group: the transparency group.
        // color: the color of the group.
        private RectangleF? WriteCoverages(PdfContentStream content, TransparencyGroup group, GroupColor color)
        {
            RectangleF? bounds = null;
            HashSet<AreaCluster> writtenClusters = new HashSet<AreaCluster>();
            SymDef referredSymdef = null;
            foreach (SymbolCoverage coverage in group.SymbolCoverages) {
                AreaCluster cluster = group.GetAreaCluster(coverage);
                IReadOnlyList<ClippingObject> clippingObjects = (cluster == null) ? coverage.GetClippingObjects(group.Resolution) : null;
                if ((cluster != null) ? !writtenClusters.Add(cluster) : clippingObjects.Count == 0)
                    continue;

                if (target.OpenMap != null)
                    BeginReferences(content, group, coverage, cluster, ref referredSymdef);
                if (cluster != null)
                    WritePatternFill(content, group, color, cluster);
                else
                    WriteClippingObjects(content, clippingObjects);
                if (target.OpenMap != null)
                    content.EndReferences();

                RectangleF written = (cluster != null) ? cluster.Bounds : ClippingObject.GetBoundsOf(clippingObjects);
                bounds = bounds.HasValue ? RectangleF.Union(bounds.Value, written) : written;
            }
            if (referredSymdef != null)
                content.EndReferences();
            return bounds;
        }

        // Begin the references of a palette color coverage, or of the pattern of an area cluster, to the record of the map,
        // after those of its symbol definition when it is not that of the coverage before it.
        // content: the content stream of the group.
        // group: the transparency group.
        // coverage: the palette color coverage.
        // cluster: the area cluster, or null.
        // referredSymdef: the symbol definition to which the content stream refers now, or null.
        private void BeginReferences(PdfContentStream content, TransparencyGroup group, SymbolCoverage coverage, AreaCluster cluster, ref SymDef referredSymdef)
        {
            SymDef symdef = coverage.Symbol.Definition;
            IReadOnlyList<SymbolCoverage> coverages = (cluster != null) ? cluster.SymbolCoverages : new SymbolCoverage[] { coverage };
            string[] symbolKeys = coverages.Select(written => written.Symbol.Key.Text).ToArray();
            int numberOfSymdef = target.OpenMap.RecordCoverage(group.Color, symdef, symbolKeys).Number;
            if (symdef != referredSymdef) {
                if (referredSymdef != null)
                    content.EndReferences();
                content.BeginReferences(('s', numberOfSymdef));
                referredSymdef = symdef;
            }

            string joinedKeys = string.Join(" ", symbolKeys);
            if (cluster != null)
                content.BeginReferences(('k', joinedKeys), ('g', coverage.Prototype.GetPlaceIn(symdef)));
            else
                content.BeginReferences(('k', joinedKeys));
        }

        // Write the pattern of an area cluster in the union of its areas: as a fill with a tiling pattern when the group uses
        // pattern brushes and the coverage prototype repeats a cell, and otherwise as the expansion of the coverage prototype
        // within the clip of the union.
        // content: the content stream of the group.
        // group: the transparency group.
        // color: the color of the group.
        // cluster: the area cluster.
        private void WritePatternFill(PdfContentStream content, TransparencyGroup group, GroupColor color, AreaCluster cluster)
        {
            FilledShape union = (FilledShape)cluster.Union;
            SymbolCoverage coverage = cluster.SymbolCoverages[0];
            content.Save();
            content.AppendPath(((PathShape)union.Shape).Parts);
            if (group.UsePatternBrushes && coverage.Prototype.HasPatternCell) {
                color.SetPatternOn(content, SharePattern(cluster.PaletteCutter, coverage, color.Overprints));
                content.Fill(union.FillRule);
            }
            else {
                content.Clip(union.FillRule);
                WriteClippingObjects(content, coverage.ExpandPrototype(cluster.Bounds));
            }
            content.Restore();
        }

        // The tiling pattern of a palette cutter, whose matrix is the transformation M of the first palette color coverage of
        // the palette cutter that refers to it, as those of the others differ from it by symmetries of the coverage
        // prototype. The cell of a hatching is its line y = 0 across all the areas of the palette cutter, so that no cells join
        // within an area. The cell of an area pattern has several cells of its pattern tile, which includes the offset of the
        // area pattern. What a cell draws can go beyond the cell: the bounding box holds it whole, and the cells overlap. The
        // cell sets its overprint itself, as it does not inherit the one that the content stream around it sets (ISO 32000-1,
        // 8.7.3.1).
        // cutter: the palette cutter.
        // coverage: the palette color coverage.
        // overprints: whether the pattern overprints.
        private PdfNamedObject SharePattern(PaletteCutter cutter, SymbolCoverage coverage, bool overprints)
        {
            return sharedObjects.Share("/Pattern", "P", (cutter, overprints), () => {
                PdfContentStream content = new PdfContentStream();
                if (overprints)
                    content.SetGraphicsState(ShareOverprintState());

                Matrix matrix = coverage.Transformation;
                RectangleF cell, drawn;
                HatchingPrototype hatching = coverage.Prototype as HatchingPrototype;
                if (hatching != null) {
                    RectangleF areas;
                    using (Matrix toPrototype = matrix.Clone()) {
                        toPrototype.Invert();
                        areas = cutter.SymbolCoverages.Select(covered => Geometry.TransformRectangle(toPrototype, covered.Symbol.BoundingBox)).Aggregate(RectangleF.Union);
                        areas.Inflate(BoundsMargin, BoundsMargin);
                    }
                    cell = new RectangleF(areas.Left, -hatching.Hatching.hatchSpacing / 2, areas.Width, hatching.Hatching.hatchSpacing);
                    drawn = new RectangleF(areas.Left, -hatching.Hatching.hatchWidth / 2, areas.Width, hatching.Hatching.hatchWidth);
                    content.SetPen(new Stroke(hatching.Hatching.hatchWidth, LineCapMode.Flat, LineJoinMode.Miter, GraphicsUtil.MITER_LIMIT));
                    content.AppendPath(new GraphicsPathPart[] {
                        new GraphicsPathPart(GraphicsPathPartKind.Start, new PointF[] { new PointF(areas.Left, 0) }),
                        new GraphicsPathPart(GraphicsPathPartKind.Lines, new PointF[] { new PointF(areas.Right, 0) })
                    });
                    content.Stroke();
                }
                else {
                    AreaPatternPrototype areaPattern = (AreaPatternPrototype)coverage.Prototype;
                    matrix.Translate(-areaPattern.Pattern.patternOffsetX, -areaPattern.Pattern.patternOffsetY);
                    WritePatternCell(content, areaPattern.Tile, out cell, out drawn);
                }

                PdfDictionary pattern = sharedObjects.MakeStream(content, RectangleF.Inflate(drawn, BoundsMargin, BoundsMargin));
                pattern.Elements.SetName("/Type", "/Pattern");
                pattern.Elements.SetInteger("/PatternType", 1);
                pattern.Elements.SetInteger("/PaintType", 2);
                pattern.Elements.SetInteger("/TilingType", 2);
                pattern.Elements.SetReal("/XStep", cell.Width);
                pattern.Elements.SetReal("/YStep", cell.Height);
                float[] elements = matrix.Elements;
                pattern.Elements["/Matrix"] = sharedObjects.MakeNumbers(elements[0], elements[1], elements[2], elements[3], elements[4], elements[5]);
                return pattern;
            });
        }

        // Write the cell of an area pattern: several cells of its pattern tile, each glyph part of the elements as one path with
        // its shape in each of them. When the copies of a glyph part overlap, the fill rule Alternate would leave the overlaps
        // out, so the cell is then that of the pattern tile.
        // content: the content stream of the cell.
        // tile: the pattern tile.
        // cell: gets the cell.
        // drawn: gets the bounds of what the cell draws.
        private void WritePatternCell(PdfContentStream content, PatternTile tile, out RectangleF cell, out RectangleF drawn)
        {
            SizeF size = tile.Size;
            int columns = 1, rows = 1;
            if (tile.ClippingObjectsOfCell.All(part => (part as FilledShape)?.FillRule != AreaFillMode.Alternate || (part.Bounds.Width <= size.Width && part.Bounds.Height <= size.Height))) {
                columns = (int)Math.Min(MostTilesAcrossPatternCell, Math.Ceiling(LeastPatternCellSize / size.Width));
                rows = (int)Math.Min(MostTilesAcrossPatternCell, Math.Ceiling(LeastPatternCellSize / size.Height));
            }

            foreach (ClippingObject part in tile.ClippingObjectsOfCell) {
                List<Matrix> poses = new List<Matrix>();
                for (int column = 0; column < columns; ++column) {
                    for (int row = 0; row < rows; ++row) {
                        Matrix pose = new Matrix();
                        pose.Translate(column * size.Width, row * size.Height);
                        pose.Multiply(((SinglePlacement)part.Placement).Matrix);
                        poses.Add(pose);
                    }
                }
                WriteShape(content, part, poses);
            }

            drawn = ClippingObject.GetBoundsOf(tile.ClippingObjectsOfCell);
            drawn.Width += (columns - 1) * size.Width;
            drawn.Height += (rows - 1) * size.Height;
            cell = new RectangleF(-size.Width / 2, -size.Height / 2, columns * size.Width, rows * size.Height);
        }

        // Write clipping objects in their order: the shared shapes of a glyph as their form XObject at each pose of their
        // placement, and each other clipping object as its shape at each pose.
        // content: the content stream.
        // clippingObjects: the clipping objects.
        private void WriteClippingObjects(PdfContentStream content, IReadOnlyList<ClippingObject> clippingObjects)
        {
            foreach (PlacedShapes placed in PlacedShapes.Split(clippingObjects)) {
                RepeatedPlacement repeated = placed.Placement as RepeatedPlacement;
                IReadOnlyList<SinglePlacement> placements = (repeated != null) ? repeated.Expand() : new SinglePlacement[] { (SinglePlacement)placed.Placement };
                PdfNamedObject sharedShapes = placed.AreShared ? ShareShapes(placed) : null;
                foreach (SinglePlacement placement in placements) {
                    bool isPlaced = placement.Steps.Count > 0;
                    if (isPlaced) {
                        content.Save();
                        content.Transform(placement.Matrix);
                    }
                    if (sharedShapes != null)
                        content.Paint(sharedShapes);
                    else {
                        foreach (ClippingObject clippingObject in placed.ClippingObjects)
                            WriteShape(content, clippingObject);
                    }
                    if (isPlaced)
                        content.Restore();
                }
            }
        }

        // The form XObject of the shared shapes of a glyph, which takes the color of what paints it.
        // placed: the shared shapes at a placement.
        private PdfNamedObject ShareShapes(PlacedShapes placed)
        {
            return sharedObjects.Share("/XObject", "S", placed, () => {
                PdfContentStream shapes = new PdfContentStream();
                foreach (ClippingObject clippingObject in placed.ClippingObjects)
                    WriteShape(shapes, clippingObject);
                PdfDictionary form = sharedObjects.MakeStream(shapes, RectangleF.Inflate(placed.BoundsOfShapes, BoundsMargin, BoundsMargin));
                form.Elements.SetName("/Type", "/XObject");
                form.Elements.SetName("/Subtype", "/Form");
                return form;
            });
        }

        // Write the shape of a clipping object, filled by its fill rule or stroked with its pen: in its own coordinates, or as one
        // path at several poses, which do not scale the pen.
        // content: the content stream.
        // clippingObject: the clipping object. At several poses, it is no text.
        // poses: the poses, or null for the coordinates of the shape.
        private void WriteShape(PdfContentStream content, ClippingObject clippingObject, IReadOnlyList<Matrix> poses = null)
        {
            TextShape text = clippingObject.Shape as TextShape;
            FilledShape filled = clippingObject as FilledShape;
            if (filled != null) {
                if (text != null) {
                    WriteText(content, text, false);
                    return;
                }
                AppendShape(content, filled.Shape, poses);
                content.Fill(filled.FillRule);
                return;
            }

            StrokedShape stroked = (StrokedShape)clippingObject;
            Stroke stroke = stroked.Stroke;
            if (text != null) {
                content.SetPen(stroke.WithoutDashes());
                WriteText(content, text, true);
            }
            else if (stroke.DashPattern != null && (stroke.HasDashOfNoLength || stroked.Shape is OffsetPathShape)) {
                content.SetPen(stroke.WithoutDashes());
                foreach (StrokedShape dash in stroked.ExpandDashes())
                    AppendShape(content, dash.Shape, poses);
                content.Stroke();
            }
            else {
                content.SetPen(stroke);
                AppendShape(content, stroked.Shape, poses);
                content.Stroke();
            }
        }

        // Append a shape to the current path, in its own coordinates or at several poses.
        // content: the content stream.
        // shape: the shape.
        // poses: the poses, or null for the coordinates of the shape.
        private static void AppendShape(PdfContentStream content, Shape shape, IReadOnlyList<Matrix> poses)
        {
            if (poses == null)
                AppendShape(content, shape);
            else {
                foreach (Matrix pose in poses) {
                    content.PathTransformation = pose;
                    AppendShape(content, shape);
                }
                content.PathTransformation = null;
            }
        }

        // Append a shape to the current path: a path, the offset curve of an offset path, an ellipse or an arc.
        // content: the content stream.
        // shape: the shape.
        private static void AppendShape(PdfContentStream content, Shape shape)
        {
            OffsetPathShape offsetPath = shape as OffsetPathShape;
            PathShape path = (offsetPath != null) ? offsetPath.OffsetCurve : shape as PathShape;
            if (path != null) {
                if (path.Rectangle.HasValue && content.PathTransformation == null)
                    content.AppendRectangle(path.Rectangle.Value);
                else
                    content.AppendPath(path.Parts);
                return;
            }

            EllipseShape ellipse = shape as EllipseShape;
            if (ellipse != null) {
                content.AppendEllipse(ellipse.Center, ellipse.RadiusX, ellipse.RadiusY);
                return;
            }

            ArcShape arc = shape as ArcShape;
            if (arc == null)
                throw new ArgumentException("A shape of a path is a path, an ellipse or an arc.", nameof(shape));
            if (Math.Abs(arc.SweepAngle) >= 360)
                content.AppendEllipse(arc.Center, arc.Radius, arc.Radius);
            else if (arc.SweepAngle != 0)
                content.AppendArc(arc.Center, arc.Radius, arc.Radius, arc.StartAngle, arc.SweepAngle);
        }

        // Write a text run, its glyphs at the positions at which the target draws them. The layout of the text has the Y axis
        // down, and the text run has it up.
        // content: the content stream.
        // text: the text run.
        // isOutline: whether the outlines of the glyphs are stroked with the pen set.
        private void WriteText(PdfContentStream content, TextShape text, bool isOutline)
        {
            SkiaFont font;
            if (!fonts.TryGetValue((text.FontFamily, text.EmHeight, text.Effects), out font)) {
                font = new SkiaFont(text.FontFamily, text.EmHeight, text.Effects);
                fonts.Add((text.FontFamily, text.EmHeight, text.Effects), font);
            }

            GlyphPosition[] positions = font.EnhancedTypeface.GetGlyphPositions(text.Text, new SKPoint(text.UpperLeft.X, -text.UpperLeft.Y), text.EmHeight);
            if (positions.Length == 0)
                return;
            List<(PdfNamedObject, ushort, PointF)> glyphs = new List<(PdfNamedObject, ushort, PointF)>();
            foreach (GlyphPosition position in positions)
                glyphs.Add((ShareFont(position), (ushort)position.GlyphId, new PointF(position.Position.X, -position.Position.Y)));
            content.ShowGlyphs(glyphs, text.EmHeight, isOutline);
        }

        // The font of a glyph, which the document embeds with the glyph.
        // glyph: the glyph, with its typeface and the text that it stands for.
        private PdfNamedObject ShareFont(GlyphPosition glyph)
        {
            int codePoint = string.IsNullOrEmpty(glyph.GlyphText) ? 0 : char.ConvertToUtf32(glyph.GlyphText, 0);
            XFont font = Pdf_GraphicsTarget.XFontFromTypeface(glyph.Typeface, 1);
            PdfObject pdfFont = sharedObjects.Document.Internals.GetFontOfGlyphs(font, new CodePointGlyphIndexPair[] { new CodePointGlyphIndexPair(codePoint, (ushort)glyph.GlyphId) });
            return sharedObjects.Share("/Font", "T", pdfFont, () => pdfFont);
        }

        // The graphics state with which the page paints a transparency group: its blend mode B, and its opacity α with that of
        // its color.
        // group: the transparency group.
        private PdfNamedObject ShareGroupState(TransparencyGroup group)
        {
            string blendMode = (group.BlendMode == ColorBlendMode.Darken) ? "/Darken" : (group.BlendMode == ColorBlendMode.Multiply) ? "/Multiply" : "/Normal";
            double opacity = Math.Max(0, Math.Min(1, group.Opacity * group.ColorValue.Alpha));
            return sharedObjects.Share("/ExtGState", "E", (blendMode, opacity), () => {
                PdfDictionary state = new PdfDictionary(sharedObjects.Document);
                state.Elements.SetName("/Type", "/ExtGState");
                state.Elements.SetName("/BM", blendMode);
                state.Elements.SetReal("/ca", opacity);
                state.Elements.SetReal("/CA", opacity);
                return state;
            });
        }

        // The graphics state with which a color leaves the colorants that it does not name, and in DeviceCMYK those of which
        // it has the share 0 (ISO 32000-1, 8.6.7).
        private PdfNamedObject ShareOverprintState()
        {
            return sharedObjects.Share("/ExtGState", "E", "overprint", () => {
                PdfDictionary state = new PdfDictionary(sharedObjects.Document);
                state.Elements.SetName("/Type", "/ExtGState");
                state.Elements.SetBoolean("/OP", true);
                state.Elements.SetBoolean("/op", true);
                state.Elements.SetInteger("/OPM", 1);
                return state;
            });
        }

        // The color of a transparency group: its components in the device color space of the document, in the rendering mode
        // PaletteColorOrder, or in the color space of the colorants of its ink, in the rendering mode Colorants.
        private sealed class GroupColor
        {
            private readonly PdfEncoding encoding;
            private readonly PdfNamedObject colorSpace;         // The color space of the colorants, or null for that of the device.
            private readonly IReadOnlyList<float> components;

            // Make the color of a transparency group.
            // encoding: the encoding.
            // group: the transparency group.
            public GroupColor(PdfEncoding encoding, TransparencyGroup group)
            {
                this.encoding = encoding;
                if (group.RenderingMode == RenderingMode.Colorants && encoding.target.IsCmyk) {
                    InkComponent[] inkComponents = group.InkComponents.Where(component => !group.KeepsColorantsWithoutShare || !component.Colorant.IsProcessColorant || component.Factor != 0).ToArray();
                    colorSpace = encoding.ShareColorSpace(inkComponents, group.Ink);
                    components = inkComponents.Select(component => component.Factor).ToArray();
                    Overprints = !group.Knockout && group.BlendMode == ColorBlendMode.Normal;
                }
                else {
                    components = encoding.target.GetDeviceComponents(group.ColorValue);
                    Overprints = group.KeepsColorantsWithoutShare && group.BlendMode == ColorBlendMode.Normal && encoding.target.IsCmyk;
                }
            }

            // Whether the color leaves the colorants that it does not name by overprinting.
            public bool Overprints { get; }

            // Set the color of the fills and the strokes on a content stream.
            // content: the content stream.
            public void SetOn(PdfContentStream content)
            {
                if (colorSpace != null) {
                    content.SetColorSpace("cs", colorSpace);
                    content.SetColorSpace("CS", colorSpace);
                    content.SetColor("scn", components);
                    content.SetColor("SCN", components);
                }
                else {
                    content.SetColor(encoding.target.IsCmyk ? "k" : "rg", components);
                    content.SetColor(encoding.target.IsCmyk ? "K" : "RG", components);
                }
            }

            // Set the color of the fills on a content stream to an uncolored tiling pattern in the color.
            // content: the content stream.
            // pattern: the pattern.
            public void SetPatternOn(PdfContentStream content, PdfNamedObject pattern)
            {
                PdfDocument document = encoding.sharedObjects.Document;
                PdfNamedObject patternColorSpace = encoding.sharedObjects.Share("/ColorSpace", "C", ("pattern", colorSpace), () => {
                    PdfItem underlying = (colorSpace != null) ? colorSpace.Object.Reference : new PdfName(encoding.target.DeviceColorSpace);
                    return new PdfArray(document, new PdfName("/Pattern"), underlying);
                });
                content.SetColorSpace("cs", patternColorSpace);
                content.SetColor("scn", components, pattern);
            }
        }

        // The color space of the colorants of an ink: Separation for one colorant, and DeviceN for several. Its alternate
        // color space shows the CMYK appearances of the colorants. An ink of several colorants that has a CMYK appearance of its
        // own has a color space of its own, which shows that appearance at the shares of the ink and names the color spaces of the
        // single spot colorants (ISO 32000-1, 8.6.6.5). An ink without a colorant has the colorant None, which paints nothing.
        // components: the components of the ink that the color has, in the order of the components of the color.
        // ink: the ink, or null for a color space of its colorants alone.
        private PdfNamedObject ShareColorSpace(IReadOnlyList<InkComponent> components, Ink ink)
        {
            List<string> names = components.Select(component => sharedObjects.NameOf(component.Colorant)).DefaultIfEmpty("/None").ToList();
            CmykColor ownAppearance = (components.Count > 1) ? ink?.OwnAppearance : null;
            string sharesOfOwnAppearance = (ownAppearance != null) ? string.Join(" ", components.Select(component => component.Factor)) : "";

            return sharedObjects.Share("/ColorSpace", "C", (string.Join("\n", names), sharesOfOwnAppearance), () => {
                PdfDocument document = sharedObjects.Document;
                PdfArray colorSpace = new PdfArray(document);
                if (names.Count == 1) {
                    colorSpace.Elements.Add(new PdfName("/Separation"));
                    colorSpace.Elements.Add(new PdfName(names[0]));
                }
                else {
                    PdfArray nameArray = new PdfArray(document);
                    foreach (string name in names)
                        nameArray.Elements.Add(new PdfName(name));
                    colorSpace.Elements.Add(new PdfName("/DeviceN"));
                    colorSpace.Elements.Add(nameArray);
                }
                colorSpace.Elements.Add(new PdfName("/DeviceCMYK"));
                bool isEven = ownAppearance == null && components.All(component => component.Colorant.Appearances.Count == 2);
                PdfDictionary tintTransform = isEven ? MakeTintTransform(components.Select(component => component.Colorant).ToArray(), names.Count) : MakeTintTable(components, ownAppearance);
                document.Internals.AddObject(tintTransform);
                colorSpace.Elements.Add(tintTransform.Reference);
                if (ownAppearance != null) {
                    PdfDictionary spotColorSpaces = new PdfDictionary(document), attributes = new PdfDictionary(document);
                    foreach (InkComponent component in components.Where(component => component.Colorant.IsSpotColorant))
                        spotColorSpaces.Elements[sharedObjects.NameOf(component.Colorant)] = ShareColorSpace(new[] { component }, null).Object.Reference;
                    attributes.Elements["/Colorants"] = spotColorSpaces;
                    colorSpace.Elements.Add(attributes);
                }
                return colorSpace;
            });
        }

        // Make the tint transformation of a color space of colorants: the function that gives the CMYK value which shows the
        // shares of the colorants. The colorants multiply, as in the image of the rendering mode Colorants: the complement of
        // each process colorant is the product of its complements in the tints of the colorants.
        // colorants: the colorants.
        // inputs: the number of components of the color space.
        private PdfDictionary MakeTintTransform(IReadOnlyList<Colorant> colorants, int inputs)
        {
            StringBuilder calculator = new StringBuilder("{");
            for (int process = 0; process < 4; ++process) {
                calculator.Append(" 1");
                for (int input = 0; input < colorants.Count; ++input) {
                    float share = GetProcessComponents(colorants[input].Appearance)[process];
                    if (share > 0)
                        calculator.Append(' ').Append(SvgNumbers.FormatInteger(inputs - input + process)).Append(" index ").Append(SvgNumbers.FormatDecimal(share, 5)).Append(" mul 1 exch sub mul");
                }
                calculator.Append(" 1 exch sub");
            }
            calculator.Append(' ').Append(SvgNumbers.FormatInteger(inputs + 4)).Append(" 4 roll");
            for (int input = 0; input < inputs; ++input)
                calculator.Append(" pop");
            calculator.Append(" }");

            PdfDictionary function = new PdfDictionary(sharedObjects.Document);
            function.CreateStream(Encoding.ASCII.GetBytes(calculator.ToString()));
            function.Elements.SetInteger("/FunctionType", 4);
            double[] domain = new double[2 * inputs];
            for (int input = 0; input < inputs; ++input)
                domain[2 * input + 1] = 1;
            function.Elements["/Domain"] = sharedObjects.MakeNumbers(domain);
            function.Elements["/Range"] = sharedObjects.MakeNumbers(0, 1, 0, 1, 0, 1, 0, 1);
            return function;
        }

        // Make the tint transformation of a color space of colorants as a table of CMYK values at equal steps of each share (ISO
        // 32000-1, 7.10.2), for colorants whose appearances do not grow evenly with their shares and for an ink that has a CMYK
        // appearance of its own. The table has that appearance at the shares of the ink, and elsewhere the colorants multiply, as in
        // the tint transformation of colorants that grow evenly.
        // components: the components of the ink. The table has a step at the share of each, in whole percents.
        // ownAppearance: the CMYK appearance of the ink, or null.
        private PdfDictionary MakeTintTable(IReadOnlyList<InkComponent> components, CmykColor ownAppearance)
        {
            int[] steps = (components.Count == 1) ? new[] { components[0].Colorant.Appearances.Count - 1 } : components.Select(component => CountStepsToShare(component.Factor)).ToArray();
            while (steps.Aggregate(1L, (entries, count) => entries * (count + 1)) > MostEntriesOfTintTable) {
                int longest = Array.IndexOf(steps, steps.Max());
                steps[longest] = (steps[longest] + 1) / 2;
            }

            int[] placeOfInk = components.Zip(steps, (component, count) => (int)Math.Round(component.Factor * count)).ToArray();
            float[][][] complements = components.Zip(steps, (component, count) => Enumerable.Range(0, count + 1)
                .Select(step => GetProcessComponents(component.Colorant.GetAppearance((float)step / count)).Select(share => 1 - share).ToArray()).ToArray()).ToArray();

            // The first share changes fastest, and each value has 16 bits.
            int[] place = new int[steps.Length];
            List<byte> samples = new List<byte>();
            bool hasNext = true;
            while (hasNext) {
                float[] values = (ownAppearance != null && place.SequenceEqual(placeOfInk)) ? GetProcessComponents(ownAppearance)
                    : Enumerable.Range(0, 4).Select(process => 1 - place.Select((step, input) => complements[input][step][process]).Aggregate((first, second) => first * second)).ToArray();
                foreach (float value in values) {
                    ushort sample = (ushort)Math.Round(ushort.MaxValue * Math.Clamp(value, 0, 1));
                    samples.Add((byte)(sample >> 8));
                    samples.Add((byte)sample);
                }

                int input = 0;
                while (input < place.Length && place[input] == steps[input])
                    place[input++] = 0;
                hasNext = input < place.Length;
                if (hasNext)
                    ++place[input];
            }

            PdfDictionary function = new PdfDictionary(sharedObjects.Document);
            function.CreateStream(samples.ToArray());
            function.Stream.Zip();
            function.Elements.SetInteger("/FunctionType", 0);
            function.Elements["/Domain"] = sharedObjects.MakeNumbers(steps.SelectMany(count => new double[] { 0, 1 }).ToArray());
            function.Elements["/Range"] = sharedObjects.MakeNumbers(0, 1, 0, 1, 0, 1, 0, 1);
            function.Elements["/Size"] = new PdfArray(sharedObjects.Document, steps.Select(count => new PdfInteger(count + 1)).ToArray());
            function.Elements.SetInteger("/BitsPerSample", 16);
            return function;

            // The fewest equal steps from 0 to the full tone of which one is at a share in whole percents.
            static int CountStepsToShare(float share)
            {
                int percentage = (int)Math.Round(100 * share);
                return Enumerable.Range(1, 100).First(count => percentage * count % 100 == 0);
            }
        }

        // The shares of the process colorants in a CMYK color, in the order cyan, magenta, yellow, black.
        // color: the color.
        internal static float[] GetProcessComponents(CmykColor color)
        {
            return new float[] { color.Cyan, color.Magenta, color.Yellow, color.Black };
        }
    }
}
