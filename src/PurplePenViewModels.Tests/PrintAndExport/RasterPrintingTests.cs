// RasterPrintingTests.cs
//
// Tests of the rasters of the pages that the printer gets: their resolution, and the PDF that carries them on a platform whose
// printing takes one, against the pages of the print preview.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using PurplePen.ViewModels;
using SkiaSharp;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Prints a course on a platform that takes a PDF, with the PDF writer of the application, and reads the raster of the page
    /// from the PDF. The map has spot colorants, which overprint in the rendering mode of the print preview and not in the palette
    /// color order.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class RasterPrintingTests
    {
        private const float Dpi = 600;      // The resolution for a printer whose resolution is not known.

        private OpenEvent openEvent = null!;
        private SymbolDB symbolDB = null!;

        /// <summary>Opens the event.</summary>
        [OneTimeSetUp]
        public async Task OpenTheEvent()
        {
            openEvent = await OpenEvent.OpenAsync(new StandInPrinting(printUsingPdf: true));
            openEvent.PdfWriter = new PdfWriter();
            symbolDB = new SymbolDB(Util.GetFileInAppDirectory("symbols.xml"));
        }

        /// <summary>Closes the event.</summary>
        [OneTimeTearDown]
        public void CloseTheEvent()
        {
            openEvent.Dispose();
        }

        /// <summary>The resolution of a raster is at most 720 dpi, and each of its pixels covers a whole number of printer dots.</summary>
        /// <param name="printerDpi">The resolution of the printer, or 0 when it is not known.</param>
        /// <param name="rasterDpi">The resolution of the raster.</param>
        [TestCase(0F, Dpi)]
        [TestCase(300F, 300F)]
        [TestCase(600F, 600F)]
        [TestCase(720F, 720F)]
        [TestCase(1200F, 600F)]
        [TestCase(1440F, 720F)]
        [TestCase(2400F, 600F)]
        public void ResolutionComesFromThePrinter(float printerDpi, float rasterDpi)
        {
            Assert.That(new PageRasterizer(ColorModel.CMYK, printerDpi).Dpi, Is.EqualTo(rasterDpi));
        }

        /// <summary>
        /// The only content of a page of the PDF is its raster, and the raster is the page that the print preview of the dialog draws
        /// at the same resolution, in the same colors.
        /// </summary>
        /// <param name="colorModel">The color model of the print.</param>
        [TestCase(ColorModel.CMYK)]
        [TestCase(ColorModel.RGB)]
        public async Task RasterIsThePageOfThePreview(ColorModel colorModel)
        {
            using PdfDocument pdf = await PrintAsync(CreateRequest(new RouteSettings { ColorModel = colorModel }));
            Assert.That(pdf.PageCount, Is.EqualTo(1));
            using SKBitmap raster = ReadRaster(pdf.Pages[0]);
            using SKBitmap previewPage = await DrawPreviewAsync(colorModel, raster.Info);

            // A band of the raster cuts the paths that cross its edges, which moves a few of the pixels on the edges of these paths.
            Assert.That(CompareImages(raster, previewPage), Is.LessThan(0.0001));

            using RecordingPrintTarget paletteColorOrder = new RecordingPrintTarget();
            PrintCourse(paletteColorOrder, colorModel, RenderingMode.PaletteColorOrder);
            using SKBitmap pageInPaletteColorOrder = DrawPage(paletteColorOrder.Pages.Single(), raster.Info, colorModel.GetColorConverter());
            Assert.That(CompareImages(raster, pageInPaletteColorOrder), Is.GreaterThan(0.01), "the spot colorants of the map overprint");
        }

        /// <summary>The copies of a page have their raster once in the PDF.</summary>
        [Test]
        public async Task CopiesShareTheRaster()
        {
            using PdfDocument pdf = await PrintAsync(CreateRequest(new RouteSettings { Copies = 2 }));

            Assert.That(pdf.PageCount, Is.EqualTo(2));
            Assert.That(pdf.Pages.Cast<PdfPage>().Select(page => FindImage(page).Reference!.ObjectID).Distinct().Count(), Is.EqualTo(1));
        }

        /// <summary>An error before the first page is drawn, as when the user cancels, ends the print and comes back as it is.</summary>
        [Test]
        public void ErrorEndsThePrint()
        {
            RasterPdfPrintTarget printingTarget = new RasterPdfPrintTarget(Path.Combine(openEvent.Folder, "error.pdf"), ColorModel.CMYK);
            printingTarget.PageStarting += (pageNumber, pageCount) => throw new IOException(pageNumber + " of " + pageCount);

            Assert.That(() => PrintCourse(printingTarget, ColorModel.CMYK, RenderingMode.Colorants), Throws.InstanceOf<IOException>().With.Message.EqualTo("1 of 1"));
        }

        // Creates a request to print a course.
        // settings: the settings of the route.
        private PrintAndExportRequest CreateRequest(RouteSettings settings)
        {
            PrintRoute route = openEvent.CreateRunner().FindRoutes(PrintContent.Courses).Single(candidate => candidate.Destination == PrintDestination.Printer);
            return new PrintAndExportRequest {
                Content = PrintContent.Courses,
                Courses = CourseSelection.Of(openEvent.Controller.GetEventDB(), new[] { openEvent.FindCourse("Course 1") }),
                Destination = route.Destination.Id,
                Route = route.Id,
                RouteSettings = settings,
            };
        }

        // Runs a request, and reads the PDF that the printing got.
        // request: the request.
        private async Task<PdfDocument> PrintAsync(PrintAndExportRequest request)
        {
            Assert.That((await openEvent.CreateRunner().RunAsync(request)).Error, Is.Null);
            return PdfReader.Open(new MemoryStream(openEvent.Printing!.Pdf!), PdfDocumentOpenMode.Import);
        }

        // Prints the course of the requests without a request.
        // printingTarget: the target that gets the page.
        // colorModel: the color model.
        // renderingMode: the rendering mode of the map and the course.
        private void PrintCourse(IPrintingTarget printingTarget, ColorModel colorModel, RenderingMode renderingMode)
        {
            MapDisplay mapDisplay = openEvent.Controller.MapDisplay.CloneToFullIntensity();
            mapDisplay.RenderingMode = renderingMode;
            CoursePrintSettings settings = new CoursePrintSettings {
                CourseIds = new[] { openEvent.FindCourse("Course 1") }, Count = 1, CropLargePrintArea = true, PrintingColorModel = colorModel,
            };
            PrintManager printManager = new PrintManager("", printingTarget, new CoursePrinting(openEvent.Controller.GetEventDB(), symbolDB, openEvent.Controller, mapDisplay, settings,
                                                                                               openEvent.Controller.GetCourseAppearance()));
            printManager.SetDefaultPaperSize(new PrintingPaperSizeWithMargins(PrintingStandards.StandardPaperSizes[0], new PrintingMarginSize(0)));
            printManager.DoPrinting();
        }

        // Opens the print preview of the course of the requests from the dialog, and draws its only page into an image.
        // colorModel: the color model that the user selects.
        // info: the size and the format of the image.
        private async Task<SKBitmap> DrawPreviewAsync(ColorModel colorModel, SKImageInfo info)
        {
            SKBitmap? image = null;
            openEvent.Answer = viewModel => {
                PrintPreviewDialogViewModel preview = (PrintPreviewDialogViewModel)viewModel;
                image = DrawPage(preview.Pages.Single(), info, preview.ColorConverter);
                return Task.FromResult(true);
            };
            PrintAndExportDialogViewModel dialog = new PrintAndExportDialogViewModel(openEvent.Controller, symbolDB, openEvent.Printing, new PrintAndExportMemory(), PrintAndExportPresets.ReadFrom(new UserSettings()),
                                                                                     new PrintAndExportEventChoices(openEvent.Controller.GetEventDB()), PrintAndExportStart.PrintCourses);
            dialog.ContentTab.SelectCourses(new[] { openEvent.FindCourse("Course 1") }, new Dictionary<Id<Course>, VariationChoices>());
            dialog.ColorTab.ColorModelIndex = (int)colorModel;
            await dialog.PreviewCommand.ExecuteAsync(null);
            Assert.That(openEvent.Messages, Is.Empty);
            return image!;
        }

        // Draws a recorded page into an image, as the print preview draws it on the screen.
        // page: the page.
        // info: the size and the format of the image.
        // colorConverter: the color conversion, or null for the default one.
        private static SKBitmap DrawPage(RecordedPrintPage page, SKImageInfo info, IColorConverter? colorConverter)
        {
            SKBitmap image = new SKBitmap(info);
            using SKCanvas canvas = new SKCanvas(image);
            canvas.Clear(SKColors.White);
            canvas.Scale(info.Width / page.PaperSize.SizeInHundreths.Width);
            using Skia_GraphicsTarget target = new Skia_GraphicsTarget(canvas, ownCanvas: false, colorConverter);
            target.PushAntiAliasing(true);
            Assert.That(page.Draw(target), Is.True);
            target.PopAntiAliasing();
            return image;
        }

        // The image of a page of a PDF. The page has no other object to draw with.
        // page: the page.
        private static PdfDictionary FindImage(PdfPage page)
        {
            PdfDictionary objects = page.Resources.Elements.GetDictionary("/XObject")!;
            Assert.That(objects.Elements.Keys, Is.EqualTo(new[] { "/Image" }));
            return objects.Elements.GetDictionary("/Image")!;
        }

        // Reads the raster of a page of a PDF, and checks that the page draws only its image, which covers the page at the
        // resolution of the raster.
        // page: the page.
        private static SKBitmap ReadRaster(PdfPage page)
        {
            string content = Encoding.ASCII.GetString(page.Contents.CreateSingleContent().Stream!.UnfilteredValue).Trim();
            Assert.That(content, Is.EqualTo(FormattableString.Invariant($"q {page.Width.Point} 0 0 {page.Height.Point} 0 0 cm /Image Do Q")));

            PdfDictionary image = FindImage(page);
            int width = image.Elements.GetInteger("/Width"), height = image.Elements.GetInteger("/Height");
            Assert.That((width, height), Is.EqualTo((page.Width.Point * Dpi / 72, page.Height.Point * Dpi / 72)));
            Assert.That((image.Elements.GetName("/ColorSpace"), image.Elements.GetInteger("/BitsPerComponent")), Is.EqualTo(("/DeviceRGB", 8)));
            byte[] rgb = image.Stream!.UnfilteredValue;
            Assert.That(rgb, Has.Length.EqualTo(3 * width * height));

            SKBitmap raster = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Opaque));
            Span<byte> pixels = raster.GetPixelSpan();
            for (int source = 0, pixel = 0; source < rgb.Length; source += 3, pixel += 4)
                (pixels[pixel], pixels[pixel + 1], pixels[pixel + 2], pixels[pixel + 3]) = (rgb[source + 2], rgb[source + 1], rgb[source], 255);
            return raster;
        }

        // The share of the pixels that differ between two images of the same size and format.
        private static double CompareImages(SKBitmap image, SKBitmap otherImage)
        {
            Assert.That(otherImage.Info, Is.EqualTo(image.Info));
            ReadOnlySpan<int> pixels = MemoryMarshal.Cast<byte, int>(image.GetPixelSpan());
            ReadOnlySpan<int> otherPixels = MemoryMarshal.Cast<byte, int>(otherImage.GetPixelSpan());
            int differentCount = 0;
            for (int i = 0; i < pixels.Length; ++i) {
                if (pixels[i] != otherPixels[i])
                    ++differentCount;
            }
            return (double)differentCount / pixels.Length;
        }
    }
}
