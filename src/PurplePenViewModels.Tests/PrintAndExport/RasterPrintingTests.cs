// RasterPrintingTests.cs
//
// Tests of the rasters of the pages that the printer gets: their resolution, and the PDF that carries them on a platform whose
// printing takes one, against the pages of the print preview.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using NUnit.Framework;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Content;
using PdfSharp.Pdf.Content.Objects;
using PdfSharp.Pdf.IO;
using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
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
        /// The only content of a page of the PDF is its raster, and the raster is the page that the print preview draws at the same
        /// resolution, in the colors of the color model.
        /// </summary>
        /// <param name="colorModel">The color model of the print.</param>
        [TestCase(ColorModel.CMYK)]
        [TestCase(ColorModel.RGB)]
        public async Task RasterIsThePageOfThePreview(ColorModel colorModel)
        {
            PrintAndExportRunner runner = openEvent.CreateRunner();
            PrintRoute route = runner.FindRoutes(PrintContent.Courses).Single(candidate => candidate.Destination == PrintDestination.Printer);
            CourseSelection courses = CourseSelection.Of(openEvent.Controller.GetEventDB(), new[] { openEvent.FindCourse("Course 1") });
            PrintAndExportRequest request = new PrintAndExportRequest {
                Content = PrintContent.Courses, Courses = courses, Destination = route.Destination.Id, Route = route.Id, RouteSettings = new RouteSettings { ColorModel = colorModel },
            };
            Assert.That((await runner.RunAsync(request)).Error, Is.Null);
            using SKBitmap raster = ReadRaster(openEvent.Printing!.Pdf!);

            using RecordingPrintTarget preview = new RecordingPrintTarget();
            Assert.That(runner.DrawPreview(request, preview).Error, Is.Null);
            using SKBitmap previewPage = DrawPage(preview, raster.Info, colorModel);

            // A band of the raster cuts the paths that cross its edges, which moves a few of the pixels on the edges of these paths.
            Assert.That(CompareImages(raster, previewPage), Is.LessThan(0.0001));

            using RecordingPrintTarget paletteColorOrder = new RecordingPrintTarget();
            PrintInPaletteColorOrder(paletteColorOrder, courses, colorModel);
            using SKBitmap pageInPaletteColorOrder = DrawPage(paletteColorOrder, raster.Info, colorModel);
            Assert.That(CompareImages(raster, pageInPaletteColorOrder), Is.GreaterThan(0.01), "the spot colorants of the map overprint");
        }

        // Prints courses with the palette colors of the map in the palette color order.
        // printingTarget: the target that gets the pages.
        // courses: the courses.
        // colorModel: the color model.
        private void PrintInPaletteColorOrder(IPrintingTarget printingTarget, CourseSelection courses, ColorModel colorModel)
        {
            MapDisplay mapDisplay = openEvent.Controller.MapDisplay.CloneToFullIntensity();
            mapDisplay.RenderingMode = RenderingMode.PaletteColorOrder;
            CoursePrintSettings settings = new CoursePrintSettings { CourseIds = courses.CourseIds, Count = 1, CropLargePrintArea = true, PrintingColorModel = colorModel };
            PrintManager printManager = new PrintManager("", printingTarget, new CoursePrinting(openEvent.Controller.GetEventDB(), symbolDB, openEvent.Controller, mapDisplay, settings,
                                                                                               openEvent.Controller.GetCourseAppearance()));
            printManager.SetDefaultPaperSize(new PrintingPaperSizeWithMargins(PrintingStandards.StandardPaperSizes[0], new PrintingMarginSize(0)));
            printManager.DoPrinting();
        }

        // Draws the only page of a recording into an image, as the print preview draws it on the screen, with the color conversion
        // of the color model.
        // recording: the recording.
        // info: the size and the format of the image.
        // colorModel: the color model.
        private static SKBitmap DrawPage(RecordingPrintTarget recording, SKImageInfo info, ColorModel colorModel)
        {
            RecordedPrintPage page = recording.Pages.Single();
            SKBitmap image = new SKBitmap(info);
            using SKCanvas canvas = new SKCanvas(image);
            canvas.Clear(SKColors.White);
            canvas.Scale(info.Width / page.PaperSize.SizeInHundreths.Width);
            using Skia_GraphicsTarget target = new Skia_GraphicsTarget(canvas, ownCanvas: false, (colorModel == ColorModel.CMYK) ? SwopColorConverter.Instance : null);
            target.PushAntiAliasing(true);
            Assert.That(page.Draw(target), Is.True);
            target.PopAntiAliasing();
            return image;
        }

        // Reads the raster of the only page of a PDF from the images that the page draws, and checks that it draws nothing else, and
        // that the images cover the page once at the resolution of the raster.
        // pdf: the PDF.
        private static SKBitmap ReadRaster(byte[] pdf)
        {
            const float PixelsPerPoint = Dpi / 72F;

            using PdfDocument document = PdfReader.Open(new MemoryStream(pdf), PdfDocumentOpenMode.Import);
            PdfPage page = document.Pages[0];
            Assert.That(document.PageCount, Is.EqualTo(1));
            PdfDictionary images = page.Resources.Elements.GetDictionary("/XObject")!;
            SKBitmap raster = new SKBitmap(new SKImageInfo((int)Math.Round(page.Width.Point * PixelsPerPoint), (int)Math.Round(page.Height.Point * PixelsPerPoint),
                                                           SKColorType.Bgra8888, SKAlphaType.Opaque));
            int pixelCount = 0;
            Matrix3x2 transform = Matrix3x2.Identity;
            Stack<Matrix3x2> transforms = new Stack<Matrix3x2>();
            foreach (COperator operation in ContentReader.ReadContent(page).OfType<COperator>()) {
                switch (operation.OpCode.OpCodeName) {
                    case OpCodeName.q:
                        transforms.Push(transform);
                        break;
                    case OpCodeName.Q:
                        transform = transforms.Pop();
                        break;
                    case OpCodeName.cm:
                        float[] elements = operation.Operands.Select(operand => (operand is CInteger integer) ? integer.Value : (float)((CReal)operand).Value).ToArray();
                        transform = new Matrix3x2(elements[0], elements[1], elements[2], elements[3], elements[4], elements[5]) * transform;
                        break;
                    case OpCodeName.Do:
                        pixelCount += CopyImage(images.Elements.GetDictionary(((CName)operation.Operands[0]).Name)!, transform * Matrix3x2.CreateScale(PixelsPerPoint), raster);
                        break;
                    case OpCodeName.gs:
                    case OpCodeName.rg:
                        break;
                    default:
                        Assert.Fail("The page draws something else than images: " + operation.Name);
                        break;
                }
            }

            Assert.That(pixelCount, Is.EqualTo(raster.Width * raster.Height), "the images cover the page");
            return raster;
        }

        // Copies an image of a PDF to its place on a raster, and returns the number of its pixels.
        // image: the image.
        // transform: takes the unit square, on which a PDF draws an image, to the pixels of the page, whose origin is at the bottom left.
        // raster: the raster.
        private static int CopyImage(PdfDictionary image, Matrix3x2 transform, SKBitmap raster)
        {
            const float Tolerance = 0.01F;

            int width = image.Elements.GetInteger("/Width"), height = image.Elements.GetInteger("/Height");
            Vector2 topLeft = Vector2.Transform(new Vector2(0, 1), transform);
            int left = (int)MathF.Round(topLeft.X), top = (int)MathF.Round(raster.Height - topLeft.Y);
            Assert.That((image.Elements.GetName("/ColorSpace"), image.Elements.GetInteger("/BitsPerComponent")), Is.EqualTo(("/DeviceRGB", 8)));
            Assert.That(new[] { transform.M11, transform.M22, topLeft.X, raster.Height - topLeft.Y }, Is.EqualTo(new float[] { width, height, left, top }).Within(Tolerance), "a pixel of the image is one of the raster");

            byte[] rgb = image.Stream.UnfilteredValue;
            Span<byte> pixels = raster.GetPixelSpan();
            for (int y = 0; y < height; ++y) {
                int source = 3 * width * y, destination = raster.RowBytes * (top + y) + 4 * left;
                for (int x = 0; x < width; ++x, source += 3, destination += 4) {
                    pixels[destination] = rgb[source + 2];
                    pixels[destination + 1] = rgb[source + 1];
                    pixels[destination + 2] = rgb[source];
                    pixels[destination + 3] = 255;
                }
            }
            return width * height;
        }

        // The share of the pixels that differ between two images of the same size and format.
        private static double CompareImages(SKBitmap image, SKBitmap otherImage)
        {
            Assert.That(otherImage.Info, Is.EqualTo(image.Info));
            ReadOnlySpan<int> pixels = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, int>(image.GetPixelSpan());
            ReadOnlySpan<int> otherPixels = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, int>(otherImage.GetPixelSpan());
            int differentCount = 0;
            for (int i = 0; i < pixels.Length; ++i) {
                if (pixels[i] != otherPixels[i])
                    ++differentCount;
            }
            return (double)differentCount / pixels.Length;
        }
    }
}
