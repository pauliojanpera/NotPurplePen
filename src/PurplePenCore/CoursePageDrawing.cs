using System.Collections.Generic;
using System.Drawing;

namespace PurplePen
{
    using PurplePen.Graphics2D;
    using PurplePen.MapModel;

    // Draws the pages of courses, for the PDF export and the printing of courses: the map and the course of a page within its
    // print area. The consecutive pages of a course part share its course layout. A graphics target that writes a vector
    // file gets the map and the course as maps of its document (VectorFileCourseMaps).
    internal class CoursePageDrawing
    {
        private readonly EventDB eventDB;
        private readonly SymbolDB symbolDB;
        private readonly MapDisplay mapDisplay;
        private readonly CourseAppearance appearance;
        private readonly VectorFileCourseMaps vectorFileMaps;
        private CourseDesignator courseDesignator;      // The course part of the page drawn last.
        private CourseLayout layout;                    // The course layout of the course part, which the map display has.

        // Create the drawing of the pages of courses.
        // eventDB: the event.
        // symbolDB: the symbols of the control descriptions.
        // mapDisplay: a map display that holds the map, a clone for the output (MapDisplay.CloneForOutput).
        // appearance: the course appearance.
        public CoursePageDrawing(EventDB eventDB, SymbolDB symbolDB, MapDisplay mapDisplay, CourseAppearance appearance)
        {
            this.eventDB = eventDB;
            this.symbolDB = symbolDB;
            this.mapDisplay = mapDisplay;
            this.appearance = appearance;
            vectorFileMaps = new VectorFileCourseMaps(eventDB, mapDisplay);
        }

        // Draw a page.
        // grTarget: the graphics target, whose origin is the top left corner of the paper, in hundredths of an inch.
        // page: the page.
        // dpi: the resolution of the output, which gives the smallest distance worth drawing.
        public void DrawPage(IGraphicsTarget grTarget, CoursePage page, float dpi)
        {
            SetCourse(page.courseDesignator);
            mapDisplay.SetPrintArea(null);

            Matrix transform = page.CreateMapToPageTransform();
            Matrix inverseTransform = transform.Clone();
            inverseTransform.Invert();
            float minResolution = Geometry.TransformDistance(100F / dpi, inverseTransform);

            grTarget.PushClip(page.PrintedRectangle);
            grTarget.PushTransform(transform);
            IVectorFileTarget vectorFileTarget = grTarget as IVectorFileTarget;
            if (vectorFileTarget != null)
                vectorFileMaps.DrawCourse(vectorFileTarget, layout, page.description, courseDesignator, layout, page.mapRectangle, minResolution);
            else
                mapDisplay.Draw(grTarget, page.mapRectangle, minResolution, null);
            grTarget.PopTransform();
            grTarget.PopClip();
        }

        // The plates that print a page (MapDisplay.FindPlates).
        // page: the page.
        public IReadOnlyList<Colorant> FindPlates(CoursePage page)
        {
            SetCourse(page.courseDesignator);
            return mapDisplay.FindPlates(page.mapRectangle);
        }

        // Give the map display the course part of a page, unless it has it already.
        private void SetCourse(CourseDesignator courseDesignatorOfPage)
        {
            if (layout == null || !courseDesignator.Equals(courseDesignatorOfPage)) {
                courseDesignator = courseDesignatorOfPage;
                layout = CourseOutputPages.CreateCourseLayout(eventDB, symbolDB, mapDisplay, appearance, courseDesignator, mapDisplay.Drawing.Presentation.HasControlDescriptions);
                mapDisplay.SetCourse(layout);
            }
        }
    }
}
