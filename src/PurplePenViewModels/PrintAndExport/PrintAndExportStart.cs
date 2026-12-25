// PrintAndExportStart.cs
//
// The content and the destination, the preset, or the request of a recipe, with which a command opens the print and export dialog.

using System.Collections.Generic;
using System.Linq;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The content and the destination with which the print and export dialog opens, a preset of the application, or the request of a
    /// recipe. When the start has several destinations, the dialog opens with the one that the user used last, or with the first one.
    /// </summary>
    public sealed class PrintAndExportStart
    {
        /// <summary>The courses to the printer.</summary>
        public static PrintAndExportStart PrintCourses { get; } = new PrintAndExportStart(PrintContent.Courses);

        /// <summary>The control descriptions to the printer.</summary>
        public static PrintAndExportStart PrintDescriptions { get; } = new PrintAndExportStart(PrintContent.Descriptions);

        /// <summary>The punch cards to the printer.</summary>
        public static PrintAndExportStart PrintPunchCards { get; } = new PrintAndExportStart(PrintContent.PunchCards);

        /// <summary>The courses into PDF files.</summary>
        public static PrintAndExportStart CoursePdf { get; } = new PrintAndExportStart(PrintContent.Courses, PrintFormat.Pdf);

        /// <summary>The control descriptions into a PDF file.</summary>
        public static PrintAndExportStart DescriptionPdf { get; } = new PrintAndExportStart(PrintContent.Descriptions, PrintFormat.Pdf);

        /// <summary>The punch cards into a PDF file.</summary>
        public static PrintAndExportStart PunchCardPdf { get; } = new PrintAndExportStart(PrintContent.PunchCards, PrintFormat.Pdf);

        /// <summary>The courses into SVG files.</summary>
        public static PrintAndExportStart CourseSvg { get; } = new PrintAndExportStart(PrintContent.Courses, PrintFormat.Svg);

        /// <summary>The courses into image files, or into TIFF files of the colorant separations.</summary>
        public static PrintAndExportStart CourseImages { get; } = new PrintAndExportStart(PrintContent.Courses, PrintFormat.Image, PrintFormat.SeparatedTiff);

        /// <summary>The courses into OCAD files or OpenOrienteering Mapper files.</summary>
        public static PrintAndExportStart CourseMapFiles { get; } = new PrintAndExportStart(PrintContent.Courses, PrintFormat.MapFile);

        /// <summary>The event into an IOF XML file.</summary>
        public static PrintAndExportStart IofXml { get; } = new PrintAndExportStart(PrintContent.Courses, PrintFormat.IofXml);

        /// <summary>The courses into a GPX file.</summary>
        public static PrintAndExportStart Gpx { get; } = new PrintAndExportStart(PrintContent.Courses, PrintFormat.Gpx);

        /// <summary>The courses into KML files.</summary>
        public static PrintAndExportStart Kml { get; } = new PrintAndExportStart(PrintContent.Courses, PrintFormat.Kml);

        /// <summary>The event into RouteGadget files.</summary>
        public static PrintAndExportStart RouteGadget { get; } = new PrintAndExportStart(PrintContent.Courses, PrintFormat.RouteGadget);

        /// <summary>The preset that publishes the courses.</summary>
        public static PrintAndExportStart Publish { get; } = new PrintAndExportStart(PrintContent.Courses) { PresetId = PrintAndExportPreset.PublishId };

        /// <summary>
        /// The request that a recipe makes.
        /// </summary>
        /// <param name="request">The request, with the look that the map view shows.</param>
        public static PrintAndExportStart OfRecipe(PrintAndExportRequest request)
        {
            return new PrintAndExportStart(request.Content) { Request = request };
        }

        private readonly PrintFormat[] fileFormats;

        // content: the content.
        // fileFormats: the formats of the files, or none for the printer.
        private PrintAndExportStart(PrintContent content, params PrintFormat[] fileFormats)
        {
            Content = content;
            this.fileFormats = fileFormats;
        }

        /// <summary>The content.</summary>
        public PrintContent Content { get; }

        /// <summary>The identifier of the preset of the application, or null when the start has destinations.</summary>
        public string? PresetId { get; private init; }

        /// <summary>The request of a recipe, or null when the start has destinations or a preset.</summary>
        public PrintAndExportRequest? Request { get; private init; }

        /// <summary>
        /// Selects the routes to the destinations of the start, the default first.
        /// </summary>
        /// <param name="routes">The routes of the content.</param>
        public IEnumerable<PrintRoute> SelectRoutes(IEnumerable<PrintRoute> routes)
        {
            return (fileFormats.Length == 0) ? routes.Where(route => route.Destination.Kind == PrintDestinationKind.Printer)
                                             : fileFormats.SelectMany(format => routes.Where(route => route.Destination == PrintDestination.OfFiles(format)));
        }
    }
}
