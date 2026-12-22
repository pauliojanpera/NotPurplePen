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
        public bool PrintUsingPdf { get; }

        /// <inheritdoc/>
        public IPrintingTarget GetPrintingTarget(ColorModel colorModel)
        {
            return Error == null ? new JobTarget(this, colorModel) : throw Error;
        }

        /// <inheritdoc/>
        public Task PrintPdfAsync(string pathName)
        {
            if (Error != null)
                return Task.FromException(Error);
            Pdf = File.ReadAllBytes(pathName);
            Jobs.Add(Path.GetFileName(pathName) + "\n" + Encoding.UTF8.GetString(Pdf));
            return Task.CompletedTask;
        }

        // A printing target whose pages make a job.
        private sealed class JobTarget : IPrintingTarget
        {
            private readonly StandInPrinting printing;
            private readonly StringBuilder job = new StringBuilder();

            public JobTarget(StandInPrinting printing, ColorModel colorModel)
            {
                this.printing = printing;
                job.Append(colorModel).Append('\n');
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
                using DescribedPage page = new DescribedPage(paperSize.SizeInInches);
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
        public IPdfDocumentWriter CreateDocument(string fileName, string title, bool cmykMode)
        {
            return new Document(fileName, title + (cmykMode ? ", CMYK" : ", RGB"));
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
            private readonly List<DescribedPage> pages = new List<DescribedPage>();

            public Document(string fileName, string heading)
            {
                this.fileName = fileName;
                this.heading = heading;
            }

            public IGraphicsTarget BeginPage(SizeF pageSizeInInches)
            {
                DescribedPage page = new DescribedPage(pageSizeInInches);
                pages.Add(page);
                return page.Target;
            }

            public IGraphicsTarget BeginCopiedPage(string pdfImport, int pageImport)
            {
                throw new NotSupportedException();
            }

            public IGraphicsTarget BeginCopiedPartialPage(string pdfImport, int pageImport, SizeF pageSizeInInches, RectangleF partialSourcePageInInches, RectangleF destinationInInches)
            {
                throw new NotSupportedException();
            }

            public void EndPage(IGraphicsTarget graphicsTarget)
            {
                graphicsTarget.Dispose();
            }

            public void Save()
            {
                StringBuilder text = new StringBuilder(heading);
                foreach (DescribedPage page in pages) {
                    text.Append('\n').Append(page.Describe());
                    page.Dispose();
                }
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
        public DescribedPage(SizeF sizeInInches)
        {
            this.sizeInInches = sizeInInches;
            image = new SKBitmap((int)(sizeInInches.Width * 100 * PixelsPerUnit), (int)(sizeInInches.Height * 100 * PixelsPerUnit));
            canvas = new SKCanvas(image);
            canvas.Clear(SKColors.White);
            canvas.Scale(PixelsPerUnit);
            Target = new Skia_GraphicsTarget(canvas, ownCanvas: false);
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
