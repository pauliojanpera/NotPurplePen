using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using PurplePen.Tests;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;

namespace PurplePen_Tests.PurplePen
{
    // A printing target that prints to a list of bitmaps, one per page, for testing purposes.
    internal class BitmapPrintingTarget : IPrintingTarget
    {
        const float Dpi = 200F;   // using 200 dpi.
        const float RasterDpi = 400F;   // the resolution of the rasters of the pages.
        const long MaxBandBytes = 80000000;   // the size of the bands of the rasters.

        int currentPage;  // pages start at 1.
        List<SKBitmap> bitmaps = new List<SKBitmap>();
        string documentTitle;

        public SKBitmap[] Bitmaps => bitmaps.ToArray();

        public string DocumentTitle => documentTitle;

        readonly PageRasterizer pageRasterizer;

        // Create a printing target that draws each page directly onto its bitmap.
        public BitmapPrintingTarget()
        {
        }

        // Create a printing target that draws each page the way a printer gets it: into a raster (PageRasterizer),
        // whose bands are then drawn onto the page bitmap.
        // colorModel: the color model of the print.
        public BitmapPrintingTarget(ColorModel colorModel)
        {
            pageRasterizer = new PageRasterizer(colorModel, RasterDpi, MaxBandBytes);
        }

        public void StartPrinting(string documentTitle, int pageCount)
        {
            currentPage = 1;
            this.documentTitle = documentTitle;
        }

        public float GetPrinterDpi()
        {
            return Dpi;
        }

        public void PrintPage(int pageNumber, PrintingPaperSize paperSize, Action<IGraphicsTarget> drawPage)
        {
            Debug.Assert(pageNumber == currentPage, "Page numbers must start at 1 and be printed in order.");

            int width = (int) Math.Round(paperSize.SizeInHundreths.Width * 2);
            int height = (int) Math.Round(paperSize.SizeInHundreths.Height * 2);
            RectangleF drawingRectangle = new RectangleF(0, 0, width / 2F, height / 2F);  // Drawing coordinates are 1/100 of an inch.
            bitmaps.Add(TestRenderingUtils.RenderToBitmap(width, height, drawingRectangle, false, graphicsTarget => {
                graphicsTarget.PushAntiAliasing(true);
                if (pageRasterizer != null)
                    pageRasterizer.Rasterize(paperSize, drawPage, (band, destRect) => graphicsTarget.DrawBitmap(band, destRect, BitmapScaling.HighQuality));
                else
                    drawPage(graphicsTarget);
            }));

            ++currentPage;
        }

        public void EndPrinting()
        {
        }
    }
}
