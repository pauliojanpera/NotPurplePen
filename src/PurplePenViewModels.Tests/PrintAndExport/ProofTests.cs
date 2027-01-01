// ProofTests.cs
//
// Tests that the proof of each route shows what comes of its output on the presentation device: the dots of a printer on its paper, the flat tones of a
// printing press, or the image itself on a display.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Draws the pages of the previews of a map that has a stripe in a light tone of each process colorant, whose dots are apart. RequestPreviewTests
    /// compares the pages of the outputs for a printing press and a display with the files, and ScreenedViewTests compares the paper of a TIFF with
    /// what the spread model calculates.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class ProofTests
    {
        private const byte Share = 38;              // Of the colorant of a stripe: 15 %
        private const int ShownDpi = 1200;
        private const float ShownInches = 0.25F;    // The side of a part of the page that the tests draw

        private static readonly string[] deviceIds = { DeviceProfiles.DefaultId, DeviceProfiles.BrotherMfcL9550CdwId };

        private OpenEvent openEvent = null!;

        /// <summary>Opens the event, with the map of the tones.</summary>
        [OneTimeSetUp]
        public async Task OpenTheEvent()
        {
            openEvent = await OpenEvent.OpenAsync(new StandInPrinting(printUsingPdf: true));
            openEvent.PdfWriter = new PdfWriter();
            string path = Path.Combine(openEvent.Folder, "tones.omap");
            StripedMap.Write(path, new MapFileFormat(MapFileFormatKind.OpenMapper, OpenMapperSubKind.OMap, 9), Colorant.ProcessColorants.Select((colorant, k) => {
                float[] shares = new float[Colorant.ProcessColorants.Count];
                shares[k] = Share / 255F;
                return new SymColor(colorant.Name, (short)k, shares[0], shares[1], shares[2], shares[3], false);
            }).ToList());
            openEvent.Controller.ChangeMapFile(MapType.OCAD, path, 10000, 0);
            openEvent.ViewModel.UpdateStateOnIdle();
        }

        /// <summary>Closes the event.</summary>
        [OneTimeTearDown]
        public void CloseTheEvent()
        {
            openEvent.Dispose();
        }

        private static readonly (string Name, MapPresentation Look)[] looks = {
            ("CMYK", MapPresentation.ProcessTones), ("RGB", MapPresentation.ProcessTones with { Colorants = PresentationColorants.Rgb }), ("screened", MapPresentation.ScreenedLaserPrinting),
            ("plate printing", MapPresentation.PlatePrinting), ("display", MapPresentation.Display),
        };

        // Each presentation device with each format of the course maps, and each look that they can have.
        private static IEnumerable<TestCaseData> LooksOfRoutes =>
            from device in Enum.GetValues<PresentationDevice>()
            from route in PrintRoute.All
            where route.DrawsPresentation
            from look in looks
            where route.Takes(device, look.Look)
            select new TestCaseData(device, route.Format, look.Look).SetArgDisplayNames(device.ToString(), route.Format.ToString(), look.Name);

        /// <summary>
        /// The proof of each output that a printer prints has the dots of the printer. A tone has as many dots as the own screen of the printer has, and they cover
        /// the part of the paper that the tone means, also when the printer gets the tone in RGB. The dots that NotPurplePen makes are those of its default
        /// screens, which are the same for each printer. The proof for a printing press and that for a display have the flat tone.
        /// </summary>
        /// <param name="device">The presentation device.</param>
        /// <param name="format">The format of the route.</param>
        /// <param name="look">The look.</param>
        [TestCaseSource(nameof(LooksOfRoutes))]
        public void ProofHasTheDotsOfThePrinter(PresentationDevice device, PrintFormat format, MapPresentation look)
        {
            foreach (string deviceId in deviceIds) {
                using RequestPreview preview = CreatePreview(format, look, new RouteSettings { TargetDevice = deviceId }, device);
                foreach (Colorant colorant in Colorant.ProcessColorants) {
                    using SKBitmap tone = DrawTone(preview, colorant);
                    string name = deviceId + ", " + colorant.Name;
                    if (device != PresentationDevice.Printer) {
                        Assert.That(tone.Pixels.Distinct().Single(), Is.Not.EqualTo(SKColors.White), name);
                        continue;
                    }

                    double[] coverages = FindCoverages(tone, colorant);
                    Assert.That((coverages.Count(coverage => coverage < 0.05), coverages.Count(coverage => coverage > 0.95)), Is.GreaterThan((coverages.Length / 2, coverages.Length / 20)), name + " has bare paper and dots");
                    if (look.Rasterizer == PresentationRasterizer.Device) {
                        double dotsOfScreen = Math.Pow(DeviceProfiles.Find(deviceId).OwnScreens.GetScreen(colorant).Frequency * ShownInches, 2);
                        Assert.That(CountDots(coverages, tone.Width), Is.EqualTo(dotsOfScreen).Within(5).Percent, name + ", the dots");
                        Assert.That(coverages.Average(), Is.EqualTo(PaperColorConverter.Instance.GetCoverages(colorant)[Share]).Within(0.03), name + ", the part of the paper");
                    }
                }
            }
        }

        /// <summary>
        /// The user selects another presentation device in one recipe, and the proof follows: a printer has dots on bare paper, a printing press the flat tone in
        /// its color on paper, and a display the flat tone in its color on a display.
        /// </summary>
        [Test]
        public void ProofOfARecipeFollowsItsDevice()
        {
            RecipeSteps steps = new RecipeSteps(openEvent.CreateRunner());
            Recipe recipe = new Recipe { Name = "Maps", Look = MapPresentation.ProcessTones, PresentationDevice = PresentationDevice.Printer, Connection = DeviceConnection.File, Format = PrintFormat.Pdf };
            CourseSelection course = CourseSelection.Of(openEvent.Controller.GetEventDB(), new[] { openEvent.FindCourse("Course 1") });
            foreach ((PresentationDevice device, IColorConverter? colorConverter) in new (PresentationDevice, IColorConverter?)[] {
                (PresentationDevice.Printer, null), (PresentationDevice.PrintingPress, PaperColorConverter.Instance), (PresentationDevice.Display, DisplayColorConverter.Instance),
            }) {
                recipe = steps.Choose(recipe, RecipeQuestion.PresentationDevice, recipe.WithValue(RecipeQuestion.PresentationDevice, device)).Recipe;
                using RequestPreview preview = openEvent.CreateRunner().CreatePreview(recipe.CreateRequest(course));
                Assert.That((recipe.PresentationDevice, recipe.Format, preview.Error), Is.EqualTo((device, PrintFormat.Pdf, (Exception?)null)));
                using SKBitmap tone = DrawTone(preview, Colorant.Cyan);
                SKColor[] colors = tone.Pixels.Distinct().ToArray();
                if (colorConverter == null) {
                    Assert.That(colors, Has.Length.GreaterThan(2).And.Contains(SKColors.White));
                    continue;
                }
                Color flat = colorConverter.ToColor(CmykColor.FromCmyk(Share / 255F, 0, 0, 0));
                Assert.That(OutputColors.IsWithinALevel(colors.Single(), new SKColor(flat.R, flat.G, flat.B)), Is.True, device.ToString());
            }
        }

        /// <summary>
        /// The dots of an image come of its pixels, so its proof changes with its resolution: the finer the image is, the nearer its proof is to that of a very
        /// fine one.
        /// </summary>
        /// <param name="format">The format of the image.</param>
        [Test]
        public void ProofOfAnImageFollowsItsResolution([Values(PrintFormat.Png, PrintFormat.Jpeg, PrintFormat.Gif)] PrintFormat format)
        {
            const int clearDifference = 48;
            using SKBitmap ofFineImage = DrawImage(1200);
            int[] differences = new[] { 75, 150, 300, 600 }.Select(resolution => {
                using SKBitmap ofImage = DrawImage(resolution);
                return RequestPreviewTests.CountDifferentPixels(ofImage, ofFineImage.GetPixel, clearDifference);
            }).ToArray();
            Assert.That(differences, Is.Ordered.Descending);
            Assert.That((double)differences.First() / differences.Last(), Is.GreaterThan(4));

            // Draws the start of the course on the proof of an image.
            SKBitmap DrawImage(float resolution)
            {
                using RequestPreview preview = CreatePreview(format, MapPresentation.ProcessTones, new RouteSettings { ImageResolution = resolution });
                EventDB eventDB = openEvent.Controller.GetEventDB();
                Id<ControlPoint> start = eventDB.GetCourseControl(eventDB.GetCourse(openEvent.FindCourse("Course 1")).firstCourseControl).control;
                return DrawPlace(preview, eventDB.GetControl(start).location);
            }
        }

        /// <summary>
        /// While the printer makes the dots, another device changes the proof. The printed page and the exported file stay the same.
        /// </summary>
        /// <param name="format">The format of the route.</param>
        [Test]
        public async Task DeviceChangesOnlyTheProof([Values(PrintFormat.Raster, PrintFormat.Pdf, PrintFormat.Svg, PrintFormat.Png, PrintFormat.Jpeg, PrintFormat.Gif)] PrintFormat format)
        {
            List<string> outputs = new List<string>();
            List<SKColor[]> proofs = new List<SKColor[]>();
            foreach (string deviceId in deviceIds) {
                RouteSettings settings = new RouteSettings { TargetDevice = deviceId };
                outputs.Add(ReadOutput(await openEvent.RunAsync(openEvent.CreateRequest(format, MapPresentation.ProcessTones, settings))));
                using RequestPreview preview = CreatePreview(format, MapPresentation.ProcessTones, settings);
                using SKBitmap tone = DrawTone(preview, Colorant.Black);
                proofs.Add(tone.Pixels);
            }
            Assert.That(outputs[0], Has.Length.GreaterThan(1000).And.EqualTo(outputs[1]));
            Assert.That(proofs[0], Is.Not.EqualTo(proofs[1]));

            // Reads what the pages have. A PDF file has the time of its making too.
            string ReadOutput(IReadOnlyList<string> files)
            {
                if (format == PrintFormat.Pdf)
                    return PdfFileContent.ReadDrawing(files.Single());
                if (format != PrintFormat.Raster)
                    return Convert.ToBase64String(File.ReadAllBytes(files.Single()));
                using PdfDocument pdf = PdfReader.Open(new MemoryStream(openEvent.Printing!.Pdf!), PdfDocumentOpenMode.Import);
                return Convert.ToBase64String(pdf.Pages[0].Resources.Elements.GetDictionary("/XObject")!.Elements.GetDictionary("/Image")!.Stream!.UnfilteredValue);
            }
        }

        /// <summary>
        /// A device prints grey pixels with black alone, and another color with the process colorants that give the color on its paper. So the proof of a map
        /// that is an image has a mean color near that of the image, and the dots of its grey have no color.
        /// </summary>
        [Test]
        public async Task ImageOfTheMapIsSeparatedAsTheDeviceDoes()
        {
            using OpenEvent eventOfImage = await OpenEvent.OpenAsync();
            SKColor grey = new SKColor(150, 150, 150), green = new SKColor(150, 204, 148);
            string path = Path.Combine(eventOfImage.Folder, "map.png");
            const int side = 400;
            using (SKBitmap map = new SKBitmap(side, side)) {
                map.Erase(grey);
                map.Erase(green, new SKRectI(side / 2, 0, side, side));
                using FileStream file = File.Create(path);
                map.Encode(file, SKEncodedImageFormat.Png, 100);
            }
            eventOfImage.Controller.ChangeMapFile(MapType.Bitmap, path, 10000, 50);
            eventOfImage.ViewModel.UpdateStateOnIdle();
            RectangleF bounds = eventOfImage.Controller.MapDisplay.MapBounds;
            Id<Course> course = eventOfImage.FindCourse("Course 1");
            eventOfImage.Controller.GetUndoMgr().BeginCommand(1, "Set the page");
            ChangeEvent.ChangePrintArea(eventOfImage.Controller.GetEventDB(), new CourseDesignator(course), false, new PrintArea(false, true, bounds) { pageWidth = 850, pageHeight = 1100, pageMargins = 0 });
            eventOfImage.Controller.GetUndoMgr().EndCommand(1);

            PrintAndExportRequest request = eventOfImage.CreateRequest(PrintFormat.Pdf, MapPresentation.ProcessTones);
            using RequestPreview preview = eventOfImage.CreateRunner().CreatePreview(request);
            Assert.That(preview.Error, Is.Null);
            foreach ((SKColor color, float x) in new[] { (grey, 0.4F), (green, 0.6F) }) {
                using SKBitmap proof = DrawPlace(preview, new PointF(bounds.Left + x * bounds.Width, bounds.Top + 0.3F * bounds.Height));
                SKColor[] pixels = proof.Pixels;
                Assert.That(pixels.Distinct().Count(), Is.GreaterThan(2), "dots");
                if (color == grey)
                    Assert.That(pixels.Max(pixel => Math.Max(pixel.Red, Math.Max(pixel.Green, pixel.Blue)) - Math.Min(pixel.Red, Math.Min(pixel.Green, pixel.Blue))), Is.LessThan(12), "black alone");
                Color mean = Color.FromArgb(GetMean(pixel => pixel.Red), GetMean(pixel => pixel.Green), GetMean(pixel => pixel.Blue));
                Assert.That(CielabColor.FromRgb(mean).GetDifference(CielabColor.FromRgb(Color.FromArgb(color.Red, color.Green, color.Blue))), Is.LessThan(8), mean.ToString());

                int GetMean(Func<SKColor, byte> getComponent) => ToComponent(pixels.Average(pixel => ToLight(getComponent(pixel))));
            }
        }

        // ===== The proof =====

        private RequestPreview CreatePreview(PrintFormat format, MapPresentation look, RouteSettings settings, PresentationDevice device = PresentationDevice.Printer)
        {
            RequestPreview preview = openEvent.CreateRunner().CreatePreview(openEvent.CreateRequest(format, look, settings, device: device));
            Assert.That(preview.Error, Is.Null);
            return preview;
        }

        // Draws a part of the only page of a preview that has only the tone of a colorant.
        private static SKBitmap DrawTone(RequestPreview preview, Colorant colorant)
        {
            // The stripe that is nearest to the middle of the page, near the bottom, where the course has nothing.
            float period = (Colorant.ProcessColorants.Count + 1) * StripedMap.StripeWidth, middleOfFirst = StripedMap.Left + (Colorant.ProcessColorants.IndexOf(colorant) + 0.5F) * StripedMap.StripeWidth;
            PreviewPage page = preview.Pages.Single();
            PointF middle = page.PlaceOfMap.FindOnMap(new PointF(page.PaperSize.SizeInHundreths.Width / 2, 0.94F * page.PaperSize.SizeInHundreths.Height));
            return DrawPlace(preview, new PointF(middleOfFirst + period * MathF.Round((middle.X - middleOfFirst) / period), middle.Y));
        }

        // Draws the part of the only page of a preview that has a place of the map in its middle.
        private static SKBitmap DrawPlace(RequestPreview preview, PointF place)
        {
            const float side = 100 * ShownInches;
            PreviewPage page = preview.Pages.Single();
            PointF middle = page.PlaceOfMap.FindOnPage(place);
            RectangleF area = new RectangleF(middle.X - side / 2, middle.Y - side / 2, side, side);
            Assert.That(new RectangleF(new PointF(), page.PaperSize.SizeInHundreths).Contains(area), Is.True);
            return RequestPreviewTests.Draw(page, preview.ColorConverter, area, ShownDpi);
        }

        // The part of each pixel that a colorant covers, by the light of the component that the colorant takes the most of.
        private static double[] FindCoverages(SKBitmap image, Colorant colorant)
        {
            Color fullTone = PaperColorConverter.Instance.ToColor(colorant.Appearance);
            Func<SKColor, byte> getComponent = (colorant == Colorant.Cyan) ? pixel => pixel.Red : (colorant == Colorant.Yellow) ? pixel => pixel.Blue : pixel => pixel.Green;
            double takenByFullTone = 1 - ToLight(getComponent(new SKColor(fullTone.R, fullTone.G, fullTone.B)));
            return image.Pixels.Select(pixel => (1 - ToLight(getComponent(pixel))) / takenByFullTone).ToArray();
        }

        // Counts the dots, which are apart. Of the dots that the border cuts, those at the left and at the top are left out, as the image has about as many of
        // them as at the right and at the bottom.
        private static int CountDots(double[] coverages, int width)
        {
            bool[] isCounted = new bool[coverages.Length];
            int dots = 0;
            for (int first = 0; first < coverages.Length; ++first) {
                if (!IsNew(first))
                    continue;

                bool isCut = false;
                Stack<int> found = new Stack<int>();
                Find(first);
                while (found.TryPop(out int pixel)) {
                    isCut |= pixel < width || pixel % width == 0;
                    foreach (int neighbor in new[] { (pixel % width > 0) ? pixel - 1 : -1, (pixel % width < width - 1) ? pixel + 1 : -1, pixel - width, pixel + width }) {
                        if (neighbor >= 0 && neighbor < coverages.Length && IsNew(neighbor))
                            Find(neighbor);
                    }
                }
                if (!isCut)
                    ++dots;

                void Find(int pixel)
                {
                    isCounted[pixel] = true;
                    found.Push(pixel);
                }
            }
            return dots;

            bool IsNew(int pixel) => coverages[pixel] > 0.5 && !isCounted[pixel];
        }

        // The light of a component of sRGB, from 0 to 1, and the component of a light.
        private static double ToLight(byte component)
        {
            double level = component / 255.0;
            return (level <= 0.04045) ? level / 12.92 : Math.Pow((level + 0.055) / 1.055, 2.4);
        }

        private static int ToComponent(double light)
        {
            return (int)Math.Round(255 * ((light <= 0.0031308) ? 12.92 * light : 1.055 * Math.Pow(light, 1 / 2.4) - 0.055));
        }
    }
}
