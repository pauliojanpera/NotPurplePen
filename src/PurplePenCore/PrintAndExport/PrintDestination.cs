using System.Text.Json;

namespace PurplePen
{
    // What a request prints or exports.
    public enum PrintContent { Courses, Descriptions, PunchCards }

    // The kinds of destinations: a printer, or files.
    public enum PrintDestinationKind { Printer, File }

    // The formats in which a route gives the content to its destination.
    public enum PrintFormat { Raster, Pdf, Svg, SeparatedTiff, Image, MapFile, IofXml, Gpx, Kml, RouteGadget }

    // Where a request goes: the printer of the operating system, or files of a format. A request names it by its identifier.
    public sealed record PrintDestination
    {
        private PrintDestination(PrintDestinationKind kind, PrintFormat format)
        {
            Kind = kind;
            Format = format;
            Id = (kind == PrintDestinationKind.Printer) ? "printer" : "file:" + JsonNamingPolicy.KebabCaseLower.ConvertName(format.ToString());
        }

        public PrintDestinationKind Kind { get; }

        // The format that the destination takes: the format of the files, or the form in which the printing of the operating
        // system takes the pages, Raster or Pdf.
        public PrintFormat Format { get; }

        public string Id { get; }

        // The printer of the operating system.
        // documentPrinting: the printing of the platform.
        public static PrintDestination OfPrinter(IDocumentPrinting documentPrinting)
        {
            return new PrintDestination(PrintDestinationKind.Printer, documentPrinting.PrintUsingPdf ? PrintFormat.Pdf : PrintFormat.Raster);
        }

        // Files of a format.
        // format: the format.
        public static PrintDestination OfFiles(PrintFormat format)
        {
            return new PrintDestination(PrintDestinationKind.File, format);
        }
    }
}
