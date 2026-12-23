using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace PurplePen.MapModel
{
    using PurplePen.Graphics2D;

    // The palette stack, pass 2, layer composition, and the encodings with which pass 2 writes the palette colors. The
    // palette stack is one order of the palette colors of the maps that a drawing draws, with what the maps draw beside the
    // stack in its places (PaletteStack). Pass 2 takes the palette colors in the order of the stack. For each palette
    // color that a drawing draws, it makes the transparency group of the palette color from its palette separation in its
    // map (Map.PaletteSeparations, TransparencyGroup), and an encoding writes the group on the surface of its channel
    // (IPaletteStackEncoding). A graphics target that shares its surface with an encoding gives the encoding to the
    // drawing (IPaletteStackEncodingProvider). Pass 2 does not call the drawing code of the symbols.

    // The overprint mode: the choice of the course appearance that tells which blend mode B the drawing applies to the
    // palette colors, in all the channels. The opacity α of a palette color applies in each mode.
    public enum OverprintMode
    {
        None,               // No blend mode: each palette color composites with Normal.
        ByPaletteColor,     // The blend mode of each palette color (SymColor.BlendMode).
        Darken,             // Darken for the overprint colors (SymColor.OverPrint), and Normal for the other palette colors.
        Multiply,           // Multiply for the overprint colors, and Normal for the other palette colors.
    }

    // The rendering mode: the color configuration of pass 2 (specification, section 04, "The rendering modes"). Both modes
    // draw from the same intermediate layer, and the transparency group of a palette color is the same in each: only the
    // blending color space changes.
    public enum RenderingMode
    {
        PaletteColorOrder,  // Each palette color is composited as one color, its ink of the display, in the order of the
                            // palette stack.
        Colorants,          // The palette colors are split into the colorants of their inks of the coloring technique
                            // of the drawing (TransparencyGroup.InkComponents), and the coverage of each colorant is
                            // its colorant separation. The colorant separations of the visible colorants are tinted
                            // with the CMYK appearances of their colorants and multiplied into the image
                            // (IColorantCompositionEncoding).
    }

    // An encoding: it writes the palette colors of a drawing for one channel, one transparency group of a palette color at
    // a time, on the surface of its channel.
    public interface IPaletteStackEncoding
    {
        // Write the transparency group of a palette color on the surface of the channel, over what is drawn there.
        // group: the transparency group.
        void WriteTransparencyGroup(TransparencyGroup group);
    }

    // An encoding that composes the palette colors of a drawing by their colorants, in the rendering mode Colorants.
    // While the colorant composition of a drawing is open, the encoding writes the transparency group of each palette
    // color into the colorant separations of the drawing (TransparencyGroup.InkComponents), and what the drawing draws
    // beside the palette stack covers the colorants below it. When the composition closes, the encoding tints the
    // colorant separation of each visible colorant with the CMYK appearance of the colorant and multiplies it into the
    // surface of its channel. The compositions nest: the outermost opens and closes the colorant separations, so that a
    // drawing in slices composes its colorants once (ColorantComposition).
    public interface IColorantCompositionEncoding
    {
        // Open the colorant composition of a drawing, or a composition within an open one, which keeps the settings of
        // the outermost.
        // composition: the settings of the composition.
        void BeginColorantComposition(ColorantComposition composition);

        // Draw what the drawing draws beside the palette stack, in its place among the palette colors: it covers the
        // colorants below it, as in the rendering mode PaletteColorOrder. Without an open composition, it is drawn as
        // it is.
        // draw: the drawing, which draws on the graphics target that gives the encoding.
        void DrawBesideColorants(Action draw);

        // Close a composition. The outermost composes the colorants into the surface when compose is true, and drops
        // them otherwise, as after a cancellation.
        // compose: whether the colorants are composed into the surface.
        void EndColorantComposition(bool compose);
    }

    // A receiver of the colorant separations of a drawing in the rendering mode Colorants, which gets them when the
    // composition of the drawing ends, in place of their composition into the surface (RenderOptions.colorantSeparationReceiver).
    public interface IColorantSeparationReceiver
    {
        // Receive the colorant separations of a drawing. The receiver uses them during the call only.
        // separations: the colorant separations, with the context layer.
        void Receive(ColorantSeparations separations);
    }

    // The colorant separations of a drawing, which a receiver gets (IColorantSeparationReceiver): the share of each
    // colorant in each pixel, from 0 to 255, row by row, and the context layer, which gives for each pixel its topmost
    // palette color and the topmost use of its ink. The areas of a palette color are above its lines, and its lines above
    // its points. A pixel that no palette color covers, or that what is drawn beside the palette stack covers, has no
    // palette color in the context layer. The arrays can be longer than the pixels.
    public sealed class ColorantSeparations
    {
        private readonly IReadOnlyDictionary<Colorant, byte[]> planes;

        // Make the colorant separations of a drawing.
        // width, height: the size of the planes, in pixels.
        // planes: the colorant separation of each colorant that the drawing has.
        // context: the context layer: for each pixel, the number of its topmost palette color and use, counting from 1 in
        //   uses, or 0 for none.
        // uses: the palette colors and their uses in the context layer, from the lowest.
        public ColorantSeparations(int width, int height, IReadOnlyDictionary<Colorant, byte[]> planes, ushort[] context, IReadOnlyList<PaletteColorUse> uses)
        {
            Width = width;
            Height = height;
            this.planes = planes;
            Context = context;
            Uses = uses;
        }

        // The width of the planes, in pixels.
        public int Width { get; }

        // The height of the planes, in pixels.
        public int Height { get; }

        // The context layer: for each pixel, the number of its topmost palette color and use, counting from 1 in Uses, or 0
        // for none.
        public ushort[] Context { get; }

        // The palette colors and their uses in the context layer: a later one is above an earlier one.
        public IReadOnlyList<PaletteColorUse> Uses { get; }

        // The colorant separation of a colorant, or null when the drawing has none of it: the share of the colorant in
        // each pixel, row by row.
        // colorant: the colorant.
        public byte[] GetPlane(Colorant colorant)
        {
            byte[] plane;
            return planes.TryGetValue(colorant, out plane) ? plane : null;
        }
    }

    // The settings of the colorant composition of a drawing in the rendering mode Colorants: the colorants whose
    // colorant separations the drawing multiplies into the image, and the receiver that takes them instead. The static
    // methods make the calls of a composition on a graphics target: on the encoding of the target that composes by
    // colorants, and deferred on a graphics target that defers a drawing, so that they run at the playback with the
    // encoding of the target that plays the drawing back (IDeferredDrawingTarget). In the rendering mode
    // PaletteColorOrder, and on a target without such an encoding, they draw as the drawing draws without them.
    public sealed class ColorantComposition
    {
        private readonly HashSet<Colorant> visibleColorants;
        private readonly IColorantSeparationReceiver receiver;

        // Make the settings of a colorant composition.
        // visibleColorants: the colorants whose colorant separations are multiplied into the image, or null for all
        // colorants.
        // receiver: the receiver of the colorant separations, which gets them in place of their composition into the
        //   surface, or null (RenderOptions.colorantSeparationReceiver).
        public ColorantComposition(IEnumerable<Colorant> visibleColorants, IColorantSeparationReceiver receiver = null)
        {
            this.visibleColorants = (visibleColorants != null) ? new HashSet<Colorant>(visibleColorants) : null;
            this.receiver = receiver;
        }

        // Whether the colorant separation of a colorant is tinted and multiplied into the image.
        // colorant: the colorant.
        public bool IsVisible(Colorant colorant)
        {
            return visibleColorants == null || visibleColorants.Contains(colorant);
        }

        // The receiver of the colorant separations, which gets them with the context layer in place of their composition
        // into the surface, or null. For a receiver, what the drawing draws beside the palette stack gives the shares of
        // cyan, magenta and yellow as the complements of its red, green and blue, and no black.
        public IColorantSeparationReceiver Receiver
        {
            get { return receiver; }
        }

        // Open the colorant composition of a drawing on a graphics target, in the rendering mode Colorants.
        // g: the graphics target.
        // renderOpts: the render options of the drawing.
        public static void Begin(IGraphicsTarget g, RenderOptions renderOpts)
        {
            if (renderOpts.renderingMode != RenderingMode.Colorants)
                return;

            IDeferredDrawingTarget deferredTarget = g as IDeferredDrawingTarget;
            if (deferredTarget != null) {
                deferredTarget.DrawDeferred(target => Begin(target, renderOpts));
                return;
            }

            IColorantCompositionEncoding encoding = GetEncoding(g);
            if (encoding != null)
                encoding.BeginColorantComposition(new ColorantComposition(renderOpts.visibleColorants, renderOpts.colorantSeparationReceiver));
        }

        // Draw what a drawing draws beside the palette stack on a graphics target, in its place among the palette colors.
        // On a target that defers a drawing, the rendering mode Colorants defers it too: the playback reads the map,
        // and draws without the cancellation of the drawing.
        // g: the graphics target.
        // renderOpts: the render options of the drawing.
        // map: the map whose layer or template is drawn, which the playback of a deferred drawing reads, or null for a
        //   drawing that reads no map.
        // throwOnCancel: the cancellation of the drawing, or null.
        // draw: the drawing, which gets the graphics target to draw on and the cancellation.
        public static void DrawBeside(IGraphicsTarget g, RenderOptions renderOpts, Map map, Action throwOnCancel, Action<IGraphicsTarget, Action> draw)
        {
            if (renderOpts.renderingMode != RenderingMode.Colorants) {
                draw(g, throwOnCancel);
                return;
            }

            IDeferredDrawingTarget deferredTarget = g as IDeferredDrawingTarget;
            if (deferredTarget != null) {
                deferredTarget.DrawDeferred(target => {
                    using ((map != null) ? (IDisposable)map.Read() : null)
                        DrawBeside(target, renderOpts, map, null, draw);
                });
                return;
            }

            IColorantCompositionEncoding encoding = GetEncoding(g);
            if (encoding != null)
                encoding.DrawBesideColorants(() => draw(g, throwOnCancel));
            else
                draw(g, throwOnCancel);
        }

        // Close the colorant composition of a drawing on a graphics target, in the rendering mode Colorants.
        // g: the graphics target.
        // renderOpts: the render options of the drawing.
        // compose: whether the colorants are composed into the surface, or dropped, as after a cancellation.
        public static void End(IGraphicsTarget g, RenderOptions renderOpts, bool compose)
        {
            if (renderOpts.renderingMode != RenderingMode.Colorants)
                return;

            IDeferredDrawingTarget deferredTarget = g as IDeferredDrawingTarget;
            if (deferredTarget != null) {
                deferredTarget.DrawDeferred(target => End(target, renderOpts, compose));
                return;
            }

            IColorantCompositionEncoding encoding = GetEncoding(g);
            if (encoding != null)
                encoding.EndColorantComposition(compose);
        }

        // The encoding of a graphics target that composes by colorants, or null.
        // g: the graphics target.
        private static IColorantCompositionEncoding GetEncoding(IGraphicsTarget g)
        {
            IPaletteStackEncodingProvider provider = g as IPaletteStackEncodingProvider;
            return (provider != null) ? provider.PaletteStackEncoding as IColorantCompositionEncoding : null;
        }
    }

    // A graphics target that shares its surface with an encoding, and gives the encoding to the drawing. The drawing of a
    // map writes its palette colors with the encoding (Map.Draw), and draws the templates, the image layer and the layout
    // layer on the graphics target.
    public interface IPaletteStackEncodingProvider
    {
        // The encoding that writes on the surface of the graphics target, or null when the target has none.
        IPaletteStackEncoding PaletteStackEncoding { get; }
    }

    // The transparency group of a palette color in a drawing, which pass 2 makes and an encoding writes. Its content is
    // the color C of the palette color (ColorValue) on the coverage of the palette color coverages of the symbols that
    // the rectangle of the drawing can show, in the order of the palette separation. The group is composited once onto
    // the backdrop with the opacity α of the palette color and the blend mode B that the overprint mode gives, so the
    // overlaps of the palette color do not get α twice. The encoding writes the clipping objects of the palette color
    // coverages at the resolution of the drawing (SymbolCoverage.GetClippingObjects(float)). In the rendering mode
    // Colorants, the color of the group in the colorant separation of each colorant is the share of the colorant in the
    // ink of the palette color that the group writes (InkComponents), and the group is composited in the blending color
    // space of the colorant, with α and B.
    public sealed class TransparencyGroup
    {
        private readonly SymColor color;
        private readonly Ink ink;
        private readonly bool knockout;
        private readonly PaintColor colorValue;
        private readonly RenderingMode renderingMode;
        private readonly float opacity;
        private readonly ColorBlendMode blendMode;
        private readonly bool keepsColorantsWithoutShare;
        private readonly float resolution;
        private readonly bool usePatternBrushes;
        private readonly bool patternsWithEachArea;
        private readonly bool useUnionForm;
        private readonly IEnumerable<SymbolCoverage> symbolCoverages;
        private readonly PaletteSeparation separation;

        // Make the transparency group of a palette color.
        // color: the palette color.
        // ink: the ink with which the drawing draws the palette color (RenderOptions.inkSource).
        // knockout: whether the palette color erases the colorants below it that the ink has no component for.
        // colorValue: the color C of the palette color in the drawing: the ink as one color (SymColor.GetColorValue).
        // renderingMode: the rendering mode of the drawing.
        // opacity: the opacity α of the palette color.
        // blendMode: the blend mode B that the overprint mode gives to the palette color.
        // keepsColorantsWithoutShare: whether a process colorant of which the palette color has no share stays as it is.
        // resolution: the resolution of the drawing: the size of a pixel, in paper coordinates.
        // usePatternBrushes: whether the encoding fills a regular clipped area pattern with a pattern brush where the
        //   brush is not too coarse (RenderOptions.usePatternBitmaps).
        // patternsWithEachArea: whether each area writes its own pattern fill, and not the area cluster once in its union
        //   (RenderOptions.patternsWithEachArea).
        // useUnionForm: whether an encoding that has a union form writes each palette cutter as one fill under its union
        //   (RenderOptions.useUnionForm).
        // symbolCoverages: the palette color coverages of the symbols in the group, in the order of the palette separation.
        //   Pass 2 gives them as the encoding reads them, and calls the cancellation of the drawing between them.
        // separation: the palette separation of the palette color, whose palette cutters give the area clusters of the
        //   palette color coverages.
        internal TransparencyGroup(SymColor color, Ink ink, bool knockout, PaintColor colorValue, RenderingMode renderingMode, float opacity, ColorBlendMode blendMode,
                                   bool keepsColorantsWithoutShare, float resolution, bool usePatternBrushes, bool patternsWithEachArea, bool useUnionForm, IEnumerable<SymbolCoverage> symbolCoverages,
                                   PaletteSeparation separation)
        {
            if (color == null)
                throw new ArgumentNullException(nameof(color));
            if (ink == null)
                throw new ArgumentNullException(nameof(ink));
            if (symbolCoverages == null)
                throw new ArgumentNullException(nameof(symbolCoverages));
            if (separation == null)
                throw new ArgumentNullException(nameof(separation));

            this.color = color;
            this.ink = ink;
            this.knockout = knockout;
            this.colorValue = colorValue;
            this.renderingMode = renderingMode;
            this.opacity = opacity;
            this.blendMode = blendMode;
            this.keepsColorantsWithoutShare = keepsColorantsWithoutShare;
            this.resolution = resolution;
            this.usePatternBrushes = usePatternBrushes;
            this.patternsWithEachArea = patternsWithEachArea;
            this.useUnionForm = useUnionForm;
            this.symbolCoverages = symbolCoverages;
            this.separation = separation;
        }

        // The palette color.
        public SymColor Color
        {
            get { return color; }
        }

        // The color C of the palette color in the rendering mode PaletteColorOrder: its ink as one color (SymColor.GetColorValue). An
        // encoding converts it as its graphics target converts the colors of the drawing (PaintColor.ToDisplayColor).
        public PaintColor ColorValue
        {
            get { return colorValue; }
        }

        // The rendering mode of the drawing (RenderOptions.renderingMode).
        public RenderingMode RenderingMode
        {
            get { return renderingMode; }
        }

        // The ink with which the drawing draws the palette color (IInkSource.GetInk).
        public Ink Ink
        {
            get { return ink; }
        }

        // The components of the ink. In the rendering mode Colorants, the group sets the colorant separation of each colorant by
        // its share with α and B. A colorant that is not a component is left as it is, or erased when the group has the knockout.
        public IReadOnlyList<InkComponent> InkComponents
        {
            get { return ink.Components; }
        }

        // Whether the group erases the colorants below it that its ink has no component for (IInkSource.HasKnockout).
        public bool Knockout
        {
            get { return knockout; }
        }

        // The opacity α of the palette color (SymColor.Opacity), from 0 to 1.
        public float Opacity
        {
            get { return opacity; }
        }

        // The blend mode B, which the overprint mode of the drawing gives to the palette color (RenderOptions.overprintMode).
        public ColorBlendMode BlendMode
        {
            get { return blendMode; }
        }

        // Whether a process colorant of which the palette color has the share 0 stays as it is below the group in a channel
        // that composites by the process colorants, as the PDF export of OCAD keeps it below a palette color with the
        // overprint flag (SymColor.OverPrint). The overprint mode ByPaletteColor takes this from the palette color, as it
        // takes B, and with the other overprint modes the share 0 erases the colorant.
        public bool KeepsColorantsWithoutShare
        {
            get { return keepsColorantsWithoutShare; }
        }

        // The resolution of the drawing: the size of a pixel, in paper coordinates (RenderOptions.minResolution).
        public float Resolution
        {
            get { return resolution; }
        }

        // Whether the encoding fills a regular clipped area pattern with a pattern brush of its pattern tile where the brush
        // is not too coarse at the resolution, as the old drawing does (RenderOptions.usePatternBitmaps). The SVG encoding
        // writes a pattern fill of vectors, and the Skia encoding draws a brush where its target supports one
        // (Skia_GraphicsTarget.SupportsPatternBrushes).
        public bool UsePatternBrushes
        {
            get { return usePatternBrushes; }
        }

        // Whether each area writes its own pattern fill, its hatchings and its clipped area patterns in the clip of the
        // area, and not the area cluster once in the union of its areas, as the SVG export writes them for a reader that
        // cannot fill an area with a pattern (RenderOptions.patternsWithEachArea). An encoding that writes dash patterns
        // then writes each run of dashes dash by dash, for a reader that cannot draw a dash pattern.
        public bool PatternsWithEachArea
        {
            get { return patternsWithEachArea; }
        }

        // Whether an encoding that has a union form writes each palette cutter of the group as one fill under its union
        // (PaletteCutter.Union), for the transparency flattening, and not each palette color coverage apart, as the union
        // form of the SVG export does (RenderOptions.useUnionForm). An encoding without a union form ignores it.
        public bool UseUnionForm
        {
            get { return useUnionForm; }
        }

        // The palette color coverages of the symbols that the rectangle of the drawing can show, in the order of the palette
        // separation. Pass 2 gives them as the encoding reads them, so an encoding reads them once.
        public IEnumerable<SymbolCoverage> SymbolCoverages
        {
            get { return symbolCoverages; }
        }

        // The area cluster of a palette color coverage of a hatching or a clipped area pattern (PaletteCutter.AreaClusters),
        // or null for a palette color coverage of the full coverage. An encoding writes the pattern of a cluster of several
        // areas once, in the union of its areas (AreaCluster.Union), when it reads the first of its palette color coverages
        // that the group gives, and the cluster gives all its palette color coverages, also those that the rectangle of the
        // drawing does not show.
        // coverage: a palette color coverage of the group.
        public AreaCluster GetAreaCluster(SymbolCoverage coverage)
        {
            return separation.GetAreaCluster(coverage);
        }

        // The palette separation of the palette color, whose palette cutters the encoding of the union form numbers.
        public PaletteSeparation Separation
        {
            get { return separation; }
        }

        // The palette cutter of a palette color coverage of the group. An encoding that writes the union form writes each
        // palette cutter once, when it reads the first of its palette color coverages that the group gives, and the union of
        // the palette cutter holds all its palette color coverages, also those that the rectangle of the drawing does not
        // show.
        // coverage: a palette color coverage of the group.
        public PaletteCutter GetPaletteCutter(SymbolCoverage coverage)
        {
            return separation.GetPaletteCutter(coverage);
        }

        // The blend mode B of a palette color in an overprint mode: Normal in the mode None, the blend mode of the palette
        // color in the mode ByPaletteColor, and Darken or Multiply for an overprint color in the modes Darken and Multiply.
        // color: the palette color.
        // overprintMode: the overprint mode.
        internal static ColorBlendMode GetBlendMode(SymColor color, OverprintMode overprintMode)
        {
            switch (overprintMode) {
                case OverprintMode.ByPaletteColor:
                    return color.BlendMode;
                case OverprintMode.Darken:
                    return color.OverPrint ? ColorBlendMode.Darken : ColorBlendMode.Normal;
                case OverprintMode.Multiply:
                    return color.OverPrint ? ColorBlendMode.Multiply : ColorBlendMode.Normal;
                default:
                    return ColorBlendMode.Normal;
            }
        }

        public override string ToString()
        {
            return string.Format("{0}, opacity {1}, {2}", color.Name, opacity, blendMode);
        }
    }

    // The kinds of the entries of a palette stack (PaletteStackEntry).
    public enum PaletteStackEntryKind
    {
        PaletteColor,       // A palette color of a map of the stack, whose transparency group pass 2 writes.
        ImageLayer,         // The image layer of a map of the stack (SymLayer.Image), which is drawn beside the stack.
        LayoutLayer,        // The layout layer of a map of the stack (SymLayer.Layout), which is drawn beside the stack. It is
                            // drawn when the map does not hide it (Map.HideLayout).
        Template,           // A template of a map of the stack that is not in the stack as a block: a template that is an
                            // image, or one that draws nothing, as a template that could not be loaded or a map past the
                            // depth of the templates. It is drawn beside the stack.
    }

    // The settings with which a drawing draws a map of a palette stack, and the templates of the map that are maps of the
    // stack: the intensity and the antialiasing of the graphics target, and the overprint mode that gives the blend modes B
    // of its palette colors. A setting that is null leaves the graphics target or the render options of the drawing as they
    // are.
    public sealed class PaletteStackMapSettings
    {
        // The settings that leave the graphics target and the render options as they are.
        public static readonly PaletteStackMapSettings Unchanged = new PaletteStackMapSettings(null, null, null);

        private readonly float? intensity;
        private readonly bool? antiAlias;
        private readonly OverprintMode? overprintMode;

        // Make the settings of a map of a palette stack.
        // intensity: the intensity of the graphics target while the map is drawn (IGraphicsTarget.Intensity), or null.
        // antiAlias: whether the map is drawn antialiased (IGraphicsTarget.PushAntiAliasing), or null.
        // overprintMode: the overprint mode of the palette colors of the map, or null for that of the render options.
        public PaletteStackMapSettings(float? intensity, bool? antiAlias, OverprintMode? overprintMode)
        {
            this.intensity = intensity;
            this.antiAlias = antiAlias;
            this.overprintMode = overprintMode;
        }

        // The intensity of the graphics target while the map is drawn, or null when the intensity stays as it is.
        public float? Intensity
        {
            get { return intensity; }
        }

        // Whether the map is drawn antialiased, or null when the antialiasing stays as it is.
        public bool? AntiAlias
        {
            get { return antiAlias; }
        }

        // The overprint mode of the palette colors of the map, or null when it is that of the render options of the drawing
        // (RenderOptions.overprintMode).
        public OverprintMode? OverprintMode
        {
            get { return overprintMode; }
        }

        public override string ToString()
        {
            return string.Format("intensity {0}, antialias {1}, overprint mode {2}", intensity, antiAlias, overprintMode);
        }
    }

    // A map of a palette stack: a Map whose palette colors are in the stack, and the settings with which the drawing draws
    // them and what the map draws beside the stack. A template that is an OCAD or Mapper map is a map of the stack of its
    // own, whose palette colors are a block of the stack below or above those of the map of the stack whose template it is
    // (TemplateOf). The drawing draws a template in the transformation of the template, with the settings of the map whose
    // template it is. The map of the stack refers to the Map and copies nothing of it.
    public sealed class PaletteStackMap
    {
        private readonly Map map;
        private readonly PaletteStackMapSettings settings;
        private readonly PaletteStackMap templateOf;
        private readonly OcadFileTemplate template;
        private readonly string label;

        // Make a map of a palette stack that is not a template of another map of the stack.
        // map: the map.
        // settings: the settings with which the drawing draws the map.
        public PaletteStackMap(Map map, PaletteStackMapSettings settings)
        {
            if (map == null)
                throw new ArgumentNullException(nameof(map));
            if (settings == null)
                throw new ArgumentNullException(nameof(settings));

            this.map = map;
            this.settings = settings;
        }

        // Make the map of a palette stack of a template that is a map.
        // template: the template, whose map and transformation the drawing draws.
        // label: the file name of the template.
        // templateOf: the map of the stack whose template it is.
        internal PaletteStackMap(OcadFileTemplate template, string label, PaletteStackMap templateOf)
        {
            this.map = template.Map;
            this.template = template;
            this.label = label;
            this.templateOf = templateOf;
        }

        // The map.
        public Map Map
        {
            get { return map; }
        }

        // The settings with which the drawing draws the map: those of the map whose template it is, for a template.
        public PaletteStackMapSettings Settings
        {
            get { return (templateOf != null) ? templateOf.Settings : settings; }
        }

        // The map of the stack whose template this map is, or null for a map that is no template of a map of the stack.
        public PaletteStackMap TemplateOf
        {
            get { return templateOf; }
        }

        // The file name of the template that this map is, which labels it in a graphics target that keeps the structure of
        // what it draws, or null for a map that is no template.
        public string Label
        {
            get { return label; }
        }

        // The template that this map is, or null: the key of the map in a graphics target that keeps the structure of what
        // it draws, and the transformation of the map in the drawing.
        internal OcadFileTemplate Template
        {
            get { return template; }
        }

        // The rectangle of a drawing in the coordinates of the map: for a template, the bounds of the rectangle in the inverse of
        // the transformation of the template.
        // rect: the rectangle, in the coordinates of the maps of the stack that are no templates.
        internal RectangleF ToMapCoordinates(RectangleF rect)
        {
            if (templateOf == null)
                return rect;
            Matrix inverse = template.Transform.Clone();
            inverse.Invert();
            return Geometry.BoundsOfTransformedRectangle(templateOf.ToMapCoordinates(rect), inverse);
        }

        public override string ToString()
        {
            return (label != null) ? string.Format("template {0}", label) : string.Format("map, {0}", Settings);
        }
    }

    // An entry of a palette stack: a palette color of a map of the stack, or what a map of the stack draws beside the stack
    // in its place: its image layer, its layout layer, or a template of it that is not in the stack as a block.
    public sealed class PaletteStackEntry
    {
        private readonly PaletteStackEntryKind kind;
        private readonly PaletteStackMap map;
        private readonly SymColor color;
        private readonly LoadedTemplate template;
        private readonly string templateLabel;
        private readonly int templateRecursionCount;

        // Make the entry of a palette color.
        // map: the map of the stack whose palette color it is.
        // color: the palette color.
        internal PaletteStackEntry(PaletteStackMap map, SymColor color)
        {
            this.kind = PaletteStackEntryKind.PaletteColor;
            this.map = map;
            this.color = color;
        }

        // Make the entry of the image layer or the layout layer of a map of the stack.
        // kind: ImageLayer or LayoutLayer.
        // map: the map of the stack.
        internal PaletteStackEntry(PaletteStackEntryKind kind, PaletteStackMap map)
        {
            this.kind = kind;
            this.map = map;
        }

        // Make the entry of a template that is drawn beside the stack.
        // map: the map of the stack whose template it is.
        // template: the template.
        // templateLabel: the file name of the template.
        // templateRecursionCount: the depth of the map of the stack among the templates, with which the template draws.
        internal PaletteStackEntry(PaletteStackMap map, LoadedTemplate template, string templateLabel, int templateRecursionCount)
        {
            this.kind = PaletteStackEntryKind.Template;
            this.map = map;
            this.template = template;
            this.templateLabel = templateLabel;
            this.templateRecursionCount = templateRecursionCount;
        }

        // The kind of the entry.
        public PaletteStackEntryKind Kind
        {
            get { return kind; }
        }

        // The map of the stack whose palette color, layer or template the entry is.
        public PaletteStackMap Map
        {
            get { return map; }
        }

        // The palette color of an entry of a palette color, or null.
        public SymColor Color
        {
            get { return color; }
        }

        // The file name of the template of an entry of a template, or null.
        public string TemplateLabel
        {
            get { return templateLabel; }
        }

        // The template of an entry of a template, or null.
        internal LoadedTemplate Template
        {
            get { return template; }
        }

        // The depth of the map of the stack among the templates, with which the template of the entry draws.
        internal int TemplateRecursionCount
        {
            get { return templateRecursionCount; }
        }

        public override string ToString()
        {
            switch (kind) {
                case PaletteStackEntryKind.PaletteColor:
                    return string.Format("palette color {0} ({1})", color.Name, map);
                case PaletteStackEntryKind.Template:
                    return string.Format("template {0} ({1})", templateLabel, map);
                default:
                    return string.Format("{0} ({1})", kind, map);
            }
        }
    }

    // A slice of a palette stack: its entries from Begin up to End, End not included, which a drawing draws apart from the
    // other entries, as MapDisplay draws its layers (MapDisplayLayer of PurplePenCore).
    public struct PaletteStackSlice : IEquatable<PaletteStackSlice>
    {
        private readonly int begin, end;

        // Make a slice.
        // begin: the index of its first entry.
        // end: the index after its last entry, at least begin.
        public PaletteStackSlice(int begin, int end)
        {
            if (begin < 0 || end < begin)
                throw new ArgumentOutOfRangeException(nameof(end));
            this.begin = begin;
            this.end = end;
        }

        // The index of the first entry.
        public int Begin
        {
            get { return begin; }
        }

        // The index after the last entry.
        public int End
        {
            get { return end; }
        }

        // The number of the entries.
        public int Count
        {
            get { return end - begin; }
        }

        public bool Equals(PaletteStackSlice other)
        {
            return begin == other.begin && end == other.end;
        }

        public override bool Equals(object obj)
        {
            return obj is PaletteStackSlice && Equals((PaletteStackSlice)obj);
        }

        public override int GetHashCode()
        {
            return begin * 397 ^ end;
        }

        public override string ToString()
        {
            return string.Format("[{0}, {1})", begin, end);
        }
    }

    // The palette stack: one order of the palette colors of the maps that a drawing draws, the course map among them, from
    // the bottom up, and in their places what the maps draw beside the stack (specification, sections 01, 02 and 04). An
    // entry of the stack is a palette color with its map of the stack, or the image layer, the layout layer or a template
    // that is not a map, of a map of the stack. The palette colors of a template that is an OCAD or Mapper map are a block
    // of the stack, below or above the palette colors of the map whose template it is (TemplateInfo.drawAboveMap), with the
    // image layer, the layout layer and the templates of the template. The stack can hold any order of the palette colors:
    // its maker gives the order (Builder). Pass 2 writes the transparency group of each palette color in the order of the
    // stack, and the drawing draws what is beside the stack in its place (Draw). The stack refers to the maps and their
    // palette colors, and copies nothing of them.
    public sealed class PaletteStack
    {
        private readonly PaletteStackEntry[] entries;

        // Make a palette stack of its entries.
        // entries: the entries, from the bottom up.
        private PaletteStack(List<PaletteStackEntry> entries)
        {
            this.entries = entries.ToArray();
        }

        // The entries of the stack, from the bottom up.
        public IReadOnlyList<PaletteStackEntry> Entries
        {
            get { return entries; }
        }

        // The slice of all the entries of the stack.
        public PaletteStackSlice All
        {
            get { return new PaletteStackSlice(0, entries.Length); }
        }

        // What each palette color of the stack draws in the visible symbols of its map: points, lines or areas, one or more of
        // them, or none. The stack reads the maps (Map.Read).
        // rect: the rectangle of a drawing that can show the symbols, in the coordinates of the maps that are no templates, or
        //   null for all the symbols.
        public IReadOnlyDictionary<SymColor, InkUse> FindInkUses(RectangleF? rect)
        {
            Dictionary<SymColor, InkUse> uses = new Dictionary<SymColor, InkUse>();
            foreach (IGrouping<PaletteStackMap, PaletteStackEntry> entriesOfMap in entries.Where(entry => entry.Kind == PaletteStackEntryKind.PaletteColor).GroupBy(entry => entry.Map)) {
                Map map = entriesOfMap.Key.Map;
                RectangleF? rectInMap = (rect != null) ? entriesOfMap.Key.ToMapCoordinates(rect.Value) : null;
                using (map.Read()) {
                    foreach (PaletteStackEntry entry in entriesOfMap)
                        uses[entry.Color] = uses.GetValueOrDefault(entry.Color) | map.GetInkUses(entry.Color, rectInMap);
                }
            }
            return uses;
        }

        // Does the stack have images beside its palette colors: templates that are images, or symbols of the image layers and the
        // layout layers of its maps? The stack reads the maps (Map.Read).
        // rect: the rectangle of a drawing that can show the images, in the coordinates of the maps that are no templates, or null
        //   for all the images.
        // isDrawn: whether a map is drawn, whose layers and templates are entries of the stack.
        public bool HasImages(RectangleF? rect, Func<Map, bool> isDrawn)
        {
            foreach (PaletteStackMap mapOfStack in entries.Select(entry => entry.Map).Distinct().Where(mapOfStack => isDrawn(mapOfStack.Map))) {
                RectangleF? rectInMap = (rect != null) ? mapOfStack.ToMapCoordinates(rect.Value) : null;
                using (mapOfStack.Map.Read()) {
                    if (mapOfStack.Map.HasImageSymbols(rectInMap) || entries.Any(entry => entry.Map == mapOfStack && entry.Template is BitmapTemplate && (rectInMap == null || entry.Template.GetBounds(entry.TemplateRecursionCount).IntersectsWith(rectInMap.Value))))
                        return true;
                }
            }
            return false;
        }

        // The entries of a slice of the stack, from the bottom up.
        // slice: the slice.
        public IReadOnlyList<PaletteStackEntry> EntriesOf(PaletteStackSlice slice)
        {
            CheckSlice(slice);
            return new ArraySegment<PaletteStackEntry>(entries, slice.Begin, slice.Count);
        }

        // Draw a slice of the stack, from the bottom up. Pass 2 writes the transparency groups of the consecutive
        // palette colors of a map of the stack with the encoding of the graphics target, as the drawing of the map
        // writes them (Map.DrawPaletteColors): a graphics target that defers a drawing gets them deferred, and a
        // graphics target without an encoding draws them with the old drawing code. The image layer and the layout
        // layer of a map are drawn with the old drawing code, and a template that is not a map draws itself, beside the
        // stack. The drawing draws each map of the stack with its settings: from the first entry of a map in the slice
        // to the entry after its last, the graphics target has the intensity and the antialiasing of the map, and its
        // palette colors have the blend modes of its overprint mode. The palette colors of a template that is a map are
        // drawn in the transformation of the template, and a graphics target that keeps the structure of what it draws
        // gets the template as a map of its own, labeled with the file name of the template
        // (IStructuredGraphicsTarget.BeginMap), as are the templates that are not maps. The maps of the stack that are
        // no templates must be read (Map.Read or Map.Write) while the drawing draws them. The drawing reads the maps of
        // the templates (Map.Read). In the rendering mode Colorants, the drawing of the slice is a colorant composition
        // (ColorantComposition), within the composition of a drawing in slices when one is open, and what is beside the
        // stack covers the colorants below it.
        // g: the graphics target.
        // slice: the slice.
        // rect: the rectangle of the drawing, in the coordinates of the maps that are no templates.
        // renderOpts: the render options of the drawing. The drawing reads the palette colors from the stack, and not the
        //   color range of the options (colorBeginDrawExclusive, colorEndDrawInclusive).
        // throwOnCancel: the cancellation of the drawing, or null.
        public void Draw(IGraphicsTarget g, PaletteStackSlice slice, RectangleF rect, RenderOptions renderOpts, Action throwOnCancel)
        {
            CheckSlice(slice);
            if (g == null)
                throw new ArgumentNullException(nameof(g));
            if (renderOpts == null)
                throw new ArgumentNullException(nameof(renderOpts));

            IStructuredGraphicsTarget structuredTarget = g as IStructuredGraphicsTarget;
            List<OpenMap> openMaps = new List<OpenMap>();
            bool drawn = false;
            ColorantComposition.Begin(g, renderOpts);
            try {
                int index = slice.Begin;
                while (index < slice.End) {
                    PaletteStackEntry entry = entries[index];
                    OpenMap open = OpenMapOf(g, structuredTarget, openMaps, entry.Map, rect, renderOpts, throwOnCancel);
                    Map map = entry.Map.Map;

                    if (entry.Kind == PaletteStackEntryKind.PaletteColor) {
                        // The consecutive palette colors of the map of the stack, which pass 2 writes together.
                        int runEnd = index + 1;
                        while (runEnd < slice.End && entries[runEnd].Kind == PaletteStackEntryKind.PaletteColor && entries[runEnd].Map == entry.Map)
                            ++runEnd;
                        List<SymColor> colors = new List<SymColor>(runEnd - index);
                        for (int i = index; i < runEnd; ++i)
                            colors.Add(entries[i].Color);

                        open.PrepareBoundsPen(g);
                        map.DrawPaletteColorsOfStack(g, colors, open.Rect, open.Options, throwOnCancel);
                        index = runEnd;
                        continue;
                    }

                    RectangleF openRect = open.Rect;
                    RenderOptions openOptions = open.Options;
                    switch (entry.Kind) {
                        case PaletteStackEntryKind.ImageLayer:
                            open.PrepareBoundsPen(g);
                            ColorantComposition.DrawBeside(g, openOptions, map, throwOnCancel, (target, cancel) => {
                                map.PrepareBoundsPen(target, openOptions);
                                map.DrawImageLayerOfStack(target, openRect, openOptions, cancel);
                            });
                            break;

                        case PaletteStackEntryKind.LayoutLayer:
                            open.PrepareBoundsPen(g);
                            ColorantComposition.DrawBeside(g, openOptions, map, throwOnCancel, (target, cancel) => {
                                map.PrepareBoundsPen(target, openOptions);
                                map.DrawLayoutLayerOfStack(target, openRect, openOptions, cancel);
                            });
                            break;

                        case PaletteStackEntryKind.Template:
                            if (structuredTarget != null)
                                structuredTarget.BeginMap(entry.Template, entry.TemplateLabel);
                            ColorantComposition.DrawBeside(g, openOptions, map, throwOnCancel,
                                                      (target, cancel) => entry.Template.Draw(target, openRect, openOptions, cancel, entry.TemplateRecursionCount));
                            if (structuredTarget != null)
                                structuredTarget.EndMap();
                            if (throwOnCancel != null)
                                throwOnCancel();
                            break;
                    }
                    ++index;
                }

                while (openMaps.Count > 0)
                    CloseMap(g, structuredTarget, openMaps, throwOnCancel);
                ColorantComposition.End(g, renderOpts, true);
                drawn = true;
            }
            finally {
                // A drawing that ends with an exception, as a cancellation, releases the maps of the templates that it
                // reads, drops the colorants that it composed, and makes no more drawing calls of the graphics target,
                // as the drawing of a map does.
                if (!drawn) {
                    for (int i = openMaps.Count - 1; i >= 0; --i)
                        openMaps[i].ReleaseMap();
                    ColorantComposition.End(g, renderOpts, false);
                }
            }
        }

        // Check that a slice is a slice of the stack.
        // slice: the slice.
        private void CheckSlice(PaletteStackSlice slice)
        {
            if (slice.End > entries.Length)
                throw new ArgumentOutOfRangeException(nameof(slice), "The slice is not a slice of the stack.");
        }

        // Open the drawing of a map of the stack and of the maps of the stack whose template it is, as far as they are not
        // open, after the drawing closes the maps that are open and of which the map is no template, and return the open
        // map.
        // g: the graphics target.
        // structuredTarget: the graphics target, when it keeps the structure of what it draws, or null.
        // openMaps: the maps whose drawing is open, from the outermost.
        // map: the map of the stack.
        // rect: the rectangle of the drawing.
        // renderOpts: the render options of the drawing.
        // throwOnCancel: the cancellation of the drawing, or null.
        private static OpenMap OpenMapOf(IGraphicsTarget g, IStructuredGraphicsTarget structuredTarget, List<OpenMap> openMaps, PaletteStackMap map,
                                         RectangleF rect, RenderOptions renderOpts, Action throwOnCancel)
        {
            if (openMaps.Count > 0 && openMaps[openMaps.Count - 1].Map == map)
                return openMaps[openMaps.Count - 1];

            // The map and the maps whose template it is, from the outermost.
            List<PaletteStackMap> chain = new List<PaletteStackMap>();
            for (PaletteStackMap current = map; current != null; current = current.TemplateOf)
                chain.Insert(0, current);

            int common = 0;
            while (common < openMaps.Count && common < chain.Count && openMaps[common].Map == chain[common])
                ++common;
            while (openMaps.Count > common)
                CloseMap(g, structuredTarget, openMaps, throwOnCancel);

            for (int i = common; i < chain.Count; ++i) {
                if (i == 0)
                    openMaps.Add(OpenMap.Open(g, chain[i], rect, renderOpts));
                else
                    openMaps.Add(OpenMap.OpenTemplate(g, structuredTarget, chain[i], rect, openMaps[i - 1]));
            }

            return openMaps[openMaps.Count - 1];
        }

        // Close the drawing of the innermost open map.
        // g: the graphics target.
        // structuredTarget: the graphics target, when it keeps the structure of what it draws, or null.
        // openMaps: the maps whose drawing is open, from the outermost.
        // throwOnCancel: the cancellation of the drawing, or null.
        private static void CloseMap(IGraphicsTarget g, IStructuredGraphicsTarget structuredTarget, List<OpenMap> openMaps, Action throwOnCancel)
        {
            OpenMap open = openMaps[openMaps.Count - 1];
            openMaps.RemoveAt(openMaps.Count - 1);
            open.Close(g, structuredTarget, throwOnCancel);
        }

        // The drawing of a map of the stack while it is open: the rectangle of the drawing in the coordinates of the map, the
        // render options with the overprint mode of the map, and what the drawing restores when it closes the map.
        private sealed class OpenMap
        {
            public readonly PaletteStackMap Map;
            public readonly RectangleF Rect;
            public readonly RenderOptions Options;
            private readonly float savedIntensity;
            private IDisposable mapRead;
            private bool boundsPenPrepared;

            // Make the drawing of a map that is open.
            private OpenMap(PaletteStackMap map, RectangleF rect, RenderOptions options, float savedIntensity, IDisposable mapRead)
            {
                Map = map;
                Rect = rect;
                Options = options;
                this.savedIntensity = savedIntensity;
                this.mapRead = mapRead;
            }

            // Open the drawing of a map of the stack that is no template: give the graphics target the intensity and the
            // antialiasing of the map, and the render options the overprint mode of the map, as its settings say.
            // g: the graphics target.
            // map: the map of the stack.
            // rect: the rectangle of the drawing.
            // renderOpts: the render options of the drawing.
            public static OpenMap Open(IGraphicsTarget g, PaletteStackMap map, RectangleF rect, RenderOptions renderOpts)
            {
                PaletteStackMapSettings settings = map.Settings;
                float savedIntensity = 0;
                if (settings.Intensity.HasValue) {
                    savedIntensity = g.Intensity;
                    g.Intensity = settings.Intensity.Value;
                }
                if (settings.AntiAlias.HasValue)
                    g.PushAntiAliasing(settings.AntiAlias.Value);

                RenderOptions options = renderOpts;
                if (settings.OverprintMode.HasValue && settings.OverprintMode.Value != renderOpts.overprintMode) {
                    options = renderOpts.Clone();
                    options.overprintMode = settings.OverprintMode.Value;
                }

                return new OpenMap(map, rect, options, savedIntensity, null);
            }

            // Open the drawing of a template that is a map, within the drawing of the map whose template it is, as the
            // drawing of a map draws its templates (OcadFileTemplate.Draw): a graphics target that keeps the structure of
            // what it draws begins the template as a map, and the drawing reads the map of the template and draws it in the
            // transformation of the template, in the rectangle that the inverse of the transformation bounds.
            // g: the graphics target.
            // structuredTarget: the graphics target, when it keeps the structure of what it draws, or null.
            // map: the map of the stack of the template.
            // rect: the rectangle of the drawing.
            // outer: the drawing of the map whose template it is.
            public static OpenMap OpenTemplate(IGraphicsTarget g, IStructuredGraphicsTarget structuredTarget, PaletteStackMap map, RectangleF rect, OpenMap outer)
            {
                if (structuredTarget != null)
                    structuredTarget.BeginMap(map.Template, map.Label);

                IDisposable mapRead = map.Map.Read();
                g.PushTransform(map.Template.Transform);
                return new OpenMap(map, map.ToMapCoordinates(rect), outer.Options, 0, mapRead);
            }

            // Make the pen of the bounds of the symbols of the map on the graphics target, before the first layer or palette
            // color of the map that the drawing draws, when the render options show the bounds, as the drawing of a map
            // makes it.
            // g: the graphics target.
            public void PrepareBoundsPen(IGraphicsTarget g)
            {
                if (!boundsPenPrepared) {
                    Map.Map.PrepareBoundsPen(g, Options);
                    boundsPenPrepared = true;
                }
            }

            // Close the drawing of the map: restore what the drawing changed when it opened the map, in the reverse order.
            // g: the graphics target.
            // structuredTarget: the graphics target, when it keeps the structure of what it draws, or null.
            // throwOnCancel: the cancellation of the drawing, or null.
            public void Close(IGraphicsTarget g, IStructuredGraphicsTarget structuredTarget, Action throwOnCancel)
            {
                if (Map.TemplateOf != null) {
                    g.PopTransform();
                    ReleaseMap();
                    if (structuredTarget != null)
                        structuredTarget.EndMap();
                    if (throwOnCancel != null)
                        throwOnCancel();
                }
                else {
                    PaletteStackMapSettings settings = Map.Settings;
                    if (settings.AntiAlias.HasValue)
                        g.PopAntiAliasing();
                    if (settings.Intensity.HasValue)
                        g.Intensity = savedIntensity;
                }
            }

            // Release the read of the map of a template, which the drawing holds while the map is open.
            public void ReleaseMap()
            {
                if (mapRead != null) {
                    mapRead.Dispose();
                    mapRead = null;
                }
            }
        }

        // The maker of a palette stack: it adds the parts of the maps of the stack, from the bottom up.
        public sealed class Builder
        {
            // The depth beyond which the templates that are maps are not drawn, which stops a template that has itself as
            // a template, directly or not (OcadFileTemplate.Draw).
            internal const int MaxTemplateRecursionCount = 15;

            private readonly List<PaletteStackEntry> entries = new List<PaletteStackEntry>();

            // Add a part of a map on top of the stack, and return the slice of its entries. The part holds the palette
            // colors of the map that it is given, in the order that it is given them; when the part holds the bottom of the
            // map, they are above the templates below the palette colors of the map and above its image layer; and when it
            // holds the top of the map, they are below its layout layer and the templates above its palette colors, as the
            // drawing of a map draws them (Map.Draw). A template that is an OCAD or Mapper map is a block of the stack, with
            // all its palette colors, and the image layer, the layout layer and the templates of its own. The map must be
            // read (Map.Read or Map.Write): the part loads its templates when they are not loaded. The part reads the maps
            // of the templates (Map.Read).
            // map: the map of the stack.
            // withBottom: whether the part holds the bottom of the map: the templates below its palette colors, and its
            //   image layer.
            // colors: palette colors of the map, in the order that they take in the stack.
            // withTop: whether the part holds the top of the map: its layout layer, and the templates above its palette
            //   colors.
            public PaletteStackSlice AddPart(PaletteStackMap map, bool withBottom, IEnumerable<SymColor> colors, bool withTop)
            {
                return AddPart(map, withBottom, colors, withTop, RenderTemplateOption.MapAndTemplates, 0);
            }

            // Add a part of a map on top of the stack, and return the slice of its entries, as AddPart above, with the
            // templates and the map that an option of the drawing draws, as the drawing of a map draws them (Map.Draw).
            // map: the map of the stack.
            // withBottom: whether the part holds the bottom of the map.
            // colors: palette colors of the map, in the order that they take in the stack.
            // withTop: whether the part holds the top of the map.
            // renderTemplates: whether the part holds the map, its templates, or both, also in the templates that are maps.
            //   Without the map, the part holds no palette color, no image layer and no layout layer.
            // templateRecursionCount: the depth of the map among the templates: 0 for a map that is no template.
            internal PaletteStackSlice AddPart(PaletteStackMap map, bool withBottom, IEnumerable<SymColor> colors, bool withTop,
                                               RenderTemplateOption renderTemplates, int templateRecursionCount)
            {
                if (map == null)
                    throw new ArgumentNullException(nameof(map));
                if (colors == null)
                    throw new ArgumentNullException(nameof(colors));

                int begin = entries.Count;
                bool withMap = (renderTemplates == RenderTemplateOption.MapAndTemplates || renderTemplates == RenderTemplateOption.MapOnly);
                bool withTemplates = (renderTemplates == RenderTemplateOption.MapAndTemplates || renderTemplates == RenderTemplateOption.TemplatesOnly);

                if (withBottom && withTemplates)
                    AddTemplates(map, false, renderTemplates, templateRecursionCount);

                if (withMap) {
                    if (withBottom)
                        entries.Add(new PaletteStackEntry(PaletteStackEntryKind.ImageLayer, map));
                    foreach (SymColor color in colors) {
                        if (color == null || color.ContainingMap != map.Map || color.Layer != SymLayer.Normal)
                            throw new ArgumentException("A palette color of the part is not a palette color of its map.", nameof(colors));
                        entries.Add(new PaletteStackEntry(map, color));
                    }
                    if (withTop)
                        entries.Add(new PaletteStackEntry(PaletteStackEntryKind.LayoutLayer, map));
                }

                if (withTop && withTemplates)
                    AddTemplates(map, true, renderTemplates, templateRecursionCount);

                return new PaletteStackSlice(begin, entries.Count);
            }

            // Add the visible templates of a map below or above its palette colors, from the bottom up. A template that is
            // an OCAD or Mapper map is a block of the stack, unless it is past the depth of the templates. The other
            // templates are entries of templates, beside the stack.
            // map: the map of the stack.
            // aboveMap: whether the templates above the palette colors of the map are added, or those below them.
            // renderTemplates: whether the blocks of the templates hold their maps, their templates, or both.
            // templateRecursionCount: the depth of the map among the templates.
            private void AddTemplates(PaletteStackMap map, bool aboveMap, RenderTemplateOption renderTemplates, int templateRecursionCount)
            {
                foreach (KeyValuePair<LoadedTemplate, string> loaded in map.Map.LoadVisibleTemplates()) {
                    LoadedTemplate template = loaded.Key;
                    if (template.DrawAboveMap != aboveMap)
                        continue;

                    OcadFileTemplate templateMap = template as OcadFileTemplate;
                    if (templateMap != null && templateRecursionCount <= MaxTemplateRecursionCount) {
                        PaletteStackMap stackMap = new PaletteStackMap(templateMap, loaded.Value, map);
                        using (templateMap.Map.Read())
                            AddPart(stackMap, true, templateMap.Map.AllColors, true, renderTemplates, templateRecursionCount + 1);
                    }
                    else {
                        entries.Add(new PaletteStackEntry(map, template, loaded.Value, templateRecursionCount));
                    }
                }
            }

            // The stack of the parts added, from the bottom up.
            public PaletteStack ToStack()
            {
                return new PaletteStack(entries);
            }
        }
    }
}
