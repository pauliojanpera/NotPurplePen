using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using NUnit.Framework;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;
using static RenderingTestCases.ColorSquaresMap;

namespace Map_Skia.Tests
{
    // The rendering mode Colorants of pass 2 and the Skia encoding (ticket NPP-047): the colorant separations that it
    // makes with process colorants and with spot colorants, the blend modes of the palette colors in the blending color
    // space of each colorant, the knockout, what is drawn beside the palette stack, and the drawing with only the
    // process colorants. A test reads the colorant separation of one colorant from a drawing that shows that colorant
    // alone. The conversion of the display (DisplayColorConverter) tints the share s of cyan as the red 1 − s, and of
    // black, the appearance of each spot colorant of these tests, as the gray 1 − s. Each test makes its map.
    [TestFixture]
    public class RenderingModeTests
    {
        // A pixel is a tenth of a millimeter, and the squares of the tests are 4 mm across, so a point 1 mm inside a
        // square is in the square and far from its antialiased edge.
        const float PixelSize = 0.1F;
        static readonly RectangleF Area = new RectangleF(0, 0, 20, 10);

        // One step of a byte, in which a share that the drawing rounds can differ.
        const float ShareTolerance = 1.5F / 255;

        [Test]
        public void MissingShareLeavesTheColorantSeparation()
        {
            // A spot color over cyan leaves cyan, and a process color over a spot colorant leaves the spot colorant:
            // neither has a share of the other colorant.
            Map map = CreateMap();
            using (map.Write()) {
                AddArea(map, AddProcessColor(map, "Cyan 60", 0.6F, 0, 0, 0), 0, 0);
                AddArea(map, AddSpotColor(map, "Spot A 100", new InkComponent(SpotA, 1)), 2, 0);
                AddArea(map, AddSpotColor(map, "Spot B 50", new InkComponent(SpotB, 0.5F)), 10, 0);
                AddArea(map, AddProcessColor(map, "Magenta 100", 0, 1, 0, 0), 12, 0);
            }

            Assert.AreEqual(0.6F, Share(map, Colorant.Cyan, 3, 1), ShareTolerance, "cyan under the spot color");
            Assert.AreEqual(1, Share(map, SpotA, 3, 1), ShareTolerance, "the spot colorant A over cyan");
            Assert.AreEqual(0.5F, Share(map, SpotB, 13, 1), ShareTolerance, "the spot colorant B under the process color");
            Assert.AreEqual(1, Share(map, Colorant.Magenta, 13, 1), ShareTolerance, "magenta over the spot colorant B");
        }

        [Test]
        public void NormalShareZeroErasesTheColorantSeparation()
        {
            // A process color of magenta alone has cyan 0, and a spot color with the share 0 of the spot colorant A
            // erases it.
            Map map = CreateMap();
            using (map.Write()) {
                AddArea(map, AddProcessColor(map, "Cyan 60", 0.6F, 0, 0, 0), 0, 0);
                AddArea(map, AddProcessColor(map, "Magenta 100", 0, 1, 0, 0), 2, 0);
                AddArea(map, AddSpotColor(map, "Spot A 50", new InkComponent(SpotA, 0.5F)), 10, 0);
                AddArea(map, AddSpotColor(map, "Spot A 0", new InkComponent(SpotA, 0), new InkComponent(SpotB, 0.3F)), 12, 0);
            }

            Assert.AreEqual(0.6F, Share(map, Colorant.Cyan, 1, 1), ShareTolerance, "cyan alone");
            Assert.AreEqual(0, Share(map, Colorant.Cyan, 3, 1), ShareTolerance, "cyan under magenta");
            Assert.AreEqual(0.5F, Share(map, SpotA, 11, 1), ShareTolerance, "the spot colorant A alone");
            Assert.AreEqual(0, Share(map, SpotA, 13, 1), ShareTolerance, "the spot colorant A under its share 0");
        }

        [Test]
        public void DarkenTakesTheLargerShareOfEachColorant()
        {
            // Darken over a larger share keeps it, and over a smaller share takes its own.
            Map map = CreateMap();
            using (map.Write()) {
                AddArea(map, AddProcessColor(map, "Cyan 30 magenta 70", 0.3F, 0.7F, 0, 0), 0, 0);
                AddArea(map, AddProcessColor(map, "Cyan 60 magenta 40 Darken", 0.6F, 0.4F, 0, 0, ColorBlendMode.Darken), 2, 0);
                AddArea(map, AddSpotColor(map, "Spot A 30 B 70", new InkComponent(SpotA, 0.3F), new InkComponent(SpotB, 0.7F)), 10, 0);
                AddArea(map, AddSpotColor(map, "Spot A 60 B 40 Darken", ColorBlendMode.Darken, new InkComponent(SpotA, 0.6F), new InkComponent(SpotB, 0.4F)), 12, 0);
            }

            Assert.AreEqual(0.6F, Share(map, Colorant.Cyan, 3, 1), ShareTolerance, "cyan");
            Assert.AreEqual(0.7F, Share(map, Colorant.Magenta, 3, 1), ShareTolerance, "magenta");
            Assert.AreEqual(0.6F, Share(map, SpotA, 13, 1), ShareTolerance, "the spot colorant A");
            Assert.AreEqual(0.7F, Share(map, SpotB, 13, 1), ShareTolerance, "the spot colorant B");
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

            Assert.AreEqual(0.7F, Share(map, Colorant.Cyan, 3, 1), ShareTolerance, "cyan");
            Assert.AreEqual(0.4F, Share(map, Colorant.Cyan, 5, 1), ShareTolerance, "cyan of Multiply over the paper");
            Assert.AreEqual(0.7F, Share(map, SpotA, 13, 1), ShareTolerance, "the spot colorant A");
        }

        [Test]
        public void PaletteColorOrderDrawsTheInkOfTheDisplayAsItIs()
        {
            // Three palette colors with the CMYK value of a green: an ink of the display that is given, one that is derived from the
            // CMYK value, and one that is derived from two spot colorants (SymColor.GetDisplayInk).
            Colorant brown = new Colorant("Brown", CmykColor.FromCmyk(0, 0.56F, 1, 0.18F), null), green = new Colorant("Green", CmykColor.FromCmyk(0.76F, 0, 0.91F, 0), null);
            SymColor given = new SymColor("Given", 1, 0.76F, 0, 0.91F, 0, false), fromPlates = new SymColor("Brown 50 green 30", 2, 0.76F, 0, 0.91F, 0, false);
            given.SetInk(Ink.FromRgb("Given", 0.1F, 0.6F, 0.2F));
            fromPlates.SetSpotComposition(new InkComponent[] { new InkComponent(brown, 0.5F), new InkComponent(green, 0.3F) });
            fromPlates.DeriveInk(ColoringTechnique.Display, ColoringTechnique.PlatePrinting);
            Map map = CreateMap();
            using (map.Write()) {
                map.AddSpotColorant(brown);
                map.AddSpotColorant(green);
                AddArea(map, map.AddColor(given), 0, 0);
                AddArea(map, map.AddColor(fromPlates), 5, 0);
                AddArea(map, AddProcessColor(map, "From the CMYK value", 0.76F, 0, 0.91F, 0), 10, 0);
            }

            // The conversion of the drawing has no effect on the inks. At half the intensity, they are halfway to white.
            IColorConverter converter = new SquaringColorConverter();
            AssertColors(Draw(map, new RenderOptions(), true, converter, 1), new SKColor(26, 153, 51), new SKColor(179, 174, 93), new SKColor(61, 255, 23));
            AssertColors(Draw(map, new RenderOptions(), true, converter, 0.5F), new SKColor(140, 204, 153), new SKColor(217, 214, 174), new SKColor(158, 255, 139));

            // Laser printing in the palette color order draws the CMYK values, as the reader of a PDF in CMYK shows them.
            SKColor converted = new SKColor(61 * 61 / 255, 255, 23 * 23 / 255);
            AssertColors(Draw(map, new RenderOptions { inkSource = InksOfMaps.LaserPrinting }, true, converter, 1), converted, converted, converted);

            void AssertColors(Rendering rendering, SKColor givenInk, SKColor inkFromPlates, SKColor inkFromCmyk)
            {
                Assert.AreEqual(givenInk, rendering.At(1, 1), "the given ink");
                Assert.AreEqual(inkFromPlates, rendering.At(6, 1), "the ink from the spot colorants");
                Assert.AreEqual(inkFromCmyk, rendering.At(11, 1), "the ink from the CMYK value");
            }
        }

        [Test]
        public void OpacityAppliesOnceToTheGroupInEachColorant()
        {
            // Two overlapping squares of one palette color with the opacity 0.5 give each colorant half of its share
            // once, also where they overlap.
            Map map = CreateMap();
            using (map.Write()) {
                SymColor halfCyan = AddProcessColor(map, "Cyan 80 at 50 %", 0.8F, 0, 0, 0, ColorBlendMode.Normal, 0.5F);
                AreaSymDef symdef = AddArea(map, halfCyan, 0, 0);
                map.AddSymbol(new AreaSymbol(symdef, new SymPathWithHoles(CreateSquarePath(2, 0, 4), null), 0, new PointF()));
            }

            Assert.AreEqual(0.4F, Share(map, Colorant.Cyan, 1, 1), ShareTolerance, "one square");
            Assert.AreEqual(0.4F, Share(map, Colorant.Cyan, 3, 1), ShareTolerance, "the overlap");
        }

        [Test]
        public void SeparationsFollowTheSeparationsThatMapperExports()
        {
            // Mapper draws the colorant separation of each colorant in priority order: a mixture draws with its
            // factors, the knockout erases the colorants that the palette color has no component for, and a later
            // palette color replaces an earlier one. A palette color without a spot definition is not in the
            // separations of the spot colorants.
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

            Assert.AreEqual(1, Share(map, SpotA, 1, 1), ShareTolerance, "the spot colorant A alone");
            Assert.AreEqual(0.4F, Share(map, SpotA, 1, 6), ShareTolerance, "the spot colorant A of the mixture");
            Assert.AreEqual(0.6F, Share(map, SpotB, 1, 6), ShareTolerance, "the spot colorant B of the mixture");
            Assert.AreEqual(0, Share(map, SpotA, 3, 1), ShareTolerance, "the spot colorant A under the knockout");
            Assert.AreEqual(0.5F, Share(map, SpotB, 3, 1), ShareTolerance, "the spot colorant B of the knockout");
            Assert.AreEqual(1, Share(map, SpotA, 11, 1), ShareTolerance, "the spot colorant A above the overprint of B");
            Assert.AreEqual(1, Share(map, SpotA, 15, 1), ShareTolerance, "the spot colorant A above cyan");
            Assert.AreEqual(0, Share(map, SpotB, 15, 1), ShareTolerance, "the spot colorant B under cyan, which has no spot definition");
        }

        [Test]
        public void HiddenColorantIsNotMultipliedIntoTheImage()
        {
            // With cyan hidden, a green of cyan and yellow shows yellow alone.
            Map map = CreateMap();
            using (map.Write())
                AddArea(map, AddProcessColor(map, "Green", 0.76F, 0, 0.91F, 0), 0, 0);

            RenderOptions options = CreateOptions(new Colorant[] { Colorant.Magenta, Colorant.Yellow, Colorant.Black });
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
            // The shares of the process colorants of a pixel are converted together, so a palette color of the process
            // colorants has the color that the conversion gives to its CMYK value in the palette color order of laser
            // printing: here a conversion in which black adds to cyan, magenta and yellow, 1 − (s + k), and does not
            // multiply.
            Map map = CreateMap();
            using (map.Write()) {
                AddArea(map, AddProcessColor(map, "Purple", 0.35F, 0.85F, 0, 0), 0, 0);
                AddArea(map, AddProcessColor(map, "Brown", 0, 0.56F, 1, 0.18F), 10, 0);
            }

            RenderOptions colorants = CreateOptions(null);
            RenderOptions paletteColorOrder = CreateOptions(null);
            paletteColorOrder.renderingMode = RenderingMode.PaletteColorOrder;
            paletteColorOrder.inkSource = InksOfMaps.LaserPrinting;
            IColorConverter converter = new AddingColorConverter();
            Rendering byInks = Draw(map, colorants, true, converter, 1), byPaletteColorOrder = Draw(map, paletteColorOrder, true, converter, 1);
            AssertPixel(byPaletteColorOrder.At(1, 1), byInks.At(1, 1), "purple");
            AssertPixel(byPaletteColorOrder.At(11, 1), byInks.At(11, 1), "brown");
            AssertPixel(new SKColor(209, 66, 0), byInks.At(11, 1), "brown, 1 − (0.56 + 0.18) in green");
        }

        [Test]
        public void LetterBeyondTheBoundsOfItsSymbolIsWhole()
        {
            CollectionAssert.AreEqual(DrawLetter(0), DrawLetter(2));

            // Draw a letter in a text symbol of a width between two squares of the next palette color, so that the bounds of the
            // group of the squares hold the letter.
            IReadOnlyList<SKColor> DrawLetter(float symbolWidth)
            {
                Map map = CreateMap();
                using (map.Write()) {
                    AddLetter(map, AddProcessColor(map, "Black", 0, 0, 0, 1), 8, 5, symbolWidth);
                    AreaSymDef squares = AddArea(map, AddProcessColor(map, "Yellow", 0, 0, 1, 0), 0, 0);
                    map.AddSymbol(new AreaSymbol(squares, new SymPathWithHoles(CreateSquarePath(14, 0, 4), null), 0, new PointF()));
                }
                return Draw(map, CreateOptions(null)).Pixels;
            }
        }

        [Test]
        public void WhatIsBesideThePaletteStackCoversTheColorantsBelowIt()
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
        public void ReceiverGetsWhatIsBesideTheStackAsComplementsOfCyanMagentaYellow()
        {
            // For a receiver of the colorant separations, a gray of the layout layer gives cyan, magenta and yellow the
            // complements of its red, green and blue, and erases the black below it. Without a receiver, it shows as it is. A spot
            // color is the process colorants of its CMYK value.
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

            RenderOptions options = CreateOptions(null);
            options.inkSource = InksOfMaps.LaserPrinting;
            Rendering rendering = Draw(map, options);
            AssertPixel(new SKColor(0, 0, 0), rendering.At(1, 1), "black alone");
            AssertPixel(new SKColor(128, 128, 128), rendering.At(3, 1), "the gray");
            AssertPixel(new SKColor(255, 255, 0), rendering.At(11, 1), "the spot color as yellow");

            SharesAt receiver = new SharesAt(new PointF(1, 1), new PointF(3, 1), new PointF(11, 1));
            options.colorantSeparationReceiver = receiver;
            Draw(map, options);
            Assert.AreEqual("0 0 0 255", receiver.Shares[0], "black alone");
            Assert.AreEqual("127 127 127 0", receiver.Shares[1], "the gray");
            Assert.AreEqual("0 0 255 0", receiver.Shares[2], "the spot color as yellow");
        }

        // A receiver that reads the shares of cyan, magenta, yellow and black at some points.
        private sealed class SharesAt : IColorantSeparationReceiver
        {
            private readonly PointF[] points;

            public SharesAt(params PointF[] points)
            {
                this.points = points;
            }

            public List<string> Shares { get; } = new List<string>();

            public void Receive(ColorantSeparations separations)
            {
                foreach (PointF point in points) {
                    int x = (int)((point.X - Area.Left) / PixelSize), y = (int)((Area.Bottom - point.Y) / PixelSize);
                    Shares.Add(string.Join(" ", Colorant.ProcessColorants.Select(colorant => separations.GetPlane(colorant)[y * separations.Width + x])));
                }
            }
        }

        [Test]
        public void SlicesOfOneCompositionShareTheColorants()
        {
            // The purple of a course map, with Darken, over the green of the map below it in another slice of the stack:
            // within one composition, each colorant takes the larger share, C76 M85 Y91.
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

            foreach ((Colorant colorant, float share) in new[] { (Colorant.Cyan, 0.76F), (Colorant.Magenta, 0.85F), (Colorant.Yellow, 0.91F) }) {
                RenderOptions options = CreateOptions(new Colorant[] { colorant });
                Rendering rendering = Rendering.Of(Area, PixelSize, target => {
                    target.PushAntiAliasing(true);
                    ColorantComposition.Begin(target, options);
                    using (map.Read())
                        stack.Draw(target, below, Area, options, null);
                    using (courseMap.Read())
                        stack.Draw(target, above, Area, options, null);
                    ColorantComposition.End(target, options, true);
                    target.PopAntiAliasing();
                });
                SKColor pixel = rendering.At(3, 1);
                byte lightness = (colorant == Colorant.Magenta) ? pixel.Green : (colorant == Colorant.Yellow) ? pixel.Blue : pixel.Red;
                Assert.AreEqual(share, 1 - lightness / 255F, ShareTolerance, colorant.Name);
            }
        }

        [Test]
        public void DeferredDrawingComposesTheColorantsAtThePlayback()
        {
            // A recording of a drawing in the rendering mode Colorants, played back on Skia, draws as the drawing on
            // Skia: the palette colors and what is beside the stack are composed at the playback.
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

        // The share of a colorant at a point of a map: the drawing of the map in the rendering mode Colorants with that
        // colorant alone, whose pixel is the tint of the share, 1 − s in red for cyan, in green for magenta, in blue
        // for yellow and in gray for black and the spot colorants of the tests.
        // map: the map.
        // colorant: the colorant.
        // x, y: the point, in the coordinates of the map.
        static float Share(Map map, Colorant colorant, float x, float y)
        {
            SKColor pixel = Draw(map, CreateOptions(new Colorant[] { colorant })).At(x, y);
            byte lightness = (colorant == Colorant.Magenta) ? pixel.Green : (colorant == Colorant.Yellow) ? pixel.Blue : pixel.Red;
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

        // The render options of a drawing in the rendering mode Colorants, with the visible colorants.
        // visibleColorants: the visible colorants, or null for all.
        static RenderOptions CreateOptions(ICollection<Colorant> visibleColorants)
        {
            return new RenderOptions() {
                minResolution = PixelSize,
                usePatternBitmaps = true,
                renderTemplates = RenderTemplateOption.MapAndTemplates,
                overprintMode = OverprintMode.ByPaletteColor,
                renderingMode = RenderingMode.Colorants,
                visibleColorants = visibleColorants,
            };
        }

        // Draw the area of the tests of a map with Skia on white, antialiased.
        static Rendering Draw(Map map, RenderOptions options)
        {
            return Draw(map, options, true, null, 1);
        }

        // Draw the area of the tests of a map with Skia on white.
        // antiAlias: whether the drawing is antialiased.
        // colorConverter: the color converter of the drawing, or null for the conversion of the display.
        // intensity: the intensity of the drawing.
        static Rendering Draw(Map map, RenderOptions options, bool antiAlias, IColorConverter colorConverter, float intensity)
        {
            return Rendering.Of(Area, PixelSize, target => {
                target.Intensity = intensity;
                target.PushAntiAliasing(antiAlias);
                using (map.Read())
                    map.Draw(target, Area, options, null);
                target.PopAntiAliasing();
            }, colorConverter);
        }

        // A color converter in which black adds to cyan, magenta and yellow.
        sealed class AddingColorConverter : IColorConverter
        {
            public Color ToColor(CmykColor cmykColor)
            {
                int ToLight(float share) => (int)Math.Round(255 * Math.Max(0, 1 - (share + cmykColor.Black)));
                return Color.FromArgb(ToLight(cmykColor.Cyan), ToLight(cmykColor.Magenta), ToLight(cmykColor.Yellow));
            }
        }

        // A color converter whose light of each of red, green and blue is the square of that of the conversion of the display.
        sealed class SquaringColorConverter : IColorConverter
        {
            public Color ToColor(CmykColor cmykColor)
            {
                Color color = DisplayColorConverter.Instance.ToColor(cmykColor);
                return Color.FromArgb(color.A, color.R * color.R / 255, color.G * color.G / 255, color.B * color.B / 255);
            }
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
            // colorConverter: the color converter of the drawing, or null for the conversion of the display.
            public static Rendering Of(RectangleF area, float pixelSize, Action<IGraphicsTarget> draw, IColorConverter colorConverter = null)
            {
                int width = (int)Math.Round(area.Width / pixelSize), height = (int)Math.Round(area.Height / pixelSize);
                using (Skia_BitmapGraphicsTarget target = new Skia_BitmapGraphicsTarget(width, height, false, CmykColor.FromCmyk(0, 0, 0, 0), area, true, colorConverter)) {
                    draw(target);
                    using (Skia_Bitmap bitmap = (Skia_Bitmap)target.FinishBitmap())
                        return new Rendering(area, pixelSize, width, bitmap.Bitmap.Pixels);
                }
            }

            // The pixels, row by row from the top.
            public IReadOnlyList<SKColor> Pixels
            {
                get { return pixels; }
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
