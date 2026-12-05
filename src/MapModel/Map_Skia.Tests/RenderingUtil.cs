using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;

using System.Drawing;

using SkiaSharp;

namespace Map_Skia.Tests
{
    using PurplePen.Graphics2D;
    using PurplePen.MapModel;
    using TestingUtils;
    using Map_Skia;
    using System.Diagnostics;
    using NUnit.Framework;
    using RenderingTestCases;


    public static class RenderingUtil
    {

        public static void RenderingTest(int width, RectangleF drawingRectangle, bool inverted, string pngFileName, Action<IGraphicsTarget> draw)
        {
            int height = (int)Math.Ceiling(width * drawingRectangle.Height / drawingRectangle.Width);

            using (SKBitmap bitmapNew = new SKBitmap(width, height))
            using (SKCanvas skcanvas = new SKCanvas(bitmapNew)) {
                skcanvas.Clear(SKColors.White);

                using (Skia_GraphicsTarget grTarget = new Skia_GraphicsTarget(skcanvas, false)) {
                    grTarget.PushTransform(AreaInImage.CreateTransform(drawingRectangle, new Size(width, height), inverted));
                    draw(grTarget);
                }

                string directoryName = Path.GetDirectoryName(pngFileName);
                string newBitmapName = Path.Combine(directoryName,
                                            Path.GetFileNameWithoutExtension(pngFileName) + "_new.png");
                File.Delete(newBitmapName);

                BitmapTestUtil.CompareBitmapBaseline(bitmapNew, pngFileName);
            }
        }

        // Same as RenderingTest, but draws into a RecordingGraphicsTarget, then plays the recording back twice
        // into two separate bitmaps, each of which is compared against the baseline.
        public static void RecordingRenderingTest(int width, RectangleF drawingRectangle, bool inverted, string pngFileName, Action<IGraphicsTarget> draw)
        {
            using (RecordingGraphicsTarget recorder = new RecordingGraphicsTarget(new SkiaBitmapGraphicsLoader())) {
                draw(recorder);
                recorder.EndRecording();

                for (int i = 0; i < 2; ++i) {
                    RenderingTest(width, drawingRectangle, inverted, pngFileName, grTarget => recorder.Playback(grTarget));
                }
            }
        }

        // The drawing cases as NUnit test cases, each named after its case.
        public static IEnumerable<TestCaseData> DrawingTestCases
        {
            get { return DrawingCases.All.Select(drawingCase => new TestCaseData(drawingCase).SetName(drawingCase.Name)); }
        }

        // Draw a drawing case with Skia, and compare the image with its baseline.
        public static void RenderingTest(DrawingCase drawingCase)
        {
            RenderingTest(drawingCase.PixelWidth, drawingCase.Area, false, drawingCase.SkiaBaselinePath, drawingCase.Draw);
        }

        // Record a drawing case, play the recording back twice with Skia, and compare each image with the case's
        // baseline.
        public static void RecordingRenderingTest(DrawingCase drawingCase)
        {
            RecordingRenderingTest(drawingCase.PixelWidth, drawingCase.Area, false, drawingCase.SkiaBaselinePath, drawingCase.Draw);
        }

        static Skia_Bitmap RenderBitmap(Map map, Size bitmapSize, RectangleF mapArea, RenderOptions renderOptions, bool usePatternBitmaps, bool useOverprinting, bool antiAlias, float intensity, bool useRecording = false)
        {
            Skia_BitmapGraphicsTarget grTarget = new Skia_BitmapGraphicsTarget(bitmapSize.Width, bitmapSize.Height, false, CmykColor.FromCmyk(0, 0, 0, 0), mapArea, true, null, intensity);
            using (grTarget) {
                if (useRecording) {
                    // Record the drawing, then play it back onto the bitmap.
                    using (RecordingGraphicsTarget recorder = new RecordingGraphicsTarget(new SkiaBitmapGraphicsLoader(), intensity)) {
                        MapDrawing.DrawMapArea(recorder, map, mapArea, bitmapSize, renderOptions, usePatternBitmaps, useOverprinting, antiAlias);
                        recorder.EndRecording();
                        recorder.Playback(grTarget);
                    }
                }
                else {
                    MapDrawing.DrawMapArea(grTarget, map, mapArea, bitmapSize, renderOptions, usePatternBitmaps, useOverprinting, antiAlias);
                }

                return ((Skia_Bitmap)grTarget.FinishBitmap());
            }
        }

        // Write the content of a map as the records of a self-supporting vector file (MapContentWriter), read it back into
        // a map (MapContentReader), and check the round trip (ticket 035): the content that is written from the map that was
        // read is the same text, the parts of the map that do not draw are the same, and the map that was read draws the
        // same as the map, pixel for pixel.
        // map: the map.
        // size: the size of the drawing in pixels.
        // mapArea: the area of the map that the drawing shows.
        // renderOptions: the render options of the drawing.
        // usePatternBitmaps: whether the drawing fills area patterns with pattern brushes.
        // useOverprinting: whether the drawing blends the overprint colors.
        // antiAlias: whether the drawing is anti-aliased.
        // directoryName: the folder in which the map that was read finds its templates and bitmaps.
        public static void CheckContentRoundTrip(Map map, Size size, RectangleF mapArea, RenderOptions renderOptions, bool usePatternBitmaps,
                                                 bool useOverprinting, bool antiAlias, string directoryName)
        {
            string record = MapContentComparison.ContentRecord(map);
            Map readMap = MapContentReader.Read(record, new Skia_TextMetrics(), new Skia_FileLoader(directoryName), map.PathGeometry);
            MapContentComparison.AssertSameText(record, MapContentComparison.ContentRecord(readMap));
            MapContentComparison.AssertSameNonDrawingParts(map, readMap);

            using (Skia_Bitmap drawing = RenderBitmap(map, size, mapArea, renderOptions, usePatternBitmaps, useOverprinting, antiAlias, 1.0F))
            using (Skia_Bitmap drawingOfReadMap = RenderBitmap(readMap, size, mapArea, renderOptions, usePatternBitmaps, useOverprinting, antiAlias, 1.0F)) {
                MapContentComparison.AssertSamePixels(drawing.Bitmap, drawingOfReadMap.Bitmap);
            }
        }

        static void CompareBitmapBaseline(Skia_Bitmap skiaBitmapNew, string baselineFileName, int maxPixelDiff)
        {
            SKBitmap skBitmap = skiaBitmapNew.Bitmap;
            BitmapTestUtil.CompareBitmapBaseline(skBitmap, baselineFileName, maxPixelDiff);
        }

        // Render the map and compare against the baseline. If alsoTestRecording is true, then also render
        // the map through a RecordingGraphicsTarget (played back onto a bitmap) and compare that against the
        // same baseline. The non-recording rendering is checked first, so a failure in the recorded rendering
        // indicates a problem with recording/playback.
        static void RenderAndCompare(Map map, Size size, RectangleF mapArea, RenderOptions renderOptions, bool usePatternBitmaps, bool useOverprinting, bool antiAlias, float intensity,
                                     string pngFileName, int maxPixelDiff, bool alsoTestRecording)
        {
            Skia_Bitmap bitmapNew = RenderBitmap(map, size, mapArea, renderOptions, usePatternBitmaps, useOverprinting, antiAlias, intensity);
            CompareBitmapBaseline(bitmapNew, pngFileName, maxPixelDiff);
            bitmapNew.Dispose();

            if (alsoTestRecording) {
                Skia_Bitmap bitmapRecorded = RenderBitmap(map, size, mapArea, renderOptions, usePatternBitmaps, useOverprinting, antiAlias, intensity, true);
                try {
                    CompareBitmapBaseline(bitmapRecorded, pngFileName, maxPixelDiff);
                }
                catch (AssertionException) {
                    Assert.Fail($"Rendering through RecordingGraphicsTarget did not match baseline '{Path.GetFileName(pngFileName)}', but direct rendering did.");
                }
                finally {
                    bitmapRecorded.Dispose();
                }
            }
        }

        // Verifies a test file. Returns true on success, false on failure. In the failure case,
        // a difference bitmap is written out.
        // If alsoTestRecording is true, the map is also drawn through a RecordingGraphicsTarget and played back,
        // and that rendering is also compared against the baseline (except for the OCAD round-trip renderings).
        public static bool VerifyTestFile(string filename, RenderOptions renderOptions, bool usePatternBitmaps, bool useOverprinting, bool testLightenedColor, bool roundtripToOcadFile, bool antiAlias, int minOcadVersion, int maxOcadVersion, int maxPixelDiff, bool alsoTestRecording = false)
        {

            string pngFileName;
            string mapFileName;
            string geodeFileName;
            string ocadFileName;
            string directoryName;
            RectangleF mapArea;
            Size size;

            // Read the test file, and get the other file names and the area.
            RenderingDescriptor descriptor = RenderingDescriptor.Read(filename);
            mapFileName = descriptor.MapFileName;
            pngFileName = descriptor.BaselineFileName;
            mapArea = descriptor.MapArea;
            size = descriptor.PixelSize;

            // Convert to absolute paths.
            directoryName = Path.GetDirectoryName(filename);
            mapFileName = Path.Combine(directoryName, mapFileName);
            pngFileName = Path.Combine(directoryName, pngFileName);
            geodeFileName = Path.Combine(directoryName,
                                         Path.GetFileNameWithoutExtension(filename) + "_temp.geode");
            ocadFileName = Path.Combine(directoryName,
                                         Path.GetFileNameWithoutExtension(filename) + "_temp.ocd");

            File.Delete(geodeFileName);
            File.Delete(ocadFileName);

            // Create and open the map file.
            Map map = descriptor.LoadMap();

            // Draw into a new bitmap and compare.
            RenderAndCompare(map, size, mapArea, renderOptions, usePatternBitmaps, useOverprinting, antiAlias, 1.0F, pngFileName, maxPixelDiff, alsoTestRecording);

            if (testLightenedColor) {
                string lightenedPngFileName = Path.Combine(Path.GetDirectoryName(pngFileName), Path.GetFileNameWithoutExtension(pngFileName) + "_light.png");
                RenderAndCompare(map, size, mapArea, renderOptions, usePatternBitmaps, useOverprinting, antiAlias, 0.4F, lightenedPngFileName, maxPixelDiff, alsoTestRecording);
            }

            // Write the content of the map as the records of a vector file, read it back, and draw the map that was read
            // (ticket 035).
            CheckContentRoundTrip(map, size, mapArea, renderOptions, usePatternBitmaps, useOverprinting, antiAlias, directoryName);

            if (roundtripToOcadFile) {
                for (int version = minOcadVersion; version <= maxOcadVersion; ++version) {
                    // Save and load to a temp file name.
                    InputOutput.WriteFile(ocadFileName, map, new MapFileFormat(MapFileFormatKind.OCAD, version));

                    // Create and open the map file.
                    map = new Map(new Skia_TextMetrics(), new Skia_FileLoader(TestUtil.GetTestFile("rendering")));
                    InputOutput.ReadFile(ocadFileName, map);

                    // Draw into a new bitmap.
                    Skia_Bitmap bitmapNew = RenderBitmap(map, size, mapArea, renderOptions, usePatternBitmaps, useOverprinting, antiAlias, 1.0F);

                    CompareBitmapBaseline(bitmapNew, pngFileName, maxPixelDiff);
                    bitmapNew.Dispose();

                    File.Delete(ocadFileName);
                }
            }

            return true;
        }

        // Verifies a check of the map rendering tests, drawing and comparing it as VerifyTestFile does.
        // check: the check to verify.
        // maxPixelDiff: how much a color channel of a pixel may differ from the baseline.
        public static bool VerifyTestFile(MapRenderingCheck check, int maxPixelDiff)
        {
            return VerifyTestFile(check.DescriptorPath, check.CreateRenderOptions(), check.UsePatternBitmaps, check.BlendOverprintedColors,
                                  check.TestLightenedColor, check.RoundtripToOcadFile, check.AntiAlias, check.MinOcadVersion, check.MaxOcadVersion,
                                  maxPixelDiff, check.AlsoTestRecording);
        }

        public static void TimeMapRender(Map map, Size size, RectangleF mapArea, string name)
        {
            Stopwatch sw = new Stopwatch();
            sw.Start();

            // Draw into a new bitmap.
            Skia_Bitmap bitmapNew = RenderBitmap(map, size, mapArea, new RenderOptions(), true, false, true, 1.0F);

            sw.Stop();
            //Console.WriteLine("Rendered bitmap '{0}' in {1} ms", name, sw.ElapsedMilliseconds);
        }
    }
}
