using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;

namespace PurplePen
{
    using PurplePen.Graphics2D;
    using PurplePen.MapModel;

    // The form in which the content leaves NotPurplePen. It tells who draws the pages and who reduces the depth of their colors.
    public enum PrintHandoff
    {
        Vector,         // The receiver draws the pages and reduces the depth.
        Raster,         // NotPurplePen draws the pages in 8-bit RGB, and a printer reduces the depth.
        ReducedRaster,  // NotPurplePen draws the pages, and reduces the depth with the methods of the event.
        Data            // The content is data, without pages.
    }

    // The choices of the courses that a route can follow.
    [Flags]
    public enum CourseChoices
    {
        None = 0,
        Selection = 1,                  // Some of the courses of the event.
        Variations = 2,                 // The variations of a course.
        MapExchangesOnOneMap = 4,
        WithoutBaseMap = 8,
        WithoutControlDescriptions = 16,
        AllControlsAtFirst = 32,        // The first selection for an event has all the controls too.
    }

    // The colors that a route gives to its destination.
    public enum PageColors { Rgb, Cmyk }

    // What a route does to the pages, for the user to see before the request runs.
    public sealed class RouteEffects
    {
        public PrintHandoff Handoff { get; internal set; }
        public PageColors Colors { get; internal set; }

        // The samples to an inch across and down of the raster of the route, or empty when the receiver decides.
        public SizeF SamplesPerInch { get; internal set; }
    }

    // A way to give a content to the destinations of a kind that take a format: who calls which class, and the settings and the
    // choices that it takes. A request names it by its identifier.
    public sealed class RouteTemplate
    {
        private readonly Func<Controller, RouteSettings> createDefaultSettings;

        // id: the identifier.
        // content, destinationKind, format: what the route takes, and where.
        // handoff: the form in which the content leaves.
        // createDefaultSettings: gives the default settings of the route, other than those of the folder, for the open event of a
        //   controller. A setting that the route does not take is null.
        // createExecutor: gives the executor of a request on the route.
        private RouteTemplate(string id, PrintContent content, PrintDestinationKind destinationKind, PrintFormat format, PrintHandoff handoff,
                              Func<Controller, RouteSettings> createDefaultSettings, Func<RequestContext, RequestExecutor> createExecutor)
        {
            Id = id;
            Content = content;
            DestinationKind = destinationKind;
            Format = format;
            Handoff = handoff;
            this.createDefaultSettings = createDefaultSettings;
            CreateExecutor = createExecutor;
        }

        public string Id { get; }
        public PrintContent Content { get; }
        public PrintDestinationKind DestinationKind { get; }
        public PrintFormat Format { get; }
        public PrintHandoff Handoff { get; }
        public CourseChoices CourseChoices { get; private init; } = CourseChoices.Selection | CourseChoices.Variations;

        // Can the pages of the route be drawn for the print preview?
        public bool HasPreview { get; private init; }

        // Creates the executor of a request on the route.
        internal Func<RequestContext, RequestExecutor> CreateExecutor { get; }

        // The route templates, the ones of a content and a destination in the order in which the user sees them.
        public static IReadOnlyList<RouteTemplate> All { get; } = CreatePrinterRoutes("system-raster", PrintFormat.Raster, PrintHandoff.Raster)
            .Concat(CreatePageFileRoutes())
            .Concat(CreateDataFileRoutes())
            .ToArray();

        // The default settings of the route for the open event of a controller. Files go to the folder of the event file.
        // controller: the controller.
        internal RouteSettings CreateDefaultSettings(Controller controller)
        {
            RouteSettings settings = createDefaultSettings(controller);
            if (DestinationKind == PrintDestinationKind.File) {
                settings.Folder = OutputFolder.EventFile;
                settings.OtherFolder = "";
                settings.Subfolder = "";
                settings.HasEventSubfolder = false;
            }
            return settings;
        }

        // The routes that print each content on the printer of the operating system.
        // id: the identifier of the routes.
        // format: the format in which the printer gets the pages.
        // handoff: the form of the pages in the format.
        private static IEnumerable<RouteTemplate> CreatePrinterRoutes(string id, PrintFormat format, PrintHandoff handoff)
        {
            yield return new RouteTemplate(id, PrintContent.Courses, PrintDestinationKind.Printer, format, handoff,
                controller => new RouteSettings { ColorModel = ColorModel.CMYK, CropLargePrintArea = true, Copies = 1, PauseAfterCourse = false },
                context => new CoursePrintingExecutor(context)) {
                CourseChoices = CourseChoices.Selection | CourseChoices.Variations | CourseChoices.MapExchangesOnOneMap,
                HasPreview = true,
            };
            yield return new RouteTemplate(id, PrintContent.Descriptions, PrintDestinationKind.Printer, format, handoff,
                controller => new RouteSettings { Paper = CreateDefaultPaper() },
                context => new DescriptionPrintingExecutor(context)) {
                HasPreview = true,
            };
            yield return new RouteTemplate(id, PrintContent.PunchCards, PrintDestinationKind.Printer, format, handoff,
                controller => new RouteSettings { Paper = CreateDefaultPaper() },
                context => new PunchCardPrintingExecutor(context)) {
                HasPreview = true,
            };
        }

        // The routes that draw pages into files.
        private static IEnumerable<RouteTemplate> CreatePageFileRoutes()
        {
            const CourseChoices drawingChoices = CourseChoices.Selection | CourseChoices.Variations | CourseChoices.MapExchangesOnOneMap | CourseChoices.WithoutBaseMap;

            yield return new RouteTemplate("pdf-file", PrintContent.Courses, PrintDestinationKind.File, PrintFormat.Pdf, PrintHandoff.Vector,
                controller => new RouteSettings {
                    ColorModel = ColorModel.CMYK, CropLargePrintArea = true,
                    FileDivision = CoursePdfSettings.PdfFileCreation.FilePerCourse, FileNamePrefix = "", MapContent = true,
                },
                context => new CoursePdfExecutor(context)) {
                CourseChoices = drawingChoices | CourseChoices.WithoutControlDescriptions,
                HasPreview = true,
            };
            yield return new RouteTemplate("pdf-file", PrintContent.Descriptions, PrintDestinationKind.File, PrintFormat.Pdf, PrintHandoff.Vector,
                controller => new RouteSettings { Paper = CreateDefaultPaper(), FileName = string.Format(MiscText.DescriptionsFileName, GetEventFileName(controller)) },
                context => new DescriptionPrintingExecutor(context)) {
                HasPreview = true,
            };
            yield return new RouteTemplate("pdf-file", PrintContent.PunchCards, PrintDestinationKind.File, PrintFormat.Pdf, PrintHandoff.Vector,
                controller => new RouteSettings { Paper = CreateDefaultPaper(), FileName = string.Format(MiscText.PunchCardsFileName, GetEventFileName(controller)) },
                context => new PunchCardPrintingExecutor(context)) {
                HasPreview = true,
            };
            yield return new RouteTemplate("svg-file", PrintContent.Courses, PrintDestinationKind.File, PrintFormat.Svg, PrintHandoff.Vector,
                controller => new RouteSettings {
                    ColorModel = ColorModel.CMYK, CropLargePrintArea = true,
                    FileDivision = CoursePdfSettings.PdfFileCreation.FilePerCourse, FileNamePrefix = "",
                    SvgBitmaps = SvgBitmapHandling.Embedded, SvgJpegQuality = 90, SvgIsCompressed = false,
                    SvgPatternsAsShapes = false, SvgUnionForm = false, MapContent = true,
                },
                context => new CourseSvgExecutor(context)) {
                CourseChoices = drawingChoices | CourseChoices.WithoutControlDescriptions,
            };
            yield return new RouteTemplate("separated-tiff-file", PrintContent.Courses, PrintDestinationKind.File, PrintFormat.SeparatedTiff, PrintHandoff.ReducedRaster,
                controller => new RouteSettings { AutoRotate = false, FileNamePrefix = "", PrefixIsEventFileName = false, WorldFile = false },
                context => new CourseImageExecutor(context)) {
                CourseChoices = drawingChoices,
            };
            yield return new RouteTemplate("image-file", PrintContent.Courses, PrintDestinationKind.File, PrintFormat.Image, PrintHandoff.Raster,
                controller => new RouteSettings {
                    ColorModel = ColorModel.CMYK, AutoRotate = false, FileNamePrefix = "", PrefixIsEventFileName = false,
                    ImageFormat = BitmapCreationSettings.BitmapKind.Png, ImageResolution = 200, ImageQuality = 80, WorldFile = false,
                },
                context => new CourseImageExecutor(context)) {
                CourseChoices = drawingChoices,
            };
        }

        // The routes that write the courses as data into files.
        private static IEnumerable<RouteTemplate> CreateDataFileRoutes()
        {
            yield return new RouteTemplate("map-file", PrintContent.Courses, PrintDestinationKind.File, PrintFormat.MapFile, PrintHandoff.Data,
                controller => new RouteSettings { FileNamePrefix = "", MapFileFormat = FindDefaultMapFileFormat(controller.MapDisplay) },
                context => new CourseMapFileExecutor(context));
            yield return new RouteTemplate("iof-xml-file", PrintContent.Courses, PrintDestinationKind.File, PrintFormat.IofXml, PrintHandoff.Data,
                controller => new RouteSettings { FileName = GetEventFileName(controller), XmlVersion = 3 },
                context => new IofXmlExecutor(context)) {
                CourseChoices = CourseChoices.None,
            };
            yield return new RouteTemplate("gpx-file", PrintContent.Courses, PrintDestinationKind.File, PrintFormat.Gpx, PrintHandoff.Data,
                controller => new RouteSettings { FileName = GetEventFileName(controller), WaypointPrefix = "" },
                context => new GpxExecutor(context)) {
                CourseChoices = CourseChoices.Selection | CourseChoices.AllControlsAtFirst,
            };
            yield return new RouteTemplate("kml-file", PrintContent.Courses, PrintDestinationKind.File, PrintFormat.Kml, PrintHandoff.Data,
                controller => new RouteSettings { FileDivision = CoursePdfSettings.PdfFileCreation.FilePerCourse, FileNamePrefix = "" },
                context => new KmlExecutor(context));
            yield return new RouteTemplate("route-gadget-files", PrintContent.Courses, PrintDestinationKind.File, PrintFormat.RouteGadget, PrintHandoff.Data,
                controller => new RouteSettings { FileName = GetEventFileName(controller), XmlVersion = 3 },
                context => new RouteGadgetExecutor(context)) {
                CourseChoices = CourseChoices.None,
            };
        }

        private static string GetEventFileName(Controller controller)
        {
            return Path.GetFileNameWithoutExtension(controller.FileName);
        }

        // The format that a map file has at first: the format of the map of the event, or OCAD 8 for a map of another type.
        // mapDisplay: the map display of the event.
        internal static MapFileFormat FindDefaultMapFileFormat(MapDisplay mapDisplay)
        {
            return (mapDisplay.MapType == MapType.OCAD) ? mapDisplay.MapVersion : new MapFileFormat(MapFileFormatKind.OCAD, 8);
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

    // The route of a content to a destination: a route template on a destination that takes its format.
    public sealed record PrintRoute
    {
        internal PrintRoute(RouteTemplate template, PrintDestination destination)
        {
            Template = template;
            Destination = destination;
        }

        public RouteTemplate Template { get; }
        public PrintDestination Destination { get; }

        public string Id {
            get { return Template.Id; }
        }

        // The conversion of the colors in the print preview of the route, which is that of its output: of the color model of
        // the pages, and in a PDF file of the courses that of the map view, whose RGB values the file has in RGB.
        // settings: the settings of the route.
        public IColorConverter GetPreviewColorConverter(RouteSettings settings)
        {
            bool isCoursePdf = Template.Content == PrintContent.Courses && Template.Format == PrintFormat.Pdf;
            return isCoursePdf ? SwopColorConverter.Instance : settings.GetPageColorModel().GetColorConverter();
        }

        // Is this the route that a request names?
        // content: the content of the request.
        // destination: the identifier of its destination.
        // route: the identifier of its route.
        public bool IsNamed(PrintContent content, string destination, string route)
        {
            return Template.Content == content && Destination.Id == destination && Id == route;
        }

        // What the route does to the pages.
        // settings: the settings of the route.
        public RouteEffects FindEffects(RouteSettings settings)
        {
            RouteEffects effects = new RouteEffects { Handoff = Template.Handoff };
            if (Template.Format == PrintFormat.SeparatedTiff) {
                effects.Colors = PageColors.Cmyk;
                effects.SamplesPerInch = new SizeF(SeparatedTiffWriter.SamplesPerInchAcross, SeparatedTiffWriter.SamplesPerInchDown);
            }
            else if (Template.Format == PrintFormat.Pdf && settings.ColorModel == ColorModel.CMYK) {
                effects.Colors = PageColors.Cmyk;
            }

            if (settings.ImageResolution is float resolution)
                effects.SamplesPerInch = new SizeF(resolution, resolution);
            return effects;
        }
    }
}
