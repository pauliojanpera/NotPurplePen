using System.Drawing;
using System.Threading;

namespace PurplePen
{
    using PurplePen.Graphics2D;

    // A page of a preview: a page of a print or of a file as it goes out. A view draws it as often as it needs, each time an area of it at
    // the resolution of the view. The coordinates of a page are hundredths of an inch from its top left corner, with y down. Several
    // threads can draw a page at the same time, each onto a target of its own.
    public abstract class PreviewPage
    {
        // pageNumber: the number of the page, starting at 1.
        // paperSize: the size of the page.
        // courseDesignator: the course or the part of a course that the page shows, or null for a page of another content.
        protected PreviewPage(int pageNumber, PrintingPaperSize paperSize, CourseDesignator courseDesignator)
        {
            PageNumber = pageNumber;
            PaperSize = paperSize;
            CourseDesignator = courseDesignator;
        }

        // The number of the page, starting at 1.
        public int PageNumber { get; }

        // The size of the page as it goes out, and thus its orientation.
        public PrintingPaperSize PaperSize { get; }

        // The course that the page shows, with its variation and its part, or null for a page of the control descriptions or of the punch cards.
        public CourseDesignator CourseDesignator { get; }

        // Where the map is on the page, or null for a page without a map.
        public virtual PlaceOfMap PlaceOfMap {
            get { return null; }
        }

        // Draw an area of the page onto a graphics target, whose coordinates are those of the page. The paper is not drawn, so the caller
        // makes the area white first.
        // target: the graphics target.
        // area: the area. The page may draw outside it too.
        // pixelSize: the size of a pixel of the view.
        // cancellationToken: cancels the drawing (an OperationCanceledException is thrown).
        public abstract void Draw(IGraphicsTarget target, RectangleF area, float pixelSize, CancellationToken cancellationToken);
    }
}
