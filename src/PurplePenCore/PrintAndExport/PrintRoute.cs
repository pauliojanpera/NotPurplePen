using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;

namespace PurplePen
{
    using PurplePen.Graphics2D;
    using PurplePen.MapModel;

    // What NotPurplePen hands over to the destination. It tells who draws the pages or the images, and who rasterizes them.
    public enum PrintHandoff
    {
        Vector,         // The receiver draws and rasterizes.
        Raster,         // NotPurplePen draws in 8-bit RGB, and a device rasterizes.
        ReducedRaster,  // NotPurplePen draws, and rasterizes with the methods of the presentation.
        Data            // The content is data, which has nothing to draw.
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

    // The colors that a route gives to its destination: RGB, the colors of a print in RGB, CMYK, CMYK with the colors of the print in RGB
    // beside it, or the spot colors of the map.
    public enum PageColors { Rgb, PrintInRgb, Cmyk, CmykAndRgb, SpotColors }

    // What a route does to the content, for the user to see before the request runs.
    public sealed class RouteEffects
    {
        public PrintHandoff Handoff { get; internal set; }
        public PageColors Colors { get; internal set; }

        // The samples to an inch across and down of what NotPurplePen draws, or empty when the receiver decides.
        public SizeF SamplesPerInch { get; internal set; }
    }

    // The way of a content to the destinations of a kind in a format: who calls which class, and the settings and the choices that it takes.
    // There is one for each content, kind of destination and format that go together, so a request does not name it.
    public sealed class RouteTemplate
    {
        private readonly Func<Controller, RouteSettings> createDefaultSettings;

        // content, destinationKind, format: what the route takes, where and in which format.
        // handoff: what the destination gets.
        // createDefaultSettings: gives the default settings of the route, other than those of the folder, for the open event of a
        //   controller. A setting that the route does not take is null.
        // createExecutor: gives the executor of a request on the route.
        private RouteTemplate(PrintContent content, PrintDestinationKind destinationKind, PrintFormat format, PrintHandoff handoff,
                              Func<Controller, RouteSettings> createDefaultSettings, Func<RequestContext, RequestExecutor> createExecutor)
        {
            Content = content;
            DestinationKind = destinationKind;
            Format = format;
            Handoff = handoff;
            this.createDefaultSettings = createDefaultSettings;
            CreateExecutor = createExecutor;
        }

        public PrintContent Content { get; }
        public PrintDestinationKind DestinationKind { get; }
        public PrintFormat Format { get; }
        public PrintHandoff Handoff { get; }
        public CourseChoices CourseChoices { get; private init; } = CourseChoices.Selection | CourseChoices.Variations;

        // Can the user select some of the courses for the route? The others take the whole event.
        public bool TakesSelectedCourses {
            get { return CourseChoices.HasFlag(CourseChoices.Selection); }
        }

        // Does the route draw a presentation? The others give the control descriptions, the punch cards or the data of the courses.
        public bool DrawsPresentation {
            get { return Content == PrintContent.CourseMaps; }
        }

        // Does the route make images, which are the print area alone? The others make pages, which are paper with the print area on it, or data.
        public bool MakesImages {
            get { return Format is PrintFormat.Png or PrintFormat.Jpeg or PrintFormat.Gif or PrintFormat.SeparatedTiff; }
        }

        // Can the route draw a presentation? A route that draws none takes the content with any.
        // presentation: the presentation.
        public bool CanDraw(MapPresentation presentation)
        {
            if (!DrawsPresentation)
                return true;

            bool isRasterizedHere = presentation.Rasterizer == PresentationRasterizer.NotPurplePen;
            bool hasSpotColors = presentation.Colorants == PresentationColorants.SpotColors;
            return isRasterizedHere == (Handoff == PrintHandoff.ReducedRaster) && !(hasSpotColors && Format == PrintFormat.Svg);
        }

        // Has the route a preview (PrintAndExportRunner.CreatePreview)? Each route with pages or images has one.
        public bool HasPreview {
            get { return Handoff != PrintHandoff.Data; }
        }

        // Creates the executor of a request on the route.
        internal Func<RequestContext, RequestExecutor> CreateExecutor { get; }

        // The route templates, the ones of a content and a kind of destination in the order in which the user sees their formats.
        public static IReadOnlyList<RouteTemplate> All { get; } = CreatePrinterRoutes().Concat(CreatePageFileRoutes()).Concat(CreateImageFileRoutes()).Concat(CreateDataFileRoutes()).ToArray();

        // The default settings of the route for the open event of a controller. Files go to the folder of the event file.
        // controller: the controller, or null in the designer.
        internal RouteSettings CreateDefaultSettings(Controller controller)
        {
            RouteSettings settings = createDefaultSettings(controller);
            if (DestinationKind == PrintDestinationKind.File)
                settings.OutputFolder = new OutputFolder(BaseFolder.EventFile, "");
            return settings;
        }

        // The routes that print each content on the printer of the operating system, which gets the rasters of the pages on each platform
        // (PageRasterizer).
        private static IEnumerable<RouteTemplate> CreatePrinterRoutes()
        {
            yield return new RouteTemplate(PrintContent.CourseMaps, PrintDestinationKind.Printer, PrintFormat.Raster, PrintHandoff.Raster,
                controller => new RouteSettings { CropsLargePrintArea = true, TurnsWidePage = false, TargetDevice = DeviceProfiles.DefaultId, Copies = 1, PauseAfterCourse = false },
                context => new CoursePrintingExecutor(context));
            yield return new RouteTemplate(PrintContent.Descriptions, PrintDestinationKind.Printer, PrintFormat.Raster, PrintHandoff.Raster,
                controller => new RouteSettings { Paper = CreateDefaultPaper() },
                context => new DescriptionPrintingExecutor(context));
            yield return new RouteTemplate(PrintContent.PunchCards, PrintDestinationKind.Printer, PrintFormat.Raster, PrintHandoff.Raster,
                controller => new RouteSettings { Paper = CreateDefaultPaper() },
                context => new PunchCardPrintingExecutor(context));
        }

        // The routes that write pages into files.
        private static IEnumerable<RouteTemplate> CreatePageFileRoutes()
        {
            yield return new RouteTemplate(PrintContent.CourseMaps, PrintDestinationKind.File, PrintFormat.Pdf, PrintHandoff.Vector,
                controller => new RouteSettings {
                    CropsLargePrintArea = true, TurnsWidePage = false, TargetDevice = DeviceProfiles.DefaultId,
                    FileDivision = CoursePdfSettings.PdfFileCreation.FilePerCourse, FileNamePrefix = "", MapContent = true,
                },
                context => new CoursePdfExecutor(context));
            yield return new RouteTemplate(PrintContent.CourseMaps, PrintDestinationKind.File, PrintFormat.Svg, PrintHandoff.Vector,
                controller => new RouteSettings {
                    CropsLargePrintArea = true, TurnsWidePage = false, TargetDevice = DeviceProfiles.DefaultId,
                    FileDivision = CoursePdfSettings.PdfFileCreation.FilePerCourse, FileNamePrefix = "",
                    SvgBitmaps = SvgBitmapHandling.Embedded, SvgJpegQuality = 90, SvgIsCompressed = false,
                    SvgPatternsAsShapes = false, SvgUnionForm = false, MapContent = true,
                },
                context => new CourseSvgExecutor(context));
            yield return new RouteTemplate(PrintContent.Descriptions, PrintDestinationKind.File, PrintFormat.Pdf, PrintHandoff.Vector,
                controller => new RouteSettings { Paper = CreateDefaultPaper(), FileName = string.Format(MiscText.DescriptionsFileName, GetEventFileName(controller)) },
                context => new DescriptionPrintingExecutor(context));
            yield return new RouteTemplate(PrintContent.PunchCards, PrintDestinationKind.File, PrintFormat.Pdf, PrintHandoff.Vector,
                controller => new RouteSettings { Paper = CreateDefaultPaper(), FileName = string.Format(MiscText.PunchCardsFileName, GetEventFileName(controller)) },
                context => new PunchCardPrintingExecutor(context));
        }

        // The routes that draw the print area of each course into an image.
        private static IEnumerable<RouteTemplate> CreateImageFileRoutes()
        {
            foreach (PrintFormat format in new[] { PrintFormat.Png, PrintFormat.Jpeg, PrintFormat.Gif }) {
                yield return new RouteTemplate(PrintContent.CourseMaps, PrintDestinationKind.File, format, PrintHandoff.Raster,
                    controller => new RouteSettings {
                        TurnsWidePage = false, TargetDevice = DeviceProfiles.DefaultId, FileNamePrefix = "", PrefixIsEventFileName = false,
                        ImageResolution = 200, ImageQuality = (format == PrintFormat.Jpeg) ? 80 : null, WorldFile = FindDefaultWorldFile(controller),
                    },
                    context => new CourseImageExecutor(context));
            }
            yield return new RouteTemplate(PrintContent.CourseMaps, PrintDestinationKind.File, PrintFormat.SeparatedTiff, PrintHandoff.ReducedRaster,
                controller => new RouteSettings {
                    TurnsWidePage = false, TargetDevice = DeviceProfiles.DefaultId, FileNamePrefix = "", PrefixIsEventFileName = false, WorldFile = FindDefaultWorldFile(controller),
                },
                context => new CourseImageExecutor(context));
        }

        // The routes that write the controls and the courses as data into files.
        private static IEnumerable<RouteTemplate> CreateDataFileRoutes()
        {
            yield return new RouteTemplate(PrintContent.CourseData, PrintDestinationKind.File, PrintFormat.MapFile, PrintHandoff.Data,
                controller => new RouteSettings { FileNamePrefix = "", MapFileFormat = FindDefaultMapFileFormat(controller?.MapDisplay) },
                context => new CourseMapFileExecutor(context));
            yield return new RouteTemplate(PrintContent.CourseData, PrintDestinationKind.File, PrintFormat.IofXml, PrintHandoff.Data,
                controller => new RouteSettings { FileName = GetEventFileName(controller), XmlVersion = 3 },
                context => new IofXmlExecutor(context)) {
                CourseChoices = CourseChoices.None,
            };
            yield return new RouteTemplate(PrintContent.CourseData, PrintDestinationKind.File, PrintFormat.Gpx, PrintHandoff.Data,
                controller => new RouteSettings { FileName = GetEventFileName(controller), WaypointPrefix = "" },
                context => new GpxExecutor(context)) {
                CourseChoices = CourseChoices.Selection | CourseChoices.AllControlsAtFirst,
            };
            yield return new RouteTemplate(PrintContent.CourseData, PrintDestinationKind.File, PrintFormat.Kml, PrintHandoff.Data,
                controller => new RouteSettings { FileDivision = CoursePdfSettings.PdfFileCreation.FilePerCourse, FileNamePrefix = "" },
                context => new KmlExecutor(context));
            yield return new RouteTemplate(PrintContent.CourseData, PrintDestinationKind.File, PrintFormat.RouteGadget, PrintHandoff.Data,
                controller => new RouteSettings { FileName = GetEventFileName(controller), XmlVersion = 3 },
                context => new RouteGadgetExecutor(context)) {
                CourseChoices = CourseChoices.None,
            };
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

    // The route of a content to a destination in a format: a route template on a destination of its kind.
    public sealed record PrintRoute
    {
        internal PrintRoute(RouteTemplate template, PrintDestination destination)
        {
            Template = template;
            Destination = destination;
        }

        public RouteTemplate Template { get; }
        public PrintDestination Destination { get; }

        public PrintFormat Format {
            get { return Template.Format; }
        }

        // Is this the route of a request?
        // content: the content of the request.
        // destination: the identifier of its destination.
        // format: its format.
        public bool IsOf(PrintContent content, string destination, PrintFormat format)
        {
            return Template.Content == content && Destination.Id == destination && Format == format;
        }

        // What the route does to the content.
        // settings: the settings of the route.
        // presentation: the presentation, or null on a route that does not draw one.
        public RouteEffects FindEffects(RouteSettings settings, MapPresentation presentation)
        {
            RouteEffects effects = new RouteEffects { Handoff = Template.Handoff, Colors = FindColors(presentation) };
            if (Template.Handoff == PrintHandoff.ReducedRaster && DeviceProfiles.Find(settings.TargetDevice) is DeviceProfile targetDevice)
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
                return (Destination.Kind == PrintDestinationKind.Printer) ? PageColors.PrintInRgb : PageColors.Rgb;
            if (presentation.Medium == PresentationMedium.Display)
                return PageColors.Rgb;
            if (presentation.Colorants == PresentationColorants.Rgb || Template.Handoff == PrintHandoff.Raster)
                return PageColors.PrintInRgb;
            if (Format == PrintFormat.Svg)
                return PageColors.CmykAndRgb;
            return (presentation.Colorants == PresentationColorants.SpotColors) ? PageColors.SpotColors : PageColors.Cmyk;
        }
    }
}
