using System;
using System.Collections.Generic;
using System.Drawing;

namespace PurplePen.MapModel
{
    using PurplePen.Graphics2D;

    // The assembly of the union (unionin kokoaminen, ticket 033): the union of a palette cutter from the unions of its
    // outline clusters, without path operations. The outlines of two clusters do not meet, apart from the pieces of a cut
    // stroke shape at their cut edges (StrokeShapeCut), so each contour of the union of one cluster lies wholly inside or
    // outside the union of another. The assembly removes the cut edges between the unions of two clusters and joins
    // their contours, and then leaves out each contour that lies inside the union of another cluster, as a point of the
    // contour shows. Each contour that stays bounds the union with the union on the same side as in the union of its
    // cluster, so the result is explicit without an orientation of the whole map. Where a cut edge between two clusters
    // cannot be joined, the two clusters are one: the geometric conversions unite their outlines together.
    internal static class UnionAssembly
    {
        // The largest distance of a curve from its chord in the winding of a union at a point of a contour of another: the
        // contours of two unions lie farther apart than the distance of the meeting less twice the distance of a line of
        // a union from its outlines (PaletteCutter.MeetingDistance).
        private const double WindingFlatness = 0.001;

        // A cut edge between the unions of two clusters: the union of the first has the line from A to B, and the union of
        // the second the line from B to A.
        internal readonly struct CutEdge
        {
            public readonly int First, Second;
            public readonly PointF A, B;

            // Make a cut edge.
            public CutEdge(int first, int second, PointF a, PointF b)
            {
                First = first;
                Second = second;
                A = a;
                B = b;
            }
        }

        // A contour of the assembled union: its lines and curves, and the regions whose unions it comes from.
        private sealed class Contour
        {
            public readonly List<GraphicsPathSegment> Segments;
            public readonly HashSet<int> Regions;

            // Make a contour.
            public Contour(List<GraphicsPathSegment> segments, HashSet<int> regions)
            {
                Segments = segments;
                Regions = regions;
            }
        }

        // A region: the union of one cluster, or of the clusters whose cut edges could not be joined, as figures, with its
        // bounds, and the lines and curves of its figures in horizontal bands, for its winding at a point.
        private sealed class Region
        {
            public readonly List<List<GraphicsPathSegment>> Figures;
            public readonly RectangleF Bounds;
            private readonly List<GraphicsPathSegment>[] bands;
            private readonly float bandHeight;

            // The number of horizontal bands of a region with many lines and curves.
            private const int BandCount = 256;

            // Make a region from the parts of its union.
            public Region(IReadOnlyList<GraphicsPathPart> union)
            {
                Figures = PathCurves.GetFigures(union);
                float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
                int count = 0;
                foreach (List<GraphicsPathSegment> figure in Figures) {
                    foreach (GraphicsPathSegment segment in figure) {
                        RectangleF bounds = PathCurves.BoundsOf(segment.Points);
                        left = Math.Min(left, bounds.Left);
                        top = Math.Min(top, bounds.Top);
                        right = Math.Max(right, bounds.Right);
                        bottom = Math.Max(bottom, bounds.Bottom);
                        ++count;
                    }
                }
                Bounds = (count == 0) ? RectangleF.Empty : RectangleF.FromLTRB(left, top, right, bottom);
                if (count <= BandCount || Bounds.Height <= 0)
                    return;

                bandHeight = Bounds.Height / BandCount;
                bands = new List<GraphicsPathSegment>[BandCount];
                foreach (List<GraphicsPathSegment> figure in Figures) {
                    foreach (GraphicsPathSegment segment in figure) {
                        RectangleF bounds = PathCurves.BoundsOf(segment.Points);
                        int first = BandOf(bounds.Top), last = BandOf(bounds.Bottom);
                        for (int band = first; band <= last; ++band) {
                            if (bands[band] == null)
                                bands[band] = new List<GraphicsPathSegment>();
                            bands[band].Add(segment);
                        }
                    }
                }
            }

            // The band that holds a y coordinate.
            private int BandOf(float y)
            {
                return Math.Max(0, Math.Min(BandCount - 1, (int)Math.Floor((y - Bounds.Top) / bandHeight)));
            }

            // The winding number of the union at a point.
            public int GetWinding(PointF point)
            {
                if (!Bounds.Contains(point))
                    return 0;
                if (bands == null)
                    return PathCurves.GetWinding(Figures, point, WindingFlatness);
                List<GraphicsPathSegment> band = bands[BandOf(point.Y)];
                return (band == null) ? 0 : PathCurves.GetWinding(new List<GraphicsPathSegment>[] { band }, point, WindingFlatness);
            }
        }

        // The union of a palette cutter from the unions of its outline clusters.
        // unions: the union of each cluster, explicit where the path operations made it.
        // cutEdges: the cut edges between the unions of two clusters.
        // uniteClusters: the union of the outlines of clusters together, which the geometric conversions make, for two
        //   clusters whose cut edge cannot be joined: Skia can take the ends of a cut edge as other points.
        public static List<GraphicsPathPart> Assemble(IReadOnlyList<IReadOnlyList<GraphicsPathPart>> unions, IReadOnlyList<CutEdge> cutEdges,
                                                      Func<IReadOnlyList<int>, IReadOnlyList<GraphicsPathPart>> uniteClusters)
        {
            // The clusters that are one, as sets whose roots keep the union of all their clusters.
            int[] merged = new int[unions.Count];
            IReadOnlyList<GraphicsPathPart>[] unionOf = new IReadOnlyList<GraphicsPathPart>[unions.Count];
            List<int>[] membersOf = new List<int>[unions.Count];
            for (int index = 0; index < unions.Count; ++index) {
                merged[index] = index;
                unionOf[index] = unions[index];
                membersOf[index] = new List<int> { index };
            }

            while (true) {
                // The cut edges between two sets, and the sets that share cut edges, as groups.
                List<CutEdge> edges = new List<CutEdge>();
                foreach (CutEdge edge in cutEdges) {
                    int first = Find(merged, edge.First), second = Find(merged, edge.Second);
                    if (first != second)
                        edges.Add(new CutEdge(first, second, edge.A, edge.B));
                }
                int[] parent = (int[])merged.Clone();
                foreach (CutEdge edge in edges)
                    Join(parent, edge.First, edge.Second);
                Dictionary<int, List<int>> groups = new Dictionary<int, List<int>>();
                Dictionary<int, List<CutEdge>> edgesOfGroup = new Dictionary<int, List<CutEdge>>();
                for (int index = 0; index < unions.Count; ++index) {
                    if (Find(merged, index) != index)
                        continue;
                    int root = Find(parent, index);
                    List<int> group;
                    if (!groups.TryGetValue(root, out group)) {
                        group = new List<int>();
                        groups.Add(root, group);
                    }
                    group.Add(index);
                }
                foreach (CutEdge edge in edges) {
                    int root = Find(parent, edge.First);
                    List<CutEdge> groupEdges;
                    if (!edgesOfGroup.TryGetValue(root, out groupEdges)) {
                        groupEdges = new List<CutEdge>();
                        edgesOfGroup.Add(root, groupEdges);
                    }
                    groupEdges.Add(edge);
                }

                // The contours of each group, its cut edges joined, and the regions that the contours lie inside or
                // outside: the union of each set.
                List<Region> regions = new List<Region>();
                List<Contour> contours = new List<Contour>();
                List<CutEdge> failed = new List<CutEdge>();
                foreach (KeyValuePair<int, List<int>> group in groups) {
                    List<Contour> groupContours = new List<Contour>();
                    foreach (int set in group.Value) {
                        Region region = new Region(unionOf[set]);
                        int regionIndex = regions.Count;
                        regions.Add(region);
                        foreach (List<GraphicsPathSegment> figure in region.Figures)
                            groupContours.Add(new Contour(figure, new HashSet<int> { regionIndex }));
                    }
                    List<CutEdge> groupEdges;
                    if (!edgesOfGroup.TryGetValue(group.Key, out groupEdges)) {
                        contours.AddRange(groupContours);
                        continue;
                    }
                    List<Contour> joined = JoinCutEdges(groupContours, groupEdges, failed);
                    if (joined != null)
                        contours.AddRange(joined);
                }

                // A cut edge that cannot be joined makes its two sets one, whose union the geometric conversions make from
                // the outlines of their clusters, and the assembly begins again.
                if (failed.Count > 0) {
                    foreach (CutEdge edge in failed) {
                        int first = Find(merged, edge.First), second = Find(merged, edge.Second);
                        if (first == second)
                            continue;
                        merged[Math.Max(first, second)] = Math.Min(first, second);
                        int root = Math.Min(first, second), other = Math.Max(first, second);
                        membersOf[root].AddRange(membersOf[other]);
                        membersOf[other] = null;
                        unionOf[other] = null;
                        unionOf[root] = null;
                    }
                    for (int index = 0; index < unions.Count; ++index) {
                        if (Find(merged, index) == index && unionOf[index] == null)
                            unionOf[index] = uniteClusters(membersOf[index]);
                    }
                    continue;
                }

                // Each contour that lies inside the union of a region that it does not come from is left out.
                RegionGrid grid = new RegionGrid(regions);
                List<List<GraphicsPathSegment>> kept = new List<List<GraphicsPathSegment>>();
                foreach (Contour contour in contours) {
                    PointF point = PathCurves.PointAt(contour.Segments[0], 0.5);
                    bool inside = false;
                    foreach (int region in grid.RegionsAt(point)) {
                        if (!contour.Regions.Contains(region) && regions[region].GetWinding(point) != 0) {
                            inside = true;
                            break;
                        }
                    }
                    if (!inside)
                        kept.Add(contour.Segments);
                }
                return PathCurves.GetParts(kept);
            }
        }

        // A run of the lines and the curves of a contour between two cut edges that are removed: from the end of one cut
        // edge to the start of the next.
        private sealed class Chain
        {
            public readonly List<GraphicsPathSegment> Segments = new List<GraphicsPathSegment>();
            public readonly HashSet<int> Regions;
            public PointF Start, End;
            public bool Taken;

            // Make a chain of the contour of regions.
            public Chain(HashSet<int> regions)
            {
                Regions = regions;
            }
        }

        // The contours of a group of sets of clusters with their cut edges removed and joined: the runs between the cut
        // edges of the contours, each followed by the run that starts at its end. Null where a cut edge is not a line once
        // in each direction, which the list of the cut edges that cannot be joined gets, or where the runs do not join one
        // to one, when the list gets all the cut edges of the group.
        // contours: the contours of the unions of the sets of the group.
        // edges: the cut edges between the sets of the group.
        // failed: the list that gets the cut edges that cannot be joined.
        private static List<Contour> JoinCutEdges(List<Contour> contours, List<CutEdge> edges, List<CutEdge> failed)
        {
            // The lines between the ends of cut edges.
            HashSet<PointF> ends = new HashSet<PointF>();
            foreach (CutEdge edge in edges) {
                ends.Add(edge.A);
                ends.Add(edge.B);
            }
            Dictionary<(PointF, PointF), List<(int, int)>> lines = new Dictionary<(PointF, PointF), List<(int, int)>>();
            for (int contour = 0; contour < contours.Count; ++contour) {
                List<GraphicsPathSegment> segments = contours[contour].Segments;
                for (int index = 0; index < segments.Count; ++index) {
                    GraphicsPathSegment segment = segments[index];
                    if (!segment.IsLine || !ends.Contains(segment.Start) || !ends.Contains(segment.End))
                        continue;
                    List<(int, int)> at;
                    if (!lines.TryGetValue((segment.Start, segment.End), out at)) {
                        at = new List<(int, int)>();
                        lines.Add((segment.Start, segment.End), at);
                    }
                    at.Add((contour, index));
                }
            }

            // The lines to remove: each cut edge once in each direction.
            HashSet<(int, int)> removed = new HashSet<(int, int)>();
            int failedBefore = failed.Count;
            foreach (CutEdge edge in edges) {
                List<(int, int)> forward, backward;
                if (!lines.TryGetValue((edge.A, edge.B), out forward) || !lines.TryGetValue((edge.B, edge.A), out backward) ||
                    forward.Count != 1 || backward.Count != 1) {
                    failed.Add(edge);
                    continue;
                }
                removed.Add(forward[0]);
                removed.Add(backward[0]);
            }
            if (failed.Count > failedBefore)
                return null;

            // The runs of the contours between the removed lines, and the contours without one.
            List<Contour> result = new List<Contour>();
            List<Chain> chains = new List<Chain>();
            for (int contour = 0; contour < contours.Count; ++contour) {
                List<GraphicsPathSegment> segments = contours[contour].Segments;
                int first = -1;
                for (int index = 0; index < segments.Count; ++index) {
                    if (removed.Contains((contour, index))) {
                        first = index;
                        break;
                    }
                }
                if (first < 0) {
                    result.Add(contours[contour]);
                    continue;
                }
                Chain chain = null;
                for (int step = 1; step <= segments.Count; ++step) {
                    int index = (first + step) % segments.Count;
                    if (removed.Contains((contour, index))) {
                        if (chain == null || chain.Segments.Count == 0)
                            return FailAll(edges, failed);
                        chain.End = segments[index].Start;
                        chain = null;
                        continue;
                    }
                    if (chain == null) {
                        chain = new Chain(contours[contour].Regions) { Start = segments[index].Start };
                        chains.Add(chain);
                    }
                    chain.Segments.Add(segments[index]);
                }
                if (chain != null)
                    return FailAll(edges, failed);
            }

            // Each run is followed by the run that starts at its end.
            Dictionary<PointF, Chain> startingAt = new Dictionary<PointF, Chain>();
            foreach (Chain chain in chains) {
                if (startingAt.ContainsKey(chain.Start))
                    return FailAll(edges, failed);
                startingAt.Add(chain.Start, chain);
            }
            foreach (Chain start in chains) {
                if (start.Taken)
                    continue;
                List<GraphicsPathSegment> segments = new List<GraphicsPathSegment>();
                HashSet<int> regions = new HashSet<int>();
                Chain chain = start;
                while (!chain.Taken) {
                    chain.Taken = true;
                    segments.AddRange(chain.Segments);
                    regions.UnionWith(chain.Regions);
                    if (!startingAt.TryGetValue(chain.End, out chain))
                        return FailAll(edges, failed);
                }
                if (chain != start)
                    return FailAll(edges, failed);
                result.Add(new Contour(segments, regions));
            }
            return result;
        }

        // Give all the cut edges of a group as the cut edges that cannot be joined, and no contours.
        private static List<Contour> FailAll(List<CutEdge> edges, List<CutEdge> failed)
        {
            failed.AddRange(edges);
            return null;
        }

        // The regions in the cells of a grid, by their bounds.
        private sealed class RegionGrid
        {
            private readonly float cellSize;
            private readonly float originX, originY;
            private readonly Dictionary<long, List<int>> cells = new Dictionary<long, List<int>>();

            // The most cells across the bounds of all the regions.
            private const int CellsAcross = 512;

            // Make the grid of regions.
            public RegionGrid(List<Region> regions)
            {
                RectangleF all = RectangleF.Empty;
                foreach (Region region in regions) {
                    if (!region.Bounds.IsEmpty)
                        all = all.IsEmpty ? region.Bounds : RectangleF.Union(all, region.Bounds);
                }
                originX = all.Left;
                originY = all.Top;
                cellSize = Math.Max(Math.Max(all.Width, all.Height) / CellsAcross, 1E-3F);
                for (int index = 0; index < regions.Count; ++index) {
                    RectangleF bounds = regions[index].Bounds;
                    if (bounds.IsEmpty)
                        continue;
                    for (int x = CellOf(bounds.Left, originX); x <= CellOf(bounds.Right, originX); ++x) {
                        for (int y = CellOf(bounds.Top, originY); y <= CellOf(bounds.Bottom, originY); ++y) {
                            List<int> list;
                            if (!cells.TryGetValue(KeyOf(x, y), out list)) {
                                list = new List<int>();
                                cells.Add(KeyOf(x, y), list);
                            }
                            list.Add(index);
                        }
                    }
                }
            }

            // The column or the row of a coordinate.
            private int CellOf(float coordinate, float origin)
            {
                return (int)Math.Floor((coordinate - origin) / cellSize);
            }

            // The key of a cell.
            private static long KeyOf(int x, int y)
            {
                return ((long)x << 32) | (uint)y;
            }

            // The regions whose bounds may hold a point.
            public IEnumerable<int> RegionsAt(PointF point)
            {
                List<int> list;
                if (cells.TryGetValue(KeyOf(CellOf(point.X, originX), CellOf(point.Y, originY)), out list))
                    return list;
                return Array.Empty<int>();
            }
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
