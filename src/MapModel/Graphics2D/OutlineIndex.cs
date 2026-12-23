using System;
using System.Collections.Generic;
using System.Drawing;

namespace PurplePen.Graphics2D
{
    // The outline index: the lines and the curves of paths in the cells of a grid, the lines in pieces no longer than a
    // cell, and the curves halved until each piece is no larger than a cell, each piece in the cells that it touches
    // within a distance. It finds the pieces near a point or a segment, the lines of a path that do not lie on the pieces
    // (HoldsLinesOf), which the check of the path operations of the union of a palette cutter uses, and the paths whose
    // pieces come within the distance of each other (ConnectMeetings), which make the outline clusters of the union. The
    // distance of a point from a curve is found by halving the curve near the point until the pieces lie within a
    // quarter of the distance of their chords.
    public sealed class OutlineIndex
    {
        // A piece of a line or a curve of a path in the index.
        private sealed class Piece
        {
            public readonly PointF[] Points;    // Two for a line, three for a quadratic curve or a conic, four for a cubic curve.
            public readonly float Weight;       // The weight of a conic, and 1 for the other kinds.
            public readonly int Path;           // The index of the path.
            public readonly RectangleF Bounds;  // The bounds of the points.

            // Make a piece.
            public Piece(PointF[] points, float weight, int path)
            {
                Points = points;
                Weight = weight;
                Path = path;
                Bounds = PathCurves.BoundsOf(points);
            }
        }

        // The pieces of two paths that share cut edges (the cut of a stroke shape): where both pieces lie within the
        // distance of an exclusion of one of their shared cut edges, they do not meet there.
        public readonly struct CutEdge
        {
            public readonly int First, Second;     // The paths that share the cut edge.
            public readonly PointF A, B;           // The ends of the cut edge.

            // Make a cut edge shared by two paths.
            public CutEdge(int first, int second, PointF a, PointF b)
            {
                First = first;
                Second = second;
                A = a;
                B = b;
            }
        }

        private readonly float distance;
        private readonly float cellSize;
        private readonly int pathCount;
        private readonly Dictionary<long, List<Piece>> cells = new Dictionary<long, List<Piece>>();

        // Make the index of paths.
        // paths: the paths, each the parts of a path. Each figure is closed by a line from its last point to its first.
        // distance: the distance within which a piece is near a point, in the coordinates of the paths.
        // cellSize: the size of a cell, in the coordinates of the paths.
        public OutlineIndex(IReadOnlyList<IReadOnlyList<GraphicsPathPart>> paths, float distance, float cellSize)
        {
            if (paths == null)
                throw new ArgumentNullException(nameof(paths));
            if (!(cellSize > 0))
                throw new ArgumentOutOfRangeException(nameof(cellSize), "A cell is larger than 0.");

            this.distance = distance;
            this.cellSize = cellSize;
            this.pathCount = paths.Count;
            for (int path = 0; path < paths.Count; ++path)
                AddPath(paths[path], path);
        }

        // The distance within which a piece is near a point.
        public float Distance
        {
            get { return distance; }
        }

        // Add the lines and the curves of a path, its figures each closed by a line from its last point to its first, as
        // SKPath fills them: the line that closes a figure is added at its close, at the start of the next figure, and at
        // the end of the path.
        // parts: the parts of the path.
        // path: the index of the path.
        private void AddPath(IReadOnlyList<GraphicsPathPart> parts, int path)
        {
            PointF start = PointF.Empty, current = PointF.Empty;
            foreach (GraphicsPathPart part in parts) {
                switch (part.Kind) {
                    case GraphicsPathPartKind.Start:
                        AddLine(current, start, path);
                        start = current = part.Points[0];
                        break;
                    case GraphicsPathPartKind.Lines:
                        foreach (PointF point in part.Points) {
                            AddLine(current, point, path);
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
                            AddCurve(points, (part.Kind == GraphicsPathPartKind.Conics) ? part.Weights[index / 2] : 1, path, 0);
                            current = points[step];
                        }
                        break;
                    case GraphicsPathPartKind.Close:
                        AddLine(current, start, path);
                        current = start;
                        break;
                }
            }
            AddLine(current, start, path);
        }

        // Add a line in pieces no longer than a cell. A line of length 0 adds nothing: its point is the end of another
        // line or curve.
        private void AddLine(PointF from, PointF to, int path)
        {
            if (from == to)
                return;
            int count = Math.Max(1, (int)Math.Ceiling(Geometry.DistanceF(from, to) / cellSize));
            PointF previous = from;
            for (int index = 1; index <= count; ++index) {
                PointF next = (index == count) ? to : new PointF(from.X + (to.X - from.X) * index / count, from.Y + (to.Y - from.Y) * index / count);
                AddToCells(new Piece(new PointF[] { previous, next }, 1, path));
                previous = next;
            }
        }

        // Add a curve, halved until each piece is no larger than a cell.
        private void AddCurve(PointF[] points, float weight, int path, int depth)
        {
            RectangleF bounds = PathCurves.BoundsOf(points);
            if (Math.Max(bounds.Width, bounds.Height) <= cellSize || depth >= 24) {
                AddToCells(new Piece(points, weight, path));
                return;
            }
            PointF[] first, second;
            float halfWeight;
            PathCurves.Halve(points, weight, out first, out second, out halfWeight);
            AddCurve(first, halfWeight, path, depth + 1);
            AddCurve(second, halfWeight, path, depth + 1);
        }

        // Add a piece to the cells that its bounds touch within the distance.
        private void AddToCells(Piece piece)
        {
            RectangleF bounds = piece.Bounds;
            int left = CellOf(bounds.Left - distance), right = CellOf(bounds.Right + distance);
            int top = CellOf(bounds.Top - distance), bottom = CellOf(bounds.Bottom + distance);
            for (int x = left; x <= right; ++x) {
                for (int y = top; y <= bottom; ++y) {
                    List<Piece> pieces;
                    if (!cells.TryGetValue(KeyOf(x, y), out pieces)) {
                        pieces = new List<Piece>();
                        cells.Add(KeyOf(x, y), pieces);
                    }
                    pieces.Add(piece);
                }
            }
        }

        // The column or the row of the cell that holds a coordinate.
        private int CellOf(float coordinate)
        {
            return (int)Math.Floor(coordinate / cellSize);
        }

        // The key of a cell.
        private static long KeyOf(int x, int y)
        {
            return ((long)x << 32) | (uint)y;
        }

        // Whether each line of a path lies on the pieces: the points at a quarter, a half and three quarters of each line,
        // the lines that close its figures included, lie within the distance of a piece. A line no longer than the
        // distance is not looked at. The curves of the path are not looked at.
        // parts: the parts of the path.
        public bool HoldsLinesOf(IReadOnlyList<GraphicsPathPart> parts)
        {
            PointF start = PointF.Empty, current = PointF.Empty;
            foreach (GraphicsPathPart part in parts) {
                switch (part.Kind) {
                    case GraphicsPathPartKind.Start:
                        if (!HoldsLine(current, start))
                            return false;
                        start = current = part.Points[0];
                        break;
                    case GraphicsPathPartKind.Lines:
                        foreach (PointF point in part.Points) {
                            if (!HoldsLine(current, point))
                                return false;
                            current = point;
                        }
                        break;
                    case GraphicsPathPartKind.Beziers:
                    case GraphicsPathPartKind.Quadratics:
                    case GraphicsPathPartKind.Conics:
                        current = part.Points[part.Points.Length - 1];
                        break;
                    case GraphicsPathPartKind.Close:
                        if (!HoldsLine(current, start))
                            return false;
                        current = start;
                        break;
                }
            }
            return HoldsLine(current, start);
        }

        // Whether a line lies on the pieces, or is no longer than the distance.
        private bool HoldsLine(PointF from, PointF to)
        {
            if (Geometry.DistanceF(from, to) <= distance)
                return true;
            for (int quarter = 1; quarter <= 3; ++quarter) {
                PointF point = new PointF(from.X + (to.X - from.X) * quarter / 4, from.Y + (to.Y - from.Y) * quarter / 4);
                if (!IsNear(point))
                    return false;
            }
            return true;
        }

        // Whether a point lies within the distance of a piece.
        // point: the point.
        public bool IsNear(PointF point)
        {
            List<Piece> pieces;
            if (!cells.TryGetValue(KeyOf(CellOf(point.X), CellOf(point.Y)), out pieces))
                return false;
            foreach (Piece piece in pieces) {
                if (piece.Points.Length == 2 ? PathCurves.DistanceToSegment(point, piece.Points[0], piece.Points[1]) <= distance
                                             : IsNearCurve(point, piece.Points, piece.Weight, 0))
                    return true;
            }
            return false;
        }

        // Whether a point lies within the distance of a curve: not when it lies farther than the distance from the bounds
        // of the control points, and, when the curve lies within a quarter of the distance of its chord, when it lies
        // within the distance of the chord; otherwise when it lies near one of the halves of the curve.
        private bool IsNearCurve(PointF point, PointF[] points, float weight, int depth)
        {
            RectangleF bounds = PathCurves.BoundsOf(points);
            if (point.X < bounds.Left - distance || point.X > bounds.Right + distance || point.Y < bounds.Top - distance ||
                point.Y > bounds.Bottom + distance)
                return false;
            double flatness = PathCurves.Flatness(points, weight);
            if (flatness <= distance / 4 || depth >= 24)
                return PathCurves.DistanceToSegment(point, points[0], points[points.Length - 1]) <= distance + flatness;
            PointF[] first, second;
            float halfWeight;
            PathCurves.Halve(points, weight, out first, out second, out halfWeight);
            return IsNearCurve(point, first, halfWeight, depth + 1) || IsNearCurve(point, second, halfWeight, depth + 1);
        }

        // Whether no piece of a path other than one comes within a distance of a segment.
        // from, to: the ends of the segment.
        // clearance: the distance, at most the distance of the index.
        // path: the path whose pieces are not looked at.
        public bool IsSegmentClearOfOthers(PointF from, PointF to, float clearance, int path)
        {
            PointF[] segment = { from, to };
            RectangleF bounds = PathCurves.BoundsOf(segment);
            int left = CellOf(bounds.Left), right = CellOf(bounds.Right), top = CellOf(bounds.Top), bottom = CellOf(bounds.Bottom);
            for (int x = left; x <= right; ++x) {
                for (int y = top; y <= bottom; ++y) {
                    List<Piece> pieces;
                    if (!cells.TryGetValue(KeyOf(x, y), out pieces))
                        continue;
                    foreach (Piece piece in pieces) {
                        if (piece.Path != path && Approach(segment, 1, piece.Points, piece.Weight, clearance, null, 0))
                            return false;
                    }
                }
            }
            return true;
        }

        // Connect the paths whose pieces come within the distance of each other, directly or through other paths, and
        // return the root of each path's set: paths connected share a root, the least index of them. Two paths that share
        // cut edges do not meet where both pieces lie within the distance of the exclusion of one of their shared cut
        // edges.
        // cutEdges: the cut edges, each shared by two paths.
        // exclusion: the distance from a cut edge within which the two paths that share it do not meet.
        public int[] ConnectMeetings(IReadOnlyList<CutEdge> cutEdges, float exclusion)
        {
            int[] parent = new int[pathCount];
            for (int index = 0; index < pathCount; ++index)
                parent[index] = index;

            // The cut edges of each pair of paths that share them.
            Dictionary<long, List<CutEdge>> shared = new Dictionary<long, List<CutEdge>>();
            if (cutEdges != null) {
                foreach (CutEdge edge in cutEdges) {
                    long key = KeyOfPair(edge.First, edge.Second);
                    List<CutEdge> edges;
                    if (!shared.TryGetValue(key, out edges)) {
                        edges = new List<CutEdge>();
                        shared.Add(key, edges);
                    }
                    edges.Add(edge);
                }
            }

            foreach (List<Piece> pieces in cells.Values) {
                for (int i = 0; i < pieces.Count; ++i) {
                    Piece first = pieces[i];
                    for (int j = i + 1; j < pieces.Count; ++j) {
                        Piece second = pieces[j];
                        if (first.Path == second.Path || Find(parent, first.Path) == Find(parent, second.Path))
                            continue;
                        if (PathCurves.DistanceBetweenRectangles(first.Bounds, second.Bounds) > distance)
                            continue;
                        List<CutEdge> edges;
                        shared.TryGetValue(KeyOfPair(first.Path, second.Path), out edges);
                        Exclusions exclusions = (edges == null) ? null : new Exclusions(edges, exclusion);
                        if (Approach(first.Points, first.Weight, second.Points, second.Weight, distance, exclusions, 0))
                            Join(parent, first.Path, second.Path);
                    }
                }
            }

            int[] roots = new int[pathCount];
            for (int index = 0; index < pathCount; ++index)
                roots[index] = Find(parent, index);
            return roots;
        }

        // The key of an unordered pair of paths.
        private static long KeyOfPair(int a, int b)
        {
            return ((long)Math.Min(a, b) << 32) | (uint)Math.Max(a, b);
        }

        // The capsules around shared cut edges: the points within a distance of a cut edge.
        private sealed class Exclusions
        {
            private readonly List<CutEdge> edges;
            private readonly double radius;

            // Make the capsules of cut edges.
            public Exclusions(List<CutEdge> edges, double radius)
            {
                this.edges = edges;
                this.radius = radius;
            }

            // Whether all the points of a rectangle lie in one capsule: its corners do, as a capsule is convex.
            public bool Hold(RectangleF bounds)
            {
                foreach (CutEdge edge in edges) {
                    if (PathCurves.DistanceToSegment(new PointF(bounds.Left, bounds.Top), edge.A, edge.B) <= radius &&
                        PathCurves.DistanceToSegment(new PointF(bounds.Right, bounds.Top), edge.A, edge.B) <= radius &&
                        PathCurves.DistanceToSegment(new PointF(bounds.Left, bounds.Bottom), edge.A, edge.B) <= radius &&
                        PathCurves.DistanceToSegment(new PointF(bounds.Right, bounds.Bottom), edge.A, edge.B) <= radius)
                        return true;
                }
                return false;
            }

            // Whether a point lies in a capsule.
            public bool Hold(PointF point)
            {
                foreach (CutEdge edge in edges) {
                    if (PathCurves.DistanceToSegment(point, edge.A, edge.B) <= radius)
                        return true;
                }
                return false;
            }
        }

        // Whether two lines or curves come within a distance of each other, apart from the parts of them that lie in the
        // capsules of exclusions: each curve is halved until it lies within a quarter of the distance of its chord, and two
        // chords come within the distance, their flatness added, unless the nearest points of both lie in a capsule. It
        // can count two curves as near that are a little farther apart, which joins more paths, and never counts two
        // curves as apart that come within the distance.
        private static bool Approach(PointF[] a, float weightA, PointF[] b, float weightB, double within, Exclusions exclusions, int depth)
        {
            RectangleF boundsA = PathCurves.BoundsOf(a), boundsB = PathCurves.BoundsOf(b);
            if (PathCurves.DistanceBetweenRectangles(boundsA, boundsB) > within)
                return false;
            if (exclusions != null && (exclusions.Hold(boundsA) || exclusions.Hold(boundsB)))
                return false;

            double flatnessA = PathCurves.Flatness(a, weightA), flatnessB = PathCurves.Flatness(b, weightB);
            bool flatA = flatnessA <= within / 4, flatB = flatnessB <= within / 4;
            if ((flatA && flatB) || depth >= 48) {
                PointF a0 = a[0], a1 = a[a.Length - 1], b0 = b[0], b1 = b[b.Length - 1];
                if (PathCurves.DistanceBetweenSegments(a0, a1, b0, b1) > within + flatnessA + flatnessB)
                    return false;
                if (exclusions != null) {
                    PointF nearA, nearB;
                    NearestPoints(a0, a1, b0, b1, out nearA, out nearB);
                    if (exclusions.Hold(nearA) && exclusions.Hold(nearB))
                        return false;
                }
                return true;
            }

            PointF[] first, second;
            float halfWeight;
            bool halveA = !flatA && (flatB || Math.Max(boundsA.Width, boundsA.Height) >= Math.Max(boundsB.Width, boundsB.Height));
            if (halveA) {
                PathCurves.Halve(a, weightA, out first, out second, out halfWeight);
                return Approach(first, halfWeight, b, weightB, within, exclusions, depth + 1) ||
                       Approach(second, halfWeight, b, weightB, within, exclusions, depth + 1);
            }
            PathCurves.Halve(b, weightB, out first, out second, out halfWeight);
            return Approach(a, weightA, first, halfWeight, within, exclusions, depth + 1) ||
                   Approach(a, weightA, second, halfWeight, within, exclusions, depth + 1);
        }

        // The nearest points of two segments, approximately: the end of one and its nearest point on the other, of the
        // four such pairs the nearest, or the crossing of the segments.
        private static void NearestPoints(PointF a0, PointF a1, PointF b0, PointF b1, out PointF nearA, out PointF nearB)
        {
            nearA = a0;
            nearB = Geometry.ClosestPointOnLineSegment(b0, b1, a0);
            double best = Geometry.Distance(nearA, nearB);

            // Compare one pair of nearest points with the best so far.
            void Consider(PointF onA, PointF onB, ref PointF bestA, ref PointF bestB, ref double bestDistance)
            {
                double between = Geometry.Distance(onA, onB);
                if (between < bestDistance) {
                    bestDistance = between;
                    bestA = onA;
                    bestB = onB;
                }
            }

            Consider(a1, Geometry.ClosestPointOnLineSegment(b0, b1, a1), ref nearA, ref nearB, ref best);
            Consider(Geometry.ClosestPointOnLineSegment(a0, a1, b0), b0, ref nearA, ref nearB, ref best);
            Consider(Geometry.ClosestPointOnLineSegment(a0, a1, b1), b1, ref nearA, ref nearB, ref best);
        }

        // Find the root of an element's set, halving the path to it.
        private static int Find(int[] parent, int element)
        {
            while (parent[element] != element) {
                parent[element] = parent[parent[element]];
                element = parent[element];
            }
            return element;
        }

        // Join the sets of two elements: the root of the joined set is the least of the two roots.
        private static void Join(int[] parent, int a, int b)
        {
            int rootA = Find(parent, a), rootB = Find(parent, b);
            if (rootA != rootB)
                parent[Math.Max(rootA, rootB)] = Math.Min(rootA, rootB);
        }
    }
}
