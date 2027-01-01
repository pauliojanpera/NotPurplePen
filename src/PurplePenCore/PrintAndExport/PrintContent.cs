using System.Collections.Generic;

namespace PurplePen
{
    // What a request prints or exports: the courses and the map, one of them alone, the control descriptions, or the punch cards. The courses and the map
    // go to a presentation device as a drawing, and to another program as data.
    public enum PrintContent { CoursesAndMap, Courses, Map, Descriptions, PunchCards }

    // The parts of the contents that have the courses or the map.
    public static class PrintContentParts
    {
        // The contents that have the courses or the map.
        public static IReadOnlyList<PrintContent> All { get; } = new[] { PrintContent.CoursesAndMap, PrintContent.Courses, PrintContent.Map };

        public static bool HasCourses(this PrintContent content)
        {
            return content is PrintContent.CoursesAndMap or PrintContent.Courses;
        }

        public static bool HasMap(this PrintContent content)
        {
            return content is PrintContent.CoursesAndMap or PrintContent.Map;
        }

        public static bool HasCoursesOrMap(this PrintContent content)
        {
            return content.HasCourses() || content.HasMap();
        }

        // The contents among which a content is one: those that have the courses or the map, or the content alone.
        // content: the content.
        public static IReadOnlyList<PrintContent> FindAlternatives(this PrintContent content)
        {
            return content.HasCoursesOrMap() ? All : new[] { content };
        }

        // The content that has the courses, the map or both, or null as no content is without both.
        // hasCourses: whether it has the courses.
        // hasMap: whether it has the map.
        public static PrintContent? Find(bool hasCourses, bool hasMap)
        {
            return hasCourses ? (hasMap ? PrintContent.CoursesAndMap : PrintContent.Courses) : hasMap ? PrintContent.Map : null;
        }
    }

    // The device on which a person sees the drawing of the content: a printer, the printing press of a print shop, or a display. Without one, another
    // program gets the courses as data, and NotPurplePen draws nothing.
    public enum PresentationDevice { Printer, PrintingPress, Display, None }

    // How the output goes to its presentation device or to the other program: directly, by the printing of the operating system, or in files, which go to the
    // folder that the settings of the route name.
    public enum DeviceConnection { Direct, File }

    // The formats in which a content goes out. A printer with a direct connection gets the pixels of the pages (Raster). A file has pages, which are
    // paper with the print area on it (Pdf, Svg), one image, which is the print area alone (Png, Jpeg, Gif, SeparatedTiff), or the courses as data.
    public enum PrintFormat { Raster, Pdf, Svg, Png, Jpeg, Gif, SeparatedTiff, MapFile, IofXml, Gpx, Kml, RouteGadget }
}
