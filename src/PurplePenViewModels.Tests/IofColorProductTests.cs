// IofColorProductTests.cs
//
// Tests of the end products whose map colors are IOF colors: the shades of the shade table in the map view and in the exports, and
// what the main window tells of the palette colors that are not identified.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using NUnit.Framework;
using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using PurplePen.ViewModels;
using SkiaSharp;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Shows and exports a course on maps with a stripe of each palette color. CreateTiffTests has the test of the TIFF.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class IofColorProductTests
    {
        private const string ColorWithoutAnswer = "Not identified";

        // The palette colors of two maps: the answer of the user, and the CMYK value in each map.
        private static readonly (string Name, MapColorAnswer? Answer, CmykColor[] Values)[] paletteColors = {
            ("Contours", Iof("Brown 50%"), new[] { Cmyk(0, 28, 50, 9), Cmyk(20, 40, 60, 0) }),
            ("Forest", Iof("Dark green"), new[] { Cmyk(76, 0, 91, 40), Cmyk(100, 20, 60, 10) }),
            ("Rocks", Iof("Black 100%"), new[] { Cmyk(0, 0, 0, 100), Cmyk(60, 50, 50, 80) }),
            ("Bare rock", Iof("Grey 100%"), new[] { Cmyk(0, 0, 0, 23), Cmyk(20, 15, 15, 0) }),
            ("Logo", MapColorAnswer.OwnColor, new[] { Cmyk(76, 0, 91, 0), Cmyk(0, 56, 100, 18) }),
            ("Logo with a shade", new MapColorAnswer(Color.FromArgb(26, 153, 51)), new[] { Cmyk(80, 0, 90, 10), Cmyk(50, 0, 50, 0) }),
            (ColorWithoutAnswer, null, new[] { Cmyk(0, 40, 0, 0), Cmyk(30, 0, 0, 10) }),
        };

        private static readonly MapColorIdentification identification = new MapColorIdentification(
            paletteColors.Select((color, index) => (Key: new PaletteColorKey(color.Name, (short)(index + 1)), color.Answer)).Where(color => color.Answer != null).Select(color => KeyValuePair.Create(color.Key, color.Answer!)));

        private OpenEvent openEvent = null!;

        /// <summary>Opens the event.</summary>
        [SetUp]
        public async Task OpenTheEvent()
        {
            openEvent = await OpenEvent.OpenAsync();
            openEvent.PdfWriter = new PdfWriter();
        }

        /// <summary>Closes the event.</summary>
        [TearDown]
        public void CloseTheEvent()
        {
            openEvent.Dispose();
        }

        // The end products in IOF colors that a file can have, with each shade table.
        private static IEnumerable<MapPresentation> EndProducts =>
            from shadeTable in ShadeTable.All
            from presentation in new[] { MapPresentation.Display, MapPresentation.PublishedPdf with { Colorants = PresentationColorants.Rgb }, MapPresentation.PublishedPdf }
            select presentation with { MapColors = PresentationMapColors.IofColors, ShadeTableId = shadeTable.Id };

        /// <summary>
        /// The same IOF color has the shade of the shade table on two maps that have other CMYK values, in the map view, in an image, in a
        /// PDF and in an SVG, as does the purple of the course. An own color without a shade and a palette color that is not identified
        /// have their own CMYK values, in the colors of the paper on a display too. The colors are within two levels, as the rounding of the
        /// shares of the colorants moves them.
        /// </summary>
        /// <param name="presentation">The end product.</param>
        [TestCaseSource(nameof(EndProducts))]
        public void IofColorHasItsShadeWhateverTheNumbersOfTheMapAre(MapPresentation presentation)
        {
            Id<Course>[] courseIds = { openEvent.FindCourse("Course 1") };
            for (int map = 0; map < 2; ++map) {
                OpenMap(map);
                Show(presentation);
                CmykColor[] values = paletteColors.Select(color => GetShade(color.Answer, presentation)?.Cmyk ?? color.Values[map]).ToArray();
                SKColor[] shown = paletteColors.Select((color, index) => {
                    Shade? shade = GetShade(color.Answer, presentation);
                    return ToSkia((shade != null && presentation.Colorants == PresentationColorants.Rgb) ? shade.Rgb : PaperColorConverter.Instance.ToColor(values[index]));
                }).ToArray();
                Assert.That(DrawStripes().Zip(shown).Where(pair => !OutputColors.IsWithin(2, pair.First, pair.Second)), Is.Empty, "the map view");

                Shade purple = ShadeTable.Find(presentation.ShadeTableId).GetShade(IofColor.Purple);
                string folder = Directory.CreateDirectory(Path.Combine(openEvent.Folder, "map" + map)).FullName;
                Assert.That(openEvent.Controller.CreateCoursePdfs(new CoursePdfSettings { CourseIds = courseIds, AllCourses = false, Presentation = presentation, outputDirectory = folder }), Is.True);
                string pdf = Directory.GetFiles(folder, "*.pdf").Single();
                if (presentation.Colorants == PresentationColorants.Cmyk)
                    Assert.That(OutputColors.ReadCmykOfPdf(pdf), Is.SupersetOf(values.Append(purple.Cmyk).Select(OutputColors.FormatCmyk)), "the PDF");
                else
                    Assert.That(OutputColors.ReadRgbOfPdf(pdf), Is.SupersetOf(shown.Append(ToSkia(purple.Rgb))), "the PDF");

                Assert.That(openEvent.Controller.CreateCourseSvgs(new CourseSvgSettings { CourseIds = courseIds, AllCourses = false, Presentation = presentation, outputDirectory = folder }), Is.True);
                List<(SKColor Rgb, string? Cmyk)> paints = OutputColors.ReadSvg(File.ReadAllText(Directory.GetFiles(folder, "*.svg").Single()));
                if (presentation.Colorants == PresentationColorants.Cmyk)
                    Assert.That(paints, Is.SupersetOf(values.Append(purple.Cmyk).Select(value => (ToSkia(PaperColorConverter.Instance.ToColor(value)), (string?)OutputColors.FormatCmyk(value)))), "the SVG");
                else
                    Assert.That(paints, Is.SupersetOf(shown.Append(ToSkia(purple.Rgb)).Select(color => (color, (string?)null))), "the SVG");

                Assert.That(openEvent.Controller.CreateBitmapFiles(new BitmapCreationSettings { CourseIds = courseIds, AllCourses = false, Presentation = presentation, Dpi = 50, outputDirectory = folder }), Is.True);
                using SKBitmap image = SKBitmap.Decode(Directory.GetFiles(folder, "*.png").Single());
                HashSet<SKColor> colorsOfImage = image.Pixels.ToHashSet();
                Assert.That(shown.Where(color => !colorsOfImage.Any(other => OutputColors.IsWithin(2, color, other))), Is.Empty, "the image");
            }
        }

        /// <summary>
        /// An end product whose map colors are the own numbers of the map does not change with the answers of the user.
        /// </summary>
        /// <param name="medium">The medium of the end product.</param>
        /// <param name="colorants">Its colorants.</param>
        [TestCase(PresentationMedium.Display, PresentationColorants.Rgb)]
        [TestCase(PresentationMedium.Paper, PresentationColorants.Cmyk)]
        [TestCase(PresentationMedium.Paper, PresentationColorants.SpotColors)]
        public void OwnNumbersOfTheMapDoNotTakeTheAnswers(PresentationMedium medium, PresentationColorants colorants)
        {
            OpenMap(0);
            Show(new MapPresentation { Medium = medium, Colorants = colorants });
            SKColor[] identified = DrawStripes();
            openEvent.Controller.SetMapColorIdentification(MapColorIdentification.None);
            openEvent.ViewModel.UpdateStateOnIdle();
            Assert.That(DrawStripes(), Is.EqualTo(identified));
            Assert.That(identified.Zip(paletteColors).All(pair => OutputColors.IsWithinALevel(pair.First, ToSkia(Shown.ColorConverter.ToColor(pair.Second.Values[0])))), Is.True);
            Assert.That(openEvent.ViewModel.UnidentifiedMapColors, Is.Null);
        }

        /// <summary>
        /// On a display, a palette color of a Mapper map that is not identified has the RGB value that the map gives it. One whose RGB value
        /// Mapper derives has the color of the paper: that of its CMYK value, or that of its spot colorants on each other.
        /// </summary>
        [Test]
        public void ColorOfAMapperMapThatIsNotIdentifiedHasItsRgbValueOnADisplay()
        {
            string path = Path.Combine(openEvent.Folder, "inks.omap");
            StripedMap.WriteWithInks(path);
            openEvent.Controller.ChangeMapFile(MapType.OCAD, path, 10000, 0);
            Show(MapPresentation.Display with { MapColors = PresentationMapColors.IofColors });
            SKColor[] onDisplay = StripedMap.DrawInks(Shown);
            Show(MapPresentation.PlatePrinting);
            SKColor[] onPaper = StripedMap.DrawInks(Shown);

            Assert.That(OutputColors.IsWithinALevel(onDisplay[0], new SKColor(26, 153, 51)), Is.True, "the given RGB value");
            Assert.That(OutputColors.IsWithinALevel(onDisplay[1], ToSkia(PaperColorConverter.Instance.ToColor(StripedMap.CmykValueOfInks))), Is.True, "the CMYK value");
            Assert.That(OutputColors.IsWithinALevel(onDisplay[2], onPaper[2]), Is.True, "the spot colorants");
        }

        /// <summary>
        /// The main window tells how many palette colors are not identified, when the end product is in IOF colors. The map view changes with the
        /// answers, also when the user undoes them.
        /// </summary>
        [Test]
        public async Task MainWindowTellsTheColorsThatAreNotIdentified()
        {
            OpenMap(0);
            Show(MapPresentation.Display with { MapColors = PresentationMapColors.IofColors });
            Assert.That(openEvent.ViewModel.UnidentifiedMapColors, Is.EqualTo(new TextReference("MainFrame_unidentifiedMapColors", 1)));

            openEvent.Answer = dialog => {
                MapColorRow row = ((MapColorIdentificationDialogViewModel)dialog).Rows.Single(row => row.Name == ColorWithoutAnswer);
                row.SelectedOption = row.Options.Single(option => option.Answer?.IofColor?.Name == "Blue 100%");
                return Task.FromResult(true);
            };
            await openEvent.ViewModel.IdentifyMapColorsCommand.ExecuteAsync(null);
            openEvent.ViewModel.UpdateStateOnIdle();
            Assert.That(openEvent.ViewModel.UnidentifiedMapColors, Is.Null);
            SKColor blue = ToSkia(ShadeTable.Pms.GetShade(IofColor.FromName("Blue 100%")).Rgb);
            Assert.That(DrawStripes().Last(), Is.EqualTo(blue));

            openEvent.ViewModel.UndoCommand.Execute(null);
            openEvent.ViewModel.UpdateStateOnIdle();
            Assert.That(openEvent.ViewModel.UnidentifiedMapColors, Is.EqualTo(new TextReference("MainFrame_unidentifiedMapColors", 1)));
            Assert.That(DrawStripes().Last(), Is.EqualTo(ToSkia(PaperColorConverter.Instance.ToColor(paletteColors.Last().Values[0]))));

            Show(MapPresentation.Display);
            Assert.That(openEvent.ViewModel.UnidentifiedMapColors, Is.Null);
        }

        private MapDisplay Shown => openEvent.ViewModel.MapDisplay!;

        // Opens a map with the stripes, on which the course has a page of six inches by six, and gives the answers.
        // map: the index of the map, whose CMYK values the palette colors have.
        private void OpenMap(int map)
        {
            const int sideInHundredths = 600;
            string path = Path.Combine(openEvent.Folder, "stripes" + map + ".ocd");
            StripedMap.Write(path, new MapFileFormat(MapFileFormatKind.OCAD, 12), paletteColors.Select((color, index) => {
                CmykColor value = color.Values[map];
                return new SymColor(color.Name, (short)(index + 1), value.Cyan, value.Magenta, value.Yellow, value.Black, false);
            }).ToList());
            openEvent.Controller.ChangeMapFile(MapType.OCAD, path, 10000, 0);
            openEvent.Controller.SetMapColorIdentification(identification);

            CourseDesignator course = new CourseDesignator(openEvent.FindCourse("Course 1"));
            RectangleF area = openEvent.Controller.GetCurrentPrintAreaRectangle(course);
            float side = sideInHundredths * 0.254F;
            openEvent.Controller.GetUndoMgr().BeginCommand(1, "Set the page");
            ChangeEvent.ChangePrintArea(openEvent.Controller.GetEventDB(), course, false,
                new PrintArea(false, true, new RectangleF(area.Left + (area.Width - side) / 2, area.Top + (area.Height - side) / 2, side, side)) { pageWidth = sideInHundredths, pageHeight = sideInHundredths, pageMargins = 0, pageLandscape = false });
            openEvent.Controller.GetUndoMgr().EndCommand(1);
        }

        // Shows an end product in the map view, at full intensity and in high quality.
        // presentation: the end product.
        private void Show(MapPresentation presentation)
        {
            openEvent.ViewModel.SelectEndProductCommand.Execute(presentation);
            openEvent.ViewModel.UpdateStateOnIdle();
            Shown.MapIntensity = 1;
            Shown.AntiAlias = true;
            Shown.SetPrintArea(null);
        }

        // Draws the stripes far outside the course, without the outline of the print area, and returns the color of each.
        private SKColor[] DrawStripes()
        {
            Shown.SetPrintArea(null);
            float period = (paletteColors.Length + 1) * StripedMap.StripeWidth;
            SKColor[] pixels = OutputColors.DrawView(Shown, new RectangleF(StripedMap.Left, 400, period, period));
            int width = (int)Math.Sqrt(pixels.Length), widthOfStripe = width / (paletteColors.Length + 1);
            return paletteColors.Select((color, index) => pixels[width / 2 * width + widthOfStripe / 2 + widthOfStripe * index]).ToArray();
        }

        // The shade of an answer in an end product, or null for a palette color that has its own CMYK value.
        private static Shade? GetShade(MapColorAnswer? answer, MapPresentation presentation)
        {
            if (answer?.IofColor != null)
                return ShadeTable.Find(presentation.ShadeTableId).GetShade(answer.IofColor);
            return (answer?.OwnShade is Color ownShade) ? Shade.FromRgb(ownShade) : null;
        }

        private static MapColorAnswer Iof(string name)
        {
            return new MapColorAnswer(IofColor.FromName(name));
        }

        private static CmykColor Cmyk(int cyan, int magenta, int yellow, int black)
        {
            return CmykColor.FromCmyk(cyan / 100F, magenta / 100F, yellow / 100F, black / 100F);
        }

        private static SKColor ToSkia(Color color)
        {
            return new SKColor(color.R, color.G, color.B);
        }
    }
}
