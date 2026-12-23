using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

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

        // The difference of two filled paths, with the path operations of Skia, as Unite makes a union: the conics made
        // quadratic Bezier curves within the tolerance, each path made explicit with SKPath.Simplify, and each operation
        // checked and done again under the exact transformations where it fails (Operate). The operations can take one
        // path from another where they cannot unite the two: of two areas of the yellow 50% of TeanawayValley.ocd, one
        // with holes under the even-odd rule, no union held under any symmetry of the square at any scale by a power of
        // two from 1/256 to 256. The other area less the area with holes held under each symmetry at each scale from 1/8
        // to 8, and the area with holes less the other under none.
        public IReadOnlyList<GraphicsPathPart> Subtract(FilledPath minuend, FilledPath subtrahend, float tolerance)
        {
            if (minuend == null)
                throw new ArgumentNullException(nameof(minuend));
            if (subtrahend == null)
                throw new ArgumentNullException(nameof(subtrahend));

            SKPath[] operands = new SKPath[2];
            try {
                FilledPath[] paths = { minuend, subtrahend };
                for (int index = 0; index < paths.Length; ++index) {
                    using (SKPath withConics = Skia_GraphicsTarget.GetPath(new List<GraphicsPathPart>(paths[index].Parts), paths[index].FillRule))
                    using (SKPath quadratic = MakeConicsQuadratic(withConics, tolerance)) {
                        operands[index] = Operate(each => each[0].Simplify(), new SKPath[] { quadratic }, tolerance, IsInAny);
                        if (operands[index] == null)
                            return null;
                    }
                }
                using (SKPath difference = Operate(each => each[0].Op(each[1], SKPathOp.Difference), operands, tolerance, IsInFirstOnly)) {
                    if (difference == null)
                        return null;
                    return OrientForNonzero(difference);
                }
            }
            finally {
                foreach (SKPath operand in operands)
                    operand?.Dispose();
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

        // The scalings by powers of two, nearest to 1 first, each of which takes floats to floats exactly. The path
        // operations compare some distances with fixed small values, so a scaling gives them another relation of these
        // values to the shapes.
        private static readonly SKMatrix[] Scalings = {
            SKMatrix.CreateScale(2, 2),
            SKMatrix.CreateScale(0.5F, 0.5F),
            SKMatrix.CreateScale(4, 4),
            SKMatrix.CreateScale(0.25F, 0.25F),
            SKMatrix.CreateScale(8, 8),
            SKMatrix.CreateScale(0.125F, 0.125F),
        };

        // The exact transformations under which a path operation is done again: the symmetries of the square, then the
        // scalings by powers of two.
        private static readonly SKMatrix[] ExactTransformations = Symmetries.Concat(Scalings).ToArray();

        // The distance from the edges of the operands of a path operation, in tolerances, beyond which a line of its result
        // is not a piece of an edge. The path operations make short pieces of curves lines, which can lie farther from their
        // curves than the tolerance: up to 0.00225 mm at the tolerance 0.0001 mm in the black of McHugh Creek.omap. The
        // lines with which they closed contours wrongly lay 0.1 to 2.6 mm from the edges, in the cliffs of McHugh
        // Creek.omap and the yellow of TeanawayValley.ocd.
        private const float LineDistanceInTolerances = 100;

        // The distance from a contour of the result of a path operation at which the check of its fill takes a point on
        // each side of the contour, in tolerances: 0.01 mm at the tolerance 0.0001 mm, more than the largest distance of a
        // line of a result from the curve that it stands for (0.00225 mm), so that each point lies on the same side of the
        // edges of the operands as of the contour.
        private const float SideDistanceInTolerances = 100;

        // The result of a path operation on Skia paths that holds: whose lines lie on the edges of the paths
        // (MakeBoundaries), and that fills what the operation fills beside its own lines and curves (FillHolds) and beside
        // a line or a curve of each contour of the paths (ContoursHold). It is the result of the operation on the
        // paths as they are, or else on the paths under each exact transformation in turn, the symmetries of the square
        // and then the scalings by powers of two, taken back, until one holds. Null when none does. The path operations sweep the plane along an axis, so a symmetry gives them another order of the same
        // edges. Where they assign the windings wrongly, they give no result, or a result whose contour they close with a
        // straight line on no edge of the operands, without a failure: the union of two contour lines of LordHill.ocd gave
        // no result as they were, and a right one turned by 90 or 180 degrees; the simplification of the stroke shape of
        // a cliff of McHugh Creek.omap, which turns tighter than the radius of its pen, gave such a line as it was and
        // turned by 90 degrees, and a right result turned by 180 or 270 degrees or reflected. The union of two parts of
        // the yellow of TeanawayValley.ocd gave such a line under each symmetry, and so did the union of two pieces of
        // contour lines of FireMountain.ocd, which gave a right result scaled by each power of two from 1/16 to 64.
        // operation: the operation, on the paths in their order.
        // paths: the paths.
        // tolerance: the tolerance of the operation, in the coordinates of the paths.
        // fills: whether the operation fills a point, from the paths: IsInAny for a union or a simplification, and
        //   IsInFirstOnly for a difference.
        private static SKPath Operate(Func<SKPath[], SKPath> operation, SKPath[] paths, float tolerance, Func<SKPath[], SKPoint, bool> fills)
        {
            OutlineIndex boundaries = null;
            SKPath result = operation(paths);
            if (result != null && (boundaries = MakeBoundaries(paths, LineDistanceInTolerances * tolerance)).HoldsLinesOf(GetParts(result)) &&
                FillHolds(paths, result, SideDistanceInTolerances * tolerance, fills) &&
                ContoursHold(paths, result, SideDistanceInTolerances * tolerance, fills))
                return result;
            result?.Dispose();

            foreach (SKMatrix transformation in ExactTransformations) {
                SKMatrix back;
                transformation.TryInvert(out back);
                SKPath[] moved = new SKPath[paths.Length];
                try {
                    for (int index = 0; index < paths.Length; ++index) {
                        moved[index] = new SKPath(paths[index]);
                        moved[index].Transform(transformation);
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
                if ((boundaries ?? (boundaries = MakeBoundaries(paths, LineDistanceInTolerances * tolerance))).HoldsLinesOf(GetParts(result)) &&
                    FillHolds(paths, result, SideDistanceInTolerances * tolerance, fills) &&
                    ContoursHold(paths, result, SideDistanceInTolerances * tolerance, fills))
                    return result;
                result.Dispose();
            }
            return null;
        }

        // Whether the result of a path operation fills what the operation fills: at the middle of each line and curve of
        // the result, a point on each side of it, at a distance along its normal or at twice the distance, lies in the
        // result exactly when the operation fills it, from its operands, each with its fill type. A point that lies on an
        // edge can be taken as in or out: a right union of three lines of the yellow of TeanawayValley.ocd that lie nearly
        // on each other failed at the distance, and held at half and at twice it. A result of more than the most lines and
        // curves that the check takes is checked at that many of them, evenly spread. The lines of a wrong result can lie
        // on the edges of the operands and fill a region that no operand fills: the union of five outlines of the brown of
        // teanwest.ocd filled 0.6 mm² more than its outlines, and a union of the areas of the yellow of TeanawayValley.ocd
        // one by one filled holes of an area with holes.
        // operands: the operands.
        // result: the result.
        // distance: the distance of the points from the line or the curve.
        // fills: whether the operation fills a point, from the operands.
        private static bool FillHolds(SKPath[] operands, SKPath result, float distance, Func<SKPath[], SKPoint, bool> fills)
        {
            int count = 0;
            using (SKPath.RawIterator iterator = result.CreateRawIterator()) {
                SKPoint[] points = new SKPoint[4];
                SKPathVerb verb;
                while ((verb = iterator.Next(points)) != SKPathVerb.Done) {
                    if (verb != SKPathVerb.Move && verb != SKPathVerb.Close)
                        ++count;
                }
            }
            int step = Math.Max(1, (count + MostCheckedOfFill - 1) / MostCheckedOfFill);

            using (SKPath.RawIterator iterator = result.CreateRawIterator()) {
                SKPoint[] points = new SKPoint[4];
                SKPathVerb verb;
                int index = 0;
                while ((verb = iterator.Next(points)) != SKPathVerb.Done) {
                    if (verb == SKPathVerb.Move || verb == SKPathVerb.Close || index++ % step != 0)
                        continue;

                    SKPoint middle, direction;
                    GetMiddle(verb, points, verb == SKPathVerb.Conic ? iterator.ConicWeight() : 1, out middle, out direction);
                    if (!SidesHold(operands, result, middle, direction, distance, 2 * distance, fills))
                        return false;
                }
            }
            return true;
        }

        // Whether the result of a path operation fills what the operation fills beside a line or a curve of each contour of
        // its operands: at the middle of the longest line or curve of the contour, a point on each side of it, as FillHolds
        // takes them, however short the line or the curve is. A result whose lines lie on the edges of the operands, and
        // which fills beside each of them what the operation fills, can still leave out a whole contour of an operand: the
        // union of a short cliff and three dots of a vegetation boundary of LordHill.ocd, 0.25 mm wide, two of them on each
        // other, left out the third. FillHolds does not take the dot, as its conics, made quadratic within the tolerance,
        // are pieces of 0.012 mm, shorter than twice the distance.
        // operands: the operands.
        // result: the result.
        // distance: the distance of the points from the line or the curve.
        // fills: whether the operation fills a point, from the operands.
        private static bool ContoursHold(SKPath[] operands, SKPath result, float distance, Func<SKPath[], SKPoint, bool> fills)
        {
            foreach (SKPath operand in operands) {
                using (SKPath.RawIterator iterator = operand.CreateRawIterator()) {
                    SKPoint[] points = new SKPoint[4];
                    SKPathVerb verb;
                    SKPoint longestMiddle = SKPoint.Empty, longestDirection = SKPoint.Empty;
                    float longest = 0;
                    do {
                        verb = iterator.Next(points);
                        if (verb == SKPathVerb.Move || verb == SKPathVerb.Close || verb == SKPathVerb.Done) {
                            // The end of a contour: check beside its longest line or curve.
                            if (longest > 0 && !SidesHold(operands, result, longestMiddle, longestDirection, distance, 0, fills))
                                return false;
                            longest = 0;
                            continue;
                        }
                        SKPoint middle, direction;
                        GetMiddle(verb, points, verb == SKPathVerb.Conic ? iterator.ConicWeight() : 1, out middle, out direction);
                        if (direction.Length > longest) {
                            longest = direction.Length;
                            longestMiddle = middle;
                            longestDirection = direction;
                        }
                    } while (verb != SKPathVerb.Done);
                }
            }
            return true;
        }

        // The middle of a line or a curve of a path, and its direction there: the chord of a line, of a quadratic curve or
        // of a conic, and (P3 + P2 - P1 - P0) of a cubic curve.
        // verb: the kind of the line or the curve.
        // points: its points, as the raw iterator of a path gives them.
        // conicWeight: the weight of a conic.
        // middle: receives the middle.
        // direction: receives the direction, whose length the chord gives.
        private static void GetMiddle(SKPathVerb verb, SKPoint[] points, float conicWeight, out SKPoint middle, out SKPoint direction)
        {
            switch (verb) {
                case SKPathVerb.Line:
                    middle = new SKPoint((points[0].X + points[1].X) / 2, (points[0].Y + points[1].Y) / 2);
                    direction = points[1] - points[0];
                    break;
                case SKPathVerb.Quad:
                    middle = new SKPoint((points[0].X + 2 * points[1].X + points[2].X) / 4, (points[0].Y + 2 * points[1].Y + points[2].Y) / 4);
                    direction = points[2] - points[0];
                    break;
                case SKPathVerb.Conic:
                    float w = conicWeight;
                    middle = new SKPoint((points[0].X + 2 * w * points[1].X + points[2].X) / (2 + 2 * w),
                                         (points[0].Y + 2 * w * points[1].Y + points[2].Y) / (2 + 2 * w));
                    direction = points[2] - points[0];
                    break;
                default:
                    middle = new SKPoint((points[0].X + 3 * points[1].X + 3 * points[2].X + points[3].X) / 8,
                                         (points[0].Y + 3 * points[1].Y + 3 * points[2].Y + points[3].Y) / 8);
                    direction = points[3] + points[2] - points[1] - points[0];
                    break;
            }
        }

        // Whether the result of a path operation fills what the operation fills on each side of a line or a curve, at its
        // middle: the point at the distance along its normal, or the point at twice the distance, lies in the result exactly
        // when the operation fills it. A line or a curve no longer than the shortest is not checked.
        // operands: the operands.
        // result: the result.
        // middle: the middle of the line or the curve.
        // direction: its direction there.
        // distance: the distance of the points from it.
        // shortest: the length of the direction up to which the line or the curve is not checked.
        // fills: whether the operation fills a point, from the operands.
        private static bool SidesHold(SKPath[] operands, SKPath result, SKPoint middle, SKPoint direction, float distance, float shortest,
                                      Func<SKPath[], SKPoint, bool> fills)
        {
            float length = direction.Length;
            if (!(length > shortest) || !(length > 0))
                return true;
            SKPoint normal = new SKPoint(-direction.Y / length * distance, direction.X / length * distance);
            foreach (SKPoint side in new SKPoint[] { normal, new SKPoint(-normal.X, -normal.Y) }) {
                if (!SideHolds(operands, result, middle + side, fills) && !SideHolds(operands, result, middle + side + side, fills))
                    return false;
            }
            return true;
        }

        // Whether a point lies in the result of a path operation exactly when the operation fills it, from its operands.
        private static bool SideHolds(SKPath[] operands, SKPath result, SKPoint point, Func<SKPath[], SKPoint, bool> fills)
        {
            return result.Contains(point.X, point.Y) == fills(operands, point);
        }

        // Whether a union or a simplification of paths fills a point: whether it lies in any of the paths.
        private static bool IsInAny(SKPath[] paths, SKPoint point)
        {
            foreach (SKPath path in paths) {
                if (path.Contains(point.X, point.Y))
                    return true;
            }
            return false;
        }

        // Whether the difference of two paths, the first less the second, fills a point: whether it lies in the first path
        // and not in the second.
        private static bool IsInFirstOnly(SKPath[] paths, SKPoint point)
        {
            return paths[0].Contains(point.X, point.Y) && !paths[1].Contains(point.X, point.Y);
        }

        // The most lines and curves of a result at which the check of its fill takes points.
        private const int MostCheckedOfFill = 4096;

        // The edges of the operands of a path operation in an outline index (OutlineIndex), which holds a line of the result
        // of the operation when each of its points lies within the tolerance of an edge, as a line of the result is a piece
        // of an edge of the operands: at most 1 024 cells across, each at least 256 tolerances wide.
        // paths: the operands.
        // tolerance: the largest distance of a point of a line of a result from an edge, in the coordinates of the paths.
        private static OutlineIndex MakeBoundaries(SKPath[] paths, float tolerance)
        {
            SKRect bounds = SKRect.Empty;
            List<IReadOnlyList<GraphicsPathPart>> parts = new List<IReadOnlyList<GraphicsPathPart>>(paths.Length);
            foreach (SKPath path in paths) {
                bounds = bounds.IsEmpty ? path.Bounds : SKRect.Union(bounds, path.Bounds);
                parts.Add(GetParts(path));
            }
            float cellSize = Math.Max(256 * tolerance, Math.Max(bounds.Width, bounds.Height) / 1024);
            return new OutlineIndex(parts, tolerance, cellSize);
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

        // Divide a conic in halves, at its parameter 1/2 (PathCurves.DivideConic).
        // start, control, end: the points of the conic.
        // weight: its weight.
        // firstControl, middle, secondControl: receive the control point of the first half, the point between the halves
        //   and the control point of the second half.
        // halfWeight: receives the weight of each half.
        private static void DivideConic(SKPoint start, SKPoint control, SKPoint end, float weight, out SKPoint firstControl, out SKPoint middle,
                                        out SKPoint secondControl, out float halfWeight)
        {
            PointF first, between, second;
            PathCurves.DivideConic(new PointF(start.X, start.Y), new PointF(control.X, control.Y), new PointF(end.X, end.Y), weight,
                                   out first, out between, out second, out halfWeight);
            firstControl = new SKPoint(first.X, first.Y);
            middle = new SKPoint(between.X, between.Y);
            secondControl = new SKPoint(second.X, second.Y);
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
                    SKPath simple = Operate(operands => operands[0].Simplify(), new SKPath[] { path }, tolerance, IsInAny);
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
                                              new SKPath[] { level[index], level[index + 1] }, tolerance, IsInAny);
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
