using PurplePen.Graphics2D;
using PurplePen.MapModel;
using System;
using System.Drawing;

namespace PurplePen
{
    // A printing target that writes a PDF file in which the only content of each page is its raster (PageRasterizer), for a
    // printing that takes a PDF. The printing asks for the printer after it gets the file, so the resolution of the printer is
    // not known.
    public sealed class RasterPdfPrintTarget : IPrintingTarget
    {
        private readonly string pathName;
        private readonly PageRasterizer rasterizer;
        private IPdfDocumentWriter pdfWriter;
        private int pageCount;

        // pathName: the file.
        // colorConverter: gives the RGB values of the colors.
        public RasterPdfPrintTarget(string pathName, IColorConverter colorConverter)
        {
            this.pathName = pathName;
            rasterizer = new PageRasterizer(colorConverter);
        }

        // Raised before each page is drawn, with the number of the page and the number of the pages. An exception ends the print.
        public event Action<int, int> PageStarting;

        public void StartPrinting(string documentTitle, int pageCount)
        {
            this.pageCount = pageCount;
            pdfWriter = Services.PdfWriter.CreateDocument(pathName, documentTitle, cmykMode: false);
            pdfWriter.HasOutputIntent = false;
        }

        public float GetPrinterDpi()
        {
            return rasterizer.Dpi;
        }

        public void PrintPage(int pageNumber, PrintingPaperSize paperSize, Action<IGraphicsTarget> drawPage)
        {
            Size size = rasterizer.GetSize(paperSize);
            pdfWriter.AddImagePage(paperSize.SizeInInches, size, rasterizer.Dpi, pixels => {
                // The file has the page already, so EndPrinting can save it also when this ends the print.
                PageStarting?.Invoke(pageNumber, pageCount);

                byte[] row = new byte[3 * size.Width];
                rasterizer.Rasterize(paperSize, drawPage, (band, rectangle) => {
                    for (int y = 0; y < band.PixelHeight; ++y) {
                        band.CopyRowRgb(y, row);
                        pixels.Write(row);
                    }
                });
            });
        }

        public void EndPrinting()
        {
            pdfWriter.Save();
        }
    }
}
