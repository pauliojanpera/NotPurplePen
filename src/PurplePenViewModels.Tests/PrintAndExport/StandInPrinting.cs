// StandInPrinting.cs
//
// A stand-in for the printing of the platform and one for the writer of PDF files. Both describe the pages that they get, so
// that a test can compare the pages of two prints.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// The printing of a platform, which keeps a description of each print job: its name, its colors, and the size and the
    /// image of each page.
    /// </summary>
    internal sealed class StandInPrinting : IDocumentPrinting
    {
        /// <summary>
        /// Creates the printing.
        /// </summary>
        /// <param name="printUsingPdf">Whether the platform takes the pages as a PDF, as Linux and macOS do.</param>
        public StandInPrinting(bool printUsingPdf)
        {
            PrintUsingPdf = printUsingPdf;
        }

        /// <summary>The print jobs.</summary>
        public List<string> Jobs { get; } = new List<string>();

        /// <summary>The PDF of the last print job, or null.</summary>
        public byte[]? Pdf { get; private set; }

        /// <summary>An error with which the printing fails, or null.</summary>
        public Exception? Error { get; set; }

        /// <summary>Completes when the user has answered the dialog of the platform, which gets the PDF.</summary>
        public Task Answer { get; set; } = Task.CompletedTask;

        /// <inheritdoc/>
        public bool CanChangePrinter => !PrintUsingPdf;

        /// <inheritdoc/>
        public string CurrentPrinterName { get; private set; } = "Printer 1";

        /// <inheritdoc/>
        public Task<bool> ChangePrinterDialogAsync()
        {
            CurrentPrinterName = "Printer 2";
            return Task.FromResult(true);
        }

        /// <inheritdoc/>
        public bool PrintUsingPdf { get; set; }

        /// <inheritdoc/>
        public IPrintingTarget GetPrintingTarget(IColorConverter colorConverter)
        {
            return Error == null ? new JobTarget(this, colorConverter) : throw Error;
        }

        /// <inheritdoc/>
        public Task PrintPdfAsync(string pathName)
        {
            if (Error != null)
                return Task.FromException(Error);
            Pdf = File.ReadAllBytes(pathName);
            Jobs.Add(Path.GetFileName(pathName) + "\n" + Encoding.UTF8.GetString(Pdf));
            return Answer;
        }

        // A printing target whose pages make a job.
        private sealed class JobTarget : IPrintingTarget
        {
            private readonly StandInPrinting printing;
            private readonly IColorConverter colorConverter;
            private readonly StringBuilder job = new StringBuilder();

            public JobTarget(StandInPrinting printing, IColorConverter colorConverter)
            {
                this.printing = printing;
                this.colorConverter = colorConverter;
            }

            public void StartPrinting(string documentTitle, int pageCount)
            {
                job.Append(documentTitle).Append(", ").Append(pageCount).Append('\n');
            }

            public float GetPrinterDpi()
            {
                return PdfPrintTarget.PdfDpi;
            }

            public void PrintPage(int pageNumber, PrintingPaperSize paperSize, Action<IGraphicsTarget> drawPage)
            {
                using DescribedPage page = new DescribedPage(paperSize.SizeInInches, colorConverter);
                drawPage(page.Target);
                job.Append(page.Describe()).Append('\n');
            }

            public void EndPrinting()
            {
                printing.Jobs.Add(job.ToString());
            }
        }
    }

    /// <summary>
    /// A writer of PDF files that writes a description of each page in place of a PDF.
    /// </summary>
    internal sealed class StandInPdfWriter : IPdfWriter
    {
        /// <inheritdoc/>
        public IPdfDocumentWriter CreateDocument(string fileName, string title, bool cmykMode, IColorConverter? colorConverter = null)
        {
            return new Document(fileName, title + (cmykMode ? ", CMYK" : ", RGB"), colorConverter);
        }

        /// <inheritdoc/>
        public bool CanReadPdfPage(string pdfImport, int pageImport)
        {
            return false;
        }

        // A document, which describes its pages when it is saved.
        private sealed class Document : IPdfDocumentWriter
        {
            private readonly string fileName;
            private readonly string heading;
            private readonly IColorConverter? colorConverter;
            private readonly List<Func<string>> describePages = new List<Func<string>>();

            public Document(string fileName, string heading, IColorConverter? colorConverter)
            {
                this.fileName = fileName;
                this.heading = heading;
                this.colorConverter = colorConverter;
            }

            public IGraphicsTarget BeginPage(SizeF pageSizeInInches)
            {
                DescribedPage page = new DescribedPage(pageSizeInInches, colorConverter);
                describePages.Add(() => {
                    using (page)
                        return page.Describe();
                });
                return page.Target;
            }

            public void AddImagePage(SizeF pageSizeInInches, Size imageSize, float dpi, Action<Stream> writePixels)
            {
                using MemoryStream stream = new MemoryStream(3 * imageSize.Width * imageSize.Height);
                writePixels(stream);
                byte[] pixels = stream.GetBuffer();
                bool isBlank = Array.TrueForAll(pixels, value => value == 255);
                string description = FormattableString.Invariant($"{pageSizeInInches.Width} x {pageSizeInInches.Height}, image {imageSize} at {dpi} dpi, {(isBlank ? "blank" : Convert.ToHexString(SHA256.HashData(pixels)))}");
                describePages.Add(() => description);
            }

            public IGraphicsTarget BeginCopiedPage(string pdfImport, int pageImport)
            {
                throw new NotSupportedException();
            }

            public IGraphicsTarget BeginCopiedPartialPage(string pdfImport, int pageImport, SizeF pageSizeInInches, RectangleF partialSourcePageInInches, RectangleF destinationInInches, bool isTurned = false)
            {
                throw new NotSupportedException();
            }

            public bool WriteMapContent { get; set; } = true;

            public bool HasOutputIntent { get; set; } = true;

            public void EndPage(IGraphicsTarget graphicsTarget)
            {
                graphicsTarget.Dispose();
            }

            public void Save()
            {
                StringBuilder text = new StringBuilder(heading).Append(WriteMapContent ? ", with map content" : ", without map content");
                foreach (Func<string> describePage in describePages)
                    text.Append('\n').Append(describePage());
                File.WriteAllText(fileName, text.ToString());
            }
        }
    }

    /// <summary>
    /// A page that is drawn into a small image, which its description has as a hash.
    /// </summary>
    internal sealed class DescribedPage : IDisposable
    {
        private const float PixelsPerUnit = 0.5F;      // The units of a page are hundredths of an inch.

        private readonly SizeF sizeInInches;
        private readonly SKBitmap image;
        private readonly SKCanvas canvas;

        /// <summary>
        /// Begins a white page.
        /// </summary>
        /// <param name="sizeInInches">The size of the page.</param>
        /// <param name="colorConverter">Gives the RGB values of the colors, or null for the default conversion.</param>
        public DescribedPage(SizeF sizeInInches, IColorConverter? colorConverter = null)
        {
            this.sizeInInches = sizeInInches;
            image = new SKBitmap((int)(sizeInInches.Width * 100 * PixelsPerUnit), (int)(sizeInInches.Height * 100 * PixelsPerUnit));
            canvas = new SKCanvas(image);
            canvas.Clear(SKColors.White);
            canvas.Scale(PixelsPerUnit);
            Target = new Skia_GraphicsTarget(canvas, ownCanvas: false, colorConverter);
        }

        /// <summary>The target on which the page is drawn.</summary>
        public IGraphicsTarget Target { get; }

        /// <summary>
        /// Describes the page: its size, whether something is drawn on it, and the hash of its image.
        /// </summary>
        public string Describe()
        {
            canvas.Flush();
            bool isBlank = Array.TrueForAll(image.Pixels, pixel => pixel == SKColors.White);
            return FormattableString.Invariant($"{sizeInInches.Width} x {sizeInInches.Height}, {(isBlank ? "blank" : Convert.ToHexString(SHA256.HashData(image.Bytes)))}");
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            Target.Dispose();
            canvas.Dispose();
            image.Dispose();
        }
    }
}
