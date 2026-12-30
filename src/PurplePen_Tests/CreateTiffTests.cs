#if TEST

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;
using TestingUtils;

namespace PurplePen.Tests
{
    // The TIFF of the image export: the colorant separations of the process colorants, 1 bit to a sample at 1200 × 600
    // samples to an inch, which the print queue of orienteering-tools takes and its printer host prints as it is.
    [TestClass]
    public class CreateTiffTests: TestFixtureBase
    {
        Controller controller;
        TestUI ui;

        [TestInitialize]
        public void Setup()
        {
            ui = TestUI.Create();
            controller = ui.controller;
        }

        // A TIFF as a reader of the print queue reads it: the values of the fields of its image file directory, and the
        // rows of each plane.
        internal sealed class ReadTiff
        {
            public readonly Dictionary<int, uint[]> Fields = new Dictionary<int, uint[]>();
            public readonly List<byte[][]> Planes = new List<byte[][]>();
            public int Width, Height;

            public static ReadTiff Read(string fileName)
            {
                byte[] data = File.ReadAllBytes(fileName);
                Assert.AreEqual((byte)'I', data[0]);
                Assert.AreEqual((byte)'I', data[1]);
                Assert.AreEqual(42, BitConverter.ToUInt16(data, 2));
                Assert.AreEqual(0u, BitConverter.ToUInt32(data, (int)BitConverter.ToUInt32(data, 4) + 2 + 12 * BitConverter.ToUInt16(data, (int)BitConverter.ToUInt32(data, 4))), "one image");

                ReadTiff tiff = new ReadTiff();
                int directory = (int)BitConverter.ToUInt32(data, 4);
                int entries = BitConverter.ToUInt16(data, directory);
                for (int i = 0; i < entries; ++i) {
                    int entry = directory + 2 + 12 * i;
                    int tag = BitConverter.ToUInt16(data, entry);
                    int type = BitConverter.ToUInt16(data, entry + 2);
                    int count = (int)BitConverter.ToUInt32(data, entry + 4);
                    int size = (type == 3) ? 2 : (type == 5) ? 8 : (type == 2) ? 1 : 4;
                    int at = (count * size <= 4) ? entry + 8 : (int)BitConverter.ToUInt32(data, entry + 8);
                    uint[] values = new uint[(type == 5) ? 2 * count : count];
                    for (int k = 0; k < values.Length; ++k) {
                        if (type == 3)
                            values[k] = BitConverter.ToUInt16(data, at + 2 * k);
                        else if (type == 2)
                            values[k] = data[at + k];
                        else
                            values[k] = BitConverter.ToUInt32(data, at + 4 * k);
                    }
                    tiff.Fields[tag] = values;
                }

                tiff.Width = (int)tiff.Fields[256][0];
                tiff.Height = (int)tiff.Fields[257][0];
                int rowsPerStrip = (int)tiff.Fields[278][0];
                int stripsPerPlane = (tiff.Height + rowsPerStrip - 1) / rowsPerStrip;
                int bytesPerRow = (tiff.Width + 7) / 8;
                uint[] offsets = tiff.Fields[273], counts = tiff.Fields[279];
                Assert.AreEqual(4 * stripsPerPlane, offsets.Length);
                for (int plane = 0; plane < 4; ++plane) {
                    List<byte[]> rows = new List<byte[]>();
                    for (int strip = 0; strip < stripsPerPlane; ++strip) {
                        int index = plane * stripsPerPlane + strip;
                        MemoryStream rowData = new MemoryStream();
                        using (ZLibStream zlib = new ZLibStream(new MemoryStream(data, (int)offsets[index], (int)counts[index]), CompressionMode.Decompress))
                            zlib.CopyTo(rowData);
                        int rowsOfStrip = Math.Min(rowsPerStrip, tiff.Height - strip * rowsPerStrip);
                        Assert.AreEqual(rowsOfStrip * bytesPerRow, rowData.Length, "the rows of strip " + index);
                        byte[] bytes = rowData.ToArray();
                        for (int row = 0; row < rowsOfStrip; ++row)
                            rows.Add(bytes.Skip(row * bytesPerRow).Take(bytesPerRow).ToArray());
                    }
                    tiff.Planes.Add(rows.ToArray());
                }
                return tiff;
            }

            public bool IsInked(int plane, int x, int y)
            {
                return (Planes[plane][y][x >> 3] & (0x80 >> (x & 7))) != 0;
            }

            public int InkedSamples(int plane)
            {
                return Planes[plane].Sum(row => row.Sum(b => System.Numerics.BitOperations.PopCount(b)));
            }

            // The fields that the reader of the print queue checks (ticket OT-0017).
            public void CheckFieldsOfThePrintQueue()
            {
                CollectionAssert.AreEqual(new uint[] { 1, 1, 1, 1 }, Fields[258], "BitsPerSample");
                Assert.AreEqual(8u, Fields[259][0], "Compression: Deflate");
                Assert.AreEqual(5u, Fields[262][0], "PhotometricInterpretation: separated");
                Assert.AreEqual(4u, Fields[277][0], "SamplesPerPixel");
                CollectionAssert.AreEqual(new uint[] { 1200, 1 }, Fields[282], "XResolution");
                CollectionAssert.AreEqual(new uint[] { 600, 1 }, Fields[283], "YResolution");
                Assert.AreEqual(2u, Fields[284][0], "PlanarConfiguration: planes");
                Assert.AreEqual(2u, Fields[296][0], "ResolutionUnit: inch");
                Assert.AreEqual(1u, Fields[332][0], "InkSet: CMYK");
                Assert.AreEqual(4u, Fields[334][0], "NumberOfInks");
                Assert.IsTrue(Width <= ExportBitmap.MaxQueueTiffWidth && Height <= ExportBitmap.MaxQueueTiffHeight, "the size that the queue takes");
            }
        }

        [TestMethod]
        public void ThresholdScreensOfTheProcessColorants()
        {
            var expected = new (Colorant colorant, int width, int height, int levels)[] {
                (Colorant.Cyan, 40, 20, 80), (Colorant.Magenta, 40, 20, 80), (Colorant.Yellow, 12, 6, 72), (Colorant.Black, 16, 8, 64),
            };
            foreach (var (colorant, width, height, levels) in expected) {
                ThresholdMethod method = (ThresholdMethod)DepthReductionMethod.OfProcessColorant(colorant);
                Assert.AreEqual(width, method.TileWidth, colorant.Name);
                Assert.AreEqual(height, method.TileHeight, colorant.Name);

                // Each cell of the tile has one sample of each level, so the tile inks a share of s in s / 255 of its
                // samples, to half a level of a cell.
                int samples = width * height;
                int cells = samples / levels;
                List<byte> thresholds = new List<byte>();
                for (int y = 0; y < height; ++y)
                    for (int x = 0; x < width; ++x)
                        thresholds.Add(method.ThresholdAt(x, y));
                Assert.AreEqual(levels, thresholds.Distinct().Count(), colorant.Name);
                Assert.IsTrue(thresholds.GroupBy(threshold => threshold).All(group => group.Count() == cells), colorant.Name);
                for (int share = 0; share <= 255; ++share) {
                    int inked = thresholds.Count(threshold => threshold <= share);
                    Assert.AreEqual(share / 255.0 * samples, inked, 0.5 * cells + 1e-9, colorant.Name + " at " + share);
                }
            }
        }

        [TestMethod]
        public void ClusteredDotScreenGrowsADotAtTheMiddleOfEachCell()
        {
            // At the lowest level of K, the screen of 45 degrees inks one sample of each of the two cells of its tile, and
            // at a quarter of the cell, the inked samples of each cell touch one another.
            ThresholdMethod method = (ThresholdMethod)DepthReductionMethod.OfProcessColorant(Colorant.Black);
            byte lowest = Enumerable.Range(0, 16 * 8).Select(i => method.ThresholdAt(i % 16, i / 16)).Min();
            List<Point> first = InkedSamples(method, lowest);
            Assert.AreEqual(2, first.Count);

            List<Point> quarter = InkedSamples(method, 64);
            Assert.AreEqual(32, quarter.Count);
            foreach (Point seed in first) {
                HashSet<Point> dot = new HashSet<Point> { seed };
                Queue<Point> next = new Queue<Point>(dot);
                while (next.Count > 0) {
                    Point point = next.Dequeue();
                    foreach (Point neighbour in new[] { new Point(1, 0), new Point(-1, 0), new Point(0, 1), new Point(0, -1) }) {
                        Point candidate = new Point((point.X + neighbour.X + 16) % 16, (point.Y + neighbour.Y + 8) % 8);
                        if (quarter.Contains(candidate) && dot.Add(candidate))
                            next.Enqueue(candidate);
                    }
                }
                Assert.AreEqual(16, dot.Count, "the dot of " + seed);
            }
        }

        private static List<Point> InkedSamples(ThresholdMethod method, int share)
        {
            List<Point> inked = new List<Point>();
            byte[] shares = Enumerable.Repeat((byte)share, method.TileWidth).ToArray();
            byte[] bits = new byte[(method.TileWidth + 7) / 8];
            for (int y = 0; y < method.TileHeight; ++y) {
                method.ReduceRow(y, shares, method.TileWidth, bits);
                for (int x = 0; x < method.TileWidth; ++x) {
                    if ((bits[x >> 3] & (0x80 >> (x & 7))) != 0)
                        inked.Add(new Point(x, y));
                }
            }
            return inked;
        }

        [TestMethod]
        public void ThresholdMethodPacksTheBitsOfARow()
        {
            ThresholdMethod method = new ThresholdMethod("three thresholds", 3, 1, new byte[] { 1, 128, 255 });
            byte[] shares = { 0, 128, 255, 1, 127, 254, 255, 255, 255, 1 };
            byte[] bits = { 0xFF, 0xFF };
            method.ReduceRow(5, shares, shares.Length, bits);
            // Inked: 1 (128 >= 128), 2 (255 >= 255), 3 (1 >= 1), 6, 7, 8 and 9 (1 >= 1).
            CollectionAssert.AreEqual(new byte[] { 0b0111_0011, 0b1100_0000 }, bits);
        }

        // The color definition dialog reads an array of thresholds from a gray image (ticket 031): each pixel is the
        // threshold of its sample, 1 + g × 254 / 255 for its gray value g, so a black pixel inks its sample at the lowest
        // share and a white pixel only at the full share. An image larger than the largest array is refused.
        [TestMethod]
        public void ThresholdArrayImageReadsTheGrayOfEachPixel()
        {
            string fileName = Path.Combine(Path.GetTempPath(), "thresholds-" + Guid.NewGuid().ToString("N") + ".png");
            try {
                byte[] grays = { 0, 1, 127, 128, 254, 255 };
                WriteGrayImage(fileName, 3, 2, (x, y) => grays[y * 3 + x]);
                ThresholdMethod method = ThresholdArrayImage.Read(fileName, "Grays");
                Assert.AreEqual("Grays", method.Name);
                Assert.AreEqual(3, method.TileWidth);
                Assert.AreEqual(2, method.TileHeight);
                CollectionAssert.AreEqual(new byte[] { 1, 2, 128, 128, 254, 255 }, method.GetThresholds());

                WriteGrayImage(fileName, ThresholdArrayImage.MaxSize + 1, 1, (x, y) => 0);
                Assert.Throws<ApplicationException>(() => ThresholdArrayImage.Read(fileName, "Too wide"));
            }
            finally {
                File.Delete(fileName);
            }
        }

        // The TIFF export reduces the depth with the methods of its presentation. With an array of thresholds of 1 for the areas,
        // each sample of an area with a share inks, so no plane has fewer inked samples than with the default screens, and one
        // has more.
        [TestMethod]
        public async Task TiffHasTheDepthReductionMethodsOfItsPresentation()
        {
            await LoadEvent();
            BitmapCreationSettings settings = TiffSettings("tiff_methods", 1);
            string fileName = Path.Combine(settings.outputDirectory, "Course 1.tif");
            try {
                ui.MakeBitmapCreation(settings).CreateBitmaps();
                ReadTiff withDefaults = ReadTiff.Read(fileName);

                ThresholdMethod everyShare = new ThresholdMethod("Every share", 1, 1, new byte[] { 1 });
                settings.Presentation = MapPresentation.ScreenedLaserPrinting with {
                    DepthReductionMethods = new DepthReductionMethods(new Dictionary<InkUse, DepthReductionMethod> { { InkUse.Areas, everyShare } }, null)
                };
                File.Delete(fileName);
                ui.MakeBitmapCreation(settings).CreateBitmaps();
                ReadTiff withMethods = ReadTiff.Read(fileName);

                for (int plane = 0; plane < 4; ++plane)
                    Assert.IsTrue(withMethods.InkedSamples(plane) >= withDefaults.InkedSamples(plane), "plane " + plane);
                Assert.IsTrue(Enumerable.Range(0, 4).Any(plane => withMethods.InkedSamples(plane) > withDefaults.InkedSamples(plane)), "a plane with more inked samples");
            }
            finally {
                Directory.Delete(settings.outputDirectory, true);
            }
        }

        // The bits of a TIFF without depth reduction methods, of the map and the course. In the baseline, cyan, magenta and
        // yellow each take 192 of red, green and blue, and black 63 of each.
        [TestMethod]
        public async Task TiffWithoutMethods()
        {
            await LoadEvent();
            controller.MapDisplay.SetCourse(controller.GetCourseLayout());
            RectangleF printArea = controller.GetCurrentPrintAreaRectangle(Designator(1));
            RectangleF page = Geometry.RectangleFromCenterSize(new PointF(printArea.X + printArea.Width * 2 / 3, printArea.Y + printArea.Height * 2 / 3), new SizeF(25, 20));
            string fileName = Path.Combine(Path.GetTempPath(), "tiff-without-methods-" + Environment.ProcessId + ".tif");
            try {
                CreateExporter().CreateSeparatedTiff(fileName, page, DeviceProfile.BrotherMfcL9550Cdw, null);
                ReadTiff tiff = ReadTiff.Read(fileName);
                SKBitmap bits = new SKBitmap(new SKImageInfo(tiff.Width, tiff.Height, SKColorType.Rgba8888, SKAlphaType.Opaque));
                bits.Pixels = Enumerable.Range(0, tiff.Width * tiff.Height).Select(i => {
                    int light = tiff.IsInked(3, i % tiff.Width, i / tiff.Width) ? 0 : 63;
                    byte[] rgb = Enumerable.Range(0, 3).Select(plane => (byte)(light + (tiff.IsInked(plane, i % tiff.Width, i / tiff.Width) ? 0 : 192))).ToArray();
                    return new SKColor(rgb[0], rgb[1], rgb[2]);
                }).ToArray();
                BitmapTestUtil.CompareBitmapBaseline(bits, TestUtil.GetTestFile("bitmapcreate\\tiff_without_methods.png"));
            }
            finally {
                File.Delete(fileName);
            }
        }

        // The TIFF of a presentation in IOF colors has the CMYK value of the shade, the same on two maps that give the palette color
        // other CMYK values. An own color and a palette color that is not identified have their own CMYK values.
        [TestMethod]
        public async Task TiffHasTheShadesOfTheIofColors()
        {
            await LoadEvent();
            string folder = Path.Combine(Path.GetTempPath(), "tiff-tests-" + Environment.ProcessId, "tiff_iof_colors"), tiffFile = Path.Combine(folder, "map.tif");
            IofColor lightBrown = IofColor.FromName("Brown 50%");
            RectangleF[] stripes = { new RectangleF(500, 500, 25.4F, 25.4F), new RectangleF(525.4F, 500, 25.4F, 25.4F), new RectangleF(550.8F, 500, 25.4F, 25.4F) };
            Directory.CreateDirectory(folder);
            try {
                foreach (CmykColor value in new[] { CmykColor.FromCmyk(0, 0.28F, 0.5F, 0.09F), CmykColor.FromCmyk(0.6F, 0.2F, 0, 0.3F) }) {
                    string mapFile = Path.Combine(folder, FormattableString.Invariant($"map{100 * value.Cyan}.ocd"));
                    WriteMapWithStripes(mapFile, value, stripes);
                    controller.ChangeMapFile(MapType.OCAD, mapFile, 10000, 0);
                    controller.MapDisplay.MapColorIdentification = new MapColorIdentification(new Dictionary<PaletteColorKey, MapColorAnswer> {
                        { new PaletteColorKey("Stripe 0", 1), new MapColorAnswer(lightBrown) }, { new PaletteColorKey("Stripe 1", 2), MapColorAnswer.OwnColor } });

                    foreach (ShadeTable shadeTable in ShadeTable.All) {
                        MapPresentation presentation = MapPresentation.ScreenedLaserPrinting with { MapColors = PresentationMapColors.IofColors, ShadeTableId = shadeTable.Id };
                        new ExportBitmap(controller.MapDisplay.CloneForOutput(presentation, DrawingTarget.Separations)).CreateSeparatedTiff(tiffFile, RectangleF.Union(stripes[0], stripes[2]), DeviceProfile.BrotherMfcL9550Cdw, null);
                        ReadTiff tiff = ReadTiff.Read(tiffFile);
                        for (int stripe = 0; stripe < stripes.Length; ++stripe) {
                            CmykColor expected = (stripe == 0) ? shadeTable.GetShade(lightBrown).Cmyk : value;
                            float[] shares = { expected.Cyan, expected.Magenta, expected.Yellow, expected.Black };
                            for (int plane = 0; plane < 4; ++plane) {
                                int inked = Enumerable.Range(0, 600).Sum(y => Enumerable.Range(1200 * stripe, 1200).Count(x => tiff.IsInked(plane, x, y)));
                                Assert.AreEqual(shares[plane], inked / (1200.0 * 600), 0.01, $"{shadeTable}, stripe {stripe}, plane {plane}");
                            }
                        }
                    }
                }
            }
            finally {
                Directory.Delete(folder, true);
            }
        }

        // Write an OCAD map with stripes, each in a palette color of its own.
        // fileName: the path of the file.
        // value: the CMYK value of the palette colors.
        // stripes: the areas of the stripes.
        private static void WriteMapWithStripes(string fileName, CmykColor value, RectangleF[] stripes)
        {
            using (Map map = new Map(new Skia_TextMetrics(), null)) {
                using (map.Write()) {
                    for (int index = 0; index < stripes.Length; ++index) {
                        SymColor color = map.AddColor("Stripe " + index, (short)(index + 1), value.Cyan, value.Magenta, value.Yellow, value.Black, false);
                        AreaSymDef symdef = new AreaSymDef(color.Name, (index + 1) + ".0", color, null);
                        map.AddSymdef(symdef);
                        RectangleF area = stripes[index];
                        map.AddSymbol(new AreaSymbol(symdef, new SymPathWithHoles(new SymPath(new[] {
                            new PointF(area.Left, area.Top), new PointF(area.Right, area.Top), new PointF(area.Right, area.Bottom), new PointF(area.Left, area.Bottom), new PointF(area.Left, area.Top) }), null), 0, new PointF()));
                    }
                }
                InputOutput.WriteFile(fileName, map, new MapFileFormat(MapFileFormatKind.OCAD, 12));
            }
        }

        // The subsamples of a result pixel of the TIFF, across and down: squares of 1/2400 in.
        private const int SubsamplesAcross = 2, SubsamplesDown = 4;

        // The input of the four-color route, the mean share of each process colorant in the subsamples of each result
        // pixel, drawn without antialiasing, is the antialiased drawing of the TIFF of earlier versions within the
        // thresholds of this comparison: the shares differ only at edges, where the eight subsamples of a pixel give its
        // coverage in steps of 1/8 and the antialiasing gives it exactly, so the mean difference of a plane is below one
        // step of a byte, and few pixels differ by more than a quarter.
        [TestMethod]
        public async Task SupersampledInputIsTheAntialiasedDrawingOnAverage()
        {
            await LoadEvent();
            RectangleF printArea = controller.GetCurrentPrintAreaRectangle(Designator(1));
            RectangleF rect = new RectangleF(printArea.X + printArea.Width / 3, printArea.Y + printArea.Height / 3, 25, 20);
            int width = (int)Math.Ceiling(rect.Width / 25.4F * DeviceProfile.BrotherMfcL9550Cdw.SamplesPerInchAcross);
            int height = (int)Math.Ceiling(rect.Height / 25.4F * DeviceProfile.BrotherMfcL9550Cdw.SamplesPerInchDown);
            Matrix transform = Geometry.CreateInvertedRectangleTransform(rect, new RectangleF(0, 0, rect.Width / 25.4F, rect.Height / 25.4F));
            transform.Multiply(new Matrix(DeviceProfile.BrotherMfcL9550Cdw.SamplesPerInchAcross, 0, 0, DeviceProfile.BrotherMfcL9550Cdw.SamplesPerInchDown, 0, 0), MatrixOrder.Append);

            byte[][] antialiased = AntialiasedShares(controller.MapDisplay.CloneForOutput(MapPresentation.ScreenedLaserPrinting, DrawingTarget.Raster), transform, width, height);
            byte[][] supersampled = MeanSharesOfSubsamples(controller.MapDisplay.CloneForOutput(MapPresentation.ScreenedLaserPrinting, DrawingTarget.Separations), transform, width, height);
            for (int plane = 0; plane < 4; ++plane) {
                long sum = 0;
                int far = 0;
                for (int i = 0; i < width * height; ++i) {
                    int difference = Math.Abs(antialiased[plane][i] - supersampled[plane][i]);
                    sum += difference;
                    if (difference > 64)
                        ++far;
                }
                double mean = (double)sum / (width * height);
                Console.WriteLine("plane {0}: mean difference {1:0.000}, {2} of {3} pixels differ by more than 64", plane, mean, far, width * height);
                Assert.IsTrue(mean < 1.0, $"the mean difference of plane {plane}: {mean:0.000}");
                Assert.IsTrue(far <= width * height / 200, $"plane {plane}: {far} pixels differ by more than 64");
            }
        }

        // The shares of the process colorants of an antialiased drawing, as the TIFF of earlier versions took them: cyan,
        // magenta and yellow as the complements of red, green and blue of a drawing without black, and black as the
        // complement of red of a drawing of black alone.
        private static byte[][] AntialiasedShares(MapDisplay display, Matrix transform, int width, int height)
        {
            byte[][] shares = Enumerable.Range(0, 4).Select(plane => new byte[width * height]).ToArray();
            byte[] rgb = new byte[3 * width];
            using (IGraphicsBitmap bitmap = Services.BitmapLoader.CreateEmptyBitmap(width, height)) {
                display.HiddenColorants = new[] { Colorant.Black };
                DrawComplements(display, bitmap, transform);
                for (int row = 0; row < height; ++row) {
                    bitmap.CopyRowRgb(row, rgb);
                    for (int x = 0; x < width; ++x)
                        for (int plane = 0; plane < 3; ++plane)
                            shares[plane][row * width + x] = (byte)(255 - rgb[3 * x + plane]);
                }
                display.HiddenColorants = new[] { Colorant.Cyan, Colorant.Magenta, Colorant.Yellow };
                DrawComplements(display, bitmap, transform);
                for (int row = 0; row < height; ++row) {
                    bitmap.CopyRowRgb(row, rgb);
                    for (int x = 0; x < width; ++x)
                        shares[3][row * width + x] = (byte)(255 - rgb[3 * x]);
                }
            }
            return shares;
        }

        // Draw a map display into a bitmap with the conversion of the display, in which red, green and blue are the complements
        // of cyan, magenta and yellow where there is no black.
        private static void DrawComplements(MapDisplay display, IGraphicsBitmap bitmap, Matrix transform)
        {
            Matrix toMap = transform.Clone();
            toMap.Invert();
            RectangleF pixels = new RectangleF(0, 0, bitmap.PixelWidth, bitmap.PixelHeight);
            using (IBitmapGraphicsTarget target = bitmap.GetGraphicsTarget(false, DisplayColorConverter.Instance)) {
                object white = new object();
                target.CreateSolidBrush(white, CmykColor.FromCmyk(0, 0, 0, 0));
                target.FillRectangle(white, pixels);
                target.PushTransform(transform);
                display.Draw(target, Geometry.TransformRectangle(toMap, pixels), Geometry.TransformDistance(1, toMap), null);
                target.PopTransform();
                target.FinishBitmap();
            }
        }

        // The mean shares of the process colorants in the subsamples of each result pixel, as the four-color route of the
        // TIFF export draws them: supersampled and without antialiasing.
        private static byte[][] MeanSharesOfSubsamples(MapDisplay display, Matrix transform, int width, int height)
        {
            Matrix subsampleTransform = transform.Clone();
            subsampleTransform.Multiply(new Matrix(SubsamplesAcross, 0, 0, SubsamplesDown, 0, 0), MatrixOrder.Append);
            MeanShares means = new MeanShares(width, height);
            display.ColorantSeparationReceiver = means;
            using (IGraphicsBitmap bitmap = Services.BitmapLoader.CreateEmptyBitmap(width * SubsamplesAcross, height * SubsamplesDown))
                DrawComplements(display, bitmap, subsampleTransform);
            Assert.IsNotNull(means.Shares, "the drawing gives its colorant separations");
            return means.Shares;
        }

        // A receiver that keeps the mean share of each process colorant in the subsamples of each result pixel.
        private sealed class MeanShares : IColorantSeparationReceiver
        {
            private readonly int width, height;
            public byte[][] Shares;

            public MeanShares(int width, int height)
            {
                this.width = width;
                this.height = height;
            }

            public void Receive(ColorantSeparations separations)
            {
                int subsamples = SubsamplesAcross * SubsamplesDown;
                Shares = new byte[4][];
                for (int plane = 0; plane < 4; ++plane) {
                    byte[] separation = separations.GetPlane(Colorant.ProcessColorants[plane]);
                    Shares[plane] = new byte[width * height];
                    for (int row = 0; row < height; ++row)
                        for (int x = 0; x < width; ++x) {
                            int sum = 0;
                            for (int j = 0; j < SubsamplesDown; ++j)
                                for (int i = 0; i < SubsamplesAcross; ++i)
                                    sum += separation[(row * SubsamplesDown + j) * separations.Width + x * SubsamplesAcross + i];
                            Shares[plane][row * width + x] = (byte)((sum + subsamples / 2) / subsamples);
                        }
                }
            }
        }

        // Write a gray image as a PNG file.
        private static void WriteGrayImage(string fileName, int width, int height, Func<int, int, byte> grayAt)
        {
            using (SKBitmap bitmap = new SKBitmap(width, height)) {
                for (int y = 0; y < height; ++y)
                    for (int x = 0; x < width; ++x) {
                        byte gray = grayAt(x, y);
                        bitmap.SetPixel(x, y, new SKColor(gray, gray, gray));
                    }
                using (SKData data = bitmap.Encode(SKEncodedImageFormat.Png, 100))
                    File.WriteAllBytes(fileName, data.ToArray());
            }
        }

        [TestMethod]
        public void SeparatedTiffWriterWritesWhatThePrintQueueTakes()
        {
            const int width = 70, height = 130;
            SeparatedTiffWriter writer = new SeparatedTiffWriter(width, height, 1200, 600);
            for (int y = 0; y < height; ++y) {
                for (int plane = 0; plane < 4; ++plane) {
                    byte[] bits = new byte[(width + 7) / 8];
                    for (int x = 0; x < width; ++x) {
                        if ((x + 3 * y + 7 * plane) % 11 == 0)
                            bits[x >> 3] |= (byte)(0x80 >> (x & 7));
                    }
                    writer.WriteRow(plane, bits);
                }
            }

            string fileName = Path.Combine(Path.GetTempPath(), "separated-tiff-writer-" + Environment.ProcessId + ".tif");
            try {
                using (FileStream stream = new FileStream(fileName, FileMode.Create))
                    writer.Save(stream);
                ReadTiff tiff = ReadTiff.Read(fileName);
                tiff.CheckFieldsOfThePrintQueue();
                Assert.AreEqual(width, tiff.Width);
                Assert.AreEqual(height, tiff.Height);
                Assert.AreEqual(64u, tiff.Fields[278][0], "RowsPerStrip");
                for (int plane = 0; plane < 4; ++plane)
                    for (int y = 0; y < height; ++y)
                        for (int x = 0; x < width; ++x)
                            Assert.AreEqual((x + 3 * y + 7 * plane) % 11 == 0, tiff.IsInked(plane, x, y), $"plane {plane}, sample ({x}, {y})");
            }
            finally {
                File.Delete(fileName);
            }
        }

        [TestMethod]
        public void CopyRowRgbGivesTheColorsOfGetPixel()
        {
            using (IGraphicsBitmap bitmap = Services.BitmapLoader.CreateEmptyBitmap(7, 3, Color.White)) {
                using (IBitmapGraphicsTarget target = bitmap.GetGraphicsTarget(false, DisplayColorConverter.Instance)) {
                    object brush = new object();
                    target.CreateSolidBrush(brush, CmykColor.FromCmyk(0.1F, 0.5F, 0.9F, 0));
                    target.FillRectangle(brush, new RectangleF(2, 0, 3, 2));
                    target.FinishBitmap();
                }
                byte[] rgb = new byte[3 * 7];
                for (int y = 0; y < 3; ++y) {
                    bitmap.CopyRowRgb(y, rgb);
                    for (int x = 0; x < 7; ++x) {
                        Color pixel = bitmap.GetPixel(x, y);
                        CollectionAssert.AreEqual(new byte[] { pixel.R, pixel.G, pixel.B }, rgb.Skip(3 * x).Take(3).ToArray(), $"({x}, {y})");
                    }
                }
                Color expected = DisplayColorConverter.Instance.ToColor(CmykColor.FromCmyk(0.1F, 0.5F, 0.9F, 0));
                Assert.AreEqual(expected.ToArgb(), bitmap.GetPixel(3, 1).ToArgb());
            }
        }

        // Load the event of the image export's tests.
        private async Task LoadEvent()
        {
            bool success = await controller.LoadInitialFile(TestUtil.GetTestFile("bitmapcreate\\GRC.ppen"), true);
            Assert.IsTrue(success, ui.output.ToString());
        }

        // An exporter of the map into a TIFF.
        private ExportBitmap CreateExporter()
        {
            return new ExportBitmap(controller.MapDisplay.CloneForOutput(MapPresentation.ScreenedLaserPrinting, DrawingTarget.Separations));
        }

        // Settings that export a course as a TIFF into an empty folder of its own, which the test deletes.
        private BitmapCreationSettings TiffSettings(string folder, int courseId)
        {
            BitmapCreationSettings settings = new BitmapCreationSettings();
            settings.outputDirectory = Path.Combine(Path.GetTempPath(), "tiff-tests-" + Environment.ProcessId, folder);
            settings.CourseIds = new Id<Course>[1] { CourseId(courseId) };
            settings.ExportedBitmapKind = BitmapCreationSettings.BitmapKind.Tiff;
            settings.TargetDevice = DeviceProfile.BrotherMfcL9550Cdw;
            if (Directory.Exists(settings.outputDirectory))
                Directory.Delete(settings.outputDirectory, true);
            Directory.CreateDirectory(settings.outputDirectory);
            return settings;
        }

        [TestMethod]
        public async Task TiffCreation()
        {
            await LoadEvent();
            BitmapCreationSettings settings = TiffSettings("tiff", 1);
            string fileName = Path.Combine(settings.outputDirectory, "Course 1.tif");
            File.Delete(fileName);

            ui.MakeBitmapCreation(settings).CreateBitmaps();
            try {
                ReadTiff tiff = ReadTiff.Read(fileName);
                tiff.CheckFieldsOfThePrintQueue();

                // The print area of the course, at its print scale, in samples of 1/1200 in across and 1/600 in down.
                RectangleF printArea = controller.GetCurrentPrintAreaRectangle(Designator(1));
                float scaleRatio = CourseView.CreatePrintingCourseView(controller.GetEventDB(), Designator(1)).ScaleRatio;
                Assert.AreEqual((int)Math.Ceiling(printArea.Width / 25.4F / scaleRatio * 1200), tiff.Width);
                Assert.AreEqual((int)Math.Ceiling(printArea.Height / 25.4F / scaleRatio * 600), tiff.Height);

                // The map and the course ink each of the four planes.
                for (int plane = 0; plane < 4; ++plane)
                    Assert.IsTrue(tiff.InkedSamples(plane) > 0, "plane " + plane);
            }
            finally {
                Directory.Delete(settings.outputDirectory, true);
            }
        }

        [TestMethod]
        public async Task TiffCreationNamesFilesAfterTheEventFile()
        {
            await LoadEvent();
            BitmapCreationSettings settings = TiffSettings("tiff_eventname", 1);
            settings.PrefixIsEventFileName = true;
            settings.filePrefix = "Not used";
            string fileName = Path.Combine(settings.outputDirectory, "GRC - Course 1.tif");
            File.Delete(fileName);

            ui.MakeBitmapCreation(settings).CreateBitmaps();
            try {
                Assert.IsTrue(File.Exists(fileName));
                CollectionAssert.AreEqual(new[] { "GRC - Course 1.tif" }, Directory.GetFiles(settings.outputDirectory).Select(Path.GetFileName).ToArray());
            }
            finally {
                Directory.Delete(settings.outputDirectory, true);
            }
        }

        [TestMethod]
        public async Task TiffLargerThanThePrintQueueTakesIsWritten()
        {
            // The print area of course 2 is a Letter page across, 11 × 8.5 in: 13200 × 5100 samples, and turned to portrait
            // 10200 × 6600.
            await LoadEvent();
            BitmapCreationSettings settings = TiffSettings("tiff_toolarge", 2);
            settings.PageChoices = new CoursePageChoices { TurnsWidePage = true };
            string fileName = Path.Combine(settings.outputDirectory, "Course 2.tif");
            File.Delete(fileName);

            float scaleRatio = CourseView.CreatePrintingCourseView(controller.GetEventDB(), Designator(2)).ScaleRatio;
            string note = ExportBitmap.DescribeTooLargeTiff(controller.GetCurrentPrintAreaRectangle(Designator(2)), DeviceProfile.BrotherMfcL9550Cdw, scaleRatio, true);
            StringAssert.Contains(note, "at most 9984 × 9472 samples, and this image needs 1020");
            StringAssert.Contains(note, "Make the print area smaller.");
            Assert.IsFalse(note.Contains("Turn it to portrait"));

            ui.MakeBitmapCreation(settings).CreateBitmaps();
            try {
                Assert.IsTrue(ReadTiff.Read(fileName).Width > ExportBitmap.MaxQueueTiffWidth);
            }
            finally {
                Directory.Delete(settings.outputDirectory, true);
            }
        }

        [TestMethod]
        public void TiffThatFitsTurnedTellsToTurnIt()
        {
            // An A4 page across is 14032 × 4961 samples, and turned to portrait 9922 × 7016.
            RectangleF page = new RectangleF(0, 100, 297, 210);
            StringAssert.Contains(ExportBitmap.DescribeTooLargeTiff(page, DeviceProfile.BrotherMfcL9550Cdw, 1, false), "this image needs 14032 × 4961. Turn it to portrait, or make the print area smaller.");
            Assert.IsNull(ExportBitmap.DescribeTooLargeTiff(page, DeviceProfile.BrotherMfcL9550Cdw, 1, true));
        }

        // A turned page is the wide page after a quarter turn clockwise. The dots do not turn with the page, so the test compares the
        // shares of the inked samples of each colorant in squares of 1/10 in.
        [TestMethod]
        public async Task TiffOfATurnedPageIsTurnedClockwise()
        {
            const int squaresAcross = 40, squaresDown = 20, squares = squaresAcross * squaresDown;
            await LoadEvent();
            controller.MapDisplay.SetCourse(controller.GetCourseLayout());
            RectangleF printArea = controller.GetCurrentPrintAreaRectangle(Designator(1));
            RectangleF page = Geometry.RectangleFromCenterSize(Geometry.RectCenter(printArea), new SizeF(squaresAcross * 2.54F, squaresDown * 2.54F));
            ReadTiff wide = Export(isTurned: false), turned = Export(isTurned: true);
            Assert.AreEqual((squaresAcross * 120, squaresDown * 60), (wide.Width, wide.Height));
            Assert.AreEqual((squaresDown * 120, squaresAcross * 60), (turned.Width, turned.Height));

            for (int plane = 0; plane < 4; ++plane) {
                double clockwise = 0, counterclockwise = 0;
                for (int x = 0; x < squaresAcross; ++x) {
                    for (int y = 0; y < squaresDown; ++y) {
                        double share = GetInkedShare(wide, plane, x, y);
                        clockwise += Math.Abs(share - GetInkedShare(turned, plane, squaresDown - 1 - y, x));
                        counterclockwise += Math.Abs(share - GetInkedShare(turned, plane, y, squaresAcross - 1 - x));
                    }
                }
                Assert.AreEqual(0, clockwise / squares, 0.01, "plane " + plane);
                Assert.IsTrue(counterclockwise / squares > 0.05, "plane " + plane + " has a drawing whose direction shows");
            }

            ReadTiff Export(bool isTurned)
            {
                string fileName = Path.Combine(Path.GetTempPath(), "turned-tiff-" + Environment.ProcessId + ".tif");
                try {
                    CreateExporter().CreateSeparatedTiff(fileName, page, DeviceProfile.BrotherMfcL9550Cdw, null, isTurned: isTurned);
                    return ReadTiff.Read(fileName);
                }
                finally {
                    File.Delete(fileName);
                }
            }

            double GetInkedShare(ReadTiff tiff, int plane, int x, int y)
            {
                return Enumerable.Range(60 * y, 60).Sum(row => Enumerable.Range(120 * x, 120).Count(column => tiff.IsInked(plane, column, row))) / (60.0 * 120);
            }
        }
    }
}

#endif
