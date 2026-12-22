// WindowsPrinter.cs
//
// Prints to a Windows printer through the Windows Forms printing API (PrintDocument),
// as an IPrintingTarget. Ported from the WinForms PurplePen/WinFormsPrinter.cs.
//
// Unlike the WinForms version, pages are drawn with Skia rather than GDI+, because
// everything else in the Avalonia app (bitmaps, fonts, font fallback, text metrics) is
// Skia-based. Each page is drawn into a raster, as on the other platforms (PageRasterizer),
// and the bands of the raster are drawn onto the printer's Graphics. The output is
// therefore always raster.
//
// Only compiled when targeting Windows (see AvPurplePen.csproj).

using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Printing;
using System.Runtime.InteropServices;

namespace AvPurplePen.Platform.Windows
{
    /// <summary>
    /// Abstracts the Windows Forms printing API as an IPrintingTarget, rasterizing each page with Skia.
    /// </summary>
    internal class WindowsPrinter : IPrintingTarget
    {
        private readonly PrinterSettings printerSettings;
        private readonly ColorModel colorModel;
        private string documentTitle = "";
        private int currentPage;
        private readonly List<DocumentPage> documentPages = new List<DocumentPage>();

        // A page to print: its paper size, and the function that draws it.
        private sealed class DocumentPage
        {
            public DocumentPage(PrintingPaperSize paperSize, Action<IGraphicsTarget> drawPage)
            {
                PaperSize = paperSize;
                DrawPage = drawPage;
            }

            public PrintingPaperSize PaperSize { get; }
            public Action<IGraphicsTarget> DrawPage { get; }
        }

        /// <summary>
        /// Create a printing target for a printer.
        /// </summary>
        /// <param name="printerSettings">The printer and its settings. Not copied, so the caller must not change it later.</param>
        /// <param name="colorModel">The color model used to render the pages.</param>
        public WindowsPrinter(PrinterSettings printerSettings, ColorModel colorModel)
        {
            this.printerSettings = printerSettings;
            this.colorModel = colorModel;
        }

        // The WinForms printing model uses a PrintDocument that raises events to perform the printing.
        // In order to fit this into the IPrintingTarget model, we basically just save information
        // for each page, and then do all the printing when EndPrinting is called. Each page is saved
        // as a DocumentPage object. Note that we aren't saving the actual images or page content, but just
        // delegates to functions that will draw the page when called.

        /// <summary>
        /// Called at the beginning of printing.
        /// </summary>
        /// <param name="documentTitle">The document name shown in the print queue.</param>
        /// <param name="pageCount">The number of pages that will be printed.</param>
        public void StartPrinting(string documentTitle, int pageCount)
        {
            this.documentTitle = documentTitle;
            currentPage = 0;
            documentPages.Clear();
        }

        /// <summary>
        /// Gets the resolution pages are rendered at: the rasterization resolution for this printer.
        /// </summary>
        public float GetPrinterDpi()
        {
            // Always check if the printer is valid before querying
            if (printerSettings.IsValid) {
                using (Graphics g = printerSettings.CreateMeasurementGraphics()) {
                    return CreateRasterizer(g).Dpi;
                }
            }
            else {
                return new PageRasterizer(colorModel).Dpi;
            }
        }

        /// <summary>
        /// Saves a page to print when EndPrinting is called.
        /// </summary>
        /// <param name="pageNumber">The page number, starting at 1. Pages must be printed in order.</param>
        /// <param name="paperSize">The paper size (and orientation) of the page.</param>
        /// <param name="drawPage">Draws the page, in hundredths of an inch from the top-left corner of the paper.</param>
        public void PrintPage(int pageNumber, PrintingPaperSize paperSize, Action<IGraphicsTarget> drawPage)
        {
            Debug.Assert(pageNumber == documentPages.Count + 1, "Pages must be printed in order, and page numbers must be sequential starting at 1.");
            documentPages.Add(new DocumentPage(paperSize, drawPage));
        }

        /// <summary>
        /// Does the actual printing: creates a PrintDocument, sets up the event handlers, and
        /// calls Print on it. Exceptions from the printing propagate to the caller.
        /// </summary>
        public void EndPrinting()
        {
            try {
                if (documentPages.Count == 0)
                    return;

                using (PrintDocument printDocument = new PrintDocument()) {
                    printDocument.DocumentName = documentTitle;
                    printDocument.PrinterSettings = printerSettings;

                    printDocument.QueryPageSettings += PrintDocument_QueryPageSettings;
                    printDocument.PrintPage += PrintDocument_PrintPage;

                    currentPage = 0;
                    printDocument.Print();
                }
            }
            finally {
                documentPages.Clear();
            }
        }

        // Event called from the PrintDocument when it needs to know the page settings for a page.
        private void PrintDocument_QueryPageSettings(object sender, QueryPageSettingsEventArgs e)
        {
            PrintingPaperSize paperSize = documentPages[currentPage].PaperSize;
            e.PageSettings.PaperSize = WinformsPaperSize(paperSize, e.PageSettings.PrinterSettings.PaperSizes);
            e.PageSettings.Landscape = paperSize.Landscape;
        }

        // Event called from the PrintDocument when it needs to print a page.
        private void PrintDocument_PrintPage(object sender, PrintPageEventArgs e)
        {
            Graphics g = e.Graphics!;
            DocumentPage page = documentPages[currentPage];

            // The printer's graphics context is offset by the hard margin of the printer; translate so that
            // (0,0) is the top-left corner of the paper. The units are hundredths of an inch.
            g.TranslateTransform(-e.PageSettings.HardMarginX, -e.PageSettings.HardMarginY);

            DrawRasterizedPage(g, page);

            // Update page count.
            ++currentPage;
            e.HasMorePages = (currentPage < documentPages.Count);
#if PORTING
            // Deal with pausing after each page if that option is set (WinForms StopAfterEachPage).
            // Maybe this goes into IPrintable in some way?
#endif
        }

        // Draw the raster of a page onto the printer's graphics.
        // g: the printer graphics, transformed so (0,0) is the top-left of the paper, in hundredths of an inch.
        // page: the page to print; it draws in hundredths of an inch from the top-left of the paper.
        private void DrawRasterizedPage(Graphics g, DocumentPage page)
        {
            // Each raster pixel covers a whole number of printer dots, so nearest-neighbor scaling
            // is exact and keeps the band edges from blending into each other.
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;

            CreateRasterizer(g).Rasterize(page.PaperSize, page.DrawPage, (band, destRect) => {
                // On Windows, Skia bitmaps have the same memory layout as GDI+ 32bpp formats, so GDI+ can use the
                // pixels directly. The band is opaque, so its alpha is ignored.
                SKBitmap pixels = ((Skia_Bitmap)band).Bitmap;
                using (Bitmap gdiBand = new Bitmap(pixels.Width, pixels.Height, pixels.RowBytes, PixelFormat.Format32bppRgb, pixels.GetPixels())) {
                    g.DrawImage(gdiBand, destRect, new RectangleF(0, 0, pixels.Width, pixels.Height), GraphicsUnit.Pixel);
                }
            });
        }

        // Create the rasterizer for the resolution of a printer.
        // g: the printer graphics.
        private PageRasterizer CreateRasterizer(Graphics g)
        {
            return new PageRasterizer(colorModel, Math.Max(g.DpiX, g.DpiY));
        }

        // Get the WinForms PaperSize object corresponding to the given PrintingPaperSize.
        // Note that we can't just create a new PaperSize object, but instead need to find the
        // one in the printer's PaperSizes collection that matches the given size, because
        // that's how the WinForms printing API works.
        private PaperSize WinformsPaperSize(PrintingPaperSize paperSize, PrinterSettings.PaperSizeCollection paperSizes)
        {
            // The papersize we want, in portait orientation (since the printer's PaperSizes are in portrait orientation).
            // We will set the Landscape property of the PageSettings to true if we want landscape.
            PrintingPaperSize portraitTargetSize = new PrintingPaperSize(false, paperSize);
            int targetWidth = (int)Math.Round(portraitTargetSize.SizeInHundreths.Width);
            int targetHeight = (int)Math.Round(portraitTargetSize.SizeInHundreths.Height);
            string targetName = portraitTargetSize.Name;

            // First try for exact match on name and dimensions
            foreach (PaperSize supportedSize in paperSizes) {
                if (string.Equals(supportedSize.Kind.ToString(), targetName, StringComparison.InvariantCultureIgnoreCase) &&
                    supportedSize.Width == targetWidth && supportedSize.Height == targetHeight) {
                    return supportedSize;
                }
            }

            // Next for exact match on dimensions only
            foreach (PaperSize supportedSize in paperSizes) {
                if (supportedSize.Width == targetWidth && supportedSize.Height == targetHeight) {
                    return supportedSize;
                }
            }

            // Create a custom size.
            return new PaperSize("Custom", targetWidth, targetHeight);
        }
    }
}
