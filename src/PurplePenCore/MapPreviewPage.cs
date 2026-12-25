using System.Drawing;
using System.Threading;

using PurplePen.Graphics2D;
using Matrix = PurplePen.Graphics2D.Matrix;

namespace PurplePen
{
    // A page with the map and a course, which it draws when a view asks for it.
    internal sealed class MapPreviewPage : PreviewPage
    {
        private readonly MapDisplay mapDisplay;
        private readonly RectangleF printedRectangle;
        private readonly Matrix mapToPage, pageToMap;

        // pageNumber, paperSize, courseDesignator: as every page has them.
        // mapDisplay: a map display that has the course and does not change.
        // printedRectangle: the rectangle of the page that has the map.
        // mapToPage: takes the map to the page.
        public MapPreviewPage(int pageNumber, PrintingPaperSize paperSize, CourseDesignator courseDesignator, MapDisplay mapDisplay, RectangleF printedRectangle, Matrix mapToPage)
            : base(pageNumber, paperSize, courseDesignator)
        {
            this.mapDisplay = mapDisplay;
            this.printedRectangle = printedRectangle;
            this.mapToPage = mapToPage;
            pageToMap = mapToPage.Clone();
            pageToMap.Invert();
        }

        public override void Draw(IGraphicsTarget target, RectangleF area, float pixelSize, CancellationToken cancellationToken)
        {
            RectangleF drawnArea = RectangleF.Intersect(area, printedRectangle);
            if (drawnArea.IsEmpty)
                return;

            target.PushClip(printedRectangle);
            target.PushTransform(mapToPage);
            mapDisplay.Draw(target, Geometry.TransformRectangle(pageToMap, drawnArea), Geometry.TransformDistance(pixelSize, pageToMap), cancellationToken.ThrowIfCancellationRequested);
            target.PopTransform();
            target.PopClip();
        }
    }
}
