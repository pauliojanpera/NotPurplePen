using System;
using System.Collections.Generic;
using System.Drawing;

namespace PurplePen.MapModel
{
    using PurplePen.Graphics2D;

    // The cut of a stroke shape (kynänjäljen katkaisu, ticket 033): the stroke shape of a long stroked shape is divided into
    // pieces at free positions along its path, each by a straight line across its band, the cut edge. The ends of a cut
    // edge divide the curves of the band (de Casteljau), so both pieces have the cut edge with the same points, in
    // opposite directions. The pieces are outlines of their own, in outline clusters of their own unless they meet other
    // outlines, so that the path operations of the union get no long outline, and the assembly of the union joins them
    // again (UnionAssembly). A position along the path is free when no other outline and no other part of the stroke
    // shape comes near its cut edge, and the band crosses the line of the cut edge there twice only.
    internal static class StrokeShapeCut
    {
        // The arc length of the path of a stroked shape between two cuts, in the coordinates of the map. A path at least
        // twice as long is cut.
        public const float Spacing = 5F;

        // The largest distance of a crossing of the band with the line of a cut from the half width of the pen, in the
        // coordinates of the map: the tolerance of the stroke shape, and the offset of the line from the normal of the
        // path within a chord of the flattened path.
        private const float RadiusTolerance = 0.01F;

        // The largest distance of the flattened path of a stroked shape from the path, in the coordinates of the map.
        private const float PathFlatness = 0.002F;

        // The least distance of an end of a cut edge from the ends of the line or the curve of the band that it divides, in
        // the coordinates of the map. The path operations of Skia take points closer together than a few units in the last
        // place of their coordinates, about 0.0001 mm in a map of 100 mm, as one point, so an end of a cut edge closer to
        // an end of its curve than that would move, and the cut edge would no longer be the same in the two unions.
        private const float VertexDistance = 0.001F;

        // A stroked shape whose stroke shape may be cut: its outline, its path and the half width of its pen, in the
        // coordinates of the map.
        internal sealed class Candidate
        {
            public readonly FilledPath Outline;
            public readonly IReadOnlyList<GraphicsPathPart> Path;
            public readonly float Radius;

            // Make a candidate.
            public Candidate(FilledPath outline, IReadOnlyList<GraphicsPathPart> path, float radius)
            {
                Outline = outline;
                Path = path;
                Radius = radius;
            }
        }

        // A cut edge between two pieces of a cut stroke shape, by the indices of the pieces: the first piece has the line
        // from A to B, and the second the line from B to A.
        internal readonly struct Edge
        {
            public readonly int First, Second;
            public readonly PointF A, B;

            // Make a cut edge.
            public Edge(int first, int second, PointF a, PointF b)
            {
                First = first;
                Second = second;
                A = a;
                B = b;
            }
        }

        // The pieces of a cut stroke shape and their cut edges.
        internal sealed class Pieces
        {
            public readonly List<FilledPath> Outlines = new List<FilledPath>();
            public readonly List<Edge> Edges = new List<Edge>();
        }

        // A point of the path of a stroked shape where its stroke shape may be cut, and the half width of the pen there,
        // in the coordinates of the map, when the clipping object is a stroked path or offset path without dashes at a
        // single placement that keeps angles and lengths in proportion, with one figure at least twice the spacing long.
        // Null otherwise.
        // clippingObject: the clipping object.
        // outline: its outline in the coordinates of the map, the one stroke shape that GetOutlines gives for it.
        // pathGeometry: the geometric conversions.
        public static Candidate GetCandidate(ClippingObject clippingObject, FilledPath outline, IPathGeometry pathGeometry)
        {
            StrokedShape stroked = clippingObject as StrokedShape;
            SinglePlacement placement = clippingObject.Placement as SinglePlacement;
            if (stroked == null || placement == null || stroked.Stroke.DashPattern != null || stroked.Stroke.Width <= 0 ||
                !(stroked.Shape is PathShape || stroked.Shape is OffsetPathShape))
                return null;

            // A placement that rotates, reflects, scales evenly and moves: its rows are orthogonal and as long.
            float[] e = placement.Matrix.Elements;
            double row1 = (double)e[0] * e[0] + (double)e[1] * e[1], row2 = (double)e[2] * e[2] + (double)e[3] * e[3];
            double dot = (double)e[0] * e[2] + (double)e[1] * e[3];
            if (Math.Abs(row1 - row2) > 1E-6 * row1 || Math.Abs(dot) > 1E-6 * row1)
                return null;

            IReadOnlyList<GraphicsPathPart> path = ShapeOutlines.Transform(ShapeOutlines.GetParts(stroked.Shape, pathGeometry), placement.Matrix);
            int figures = 0;
            foreach (GraphicsPathPart part in path) {
                if (part.Kind == GraphicsPathPartKind.Start)
                    ++figures;
            }
            if (figures != 1 || ShapeOutlines.MeasureLength(path) < 2 * Spacing)
                return null;
            return new Candidate(outline, path, (float)(stroked.Stroke.Width * Math.Sqrt(row1) / 2));
        }

        // A point of the flattened path: its arc length from the start of the path, its line or curve and the parameter on
        // it.
        private readonly struct PathPoint
        {
            public readonly PointF Point;
            public readonly double ArcLength;

            // Make a point of the flattened path.
            public PathPoint(PointF point, double arcLength)
            {
                Point = point;
                ArcLength = arcLength;
            }
        }

        // A cut that is found: the ends of its cut edge, each a parameter on a line or a curve of a figure of the outline.
        private readonly struct CutAt
        {
            public readonly int FigureA, SegmentA, FigureB, SegmentB;
            public readonly double ParameterA, ParameterB;

            // Make a cut.
            public CutAt(int figureA, int segmentA, double parameterA, int figureB, int segmentB, double parameterB)
            {
                FigureA = figureA;
                SegmentA = segmentA;
                ParameterA = parameterA;
                FigureB = figureB;
                SegmentB = segmentB;
                ParameterB = parameterB;
            }
        }

        // Cut the stroke shape of a candidate at free positions about the spacing apart. Null when it has too few free
        // positions: one for an open path, two for a closed one.
        // candidate: the candidate.
        // others: the outline index of the outlines of the palette cutter before the cuts, whose distance is at least the
        //   clearance.
        // self: the index of the outline of the candidate in that index.
        // clearance: the distance from a cut edge within which no other outline and no other part of the stroke shape may
        //   come.
        public static Pieces Cut(Candidate candidate, OutlineIndex others, int self, float clearance)
        {
            List<GraphicsPathPart> pathParts = new List<GraphicsPathPart>(candidate.Path);
            bool closed = pathParts.Exists(part => part.Kind == GraphicsPathPartKind.Close);
            List<GraphicsPathSegment> pathSegments = GetPathSegments(candidate.Path);
            if (pathSegments.Count == 0)
                return null;

            // The flattened path, with the arc length at each point.
            List<PathPoint> flattened = new List<PathPoint>();
            List<double> segmentStarts = new List<double>();
            double length = 0;
            flattened.Add(new PathPoint(pathSegments[0].Start, 0));
            foreach (GraphicsPathSegment segment in pathSegments) {
                segmentStarts.Add(length);
                AddFlattened(segment.Points, segment.Weight, flattened, ref length, 0);
            }
            segmentStarts.Add(length);

            List<List<GraphicsPathSegment>> figures = PathCurves.GetFigures(candidate.Outline.Parts);
            float radius = candidate.Radius;
            float window = 2 * radius + clearance;

            // The cuts, at about the spacing apart: at the middle of the line or the curve of the path at each multiple of
            // the spacing, or of a later one within half the spacing, where it is free.
            List<CutAt> cuts = new List<CutAt>();
            int count = (int)Math.Floor(length / Spacing);
            int first = closed ? 0 : 1, last = closed ? count - 1 : count - 1;
            int segmentIndex = 0;
            for (int multiple = first; multiple <= last; ++multiple) {
                double target = multiple * Spacing;
                while (segmentIndex < pathSegments.Count && segmentStarts[segmentIndex + 1] < target)
                    ++segmentIndex;
                for (int tried = segmentIndex; tried < pathSegments.Count && segmentStarts[tried] < target + Spacing / 2; ++tried) {
                    double arcLength = (segmentStarts[tried] + segmentStarts[tried + 1]) / 2;
                    if (!closed && (arcLength < window || arcLength > length - window))
                        continue;
                    CutAt cut;
                    if (TryCut(pathSegments[tried], arcLength, length, closed, flattened, figures, radius, clearance, window, others, self, out cut)) {
                        cuts.Add(cut);
                        segmentIndex = tried + 1;
                        break;
                    }
                }
            }
            if (cuts.Count < (closed ? 2 : 1))
                return null;
            return Divide(figures, cuts);
        }

        // The lines and the curves of the one figure of a path, from its start, with the line that closes it when the
        // figure is closed and does not end at its start.
        // path: the parts of the path.
        private static List<GraphicsPathSegment> GetPathSegments(IReadOnlyList<GraphicsPathPart> path)
        {
            List<GraphicsPathSegment> segments = new List<GraphicsPathSegment>();
            PointF start = PointF.Empty, current = PointF.Empty;
            foreach (GraphicsPathPart part in path) {
                switch (part.Kind) {
                    case GraphicsPathPartKind.Start:
                        start = current = part.Points[0];
                        break;
                    case GraphicsPathPartKind.Lines:
                        foreach (PointF point in part.Points) {
                            if (point != current)
                                segments.Add(new GraphicsPathSegment(new PointF[] { current, point }, 1));
                            current = point;
                        }
                        break;
                    case GraphicsPathPartKind.Beziers:
                    case GraphicsPathPartKind.Quadratics:
                    case GraphicsPathPartKind.Conics:
                        int step = (part.Kind == GraphicsPathPartKind.Beziers) ? 3 : 2;
                        for (int index = 0; index + step - 1 < part.Points.Length; index += step) {
                            PointF[] points = new PointF[step + 1];
                            points[0] = current;
                            Array.Copy(part.Points, index, points, 1, step);
                            segments.Add(new GraphicsPathSegment(points, (part.Kind == GraphicsPathPartKind.Conics) ? part.Weights[index / 2] : 1));
                            current = points[step];
                        }
                        break;
                    case GraphicsPathPartKind.Close:
                        if (current != start)
                            segments.Add(new GraphicsPathSegment(new PointF[] { current, start }, 1));
                        current = start;
                        break;
                }
            }
            return segments;
        }

        // Add the points of a line or a curve to the flattened path, the curve halved until it lies within the flatness of
        // its chord.
        private static void AddFlattened(PointF[] points, float weight, List<PathPoint> flattened, ref double length, int depth)
        {
            if (points.Length == 2 || PathCurves.Flatness(points, weight) <= PathFlatness || depth >= 24) {
                PointF end = points[points.Length - 1];
                length += Geometry.Distance(flattened[flattened.Count - 1].Point, end);
                flattened.Add(new PathPoint(end, length));
                return;
            }
            PointF[] first, second;
            float halfWeight;
            PathCurves.Halve(points, weight, out first, out second, out halfWeight);
            AddFlattened(first, halfWeight, flattened, ref length, depth + 1);
            AddFlattened(second, halfWeight, flattened, ref length, depth + 1);
        }

        // Whether the middle of a line or a curve of the path is a free position, and the cut there. The point lies far
        // from each part of the path that is farther along the path than the window, so no other part of the band comes
        // near the cut edge; the line through it along the normal of the path crosses the stroke shape twice within the
        // radius and the clearance, about the radius on each side; and no other outline comes within the clearance of the
        // cut edge.
        private static bool TryCut(GraphicsPathSegment segment, double arcLength, double length, bool closed, List<PathPoint> flattened,
                                   List<List<GraphicsPathSegment>> figures, float radius, float clearance, float window, OutlineIndex others, int self,
                                   out CutAt cut)
        {
            cut = default(CutAt);
            PointF point = PathCurves.PointAt(segment, 0.5);
            PointF before = PathCurves.PointAt(segment, 0.5 - 1E-3), after = PathCurves.PointAt(segment, 0.5 + 1E-3);
            double dx = (double)after.X - before.X, dy = (double)after.Y - before.Y, norm = Math.Sqrt(dx * dx + dy * dy);
            if (norm == 0)
                return false;
            PointF normal = new PointF((float)(-dy / norm), (float)(dx / norm));

            // The other parts of the path keep away: each chord of the flattened path that is farther along the path than
            // the window lies farther than the window from the point.
            for (int index = 1; index < flattened.Count; ++index) {
                double along = Math.Abs((flattened[index - 1].ArcLength + flattened[index].ArcLength) / 2 - arcLength);
                if (closed)
                    along = Math.Min(along, length - along);
                if (along <= 2 * window)
                    continue;
                if (PathCurves.DistanceToSegment(point, flattened[index - 1].Point, flattened[index].Point) <= window)
                    return false;
            }

            // The band crosses the line of the cut twice near the point: once on each side, about the radius away.
            float reach = radius + clearance;
            RectangleF near = RectangleF.FromLTRB(point.X - reach, point.Y - reach, point.X + reach, point.Y + reach);
            bool[] found = new bool[2];      // A crossing on the side of the normal, and on the other side.
            int[] figureAt = new int[2], segmentAt = new int[2];
            double[] parameterAt = new double[2];
            for (int figure = 0; figure < figures.Count; ++figure) {
                for (int index = 0; index < figures[figure].Count; ++index) {
                    GraphicsPathSegment side = figures[figure][index];
                    if (!PathCurves.BoundsOf(side.Points).IntersectsWith(near))
                        continue;
                    foreach (double t in PathCurves.CrossingsWithLine(side, point, normal, 1E-6)) {
                        PointF at = PathCurves.PointAt(side, t);
                        if (Geometry.Distance(at, point) > reach)
                            continue;
                        double offset = ((double)at.X - point.X) * normal.X + ((double)at.Y - point.Y) * normal.Y;
                        int which = (offset > 0) ? 0 : 1;
                        if (Math.Abs(Math.Abs(offset) - radius) > RadiusTolerance || found[which] ||
                            Geometry.Distance(at, side.Start) < VertexDistance || Geometry.Distance(at, side.End) < VertexDistance)
                            return false;
                        found[which] = true;
                        figureAt[which] = figure;
                        segmentAt[which] = index;
                        parameterAt[which] = t;
                    }
                }
            }
            if (!found[0] || !found[1])
                return false;

            PointF a = PathCurves.PointAt(figures[figureAt[0]][segmentAt[0]], parameterAt[0]);
            PointF b = PathCurves.PointAt(figures[figureAt[1]][segmentAt[1]], parameterAt[1]);
            if (!others.IsSegmentClearOfOthers(a, b, clearance, self))
                return false;
            cut = new CutAt(figureAt[0], segmentAt[0], parameterAt[0], figureAt[1], segmentAt[1], parameterAt[1]);
            return true;
        }

        // A point of a figure where it is cut: the line or the curve, the parameter on it, and the cut and its end.
        private readonly struct Division : IComparable<Division>
        {
            public readonly int Segment;
            public readonly double Parameter;
            public readonly int Cut;
            public readonly bool IsA;

            // Make a point of division.
            public Division(int segment, double parameter, int cut, bool isA)
            {
                Segment = segment;
                Parameter = parameter;
                Cut = cut;
                IsA = isA;
            }

            // The order along the figure.
            public int CompareTo(Division other)
            {
                return (Segment != other.Segment) ? Segment.CompareTo(other.Segment) : Parameter.CompareTo(other.Parameter);
            }
        }

        // An arc of a figure between two ends of cuts: its lines and curves, and the ends where it starts and stops, each
        // a cut and whether it is its end A.
        private sealed class Arc
        {
            public readonly List<GraphicsPathSegment> Segments = new List<GraphicsPathSegment>();
            public int StartCut, EndCut;
            public bool StartIsA, EndIsA;
            public bool Taken;
        }

        // Divide the figures of an outline at the ends of the cuts, and join the arcs between them into pieces, each arc
        // followed by the cut edge from its end to the other end of that cut, and by the arc that starts there. Null when
        // a figure is not cut, or two cuts lie on one conic.
        private static Pieces Divide(List<List<GraphicsPathSegment>> figures, List<CutAt> cuts)
        {
            // The points of division of each figure.
            List<Division>[] divisions = new List<Division>[figures.Count];
            for (int figure = 0; figure < figures.Count; ++figure)
                divisions[figure] = new List<Division>();
            for (int cut = 0; cut < cuts.Count; ++cut) {
                divisions[cuts[cut].FigureA].Add(new Division(cuts[cut].SegmentA, cuts[cut].ParameterA, cut, true));
                divisions[cuts[cut].FigureB].Add(new Division(cuts[cut].SegmentB, cuts[cut].ParameterB, cut, false));
            }

            PointF[] pointA = new PointF[cuts.Count], pointB = new PointF[cuts.Count];
            List<Arc> arcs = new List<Arc>();
            for (int figure = 0; figure < figures.Count; ++figure) {
                List<Division> points = divisions[figure];
                if (points.Count == 0)
                    return null;
                points.Sort();

                // The lines and the curves of the figure, divided at its points of division in their order, with the index
                // of the point of division at the start of each piece, or -1.
                List<GraphicsPathSegment> divided = new List<GraphicsPathSegment>();
                List<int> divisionAtStart = new List<int>();
                int next = 0;
                for (int index = 0; index < figures[figure].Count; ++index) {
                    GraphicsPathSegment rest = figures[figure][index];
                    double done = 0;
                    int startDivision = -1;
                    while (next < points.Count && points[next].Segment == index) {
                        if (rest.Points.Length == 3 && rest.Weight != 1 && done > 0)
                            return null;
                        double t = (points[next].Parameter - done) / (1 - done);
                        GraphicsPathSegment before, after;
                        PathCurves.Split(rest, t, out before, out after);
                        divided.Add(before);
                        divisionAtStart.Add(startDivision);
                        Division division = points[next];
                        if (division.IsA)
                            pointA[division.Cut] = after.Start;
                        else
                            pointB[division.Cut] = after.Start;
                        startDivision = next;
                        rest = after;
                        done = points[next].Parameter;
                        ++next;
                    }
                    divided.Add(rest);
                    divisionAtStart.Add(startDivision);
                }

                // The arcs, from each point of division to the next, around the figure.
                int first = divisionAtStart.FindIndex(at => at >= 0);
                Arc arc = null;
                for (int step = 0; step < divided.Count; ++step) {
                    int index = (first + step) % divided.Count;
                    if (divisionAtStart[index] >= 0) {
                        Division division = points[divisionAtStart[index]];
                        if (arc != null) {
                            arc.EndCut = division.Cut;
                            arc.EndIsA = division.IsA;
                        }
                        arc = new Arc { StartCut = division.Cut, StartIsA = division.IsA };
                        arcs.Add(arc);
                    }
                    arc.Segments.Add(divided[index]);
                }
                Division firstDivision = points[divisionAtStart[first]];
                arc.EndCut = firstDivision.Cut;
                arc.EndIsA = firstDivision.IsA;
            }

            // The pieces: each arc, then the cut edge from its end to the other end of its cut, then the arc that starts
            // there, until the first arc comes again.
            Pieces pieces = new Pieces();
            int[] pieceOfA = new int[cuts.Count], pieceOfB = new int[cuts.Count];
            foreach (Arc start in arcs) {
                if (start.Taken)
                    continue;
                int piece = pieces.Outlines.Count;
                List<GraphicsPathSegment> figure = new List<GraphicsPathSegment>();
                Arc arc = start;
                while (!arc.Taken) {
                    arc.Taken = true;
                    figure.AddRange(arc.Segments);
                    PointF from = arc.EndIsA ? pointA[arc.EndCut] : pointB[arc.EndCut];
                    PointF to = arc.EndIsA ? pointB[arc.EndCut] : pointA[arc.EndCut];
                    figure.Add(new GraphicsPathSegment(new PointF[] { from, to }, 1));
                    if (arc.EndIsA)
                        pieceOfA[arc.EndCut] = piece;
                    else
                        pieceOfB[arc.EndCut] = piece;
                    arc = arcs.Find(other => other.StartCut == arc.EndCut && other.StartIsA != arc.EndIsA);
                    if (arc == null)
                        return null;
                }
                if (arc != start)
                    return null;
                pieces.Outlines.Add(new FilledPath(PathCurves.GetParts(new List<GraphicsPathSegment>[] { figure }), AreaFillMode.Winding));
            }

            // The cut edge of each cut: the piece whose arc ends at A goes from A to B, and the other from B to A.
            for (int cut = 0; cut < cuts.Count; ++cut)
                pieces.Edges.Add(new Edge(pieceOfA[cut], pieceOfB[cut], pointA[cut], pointB[cut]));
            return pieces;
        }
    }
}
