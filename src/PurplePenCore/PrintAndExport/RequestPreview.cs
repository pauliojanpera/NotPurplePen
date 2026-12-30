using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace PurplePen
{
    using PurplePen.Graphics2D;

    // The preview of a request: its pages as they go out (PrintAndExportRunner.CreatePreview). The caller disposes it when no view shows it
    // any more. A page whose drawing goes on then ends it safely.
    public sealed class RequestPreview : IDisposable
    {
        private readonly IDisposable recording;

        // pages: the pages, in the order in which they go out.
        // colorConverter: gives the RGB values of the colors of the pages.
        // recording: the recording that has the pages, or null.
        internal RequestPreview(IReadOnlyList<PreviewPage> pages, IColorConverter colorConverter, IDisposable recording = null)
        {
            Pages = pages;
            ColorConverter = colorConverter;
            this.recording = recording;
        }

        // Make the preview of a request that has no pages because of an error.
        // error: the error.
        internal RequestPreview(Exception error)
        {
            Pages = Array.Empty<PreviewPage>();
            Error = error;
        }

        // The pages, in the order in which they go out.
        public IReadOnlyList<PreviewPage> Pages { get; }

        // Gives the RGB values of the colors of the pages, which are those of the output.
        public IColorConverter ColorConverter { get; }

        // Why there are no pages, or null.
        public Exception Error { get; }

        // Find the page of a part of a course that has a place of the map. Returns its index, that of the first page of the part when none of them has the
        // place, or 0 when no page has the part apart from the others.
        // course: the course with its part, or with all its parts.
        // place: the place, in map coordinates.
        public int FindPage(CourseDesignator course, PointF place)
        {
            List<int> pagesOfPart = Enumerable.Range(0, Pages.Count).Where(index => course.AllParts || (Pages[index].CourseDesignator?.AllParts == false && Pages[index].CourseDesignator.Part == course.Part)).ToList();
            return pagesOfPart.Where(index => Pages[index].PlaceOfMap?.Has(place) == true).Concat(pagesOfPart).FirstOrDefault();
        }

        public void Dispose()
        {
            recording?.Dispose();
        }
    }
}
