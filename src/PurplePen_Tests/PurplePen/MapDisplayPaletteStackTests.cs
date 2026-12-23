#if TEST
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;
using TestingUtils;

namespace PurplePen.Tests
{
    // The palette stack of a map display (ticket 037), checked without a drawing: the entries of the stack and their
    // order in the purple blendings None, Blend and UpperLowerPurple, the lower palette colors of the course that the
    // course layout gives and the stack reads, the slices of the stack that the layers of the map display are, and the
    // settings of the maps of the stack. In a drawing in the rendering mode Colorants (ticket 047), the palette colors
    // of the course that do not overprint erase the colorants of the map below them. The event of Lord Hill draws its
    // courses on a Mapper map.
    [TestClass]
    public class MapDisplayPaletteStackTests : TestFixtureBase
    {
        Controller controller;
        TestUI ui;

        [TestInitialize]
        public void Setup()
        {
            ui = TestUI.Create();
            controller = ui.controller;
        }

        [DataTestMethod]
        [DataRow(PurpleColorBlend.None)]
        [DataRow(PurpleColorBlend.Blend)]
        public async Task WithoutUpperLowerPurpleAllThePaletteColorsOfTheCourseAreOnTop(PurpleColorBlend blend)
        {
            MapDisplay mapDisplay = await LoadEventAsync(blend);
            PaletteStack stack = mapDisplay.PaletteStack;
            Map map = BackgroundMap(stack);
            Map courseMap = CourseMap(stack);

            // No palette color of the background map is the place of the course.
            Assert.IsNull(mapDisplay.PlaceOfCourse, "the place of the course");
            Assert.IsFalse(mapDisplay.HasLayersAboveCourse, "the layers above the course");

            // The palette colors of the background map in its palette order, and the palette colors of the course map in
            // its palette order on top of them.
            CollectionAssert.AreEqual(ColorsOf(map).Concat(ColorsOf(courseMap)).ToList(), PaletteColors(stack.Entries), "the palette order");

            // The first layer is the whole background map, from its image layer to its layout layer, and the second the
            // whole course map. The other two are empty.
            PaletteStackSlice below = mapDisplay.GetSlice(MapDisplayLayer.MapBelowCourse);
            PaletteStackSlice lower = mapDisplay.GetSlice(MapDisplayLayer.CourseLower);
            Assert.AreEqual(0, below.Begin, "the first layer");
            Assert.AreEqual(below.End, lower.Begin, "the second layer");
            Assert.AreEqual(stack.Entries.Count, lower.End, "the second layer");
            Assert.AreEqual(0, mapDisplay.GetSlice(MapDisplayLayer.MapAboveCourse).Count, "the third layer");
            Assert.AreEqual(0, mapDisplay.GetSlice(MapDisplayLayer.CourseUpper).Count, "the fourth layer");
            AssertPart(stack.EntriesOf(below), map, ColorsOf(map), true, true, "the first layer");
            AssertPart(stack.EntriesOf(lower), courseMap, ColorsOf(courseMap), true, true, "the second layer");
        }

        [TestMethod]
        public async Task WithUpperLowerPurpleTheLowerPaletteColorsOfTheCourseAreAboveThePlaceOfTheCourse()
        {
            MapDisplay mapDisplay = await LoadEventAsync(PurpleColorBlend.UpperLowerPurple);
            PaletteStack stack = mapDisplay.PaletteStack;
            Map map = BackgroundMap(stack);
            Map courseMap = CourseMap(stack);

            // The place of the course is the first palette color of the background map whose OCAD id is the map layer
            // of the lower purple.
            List<SymColor> colors = ColorsOf(map);
            SymColor place = colors.First(color => color.OcadId == controller.LowerPurpleMapLayer.Value);
            Assert.AreSame(place, mapDisplay.PlaceOfCourse, "the place of the course");
            Assert.IsTrue(mapDisplay.HasLayersAboveCourse, "the layers above the course");
            int placeIndex = colors.IndexOf(place);

            // The lower palette colors of the course are the lower purple of the course layout, immediately above the
            // place of the course, and the other palette colors of the course are on top.
            List<SymColor> courseColors = ColorsOf(courseMap);
            List<SymColor> lowerColors = courseColors.Where(color => color.Name == NormalCourseAppearance.lowerPurpleColorName).ToList();
            List<SymColor> otherColors = courseColors.Except(lowerColors).ToList();
            Assert.AreEqual(1, lowerColors.Count, "the lower palette colors of the course");
            CollectionAssert.AreEqual(colors.Take(placeIndex + 1).Concat(lowerColors).Concat(colors.Skip(placeIndex + 1)).Concat(otherColors).ToList(),
                                      PaletteColors(stack.Entries), "the palette order");

            // The layers are the background map up to the place of the course, the lower palette colors of the course, the
            // rest of the background map and the rest of the course.
            PaletteStackSlice[] slices = AllSlices(mapDisplay);
            Assert.AreEqual(0, slices[0].Begin, "the first layer");
            for (int i = 1; i < slices.Length; ++i)
                Assert.AreEqual(slices[i - 1].End, slices[i].Begin, $"the layer {i + 1}");
            Assert.AreEqual(stack.Entries.Count, slices[3].End, "the fourth layer");
            AssertPart(stack.EntriesOf(slices[0]), map, colors.Take(placeIndex + 1).ToList(), true, false, "the first layer");
            AssertPart(stack.EntriesOf(slices[1]), courseMap, lowerColors, true, false, "the second layer");
            AssertPart(stack.EntriesOf(slices[2]), map, colors.Skip(placeIndex + 1).ToList(), false, true, "the third layer");
            AssertPart(stack.EntriesOf(slices[3]), courseMap, otherColors, false, true, "the fourth layer");
        }

        [TestMethod]
        public async Task StackReadsTheLowerPaletteColorsThatTheCourseLayoutGivesAndNotTheWhiteOut()
        {
            // The course map is made without the place of the course, so its lower purple is immediately below its purple,
            // above the white-out, and then the event puts the lower purple of the course above a palette color of the map.
            MapDisplay mapDisplay = await LoadEventAsync(PurpleColorBlend.None);
            CourseAppearance appearance = (CourseAppearance)controller.GetCourseAppearance().Clone();
            appearance.purpleColorBlend = PurpleColorBlend.UpperLowerPurple;
            controller.SetCourseAppearance(appearance);
            mapDisplay.LowerPurpleMapLayer = controller.LowerPurpleMapLayer;

            PaletteStack stack = mapDisplay.PaletteStack;
            Map courseMap = CourseMap(stack);
            List<SymColor> courseColors = ColorsOf(courseMap);
            SymColor lowerPurple = courseColors.Single(color => color.Name == NormalCourseAppearance.lowerPurpleColorName);
            SymColor whiteOut = courseColors.Single(color => color.OcadId == CourseLayout.WHITEOUT_COLOR_OCADID);
            Assert.IsTrue(courseColors.IndexOf(lowerPurple) > courseColors.IndexOf(whiteOut), "the lower purple is above the white-out in the course map");

            // The second layer is the lower purple, which the course layout gave, above the place of the course.
            CollectionAssert.AreEqual(new SymColor[] { lowerPurple }, PaletteColors(stack.EntriesOf(mapDisplay.GetSlice(MapDisplayLayer.CourseLower))),
                                      "the second layer");
            int placeIndex = stack.Entries.ToList().FindIndex(entry => entry.Color == mapDisplay.PlaceOfCourse);
            Assert.AreSame(lowerPurple, PaletteColors(stack.Entries.Skip(placeIndex + 1)).First(), "the palette color above the place of the course");
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task CourseLayoutGivesItsLowerPaletteColorsWhereverThePaletteOrderPutsThem(bool lowerColorsBelowWhiteOut)
        {
            MapDisplay mapDisplay = await LoadEventAsync(PurpleColorBlend.None);
            CourseAppearance appearance = controller.GetCourseAppearance();
            CourseLayout layout = CourseOutputPages.CreateCourseLayout(controller.GetEventDB(), ui.symbolDB, mapDisplay, appearance, Designator(), false);

            IReadOnlyList<SymColor> lowerColors;
            Map courseMap = layout.RenderToMap(new CourseLayout.MapRenderOptions() { LowerColorsBelowWhiteOut = lowerColorsBelowWhiteOut }, out lowerColors);

            // The lower palette colors are the palette colors of the layers that have a lower color: the lower purple of
            // the main course, in the course map.
            List<SymColor> courseColors = ColorsOf(courseMap);
            SymColor lowerPurple = lowerColors.Single();
            Assert.AreSame(courseMap, lowerPurple.ContainingMap, "the map of the lower purple");
            Assert.AreEqual(NormalCourseAppearance.lowerPurpleColorName, lowerPurple.Name, "the lower purple");
            Assert.AreEqual(NormalCourseAppearance.lowerPurpleOcadId, lowerPurple.OcadId, "the lower purple");

            // Below the white-out, or above it and below the purple of the main course, which can have the 50% purple of the
            // temporary constructions immediately below it.
            int lowerIndex = courseColors.IndexOf(lowerPurple);
            int whiteOutIndex = courseColors.FindIndex(color => color.OcadId == CourseLayout.WHITEOUT_COLOR_OCADID);
            int purpleIndex = courseColors.FindIndex(color => color.Name == NormalCourseAppearance.courseColorName);
            if (lowerColorsBelowWhiteOut) {
                Assert.IsTrue(lowerIndex < whiteOutIndex, "below the white-out");
            }
            else {
                Assert.IsTrue(lowerIndex > whiteOutIndex, "above the white-out");
                Assert.IsTrue(courseColors.Skip(lowerIndex + 1).Take(purpleIndex - lowerIndex - 1).All(color => color.Name == NormalCourseAppearance.purple50ColorName),
                              "below the purple");
            }

            // The course map is the same as the one that the course layout renders without giving its lower palette colors.
            CollectionAssert.AreEqual(courseColors.Select(color => color.Name).ToList(),
                                      ColorsOf(layout.RenderToMap(new CourseLayout.MapRenderOptions() { LowerColorsBelowWhiteOut = lowerColorsBelowWhiteOut }))
                                          .Select(color => color.Name).ToList(), "the palette colors of the course map");
        }

        [TestMethod]
        public async Task EachMapOfTheStackIsDrawnWithItsSettings()
        {
            MapDisplay mapDisplay = await LoadEventAsync(PurpleColorBlend.UpperLowerPurple);
            mapDisplay.MapIntensity = 0.5F;
            mapDisplay.AntiAlias = false;
            mapDisplay.OverprintMode = OverprintMode.ByPaletteColor;

            // The background map has the intensity, the antialiasing and the overprint mode of the map display; the course
            // map is antialiased, keeps the intensity and blends its overprint colors with Darken.
            PaletteStack stack = mapDisplay.PaletteStack;
            PaletteStackMapSettings background = SettingsOf(stack, BackgroundMap(stack));
            PaletteStackMapSettings course = SettingsOf(stack, CourseMap(stack));
            Assert.AreEqual(0.5F, background.Intensity, "the intensity of the background map");
            Assert.AreEqual(false, background.AntiAlias, "the antialiasing of the background map");
            Assert.AreEqual(OverprintMode.ByPaletteColor, background.OverprintMode, "the overprint mode of the background map");
            Assert.IsNull(course.Intensity, "the intensity of the course map");
            Assert.AreEqual(true, course.AntiAlias, "the antialiasing of the course map");
            Assert.AreEqual(OverprintMode.Darken, course.OverprintMode, "the overprint mode of the course map");

            // The raster of a printer has no smooth edges in either map.
            mapDisplay.Drawing = new PresentationDrawing(MapPresentation.PlatePrinting, DrawingTarget.PrinterRaster);
            stack = mapDisplay.PaletteStack;
            Assert.AreEqual(false, SettingsOf(stack, BackgroundMap(stack)).AntiAlias, "the antialiasing of the background map when printing");
            Assert.AreEqual(false, SettingsOf(stack, CourseMap(stack)).AntiAlias, "the antialiasing of the course map when printing");
        }

        [TestMethod]
        public async Task MapDisplayMakesTheStackOnceFromItsMapsAndSettings()
        {
            MapDisplay mapDisplay = await LoadEventAsync(PurpleColorBlend.UpperLowerPurple);
            PaletteStack stack = mapDisplay.PaletteStack;
            Assert.AreSame(stack, mapDisplay.PaletteStack, "the stack of the same maps and settings");

            mapDisplay.MapIntensity = 0.5F;
            PaletteStack dimmed = mapDisplay.PaletteStack;
            Assert.AreNotSame(stack, dimmed, "the stack of another intensity");
            Assert.AreSame(dimmed, mapDisplay.PaletteStack, "the stack of the same maps and settings");

            mapDisplay.SetCourse(CourseOutputPages.CreateCourseLayout(controller.GetEventDB(), ui.symbolDB, mapDisplay, controller.GetCourseAppearance(),
                                                                      Designator(1), false));
            Assert.AreNotSame(dimmed, mapDisplay.PaletteStack, "the stack of another course");
        }

        // Load the event of Lord Hill, give it a purple blending with the place of the lower purple that the application
        // chooses, and lay out its first course on its map display, as the export of the courses does.
        // blend: the purple blending.
        [TestMethod]
        public async Task CoursePurpleFromTheMapIsTheInkOfThePurpleOfTheMap()
        {
            // The purple of the Mapper map of Lord Hill is its spot colorant PURPLE. The purple of the courses comes
            // from the map, so the purple and the lower purple of the course map take the ink of the spot colorants of
            // plate printing of the purple of the map: its components, with the same colorant objects, so in the palette
            // stack they are the same colorant.
            Assert.IsTrue(await controller.LoadInitialFile(TestUtil.GetTestFile("courseprinting\\Lord Hill Feb 2024 - Final.ppen"), true), ui.output.ToString());
            CourseAppearance appearance = (CourseAppearance)controller.GetCourseAppearance().Clone();
            appearance.useDefaultPurple = true;
            appearance.purpleColorBlend = PurpleColorBlend.UpperLowerPurple;
            appearance.mapLayerForLowerPurple = controller.GetDefaultLowerPurpleLayer();
            controller.SetCourseAppearance(appearance);
            MapDisplay mapDisplay = controller.MapDisplay;
            mapDisplay.LowerPurpleMapLayer = controller.LowerPurpleMapLayer;
            mapDisplay.SetCourse(CourseOutputPages.CreateCourseLayout(controller.GetEventDB(), ui.symbolDB, mapDisplay, controller.GetCourseAppearance(), Designator(), false));

            SymColor mapPurple = FindPurple.GetMapPurpleColor(mapDisplay, controller.GetCourseAppearance());
            Assert.IsNotNull(mapPurple, "the purple of the map");
            Ink mapPurpleInk = mapPurple.GetInk(ColoringTechnique.PlatePrinting);
            Assert.IsNotNull(mapPurpleInk, "the ink of the spot colorants of plate printing of the purple of the map");

            List<SymColor> coursePurples = ColorsOf(CourseMap(mapDisplay.PaletteStack))
                .Where(color => color.Name == NormalCourseAppearance.courseColorName || color.Name == NormalCourseAppearance.lowerPurpleColorName).ToList();
            Assert.AreEqual(2, coursePurples.Count, "the purple and the lower purple of the course map");
            foreach (SymColor purple in coursePurples)
                CollectionAssert.AreEqual(mapPurpleInk.Components.ToList(), purple.GetInk(ColoringTechnique.PlatePrinting).Components.ToList(),
                                          $"the ink of the spot colorants of {purple.Name}");

            Colorant purpleColorant = mapPurpleInk.Components[0].Colorant;
            Assert.AreEqual(1, mapDisplay.Colorants.Count(colorant => colorant == purpleColorant), "the purple colorant among the colorants of the palette stack");
        }

        // The depth reduction methods of the color definition dialog (ticket 031): a palette color of the map gets the
        // method of its name and OCAD id, the purple and the lower purple of the course map, which take the inks of the
        // purple of the map, get its method, and the other palette colors get none. The change can be undone.
        [TestMethod]
        public async Task CoursePurpleFromTheMapTakesTheDepthReductionMethodOfThePurpleOfTheMap()
        {
            Assert.IsTrue(await controller.LoadInitialFile(TestUtil.GetTestFile("courseprinting\\Lord Hill Feb 2024 - Final.ppen"), true), ui.output.ToString());
            CourseAppearance appearance = (CourseAppearance)controller.GetCourseAppearance().Clone();
            appearance.useDefaultPurple = true;
            appearance.purpleColorBlend = PurpleColorBlend.UpperLowerPurple;
            appearance.mapLayerForLowerPurple = controller.GetDefaultLowerPurpleLayer();
            controller.SetCourseAppearance(appearance);
            MapDisplay mapDisplay = controller.MapDisplay;
            mapDisplay.LowerPurpleMapLayer = controller.LowerPurpleMapLayer;
            mapDisplay.SetCourse(CourseOutputPages.CreateCourseLayout(controller.GetEventDB(), ui.symbolDB, mapDisplay, controller.GetCourseAppearance(), Designator(), false));

            SymColor mapPurple = FindPurple.GetMapPurpleColor(mapDisplay, controller.GetCourseAppearance());
            Assert.IsNotNull(mapPurple, "the purple of the map");
            DepthReductionMethod lines = ThresholdMethod.AmScreen("Lines", 150, 45, SpotFunction.Euclidean);
            controller.SetDepthReductionMethods(new DepthReductionMethods(new[] { new PaletteColorMethod(mapPurple.Name, mapPurple.OcadId, lines) }, null));
            IDepthReductionMethodSource source = mapDisplay.GetDepthReductionMethodSource(controller.GetDepthReductionMethods());

            foreach (SymColor color in mapDisplay.GetMapColors()) {
                bool isPurple = color.Name == mapPurple.Name && color.OcadId == mapPurple.OcadId;
                Assert.AreSame(isPurple ? lines : null, source.GetMethodOfPaletteColor(color), "the palette color " + color.Name + " of the map");
            }
            int coursePurples = 0;
            foreach (SymColor color in ColorsOf(CourseMap(mapDisplay.PaletteStack))) {
                bool isPurple = color.Name == NormalCourseAppearance.courseColorName || color.Name == NormalCourseAppearance.lowerPurpleColorName;
                Assert.AreSame(isPurple ? lines : null, source.GetMethodOfPaletteColor(color), "the palette color " + color.Name + " of the course map");
                if (isPurple)
                    ++coursePurples;
            }
            Assert.AreEqual(2, coursePurples, "the purple and the lower purple of the course map");

            controller.Undo();
            Assert.IsTrue(controller.GetDepthReductionMethods().IsEmpty, "the methods after the undo");
        }

        [DataTestMethod]
        [DataRow(PurpleColorBlend.None)]
        [DataRow(PurpleColorBlend.Blend)]
        public async Task CourseColorsThatDoNotOverprintEraseTheColorantsOfTheMapBelowThem(PurpleColorBlend blend)
        {
            // A white-out and a purple line of a course over the middle of the Mapper map of Lord Hill, drawn in the
            // rendering mode Colorants with the spot colorants of the map other than its purple. The palette colors of
            // the course map that do not overprint have the knockout, the white always and the purple in the purple
            // blending None, so they erase the colorants of the map below them. In Blend the purple overprints and
            // leaves them as they are. The purple of the courses comes from the map, so its colorant is the spot
            // colorant of the purple of the map, which the drawing hides.
            Assert.IsTrue(await controller.LoadInitialFile(TestUtil.GetTestFile("courseprinting\\Lord Hill Feb 2024 - Final.ppen"), true), ui.output.ToString());
            CourseAppearance appearance = (CourseAppearance)controller.GetCourseAppearance().Clone();
            appearance.useDefaultPurple = true;
            appearance.purpleColorBlend = blend;
            controller.SetCourseAppearance(appearance);
            appearance = controller.GetCourseAppearance();

            MapDisplay mapDisplay = controller.MapDisplay;
            mapDisplay.LowerPurpleMapLayer = null;
            mapDisplay.SetPrintArea(null);
            mapDisplay.MapIntensity = 1;
            mapDisplay.AntiAlias = false;
            mapDisplay.Drawing = new PresentationDrawing(MapPresentation.PlatePrinting, DrawingTarget.Raster);
            SymColor mapPurple = FindPurple.GetMapPurpleColor(mapDisplay, appearance);
            Assert.IsNotNull(mapPurple, "the purple of the map");
            mapDisplay.HiddenColorants = Colorant.ProcessColorants
                .Concat(mapPurple.GetInk(ColoringTechnique.PlatePrinting).Components.Select(component => component.Colorant)).ToList();

            RectangleF bounds = mapDisplay.MapBounds;
            RectangleF area = new RectangleF(bounds.Left + bounds.Width / 2 - SizeOfDrawing / 2, bounds.Top + bounds.Height / 2 - SizeOfDrawing / 2,
                                             SizeOfDrawing, SizeOfDrawing);
            RectangleF whiteOutArea = new RectangleF(area.Left + 5, area.Top + 5, 15, 40);
            PointF lineStart = new PointF(area.Left + 35, area.Top + 5), lineEnd = new PointF(area.Left + 35, area.Bottom - 5);

            short ocadId;
            float cyan, magenta, yellow, black;
            bool overprint;
            FindPurple.GetPurpleColor(mapDisplay, appearance, out ocadId, out cyan, out magenta, out yellow, out black, out overprint);
            Assert.AreEqual(blend == PurpleColorBlend.Blend, overprint, "the purple overprints");
            CourseLayout layout = new CourseLayout();
            layout.SetLayerColor(CourseLayer.MainCourse, ocadId, NormalCourseAppearance.courseColorName, cyan, magenta, yellow, black, overprint);
            FindPurple.SetPurpleInks(layout, mapDisplay, appearance);
            PointF[] corners = { new PointF(whiteOutArea.Left, whiteOutArea.Top), new PointF(whiteOutArea.Right, whiteOutArea.Top),
                                 new PointF(whiteOutArea.Right, whiteOutArea.Bottom), new PointF(whiteOutArea.Left, whiteOutArea.Bottom),
                                 new PointF(whiteOutArea.Left, whiteOutArea.Top) };
            CourseObj[] courseObjects = { new WhiteOutCourseObj(Id<Special>.None, 1, appearance, corners),
                                          new BoundaryCourseObj(Id<Special>.None, 1, appearance, new SymPath(new PointF[] { lineStart, lineEnd })) };
            foreach (CourseObj courseObject in courseObjects) {
                courseObject.layer = CourseLayer.MainCourse;
                layout.AddCourseObject(courseObject);
            }

            List<PointF> inWhiteOut = new List<PointF>();
            for (float x = whiteOutArea.Left + 1; x <= whiteOutArea.Right - 1; ++x) {
                for (float y = whiteOutArea.Top + 1; y <= whiteOutArea.Bottom - 1; ++y)
                    inWhiteOut.Add(new PointF(x, y));
            }
            List<PointF> onLine = new List<PointF>();
            for (float y = lineStart.Y + 1; y <= lineEnd.Y - 1; ++y)
                onLine.Add(new PointF(lineStart.X, y));

            mapDisplay.SetCourse(null);
            using (SKBitmap mapAlone = Draw(mapDisplay, area)) {
                mapDisplay.SetCourse(layout);
                using (SKBitmap withCourse = Draw(mapDisplay, area)) {
                    Assert.IsTrue(inWhiteOut.Any(point => !IsWhite(PixelAt(mapAlone, area, point))), "the map has spot colorants below the white-out");
                    Assert.IsTrue(onLine.Any(point => !IsWhite(PixelAt(mapAlone, area, point))), "the map has spot colorants below the line");
                    foreach (PointF point in inWhiteOut)
                        Assert.IsTrue(IsWhite(PixelAt(withCourse, area, point)), $"the white-out erases the colorants at {point}");
                    foreach (PointF point in onLine) {
                        SKColor drawn = PixelAt(withCourse, area, point), map = PixelAt(mapAlone, area, point);
                        if (overprint) {
                            Assert.AreEqual(map.Red, drawn.Red, 1, $"the purple keeps the colorants at {point}, red");
                            Assert.AreEqual(map.Green, drawn.Green, 1, $"the purple keeps the colorants at {point}, green");
                            Assert.AreEqual(map.Blue, drawn.Blue, 1, $"the purple keeps the colorants at {point}, blue");
                        }
                        else {
                            Assert.IsTrue(IsWhite(drawn), $"the purple erases the colorants at {point}");
                        }
                    }
                }
            }
        }

        // The size of the drawn area of the drawings of the tests, in millimeters, and the pixels to a millimeter.
        const float SizeOfDrawing = 50;
        const float PixelsToMillimeter = 8;

        // Draw an area of a map display on white, the area to the whole of a bitmap.
        // mapDisplay: the map display.
        // area: the area, in the coordinates of the map.
        static SKBitmap Draw(MapDisplay mapDisplay, RectangleF area)
        {
            int pixels = (int)(SizeOfDrawing * PixelsToMillimeter);
            SKBitmap bitmap = new SKBitmap(pixels, pixels);
            bitmap.Erase(SKColors.White);
            using (Matrix transform = new Matrix()) {
                transform.Translate(0, pixels);
                transform.Scale(PixelsToMillimeter, -PixelsToMillimeter);
                transform.Translate(-area.Left, -area.Top);
                mapDisplay.Draw(new Skia_Bitmap(bitmap), transform);
            }
            return bitmap;
        }

        // The pixel of a drawing of an area at a point of the map.
        // bitmap: the drawing.
        // area: the area of the drawing, in the coordinates of the map.
        // point: the point, in the coordinates of the map.
        static SKColor PixelAt(SKBitmap bitmap, RectangleF area, PointF point)
        {
            return bitmap.GetPixel((int)((point.X - area.Left) * PixelsToMillimeter), (int)(bitmap.Height - (point.Y - area.Top) * PixelsToMillimeter));
        }

        // Whether a pixel is white, to one step in each component.
        static bool IsWhite(SKColor pixel)
        {
            return pixel.Red >= 254 && pixel.Green >= 254 && pixel.Blue >= 254;
        }

        async Task<MapDisplay> LoadEventAsync(PurpleColorBlend blend)
        {
            Assert.IsTrue(await controller.LoadInitialFile(TestUtil.GetTestFile("courseprinting\\Lord Hill Feb 2024 - Final.ppen"), true), ui.output.ToString());
            Assert.AreEqual(MapType.OCAD, controller.MapDisplay.MapType, "the background map loads");

            CourseAppearance appearance = (CourseAppearance)controller.GetCourseAppearance().Clone();
            appearance.purpleColorBlend = blend;
            appearance.mapLayerForLowerPurple = controller.GetDefaultLowerPurpleLayer();
            controller.SetCourseAppearance(appearance);

            MapDisplay mapDisplay = controller.MapDisplay;
            mapDisplay.LowerPurpleMapLayer = controller.LowerPurpleMapLayer;
            mapDisplay.SetCourse(CourseOutputPages.CreateCourseLayout(controller.GetEventDB(), ui.symbolDB, mapDisplay, controller.GetCourseAppearance(), Designator(), false));
            return mapDisplay;
        }

        // The designator of a course of the event, by its place in the sorted courses.
        // index: the place, from 0.
        CourseDesignator Designator(int index = 0)
        {
            return new CourseDesignator(QueryEvent.SortedCourseIds(controller.GetEventDB(), false)[index]);
        }

        // The slices of the layers of a map display, from the bottom up.
        static PaletteStackSlice[] AllSlices(MapDisplay mapDisplay)
        {
            return new PaletteStackSlice[] {
                mapDisplay.GetSlice(MapDisplayLayer.MapBelowCourse), mapDisplay.GetSlice(MapDisplayLayer.CourseLower),
                mapDisplay.GetSlice(MapDisplayLayer.MapAboveCourse), mapDisplay.GetSlice(MapDisplayLayer.CourseUpper),
            };
        }

        // The background map of a stack: the map of its first entry.
        static Map BackgroundMap(PaletteStack stack)
        {
            return RootOf(stack.Entries[0].Map).Map;
        }

        // The course map of a stack: the map of its last entry.
        static Map CourseMap(PaletteStack stack)
        {
            return RootOf(stack.Entries[stack.Entries.Count - 1].Map).Map;
        }

        // The map of a stack that is no template, of which a map of the stack is or is a template.
        static PaletteStackMap RootOf(PaletteStackMap stackMap)
        {
            while (stackMap.TemplateOf != null)
                stackMap = stackMap.TemplateOf;
            return stackMap;
        }

        // The settings of a map of a stack.
        static PaletteStackMapSettings SettingsOf(PaletteStack stack, Map map)
        {
            return stack.Entries.First(entry => entry.Map.Map == map && entry.Map.TemplateOf == null).Map.Settings;
        }

        // The palette colors of a map, in its palette order.
        static List<SymColor> ColorsOf(Map map)
        {
            using (map.Read())
                return map.AllColors.ToList();
        }

        // The palette colors of entries of a stack, in their order.
        static List<SymColor> PaletteColors(IEnumerable<PaletteStackEntry> entries)
        {
            return entries.Where(entry => entry.Kind == PaletteStackEntryKind.PaletteColor).Select(entry => entry.Color).ToList();
        }

        // Assert that the entries of a layer are a part of one map: with its bottom, its templates below its palette colors
        // and its image layer, then the palette colors of the map in the part, and with its top, its layout layer and the
        // templates above its palette colors.
        // entries: the entries of the layer.
        // map: the map.
        // colors: the palette colors of the map in the part, in their order.
        // withBottom: whether the part holds the bottom of the map.
        // withTop: whether the part holds the top of the map.
        // what: what the layer is.
        static void AssertPart(IReadOnlyList<PaletteStackEntry> entries, Map map, List<SymColor> colors, bool withBottom, bool withTop, string what)
        {
            List<PaletteStackEntry> own = entries.Where(entry => entry.Map.TemplateOf == null).ToList();
            Assert.IsTrue(entries.All(entry => RootOf(entry.Map).Map == map), $"{what}: the entries are of the map and its templates");
            Assert.IsTrue(entries.Where(entry => entry.Map.TemplateOf != null || entry.Kind == PaletteStackEntryKind.Template).All(entry => withBottom || withTop),
                          $"{what}: the templates are at the bottom or the top of the map");

            List<PaletteStackEntry> expected = new List<PaletteStackEntry>();
            int index = 0;
            if (withBottom) {
                while (index < own.Count && own[index].Kind == PaletteStackEntryKind.Template)
                    ++index;
                Assert.AreEqual(PaletteStackEntryKind.ImageLayer, own[index].Kind, $"{what}: the image layer");
                ++index;
            }
            CollectionAssert.AreEqual(colors, PaletteColors(own.Skip(index).Take(colors.Count)), $"{what}: the palette colors");
            index += colors.Count;
            if (withTop) {
                Assert.AreEqual(PaletteStackEntryKind.LayoutLayer, own[index].Kind, $"{what}: the layout layer");
                ++index;
                Assert.IsTrue(own.Skip(index).All(entry => entry.Kind == PaletteStackEntryKind.Template), $"{what}: the templates above");
            }
            else {
                Assert.AreEqual(own.Count, index, $"{what}: the end of the part");
            }
        }
    }
}
#endif
