using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;

namespace PurplePen
{
    using PurplePen.Graphics2D;
    using PurplePen.MapModel;

    // What NotPurplePen hands over. It tells who draws the pages or the images, and who rasterizes them.
    public enum PrintHandoff
    {
        Vector,         // The receiver draws and rasterizes.
        Raster,         // NotPurplePen draws in 8-bit RGB, and a device rasterizes.
        ReducedRaster,  // NotPurplePen draws, and rasterizes with the methods of the presentation.
        Data            // The content is data, and a presentation draws nothing of it.
    }

    // The choices of the courses that a route can follow.
    [Flags]
    public enum CourseChoices
    {
        None = 0,
        Selection = 1,                  // Some of the courses of the event.
        Variations = 2,                 // The variations of a course.
        AllControlsAtFirst = 4,         // The first selection for an event has all the controls too.
    }

    // How the user sees the formats in groups: those of pages, those of images, that of a web service, and those of other programs.
    public enum FormatGroup { Pages, Images, WebService, OtherProgram }

    // The colors of what a route hands over: RGB, the colors of a print in RGB, CMYK, CMYK with the colors of the print in RGB beside it, or the
    // spot colors of the map.
    public enum PageColors { Rgb, PrintInRgb, Cmyk, CmykAndRgb, SpotColors }

    // What a route does to the content, for the user to see before the request runs.
    public sealed class RouteEffects
    {
        public PrintHandoff Handoff { get; internal set; }
        public PageColors Colors { get; internal set; }

        // The samples to an inch across and down of what NotPurplePen draws, or empty when the receiver decides.
        public SizeF SamplesPerInch { get; internal set; }
    }

    // The way of a content out by a connection in a format: who calls which class, and the settings and the choices that it takes. There is one for each
    // content, connection and format that go together, so a request does not name it. The courses and the map go out in the same way together and alone.
    public sealed class PrintRoute
    {
        private readonly Func<Controller, RouteSettings> createDefaultSettings;

        // contents, connection, format: what the route takes, by which connection and in which format.
        // handoff: what NotPurplePen hands over.
        // createDefaultSettings: gives the default settings of the route, other than the folder and the number of the files, for the open event of a
        //   controller. A setting that the route does not take is null.
        // createExecutor: gives the executor of a request on the route.
        private PrintRoute(IReadOnlyList<PrintContent> contents, DeviceConnection connection, PrintFormat format, PrintHandoff handoff,
                           Func<Controller, RouteSettings> createDefaultSettings, Func<RequestContext, RequestExecutor> createExecutor)
        {
            Contents = contents;
            Connection = connection;
            Format = format;
            Handoff = handoff;
            this.createDefaultSettings = createDefaultSettings;
            CreateExecutor = createExecutor;
        }

        // Creates a route that takes one content.
        private PrintRoute(PrintContent content, DeviceConnection connection, PrintFormat format, PrintHandoff handoff,
                           Func<Controller, RouteSettings> createDefaultSettings, Func<RequestContext, RequestExecutor> createExecutor)
            : this(new[] { content }, connection, format, handoff, createDefaultSettings, createExecutor)
        {
        }

        public IReadOnlyList<PrintContent> Contents { get; }
        public DeviceConnection Connection { get; }
        public PrintFormat Format { get; }
        public PrintHandoff Handoff { get; }
        public CourseChoices CourseChoices { get; private init; } = CourseChoices.Selection | CourseChoices.Variations;

        // The device on which the data of the route is seen: none, as another program gets it, or the display of a web service.
        public PresentationDevice DeviceOfData { get; private init; } = PresentationDevice.None;

        // Can the user select some of the courses for the route? The others take the whole event. The map alone has no courses.
        // content: the content.
        public bool TakesSelectedCourses(PrintContent content)
        {
            return content != PrintContent.Map && CourseChoices.HasFlag(CourseChoices.Selection);
        }

        // Does the route draw a presentation? The others give the control descriptions, the punch cards or the courses as data.
        public bool DrawsPresentation {
            get { return Handoff != PrintHandoff.Data && Contents[0].HasCoursesOrMap(); }
        }

        // Does a presentation tell whether the route takes it? A display shows the files for RouteGadget, so they go with the looks for a display, although
        // they do not have the look.
        public bool TakesPresentation {
            get { return DrawsPresentation || DeviceOfData == PresentationDevice.Display; }
        }

        // The group in which the user sees the format.
        public FormatGroup Group {
            get {
                if (Handoff == PrintHandoff.Data)
                    return (DeviceOfData == PresentationDevice.None) ? FormatGroup.OtherProgram : FormatGroup.WebService;
                return MakesImages ? FormatGroup.Images : FormatGroup.Pages;
            }
        }

        // Does the route make images, which are the print area alone? The others make pages, which are paper with the print area on it, or data.
        public bool MakesImages {
            get { return Format is PrintFormat.Png or PrintFormat.Jpeg or PrintFormat.Gif or PrintFormat.SeparatedTiff; }
        }

        // Does the route take a presentation device together with a presentation? Data has the device of its route. Only a printer has a direct connection,
        // and only a printer gets the dots that NotPurplePen makes. The files for a display have a presentation for a display, and the others one for
        // paper. A direct print can have both. The others take the content with any presentation, and a request on them has none.
        // device: the device.
        // presentation: the presentation, or null.
        public bool Takes(PresentationDevice device, MapPresentation presentation)
        {
            bool takesDevice = (Handoff == PrintHandoff.Data) ? device == DeviceOfData
                : device == PresentationDevice.Printer || (device != PresentationDevice.None && Connection == DeviceConnection.File && Handoff != PrintHandoff.ReducedRaster);
            if (!takesDevice || !TakesPresentation || (presentation == null && !DrawsPresentation))
                return takesDevice;

            bool hasMediumOfDevice = Connection == DeviceConnection.Direct || (presentation.Medium == PresentationMedium.Display) == (device == PresentationDevice.Display);
            return hasMediumOfDevice && (presentation.Rasterizer == PresentationRasterizer.NotPurplePen) == (Handoff == PrintHandoff.ReducedRaster)
                   && !(presentation.Colorants == PresentationColorants.SpotColors && Format == PrintFormat.Svg);
        }

        // The divisions of the courses into files, in the order in which the user sees them.
        public static IReadOnlyList<CoursePdfSettings.PdfFileCreation> AllFileDivisions { get; } =
            new[] { CoursePdfSettings.PdfFileCreation.FilePerCourse, CoursePdfSettings.PdfFileCreation.SingleFile, CoursePdfSettings.PdfFileCreation.FilePerCoursePart };

        // The divisions of the courses into files that the format allows, the default first. An image and a map file have one course, and the formats of the
        // whole event and GPX have all the courses together. There are none when no courses go into files.
        // content: the content.
        public IReadOnlyList<CoursePdfSettings.PdfFileCreation> FindFileDivisions(PrintContent content)
        {
            if (Connection == DeviceConnection.Direct || !content.HasCourses())
                return Array.Empty<CoursePdfSettings.PdfFileCreation>();
            return Format switch {
                PrintFormat.Pdf or PrintFormat.Svg => AllFileDivisions,
                PrintFormat.Kml => new[] { CoursePdfSettings.PdfFileCreation.FilePerCourse, CoursePdfSettings.PdfFileCreation.SingleFile },
                PrintFormat.IofXml or PrintFormat.Gpx or PrintFormat.RouteGadget => new[] { CoursePdfSettings.PdfFileCreation.SingleFile },
                _ => new[] { CoursePdfSettings.PdfFileCreation.FilePerCourse },
            };
        }

        // The division of the courses into files: that of the settings when the format allows it, and else the default. It is null when no courses go into
        // files.
        // content: the content.
        // settings: the settings of the route.
        public CoursePdfSettings.PdfFileCreation? FindFileDivision(PrintContent content, RouteSettings settings)
        {
            IReadOnlyList<CoursePdfSettings.PdfFileCreation> divisions = FindFileDivisions(content);
            return (settings.FileDivision is CoursePdfSettings.PdfFileCreation division && divisions.Contains(division)) ? division
                : divisions.Cast<CoursePdfSettings.PdfFileCreation?>().FirstOrDefault();
        }

        // Has the route a preview (PrintAndExportRunner.CreatePreview)? Each route with pages or images has one.
        public bool HasPreview {
            get { return Handoff != PrintHandoff.Data; }
        }

        // Creates the executor of a request on the route.
        internal Func<RequestContext, RequestExecutor> CreateExecutor { get; }

        // The routes, those of a content and a connection in the order in which the user sees their formats.
        public static IReadOnlyList<PrintRoute> All { get; } = CreatePrinterRoutes().Concat(CreatePageFileRoutes()).Concat(CreateImageFileRoutes()).Concat(CreateDataFileRoutes()).ToArray();

        // Find a route, or null when there is no such route.
        // content: the content.
        // connection: the connection.
        // format: the format.
        public static PrintRoute Find(PrintContent content, DeviceConnection connection, PrintFormat format)
        {
            return All.FirstOrDefault(route => route.Contents.Contains(content) && route.Connection == connection && route.Format == format);
        }

        // The default settings of the route for the open event of a controller. Files go to the folder of the event file. The number of the files is a setting
        // only when the format allows several.
        // controller: the controller, or null in the designer.
        internal RouteSettings CreateDefaultSettings(Controller controller)
        {
            RouteSettings settings = createDefaultSettings(controller);
            settings.OutputFolder = (Connection == DeviceConnection.File) ? new OutputFolder(BaseFolder.EventFile, "") : null;
            IReadOnlyList<CoursePdfSettings.PdfFileCreation> divisions = FindFileDivisions(Contents[0]);
            settings.FileDivision = (divisions.Count > 1) ? divisions[0] : null;
            return settings;
        }

        // The routes that print each content on the printer of the operating system, which gets the rasters of the pages on each platform
        // (PageRasterizer).
        private static IEnumerable<PrintRoute> CreatePrinterRoutes()
        {
            yield return new PrintRoute(PrintContentParts.All, DeviceConnection.Direct, PrintFormat.Raster, PrintHandoff.Raster,
                controller => new RouteSettings { CropsLargePrintArea = true, TurnsWidePage = false, TargetDevice = DeviceProfiles.DefaultId, Copies = 1, PauseAfterCourse = false },
                context => new CoursePrintingExecutor(context));
            yield return new PrintRoute(PrintContent.Descriptions, DeviceConnection.Direct, PrintFormat.Raster, PrintHandoff.Raster,
                controller => new RouteSettings { Paper = CreateDefaultPaper() },
                context => new DescriptionPrintingExecutor(context));
            yield return new PrintRoute(PrintContent.PunchCards, DeviceConnection.Direct, PrintFormat.Raster, PrintHandoff.Raster,
                controller => new RouteSettings { Paper = CreateDefaultPaper() },
                context => new PunchCardPrintingExecutor(context));
        }

        // The routes that write pages into files.
        private static IEnumerable<PrintRoute> CreatePageFileRoutes()
        {
            yield return new PrintRoute(PrintContentParts.All, DeviceConnection.File, PrintFormat.Pdf, PrintHandoff.Vector,
                controller => new RouteSettings {
                    CropsLargePrintArea = true, TurnsWidePage = false, TargetDevice = DeviceProfiles.DefaultId, FileNamePrefix = "", MapContent = true,
                },
                context => new CoursePdfExecutor(context));
            yield return new PrintRoute(PrintContentParts.All, DeviceConnection.File, PrintFormat.Svg, PrintHandoff.Vector,
                controller => new RouteSettings {
                    CropsLargePrintArea = true, TurnsWidePage = false, TargetDevice = DeviceProfiles.DefaultId, FileNamePrefix = "",
                    SvgBitmaps = SvgBitmapHandling.Embedded, SvgJpegQuality = 90, SvgIsCompressed = false,
                    SvgPatternsAsShapes = false, SvgUnionForm = false, MapContent = true,
                },
                context => new CourseSvgExecutor(context));
            yield return new PrintRoute(PrintContent.Descriptions, DeviceConnection.File, PrintFormat.Pdf, PrintHandoff.Vector,
                controller => new RouteSettings { Paper = CreateDefaultPaper(), FileName = string.Format(MiscText.DescriptionsFileName, GetEventFileName(controller)) },
                context => new DescriptionPrintingExecutor(context));
            yield return new PrintRoute(PrintContent.PunchCards, DeviceConnection.File, PrintFormat.Pdf, PrintHandoff.Vector,
                controller => new RouteSettings { Paper = CreateDefaultPaper(), FileName = string.Format(MiscText.PunchCardsFileName, GetEventFileName(controller)) },
                context => new PunchCardPrintingExecutor(context));
        }

        // The routes that draw the print area of each course into an image.
        private static IEnumerable<PrintRoute> CreateImageFileRoutes()
        {
            foreach (PrintFormat format in new[] { PrintFormat.Png, PrintFormat.Jpeg, PrintFormat.Gif }) {
                yield return new PrintRoute(PrintContentParts.All, DeviceConnection.File, format, PrintHandoff.Raster,
                    controller => new RouteSettings {
                        TurnsWidePage = false, TargetDevice = DeviceProfiles.DefaultId, FileNamePrefix = "", PrefixIsEventFileName = false,
                        ImageResolution = 200, ImageQuality = (format == PrintFormat.Jpeg) ? 80 : null, WorldFile = FindDefaultWorldFile(controller),
                    },
                    context => new CourseImageExecutor(context));
            }
            yield return new PrintRoute(PrintContentParts.All, DeviceConnection.File, PrintFormat.SeparatedTiff, PrintHandoff.ReducedRaster,
                controller => new RouteSettings {
                    TurnsWidePage = false, TargetDevice = DeviceProfiles.DefaultId, FileNamePrefix = "", PrefixIsEventFileName = false, WorldFile = FindDefaultWorldFile(controller),
                },
                context => new CourseImageExecutor(context));
        }

        // The routes that write the controls and the courses as data into files. A map file has a link to the map of the event when it has the map too. The
        // files for RouteGadget have an image of the map, which a display shows.
        private static IEnumerable<PrintRoute> CreateDataFileRoutes()
        {
            yield return new PrintRoute(new[] { PrintContent.CoursesAndMap, PrintContent.Courses }, DeviceConnection.File, PrintFormat.MapFile, PrintHandoff.Data,
                controller => new RouteSettings { FileNamePrefix = "", MapFileFormat = FindDefaultMapFileFormat(controller?.MapDisplay) },
                context => new CourseMapFileExecutor(context));
            yield return new PrintRoute(PrintContent.Courses, DeviceConnection.File, PrintFormat.IofXml, PrintHandoff.Data,
                controller => new RouteSettings { FileName = GetEventFileName(controller), XmlVersion = 3 },
                context => new IofXmlExecutor(context)) {
                CourseChoices = CourseChoices.None,
            };
            yield return new PrintRoute(PrintContent.Courses, DeviceConnection.File, PrintFormat.Gpx, PrintHandoff.Data,
                controller => new RouteSettings { FileName = GetEventFileName(controller), WaypointPrefix = "" },
                context => new GpxExecutor(context)) {
                CourseChoices = CourseChoices.Selection | CourseChoices.AllControlsAtFirst,
            };
            yield return new PrintRoute(PrintContent.Courses, DeviceConnection.File, PrintFormat.Kml, PrintHandoff.Data,
                controller => new RouteSettings { FileNamePrefix = "" },
                context => new KmlExecutor(context));
            yield return new PrintRoute(PrintContent.CoursesAndMap, DeviceConnection.File, PrintFormat.RouteGadget, PrintHandoff.Data,
                controller => new RouteSettings { FileName = GetEventFileName(controller), XmlVersion = 3 },
                context => new RouteGadgetExecutor(context)) {
                CourseChoices = CourseChoices.None, DeviceOfData = PresentationDevice.Display,
            };
        }

        // What the route does to the content.
        // settings: the settings of the route.
        // presentation: the presentation, or null on a route that does not draw one.
        public RouteEffects FindEffects(RouteSettings settings, MapPresentation presentation)
        {
            RouteEffects effects = new RouteEffects { Handoff = Handoff, Colors = FindColors(presentation) };
            if (Handoff == PrintHandoff.ReducedRaster && DeviceProfiles.Find(settings.TargetDevice) is DeviceProfile targetDevice)
                effects.SamplesPerInch = new SizeF(targetDevice.SamplesPerInchAcross, targetDevice.SamplesPerInchDown);
            else if (settings.ImageResolution is float resolution)
                effects.SamplesPerInch = new SizeF(resolution, resolution);
            return effects;
        }

        // The colors of the pages. The printer gets those of a print in RGB also of the content without a presentation.
        // presentation: the presentation, or null.
        private PageColors FindColors(MapPresentation presentation)
        {
            if (presentation == null)
                return (Connection == DeviceConnection.Direct) ? PageColors.PrintInRgb : PageColors.Rgb;
            if (presentation.Medium == PresentationMedium.Display)
                return PageColors.Rgb;
            if (presentation.Colorants == PresentationColorants.Rgb || Handoff == PrintHandoff.Raster)
                return PageColors.PrintInRgb;
            if (Format == PrintFormat.Svg)
                return PageColors.CmykAndRgb;
            return (presentation.Colorants == PresentationColorants.SpotColors) ? PageColors.SpotColors : PageColors.Cmyk;
        }

        private static string GetEventFileName(Controller controller)
        {
            return Path.GetFileNameWithoutExtension(controller?.FileName);
        }

        // The format that a map file has at first: the format of the map of the event, or OCAD 8 for a map of another type.
        // mapDisplay: the map display of the event, or null in the designer.
        internal static MapFileFormat FindDefaultMapFileFormat(MapDisplay mapDisplay)
        {
            return (mapDisplay?.MapType == MapType.OCAD) ? mapDisplay.MapVersion : new MapFileFormat(MapFileFormatKind.OCAD, 8);
        }

        // Whether an image has a world file beside it at first: it has none. A world file tells where the image is in the world, so the route
        // does not take the setting for a map without real world coordinates.
        // controller: the controller, or null in the designer.
        private static bool? FindDefaultWorldFile(Controller controller)
        {
            return (controller?.BitmapFilesCanCreateWorldFile() == true) ? false : null;
        }

        // The paper and the margins of the descriptions and of the punch cards at first: A4 or Letter, as the culture measures.
        private static PrintingPaperSizeWithMargins CreateDefaultPaper()
        {
            bool isMetric = Util.IsCurrentCultureMetric();
            return new PrintingPaperSizeWithMargins(
                PrintingStandards.StandardPaperSizes[isMetric ? PrintingStandards.DefaultMetricPaperSizeindex : PrintingStandards.DefaultEnglishPaperSizeIndex],
                new PrintingMarginSize(isMetric ? PrintingStandards.DefaultDescriptionsMetricMarginInHundreths : PrintingStandards.DefaultDescriptionsEnglishMarginInHundreths));
        }
    }
}
