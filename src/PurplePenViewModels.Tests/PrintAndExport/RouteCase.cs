// RouteCase.cs
//
// The routes of the prints and the exports, each with the choices that a test makes in the recipe panel and what comes of them.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PurplePen;
using PurplePen.MapModel;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// A route, with a presentation that it draws, the choices that a test makes in the panel, the settings that the class of the
    /// route gets with these choices and without them, and the files that it writes with them. The content and the format tell the route.
    /// </summary>
    public sealed class RouteCase
    {
        private const string FileNamePrefix = "p";

        /// <summary>
        /// The routes. Those to the printer are here twice: on a platform that takes the pages as a PDF, and on one that does not.
        /// </summary>
        public static readonly RouteCase[] All = {
            PrintingOfCourses(printUsingPdf: false),
            PrintingOfCourses(printUsingPdf: true),
            Descriptions(PrintFormat.Raster, PrintAndExportStart.PrintDescriptions, printUsingPdf: false),
            Descriptions(PrintFormat.Raster, PrintAndExportStart.PrintDescriptions, printUsingPdf: true),
            Descriptions(PrintFormat.Pdf, PrintAndExportStart.DescriptionPdf, printUsingPdf: true, "chosen.pdf"),
            PunchCards(PrintFormat.Raster, PrintAndExportStart.PrintPunchCards, printUsingPdf: false),
            PunchCards(PrintFormat.Raster, PrintAndExportStart.PrintPunchCards, printUsingPdf: true),
            PunchCards(PrintFormat.Pdf, PrintAndExportStart.PunchCardPdf, printUsingPdf: true, "chosen.pdf"),

            new RouteCase(PrintFormat.Pdf, PrintAndExportStart.CoursePdf, MapPresentation.ProcessTones, "p-Exchg-1.pdf", "p-Exchg-2.pdf") {
                CreateSettings = (openEvent, isChosen) => new CoursePdfSettings {
                    FileCreation = isChosen ? CoursePdfSettings.PdfFileCreation.FilePerCoursePart : CoursePdfSettings.PdfFileCreation.FilePerCourse, WriteMapContent = !isChosen,
                },
                Choose = panel => {
                    panel.DestinationTab.Files.Select(CoursePdfSettings.PdfFileCreation.FilePerCoursePart);
                    panel.FormatTab.FormatSettings.MapContent = false;
                },
            },

            new RouteCase(PrintFormat.Svg, PrintAndExportStart.CourseSvg, MapPresentation.Display, "p-Exchg-1.svgz", "p-Exchg-2.svgz") {
                CreateSettings = (openEvent, isChosen) => new CourseSvgSettings {
                    FileCreation = isChosen ? CoursePdfSettings.PdfFileCreation.FilePerCoursePart : CoursePdfSettings.PdfFileCreation.FilePerCourse, WriteMapContent = !isChosen,
                    BitmapHandling = isChosen ? (SvgBitmapHandling)1 : SvgBitmapHandling.Embedded, JpegQuality = isChosen ? 55 : 90, Compress = isChosen,
                    DrawAreaPatternsAndDashesAsSeparateShapes = isChosen, UseUnionForm = isChosen,
                },
                Choose = panel => {
                    panel.DestinationTab.Files.Select(CoursePdfSettings.PdfFileCreation.FilePerCoursePart);
                    panel.FormatTab.FormatSettings.SvgBitmapsIndex = 1;
                    panel.FormatTab.FormatSettings.SvgJpegQuality = 55;
                    panel.FormatTab.FormatSettings.SvgIsCompressed = true;
                    panel.FormatTab.FormatSettings.SvgPatternsAsShapes = true;
                    panel.FormatTab.FormatSettings.SvgUnionForm = true;
                    panel.FormatTab.FormatSettings.MapContent = false;
                },
            },

            CourseImages(PrintFormat.Png, BitmapCreationSettings.BitmapKind.Png, "GRC - Exchg-1.pgw", "GRC - Exchg-1.png", "GRC - Exchg-2.pgw", "GRC - Exchg-2.png"),
            CourseImages(PrintFormat.Jpeg, BitmapCreationSettings.BitmapKind.Jpeg, "GRC - Exchg-1.jgw", "GRC - Exchg-1.jpg", "GRC - Exchg-2.jgw", "GRC - Exchg-2.jpg"),
            CourseImages(PrintFormat.Gif, BitmapCreationSettings.BitmapKind.Gif, "GRC - Exchg-1.gfw", "GRC - Exchg-1.gif", "GRC - Exchg-2.gfw", "GRC - Exchg-2.gif"),
            new RouteCase(PrintFormat.SeparatedTiff, PrintAndExportStart.CourseImages, MapPresentation.ScreenedLaserPrinting, "GRC - Exchg-1.tfw", "GRC - Exchg-1.tif", "GRC - Exchg-2.tfw", "GRC - Exchg-2.tif") {
                CreateSettings = (openEvent, isChosen) => new BitmapCreationSettings {
                    ExportedBitmapKind = BitmapCreationSettings.BitmapKind.Tiff, TargetDevice = DeviceProfile.Default, WorldFile = isChosen, PrefixIsEventFileName = isChosen,
                },
                Choose = panel => {
                    panel.FormatTab.FormatSettings.WorldFile = true;
                    panel.DestinationTab.Files.PrefixIsEventFileName = true;
                },
            },

            new RouteCase(PrintFormat.MapFile, PrintAndExportStart.CourseMapFiles, MapPresentation.Display, "p-Exchg-1.ocd", "p-Exchg-2.ocd") {
                CreateSettings = CreateMapFileSettings,
                Choose = panel => panel.FormatTab.FormatSettings.MapFileFormat = panel.FormatTab.FormatSettings.MapFileFormats.Single(format => format.Format.version == 9),
            },
            new RouteCase(PrintFormat.IofXml, PrintAndExportStart.IofXml, MapPresentation.Display, "chosen.xml") {
                CreateSettings = (openEvent, isChosen) => isChosen ? 2 : 3,
                Choose = panel => panel.FormatTab.FormatSettings.XmlVersionIndex = 0,
            },
            new RouteCase(PrintFormat.Gpx, PrintAndExportStart.Gpx, MapPresentation.Display, "chosen.gpx") {
                CreateSettings = (openEvent, isChosen) => new GpxCreationSettings { CodePrefix = isChosen ? "W" : "" },
                Choose = panel => panel.FormatTab.FormatSettings.WaypointPrefix = "W",
            },
            new RouteCase(PrintFormat.Kml, PrintAndExportStart.Kml, MapPresentation.Display, "p-GRC.kml") {
                CreateSettings = (openEvent, isChosen) => new ExportKmlSettings { FileCreation = isChosen ? ExportKmlSettings.KmlFileCreation.SingleFile : ExportKmlSettings.KmlFileCreation.FilePerCourse },
                Choose = panel => panel.DestinationTab.Files.Select(CoursePdfSettings.PdfFileCreation.SingleFile),
            },
            new RouteCase(PrintFormat.RouteGadget, PrintAndExportStart.RouteGadget, MapPresentation.Display, "chosen.gfw", "chosen.gif", "chosen.xml") {
                CreateSettings = (openEvent, isChosen) => isChosen ? 2 : 3,
                Choose = panel => panel.FormatTab.FormatSettings.XmlVersionIndex = 0,
            },
        };

        private RouteCase(PrintFormat format, PrintAndExportStart start, MapPresentation presentation, params string[] files)
        {
            Format = format;
            Start = start;
            Presentation = presentation;
            Files = files;
        }

        /// <summary>The format.</summary>
        public PrintFormat Format { get; }

        /// <summary>The content and the formats of the command that opens the panel.</summary>
        public PrintAndExportStart Start { get; }

        /// <summary>Whether the platform takes the pages as a PDF.</summary>
        public bool PrintUsingPdf { get; private init; } = true;

        /// <summary>The presentation that the map view shows, which the route can draw when it draws one.</summary>
        public MapPresentation Presentation { get; }

        /// <summary>The names of the files of the course with a map exchange, or none for the printer.</summary>
        public IReadOnlyList<string> Files { get; }

        /// <summary>Whether the files have the courses as data, for another program or for RouteGadget.</summary>
        public bool HasData => Format is PrintFormat.MapFile or PrintFormat.IofXml or PrintFormat.Gpx or PrintFormat.Kml or PrintFormat.RouteGadget;

        // Whether the content has paper.
        private bool HasPaper => Start.Content is PrintContent.Descriptions or PrintContent.PunchCards;

        // Whether the route draws the print area alone.
        private bool MakesImages => Format is PrintFormat.Png or PrintFormat.Jpeg or PrintFormat.Gif or PrintFormat.SeparatedTiff;

        // Creates the settings of the class with the choices or without them, apart from the settings that several classes have.
        private Func<OpenEvent, bool, object> CreateSettings { get; init; } = null!;

        // Makes the choices of the route in the panel, apart from those that several routes have.
        private Action<RecipePanelViewModel> Choose { get; init; } = null!;

        /// <summary>
        /// Shows the presentation in the map view, opens the panel by the command of the menu, selects the format when the command has several, and
        /// makes the choices.
        /// </summary>
        /// <param name="openEvent">The event, on a platform that prints.</param>
        /// <param name="choices">The choices, or null when the user changes nothing.</param>
        internal RecipePanelViewModel OpenPanel(OpenEvent openEvent, PanelChoices? choices)
        {
            openEvent.Printing!.PrintUsingPdf = PrintUsingPdf;
            openEvent.SelectRecipeOf(Presentation);
            RecipePanelViewModel panel = openEvent.OpenPanel(Start);
            panel.Find(Format).Select();
            if (choices != null)
                MakeChoices(panel, choices);
            return panel;
        }

        /// <summary>
        /// Makes the choices in the panel.
        /// </summary>
        /// <param name="panel">The panel.</param>
        /// <param name="choices">The choices.</param>
        internal void MakeChoices(RecipePanelViewModel panel, PanelChoices choices)
        {
            Choose(panel);
            if (panel.ContentStep.CoursesQuestion.IsConcerned) {
                panel.ContentStep.HasSelectedCourses = true;
                panel.ContentStep.SelectCourses(choices.CourseIds.Where(id => id.IsNotNone).ToArray(), choices.Variations);
                panel.ContentStep.HasAllControls = choices.CourseIds.Any(id => id.IsNone);
            }
            if (panel.DestinationTab.Files.HasFileNameChoice)
                panel.DestinationTab.Files.FileName = PanelChoices.FileName;
            if (panel.ContentStep.HasMapExchangeChoice)
                panel.ContentStep.HasMapExchangesOnOneMap = choices.HasMapExchangesOnOneMap;
            if (panel.PageTab.LargePrintAreaQuestion.IsConcerned)
                panel.PageTab.PrintAreaIndex = 1;
            if (panel.PageTab.WidePageQuestion.IsConcerned)
                panel.PageTab.TurnsWidePage = true;
            if (panel.DestinationTab.Files.HasPrefixChoice)
                panel.DestinationTab.Files.FileNamePrefix = FileNamePrefix;
            if (HasPaper)
                panel.PageTab.Paper.PaperSizeWithMargins = PanelChoices.Paper;
            if (panel.DestinationTab.Files.Folder.HasChoices) {
                panel.DestinationTab.Files.Folder.BaseFolderIndex = (int)BaseFolder.Other;
                panel.DestinationTab.Files.Folder.FolderPath = choices.Folder;
            }
        }

        /// <summary>
        /// The settings that the class of the route gets, and the paper, as PrintAndExportRouteTests describes them.
        /// </summary>
        /// <param name="openEvent">The event.</param>
        /// <param name="choices">The choices, or null when the user changes nothing.</param>
        internal string DescribeSettings(OpenEvent openEvent, PanelChoices? choices)
        {
            bool isChosen = choices != null, hasAllControls = Format == PrintFormat.Gpx;
            object settings = CreateSettings(openEvent, isChosen);
            foreach ((string name, object value) in new (string, object)[] {
                ("CourseIds", choices?.CourseIds ?? CourseSelection.AllOf(openEvent.Controller.GetEventDB(), hasAllControls).CourseIds),
                ("AllCourses", !isChosen),
                ("VariationChoicesPerCourse", choices?.Variations ?? new Dictionary<Id<Course>, VariationChoices>()),
                ("Presentation", Presentation),
                ("PageChoices", new CoursePageChoices { HasMapExchangesOnOneMap = choices?.HasMapExchangesOnOneMap == true, CropsLargePrintArea = !isChosen || MakesImages, TurnsWidePage = isChosen }),
                ("outputDirectory", choices?.Folder ?? openEvent.Folder),
                ("filePrefix", isChosen ? FileNamePrefix : ""),
            })
                settings.GetType().GetField(name, BindingFlags.Public | BindingFlags.Instance)?.SetValue(settings, value);

            PrintingPaperSizeWithMargins letter = new PrintingPaperSizeWithMargins(PrintingStandards.StandardPaperSizes[PrintingStandards.DefaultEnglishPaperSizeIndex],
                                                                                   new PrintingMarginSize(PrintingStandards.DefaultDescriptionsEnglishMarginInHundreths));
            return SettingsDescription.Of(settings, !HasPaper ? null : isChosen ? PanelChoices.Paper : letter);
        }

        /// <summary>The name of the case, which NUnit shows.</summary>
        public override string ToString()
        {
            return Start.Content + " " + Format + (PrintUsingPdf ? "" : " without a PDF");
        }

        // ===== The routes that are here several times =====

        private static RouteCase PrintingOfCourses(bool printUsingPdf)
        {
            return new RouteCase(PrintFormat.Raster, PrintAndExportStart.PrintCourses, MapPresentation.PlatePrinting) {
                PrintUsingPdf = printUsingPdf,
                CreateSettings = (openEvent, isChosen) => new CoursePrintSettings { Count = isChosen ? 2 : 1, PauseAfterCourseOrPart = isChosen },
                Choose = panel => {
                    panel.DestinationTab.Job.Copies = 2;
                    panel.DestinationTab.Job.PauseAfterCourse = true;
                },
            };
        }

        private static RouteCase CourseImages(PrintFormat format, BitmapCreationSettings.BitmapKind kind, params string[] files)
        {
            bool hasQuality = format == PrintFormat.Jpeg;
            return new RouteCase(format, PrintAndExportStart.CourseImages, MapPresentation.PlatePrinting, files) {
                CreateSettings = (openEvent, isChosen) => new BitmapCreationSettings {
                    ExportedBitmapKind = kind, Dpi = isChosen ? 40 : 200, Quality = (isChosen && hasQuality) ? 60 : 80, WorldFile = isChosen, PrefixIsEventFileName = isChosen,
                },
                Choose = panel => {
                    panel.FormatTab.FormatSettings.ImageResolutionText = "40";
                    Assert.That(panel.FormatTab.FormatSettings.ImageQualityQuestion.IsConcerned, Is.EqualTo(hasQuality));
                    if (hasQuality)
                        panel.FormatTab.FormatSettings.ImageQuality = 60;
                    panel.FormatTab.FormatSettings.WorldFile = true;
                    panel.DestinationTab.Files.PrefixIsEventFileName = true;
                },
            };
        }

        private static RouteCase Descriptions(PrintFormat format, PrintAndExportStart start, bool printUsingPdf, params string[] files)
        {
            return new RouteCase(format, start, MapPresentation.Display, files) {
                PrintUsingPdf = printUsingPdf,
                CreateSettings = (openEvent, isChosen) => isChosen ? new DescriptionPrintSettings {
                    CountKind = CorePrintingCountKind.DescriptionCount, Count = 4, BoxSize = 5.5F, UseCourseDefault = false, DescKind = DescriptionKind.SymbolsAndText,
                } : new DescriptionPrintSettings(),
                Choose = panel => {
                    panel.ContentStep.DescriptionLayoutIndex = 2;
                    panel.ContentStep.DescriptionCount = 4;
                    panel.ContentStep.DescriptionKindIndex = 3;
                    panel.ContentStep.DescriptionLineSize = 5.5m;
                },
            };
        }

        private static RouteCase PunchCards(PrintFormat format, PrintAndExportStart start, bool printUsingPdf, params string[] files)
        {
            return new RouteCase(format, start, MapPresentation.Display, files) {
                PrintUsingPdf = printUsingPdf,
                CreateSettings = (openEvent, isChosen) => isChosen ? new CorePunchPrintSettings { Count = 2, BoxSize = 15.5F } : new CorePunchPrintSettings(),
                Choose = panel => {
                    panel.ContentStep.PunchCardCopies = 2;
                    panel.ContentStep.PunchBoxSize = 15.5m;
                },
            };
        }

        // The settings of a map file, which has the purple of the event.
        private static OcadCreationSettings CreateMapFileSettings(OpenEvent openEvent, bool isChosen)
        {
            MapDisplay mapDisplay = openEvent.Controller.MapDisplay;
            OcadCreationSettings settings = new OcadCreationSettings { fileFormat = isChosen ? new MapFileFormat(MapFileFormatKind.OCAD, 9) : mapDisplay.MapVersion };
            FindPurple.GetPurpleColor(mapDisplay, openEvent.Controller.GetCourseAppearance(), out settings.colorOcadId,
                                      out settings.cyan, out settings.magenta, out settings.yellow, out settings.black, out settings.purpleOverprint);
            return settings;
        }
    }

    /// <summary>
    /// The courses, the paper and the files that a test chooses in the panel.
    /// </summary>
    public sealed class PanelChoices
    {
        /// <summary>The name of the file of a route that writes one.</summary>
        public const string FileName = "chosen";

        /// <summary>The paper of the descriptions and of the punch cards.</summary>
        public static readonly PrintingPaperSizeWithMargins Paper = new PrintingPaperSizeWithMargins(new PrintingPaperSize(true, new PrintingPaperSize("A5", 583, 827)), new PrintingMarginSize(33, 34, 35, 36));

        // openEvent: the event.
        // folder: the name of the folder of the files, which is made in the folder of the event.
        // courseIds: the courses, where None is all the controls.
        internal PanelChoices(OpenEvent openEvent, string folder, params Id<Course>[] courseIds)
        {
            Folder = Directory.CreateDirectory(Path.Combine(openEvent.Folder, folder)).FullName;
            CourseIds = courseIds;
            Variations = new Dictionary<Id<Course>, VariationChoices> {
                { openEvent.FindCourse("Relay"), new VariationChoices { Kind = VariationChoices.VariationChoicesKind.ChosenVariations, ChosenVariations = new List<string> { "A" } } },
            };
        }

        /// <summary>The folder of the files.</summary>
        public string Folder { get; }

        /// <summary>The courses, where None is all the controls.</summary>
        public Id<Course>[] CourseIds { get; }

        /// <summary>Whether the parts of a course with map exchanges are on one map.</summary>
        public bool HasMapExchangesOnOneMap { get; init; }

        /// <summary>The variations of the courses.</summary>
        public Dictionary<Id<Course>, VariationChoices> Variations { get; }
    }
}
