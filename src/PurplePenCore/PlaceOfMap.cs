using System.Drawing;

using PurplePen.Graphics2D;
using Matrix = PurplePen.Graphics2D.Matrix;

namespace PurplePen
{
    // Where the map is on a page (PreviewPage), so that a view of the page and the map view can show the same place at the same size. The coordinates
    // of the map are millimeters of the map, and those of the page are hundredths of an inch.
    public sealed class PlaceOfMap
    {
        private const float MillimetersOfHundredth = 0.254F;

        private readonly RectangleF printedRectangle;
        private readonly Matrix mapToPage, pageToMap;

        // printedRectangle: the rectangle of the page that has the map.
        // mapToPage: takes the map to the page.
        public PlaceOfMap(RectangleF printedRectangle, Matrix mapToPage)
        {
            this.printedRectangle = printedRectangle;
            this.mapToPage = mapToPage.Clone();
            pageToMap = mapToPage.Clone();
            pageToMap.Invert();
            Enlargement = Geometry.TransformDistance(1, mapToPage) * MillimetersOfHundredth;
        }

        // The millimeters of the page to a millimeter of the map.
        public float Enlargement { get; }

        // Find a point of the map on the page, and a point of the page on the map. The point can be beside the printed map.
        public PointF FindOnPage(PointF pointOnMap)
        {
            return Geometry.TransformPoint(pointOnMap, mapToPage);
        }

        public PointF FindOnMap(PointF pointOnPage)
        {
            return Geometry.TransformPoint(pointOnPage, pageToMap);
        }

        // Does the page have a point of the map?
        public bool Has(PointF pointOnMap)
        {
            return printedRectangle.Contains(FindOnPage(pointOnMap));
        }
    }
}
