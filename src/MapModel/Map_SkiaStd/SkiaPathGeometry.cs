using System;
using System.Collections.Generic;
using System.Drawing;

namespace PurplePen.MapModel
{
    using PurplePen.Graphics2D;
    using SkiaSharp;

    // The geometric conversions of Skia (IPathGeometry): the stroke shape of a path with SKPaint.GetFillPath, the union of
    // filled paths with the path operations of Skia, and the outlines of the glyphs of a text in the fonts that the Skia
    // graphics target and the Skia encoding draw it in. The paths of Skia keep lines, quadratic and cubic Bezier curves
    // and conics, and so do the results. Several threads can call the conversions at the same time: each call makes its
    // own paths and paints, and the fonts, which the conversions keep until they are disposed, are shared under a lock.
    public sealed class Skia_PathGeometry : IPathGeometry, IDisposable
    {
        // The fonts of the texts, by family, size and effects.
        private readonly Dictionary<(string, float, TextEffects), SkiaFont> fonts = new Dictionary<(string, float, TextEffects), SkiaFont>();

        // The stroke shape of a path for a pen without dashes, as the graphics target strokes the path: the outline that
        // SKPaint.GetFillPath makes with the paint of the pen (Skia_GraphicsTarget.MakePenPaint). Its resolution scale
        // (ResolutionScaleFor) keeps the outline within the tolerance.
        public IReadOnlyList<GraphicsPathPart> GetStrokeShape(IReadOnlyList<GraphicsPathPart> path, float width, LineCapMode caps, LineJoinMode join,
                                                              float miterLimit, float tolerance)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));

            using (SKPath source = Skia_GraphicsTarget.GetPath(new List<GraphicsPathPart>(path), AreaFillMode.Winding))
            using (SKPaint pen = Skia_GraphicsTarget.MakePenPaint(SKColors.Black, width, caps, join, miterLimit))
            using (SKPath outline = new SKPath()) {
                if (!pen.GetFillPath(source, outline, ResolutionScaleFor(tolerance)))
                    return Array.Empty<GraphicsPathPart>();
                return GetParts(outline);
            }
        }

        // The resolution scale of SKPaint.GetFillPath that keeps an outline within a tolerance. The stroker of Skia
        // approximates the offsets of the curves with quadratic Bezier curves, which it divides until they lie within a
        // quarter of the inverse of the resolution scale (SkStrokerPriv, fInvResScale). Phase 0 of the flattening work
        // measured it on a line of 0.35 mm: 0.158 mm at the scale 1, 0.0044 mm at 40 and 0.0006 mm at 400, each below
        // 1 / (4 × scale).
        // tolerance: the tolerance, in the coordinates of the path.
        internal static float ResolutionScaleFor(float tolerance)
        {
            if (!(tolerance > 0))
                throw new ArgumentOutOfRangeException(nameof(tolerance), "A tolerance is more than 0.");
            return 1 / (4 * tolerance);
        }

        // The union of filled paths, with the path operations of Skia (UnitePaths).
        public IReadOnlyList<GraphicsPathPart> Unite(IReadOnlyList<FilledPath> paths)
        {
            if (paths == null)
                throw new ArgumentNullException(nameof(paths));

            List<SKPath> skPaths = new List<SKPath>(paths.Count);
            try {
                foreach (FilledPath path in paths)
                    skPaths.Add(Skia_GraphicsTarget.GetPath(new List<GraphicsPathPart>(path.Parts), path.FillRule));
                using (SKPath union = UnitePaths(skPaths))
                    return (union == null) ? null : GetParts(union);
            }
            finally {
                foreach (SKPath skPath in skPaths)
                    skPath.Dispose();
            }
        }

        // The union of Skia paths, each with its fill type: each path made explicit with SKPath.Simplify, and the
        // explicit paths united by pairs, then the results by pairs, until one is left. Null when an operation gives no
        // result. The paths are not changed.
        // paths: the paths.
        internal static SKPath UnitePaths(IReadOnlyList<SKPath> paths)
        {
            List<SKPath> level = new List<SKPath>(paths.Count);
            try {
                foreach (SKPath path in paths) {
                    SKPath simple = path.Simplify();
                    if (simple == null)
                        return null;
                    level.Add(simple);
                }
                if (level.Count == 0)
                    return new SKPath();

                while (level.Count > 1) {
                    List<SKPath> next = new List<SKPath>((level.Count + 1) / 2);
                    for (int index = 0; index < level.Count; index += 2) {
                        if (index + 1 == level.Count) {
                            next.Add(level[index]);
                            level[index] = null;
                            continue;
                        }
                        SKPath pair = level[index].Op(level[index + 1], SKPathOp.Union);
                        if (pair == null) {
                            foreach (SKPath made in next)
                                made.Dispose();
                            return null;
                        }
                        next.Add(pair);
                    }
                    foreach (SKPath path in level)
                        path?.Dispose();
                    level = next;
                }

                SKPath union = level[0];
                level.Clear();
                return union;
            }
            finally {
                foreach (SKPath path in level)
                    path?.Dispose();
            }
        }

        // The outlines of the glyphs of a text, as the Skia graphics target and the Skia encoding draw the text: shaped
        // and with the fallback fonts of its font (EnhancedTypeface.GetTextPath).
        public IReadOnlyList<GraphicsPathPart> GetTextOutlines(string text, string fontFamily, float emHeight, TextEffects effects, PointF upperLeft)
        {
            if (text == null)
                throw new ArgumentNullException(nameof(text));
            if (fontFamily == null)
                throw new ArgumentNullException(nameof(fontFamily));

            lock (fonts) {
                SkiaFont font;
                if (!fonts.TryGetValue((fontFamily, emHeight, effects), out font)) {
                    font = new SkiaFont(fontFamily, emHeight, effects);
                    fonts.Add((fontFamily, emHeight, effects), font);
                }
                using (SKPath outlines = font.EnhancedTypeface.GetTextPath(text, new SKPoint(upperLeft.X, upperLeft.Y), font.EmHeight))
                    return GetParts(outlines);
            }
        }

        // The parts of a Skia path: its verbs in their order, each run of one kind of line or curve one part, with the
        // weights of its conics.
        // path: the path.
        internal static IReadOnlyList<GraphicsPathPart> GetParts(SKPath path)
        {
            List<GraphicsPathPart> parts = new List<GraphicsPathPart>();
            List<PointF> points = new List<PointF>();
            List<float> weights = new List<float>();
            GraphicsPathPartKind kind = GraphicsPathPartKind.Start;

            // Ends the part of lines or curves that is under way.
            void EndPart()
            {
                if (points.Count > 0)
                    parts.Add(new GraphicsPathPart(kind, points.ToArray(), (kind == GraphicsPathPartKind.Conics) ? weights.ToArray() : null));
                points.Clear();
                weights.Clear();
            }

            // Begins a part of a kind, unless one is under way.
            void ContinuePart(GraphicsPathPartKind partKind)
            {
                if (partKind != kind || points.Count == 0) {
                    EndPart();
                    kind = partKind;
                }
            }

            using (SKPath.RawIterator iterator = path.CreateRawIterator()) {
                SKPoint[] verbPoints = new SKPoint[4];
                SKPathVerb verb;
                while ((verb = iterator.Next(verbPoints)) != SKPathVerb.Done) {
                    switch (verb) {
                        case SKPathVerb.Move:
                            EndPart();
                            parts.Add(new GraphicsPathPart(GraphicsPathPartKind.Start, new PointF[] { ToPointF(verbPoints[0]) }));
                            break;
                        case SKPathVerb.Line:
                            ContinuePart(GraphicsPathPartKind.Lines);
                            points.Add(ToPointF(verbPoints[1]));
                            break;
                        case SKPathVerb.Quad:
                            ContinuePart(GraphicsPathPartKind.Quadratics);
                            points.Add(ToPointF(verbPoints[1]));
                            points.Add(ToPointF(verbPoints[2]));
                            break;
                        case SKPathVerb.Conic:
                            ContinuePart(GraphicsPathPartKind.Conics);
                            points.Add(ToPointF(verbPoints[1]));
                            points.Add(ToPointF(verbPoints[2]));
                            weights.Add(iterator.ConicWeight());
                            break;
                        case SKPathVerb.Cubic:
                            ContinuePart(GraphicsPathPartKind.Beziers);
                            points.Add(ToPointF(verbPoints[1]));
                            points.Add(ToPointF(verbPoints[2]));
                            points.Add(ToPointF(verbPoints[3]));
                            break;
                        case SKPathVerb.Close:
                            EndPart();
                            parts.Add(new GraphicsPathPart(GraphicsPathPartKind.Close, null));
                            break;
                    }
                }
            }
            EndPart();
            return parts.AsReadOnly();
        }

        // A point of System.Drawing from a point of Skia.
        private static PointF ToPointF(SKPoint point)
        {
            return new PointF(point.X, point.Y);
        }

        // Dispose the fonts.
        public void Dispose()
        {
            lock (fonts) {
                foreach (SkiaFont font in fonts.Values)
                    font.Dispose();
                fonts.Clear();
            }
        }
    }
}
