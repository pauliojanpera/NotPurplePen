using System;
using System.Collections.Generic;
using System.Drawing;
using NUnit.Framework;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;

namespace Map_Skia.Tests
{
    // The rendering mode Inks of pass 2 and the Skia encoding (ticket NPP-047): the ink separations that it makes with
    // process inks and with spot inks, the blend modes of the palette colors in the blending color space of each ink, the
    // knockout, what is drawn beside the palette stack, and the drawing with only the process inks. A test reads the ink
    // separation of one ink from a drawing that shows that ink alone. The plain conversion of the colors (SkiaColorConverter)
    // tints the share s of cyan as the red 1 − s, and of black, the appearance of each spot ink of these tests, as the gray
    // 1 − s. Each test makes its map.
    [TestFixture]
    public class RenderingModeTests
    {
        // A pixel is a tenth of a millimeter, and the squares of the tests are 4 mm across, so a point 1 mm inside a
        // square is in the square and far from its antialiased edge.
        const float PixelSize = 0.1F;
        static readonly RectangleF Area = new RectangleF(0, 0, 20, 10);

        // One step of a byte, in which a share that the drawing rounds can differ.
        const float ShareTolerance = 1.5F / 255;

        // The spot inks of the tests, whose appearances are black.
        static readonly Ink SpotA = new Ink("Spot A", CmykColor.FromCmyk(0, 0, 0, 1), null);
        static readonly Ink SpotB = new Ink("Spot B", CmykColor.FromCmyk(0, 0, 0, 1), null);

        [Test]
        public void MissingShareLeavesTheInkSeparation()
        {
            // A spot color over cyan leaves cyan, and a process color over a spot ink leaves the spot ink: neither has a
            // share of the other ink.
            Map map = CreateMap();
            using (map.Write()) {
                AddArea(map, AddProcessColor(map, "Cyan 60", 0.6F, 0, 0, 0), 0, 0);
                AddArea(map, AddSpotColor(map, "Spot A 100", new InkComponent(SpotA, 1)), 2, 0);
                AddArea(map, AddSpotColor(map, "Spot B 50", new InkComponent(SpotB, 0.5F)), 10, 0);
                AddArea(map, AddProcessColor(map, "Magenta 100", 0, 1, 0, 0), 12, 0);
            }

            Assert.AreEqual(0.6F, Share(map, Ink.Cyan, 3, 1), ShareTolerance, "cyan under the spot color");
            Assert.AreEqual(1, Share(map, SpotA, 3, 1), ShareTolerance, "the spot ink A over cyan");
            Assert.AreEqual(0.5F, Share(map, SpotB, 13, 1), ShareTolerance, "the spot ink B under the process color");
            Assert.AreEqual(1, Share(map, Ink.Magenta, 13, 1), ShareTolerance, "magenta over the spot ink B");
        }

        [Test]
        public void NormalShareZeroErasesTheInkSeparation()
        {
            // A process color of magenta alone has cyan 0, and a spot color with the share 0 of the spot ink A erases it.
            Map map = CreateMap();
            using (map.Write()) {
                AddArea(map, AddProcessColor(map, "Cyan 60", 0.6F, 0, 0, 0), 0, 0);
                AddArea(map, AddProcessColor(map, "Magenta 100", 0, 1, 0, 0), 2, 0);
                AddArea(map, AddSpotColor(map, "Spot A 50", new InkComponent(SpotA, 0.5F)), 10, 0);
                AddArea(map, AddSpotColor(map, "Spot A 0", new InkComponent(SpotA, 0), new InkComponent(SpotB, 0.3F)), 12, 0);
            }

            Assert.AreEqual(0.6F, Share(map, Ink.Cyan, 1, 1), ShareTolerance, "cyan alone");
            Assert.AreEqual(0, Share(map, Ink.Cyan, 3, 1), ShareTolerance, "cyan under magenta");
            Assert.AreEqual(0.5F, Share(map, SpotA, 11, 1), ShareTolerance, "the spot ink A alone");
            Assert.AreEqual(0, Share(map, SpotA, 13, 1), ShareTolerance, "the spot ink A under its share 0");
        }

        [Test]
        public void DarkenTakesTheLargerShareOfEachInk()
        {
            // Darken over a larger share keeps it, and over a smaller share takes its own.
            Map map = CreateMap();
            using (map.Write()) {
                AddArea(map, AddProcessColor(map, "Cyan 30 magenta 70", 0.3F, 0.7F, 0, 0), 0, 0);
                AddArea(map, AddProcessColor(map, "Cyan 60 magenta 40 Darken", 0.6F, 0.4F, 0, 0, ColorBlendMode.Darken), 2, 0);
                AddArea(map, AddSpotColor(map, "Spot A 30 B 70", new InkComponent(SpotA, 0.3F), new InkComponent(SpotB, 0.7F)), 10, 0);
                AddArea(map, AddSpotColor(map, "Spot A 60 B 40 Darken", ColorBlendMode.Darken, new InkComponent(SpotA, 0.6F), new InkComponent(SpotB, 0.4F)), 12, 0);
            }

            Assert.AreEqual(0.6F, Share(map, Ink.Cyan, 3, 1), ShareTolerance, "cyan");
            Assert.AreEqual(0.7F, Share(map, Ink.Magenta, 3, 1), ShareTolerance, "magenta");
            Assert.AreEqual(0.6F, Share(map, SpotA, 13, 1), ShareTolerance, "the spot ink A");
            Assert.AreEqual(0.7F, Share(map, SpotB, 13, 1), ShareTolerance, "the spot ink B");
        }

        [Test]
        public void MultiplyTakesTheProductOfTheComplements()
        {
            // Multiply of the shares 0.5 and 0.4 gives 1 − 0.5 × 0.6 = 0.7.
            Map map = CreateMap();
            using (map.Write()) {
                AddArea(map, AddProcessColor(map, "Cyan 50", 0.5F, 0, 0, 0), 0, 0);
                AddArea(map, AddProcessColor(map, "Cyan 40 Multiply", 0.4F, 0, 0, 0, ColorBlendMode.Multiply), 2, 0);
                AddArea(map, AddSpotColor(map, "Spot A 50", new InkComponent(SpotA, 0.5F)), 10, 0);
                AddArea(map, AddSpotColor(map, "Spot A 40 Multiply", ColorBlendMode.Multiply, new InkComponent(SpotA, 0.4F)), 12, 0);
            }

            Assert.AreEqual(0.7F, Share(map, Ink.Cyan, 3, 1), ShareTolerance, "cyan");
            Assert.AreEqual(0.4F, Share(map, Ink.Cyan, 5, 1), ShareTolerance, "cyan of Multiply over the paper");
            Assert.AreEqual(0.7F, Share(map, SpotA, 13, 1), ShareTolerance, "the spot ink A");
        }

        [Test]
        public void OpacityAppliesOnceToTheGroupInEachInk()
        {
            // Two overlapping squares of one palette color with the opacity 0.5 give each ink half of its share once, also
            // where they overlap.
            Map map = CreateMap();
            using (map.Write()) {
                SymColor halfCyan = AddProcessColor(map, "Cyan 80 at 50 %", 0.8F, 0, 0, 0, ColorBlendMode.Normal, 0.5F);
                AreaSymDef symdef = AddArea(map, halfCyan, 0, 0);
                map.AddSymbol(new AreaSymbol(symdef, new SymPathWithHoles(CreateSquarePath(2, 0, 4), null), 0, new PointF()));
            }

            Assert.AreEqual(0.4F, Share(map, Ink.Cyan, 1, 1), ShareTolerance, "one square");
            Assert.AreEqual(0.4F, Share(map, Ink.Cyan, 3, 1), ShareTolerance, "the overlap");
        }

        [Test]
        public void SeparationsFollowTheSeparationsThatMapperExports()
        {
            // Mapper draws the ink separation of each ink in priority order: a mixture draws with its factors, the knockout
            // erases the inks that the palette color has no component for, and a later palette color replaces an earlier
            // one. A palette color without a spot definition is not in the separations of the spot inks.
            Map map = CreateMap();
            using (map.Write()) {
                SymColor a = AddSpotColor(map, "Spot A 100", new InkComponent(SpotA, 1));
                AddArea(map, a, 0, 0);
                AddArea(map, AddSpotColor(map, "Mixture A 40 B 60", new InkComponent(SpotA, 0.4F), new InkComponent(SpotB, 0.6F)), 0, 5);
                SymColor knockout = AddSpotColor(map, "Spot B 50 knockout", new InkComponent(SpotB, 0.5F));
                AddArea(map, knockout, 2, 0);
                AddArea(map, AddSpotColor(map, "Spot B 50 overprint", new InkComponent(SpotB, 0.5F)), 10, 0);
                AddArea(map, AddProcessColor(map, "Cyan 100", 1, 0, 0, 0), 14, 0);
                AreaSymDef underB = AddArea(map, a, 10, 0);
                map.AddSymbol(new AreaSymbol(underB, new SymPathWithHoles(CreateSquarePath(14, 0, 4), null), 0, new PointF()));
            }
            using (map.Read())
                Assert.IsTrue(new List<SymColor>(map.AllColors)[2].Knockout, "the knockout of the third palette color");

            Assert.AreEqual(1, Share(map, SpotA, 1, 1), ShareTolerance, "the spot ink A alone");
            Assert.AreEqual(0.4F, Share(map, SpotA, 1, 6), ShareTolerance, "the spot ink A of the mixture");
            Assert.AreEqual(0.6F, Share(map, SpotB, 1, 6), ShareTolerance, "the spot ink B of the mixture");
            Assert.AreEqual(0, Share(map, SpotA, 3, 1), ShareTolerance, "the spot ink A under the knockout");
            Assert.AreEqual(0.5F, Share(map, SpotB, 3, 1), ShareTolerance, "the spot ink B of the knockout");
            Assert.AreEqual(1, Share(map, SpotA, 11, 1), ShareTolerance, "the spot ink A above the overprint of B");
            Assert.AreEqual(1, Share(map, SpotA, 15, 1), ShareTolerance, "the spot ink A above cyan");
            Assert.AreEqual(0, Share(map, SpotB, 15, 1), ShareTolerance, "the spot ink B under cyan, which has no spot definition");
        }

        [Test]
        public void HiddenInkIsNotMultipliedIntoTheImage()
        {
            // With cyan hidden, a green of cyan and yellow shows yellow alone.
            Map map = CreateMap();
            using (map.Write())
                AddArea(map, AddProcessColor(map, "Green", 0.76F, 0, 0.91F, 0), 0, 0);

            RenderOptions options = CreateOptions(new Ink[] { Ink.Magenta, Ink.Yellow, Ink.Black });
            SKColor pixel = Draw(map, options).At(1, 1);
            Assert.AreEqual(255, pixel.Red, 1, "red, without cyan");
            Assert.AreEqual(255, pixel.Green, 1, "green");
            Assert.AreEqual(Math.Round(255 * (1 - 0.91)), pixel.Blue, 1, "blue, with yellow");
        }

        [Test]
        public void PaletteColorOrderIsTheDefault()
        {
            Assert.AreEqual(RenderingMode.PaletteColorOrder, new RenderOptions().renderingMode);
        }

        [Test]
        public void ProcessColorLooksAsInPaletteColorOrder()
        {
            // The shares of the process inks of a pixel are converted together, so a palette color of the process inks has
            // the color that the conversion gives it in the palette color order: here the plain conversion, in which black
            // adds to cyan, magenta and yellow, 1 − (s + k), and does not multiply.
            Map map = CreateMap();
            using (map.Write()) {
                AddArea(map, AddProcessColor(map, "Purple", 0.35F, 0.85F, 0, 0), 0, 0);
                AddArea(map, AddProcessColor(map, "Brown", 0, 0.56F, 1, 0.18F), 10, 0);
            }

            RenderOptions inks = CreateOptions(null);
            RenderOptions paletteColorOrder = CreateOptions(null);
            paletteColorOrder.renderingMode = RenderingMode.PaletteColorOrder;
            Rendering byInks = Draw(map, inks), byPaletteColorOrder = Draw(map, paletteColorOrder);
            AssertPixel(byPaletteColorOrder.At(1, 1), byInks.At(1, 1), "purple");
            AssertPixel(byPaletteColorOrder.At(11, 1), byInks.At(11, 1), "brown");
            AssertPixel(new SKColor(209, 66, 0), byInks.At(11, 1), "brown, 1 − (0.56 + 0.18) in green");
        }

        [Test]
        public void WhatIsBesideThePaletteStackCoversTheInksBelowIt()
        {
            // The layout layer, above the palette colors, covers cyan: its gray shows as it is. Magenta, above the image
            // layer, multiplies into the gray of the image layer.
            Map map = CreateMap();
            using (map.Write()) {
                AddArea(map, AddProcessColor(map, "Cyan 100", 1, 0, 0, 0), 0, 0);
                AddArea(map, AddProcessColor(map, "Magenta 100", 0, 1, 0, 0), 12, 0);
                map.AddSymbol(new ImageAreaSymbol(map.GetLayoutSymDef(), new SymPathWithHoles(CreateSquarePath(2, 0, 4), null), CmykColor.FromCmyk(0, 0, 0, 0.5F), true, 0));
                map.AddSymbol(new ImageAreaSymbol(map.GetImageSymDef(), new SymPathWithHoles(CreateSquarePath(10, 0, 4), null), CmykColor.FromCmyk(0, 0, 0, 0.5F), true, 0));
            }

            Rendering rendering = Draw(map, CreateOptions(null));
            AssertPixel(new SKColor(0, 255, 255), rendering.At(1, 1), "cyan alone");
            AssertPixel(new SKColor(128, 128, 128), rendering.At(3, 1), "the layout layer over cyan");
            AssertPixel(new SKColor(128, 0, 128), rendering.At(13, 1), "magenta over the image layer");
        }

        [Test]
        public void OnlyTheProcessInksGiveWhatIsBesideTheStackAsComplementsOfCyanMagentaYellow()
        {
            // With only the process inks, a gray of the layout layer gives cyan, magenta and yellow the complements of its
            // red, green and blue, and erases the black below it. A spot color is the process inks of its CMYK value.
            Map map = CreateMap();
            using (map.Write()) {
                AddArea(map, AddProcessColor(map, "Black 100", 0, 0, 0, 1), 0, 0);
                AddArea(map, AddSpotColor(map, "Spot A 100 as yellow", new InkComponent(SpotA, 1)), 10, 0);
                map.AddSymbol(new ImageAreaSymbol(map.GetLayoutSymDef(), new SymPathWithHoles(CreateSquarePath(2, 0, 4), null), CmykColor.FromCmyk(0, 0, 0, 0.5F), true, 0));
            }
            using (map.Write()) {
                SymColor spot = new List<SymColor>(map.AllColors)[1];
                map.ChangeColorAtIndex(1, spot.Name, spot.OcadId, 0, 0, 1, 0, false);
            }

            RenderOptions cyanMagentaYellow = CreateOptions(new Ink[] { Ink.Cyan, Ink.Magenta, Ink.Yellow });
            cyanMagentaYellow.processInksOnly = true;
            RenderOptions black = CreateOptions(new Ink[] { Ink.Black });
            black.processInksOnly = true;

            AssertPixel(new SKColor(128, 128, 128), Draw(map, cyanMagentaYellow).At(3, 1), "cyan, magenta and yellow of the gray");
            AssertPixel(new SKColor(255, 255, 255), Draw(map, black).At(3, 1), "black under the gray");
            AssertPixel(new SKColor(0, 0, 0), Draw(map, black).At(1, 1), "black alone");
            AssertPixel(new SKColor(255, 255, 0), Draw(map, cyanMagentaYellow).At(11, 1), "the spot color as yellow");
        }

        [Test]
        public void SlicesOfOneCompositionShareTheInks()
        {
            // The purple of a course map, with Darken, over the green of the map below it in another slice of the stack:
            // within one composition, each ink takes the larger share, C76 M85 Y91.
            Map map = CreateMap(), courseMap = CreateMap();
            using (map.Write())
                AddArea(map, AddProcessColor(map, "Green", 0.76F, 0, 0.91F, 0), 0, 0);
            using (courseMap.Write())
                AddArea(courseMap, AddProcessColor(courseMap, "Purple", 0.35F, 0.85F, 0, 0, ColorBlendMode.Darken), 2, 0);

            PaletteStack.Builder builder = new PaletteStack.Builder();
            PaletteStackSlice below, above;
            using (map.Read())
                below = builder.AddPart(new PaletteStackMap(map, PaletteStackMapSettings.Unchanged), true, map.AllColors, true);
            using (courseMap.Read())
                above = builder.AddPart(new PaletteStackMap(courseMap, PaletteStackMapSettings.Unchanged), true, courseMap.AllColors, true);
            PaletteStack stack = builder.ToStack();

            foreach ((Ink ink, float share) in new[] { (Ink.Cyan, 0.76F), (Ink.Magenta, 0.85F), (Ink.Yellow, 0.91F) }) {
                RenderOptions options = CreateOptions(new Ink[] { ink });
                Rendering rendering = Rendering.Of(Area, PixelSize, target => {
                    target.PushAntiAliasing(true);
                    InkComposition.Begin(target, options);
                    using (map.Read())
                        stack.Draw(target, below, Area, options, null);
                    using (courseMap.Read())
                        stack.Draw(target, above, Area, options, null);
                    InkComposition.End(target, options, true);
                    target.PopAntiAliasing();
                });
                SKColor pixel = rendering.At(3, 1);
                byte lightness = (ink == Ink.Magenta) ? pixel.Green : (ink == Ink.Yellow) ? pixel.Blue : pixel.Red;
                Assert.AreEqual(share, 1 - lightness / 255F, ShareTolerance, ink.Name);
            }
        }

        [Test]
        public void DeferredDrawingComposesTheInksAtThePlayback()
        {
            // A recording of a drawing by inks, played back on Skia, draws as the drawing on Skia: the palette colors and
            // what is beside the stack are composed at the playback.
            Map map = CreateMap();
            using (map.Write()) {
                AddArea(map, AddProcessColor(map, "Green", 0.76F, 0, 0.91F, 0), 0, 0);
                AddArea(map, AddProcessColor(map, "Purple Darken", 0.35F, 0.85F, 0, 0, ColorBlendMode.Darken), 2, 0);
                map.AddSymbol(new ImageAreaSymbol(map.GetLayoutSymDef(), new SymPathWithHoles(CreateSquarePath(4, 0, 4), null), CmykColor.FromCmyk(0, 0, 0, 0.5F), true, 0));
            }

            RenderOptions options = CreateOptions(null);
            Rendering direct = Draw(map, options);
            Rendering played;
            using (RecordingGraphicsTarget recorder = new RecordingGraphicsTarget(new SkiaBitmapGraphicsLoader())) {
                recorder.PushAntiAliasing(true);
                using (map.Read())
                    map.Draw(recorder, Area, options, null);
                recorder.PopAntiAliasing();
                recorder.EndRecording();
                played = Rendering.Of(Area, PixelSize, target => recorder.Playback(target));
            }

            foreach (PointF point in new[] { new PointF(1, 1), new PointF(3, 1), new PointF(5, 1), new PointF(7, 1), new PointF(15, 5) })
                AssertPixel(direct.At(point.X, point.Y), played.At(point.X, point.Y), point.ToString());
        }

        // The share of an ink at a point of a map: the drawing of the map by inks with that ink alone, whose pixel is the
        // tint of the share, 1 − s in red for cyan, in green for magenta, in blue for yellow and in gray for black and the
        // spot inks of the tests.
        // map: the map.
        // ink: the ink.
        // x, y: the point, in the coordinates of the map.
        static float Share(Map map, Ink ink, float x, float y)
        {
            SKColor pixel = Draw(map, CreateOptions(new Ink[] { ink })).At(x, y);
            byte lightness = (ink == Ink.Magenta) ? pixel.Green : (ink == Ink.Yellow) ? pixel.Blue : pixel.Red;
            return 1 - lightness / 255F;
        }

        // Assert that a pixel has a color, to one step in each component.
        // expected: the color.
        // actual: the pixel.
        // message: what the pixel is.
        static void AssertPixel(SKColor expected, SKColor actual, string message)
        {
            Assert.AreEqual(expected.Red, actual.Red, 1, "{0}, red", message);
            Assert.AreEqual(expected.Green, actual.Green, 1, "{0}, green", message);
            Assert.AreEqual(expected.Blue, actual.Blue, 1, "{0}, blue", message);
        }

        // The render options of a drawing by inks, with the visible inks.
        // visibleInks: the visible inks, or null for all.
        static RenderOptions CreateOptions(ICollection<Ink> visibleInks)
        {
            return new RenderOptions() {
                minResolution = PixelSize,
                usePatternBitmaps = true,
                renderTemplates = RenderTemplateOption.MapAndTemplates,
                overprintMode = OverprintMode.ByPaletteColor,
                renderingMode = RenderingMode.Inks,
                visibleInks = visibleInks,
            };
        }

        // Draw the area of the tests of a map with Skia on white, antialiased.
        static Rendering Draw(Map map, RenderOptions options)
        {
            return Rendering.Of(Area, PixelSize, target => {
                target.PushAntiAliasing(true);
                using (map.Read())
                    map.Draw(target, Area, options, null);
                target.PopAntiAliasing();
            });
        }

        // An empty map that measures text with Skia, with the spot inks of the tests.
        static Map CreateMap()
        {
            Map map = new Map(new Skia_TextMetrics(), null);
            using (map.Write()) {
                map.AddSpotInk(SpotA);
                map.AddSpotInk(SpotB);
            }
            return map;
        }

        // Add a palette color without a spot definition on top of a map.
        static SymColor AddProcessColor(Map map, string name, float cyan, float magenta, float yellow, float black,
                                        ColorBlendMode blendMode = ColorBlendMode.Normal, float opacity = 1)
        {
            SymColor color = new SymColor(name, (short)(map.AllColors.Count + 1), cyan, magenta, yellow, black, false);
            color.BlendMode = blendMode;
            color.Opacity = opacity;
            return map.AddColor(color);
        }

        // Add a palette color of spot inks on top of a map, with the knockout when its name says so.
        static SymColor AddSpotColor(Map map, string name, params InkComponent[] components)
        {
            return AddSpotColor(map, name, ColorBlendMode.Normal, components);
        }

        // Add a palette color of spot inks with a blend mode on top of a map, with the knockout when its name says so.
        static SymColor AddSpotColor(Map map, string name, ColorBlendMode blendMode, params InkComponent[] components)
        {
            SymColor color = new SymColor(name, (short)(map.AllColors.Count + 1), 0, 0, 0, 1, false);
            color.SetSpotComposition(components);
            color.BlendMode = blendMode;
            color.Knockout = name.Contains("knockout");
            return map.AddColor(color);
        }

        // Add an area symbol definition of a fill without a border, and a square of 4 mm of it at a corner, to a map.
        static AreaSymDef AddArea(Map map, SymColor color, float left, float bottom)
        {
            AreaSymDef symdef = new AreaSymDef(color.Name, (map.AllSymdefs.Count + 1).ToString(), color, null);
            map.AddSymdef(symdef);
            map.AddSymbol(new AreaSymbol(symdef, new SymPathWithHoles(CreateSquarePath(left, bottom, 4), null), 0, new PointF()));
            return symdef;
        }

        // The closed path of a square.
        static SymPath CreateSquarePath(float left, float bottom, float size)
        {
            return new SymPath(new PointF[] {
                new PointF(left, bottom), new PointF(left + size, bottom), new PointF(left + size, bottom + size),
                new PointF(left, bottom + size), new PointF(left, bottom) });
        }

        // A rendering of an area of a map with Skia on white, the pixels of a bitmap whose Y axis points down.
        sealed class Rendering
        {
            private readonly RectangleF area;
            private readonly float pixelSize;
            private readonly int width;
            private readonly SKColor[] pixels;

            private Rendering(RectangleF area, float pixelSize, int width, SKColor[] pixels)
            {
                this.area = area;
                this.pixelSize = pixelSize;
                this.width = width;
                this.pixels = pixels;
            }

            // Make a rendering of an area with a drawing on a Skia bitmap.
            // area: the area of the map.
            // pixelSize: the size of a pixel, in the coordinates of the map.
            // draw: the drawing.
            public static Rendering Of(RectangleF area, float pixelSize, Action<IGraphicsTarget> draw)
            {
                int width = (int)Math.Round(area.Width / pixelSize), height = (int)Math.Round(area.Height / pixelSize);
                using (Skia_BitmapGraphicsTarget target = new Skia_BitmapGraphicsTarget(width, height, false, CmykColor.FromCmyk(0, 0, 0, 0), area, true)) {
                    draw(target);
                    using (Skia_Bitmap bitmap = (Skia_Bitmap)target.FinishBitmap())
                        return new Rendering(area, pixelSize, width, bitmap.Bitmap.Pixels);
                }
            }

            // The pixel at a point of the map.
            // x, y: the point, in the coordinates of the map.
            public SKColor At(float x, float y)
            {
                int column = (int)Math.Floor((x - area.Left) / pixelSize);
                int row = (int)Math.Floor((area.Bottom - y) / pixelSize);
                return pixels[row * width + column];
            }
        }
    }
}
