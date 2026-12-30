using System;
using System.Drawing;
using System.Threading;

using PurplePen.Graphics2D;
using Matrix = PurplePen.Graphics2D.Matrix;

namespace PurplePen
{
    // A page with the map and a course, which it draws when a view asks for it.
    internal class MapPreviewPage : PreviewPage
    {
        private readonly RectangleF printedRectangle;
        private readonly Matrix mapToPage, pageToMap;
        private readonly float dpi;

        // Make a page on paper.
        // pageNumber, paperSize, courseDesignator: as every page has them.
        // mapDisplay: a map display that has the course and does not change.
        // printedRectangle: the rectangle of the page that has the map.
        // mapToPage: takes the map to the page.
        // dpi: the resolution of the output. A view with larger pixels shows the same details, for example the gaps of the dashes.
        public MapPreviewPage(int pageNumber, PrintingPaperSize paperSize, CourseDesignator courseDesignator, MapDisplay mapDisplay, RectangleF printedRectangle, Matrix mapToPage, float dpi)
            : base(pageNumber, paperSize, courseDesignator)
        {
            MapDisplay = mapDisplay;
            this.printedRectangle = printedRectangle;
            this.mapToPage = mapToPage;
            this.dpi = dpi;
            pageToMap = mapToPage.Clone();
            pageToMap.Invert();
            PlaceOfMap = new PlaceOfMap(printedRectangle, mapToPage);
        }

        // Make a page that is an image, whose pixels fill the page.
        // pageNumber, courseDesignator, mapDisplay: as of a page on paper.
        // size: the size of the image, in pixels.
        // pixelsPerInch: the pixels of the image to an inch, across and down.
        // mapToPixels: takes the map to the pixels of the image.
        public MapPreviewPage(int pageNumber, CourseDesignator courseDesignator, MapDisplay mapDisplay, Size size, SizeF pixelsPerInch, Matrix mapToPixels)
            : this(pageNumber, new PrintingPaperSize(size.Width * 100 / pixelsPerInch.Width, size.Height * 100 / pixelsPerInch.Height), courseDesignator, mapDisplay,
                   new RectangleF(0, 0, size.Width * 100 / pixelsPerInch.Width, size.Height * 100 / pixelsPerInch.Height), CreateMapToPage(mapToPixels, pixelsPerInch), pixelsPerInch.Width)
        {
        }

        private static Matrix CreateMapToPage(Matrix mapToPixels, SizeF pixelsPerInch)
        {
            Matrix mapToPage = mapToPixels.Clone();
            mapToPage.Scale(100 / pixelsPerInch.Width, 100 / pixelsPerInch.Height, MatrixOrder.Append);
            return mapToPage;
        }

        protected MapDisplay MapDisplay { get; }

        public override PlaceOfMap PlaceOfMap { get; }

        public override void Draw(IGraphicsTarget target, RectangleF area, float pixelSize, CancellationToken cancellationToken)
        {
            RectangleF printedArea = RectangleF.Intersect(area, printedRectangle);
            if (printedArea.IsEmpty)
                return;

            // The map display draws whole pixels of the view. The screened view takes their size, and draws at the resolution of its device.
            RectangleF drawnArea = GetRectangle(FindPixels(printedArea, area.Location, pixelSize), area.Location, pixelSize);
            float resolution = (MapDisplay.Drawing.ScreenedView != null) ? pixelSize : Math.Min(pixelSize, 100 / dpi);
            target.PushClip(printedRectangle);
            target.PushTransform(mapToPage);
            MapDisplay.Draw(target, Geometry.TransformRectangle(pageToMap, drawnArea), Geometry.TransformDistance(resolution, pageToMap), cancellationToken.ThrowIfCancellationRequested);
            target.PopTransform();
            target.PopClip();
        }

        // Find the pixels that a rectangle of the page touches.
        // rectangle: the rectangle.
        // origin: the corner of the first pixel.
        // pixelSize: the size of a pixel.
        protected static Rectangle FindPixels(RectangleF rectangle, PointF origin, float pixelSize)
        {
            return Rectangle.FromLTRB((int)Math.Floor((rectangle.Left - origin.X) / pixelSize), (int)Math.Floor((rectangle.Top - origin.Y) / pixelSize),
                                      (int)Math.Ceiling((rectangle.Right - origin.X) / pixelSize), (int)Math.Ceiling((rectangle.Bottom - origin.Y) / pixelSize));
        }

        // The rectangle of the page that pixels cover.
        // pixels: the pixels.
        // origin, pixelSize: as they find the pixels.
        protected static RectangleF GetRectangle(Rectangle pixels, PointF origin, float pixelSize)
        {
            return new RectangleF(origin.X + pixels.Left * pixelSize, origin.Y + pixels.Top * pixelSize, pixels.Width * pixelSize, pixels.Height * pixelSize);
        }
    }
}
