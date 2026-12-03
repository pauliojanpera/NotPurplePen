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
        // SKPaint.GetFillPath makes with the paint of the pen (Skia_GraphicsTarget.MakePenPaint), without the spikes of its
        // gentle inner joins (RemoveGentleJoinSpikes). Its resolution scale (ResolutionScaleFor) keeps the outline within
        // the tolerance.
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
                using (SKPath withoutSpikes = RemoveGentleJoinSpikes(outline, width / 2))
                    return GetParts(withoutSpikes);
            }
        }

        // The largest distance between the ends of the inner offsets at a join whose spike is left out, as a part of the
        // radius of the pen: a turn of the line of about 29 degrees.
        private const float GentleJoin = 0.5F;

        // The relative difference within which the lines of a spike are as long as the radius of the pen.
        private const float RadiusPrecision = 1E-3F;

        // A copy of an outline that the stroker of Skia made, without the spikes of its gentle inner joins. At each join,
        // the stroker takes the inner side through the point of the path, the pivot, and back (HandleInnerJoin in
        // SkStrokerPriv: a line to the pivot, and a line to the pivot minus the radius in the direction of the next
        // piece): a spike A → B → C whose lines are each as long as the radius. Where the line turns little, A and C lie
        // close together, and the path operations of Skia unite such a spike wrongly: the inner side of a contour line of
        // LordHill.ocd, between its spikes, became a straight line. A spike whose A and C lie closer than half the radius
        // is a line A → C: the thin triangle A B C lies within the distance of the radius from B, in the bands of the two
        // pieces of the line, so the stroke shape does not change. The spikes of the sharper joins stay.
        // outline: the outline.
        // radius: half the width of the pen.
        internal static SKPath RemoveGentleJoinSpikes(SKPath outline, float radius)
        {
            List<(SKPathVerb, SKPoint[], float)> verbs = new List<(SKPathVerb, SKPoint[], float)>();
            using (SKPath.RawIterator iterator = outline.CreateRawIterator()) {
                SKPoint[] points = new SKPoint[4];
                SKPathVerb verb;
                while ((verb = iterator.Next(points)) != SKPathVerb.Done)
                    verbs.Add((verb, (SKPoint[])points.Clone(), (verb == SKPathVerb.Conic) ? iterator.ConicWeight() : 0));
            }

            SKPath result = new SKPath();
            result.FillType = outline.FillType;
            for (int index = 0; index < verbs.Count; ++index) {
                (SKPathVerb verb, SKPoint[] points, float weight) = verbs[index];
                if (verb == SKPathVerb.Line && index + 1 < verbs.Count && verbs[index + 1].Item1 == SKPathVerb.Line) {
                    SKPoint a = points[0], b = points[1], c = verbs[index + 1].Item2[1];
                    float ab = SKPoint.Distance(a, b), bc = SKPoint.Distance(b, c);
                    float turn = (b.X - a.X) * (c.X - b.X) + (b.Y - a.Y) * (c.Y - b.Y);
                    if (Math.Abs(ab - radius) < radius * RadiusPrecision && Math.Abs(bc - radius) < radius * RadiusPrecision && turn < 0 &&
                        SKPoint.Distance(a, c) < radius * GentleJoin) {
                        result.LineTo(c);
                        ++index;
                        continue;
                    }
                }
                switch (verb) {
                    case SKPathVerb.Move:
                        result.MoveTo(points[0]);
                        break;
                    case SKPathVerb.Line:
                        result.LineTo(points[1]);
                        break;
                    case SKPathVerb.Quad:
                        result.QuadTo(points[1], points[2]);
                        break;
                    case SKPathVerb.Conic:
                        result.ConicTo(points[1], points[2], weight);
                        break;
                    case SKPathVerb.Cubic:
                        result.CubicTo(points[1], points[2], points[3]);
                        break;
                    case SKPathVerb.Close:
                        result.Close();
                        break;
                }
            }
            return result;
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

        // The union of filled paths, with the path operations of Skia (UnitePaths), after the conics of the paths are made
        // quadratic Bezier curves within the tolerance (MakeConicsQuadratic). The operations unite two conics that lie
        // nearly on one circle wrongly: the round caps of two strokes that meet at a point are such conics, whose centers
        // and radii differ by the rounding of floats, and the union of two contour lines of LordHill.ocd that meet so
        // left one of them out, without a failure. The same strokes with their conics made quadratic unite right. Each
        // operation is checked, and done again under a symmetry of the square where it fails (Operate).
        public IReadOnlyList<GraphicsPathPart> Unite(IReadOnlyList<FilledPath> paths, float tolerance)
        {
            if (paths == null)
                throw new ArgumentNullException(nameof(paths));

            List<SKPath> skPaths = new List<SKPath>(paths.Count);
            try {
                foreach (FilledPath path in paths) {
                    using (SKPath withConics = Skia_GraphicsTarget.GetPath(new List<GraphicsPathPart>(path.Parts), path.FillRule))
                        skPaths.Add(MakeConicsQuadratic(withConics, tolerance));
                }
                using (SKPath union = UnitePaths(skPaths, tolerance)) {
                    if (union == null)
                        return null;
                    // The path operations give a path to be filled under the even-odd rule, whose holes need not wind
                    // against their outlines (OrientForNonzero).
                    return OrientForNonzero(union);
                }
            }
            finally {
                foreach (SKPath skPath in skPaths)
                    skPath.Dispose();
            }
        }

        // The parts of a path that the path operations gave, under the even-odd rule, whose contours do not cross, with each
        // contour turned so that the nonzero rule fills the points that the even-odd rule fills: a contour winds positively
        // when an even number of the other contours enclose it, and negatively when an odd number do. The depth of a
        // contour is the number of the others that contain the middle of its first piece (SKPath.Contains), and its
        // direction is the sign of its area (SignedArea). ToWinding (AsWinding of the path operations) does not find the
        // nesting where two contours touch at a point, as the contours of a union can: the union of the contour lines of
        // LordHill.ocd was right under the even-odd rule and wrong after ToWinding under the nonzero rule.
        // path: the path.
        internal static IReadOnlyList<GraphicsPathPart> OrientForNonzero(SKPath path)
        {
            List<List<(SKPathVerb, SKPoint[])>> contours = new List<List<(SKPathVerb, SKPoint[])>>();
            using (SKPath.RawIterator iterator = path.CreateRawIterator()) {
                SKPoint[] points = new SKPoint[4];
                SKPathVerb verb;
                while ((verb = iterator.Next(points)) != SKPathVerb.Done) {
                    if (verb == SKPathVerb.Move)
                        contours.Add(new List<(SKPathVerb, SKPoint[])>());
                    if (verb == SKPathVerb.Conic)
                        throw new InvalidOperationException("The union has no conics: they are made quadratic first.");
                    contours[contours.Count - 1].Add((verb, (SKPoint[])points.Clone()));
                }
            }

            List<SKPath> contourPaths = new List<SKPath>(contours.Count);
            try {
                foreach (List<(SKPathVerb, SKPoint[])> contour in contours)
                    contourPaths.Add(MakeContour(contour, false));
                List<GraphicsPathPart> parts = new List<GraphicsPathPart>();
                for (int index = 0; index < contours.Count; ++index) {
                    SKPoint inside = MiddleOfFirstPiece(contours[index]);
                    int depth = 0;
                    for (int other = 0; other < contours.Count; ++other) {
                        if (other != index && contourPaths[other].Bounds.Contains(inside) && contourPaths[other].Contains(inside.X, inside.Y))
                            ++depth;
                    }
                    bool positive = SignedArea(contours[index]) > 0;
                    bool turn = positive != (depth % 2 == 0);
                    using (SKPath oriented = MakeContour(contours[index], turn))
                        parts.AddRange(GetParts(oriented));
                }
                return parts.AsReadOnly();
            }
            finally {
                foreach (SKPath contourPath in contourPaths)
                    contourPath.Dispose();
            }
        }

        // The path of one contour, closed, in its direction or turned around.
        // contour: the verbs of the contour, from its move.
        // turn: whether the path runs the other way.
        private static SKPath MakeContour(List<(SKPathVerb, SKPoint[])> contour, bool turn)
        {
            SKPath path = new SKPath();
            path.FillType = SKPathFillType.Winding;
            if (!turn) {
                foreach ((SKPathVerb verb, SKPoint[] points) in contour) {
                    switch (verb) {
                        case SKPathVerb.Move: path.MoveTo(points[0]); break;
                        case SKPathVerb.Line: path.LineTo(points[1]); break;
                        case SKPathVerb.Quad: path.QuadTo(points[1], points[2]); break;
                        case SKPathVerb.Cubic: path.CubicTo(points[1], points[2], points[3]); break;
                    }
                }
                path.Close();
                return path;
            }

            // Turned: from the end of the last piece, each piece from its end back to its start.
            List<(SKPathVerb, SKPoint[])> pieces = contour.FindAll(piece => piece.Item1 == SKPathVerb.Line || piece.Item1 == SKPathVerb.Quad ||
                                                                                piece.Item1 == SKPathVerb.Cubic);
            if (pieces.Count == 0)
                return path;
            (SKPathVerb lastVerb, SKPoint[] lastPoints) = pieces[pieces.Count - 1];
            path.MoveTo(lastPoints[(lastVerb == SKPathVerb.Line) ? 1 : (lastVerb == SKPathVerb.Quad) ? 2 : 3]);
            for (int index = pieces.Count - 1; index >= 0; --index) {
                (SKPathVerb verb, SKPoint[] points) = pieces[index];
                switch (verb) {
                    case SKPathVerb.Line: path.LineTo(points[0]); break;
                    case SKPathVerb.Quad: path.QuadTo(points[1], points[0]); break;
                    case SKPathVerb.Cubic: path.CubicTo(points[2], points[1], points[0]); break;
                }
            }
            path.Close();
            return path;
        }

        // The point in the middle of the first piece of a contour, which lies on the contour and on no other contour of a
        // union, whose contours meet only at the ends of pieces.
        // contour: the verbs of the contour, from its move.
        private static SKPoint MiddleOfFirstPiece(List<(SKPathVerb, SKPoint[])> contour)
        {
            foreach ((SKPathVerb verb, SKPoint[] p) in contour) {
                switch (verb) {
                    case SKPathVerb.Line:
                        return new SKPoint((p[0].X + p[1].X) / 2, (p[0].Y + p[1].Y) / 2);
                    case SKPathVerb.Quad:
                        return new SKPoint((p[0].X + 2 * p[1].X + p[2].X) / 4, (p[0].Y + 2 * p[1].Y + p[2].Y) / 4);
                    case SKPathVerb.Cubic:
                        return new SKPoint((p[0].X + 3 * p[1].X + 3 * p[2].X + p[3].X) / 8, (p[0].Y + 3 * p[1].Y + 3 * p[2].Y + p[3].Y) / 8);
                }
            }
            return contour[0].Item2[0];
        }

        // The signed area of a closed contour of lines, quadratic and cubic Bezier curves, which Green's theorem gives
        // exactly: ½ ∮ (x dy - y dx), for a line (P0 × P1) / 2, for a quadratic curve (2·P0 × P1 + P0 × P2 + 2·P1 × P2) / 6,
        // and for a cubic curve (6·P0 × P1 + 3·P0 × P2 + P0 × P3 + 3·P1 × P2 + 3·P1 × P3 + 6·P2 × P3) / 20, where × is the
        // cross product of the points as vectors. The contour is closed by a line to its start.
        // contour: the verbs of the contour, from its move.
        private static double SignedArea(List<(SKPathVerb, SKPoint[])> contour)
        {
            double Cross(SKPoint a, SKPoint b) => (double)a.X * b.Y - (double)a.Y * b.X;
            double area = 0;
            SKPoint start = contour[0].Item2[0], end = start;
            foreach ((SKPathVerb verb, SKPoint[] p) in contour) {
                switch (verb) {
                    case SKPathVerb.Line:
                        area += Cross(p[0], p[1]) / 2;
                        end = p[1];
                        break;
                    case SKPathVerb.Quad:
                        area += (2 * Cross(p[0], p[1]) + Cross(p[0], p[2]) + 2 * Cross(p[1], p[2])) / 6;
                        end = p[2];
                        break;
                    case SKPathVerb.Cubic:
                        area += (6 * Cross(p[0], p[1]) + 3 * Cross(p[0], p[2]) + Cross(p[0], p[3]) + 3 * Cross(p[1], p[2]) + 3 * Cross(p[1], p[3]) +
                                 6 * Cross(p[2], p[3])) / 20;
                        end = p[3];
                        break;
                }
            }
            return area + Cross(end, start) / 2;
        }

        // The symmetries of the square other than none, each of which takes floats to floats exactly: the quarter turns,
        // (x, y) to (-y, x), (-x, -y) and (y, -x), and the reflections, (x, y) to (-x, y), (x, -y), (y, x) and (-y, -x).
        private static readonly SKMatrix[] Symmetries = {
            new SKMatrix(0, -1, 0, 1, 0, 0, 0, 0, 1),
            new SKMatrix(-1, 0, 0, 0, -1, 0, 0, 0, 1),
            new SKMatrix(0, 1, 0, -1, 0, 0, 0, 0, 1),
            new SKMatrix(-1, 0, 0, 0, 1, 0, 0, 0, 1),
            new SKMatrix(1, 0, 0, 0, -1, 0, 0, 0, 1),
            new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            new SKMatrix(0, -1, 0, -1, 0, 0, 0, 0, 1),
        };

        // The distance from the edges of the operands of a path operation, in tolerances, beyond which a line of its result
        // is not a piece of an edge. The path operations make short pieces of curves lines: in the yellow of McHugh
        // Creek.omap, lines up to 0.019 mm long lay up to 0.00045 mm from their curves at the tolerance 0.0001 mm. A line
        // with which they close a contour wrongly crosses the shape, far from its edges.
        private const float LineDistanceInTolerances = 10;

        // The result of a path operation on Skia paths whose lines lie on the edges of the paths (Boundaries.Hold): the
        // result of the operation on the paths as they are, or else on the paths under each symmetry of the square in
        // turn, taken back, until one holds. When none holds, the result on the paths as they are, or else the first
        // result under a symmetry, or null when there is none. The path operations sweep the plane along an axis, so a
        // symmetry gives them another order of the same edges. Where they assign the windings wrongly, they give no
        // result, or a result whose contour they close with a straight line on no edge of the operands, without a failure:
        // the union of two contour lines of LordHill.ocd gave no result as they were, and a right one turned by 90 or 180
        // degrees; the simplification of the stroke shape of a cliff of McHugh Creek.omap, which turns tighter than the
        // radius of its pen, gave such a line as it was and turned by 90 degrees, and a right result turned by 180 or 270
        // degrees or reflected.
        // operation: the operation, on the paths in their order.
        // paths: the paths.
        // tolerance: the tolerance of the union, in the coordinates of the paths.
        private static SKPath Operate(Func<SKPath[], SKPath> operation, SKPath[] paths, float tolerance)
        {
            Boundaries boundaries = null;
            SKPath kept = operation(paths);
            if (kept != null && (boundaries = new Boundaries(paths, LineDistanceInTolerances * tolerance)).Hold(kept))
                return kept;

            foreach (SKMatrix symmetry in Symmetries) {
                SKMatrix back;
                symmetry.TryInvert(out back);
                SKPath[] moved = new SKPath[paths.Length];
                SKPath result;
                try {
                    for (int index = 0; index < paths.Length; ++index) {
                        moved[index] = new SKPath(paths[index]);
                        moved[index].Transform(symmetry);
                    }
                    result = operation(moved);
                }
                finally {
                    foreach (SKPath path in moved)
                        path?.Dispose();
                }
                if (result == null)
                    continue;
                result.Transform(back);
                if ((boundaries ?? (boundaries = new Boundaries(paths, LineDistanceInTolerances * tolerance))).Hold(result)) {
                    kept?.Dispose();
                    return result;
                }
                if (kept == null)
                    kept = result;
                else
                    result.Dispose();
            }
            return kept;
        }

        // The edges of Skia paths in the cells of a grid: the lines in pieces no longer than a cell, and the curves halved
        // until each piece is no larger than a cell, each piece in the cells that it touches within the tolerance. A line
        // of the result of a path operation on the paths is a piece of one of their edges, so each of its points lies
        // within the tolerance of an edge (Hold). The distance of a point from a curve is found by halving the curve near
        // the point until the pieces lie within a quarter of the tolerance of their chords.
        private sealed class Boundaries
        {
            private readonly float tolerance;
            private readonly float cellSize;
            private readonly Dictionary<long, List<SKPoint[]>> cells = new Dictionary<long, List<SKPoint[]>>();
            private readonly Dictionary<SKPoint[], float> weights = new Dictionary<SKPoint[], float>();  // Of the pieces of conics.

            // The edges of paths.
            // paths: the paths.
            // tolerance: the largest distance of a point of a line of a result from an edge, in the coordinates of the
            // paths.
            public Boundaries(SKPath[] paths, float tolerance)
            {
                this.tolerance = tolerance;
                SKRect bounds = SKRect.Empty;
                foreach (SKPath path in paths)
                    bounds = bounds.IsEmpty ? path.Bounds : SKRect.Union(bounds, path.Bounds);
                // At most 1 024 cells across, each at least 256 tolerances wide.
                cellSize = Math.Max(256 * tolerance, Math.Max(bounds.Width, bounds.Height) / 1024);

                foreach (SKPath path in paths) {
                    using (SKPath.RawIterator iterator = path.CreateRawIterator()) {
                        SKPoint[] points = new SKPoint[4];
                        SKPoint start = SKPoint.Empty, current = SKPoint.Empty;
                        SKPathVerb verb;
                        while ((verb = iterator.Next(points)) != SKPathVerb.Done) {
                            switch (verb) {
                                case SKPathVerb.Move:
                                    AddLine(current, start);
                                    start = current = points[0];
                                    break;
                                case SKPathVerb.Line:
                                    AddLine(points[0], points[1]);
                                    current = points[1];
                                    break;
                                case SKPathVerb.Quad:
                                    AddCurve(new SKPoint[] { points[0], points[1], points[2] }, 1, 0);
                                    current = points[2];
                                    break;
                                case SKPathVerb.Conic:
                                    AddCurve(new SKPoint[] { points[0], points[1], points[2] }, iterator.ConicWeight(), 0);
                                    current = points[2];
                                    break;
                                case SKPathVerb.Cubic:
                                    AddCurve(new SKPoint[] { points[0], points[1], points[2], points[3] }, 1, 0);
                                    current = points[3];
                                    break;
                                case SKPathVerb.Close:
                                    AddLine(current, start);
                                    current = start;
                                    break;
                            }
                        }
                        AddLine(current, start);
                    }
                }
            }

            // Whether each line of a path lies on the edges: the points at a quarter, a half and three quarters of each
            // line, the lines that close its contours included, lie within the tolerance of an edge. A line no longer
            // than the tolerance is not looked at.
            // path: the path.
            public bool Hold(SKPath path)
            {
                using (SKPath.RawIterator iterator = path.CreateRawIterator()) {
                    SKPoint[] points = new SKPoint[4];
                    SKPoint start = SKPoint.Empty, current = SKPoint.Empty;
                    SKPathVerb verb;
                    while ((verb = iterator.Next(points)) != SKPathVerb.Done) {
                        switch (verb) {
                            case SKPathVerb.Move:
                                if (!HoldLine(current, start))
                                    return false;
                                start = current = points[0];
                                break;
                            case SKPathVerb.Line:
                                if (!HoldLine(points[0], points[1]))
                                    return false;
                                current = points[1];
                                break;
                            case SKPathVerb.Quad:
                            case SKPathVerb.Conic:
                                current = points[2];
                                break;
                            case SKPathVerb.Cubic:
                                current = points[3];
                                break;
                            case SKPathVerb.Close:
                                if (!HoldLine(current, start))
                                    return false;
                                current = start;
                                break;
                        }
                    }
                    return HoldLine(current, start);
                }
            }

            // Whether a line lies on the edges, or is no longer than the tolerance.
            private bool HoldLine(SKPoint from, SKPoint to)
            {
                if (SKPoint.Distance(from, to) <= tolerance)
                    return true;
                for (int quarter = 1; quarter <= 3; ++quarter) {
                    SKPoint point = new SKPoint(from.X + (to.X - from.X) * quarter / 4, from.Y + (to.Y - from.Y) * quarter / 4);
                    if (!IsNear(point))
                        return false;
                }
                return true;
            }

            // Whether a point lies within the tolerance of an edge.
            private bool IsNear(SKPoint point)
            {
                List<SKPoint[]> pieces;
                if (!cells.TryGetValue(KeyOf((int)Math.Floor(point.X / cellSize), (int)Math.Floor(point.Y / cellSize)), out pieces))
                    return false;
                foreach (SKPoint[] piece in pieces) {
                    float weight;
                    if (piece.Length == 2 ? Distance(point, piece[0], piece[1]) <= tolerance
                                          : IsNearCurve(point, piece, weights.TryGetValue(piece, out weight) ? weight : 1, 0))
                        return true;
                }
                return false;
            }

            // Whether a point lies within the tolerance of a curve: not when it lies farther than the tolerance from the
            // bounds of the control points, and, when the curve lies within a quarter of the tolerance of its chord, when it
            // lies within the tolerance of the chord; otherwise when it lies near one of the halves of the curve.
            private bool IsNearCurve(SKPoint point, SKPoint[] points, float weight, int depth)
            {
                SKRect bounds = BoundsOf(points);
                if (point.X < bounds.Left - tolerance || point.X > bounds.Right + tolerance || point.Y < bounds.Top - tolerance ||
                    point.Y > bounds.Bottom + tolerance)
                    return false;
                double flatness = Flatness(points, weight);
                if (flatness <= tolerance / 4 || depth >= 24)
                    return Distance(point, points[0], points[points.Length - 1]) <= tolerance + flatness;
                SKPoint[] first, second;
                float halfWeight;
                Halve(points, weight, out first, out second, out halfWeight);
                return IsNearCurve(point, first, halfWeight, depth + 1) || IsNearCurve(point, second, halfWeight, depth + 1);
            }

            // Add a line in pieces no longer than a cell. A line of length 0 adds nothing: its point is the end of
            // another edge.
            private void AddLine(SKPoint from, SKPoint to)
            {
                if (from == to)
                    return;
                int count = Math.Max(1, (int)Math.Ceiling(SKPoint.Distance(from, to) / cellSize));
                SKPoint previous = from;
                for (int index = 1; index <= count; ++index) {
                    SKPoint next = (index == count) ? to : new SKPoint(from.X + (to.X - from.X) * index / count, from.Y + (to.Y - from.Y) * index / count);
                    AddToCells(new SKPoint[] { previous, next });
                    previous = next;
                }
            }

            // Add a curve, halved until each piece is no larger than a cell.
            private void AddCurve(SKPoint[] points, float weight, int depth)
            {
                SKRect bounds = BoundsOf(points);
                if (Math.Max(bounds.Width, bounds.Height) <= cellSize || depth >= 24) {
                    if (weight != 1)
                        weights[points] = weight;
                    AddToCells(points);
                    return;
                }
                SKPoint[] first, second;
                float halfWeight;
                Halve(points, weight, out first, out second, out halfWeight);
                AddCurve(first, halfWeight, depth + 1);
                AddCurve(second, halfWeight, depth + 1);
            }

            // Add a piece of an edge to the cells that the bounds of its points touch within the tolerance.
            private void AddToCells(SKPoint[] piece)
            {
                SKRect bounds = BoundsOf(piece);
                int left = (int)Math.Floor((bounds.Left - tolerance) / cellSize), right = (int)Math.Floor((bounds.Right + tolerance) / cellSize);
                int top = (int)Math.Floor((bounds.Top - tolerance) / cellSize), bottom = (int)Math.Floor((bounds.Bottom + tolerance) / cellSize);
                for (int x = left; x <= right; ++x) {
                    for (int y = top; y <= bottom; ++y) {
                        List<SKPoint[]> pieces;
                        if (!cells.TryGetValue(KeyOf(x, y), out pieces)) {
                            pieces = new List<SKPoint[]>();
                            cells.Add(KeyOf(x, y), pieces);
                        }
                        pieces.Add(piece);
                    }
                }
            }

            private static long KeyOf(int x, int y)
            {
                return ((long)x << 32) | (uint)y;
            }

            // The bounds of points.
            private static SKRect BoundsOf(SKPoint[] points)
            {
                float left = points[0].X, top = points[0].Y, right = left, bottom = top;
                for (int index = 1; index < points.Length; ++index) {
                    left = Math.Min(left, points[index].X);
                    right = Math.Max(right, points[index].X);
                    top = Math.Min(top, points[index].Y);
                    bottom = Math.Max(bottom, points[index].Y);
                }
                return new SKRect(left, top, right, bottom);
            }

            // A bound of the distance of a curve from its chord: a quarter of the length of the second difference of its
            // control points, three times as much for a cubic curve, and the weight of a conic times as much when it is
            // more than 1.
            private static double Flatness(SKPoint[] p, float weight)
            {
                double second = SecondDifference(p[0], p[1], p[2]);
                if (p.Length == 4)
                    second = 3 * Math.Max(second, SecondDifference(p[1], p[2], p[3]));
                return second * Math.Max(1, weight) / 4;
            }

            // The length of the second difference of three points: P0 - 2·P1 + P2.
            private static double SecondDifference(SKPoint p0, SKPoint p1, SKPoint p2)
            {
                double x = (double)p0.X - 2.0 * p1.X + p2.X, y = (double)p0.Y - 2.0 * p1.Y + p2.Y;
                return Math.Sqrt(x * x + y * y);
            }

            // The halves of a curve at the parameter 1/2 (de Casteljau), and the weight of the halves of a conic, which
            // is 1 for a quadratic curve.
            private static void Halve(SKPoint[] p, float weight, out SKPoint[] first, out SKPoint[] second, out float halfWeight)
            {
                if (p.Length == 4) {
                    SKPoint ab = Middle(p[0], p[1]), bc = Middle(p[1], p[2]), cd = Middle(p[2], p[3]);
                    SKPoint abc = Middle(ab, bc), bcd = Middle(bc, cd), middle = Middle(abc, bcd);
                    first = new SKPoint[] { p[0], ab, abc, middle };
                    second = new SKPoint[] { middle, bcd, cd, p[3] };
                    halfWeight = 1;
                    return;
                }
                SKPoint firstControl, middlePoint, secondControl;
                DivideConic(p[0], p[1], p[2], weight, out firstControl, out middlePoint, out secondControl, out halfWeight);
                first = new SKPoint[] { p[0], firstControl, middlePoint };
                second = new SKPoint[] { middlePoint, secondControl, p[2] };
            }

            private static SKPoint Middle(SKPoint a, SKPoint b)
            {
                return new SKPoint((a.X + b.X) / 2, (a.Y + b.Y) / 2);
            }

            // The distance of a point from a segment.
            private static double Distance(SKPoint point, SKPoint from, SKPoint to)
            {
                double dx = (double)to.X - from.X, dy = (double)to.Y - from.Y;
                double lengthSquared = dx * dx + dy * dy;
                double t = (lengthSquared == 0) ? 0 : Math.Max(0, Math.Min(1, (((double)point.X - from.X) * dx + ((double)point.Y - from.Y) * dy) / lengthSquared));
                double x = from.X + t * dx - point.X, y = from.Y + t * dy - point.Y;
                return Math.Sqrt(x * x + y * y);
            }
        }

        // A copy of a Skia path whose conics are quadratic Bezier curves within a tolerance. Skia estimates the distance of
        // a conic from the 2^n quadratic curves that approximate it (SkConic::computeQuadPOW2): |k·(P0 - 2·P1 + P2)| / 4^n,
        // where k = (w - 1) / (4·(1 + w)). It makes at most 2^5 of them, so a conic that needs more is divided in halves
        // first (DivideConic).
        // path: the path.
        // tolerance: the largest distance of a quadratic curve from its conic, in the coordinates of the path.
        internal static SKPath MakeConicsQuadratic(SKPath path, float tolerance)
        {
            SKPath result = new SKPath();
            result.FillType = path.FillType;
            using (SKPath.RawIterator iterator = path.CreateRawIterator()) {
                SKPoint[] points = new SKPoint[4];
                SKPathVerb verb;
                while ((verb = iterator.Next(points)) != SKPathVerb.Done) {
                    switch (verb) {
                        case SKPathVerb.Move:
                            result.MoveTo(points[0]);
                            break;
                        case SKPathVerb.Line:
                            result.LineTo(points[1]);
                            break;
                        case SKPathVerb.Quad:
                            result.QuadTo(points[1], points[2]);
                            break;
                        case SKPathVerb.Conic:
                            AddConicAsQuadratics(result, points[0], points[1], points[2], iterator.ConicWeight(), tolerance);
                            break;
                        case SKPathVerb.Cubic:
                            result.CubicTo(points[1], points[2], points[3]);
                            break;
                        case SKPathVerb.Close:
                            result.Close();
                            break;
                    }
                }
            }
            return result;
        }

        // The most quadratic curves of a conic that Skia makes, as a power of 2 (SkConic, kMaxConicToQuadPOW2).
        private const int MostQuadraticsAsPowerOf2 = 5;

        // Add a conic to a path as quadratic Bezier curves within a tolerance.
        // path: the path, whose last point is the start of the conic.
        // start, control, end: the points of the conic.
        // weight: its weight.
        // tolerance: the largest distance of a quadratic curve from the conic.
        private static void AddConicAsQuadratics(SKPath path, SKPoint start, SKPoint control, SKPoint end, float weight, float tolerance)
        {
            double k = (weight - 1) / (4.0 * (1 + weight));
            double x = k * (start.X - 2.0 * control.X + end.X), y = k * (start.Y - 2.0 * control.Y + end.Y);
            double distance = Math.Sqrt(x * x + y * y);
            int powerOf2 = 0;
            while (distance > tolerance && powerOf2 <= MostQuadraticsAsPowerOf2) {
                distance /= 4;
                ++powerOf2;
            }
            if (powerOf2 > MostQuadraticsAsPowerOf2) {
                SKPoint middle, firstControl, secondControl;
                float halfWeight;
                DivideConic(start, control, end, weight, out firstControl, out middle, out secondControl, out halfWeight);
                AddConicAsQuadratics(path, start, firstControl, middle, halfWeight, tolerance);
                AddConicAsQuadratics(path, middle, secondControl, end, halfWeight, tolerance);
                return;
            }

            SKPoint[] quadratics = SKPath.ConvertConicToQuads(start, control, end, weight, powerOf2);
            for (int index = 1; index + 1 < quadratics.Length; index += 2)
                path.QuadTo(quadratics[index], quadratics[index + 1]);
        }

        // Divide a conic in halves, at its parameter 1/2, by the algorithm of de Casteljau in homogeneous coordinates: the
        // middle is (P0 + 2w·P1 + P2) / (2 + 2w), the control points of the halves are (P0 + w·P1) / (1 + w) and
        // (w·P1 + P2) / (1 + w), and the weight of each half is sqrt((1 + w) / 2).
        // start, control, end: the points of the conic.
        // weight: its weight.
        // firstControl, middle, secondControl: receive the control point of the first half, the point between the halves
        //   and the control point of the second half.
        // halfWeight: receives the weight of each half.
        private static void DivideConic(SKPoint start, SKPoint control, SKPoint end, float weight, out SKPoint firstControl, out SKPoint middle,
                                        out SKPoint secondControl, out float halfWeight)
        {
            double w = weight;
            middle = new SKPoint((float)((start.X + 2 * w * control.X + end.X) / (2 + 2 * w)), (float)((start.Y + 2 * w * control.Y + end.Y) / (2 + 2 * w)));
            firstControl = new SKPoint((float)((start.X + w * control.X) / (1 + w)), (float)((start.Y + w * control.Y) / (1 + w)));
            secondControl = new SKPoint((float)((w * control.X + end.X) / (1 + w)), (float)((w * control.Y + end.Y) / (1 + w)));
            halfWeight = (float)Math.Sqrt((1 + w) / 2);
        }

        // The union of Skia paths, each with its fill type: each path made explicit with SKPath.Simplify, and the
        // explicit paths united by pairs, then the results by pairs, until one is left, each operation as Operate makes
        // it. Null when an operation gives no result. The paths are not changed.
        // paths: the paths.
        // tolerance: the tolerance of the union, in the coordinates of the paths.
        internal static SKPath UnitePaths(IReadOnlyList<SKPath> paths, float tolerance)
        {
            List<SKPath> level = new List<SKPath>(paths.Count);
            try {
                foreach (SKPath path in paths) {
                    SKPath simple = Operate(operands => operands[0].Simplify(), new SKPath[] { path }, tolerance);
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
                        SKPath pair = Operate(operands => operands[0].Op(operands[1], SKPathOp.Union),
                                              new SKPath[] { level[index], level[index + 1] }, tolerance);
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
