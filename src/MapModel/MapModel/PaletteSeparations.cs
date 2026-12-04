using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Drawing;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;

namespace PurplePen.MapModel
{
    using PurplePen.Graphics2D;

    // The intermediate layer, which pass 1 makes from the map alone (Map.PaletteSeparations). The map has one palette
    // separation for each palette color, in palette order. A palette separation has the palette color coverages of the
    // symbols in its palette color, and its palette cutters group them by their configuration. The clipping objects of
    // a palette color coverage of a symbol limit where its coverage prototype applies.
    // The intermediate layer is not source data. Its units are derived values of the map: the map makes each of them
    // when it is necessary the first time, and a change of the map makes them invalid. A read of the contents of an
    // invalid unit throws a MapUsageException, and the next read of Map.PaletteSeparations makes the units again. The
    // units are read within Map.Read or Map.Write, as the map is. Several readers can read them at the same time, and
    // all of them get the same objects.

    // A palette color coverage of a symbol: the coverage of one symbol in one palette color with one coverage prototype
    // G, the triple (Symbol, SymColor, G). Its coverage is G under the transformation M of its configuration, inside the
    // union of its clipping objects. It refers to its symbol, its palette color and its coverage prototype, and copies
    // nothing. It keeps its own derived values.
    public sealed class SymbolCoverage
    {
        private readonly Map map;
        private readonly long madeAt;           // The change count of the map when the map made the coverage.
        private readonly Symbol symbol;
        private readonly SymColor color;
        private readonly CoveragePrototype prototype;
        private readonly Matrix transformation;  // The transformation M of the configuration.
        private IReadOnlyList<ClippingObject> clippingObjects;     // The clipping objects, after the first read made them.
        private float[] dashResolutions;        // The resolutions above which its dashed line components are solid, after the first read made them.
        private IReadOnlyList<ClippingObject>[] solidClippingObjects;   // The clipping objects at the resolutions of drawings, by the number of solid dashed line components.

        // Make a palette color coverage of a symbol.
        // map: the map that makes the coverage.
        // madeAt: the change count of the map.
        // symbol: the symbol.
        // color: the palette color.
        // prototype: the coverage prototype.
        internal SymbolCoverage(Map map, long madeAt, Symbol symbol, SymColor color, CoveragePrototype prototype)
        {
            this.map = map;
            this.madeAt = madeAt;
            this.symbol = symbol;
            this.color = color;
            this.prototype = prototype;
            this.transformation = prototype.GetTransformation(symbol);
        }

        // The symbol.
        public Symbol Symbol
        {
            get { return symbol; }
        }

        // The palette color.
        public SymColor Color
        {
            get { return color; }
        }

        // The coverage prototype G.
        public CoveragePrototype Prototype
        {
            get { return prototype; }
        }

        // A copy of the transformation M of the configuration, from the coordinates of the coverage prototype to those of
        // the map. M of the full coverage is the identity. M of a hatching or an area pattern comes from the angle and the
        // rotation center of the area symbol and from the angle and the offset of the hatching or the area pattern
        // (CoveragePrototype.GetTransformation).
        public Matrix Transformation
        {
            get { return transformation.Clone(); }
        }

        // The clipping objects, in the order in which the drawing code of the symbol draws their shapes. They are a
        // derived value of the coverage, which the first read makes. The symbol definition makes them with its geometry
        // method (SymDef.MakeClippingObjects). A coverage can have no clipping objects. The clipping object of a
        // hatching or a clipped area pattern is the area that it fills.
        public IReadOnlyList<ClippingObject> ClippingObjects
        {
            get
            {
                map.CheckDerivedValue(madeAt);

                IReadOnlyList<ClippingObject> made = Volatile.Read(ref clippingObjects);
                if (made == null) {
                    made = symbol.Definition.MakeClippingObjects(symbol, color, prototype, 0);
                    made = Interlocked.CompareExchange(ref clippingObjects, made, null) ?? made;
                }

                return made;
            }
        }

        // The clipping objects at the resolution of a drawing, a channel conversion of the clipping objects: a dashed line
        // component whose gaps are all shorter than the resolution is solid, as the old drawing draws it
        // (LineSymDef.DrawDashedWithOffset). This applies to the line symbols, the area borders and the component
        // definitions of combinations. At the resolution 0, they are the clipping objects of the coverage (ClippingObjects).
        // The conversion depends on the resolution only through which dashed line components are solid, and the coverage
        // keeps its result for each set of solid dashed line components, as it keeps its clipping objects.
        // resolution: the resolution of the drawing: the size of a pixel, in paper coordinates.
        public IReadOnlyList<ClippingObject> GetClippingObjects(float resolution)
        {
            map.CheckDerivedValue(madeAt);

            // The number of dashed line components that are solid at the resolution.
            float[] resolutions = GetDashResolutions();
            int solid = 0;
            while (solid < resolutions.Length && resolutions[solid] < resolution)
                ++solid;
            if (solid == 0)
                return ClippingObjects;

            IReadOnlyList<ClippingObject>[] kept = Volatile.Read(ref solidClippingObjects);
            if (kept == null) {
                kept = new IReadOnlyList<ClippingObject>[resolutions.Length + 1];
                kept = Interlocked.CompareExchange(ref solidClippingObjects, kept, null) ?? kept;
            }

            IReadOnlyList<ClippingObject> made = Volatile.Read(ref kept[solid]);
            if (made == null) {
                made = symbol.Definition.MakeClippingObjects(symbol, color, prototype, resolution);
                made = Interlocked.CompareExchange(ref kept[solid], made, null) ?? made;
            }

            return made;
        }

        // The distinct resolutions above which the dashed line components of the coverage are solid, from the smallest
        // (SymDef.AddDashResolutions). Only the full coverage has line components. The first read makes them.
        private float[] GetDashResolutions()
        {
            float[] made = Volatile.Read(ref dashResolutions);
            if (made == null) {
                List<float> resolutions = new List<float>();
                if (prototype == CoveragePrototype.FullCoverage)
                    symbol.Definition.AddDashResolutions(resolutions, color);
                made = resolutions.Where(resolution => !float.IsNaN(resolution)).Distinct().OrderBy(resolution => resolution).ToArray();
                made = Interlocked.CompareExchange(ref dashResolutions, made, null) ?? made;
            }

            return made;
        }

        // The expansion of the coverage prototype of a hatching or a clipped area pattern over the bounds of the area:
        // the hatch lines or the elements of the area pattern in the palette color, as single clipping objects at the
        // places and with the steps of the drawing, in the order of the drawing. The coverage of the palette color coverage
        // is the expansion inside its clipping objects. The expansion of an irregular area pattern is the placements of
        // its elements. It is a channel conversion, which each call makes again: the map does not keep it.
        public IReadOnlyList<ClippingObject> ExpandPrototype()
        {
            return ExpandPrototype(((AreaSymbol)symbol).Path.BoundingBox);
        }

        // The expansion of the coverage prototype of a hatching or a clipped area pattern over a rectangle, with the
        // transformation M of this palette color coverage: the hatch lines or the elements of the area pattern that reach
        // the rectangle, as ExpandPrototype gives them over the bounds of the area. The pattern of an area cluster is the
        // expansion of its first palette color coverage over the bounds of the cluster (AreaCluster.Bounds). It is a
        // channel conversion, which each call makes again: the map does not keep it.
        // bounds: the rectangle, in the coordinates of the map.
        public IReadOnlyList<ClippingObject> ExpandPrototype(RectangleF bounds)
        {
            map.CheckDerivedValue(madeAt);
            return prototype.Expand(symbol, bounds);
        }

        // The transformation M of the configuration, which is not copied.
        internal Matrix TransformationOfConfiguration
        {
            get { return transformation; }
        }

        public override string ToString()
        {
            return string.Format("{0} in {1}, {2}", symbol.Definition.Name, color.Name, prototype);
        }
    }

    // A palette separation: the palette color coverages of the symbols in one palette color, in the order in which the
    // drawing of the map draws the symbols (Map.DrawColor). It keeps its palette cutters as a derived value.
    public sealed class PaletteSeparation
    {
        private readonly Map map;
        private readonly long madeAt;           // The change count of the map when the map made the separation.
        private readonly SymColor color;
        private readonly ReadOnlyCollection<SymbolCoverage> symbolCoverages;
        private IReadOnlyList<PaletteCutter> cutters;      // The palette cutters, after the first read made them.
        private Dictionary<SymbolCoverage, AreaCluster> areaClusterOfCoverage;     // After the first read made it.
        private Dictionary<SymbolCoverage, PaletteCutter> cutterOfCoverage;        // After the first read made it.

        // Make a palette separation.
        // map: the map that makes the separation.
        // madeAt: the change count of the map.
        // color: the palette color.
        // symbolCoverages: the palette color coverages of the symbols in the palette color, in the order of the drawing.
        internal PaletteSeparation(Map map, long madeAt, SymColor color, IEnumerable<SymbolCoverage> symbolCoverages)
        {
            this.map = map;
            this.madeAt = madeAt;
            this.color = color;
            this.symbolCoverages = symbolCoverages.ToList().AsReadOnly();
        }

        // The palette color.
        public SymColor Color
        {
            get { return color; }
        }

        // The palette color coverages of the symbols, in the order in which the drawing of the map draws the symbols.
        public IReadOnlyList<SymbolCoverage> SymbolCoverages
        {
            get
            {
                map.CheckDerivedValue(madeAt);
                return symbolCoverages;
            }
        }

        // The palette cutters, in the order of their first palette color coverages. Each palette color coverage of a
        // symbol is in one of them. They are a derived value of the separation, which the first read makes.
        public IReadOnlyList<PaletteCutter> Cutters
        {
            get
            {
                map.CheckDerivedValue(madeAt);

                IReadOnlyList<PaletteCutter> made = Volatile.Read(ref cutters);
                if (made == null) {
                    made = MakeCutters();
                    made = Interlocked.CompareExchange(ref cutters, made, null) ?? made;
                }

                return made;
            }
        }

        // The area cluster of a palette color coverage of a hatching or a clipped area pattern in the separation, or null
        // for a palette color coverage of the full coverage. The area clusters are the derived values of the palette
        // cutters (PaletteCutter.AreaClusters), and the first read makes those of all the palette cutters.
        // coverage: the palette color coverage.
        internal AreaCluster GetAreaCluster(SymbolCoverage coverage)
        {
            map.CheckDerivedValue(madeAt);

            Dictionary<SymbolCoverage, AreaCluster> made = Volatile.Read(ref areaClusterOfCoverage);
            if (made == null) {
                made = new Dictionary<SymbolCoverage, AreaCluster>();
                foreach (PaletteCutter cutter in Cutters) {
                    foreach (AreaCluster cluster in cutter.AreaClusters) {
                        foreach (SymbolCoverage member in cluster.SymbolCoverages)
                            made.Add(member, cluster);
                    }
                }
                made = Interlocked.CompareExchange(ref areaClusterOfCoverage, made, null) ?? made;
            }

            AreaCluster areaCluster;
            return made.TryGetValue(coverage, out areaCluster) ? areaCluster : null;
        }

        // The palette cutter of a palette color coverage of the separation. The first read makes the dictionary of the
        // palette cutters of all the coverages.
        // coverage: the palette color coverage.
        internal PaletteCutter GetPaletteCutter(SymbolCoverage coverage)
        {
            map.CheckDerivedValue(madeAt);

            Dictionary<SymbolCoverage, PaletteCutter> made = Volatile.Read(ref cutterOfCoverage);
            if (made == null) {
                made = new Dictionary<SymbolCoverage, PaletteCutter>();
                foreach (PaletteCutter cutter in Cutters) {
                    foreach (SymbolCoverage member in cutter.SymbolCoverages)
                        made.Add(member, cutter);
                }
                made = Interlocked.CompareExchange(ref cutterOfCoverage, made, null) ?? made;
            }

            return made[coverage];
        }

        // Make the palette cutters: one for each configuration of the palette color coverages, in the order of their first
        // palette color coverages. A configuration is the palette color, the coverage prototype G and the transformation
        // M. Two configurations are the same when they have the same coverage prototype and the same normal form of M
        // (CoveragePrototype.GetNormalForm), and the palette cutter of a configuration has that normal form. All the
        // affine maps are symmetries of the full coverage, so the palette color coverages with the full coverage have one
        // configuration, whose M is the identity.
        private IReadOnlyList<PaletteCutter> MakeCutters()
        {
            if (symbolCoverages.Count == 0)
                return Array.Empty<PaletteCutter>();

            Dictionary<Configuration, List<SymbolCoverage>> coveragesOfConfigurations = new Dictionary<Configuration, List<SymbolCoverage>>();
            List<(Configuration configuration, Matrix normalForm)> configurations = new List<(Configuration, Matrix)>();
            foreach (SymbolCoverage coverage in symbolCoverages) {
                Matrix normalForm = coverage.Prototype.GetNormalForm(coverage.TransformationOfConfiguration);
                Configuration configuration = new Configuration(coverage.Prototype, normalForm.Elements);
                List<SymbolCoverage> coverages;
                if (!coveragesOfConfigurations.TryGetValue(configuration, out coverages)) {
                    coverages = new List<SymbolCoverage>();
                    coveragesOfConfigurations.Add(configuration, coverages);
                    configurations.Add((configuration, normalForm));
                }
                coverages.Add(coverage);
            }

            PaletteCutter[] cutters = new PaletteCutter[configurations.Count];
            for (int i = 0; i < cutters.Length; ++i) {
                (Configuration configuration, Matrix normalForm) = configurations[i];
                cutters[i] = new PaletteCutter(map, madeAt, configuration.Prototype, normalForm, coveragesOfConfigurations[configuration].AsReadOnly());
            }

            return Array.AsReadOnly(cutters);
        }

        // A configuration in a palette separation: the coverage prototype, and the elements of the normal form of M.
        private readonly struct Configuration : IEquatable<Configuration>
        {
            public readonly CoveragePrototype Prototype;
            private readonly float m11, m12, m21, m22, dx, dy;

            // Make a configuration.
            // prototype: the coverage prototype.
            // normalForm: the elements of the normal form of M, as Matrix.Elements gives them.
            public Configuration(CoveragePrototype prototype, float[] normalForm)
            {
                Prototype = prototype;
                m11 = normalForm[0];
                m12 = normalForm[1];
                m21 = normalForm[2];
                m22 = normalForm[3];
                dx = normalForm[4];
                dy = normalForm[5];
            }

            public bool Equals(Configuration other)
            {
                return Prototype == other.Prototype && m11 == other.m11 && m12 == other.m12 && m21 == other.m21 && m22 == other.m22 &&
                       dx == other.dx && dy == other.dy;
            }

            public override bool Equals(object obj)
            {
                return obj is Configuration other && Equals(other);
            }

            public override int GetHashCode()
            {
                return HashCode.Combine(RuntimeHelpers.GetHashCode(Prototype), m11, m12, m21, m22, dx, dy);
            }
        }

        public override string ToString()
        {
            return string.Format("{0}, {1} palette color coverages", color.Name, symbolCoverages.Count);
        }
    }

    // A palette cutter: the palette color coverages of the symbols in one palette separation that have the same
    // configuration. It cuts the uniform color of the palette color to the coverage that its coverage prototype G under
    // its transformation M gives inside the union of the clipping objects of its palette color coverages.
    public sealed class PaletteCutter
    {
        private readonly Map map;
        private readonly long madeAt;           // The change count of the map when the map made the cutter.
        private readonly CoveragePrototype prototype;
        private readonly Matrix transformation;
        private readonly IReadOnlyList<SymbolCoverage> symbolCoverages;
        private IReadOnlyList<AreaCluster> areaClusters;   // The area clusters, after the first read made them.
        private ClippingObject union;            // The union of the clipping objects, after the first read made it.

        // The tolerance of the stroke shapes in the union, in the coordinates of the map: 0.001 mm, one step of the
        // coordinates that the SVG export writes, so that the approximation of a stroke shape stays within the precision
        // with which the file writes it.
        public const float StrokeShapeTolerance = 0.001F;

        // The tolerance of the union for the curves that the geometric conversions cannot unite as they are, in the
        // coordinates of the map: 0.0001 mm, a tenth of a step of the coordinates that the SVG export writes. The path
        // operations of Skia make the conics quadratic Bezier curves within it (Skia_PathGeometry.Unite).
        public const float UnionTolerance = 0.0001F;

        // The shortest path of a stroked shape that the union takes, in the coordinates of the map: a shorter path is left
        // out, as OCAD leaves out such paths (@Pauli, Dec 3). The path operations of Skia gave no union of a closed loop of
        // a cliff of McHugh Creek.omap, 0.15 by 0.08 mm with a pen of 0.2 mm, and about 0.34 mm long. The value is not
        // measured in OCAD yet.
        public const float ShortestStrokedPath = 0.5F;

        // The distance within which two outlines meet, in the coordinates of the map: 0.05 mm. The outlines that meet,
        // directly or through others, are an outline cluster, which the geometric conversions unite. A line of the union
        // of a cluster lies within a hundred tolerances of the union (0.01 mm) of the outlines that it unites, as the
        // check of the path operations holds it (Skia_PathGeometry), so the contours of the unions of two clusters lie
        // more than 0.03 mm apart and do not cross, and the assembly of the union needs no path operation (ticket 033).
        public const float MeetingDistance = 0.05F;

        // The size of a cell of the outline index of the meetings, in the coordinates of the map: eight distances of the
        // meeting, so that a cell holds few pieces of outlines.
        private const float MeetingCellSize = 8 * MeetingDistance;

        // The distance from a cut edge within which no other outline and no other part of the cut stroke shape comes, and
        // within which the two pieces of the stroke shape at the cut edge do not meet, in the coordinates of the map.
        private const float CutClearance = 3 * MeetingDistance;

        // Make a palette cutter.
        // map: the map that makes the cutter.
        // madeAt: the change count of the map.
        // prototype: the coverage prototype G of the configuration.
        // transformation: the transformation M of the configuration, in its normal form (CoveragePrototype.GetNormalForm).
        //   It is not copied.
        // symbolCoverages: the palette color coverages of the symbols with the configuration.
        internal PaletteCutter(Map map, long madeAt, CoveragePrototype prototype, Matrix transformation, IReadOnlyList<SymbolCoverage> symbolCoverages)
        {
            this.map = map;
            this.madeAt = madeAt;
            this.prototype = prototype;
            this.transformation = transformation;
            this.symbolCoverages = symbolCoverages;
        }

        // The coverage prototype G.
        public CoveragePrototype Prototype
        {
            get { return prototype; }
        }

        // A copy of the transformation M, from the coordinates of the coverage prototype to those of the map, in its
        // normal form: its translation is in a fundamental domain of the translation symmetries of the coverage
        // prototype, and it is rounded to a fixed precision (CoveragePrototype.GetNormalForm). The transformations of the
        // palette color coverages of the palette cutter have this normal form.
        public Matrix Transformation
        {
            get { return transformation.Clone(); }
        }

        // The palette color coverages of the symbols with the configuration, in the order of the palette separation.
        public IReadOnlyList<SymbolCoverage> SymbolCoverages
        {
            get
            {
                map.CheckDerivedValue(madeAt);
                return symbolCoverages;
            }
        }

        // The area clusters of a palette cutter of a hatching or a clipped area pattern, in the order of their first
        // palette color coverages: the palette color coverages whose areas are connected by bounding boxes that overlap or
        // touch. An area whose contours meet (SymPathWithHoles.ContoursMeet), or that meets no other area of the palette
        // cutter, is a cluster of its own. A palette cutter of the full coverage has none. They are a derived value of the
        // palette cutter, which the first read makes.
        public IReadOnlyList<AreaCluster> AreaClusters
        {
            get
            {
                map.CheckDerivedValue(madeAt);

                IReadOnlyList<AreaCluster> made = Volatile.Read(ref areaClusters);
                if (made == null) {
                    made = MakeAreaClusters();
                    made = Interlocked.CompareExchange(ref areaClusters, made, null) ?? made;
                }

                return made;
            }
        }

        // The union of the palette cutter: the true union of the clipping objects of its palette color coverages, which
        // limits where its coverage prototype applies. It is a filled path under the nonzero rule at the identity placement,
        // whose contours do not cross or overlap, and in which a hole winds against the contour that holds it, so that each
        // fill rule fills the same points and a reader does not unite the clipping objects again. Its edges are pieces of
        // the curves of the clipping objects, divided where they cut each other: it keeps the curves. The clipping objects
        // are those of the coverages (SymbolCoverage.ClippingObjects), at no resolution of a drawing: a filled shape by its
        // fill rule, a stroked shape as its stroke shapes, a run of dashes as the stroke shapes of its dashes, and a text
        // run as the outlines of its glyphs (ClippingObject.GetOutlines). The geometric conversions of the map make it
        // (Map.PathGeometry). It is a derived value of the palette cutter, the same for all channels, which the first read
        // makes. The geometric conversions unite each outline cluster: the outlines that meet, directly or through others,
        // after the long stroke shapes are cut at free positions (StrokeShapeCut), and the assembly of the union joins the
        // unions of the clusters without path operations (UnionAssembly). Where the geometric conversions give no union of
        // a group of outlines, the outlines of the group stay as they are, and only there the contours of the union may
        // cross. A map without geometric conversions has no union, and its read is a usage error.
        public ClippingObject Union
        {
            get
            {
                map.CheckDerivedValue(madeAt);

                ClippingObject made = Volatile.Read(ref union);
                if (made == null) {
                    made = MakeUnion();
                    made = Interlocked.CompareExchange(ref union, made, null) ?? made;
                }

                return made;
            }
        }

        public override string ToString()
        {
            return string.Format("{0}, {1} palette color coverages", prototype, symbolCoverages.Count);
        }

        // The union of a group of outlines, or where the geometric conversions give none, the union of its first half with
        // its second half added (AddOrKeep), down to single outlines, which stay as they are. A stroke shape is under the
        // nonzero rule, so the result then holds its points, and only an area under the even-odd rule that the conversions
        // cannot make explicit may fill its holes.
        // pathGeometry: the geometric conversions.
        // group: the outlines.
        private static IReadOnlyList<GraphicsPathPart> UniteOrKeep(IPathGeometry pathGeometry, IReadOnlyList<FilledPath> group)
        {
            IReadOnlyList<GraphicsPathPart> union = pathGeometry.Unite(group, UnionTolerance);
            if (union != null)
                return union;
            if (group.Count == 1)
                return group[0].Parts;

            int half = group.Count / 2;
            IReadOnlyList<GraphicsPathPart> first = UniteOrKeep(pathGeometry, group.Take(half).ToList());
            return AddOrKeep(pathGeometry, first, group.Skip(half).ToList(), null);
        }

        // A path with a group of outlines added: the union of the path and the union of the group (UniteOrKeep), or where
        // the geometric conversions give none, the path with the halves of the group added in turn, so that each outline
        // that no union with the rest takes is found. Such an outline is kept beside the rest less it, or the rest beside
        // it less the rest: the two do not overlap, so the result stays explicit there. Where the conversions give no
        // difference either way, the two are kept as they are, and the contours may overlap. Of the 13 outlines of an
        // outline cluster of the yellow 50% of TeanawayValley.ocd, the union of each half held, and no union or difference
        // of the halves held. One area with holes under the even-odd rule did not unite with the union of the other 12,
        // and that union less the area held.
        // pathGeometry: the geometric conversions.
        // path: the path, a union of outlines, or such outlines side by side.
        // group: the outlines to add.
        // groupUnion: the union of the group, as UniteOrKeep makes it, or null when it is not made yet.
        private static IReadOnlyList<GraphicsPathPart> AddOrKeep(IPathGeometry pathGeometry, IReadOnlyList<GraphicsPathPart> path, IReadOnlyList<FilledPath> group,
                                                              IReadOnlyList<GraphicsPathPart> groupUnion)
        {
            if (groupUnion == null)
                groupUnion = UniteOrKeep(pathGeometry, group);
            FilledPath rest = new FilledPath(path, AreaFillMode.Winding), added = new FilledPath(groupUnion, AreaFillMode.Winding);
            IReadOnlyList<GraphicsPathPart> both = pathGeometry.Unite(new FilledPath[] { rest, added }, UnionTolerance);
            if (both != null)
                return both;

            if (group.Count > 1) {
                int half = group.Count / 2;
                IReadOnlyList<GraphicsPathPart> withFirst = AddOrKeep(pathGeometry, path, group.Take(half).ToList(), null);
                return AddOrKeep(pathGeometry, withFirst, group.Skip(half).ToList(), null);
            }

            IReadOnlyList<GraphicsPathPart> restLessIt = pathGeometry.Subtract(rest, added, UnionTolerance);
            if (restLessIt != null)
                return restLessIt.Concat(groupUnion).ToList();
            IReadOnlyList<GraphicsPathPart> itLessRest = pathGeometry.Subtract(added, rest, UnionTolerance);
            if (itLessRest != null)
                return path.Concat(itLessRest).ToList();
            return path.Concat(groupUnion).ToList();
        }

        // Whether a clipping object is a stroked path shorter than the shortest that the union takes (ShortestStrokedPath),
        // measured along the path of the shape in the coordinates of the map at its first pose.
        // clippingObject: the clipping object.
        internal static bool IsShortStrokedPath(ClippingObject clippingObject)
        {
            StrokedShape stroked = clippingObject as StrokedShape;
            PathShape path = (stroked == null) ? null : stroked.Shape as PathShape;
            if (path == null)
                return false;
            SinglePlacement placement = clippingObject.Placement as SinglePlacement ?? ((RepeatedPlacement)clippingObject.Placement).Expand()[0];
            return ShapeOutlines.MeasureLength(path.Parts) * ShapeOutlines.GetLargestScale(placement.Matrix) < ShortestStrokedPath;
        }

        // Make the union of the clipping objects. The long stroke shapes are cut at free positions (StrokeShapeCut), the
        // outlines that meet are united together as outline clusters, and the assembly of the union joins the unions of
        // the clusters, which do not meet, into one path (UnionAssembly).
        private ClippingObject MakeUnion()
        {
            IPathGeometry pathGeometry = map.PathGeometry;
            if (pathGeometry == null)
                throw new MapUsageException("The union of a palette cutter needs the geometric conversions of its map (Map.PathGeometry)");

            // The outlines, and for each the stroked shape whose stroke shape it is and may be cut, or null.
            List<FilledPath> outlines = new List<FilledPath>();
            List<StrokeShapeCut.Candidate> candidates = new List<StrokeShapeCut.Candidate>();
            foreach (SymbolCoverage coverage in symbolCoverages) {
                foreach (ClippingObject clippingObject in coverage.ClippingObjects) {
                    if (IsShortStrokedPath(clippingObject))
                        continue;
                    List<FilledPath> objectOutlines = clippingObject.GetOutlines(pathGeometry, StrokeShapeTolerance).Where(outline => !outline.Bounds.IsEmpty).ToList();
                    StrokeShapeCut.Candidate candidate = (objectOutlines.Count == 1) ? StrokeShapeCut.GetCandidate(clippingObject, objectOutlines[0], pathGeometry) : null;
                    foreach (FilledPath outline in objectOutlines) {
                        outlines.Add(outline);
                        candidates.Add(candidate);
                    }
                }
            }

            // The pieces of the cut stroke shapes take the places of their outlines.
            List<OutlineIndex.CutEdge> cutEdges = new List<OutlineIndex.CutEdge>();
            if (candidates.Exists(candidate => candidate != null)) {
                OutlineIndex uncut = new OutlineIndex(outlines.Select(outline => outline.Parts).ToList(), CutClearance, MeetingCellSize);
                List<FilledPath> pieces = new List<FilledPath>(outlines.Count);
                for (int index = 0; index < outlines.Count; ++index) {
                    StrokeShapeCut.Pieces cut = (candidates[index] == null) ? null : StrokeShapeCut.Cut(candidates[index], uncut, index, CutClearance);
                    if (cut == null) {
                        pieces.Add(outlines[index]);
                        continue;
                    }
                    int first = pieces.Count;
                    pieces.AddRange(cut.Outlines);
                    foreach (StrokeShapeCut.Edge edge in cut.Edges)
                        cutEdges.Add(new OutlineIndex.CutEdge(first + edge.First, first + edge.Second, edge.A, edge.B));
                }
                outlines = pieces;
            }

            // The outline clusters, in the order of their first outlines, each united by the geometric conversions.
            OutlineIndex meetings = new OutlineIndex(outlines.Select(outline => outline.Parts).ToList(), MeetingDistance, MeetingCellSize);
            int[] roots = meetings.ConnectMeetings(cutEdges, CutClearance);
            Dictionary<int, int> clusterOfRoot = new Dictionary<int, int>();
            List<List<FilledPath>> clusters = new List<List<FilledPath>>();
            int[] clusterOf = new int[outlines.Count];
            for (int index = 0; index < outlines.Count; ++index) {
                int cluster;
                if (!clusterOfRoot.TryGetValue(roots[index], out cluster)) {
                    cluster = clusters.Count;
                    clusterOfRoot.Add(roots[index], cluster);
                    clusters.Add(new List<FilledPath>());
                }
                clusters[cluster].Add(outlines[index]);
                clusterOf[index] = cluster;
            }
            List<IReadOnlyList<GraphicsPathPart>> unions = clusters.Select(cluster => UniteOrKeep(pathGeometry, cluster)).ToList();

            // The assembly of the union, with the cut edges between the unions of two clusters.
            List<UnionAssembly.CutEdge> clusterEdges = new List<UnionAssembly.CutEdge>();
            foreach (OutlineIndex.CutEdge edge in cutEdges) {
                if (clusterOf[edge.First] != clusterOf[edge.Second])
                    clusterEdges.Add(new UnionAssembly.CutEdge(clusterOf[edge.First], clusterOf[edge.Second], edge.A, edge.B));
            }
            List<GraphicsPathPart> parts = UnionAssembly.Assemble(unions, clusterEdges,
                together => UniteOrKeep(pathGeometry, together.SelectMany(cluster => clusters[cluster]).ToList()));
            return new FilledShape(new PathShape(parts), AreaFillMode.Winding, Placement.Identity);
        }

        // Make the area clusters, as fix/overlapping-patterns groups the areas of a symbol (OverlappingAreas.GroupAreas):
        // the bounding boxes of the paths of the areas are connected where they overlap or touch. An area whose contours
        // meet is left out, as the path of a union fills an area as the even-odd rule fills it alone only when no two of
        // its contours meet (SymPathWithHoles.AddToUnionPathPartList), and the other areas are connected again without it.
        // Only the areas that meet another are looked at for that.
        private IReadOnlyList<AreaCluster> MakeAreaClusters()
        {
            if (prototype == CoveragePrototype.FullCoverage)
                return Array.Empty<AreaCluster>();

            int count = symbolCoverages.Count;
            SymPathWithHoles[] paths = new SymPathWithHoles[count];
            RectangleF[] boxes = new RectangleF[count];
            for (int i = 0; i < count; ++i) {
                paths[i] = ((AreaSymbol)symbolCoverages[i].Symbol).Path;
                boxes[i] = paths[i].BoundingBox;
            }

            int[] roots = Connect(boxes);
            int[] members = CountMembers(roots);
            List<int> connected = new List<int>(count);
            for (int i = 0; i < count; ++i) {
                if (members[roots[i]] < 2 || !paths[i].ContoursMeet())
                    connected.Add(i);
            }

            // The first area of the cluster of each area: the root of its set, which is the first of the set, or the area
            // itself when its contours meet.
            int[] firstOfCluster = new int[count];
            for (int i = 0; i < count; ++i)
                firstOfCluster[i] = i;
            if (connected.Count == count) {
                firstOfCluster = roots;
            }
            else {
                int[] connectedRoots = Connect(connected.Select(i => boxes[i]).ToArray());
                for (int k = 0; k < connected.Count; ++k)
                    firstOfCluster[connected[k]] = connected[connectedRoots[k]];
            }

            Dictionary<int, List<SymbolCoverage>> coveragesOfCluster = new Dictionary<int, List<SymbolCoverage>>();
            List<int> firsts = new List<int>();
            for (int i = 0; i < count; ++i) {
                List<SymbolCoverage> coverages;
                if (!coveragesOfCluster.TryGetValue(firstOfCluster[i], out coverages)) {
                    coverages = new List<SymbolCoverage>();
                    coveragesOfCluster.Add(firstOfCluster[i], coverages);
                    firsts.Add(firstOfCluster[i]);
                }
                coverages.Add(symbolCoverages[i]);
            }

            AreaCluster[] clusters = new AreaCluster[firsts.Count];
            for (int c = 0; c < clusters.Length; ++c) {
                List<SymbolCoverage> coverages = coveragesOfCluster[firsts[c]];
                RectangleF bounds = boxes[firsts[c]];
                foreach (SymbolCoverage coverage in coverages)
                    bounds = RectangleF.Union(bounds, ((AreaSymbol)coverage.Symbol).Path.BoundingBox);
                clusters[c] = new AreaCluster(map, madeAt, this, coverages.AsReadOnly(), bounds);
            }

            return Array.AsReadOnly(clusters);
        }

        // Connect the boxes that overlap or touch, by a sweep across them from left to right, joining each box to
        // those still open that it meets, and return the root of each box's set: boxes connected through others share
        // a root, the index of one of them.
        // boxes: the boxes.
        private static int[] Connect(RectangleF[] boxes)
        {
            int count = boxes.Length;
            int[] parent = new int[count];
            int[] order = new int[count];
            for (int i = 0; i < count; ++i) {
                parent[i] = i;
                order[i] = i;
            }
            Array.Sort(order, (a, b) => boxes[a].Left.CompareTo(boxes[b].Left));

            List<int> open = new List<int>();
            foreach (int index in order) {
                RectangleF box = boxes[index];
                open.RemoveAll(other => boxes[other].Right < box.Left);
                foreach (int other in open) {
                    if (boxes[other].Top <= box.Bottom && box.Top <= boxes[other].Bottom)
                        Join(parent, index, other);
                }
                open.Add(index);
            }

            int[] roots = new int[count];
            for (int i = 0; i < count; ++i)
                roots[i] = Find(parent, i);
            return roots;
        }

        // Count the members of each set: the count of the elements whose root is an element, at its index.
        // roots: the root of each element's set.
        private static int[] CountMembers(int[] roots)
        {
            int[] members = new int[roots.Length];
            foreach (int root in roots)
                members[root]++;
            return members;
        }

        // Find the root of an element's set, halving the path to it.
        // parent: each element's parent.
        // element: the element.
        private static int Find(int[] parent, int element)
        {
            while (parent[element] != element) {
                parent[element] = parent[parent[element]];
                element = parent[element];
            }
            return element;
        }

        // Join the sets of two elements.
        // parent: each element's parent.
        // a, b: the elements.
        private static void Join(int[] parent, int a, int b)
        {
            int rootA = Find(parent, a), rootB = Find(parent, b);
            if (rootA != rootB)
                parent[Math.Max(rootA, rootB)] = Math.Min(rootA, rootB);
        }
    }

    // An area cluster: the palette color coverages of one palette cutter of a hatching or a clipped area pattern whose
    // areas are connected by bounding boxes that overlap or touch, directly or through other areas of the cluster. The
    // pattern of an area cluster is written once, in the union of its areas: where the areas overlap, a pattern written
    // for each area lays the same lines and elements on each other, which a drawing that smooths the edges blends into a
    // darker pattern, and where they touch, the smoothed edges of a pattern brush leave a lighter seam. Each area is still
    // drawn from its own outline, and only the union cuts the pattern. The clusters and their unions are derived values of
    // the intermediate layer, the same for all channels.
    public sealed class AreaCluster
    {
        private readonly Map map;
        private readonly long madeAt;           // The change count of the map when the map made the cluster.
        private readonly PaletteCutter paletteCutter;
        private readonly IReadOnlyList<SymbolCoverage> symbolCoverages;
        private readonly RectangleF bounds;
        private ClippingObject union;            // The union of the areas, after the first read made it.

        // Make an area cluster.
        // map: the map that makes the cluster.
        // madeAt: the change count of the map.
        // paletteCutter: the palette cutter of the cluster.
        // symbolCoverages: the palette color coverages of the cluster, in the order of the palette separation.
        // bounds: the union of the bounding boxes of the paths of the areas.
        internal AreaCluster(Map map, long madeAt, PaletteCutter paletteCutter, IReadOnlyList<SymbolCoverage> symbolCoverages, RectangleF bounds)
        {
            this.map = map;
            this.madeAt = madeAt;
            this.paletteCutter = paletteCutter;
            this.symbolCoverages = symbolCoverages;
            this.bounds = bounds;
        }

        // The palette cutter whose palette color coverages the cluster holds: its configuration, the coverage prototype
        // and the normal form of the transformation M, is that of each palette color coverage of the cluster.
        public PaletteCutter PaletteCutter
        {
            get { return paletteCutter; }
        }

        // The palette color coverages of the cluster, in the order of the palette separation.
        public IReadOnlyList<SymbolCoverage> SymbolCoverages
        {
            get
            {
                map.CheckDerivedValue(madeAt);
                return symbolCoverages;
            }
        }

        // The union of the bounding boxes of the paths of the areas, in the coordinates of the map. The pattern of the
        // cluster is the expansion of the coverage prototype of its first palette color coverage over it
        // (SymbolCoverage.ExpandPrototype(RectangleF)).
        public RectangleF Bounds
        {
            get
            {
                map.CheckDerivedValue(madeAt);
                return bounds;
            }
        }

        // The union of the areas: a clipping object, a filled path with the nonzero rule (AreaFillMode.Winding) that holds
        // all the contours of all the areas of the cluster. A contour winds positively when an even number of the other
        // contours of its area enclose it, and the other way when an odd number do (SymPathWithHoles.AddToUnionPathPartList),
        // so the nonzero rule fills of each area what the even-odd rule fills of it alone, and no area cancels another.
        // Each channel clips to it and fills it as any filled path. The union of a cluster of one area is the clipping
        // object of its palette color coverage, the area. It is a derived value of the cluster, which the first read makes.
        public ClippingObject Union
        {
            get
            {
                map.CheckDerivedValue(madeAt);

                ClippingObject made = Volatile.Read(ref union);
                if (made == null) {
                    made = MakeUnion();
                    made = Interlocked.CompareExchange(ref union, made, null) ?? made;
                }

                return made;
            }
        }

        public override string ToString()
        {
            return string.Format("area cluster of {0} palette color coverages", symbolCoverages.Count);
        }

        // Make the union of the areas.
        private ClippingObject MakeUnion()
        {
            if (symbolCoverages.Count == 1)
                return symbolCoverages[0].ClippingObjects[0];

            List<GraphicsPathPart> parts = new List<GraphicsPathPart>();
            foreach (SymbolCoverage coverage in symbolCoverages)
                ((AreaSymbol)coverage.Symbol).Path.AddToUnionPathPartList(parts);
            return new FilledShape(new PathShape(parts), AreaFillMode.Winding, Placement.Identity);
        }
    }
}
