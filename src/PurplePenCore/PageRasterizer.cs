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

        // The maximum size of a band, in bytes, for the pages of a printer.
        private const long DefaultMaxBandBytes = 48L * 1024 * 1024;

        private readonly IColorConverter colorConverter;
        private readonly long maxBandBytes;

        // colorModel: the color model of the print. With CMYK, the CMYK values of the colors convert with the SWOP profile.
        // printerDpi: the resolution of the printer in dots per inch, or 0 when it is not known.
        // maxBandBytes: the maximum size of a band, in bytes.
        public PageRasterizer(ColorModel colorModel, float printerDpi = 0, long maxBandBytes = DefaultMaxBandBytes)
        {
            colorConverter = colorModel.GetColorConverter();
            this.maxBandBytes = maxBandBytes;

            // The resolution of the printer divided by the smallest whole number that brings it to at most the highest
            // resolution, so that each pixel covers a whole number of printer dots.
            Dpi = (printerDpi > 0) ? printerDpi / Math.Max(1, (int)Math.Ceiling(printerDpi / MaxDpi)) : DefaultDpi;
        }

        // The resolution of the rasters, in pixels to an inch.
        public float Dpi { get; }

        // The unit of a page is a hundredth of an inch.
        private float PixelsPerHundredth => Dpi / 100F;

        // The size of the raster of a page, in pixels.
        // paperSize: the size of the page.
        public Size GetSize(PrintingPaperSize paperSize)
        {
            SizeF size = paperSize.SizeInHundreths;
            return new Size(Math.Max(1, (int)Math.Ceiling(size.Width * PixelsPerHundredth)), Math.Max(1, (int)Math.Ceiling(size.Height * PixelsPerHundredth)));
        }

        // Draw a page into a raster, a horizontal band at a time, so that a large page does not take much memory. The page is
        // drawn once for each band.
        // paperSize: the size of the page.
        // drawPage: draws the page, in hundredths of an inch from the top-left corner of the paper.
        // drawBand: draws a band onto the output, at a rectangle in the units of the page. The bands come from the top, each pixel
        //   of a band is opaque, and the band is disposed after the call.
        public void Rasterize(PrintingPaperSize paperSize, Action<IGraphicsTarget> drawPage, Action<IGraphicsBitmap, RectangleF> drawBand)
        {
            Size size = GetSize(paperSize);
            int bandHeight = (int)Math.Clamp(maxBandBytes / (size.Width * 4L), 1, size.Height);

            for (int top = 0; top < size.Height; top += bandHeight) {
                int rows = Math.Min(bandHeight, size.Height - top);
                using (IGraphicsBitmap band = Services.BitmapLoader.CreateEmptyBitmap(size.Width, rows, Color.White)) {
                    using (IBitmapGraphicsTarget target = band.GetGraphicsTarget(false, colorConverter)) {
                        target.PushTransform(new Matrix(PixelsPerHundredth, 0, 0, PixelsPerHundredth, 0, -top));
                        target.PushAntiAliasing(true);
                        drawPage(target);
                        target.PopAntiAliasing();
                        target.PopTransform();
                        target.FinishBitmap();
                    }
                    drawBand(band, new RectangleF(0, top / PixelsPerHundredth, size.Width / PixelsPerHundredth, rows / PixelsPerHundredth));
                }
            }
        }
    }
}
