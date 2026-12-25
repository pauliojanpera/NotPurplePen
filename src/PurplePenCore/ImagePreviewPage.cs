using System.Drawing;
using System.Threading;

using PurplePen.Graphics2D;
using Matrix = PurplePen.Graphics2D.Matrix;

namespace PurplePen
{
    // A page that is an image of the map and a course. A view whose pixels are smaller than those of the image shows the pixels of the image.
    internal sealed class ImagePreviewPage : MapPreviewPage
    {
        private readonly Size size;
        private readonly float dpi;
        private readonly Matrix mapToPixels;

        // pageNumber, courseDesignator, mapDisplay: as of a page with the map.
        // size: the size of the image, in pixels.
        // dpi: the pixels of the image to an inch.
        // mapToPixels: takes the map to the pixels of the image.
        public ImagePreviewPage(int pageNumber, CourseDesignator courseDesignator, MapDisplay mapDisplay, Size size, float dpi, Matrix mapToPixels)
            : base(pageNumber, courseDesignator, mapDisplay, size, new SizeF(dpi, dpi), mapToPixels)
        {
            this.size = size;
            this.dpi = dpi;
            this.mapToPixels = mapToPixels;
        }

        public override void Draw(IGraphicsTarget target, RectangleF area, float pixelSize, CancellationToken cancellationToken)
        {
            float sizeOfImagePixel = 100 / dpi;
            if (pixelSize >= sizeOfImagePixel) {
                base.Draw(target, area, pixelSize, cancellationToken);
                return;
            }

            Rectangle pixels = FindPixels(area, new PointF(), sizeOfImagePixel);
            pixels.Intersect(new Rectangle(new Point(), size));
            if (pixels.IsEmpty)
                return;

            Matrix mapToBitmap = mapToPixels.Clone();
            mapToBitmap.Translate(-pixels.Left, -pixels.Top, MatrixOrder.Append);
            using (IGraphicsBitmap bitmap = Services.BitmapLoader.CreateEmptyBitmap(pixels.Width, pixels.Height)) {
                MapDisplay.Draw(bitmap, mapToBitmap, null, cancellationToken.ThrowIfCancellationRequested);
                target.DrawBitmap(bitmap, GetRectangle(pixels, new PointF(), sizeOfImagePixel), BitmapScaling.NearestNeighbor);
            }
        }
    }
}
