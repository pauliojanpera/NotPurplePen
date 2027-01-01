// PrintAndExportStart.cs
//
// The content and the format of a command of the File menu that prints or exports.

using System.Collections.Generic;
using System.Linq;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The content and the format with which a command opens the recipe panel for one run. The destination follows from the format. When the
    /// start has several formats, it is the one that the user used last, or the first one.
    /// </summary>
    public sealed class PrintAndExportStart
    {
        /// <summary>The courses and the map to the printer.</summary>
        public static PrintAndExportStart PrintCourses { get; } = new PrintAndExportStart(PrintContent.CoursesAndMap, PrintFormat.Raster);

        /// <summary>The control descriptions to the printer.</summary>
        public static PrintAndExportStart PrintDescriptions { get; } = new PrintAndExportStart(PrintContent.Descriptions, PrintFormat.Raster);

        /// <summary>The punch cards to the printer.</summary>
        public static PrintAndExportStart PrintPunchCards { get; } = new PrintAndExportStart(PrintContent.PunchCards, PrintFormat.Raster);

        /// <summary>The courses and the map into PDF files.</summary>
        public static PrintAndExportStart CoursePdf { get; } = new PrintAndExportStart(PrintContent.CoursesAndMap, PrintFormat.Pdf);

        /// <summary>The control descriptions into a PDF file.</summary>
        public static PrintAndExportStart DescriptionPdf { get; } = new PrintAndExportStart(PrintContent.Descriptions, PrintFormat.Pdf);

        /// <summary>The punch cards into a PDF file.</summary>
        public static PrintAndExportStart PunchCardPdf { get; } = new PrintAndExportStart(PrintContent.PunchCards, PrintFormat.Pdf);

        /// <summary>The courses and the map into SVG files.</summary>
        public static PrintAndExportStart CourseSvg { get; } = new PrintAndExportStart(PrintContent.CoursesAndMap, PrintFormat.Svg);

        /// <summary>The courses and the map into image files.</summary>
        public static PrintAndExportStart CourseImages { get; } = new PrintAndExportStart(PrintContent.CoursesAndMap, PrintFormat.Png, PrintFormat.Jpeg, PrintFormat.Gif, PrintFormat.SeparatedTiff);

        /// <summary>The courses into OCAD files or OpenOrienteering Mapper files, which have a link to the map.</summary>
        public static PrintAndExportStart CourseMapFiles { get; } = new PrintAndExportStart(PrintContent.CoursesAndMap, PrintFormat.MapFile);

        /// <summary>The courses into an IOF XML file.</summary>
        public static PrintAndExportStart IofXml { get; } = new PrintAndExportStart(PrintContent.Courses, PrintFormat.IofXml);

        /// <summary>The courses into a GPX file.</summary>
        public static PrintAndExportStart Gpx { get; } = new PrintAndExportStart(PrintContent.Courses, PrintFormat.Gpx);

        /// <summary>The courses into KML files.</summary>
        public static PrintAndExportStart Kml { get; } = new PrintAndExportStart(PrintContent.Courses, PrintFormat.Kml);

        /// <summary>The courses and an image of the map into RouteGadget files.</summary>
        public static PrintAndExportStart RouteGadget { get; } = new PrintAndExportStart(PrintContent.CoursesAndMap, PrintFormat.RouteGadget);

        private readonly PrintFormat[] formats;

        // content: the content.
        // formats: the formats, the default first.
        private PrintAndExportStart(PrintContent content, params PrintFormat[] formats)
        {
            Content = content;
            this.formats = formats;
        }

        /// <summary>The content.</summary>
        public PrintContent Content { get; }

        /// <summary>
        /// Selects the routes that have the formats of the start, the default first.
        /// </summary>
        /// <param name="routes">The routes of the content.</param>
        public IEnumerable<PrintRoute> SelectRoutes(IEnumerable<PrintRoute> routes)
        {
            return formats.SelectMany(format => routes.Where(route => route.Format == format));
        }
    }
}
