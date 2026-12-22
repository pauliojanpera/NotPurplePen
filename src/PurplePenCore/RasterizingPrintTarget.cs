using PurplePen.Graphics2D;
using PurplePen.MapModel;
using System;

namespace PurplePen
{
    // A printing target that prints each page on another one as its raster (PageRasterizer), which is the only content of the page.
    public sealed class RasterizingPrintTarget : IPrintingTarget
    {
        private readonly IPrintingTarget printingTarget;
        private readonly PageRasterizer rasterizer;
        private int pageCount;

        // printingTarget: the target that gets the rasters.
        // rasterizer: draws the rasters.
        public RasterizingPrintTarget(IPrintingTarget printingTarget, PageRasterizer rasterizer)
        {
            this.printingTarget = printingTarget;
            this.rasterizer = rasterizer;
        }

        // Create a target that writes the rasters into a PDF file, for a printing that takes a PDF. The printing asks for the
        // printer after it gets the file, so the resolution of the printer is not known.
        // pathName: the file.
        // colorModel: the color model of the print.
        public static RasterizingPrintTarget CreatePdf(string pathName, ColorModel colorModel)
        {
            return new RasterizingPrintTarget(new PdfPrintTarget(pathName, cmykMode: false), new PageRasterizer(colorModel));
        }

        // Raised before each page is drawn, with the number of the page and the number of the pages. An exception ends the print.
        public event Action<int, int> PageStarting;

        public void StartPrinting(string documentTitle, int pageCount)
        {
            this.pageCount = pageCount;
            printingTarget.StartPrinting(documentTitle, pageCount);
        }

        public float GetPrinterDpi()
        {
            return rasterizer.Dpi;
        }

        public void PrintPage(int pageNumber, PrintingPaperSize paperSize, Action<IGraphicsTarget> drawPage)
        {
            printingTarget.PrintPage(pageNumber, paperSize, page => {
                PageStarting?.Invoke(pageNumber, pageCount);
                rasterizer.Rasterize(paperSize, drawPage, (band, rectangle) => page.DrawBitmap(band, rectangle, BitmapScaling.NearestNeighbor));
            });
        }

        public void EndPrinting()
        {
            printingTarget.EndPrinting();
        }
    }
}
