using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using NUnit.Framework;
using PurplePen.Graphics2D;
using PurplePen.MapModel;

namespace Map_Skia.Tests
{
    // The four-color route of the TIFF export (ticket 031): the context layer of the colorant composition, which gives the
    // topmost palette color of each subsample, and the composite depth reduction function, which reduces each result
    // pixel once with the methods of the ink of its topmost palette color. Two palette colors have the same CMYK value
    // and inks with different threshold methods. The lower one covers the left 20 mm of the map and the upper one 20 mm
    // to its right, so that they overlap in 10 mm, and the right 10 mm have no palette color.
    [TestFixture]
    public class FourColorRouteTests
    {
        // A subsample is 1/8 mm across and down, and a result pixel is 2 × 4 subsamples: 1/4 mm across and 1/2 mm down.
        // The edges of the areas are on the edges of the result pixels.
        const float SubsampleSize = 0.125F;
        const int SubsamplesAcross = 2, SubsamplesDown = 4;
        static readonly RectangleF Area = new RectangleF(0, 0, 40, 10);

        // The threshold methods of the two inks.
        static readonly ThresholdMethod Lines = ThresholdMethod.ClusteredDotScreen(3, 3);
        static readonly ThresholdMethod Areas = ThresholdMethod.ClusteredDotScreen(6, 2);

        [Test]
        public void ContextLayerGivesTheTopmostPaletteColorOfEachSubsample()
        {
            SymColor lower, upper;
            using (Map map = CreateMap(out lower, out upper)) {
                Capture capture = Draw(map);
                Assert.AreSame(lower, capture.TopmostAt(5, 5), "the lower palette color alone");
                Assert.AreSame(upper, capture.TopmostAt(15, 5), "the overlap");
                Assert.AreSame(upper, capture.TopmostAt(25, 5), "the upper palette color alone");
                Assert.IsNull(capture.TopmostAt(35, 5), "no palette color");
                foreach (float x in new[] { 5F, 15F, 25F }) {
                    Assert.AreEqual(153, capture.ShareAt(Colorant.Cyan, x, 5), 1, "the cyan at " + x);
                    Assert.AreEqual(153, capture.ShareAt(Colorant.Yellow, x, 5), 1, "the yellow at " + x);
                    Assert.AreEqual(0, capture.ShareAt(Colorant.Magenta, x, 5), "the magenta at " + x);
                }
            }
        }

        // Each result pixel is the result pixel of a reduction of the same map with one method: the method that the pixel
        // gets from the ink of its topmost palette color.
        [Test]
        public void EachResultPixelHasTheMethodOfTheInkOfItsTopmostPaletteColor()
        {
            SymColor lower, upper;
            using (Map map = CreateMap(out lower, out upper)) {
                Capture capture = Draw(map);
                List<byte[][]> mixed = Reduce(capture, color => (color == lower) ? Areas : Lines);
                List<byte[][]> areas = Reduce(capture, color => Areas);
                List<byte[][]> lines = Reduce(capture, color => Lines);

                int width = capture.Width / SubsamplesAcross;
                bool linesDifferFromAreas = false;
                for (int row = 0; row < mixed.Count; ++row) {
                    for (int x = 0; x < width; ++x) {
                        float middle = (x + 0.5F) * SubsampleSize * SubsamplesAcross;
                        List<byte[][]> expected = (middle < 10) ? areas : lines;
                        for (int plane = 0; plane < 4; ++plane) {
                            Assert.AreEqual(Bit(expected[row][plane], x), Bit(mixed[row][plane], x), "plane {0}, row {1}, pixel {2}", plane, row, x);
                            linesDifferFromAreas |= middle >= 10 && middle < 30 && Bit(lines[row][plane], x) != Bit(areas[row][plane], x);
                        }
                    }
                }
                Assert.IsTrue(linesDifferFromAreas, "the two methods reduce the same shares to different bits");
            }
        }

        // Reduce the result rows of a capture with the composite depth reduction function, the ink of each palette color
        // with a method, and the default methods of the export.
        // capture: the capture.
        // methodOf: the method of the ink of a palette color.
        static List<byte[][]> Reduce(Capture capture, Func<SymColor, DepthReductionMethod> methodOf)
        {
            CompositeDepthReduction reduction = MakeReduction(new Point(0, 0), capture.Width / SubsamplesAcross, new SubsampleGrid(SubsamplesAcross, SubsamplesDown), methodOf);
            List<byte[][]> rows = reduction.ReduceRows(new[] { new DepthReductionInput(new Point(0, 0), capture.Separations) }, capture.Height / SubsamplesDown).ToList();
            Assert.AreEqual(capture.Height / SubsamplesDown, reduction.NextRow);
            return rows;
        }

        // Make a composite depth reduction function in which the ink of each palette color has a method, and a pixel without a
        // palette color has the default methods of the export.
        static CompositeDepthReduction MakeReduction(Point firstPixel, int width, SubsampleGrid grid, Func<SymColor, DepthReductionMethod> methodOf)
        {
            return new CompositeDepthReduction(firstPixel, width, grid,
                color => DepthReductionMethod.SelectMethods(color.GetInk(ColoringTechnique.LaserPrinting).WithDepthReductionMethod(methodOf(color)),
                                                            Colorant.ProcessColorants, DepthReductionMethod.OfProcessColorant),
                DepthReductionMethod.SelectMethods(null, Colorant.ProcessColorants, DepthReductionMethod.OfProcessColorant));
        }

        // A band whose input comes in pieces side by side, and a part of the page that starts within a piece, have the bits of
        // the page.
        [Test]
        public void PiecesAndPartsOfAPageHaveTheBitsOfThePage()
        {
            SymColor lower, upper;
            using (Map map = CreateMap(out lower, out upper)) {
                Capture capture = Draw(map);
                Func<SymColor, DepthReductionMethod> methodOf = color => (color == lower) ? Areas : Lines;
                List<byte[][]> page = Reduce(capture, methodOf);
                int width = capture.Width / SubsamplesAcross;

                // The pieces have the subsamples from 0, 90 and 200 on. The part is the pixels from (7, 3) on.
                DepthReductionInput[] pieces = { capture.Cut(0, 90), capture.Cut(90, 110), capture.Cut(200, capture.Width - 200) };
                CompositeDepthReduction reduction = MakeReduction(new Point(7, 3), width - 20, new SubsampleGrid(SubsamplesAcross, SubsamplesDown), methodOf);
                List<byte[][]> part = reduction.ReduceRows(pieces, 5).Concat(reduction.ReduceRows(pieces, page.Count - 8)).ToList();
                Assert.AreEqual(page.Count, reduction.NextRow);
                for (int row = 0; row < part.Count; ++row)
                    for (int plane = 0; plane < 4; ++plane)
                        for (int x = 0; x < width - 20; ++x)
                            Assert.AreEqual(Bit(page[row + 3][plane], x + 7), Bit(part[row][plane], x), "plane {0}, row {1}, pixel {2}", plane, row, x);

                Assert.Throws<ArgumentException>(() => MakeReduction(new Point(0, 0), width, new SubsampleGrid(SubsamplesAcross, SubsamplesDown), methodOf)
                                                           .ReduceRows(new[] { pieces[0], pieces[2] }, 1), "a gap between the pieces");
            }
        }

        // A subsample that covers several result pixels gives each of them its shares and its topmost palette color, and
        // each has the threshold of its own place, also to the left of the page and above it. The result pixels are those of
        // the subsamples from column 60 on, on both sides of the left edge of the upper palette color at column 80.
        [Test]
        public void SubsampleOfACoarseInputGivesItsSharesToEachOfItsResultPixels()
        {
            SymColor lower, upper;
            using (Map map = CreateMap(out lower, out upper)) {
                Capture capture = Draw(map);
                const int across = 3, down = 2;
                Rectangle pixels = new Rectangle(-31, -7, 200, 40);
                DepthReductionInput input = new DepthReductionInput(new Point(-71, -4), capture.Separations);
                byte[][][] bits = MakeReduction(pixels.Location, pixels.Width, new SubsampleGrid(1, 1, across, down), color => (color == lower) ? Areas : Lines)
                    .ReduceRows(new[] { input }, pixels.Height);
                for (int row = 0; row < pixels.Height; ++row) {
                    for (int x = 0; x < pixels.Width; ++x) {
                        int column = (int)Math.Floor((pixels.X + x) / (double)across) + 71, subsampleRow = (int)Math.Floor((pixels.Y + row) / (double)down) + 4;
                        int index = subsampleRow * capture.Width + column;
                        ushort number = capture.Separations.Context[index];
                        ThresholdMethod method = (number == 0) ? null : (capture.Separations.PaletteColors[number - 1] == lower) ? Areas : Lines;
                        for (int plane = 0; plane < 4; ++plane) {
                            int share = capture.Separations.GetPlane(Colorant.ProcessColorants[plane])[index];
                            Assert.AreEqual(method != null && share >= method.ThresholdAt(pixels.X + x, pixels.Y + row), Bit(bits[row][plane], x), "plane {0}, row {1}, pixel {2}", plane, row, x);
                        }
                    }
                }
            }
        }

        // The bit of a pixel in a row.
        static bool Bit(byte[] row, int x)
        {
            return (row[x >> 3] & (0x80 >> (x & 7))) != 0;
        }

        // Draw the map in the rendering mode Colorants with laser printing, without antialiasing, one pixel to a
        // subsample, and capture its colorant separations.
        static Capture Draw(Map map)
        {
            Capture capture = new Capture();
            RenderOptions options = new RenderOptions() {
                minResolution = SubsampleSize,
                usePatternBitmaps = false,
                renderTemplates = RenderTemplateOption.MapAndTemplates,
                renderingMode = RenderingMode.Colorants,
                coloringTechnique = ColoringTechnique.LaserPrinting,
                colorantSeparationReceiver = capture,
            };
            int width = (int)Math.Round(Area.Width / SubsampleSize), height = (int)Math.Round(Area.Height / SubsampleSize);
            using (Skia_BitmapGraphicsTarget target = new Skia_BitmapGraphicsTarget(width, height, false, CmykColor.FromCmyk(0, 0, 0, 0), Area, true)) {
                target.PushAntiAliasing(false);
                using (map.Read())
                    map.Draw(target, Area, options, null);
                target.PopAntiAliasing();
                target.FinishBitmap().Dispose();
            }
            Assert.IsNotNull(capture.Separations, "the drawing gives its colorant separations");
            Assert.AreEqual(width, capture.Width);
            Assert.AreEqual(height, capture.Height);
            return capture;
        }

        // A map of two palette colors of the same CMYK value, each with an area.
        static Map CreateMap(out SymColor lower, out SymColor upper)
        {
            Map map = new Map(new Skia_TextMetrics(), null);
            using (map.Write()) {
                lower = map.AddColor(new SymColor("Green of areas", 1, 0.6F, 0, 0.6F, 0, false));
                upper = map.AddColor(new SymColor("Green of lines", 2, 0.6F, 0, 0.6F, 0, false));
                AddRectangle(map, lower, 0, 20);
                AddRectangle(map, upper, 10, 30);
            }
            return map;
        }

        // Add an area symbol definition of a fill and an area of it across the map between two places to a map.
        static void AddRectangle(Map map, SymColor color, float left, float right)
        {
            AreaSymDef symdef = new AreaSymDef(color.Name, (map.AllSymdefs.Count + 1).ToString(), color, null);
            map.AddSymdef(symdef);
            SymPath path = new SymPath(new PointF[] {
                new PointF(left, Area.Top - 1), new PointF(right, Area.Top - 1), new PointF(right, Area.Bottom + 1),
                new PointF(left, Area.Bottom + 1), new PointF(left, Area.Top - 1) });
            map.AddSymbol(new AreaSymbol(symdef, new SymPathWithHoles(path, null), 0, new PointF()));
        }

        // A receiver that keeps a copy of the colorant separations of a drawing and its context layer.
        sealed class Capture : IColorantSeparationReceiver
        {
            public ColorantSeparations Separations;
            public int Width, Height;

            public void Receive(ColorantSeparations separations)
            {
                Width = separations.Width;
                Height = separations.Height;
                int pixels = Width * Height;
                Dictionary<Colorant, byte[]> planes = new Dictionary<Colorant, byte[]>();
                foreach (Colorant colorant in Colorant.ProcessColorants) {
                    byte[] plane = separations.GetPlane(colorant);
                    if (plane != null)
                        planes.Add(colorant, plane.Take(pixels).ToArray());
                }
                Separations = new ColorantSeparations(Width, Height, planes, separations.Context.Take(pixels).ToArray(), separations.PaletteColors.ToList());
            }

            // A piece of the capture: the subsamples between two columns.
            // left, width: the first column and the number of columns.
            public DepthReductionInput Cut(int left, int width)
            {
                Dictionary<Colorant, byte[]> planes = Colorant.ProcessColorants.ToDictionary(colorant => colorant, colorant => CutPlane(Separations.GetPlane(colorant), left, width));
                return new DepthReductionInput(new Point(left, 0), new ColorantSeparations(width, Height, planes, CutPlane(Separations.Context, left, width), Separations.PaletteColors));
            }

            private T[] CutPlane<T>(T[] plane, int left, int width)
            {
                return Enumerable.Range(0, Height).SelectMany(row => plane.Skip(row * Width + left).Take(width)).ToArray();
            }

            // The topmost palette color of the subsample at a point of the map, or null.
            public SymColor TopmostAt(float x, float y)
            {
                ushort number = Separations.Context[IndexAt(x, y)];
                return (number == 0) ? null : Separations.PaletteColors[number - 1];
            }

            // The share of a colorant in the subsample at a point of the map.
            public int ShareAt(Colorant colorant, float x, float y)
            {
                return Separations.GetPlane(colorant)[IndexAt(x, y)];
            }

            private int IndexAt(float x, float y)
            {
                int column = (int)Math.Floor((x - Area.Left) / SubsampleSize);
                int row = (int)Math.Floor((Area.Bottom - y) / SubsampleSize);
                return row * Width + column;
            }
        }
    }
}
