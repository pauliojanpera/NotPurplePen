namespace PurplePen
{
    // What a request prints or exports: the maps with the courses drawn on them, the controls and the courses as data for another program,
    // the control descriptions, or the punch cards.
    public enum PrintContent { CourseMaps, CourseData, Descriptions, PunchCards }

    // The device on which a person sees the drawing of the content: a printer, the printing press of a print shop, or a display. Without one, another
    // program gets the content as data, and NotPurplePen draws nothing.
    public enum PresentationDevice { Printer, PrintingPress, Display, None }

    // How the output goes to its presentation device or to the other program: directly, by the printing of the operating system, or in files, which go to the
    // folder that the settings of the route name.
    public enum DeviceConnection { Direct, File }

    // The formats in which a content goes out. A printer with a direct connection gets the pixels of the pages (Raster). A file has pages, which are
    // paper with the print area on it (Pdf, Svg), one image, which is the print area alone (Png, Jpeg, Gif, SeparatedTiff), or course data.
    public enum PrintFormat { Raster, Pdf, Svg, Png, Jpeg, Gif, SeparatedTiff, MapFile, IofXml, Gpx, Kml, RouteGadget }
}
