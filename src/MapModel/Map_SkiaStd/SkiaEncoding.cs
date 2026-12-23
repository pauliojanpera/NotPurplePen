using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace PurplePen.MapModel
{
    using PurplePen.Graphics2D;
    using SkiaSharp;

    // The Skia encoding: it writes the transparency groups of the palette colors that pass 2 makes (Map.Draw) on the SKCanvas
    // of a Skia graphics target (Skia_GraphicsTarget). The encoding and the graphics target share the canvas: its
    // transformations and clips, and the conversion of the colors, the intensity and the antialiasing of the target.
    // The group of a palette color is composited with SKCanvas.SaveLayer, whose paint gives the opacity α and the blend
    // mode B, when α is below 1 or B is Multiply. When α is 1 and B is Normal or Darken, compositing the group gives the
    // same result as drawing its content directly with B: source over is associative, and Darken of one opaque color is
    // idempotent. So the encoding draws such a group as the old drawing draws a palette color (Map.DrawColor). Skia blends
    // in RGB: Darken takes the minimum of each component, and Multiply their product.
    // The content of a group is the palette color coverages of the symbols, each written apart, in the order of the group,
    // so the union of a palette separation stays implicit, apart from the patterns of the area clusters: the pattern of a
    // cluster of several areas is written once, in the union of its areas (AreaCluster.Union), where the group gives the
    // first of its palette color coverages. The clipping objects at the resolution of the drawing are
    // written with the steps of their placements, with the same Skia calls as the graphics target makes for the same
    // shapes. In their base cases, a run of dashes is one path with the dash effect of Skia, and each clipping object of a
    // repeated placement is one path with the 1D path effect of Skia (ShapeWriter). The other runs of dashes, the offset
    // paths and the other repeated placements are expanded into single dashes and single placements, as the old drawing
    // draws them. A hatching or a clipped area pattern is cut by its clipping object, the
    // area: it is a pattern brush of its pattern tile where the old drawing used a pattern brush, and the expansion of
    // its coverage prototype inside the clip of the area otherwise. The encoding does not keep the results of its own
    // conversions over the groups: the bitmaps of the pattern brushes are made for each group. In the rendering mode
    // Colorants, the encoding writes the groups into the colorant separations of the colorant composition of the
    // drawing (SkiaColorantComposition).
    public sealed class SkiaEncoding : IPaletteStackEncoding, IColorantCompositionEncoding, IDisposable
    {
        private readonly Skia_GraphicsTarget target;

        // The fonts of the text runs, by family, size and effects, which the encoding keeps as its graphics target keeps its
        // fonts, until it is disposed.
        private readonly Dictionary<(string, float, TextEffects), SkiaFont> fonts = new Dictionary<(string, float, TextEffects), SkiaFont>();

        // The open colorant composition of a drawing, or null, and the number of the compositions open within one
        // another.
        private SkiaColorantComposition colorantComposition;
        private int inkCompositionDepth;

        // Make the encoding of a Skia graphics target.
        // target: the graphics target, whose canvas the encoding writes.
        internal SkiaEncoding(Skia_GraphicsTarget target)
        {
            this.target = target;
        }

        // Write the transparency group of a palette color on the canvas, over what is drawn there. In the rendering
        // mode Colorants, the group goes into the colorant separations of the open colorant composition, or of a
        // composition of the group alone when none is open.
        // group: the transparency group.
        public void WriteTransparencyGroup(TransparencyGroup group)
        {
            if (group == null)
                throw new ArgumentNullException(nameof(group));

            if (group.RenderingMode == RenderingMode.Colorants) {
                bool isOwnComposition = (colorantComposition == null);
                if (isOwnComposition)
                    BeginColorantComposition(new ColorantComposition(null, ColoringTechnique.PlatePrinting));
                colorantComposition.WriteGroup(group);
                if (isOwnComposition)
                    EndColorantComposition(true);
                return;
            }

            SKCanvas canvas = target.Canvas;
            int saveCount = canvas.SaveCount;
            bool isLayer = group.Opacity < 1 || group.BlendMode == ColorBlendMode.Multiply;
            SKBlendMode contentBlendMode;
            if (isLayer) {
                using (SKPaint layerPaint = new SKPaint()) {
                    float opacity = Math.Max(0, Math.Min(1, group.Opacity));
                    layerPaint.Color = new SKColor(255, 255, 255, (byte)Math.Round(opacity * 255));
                    layerPaint.BlendMode = GetSkBlendMode(group.BlendMode);
                    canvas.SaveLayer(layerPaint);
                }
                contentBlendMode = SKBlendMode.SrcOver;
            }
            else {
                contentBlendMode = (group.BlendMode == ColorBlendMode.Darken) ? SKBlendMode.Darken : target.CurrentBlendMode;
            }

            try {
                WriteContent(canvas, group, target.ConvertColor(group.ColorValue), contentBlendMode, null);
            }
            finally {
                canvas.RestoreToCount(saveCount);
            }
        }

        // Write the content of a transparency group on a canvas: its palette color coverages in their order, in one color
        // and with one blend mode, antialiased as the target draws now.
        // canvas: the canvas, with the transformation of the drawing.
        // group: the transparency group.
        // color: the color of the content.
        // blendMode: the blend mode with which the content is drawn.
        // addBounds: when not null, gets before each palette color coverage that is written the bounds, in the coordinates
        //   of the canvas, of what it writes: those of its clipping objects, of its area, or of its area cluster.
        internal void WriteContent(SKCanvas canvas, TransparencyGroup group, SKColor color, SKBlendMode blendMode, Action<RectangleF> addBounds)
        {
            using (ContentWriter content = new ContentWriter(this, group, group.UsePatternBrushes, addBounds))
            using (ShapeWriter writer = new ShapeWriter(canvas, color, target.AntiAlias, blendMode, this)) {
                foreach (SymbolCoverage coverage in group.SymbolCoverages)
                    content.Write(writer, coverage, coverage.GetClippingObjects(group.Resolution));
            }
        }

        // Write the uses of the ink of a transparency group on a mask of alpha: each pixel that the content of the group
        // covers gets its topmost use as its alpha. The points are written first, then the lines and last the areas, and a
        // later use takes the place of an earlier one, so a line has no pixels in an area of its palette color. Each shape is
        // written once, without antialiasing and without pattern brushes, so no pixel is covered in part. Returns the uses.
        // mask: the canvas of the mask, with the transformation of the drawing.
        // group: the transparency group.
        // addBounds: gets the bounds of what is written, as in WriteContent.
        internal InkUse WriteUses(SKCanvas mask, TransparencyGroup group, Action<RectangleF> addBounds)
        {
            SortedDictionary<InkUse, List<(SymbolCoverage, IReadOnlyList<ClippingObject>)>> contentOfUses = new SortedDictionary<InkUse, List<(SymbolCoverage, IReadOnlyList<ClippingObject>)>>();
            foreach (SymbolCoverage coverage in group.SymbolCoverages) {
                foreach ((InkUse use, IReadOnlyList<ClippingObject> clippingObjects) in coverage.GetClippingObjectsOfUses(group.Resolution)) {
                    if (!contentOfUses.ContainsKey(use))
                        contentOfUses.Add(use, new List<(SymbolCoverage, IReadOnlyList<ClippingObject>)>());
                    contentOfUses[use].Add((coverage, clippingObjects));
                }
            }

            using (ContentWriter content = new ContentWriter(this, group, false, addBounds)) {
                foreach (KeyValuePair<InkUse, List<(SymbolCoverage, IReadOnlyList<ClippingObject>)>> contentOfUse in contentOfUses) {
                    using (ShapeWriter writer = new ShapeWriter(mask, new SKColor(0, 0, 0, (byte)contentOfUse.Key), false, SKBlendMode.Src, this)) {
                        foreach ((SymbolCoverage coverage, IReadOnlyList<ClippingObject> clippingObjects) in contentOfUse.Value)
                            content.Write(writer, coverage, clippingObjects);
                    }
                }
            }
            return contentOfUses.Keys.Aggregate(InkUse.None, (uses, use) => uses | use);
        }

        // Open the colorant composition of a drawing, or a composition within the open one.
        // composition: the settings of the composition, which apply when it is the outermost.
        public void BeginColorantComposition(ColorantComposition composition)
        {
            if (composition == null)
                throw new ArgumentNullException(nameof(composition));

            if (inkCompositionDepth == 0)
                colorantComposition = new SkiaColorantComposition(target, this, composition);
            ++inkCompositionDepth;
        }

        // Draw what the drawing draws beside the palette stack, in its place among the palette colors.
        // draw: the drawing, which draws on the graphics target of the encoding.
        public void DrawBesideColorants(Action draw)
        {
            if (draw == null)
                throw new ArgumentNullException(nameof(draw));

            if (colorantComposition != null)
                colorantComposition.DrawBeside(draw);
            else
                draw();
        }

        // Close a composition: the outermost composes the colorants into the canvas, or gives them to the receiver of its
        // settings (ColorantComposition.Receiver), or drops them.
        // compose: whether the colorants are composed into the canvas or given to the receiver.
        public void EndColorantComposition(bool compose)
        {
            if (inkCompositionDepth == 0)
                throw new InvalidOperationException("No colorant composition is open.");

            --inkCompositionDepth;
            if (inkCompositionDepth == 0) {
                SkiaColorantComposition ended = colorantComposition;
                colorantComposition = null;
                using (ended) {
                    if (compose)
                        ended.Finish();
                }
            }
        }

        // Write the pattern of a hatching or a clipped area pattern cut by an area, or by the union of the areas of an area
        // cluster: a pattern brush of the pattern tile of a regular area pattern, when the content uses pattern brushes, the
        // target supports them and the brush is not too coarse at the resolution, as the old drawing chooses
        // (AreaSymDef.DrawPatterns), and
        // otherwise the expansion of the coverage prototype inside the clip of the area, as the old drawing clips a
        // hatching (DrawHatchings) and an area pattern that it draws glyph by glyph (DrawPattern). The clip is antialiased
        // when the drawing is.
        // writer: the writer of the content of the group.
        // group: the transparency group.
        // usePatternBrushes: whether the content uses pattern brushes.
        // coverage: the palette color coverage, or the first palette color coverage of an area cluster, whose
        //   transformation M places the pattern.
        // clippingObject: the clipping object of the palette color coverage, the area, or the union of the area cluster.
        // clusterBounds: the bounds of the area cluster, over which the coverage prototype is expanded, or null for the
        //   bounds of the area.
        // brushPaints: the pattern brushes of the group, by tile and size of bitmap.
        // brushes: the objects of the pattern brushes, which are disposed after the group.
        private void WritePatternFill(ShapeWriter writer, TransparencyGroup group, bool usePatternBrushes, SymbolCoverage coverage, ClippingObject clippingObject,
                                      RectangleF? clusterBounds, Dictionary<(PatternTile, int, int), PatternBrush> brushPaints, List<IDisposable> brushes)
        {
            SKCanvas canvas = writer.Canvas;
            FilledShape area = clippingObject as FilledShape;
            PathShape areaPath = (area != null) ? area.Shape as PathShape : null;
            if (areaPath == null || area.Placement.Steps.Count != 0)
                throw new InvalidOperationException("The clipping object of a pattern fill is the area, a filled path at the identity placement.");

            AreaPatternPrototype pattern = coverage.Prototype as AreaPatternPrototype;
            if (pattern != null && usePatternBrushes && target.SupportsPatternBrushes && !pattern.Pattern.irregular &&
                !pattern.Tile.IsTooPixelatedAt(group.Resolution)) {
                WritePatternBrush(writer, pattern.Tile, coverage, area, areaPath, group.Resolution, brushPaints, brushes);
            }
            else {
                canvas.Save();
                using (SKPath clip = Skia_GraphicsTarget.GetPath(new List<GraphicsPathPart>(areaPath.Parts), area.FillRule))
                    canvas.ClipPath(clip, SKClipOperation.Intersect, writer.AntiAlias || target.AntiAliasesClips);
                writer.Write(clusterBounds.HasValue ? coverage.ExpandPrototype(clusterBounds.Value) : coverage.ExpandPrototype());
                canvas.Restore();
            }
        }

        // Write a pattern brush of a pattern tile cut by an area, as the old drawing writes the brush
        // (AreaSymDef.DrawPatternWithTexBrush). The shader of the brush repeats the bitmap of the tile and turns it by the
        // angle of the tile, within the placement of the brush for the area symbol, so the tile lies where M of the palette
        // color coverage places the coverage prototype. A placement that does not turn the brush, of an area symbol whose
        // angle is 0, is a step of the matrix of the shader, and a placement that turns the brush is a step of the canvas,
        // in whose coordinates the path of the area is, as the old drawing places the brush. The area is filled with the
        // brush, antialiased when the drawing is. So the pixels of the brush stay where the old brush was placed as M
        // places it. The old brush left out the rotation center of an area symbol whose angle is 0.
        // writer: the writer of the content of the group, whose paint the brush takes.
        // tile: the pattern tile.
        // coverage: the palette color coverage, or the first palette color coverage of an area cluster.
        // area: the clipping object of the coverage, the area, or the union of the area cluster.
        // areaPath: the path of the area or of the union.
        // resolution: the resolution of the drawing.
        // brushPaints: the pattern brushes of the group, by tile and size of bitmap.
        // brushes: the objects of the pattern brushes, which are disposed after the group.
        private void WritePatternBrush(ShapeWriter writer, PatternTile tile, SymbolCoverage coverage, FilledShape area, PathShape areaPath, float resolution,
                                       Dictionary<(PatternTile, int, int), PatternBrush> brushPaints, List<IDisposable> brushes)
        {
            Size bitmapSize = tile.GetBitmapSize(resolution);
            SKCanvas canvas = writer.Canvas;
            Matrix placement = tile.GetBrushPlacement(coverage.Symbol);
            float[] elements = placement.Elements;
            bool turns = !(elements[0] == 1 && elements[1] == 0 && elements[2] == 0 && elements[3] == 1);

            using (SKPaint brushPaint = new SKPaint())
            using (SKPath path = Skia_GraphicsTarget.GetPath(new List<GraphicsPathPart>(areaPath.Parts), area.FillRule)) {
                brushPaint.Shader = MakePatternShader(tile, bitmapSize, writer.Color, turns ? null : placement, brushPaints, brushes);
                brushPaint.IsAntialias = writer.AntiAlias;
                brushPaint.BlendMode = writer.BlendMode;
                canvas.Save();
                if (turns) {
                    canvas.Concat(Skia_GraphicsTarget.GetSkMatrix(placement));
                    placement.Invert();
                    path.Transform(Skia_GraphicsTarget.GetSkMatrix(placement));
                }
                canvas.DrawPath(path, brushPaint);
                canvas.Restore();
            }
        }

        // The shader of a pattern brush of a pattern tile, as the graphics target makes it (FinishBrush): it repeats the
        // bitmap of the tile with cubic sampling and turns it by the angle of the tile, within an outer step. The bitmap is
        // made once for each tile and size in a group (MakePatternBrush), and the shaders within no outer step are kept
        // with it.
        // tile: the pattern tile.
        // bitmapSize: the size of the bitmap.
        // color: the color of the glyph parts of the tile.
        // outer: the outer step of the matrix of the shader, or null for none.
        // brushPaints: the pattern brushes of the group, by tile and size of bitmap.
        // brushes: the objects of the pattern brushes, which are disposed after the group.
        private SKShader MakePatternShader(PatternTile tile, Size bitmapSize, SKColor color, Matrix outer, Dictionary<(PatternTile, int, int), PatternBrush> brushPaints, List<IDisposable> brushes)
        {
            PatternBrush brush;
            if (!brushPaints.TryGetValue((tile, bitmapSize.Width, bitmapSize.Height), out brush)) {
                brush = MakePatternBrush(tile, bitmapSize, color, brushes);
                brushPaints.Add((tile, bitmapSize.Width, bitmapSize.Height), brush);
            }
            if (outer == null)
                return brush.Shader;

            SKShader shader = SKShader.CreateImage(brush.Image, SKShaderTileMode.Repeat, SKShaderTileMode.Repeat, new SKSamplingOptions(new SKCubicResampler(1 / 3.0f, 1 / 3.0f)),
                                                   Skia_GraphicsTarget.GetSkMatrix(MakeShaderMatrix(tile, bitmapSize, outer)));
            brushes.Add(shader);
            return shader;
        }

        // The matrix of the shader of a pattern brush, as the graphics target makes it (FinishBrush): the bitmap moved so
        // that its center is the origin of the tile, scaled to the size of the tile and turned by the angle of the tile,
        // within an outer step.
        // tile: the pattern tile.
        // bitmapSize: the size of the bitmap.
        // outer: the outer step, or null for none.
        private static Matrix MakeShaderMatrix(PatternTile tile, Size bitmapSize, Matrix outer)
        {
            SizeF size = tile.Size;
            Matrix transform = (outer == null) ? new Matrix() : outer.Clone();
            transform.Rotate(tile.Angle);
            transform.Scale(size.Width / (float)bitmapSize.Width, size.Height / (float)bitmapSize.Height);
            transform.Translate(-bitmapSize.Width / 2F, -bitmapSize.Height / 2F);
            return transform;
        }

        // Make a pattern brush of a pattern tile, as the graphics target makes a pattern brush
        // (Skia_GraphicsTarget.CreatePatternBrush and FinishBrush): the tile rasterized into a bitmap of the size of the
        // brush, with antialiasing, the origin of the tile at the center of the bitmap, and an image shader that repeats
        // the bitmap with cubic sampling and turns it by the angle of the tile.
        // tile: the pattern tile.
        // bitmapSize: the size of the bitmap.
        // color: the color of the glyph parts of the tile.
        // brushes: the list that gets the objects of the brush, which are disposed after the group.
        private PatternBrush MakePatternBrush(PatternTile tile, Size bitmapSize, SKColor color, List<IDisposable> brushes)
        {
            int bitmapWidth = bitmapSize.Width, bitmapHeight = bitmapSize.Height;
            SizeF size = tile.Size;

            // Create a new bitmap and fill it transparent.
            SKBitmap bitmap = new SKBitmap(bitmapWidth, bitmapHeight, SKImageInfo.PlatformColorType, SKAlphaType.Premul);
            brushes.Add(bitmap);
            bitmap.Erase(SKColors.Transparent);

            IntPtr length; // not needed.
            using (SKSurface surface = SKSurface.Create(new SKImageInfo(bitmapWidth, bitmapHeight, SKImageInfo.PlatformColorType, SKAlphaType.Premul), bitmap.GetPixels(out length), bitmap.RowBytes)) {
                SKCanvas tileCanvas = surface.Canvas;
                tileCanvas.Translate((float)bitmapWidth / 2F, (float)bitmapHeight / 2F);
                tileCanvas.Scale((float)bitmapWidth / size.Width, (float)bitmapHeight / size.Height);

                using (ShapeWriter tileWriter = new ShapeWriter(tileCanvas, color, true, SKBlendMode.SrcOver, this))
                    tileWriter.Write(tile.ClippingObjects);
            }

            // Scale and rotate.
            Matrix transform = MakeShaderMatrix(tile, bitmapSize, null);

            // Create an SKShader around this texture, using high quality sampling.
            SKImage image = SKImage.FromBitmap(bitmap);
            brushes.Add(image);
            SKShader shader = SKShader.CreateImage(image, SKShaderTileMode.Repeat, SKShaderTileMode.Repeat, new SKSamplingOptions(new SKCubicResampler(1 / 3.0f, 1 / 3.0f)),
                                                   Skia_GraphicsTarget.GetSkMatrix(transform));
            brushes.Add(shader);

            return new PatternBrush(image, shader);
        }

        // A pattern brush of a group: the image of the bitmap of a pattern tile, and its shader within no outer step.
        private sealed class PatternBrush
        {
            public readonly SKImage Image;
            public readonly SKShader Shader;

            // Make a pattern brush.
            // image: the image of the bitmap.
            // shader: the shader.
            public PatternBrush(SKImage image, SKShader shader)
            {
                Image = image;
                Shader = shader;
            }
        }

        // The font of a text run, which the encoding makes once for each family, size and effects.
        // text: the text run.
        private SkiaFont GetFont(TextShape text)
        {
            SkiaFont font;
            if (!fonts.TryGetValue((text.FontFamily, text.EmHeight, text.Effects), out font)) {
                font = new SkiaFont(text.FontFamily, text.EmHeight, text.Effects);
                fonts.Add((text.FontFamily, text.EmHeight, text.Effects), font);
            }
            return font;
        }

        // The blend mode of Skia for a blend mode of a palette color.
        // blendMode: the blend mode.
        private static SKBlendMode GetSkBlendMode(ColorBlendMode blendMode)
        {
            switch (blendMode) {
                case ColorBlendMode.Darken:
                    return SKBlendMode.Darken;
                case ColorBlendMode.Multiply:
                    return SKBlendMode.Multiply;
                default:
                    return SKBlendMode.SrcOver;
            }
        }

        // Dispose the fonts that the encoding made, and the colorant separations of a composition that is still open.
        public void Dispose()
        {
            if (colorantComposition != null) {
                colorantComposition.Dispose();
                colorantComposition = null;
                inkCompositionDepth = 0;
            }

            foreach (SkiaFont font in fonts.Values)
                font.Dispose();
            fonts.Clear();
        }

        // A writer of the content of a transparency group: its palette color coverages, each apart, but the pattern of an area
        // cluster of several areas once, in the union of the cluster, where the first of its palette color coverages is
        // written. It keeps the pattern brushes of the group until it is disposed.
        private sealed class ContentWriter : IDisposable
        {
            private readonly SkiaEncoding encoding;
            private readonly TransparencyGroup group;
            private readonly bool usePatternBrushes;
            private readonly Action<RectangleF> addBounds;
            private readonly List<IDisposable> brushes = new List<IDisposable>();
            private readonly Dictionary<(PatternTile, int, int), PatternBrush> brushPaints = new Dictionary<(PatternTile, int, int), PatternBrush>();
            private readonly HashSet<AreaCluster> writtenClusters = new HashSet<AreaCluster>();

            // Make a writer.
            // encoding: the encoding.
            // group: the transparency group.
            // usePatternBrushes: whether the regular area patterns can be pattern brushes.
            // addBounds: gets the bounds of what is written, or null (WriteContent).
            public ContentWriter(SkiaEncoding encoding, TransparencyGroup group, bool usePatternBrushes, Action<RectangleF> addBounds)
            {
                this.encoding = encoding;
                this.group = group;
                this.usePatternBrushes = usePatternBrushes;
                this.addBounds = addBounds;
            }

            // Write a palette color coverage of the group.
            // writer: the writer of the shapes.
            // coverage: the palette color coverage.
            // clippingObjects: the clipping objects of the coverage that are written.
            public void Write(ShapeWriter writer, SymbolCoverage coverage, IReadOnlyList<ClippingObject> clippingObjects)
            {
                if (coverage.Prototype == CoveragePrototype.FullCoverage) {
                    if (addBounds != null && clippingObjects.Count > 0)
                        addBounds(ClippingObject.GetBoundsOf(clippingObjects));
                    writer.Write(clippingObjects);
                    return;
                }

                AreaCluster cluster = group.GetAreaCluster(coverage);
                if (cluster.SymbolCoverages.Count == 1) {
                    if (addBounds != null)
                        addBounds(coverage.Symbol.BoundingBox);
                    foreach (ClippingObject area in clippingObjects)
                        encoding.WritePatternFill(writer, group, usePatternBrushes, coverage, area, null, brushPaints, brushes);
                }
                else if (writtenClusters.Add(cluster)) {
                    if (addBounds != null)
                        addBounds(cluster.Bounds);
                    encoding.WritePatternFill(writer, group, usePatternBrushes, cluster.SymbolCoverages[0], cluster.Union, cluster.Bounds, brushPaints, brushes);
                }
            }

            public void Dispose()
            {
                foreach (IDisposable brush in brushes)
                    brush.Dispose();
            }
        }

        // A writer of clipping objects in one color on a canvas: each shape filled or stroked at its placement, with the
        // paints that the graphics target makes for the same shapes (Skia_GraphicsTarget). It makes a paint for each pen,
        // which it disposes when it is disposed.
        private sealed class ShapeWriter : IDisposable
        {
            private readonly SKCanvas canvas;
            private readonly SKColor color;
            private readonly bool antiAlias;
            private readonly SKBlendMode blendMode;
            private readonly SkiaEncoding encoding;
            private readonly SKPaint fillPaint;
            private readonly Dictionary<Stroke, SKPaint> strokePaints = new Dictionary<Stroke, SKPaint>();

            // Make a writer.
            // canvas: the canvas.
            // color: the color of the shapes.
            // antiAlias: whether the shapes are antialiased.
            // blendMode: the blend mode with which the shapes are drawn.
            // encoding: the encoding, which keeps the fonts.
            public ShapeWriter(SKCanvas canvas, SKColor color, bool antiAlias, SKBlendMode blendMode, SkiaEncoding encoding)
            {
                this.canvas = canvas;
                this.color = color;
                this.antiAlias = antiAlias;
                this.blendMode = blendMode;
                this.encoding = encoding;

                fillPaint = new SKPaint();
                fillPaint.Color = color;
                fillPaint.IsStroke = false;
                fillPaint.IsAntialias = antiAlias;
                fillPaint.BlendMode = blendMode;
            }

            // The canvas on which the writer writes.
            public SKCanvas Canvas
            {
                get { return canvas; }
            }

            // The color of the shapes.
            public SKColor Color
            {
                get { return color; }
            }

            // Whether the shapes are antialiased.
            public bool AntiAlias
            {
                get { return antiAlias; }
            }

            // The blend mode with which the shapes are drawn.
            public SKBlendMode BlendMode
            {
                get { return blendMode; }
            }

            // Write clipping objects in their order. The consecutive clipping objects of one repeated placement are written
            // together (WriteRepeated), and each other clipping object at its single placement (WriteExpanded).
            // clippingObjects: the clipping objects.
            public void Write(IReadOnlyList<ClippingObject> clippingObjects)
            {
                int i = 0;
                while (i < clippingObjects.Count) {
                    RepeatedPlacement repeated = clippingObjects[i].Placement as RepeatedPlacement;
                    if (repeated != null) {
                        int last = i;
                        while (last + 1 < clippingObjects.Count && clippingObjects[last + 1].Placement == repeated)
                            ++last;
                        WriteRepeated(clippingObjects, i, last, repeated);
                        i = last + 1;
                    }
                    else {
                        WriteExpanded(clippingObjects[i], (SinglePlacement)clippingObjects[i].Placement);
                        ++i;
                    }
                }
            }

            // Write the consecutive clipping objects of one repeated placement. When the placement has a carrier
            // (MakeCarrier), each clipping object that has a stamp (MakeStamp) is one path: the carrier, with the 1D path
            // effect of Skia that stamps the stamp at each pose, turned to the direction of the path when the placement
            // turns its poses. The other clipping objects are written one pose at a time, in their order at each pose, as
            // the old drawing draws a glyph at a time.
            // clippingObjects: the clipping objects.
            // first, last: the indices of the first and the last clipping object of the placement.
            // repeated: the repeated placement.
            private void WriteRepeated(IReadOnlyList<ClippingObject> clippingObjects, int first, int last, RepeatedPlacement repeated)
            {
                List<ClippingObject> expanded = new List<ClippingObject>();
                using (SKPath carrier = MakeCarrier(repeated)) {
                    int saveCount = canvas.Save();
                    foreach (Matrix step in repeated.Steps)
                        canvas.Concat(Skia_GraphicsTarget.GetSkMatrix(step));
                    SKPath1DPathEffectStyle style = repeated.IsTurnedToPath ? SKPath1DPathEffectStyle.Rotate : SKPath1DPathEffectStyle.Translate;
                    for (int k = first; k <= last; ++k) {
                        using (SKPath stamp = (carrier == null) ? null : MakeStamp(clippingObjects[k]))
                        using (SKPathEffect stamps = (stamp == null) ? null : SKPathEffect.Create1DPath(stamp, repeated.Step, 0, style)) {
                            if (stamps == null) {
                                expanded.Add(clippingObjects[k]);
                                continue;
                            }
                            using (SKPaint paint = fillPaint.Clone()) {
                                paint.PathEffect = stamps;
                                canvas.DrawPath(carrier, paint);
                            }
                        }
                    }
                    canvas.RestoreToCount(saveCount);
                }

                if (expanded.Count == 0)
                    return;
                foreach (SinglePlacement placement in repeated.Expand()) {
                    foreach (ClippingObject clippingObject in expanded)
                        WriteExpanded(clippingObject, placement);
                }
            }

            // The distance along a path within which two positions are the same, in the coordinates of the path.
            private const double PositionTolerance = 0.002;

            // The relative precision of a float: half the distance from 1 to the next float.
            private const double FloatPrecision = 1.0 / (1 << 24);

            // The carrier of a repeated placement, or null: the piece of its path, in the coordinates of the path, from its
            // first position to half a step after its last. The 1D path effect of Skia stamps at each step from the start of
            // the carrier, before its end, so at the poses of the placement. At a vertex, the effect turns a stamp to the edge
            // that ends there, but the placement turns a pose to the edge that starts there (SymPath.FindPointsAlongLine), and
            // the effect measures the path and adds the steps in floats. So a placement has no carrier when its last position
            // is not before the end of its path, when a position is at an inner vertex of the path, or when the floats can move
            // a position by more than PositionTolerance.
            // repeated: the repeated placement.
            private static SKPath MakeCarrier(RepeatedPlacement repeated)
            {
                List<PointF> points = new List<PointF>();
                foreach (GraphicsPathPart part in repeated.Path.Parts) {
                    if (part.Points != null)
                        points.AddRange(part.Points);
                }

                double[] vertexPositions = new double[points.Count];
                for (int i = 1; i < points.Count; ++i) {
                    double dx = points[i].X - points[i - 1].X, dy = points[i].Y - points[i - 1].Y;
                    vertexPositions[i] = vertexPositions[i - 1] + Math.Sqrt(dx * dx + dy * dy);
                }
                double length = (points.Count == 0) ? 0 : vertexPositions[points.Count - 1];
                double first = repeated.First, step = repeated.Step;
                double last = first + (repeated.Count - 1) * step;
                double drift = (repeated.Count + points.Count) * length * FloatPrecision;
                if (step <= 0 || first < -PositionTolerance || last >= length - 2 * PositionTolerance || drift > PositionTolerance)
                    return null;

                int vertex = 1;
                for (int k = 0; k < repeated.Count; ++k) {
                    double position = first + k * step;
                    while (vertex < points.Count - 1 && vertexPositions[vertex] < position - 2 * PositionTolerance)
                        ++vertex;
                    if (vertex < points.Count - 1 && vertexPositions[vertex] <= position + 2 * PositionTolerance)
                        return null;
                }

                using (SKPath path = Skia_GraphicsTarget.GetPath(new List<GraphicsPathPart>(repeated.Path.Parts), AreaFillMode.Winding))
                using (SKPathMeasure measure = new SKPathMeasure(path, false)) {
                    SKPath carrier = new SKPath();
                    if (measure.GetSegment((float)Math.Max(first, 0), (float)Math.Min(last + step / 2, length), carrier, true))
                        return carrier;
                    carrier.Dispose();
                    return null;
                }
            }

            // The stamp of a clipping object for the 1D path effect of Skia, in the coordinates of its shape, or null. The
            // effect fills its stamps under the nonzero rule. So a filled path or ellipse is its own stamp under the nonzero
            // rule, and a stroked path, ellipse or arc is its stroke shape, which its pen makes as Skia strokes a path under
            // the total matrix of the canvas (SKPaint.GetFillPath). A shape under the even-odd rule, a pen that Skia can draw
            // as a hairline (IsDrawnAsHairline), a pen with dashes, an offset path and a text run have no stamp.
            // clippingObject: the clipping object.
            private SKPath MakeStamp(ClippingObject clippingObject)
            {
                FilledShape filled = clippingObject as FilledShape;
                if (filled != null)
                    return (filled.FillRule == AreaFillMode.Winding) ? MakeSkPath(filled.Shape) : null;

                Stroke stroke = ((StrokedShape)clippingObject).Stroke;
                if (stroke.DashPattern != null || IsDrawnAsHairline(stroke.Width))
                    return null;
                using (SKPath centerLine = MakeSkPath(clippingObject.Shape)) {
                    if (centerLine == null)
                        return null;
                    SKPath strokeShape = new SKPath();
                    if (GetStrokePaint(stroke).GetFillPath(centerLine, strokeShape, canvas.TotalMatrix) && !strokeShape.IsEmpty)
                        return strokeShape;
                    strokeShape.Dispose();
                    return null;
                }
            }

            // The path of Skia of a path, an ellipse or an arc, as the graphics target fills or strokes them, or null for an
            // offset path and a text run.
            // shape: the shape.
            private static SKPath MakeSkPath(Shape shape)
            {
                PathShape path = shape as PathShape;
                if (path != null) {
                    if (!path.Rectangle.HasValue)
                        return path.Parts.Count == 0 ? null : Skia_GraphicsTarget.GetPath(new List<GraphicsPathPart>(path.Parts), AreaFillMode.Winding);
                    SKPath rectangle = new SKPath();
                    rectangle.AddRect(Skia_GraphicsTarget.GetSKRect(path.Rectangle.Value));
                    return rectangle;
                }

                EllipseShape ellipse = shape as EllipseShape;
                if (ellipse != null) {
                    SKPath oval = new SKPath();
                    oval.AddOval(GetEllipseRect(ellipse));
                    return oval;
                }

                ArcShape arc = shape as ArcShape;
                if (arc != null) {
                    SKPath arcPath = new SKPath();
                    arcPath.AddArc(GetArcRect(arc), arc.StartAngle, arc.SweepAngle);
                    return arcPath;
                }

                return null;
            }

            // Whether Skia can draw a pen of a width as a hairline under the total matrix of the canvas, at a pose of any
            // angle, and so not as its stroke shape: a pen of no width, and with antialiasing a pen that covers at most a
            // pixel across, which the least stretch of the matrix times the width tells, or any pen under a perspective.
            // width: the width of the pen.
            private bool IsDrawnAsHairline(float width)
            {
                if (width <= 0)
                    return true;
                if (!antiAlias)
                    return false;

                SKMatrix matrix = canvas.TotalMatrix;
                if (matrix.Persp0 != 0 || matrix.Persp1 != 0)
                    return true;
                double a = matrix.ScaleX, b = matrix.SkewY, c = matrix.SkewX, d = matrix.ScaleY;
                double sum = a * a + b * b + c * c + d * d, determinant = a * d - b * c;
                double leastStretch = Math.Sqrt(Math.Max(0, (sum - Math.Sqrt(Math.Max(0, sum * sum - 4 * determinant * determinant))) / 2));
                return leastStretch * width <= 1;
            }

            // Write a clipping object at a single placement. A run of dashes on its own path is one path with the dash effect
            // of Skia (GetStrokePaint), which measures the path euclidean as the run does, unless a dash of its pattern has
            // the length 0: the dash effect starts no dash at the end of the path, where the run can end with a dash of
            // length 0 (StrokedShape.ExpandDashes). Such a run and a run on an offset path, whose pattern measures the base
            // path, are expanded into single dashes, and an offset path is drawn as its offset curve.
            // clippingObject: the clipping object.
            // placement: the single placement.
            private void WriteExpanded(ClippingObject clippingObject, SinglePlacement placement)
            {
                StrokedShape stroked = clippingObject as StrokedShape;
                if (stroked != null) {
                    OffsetPathShape offsetPath = stroked.Shape as OffsetPathShape;
                    if (stroked.Stroke.DashPattern != null && (offsetPath != null || stroked.Stroke.HasDashOfNoLength)) {
                        foreach (StrokedShape dash in stroked.ExpandDashes())
                            WriteShape(dash, placement);
                        return;
                    }

                    if (offsetPath != null) {
                        WriteShape(new StrokedShape(offsetPath.OffsetCurve, stroked.Stroke, placement), placement);
                        return;
                    }
                }

                WriteShape(clippingObject, placement);
            }

            // Write the shape of a clipping object, filled or stroked, at a single placement: within the steps of the
            // placement, each a transformation of the canvas, as the drawing code of the symbols pushes them on the
            // graphics target. The innermost step of a text run takes the mirror of the Y axis of the run, so the canvas
            // gets the transformation with which the drawing lays out the text, and the run is drawn at its top left corner
            // with the opposite y coordinate.
            // clippingObject: the clipping object, whose shape is a path, an ellipse, an arc or a text run.
            // placement: the single placement.
            private void WriteShape(ClippingObject clippingObject, SinglePlacement placement)
            {
                Shape shape = clippingObject.Shape;
                TextShape text = shape as TextShape;
                IReadOnlyList<Matrix> steps = placement.Steps;

                int saveCount = canvas.Save();
                for (int i = 0; i < steps.Count; ++i) {
                    Matrix step = steps[i];
                    if (text != null && i == steps.Count - 1)
                        step.Scale(1, -1);
                    canvas.Concat(Skia_GraphicsTarget.GetSkMatrix(step));
                }
                if (text != null && steps.Count == 0) {
                    Matrix mirror = new Matrix();
                    mirror.Scale(1, -1);
                    canvas.Concat(Skia_GraphicsTarget.GetSkMatrix(mirror));
                }

                FilledShape filled = clippingObject as FilledShape;
                if (filled != null)
                    Fill(shape, filled.FillRule);
                else
                    Stroke(shape, GetStrokePaint(((StrokedShape)clippingObject).Stroke));

                canvas.RestoreToCount(saveCount);
            }

            // Fill a shape, as the graphics target fills a path (FillPath and FillPolygon), a rectangle (FillRectangle), an
            // ellipse (FillEllipse) and a text (DrawText).
            // shape: the shape.
            // fillRule: the fill rule of a path.
            private void Fill(Shape shape, AreaFillMode fillRule)
            {
                PathShape path = shape as PathShape;
                if (path != null && path.Rectangle.HasValue) {
                    canvas.DrawRect(Skia_GraphicsTarget.GetSKRect(path.Rectangle.Value), fillPaint);
                    return;
                }
                if (path != null) {
                    using (SKPath skPath = Skia_GraphicsTarget.GetPath(new List<GraphicsPathPart>(path.Parts), fillRule))
                        canvas.DrawPath(skPath, fillPaint);
                    return;
                }

                EllipseShape ellipse = shape as EllipseShape;
                if (ellipse != null) {
                    canvas.DrawOval(GetEllipseRect(ellipse), fillPaint);
                    return;
                }

                TextShape text = shape as TextShape;
                if (text != null) {
                    SkiaFont font = encoding.GetFont(text);
                    using (SKPaint paint = new SKPaint()) {
                        paint.Color = color;
                        paint.IsAntialias = antiAlias;
                        paint.BlendMode = blendMode;
                        font.EnhancedTypeface.DrawText(canvas, text.Text, new SKPoint(text.UpperLeft.X, -text.UpperLeft.Y), font.EmHeight, paint);
                    }
                    return;
                }

                throw new ArgumentException("Only a path, an ellipse and a text run are filled.", nameof(shape));
            }

            // Stroke a shape, as the graphics target draws a path (DrawPath, DrawPolyline, DrawPolygon and DrawLine), an
            // ellipse (DrawEllipse), an arc (DrawArc) and the outline of a text (DrawTextOutline).
            // shape: the shape.
            // strokePaint: the paint of the pen.
            private void Stroke(Shape shape, SKPaint strokePaint)
            {
                PathShape path = shape as PathShape;
                if (path != null) {
                    using (SKPath skPath = Skia_GraphicsTarget.GetPath(new List<GraphicsPathPart>(path.Parts), AreaFillMode.Winding))
                        canvas.DrawPath(skPath, strokePaint);
                    return;
                }

                EllipseShape ellipse = shape as EllipseShape;
                if (ellipse != null) {
                    canvas.DrawOval(GetEllipseRect(ellipse), strokePaint);
                    return;
                }

                ArcShape arc = shape as ArcShape;
                if (arc != null) {
                    using (SKPath skPath = new SKPath()) {
                        skPath.AddArc(GetArcRect(arc), arc.StartAngle, arc.SweepAngle);
                        canvas.DrawPath(skPath, strokePaint);
                    }
                    return;
                }

                TextShape text = shape as TextShape;
                if (text != null) {
                    SkiaFont font = encoding.GetFont(text);
                    using (SKPaint paint = new SKPaint()) {
                        paint.IsAntialias = antiAlias;
                        paint.BlendMode = blendMode;
                        paint.IsStroke = true;
                        paint.Color = strokePaint.Color;
                        paint.StrokeWidth = strokePaint.StrokeWidth;
                        paint.StrokeJoin = strokePaint.StrokeJoin;
                        paint.StrokeCap = strokePaint.StrokeCap;
                        paint.StrokeMiter = strokePaint.StrokeMiter;
                        font.EnhancedTypeface.DrawText(canvas, text.Text, new SKPoint(text.UpperLeft.X, -text.UpperLeft.Y), font.EmHeight, paint);
                    }
                    return;
                }

                throw new ArgumentException("A stroked shape is a path, an ellipse, an arc or a text run.", nameof(shape));
            }

            // The rectangle of an ellipse, as the graphics target makes it for DrawOval.
            // ellipse: the ellipse.
            private static SKRect GetEllipseRect(EllipseShape ellipse)
            {
                return Skia_GraphicsTarget.GetSKRect(Geometry.RectangleFromCenterSize(ellipse.Center, new SizeF(ellipse.RadiusX * 2, ellipse.RadiusY * 2)));
            }

            // The rectangle of the circle of an arc, as the graphics target makes it for DrawArc.
            // arc: the arc.
            private static SKRect GetArcRect(ArcShape arc)
            {
                return Skia_GraphicsTarget.GetSKRect(Geometry.RectangleFromCenterSize(arc.Center, new SizeF(arc.Radius * 2, arc.Radius * 2)));
            }

            // The paint of a pen, as the graphics target makes the paint of a pen (CreatePen): the color, the width, the
            // caps, the join, and the miter limit for a miter join. A pen with dashes has the dash effect of Skia with its
            // pattern and its phase.
            // stroke: the pen.
            private SKPaint GetStrokePaint(Stroke stroke)
            {
                SKPaint paint;
                if (!strokePaints.TryGetValue(stroke, out paint)) {
                    paint = Skia_GraphicsTarget.MakePenPaint(color, stroke.Width, stroke.Caps, stroke.Join, stroke.MiterLimit);
                    paint.IsAntialias = antiAlias;
                    paint.BlendMode = blendMode;
                    if (stroke.DashPattern != null) {
                        using (SKPathEffect dashes = SKPathEffect.CreateDash(new List<float>(stroke.DashPattern).ToArray(), stroke.DashPhase))
                            paint.PathEffect = dashes;
                    }
                    strokePaints.Add(stroke, paint);
                }
                return paint;
            }

            // Dispose the paints.
            public void Dispose()
            {
                fillPaint.Dispose();
                foreach (SKPaint paint in strokePaints.Values)
                    paint.Dispose();
                strokePaints.Clear();
            }
        }
    }
}
