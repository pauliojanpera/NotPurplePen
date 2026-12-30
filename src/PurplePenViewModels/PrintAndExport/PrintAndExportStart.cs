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
        /// <summary>The course maps to the printer.</summary>
        public static PrintAndExportStart PrintCourses { get; } = new PrintAndExportStart(PrintContent.CourseMaps, PrintFormat.Raster);

        /// <summary>The control descriptions to the printer.</summary>
        public static PrintAndExportStart PrintDescriptions { get; } = new PrintAndExportStart(PrintContent.Descriptions, PrintFormat.Raster);

        /// <summary>The punch cards to the printer.</summary>
        public static PrintAndExportStart PrintPunchCards { get; } = new PrintAndExportStart(PrintContent.PunchCards, PrintFormat.Raster);

        /// <summary>The course maps into PDF files.</summary>
        public static PrintAndExportStart CoursePdf { get; } = new PrintAndExportStart(PrintContent.CourseMaps, PrintFormat.Pdf);

        /// <summary>The control descriptions into a PDF file.</summary>
        public static PrintAndExportStart DescriptionPdf { get; } = new PrintAndExportStart(PrintContent.Descriptions, PrintFormat.Pdf);

        /// <summary>The punch cards into a PDF file.</summary>
        public static PrintAndExportStart PunchCardPdf { get; } = new PrintAndExportStart(PrintContent.PunchCards, PrintFormat.Pdf);

        /// <summary>The course maps into SVG files.</summary>
        public static PrintAndExportStart CourseSvg { get; } = new PrintAndExportStart(PrintContent.CourseMaps, PrintFormat.Svg);

        /// <summary>The course maps into image files.</summary>
        public static PrintAndExportStart CourseImages { get; } = new PrintAndExportStart(PrintContent.CourseMaps, PrintFormat.Png, PrintFormat.Jpeg, PrintFormat.Gif, PrintFormat.SeparatedTiff);

        /// <summary>The course data into OCAD files or OpenOrienteering Mapper files.</summary>
        public static PrintAndExportStart CourseMapFiles { get; } = new PrintAndExportStart(PrintContent.CourseData, PrintFormat.MapFile);

        /// <summary>The course data into an IOF XML file.</summary>
        public static PrintAndExportStart IofXml { get; } = new PrintAndExportStart(PrintContent.CourseData, PrintFormat.IofXml);

        /// <summary>The course data into a GPX file.</summary>
        public static PrintAndExportStart Gpx { get; } = new PrintAndExportStart(PrintContent.CourseData, PrintFormat.Gpx);

        /// <summary>The course data into KML files.</summary>
        public static PrintAndExportStart Kml { get; } = new PrintAndExportStart(PrintContent.CourseData, PrintFormat.Kml);

        /// <summary>The course data into RouteGadget files.</summary>
        public static PrintAndExportStart RouteGadget { get; } = new PrintAndExportStart(PrintContent.CourseData, PrintFormat.RouteGadget);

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
