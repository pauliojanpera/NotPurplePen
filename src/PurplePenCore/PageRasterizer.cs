using PurplePen.Graphics2D;
using PurplePen.MapModel;
using System;
using System.Drawing;

namespace PurplePen
{
    // Draws the pages of a print into rasters, the same for the printing of each platform: the resolution comes from the printer,
    // the color conversion from the color model of the print, and the rendering mode from the drawing of the page. The colors of
    // the raster are RGB.
    public sealed class PageRasterizer
    {
        // The highest resolution of a raster, and the one for a printer whose resolution is not known, in pixels to an inch.
        private const float MaxDpi = 720F;
        private const float DefaultDpi = 600F;

        // The maximum size of a band, in bytes.
        private const long MaxBandBytes = 48L * 1024 * 1024;

        private readonly IColorConverter colorConverter;

        // colorModel: the color model of the print. With CMYK, the CMYK values of the colors convert with the SWOP profile.
        // printerDpi: the resolution of the printer in dots per inch, or 0 when it is not known.
        public PageRasterizer(ColorModel colorModel, float printerDpi = 0)
        {
            colorConverter = (colorModel == ColorModel.CMYK) ? SwopColorConverter.Instance : null;

            // The resolution of the printer divided by the smallest whole number that brings it to at most the highest
            // resolution, so that each pixel covers a whole number of printer dots.
            Dpi = (printerDpi > 0) ? printerDpi / Math.Max(1, (int)Math.Ceiling(printerDpi / MaxDpi)) : DefaultDpi;
        }

        // The resolution of the rasters, in pixels to an inch.
        public float Dpi { get; }

        // Draw a page into a raster, a horizontal band at a time, so that a large page does not take much memory. The page is
        // drawn once for each band.
        // paperSize: the size of the page.
        // drawPage: draws the page, in hundredths of an inch from the top-left corner of the paper.
        // drawBand: draws a band onto the output, at a rectangle in the units of the page. The band is an opaque bitmap, which is
        //   disposed after the call.
        public void Rasterize(PrintingPaperSize paperSize, Action<IGraphicsTarget> drawPage, Action<IGraphicsBitmap, RectangleF> drawBand)
        {
            float pixelsPerHundredth = Dpi / 100F;
            int width = Math.Max(1, (int)Math.Ceiling(paperSize.SizeInHundreths.Width * pixelsPerHundredth));
            int height = Math.Max(1, (int)Math.Ceiling(paperSize.SizeInHundreths.Height * pixelsPerHundredth));
            int bandHeight = (int)Math.Clamp(MaxBandBytes / (width * 4L), 1, height);

            for (int top = 0; top < height; top += bandHeight) {
                int rows = Math.Min(bandHeight, height - top);
                using (IGraphicsBitmap band = Services.BitmapLoader.CreateEmptyBitmap(width, rows, Color.White)) {
                    using (IBitmapGraphicsTarget target = band.GetGraphicsTarget(false, colorConverter)) {
                        target.PushTransform(new Matrix(pixelsPerHundredth, 0, 0, pixelsPerHundredth, 0, -top));
                        target.PushAntiAliasing(true);
                        drawPage(target);
                        target.PopAntiAliasing();
                        target.PopTransform();
                        target.FinishBitmap();
                    }
                    drawBand(band, new RectangleF(0, top / pixelsPerHundredth, width / pixelsPerHundredth, rows / pixelsPerHundredth));
                }
            }
        }
    }
}
