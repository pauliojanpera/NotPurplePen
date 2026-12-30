using System.Text.Json;

namespace PurplePen
{
    // What a request prints or exports: the maps with the courses drawn on them, the controls and the courses as data for another program,
    // the control descriptions, or the punch cards.
    public enum PrintContent { CourseMaps, CourseData, Descriptions, PunchCards }

    // The kinds of destinations: a printer, or files.
    public enum PrintDestinationKind { Printer, File }

    // The formats in which a content goes to its destination. A printer gets the pixels of the pages (Raster). A file has pages, which are
    // paper with the print area on it (Pdf, Svg), one image, which is the print area alone (Png, Jpeg, Gif, SeparatedTiff), or course data.
    public enum PrintFormat { Raster, Pdf, Svg, Png, Jpeg, Gif, SeparatedTiff, MapFile, IofXml, Gpx, Kml, RouteGadget }

    // The place to which a request goes. A request names it by its identifier.
    public sealed record PrintDestination
    {
        private PrintDestination(PrintDestinationKind kind)
        {
            Kind = kind;
            Id = JsonNamingPolicy.KebabCaseLower.ConvertName(kind.ToString());
        }

        public PrintDestinationKind Kind { get; }
        public string Id { get; }

        // The printer of the operating system.
        public static PrintDestination Printer { get; } = new PrintDestination(PrintDestinationKind.Printer);

        // The files in a folder, which the settings of the route name.
        public static PrintDestination File { get; } = new PrintDestination(PrintDestinationKind.File);
    }
}
