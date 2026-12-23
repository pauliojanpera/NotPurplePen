// RouteCase.cs
//
// The routes of the print and export dialog, each with the choices that a test makes in the dialog and what comes of them.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using PurplePen;
using PurplePen.MapModel;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// A route, with a presentation that it draws, the choices that a test makes in the dialog, the settings that the class of the
    /// route gets with these choices and without them, and the files that it writes with them.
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
            Descriptions("system-raster", PrintAndExportStart.PrintDescriptions, printUsingPdf: false),
            Descriptions("system-raster", PrintAndExportStart.PrintDescriptions, printUsingPdf: true),
            Descriptions("pdf-file", PrintAndExportStart.DescriptionPdf, printUsingPdf: true, "chosen.pdf"),
            PunchCards("system-raster", PrintAndExportStart.PrintPunchCards, printUsingPdf: false),
            PunchCards("system-raster", PrintAndExportStart.PrintPunchCards, printUsingPdf: true),
            PunchCards("pdf-file", PrintAndExportStart.PunchCardPdf, printUsingPdf: true, "chosen.pdf"),

            new RouteCase("pdf-file", PrintAndExportStart.CoursePdf, MapPresentation.ProcessTones, "p-Exchg-1.pdf", "p-Exchg-2.pdf") {
                CreateSettings = (openEvent, isChosen) => new CoursePdfSettings {
                    FileCreation = isChosen ? CoursePdfSettings.PdfFileCreation.FilePerCoursePart : CoursePdfSettings.PdfFileCreation.FilePerCourse, WriteMapContent = !isChosen,
                },
                Choose = dialog => {
                    dialog.FilesTab.FileDivisionIndex = 2;
                    dialog.FormatTab.MapContent = false;
                },
            },

            new RouteCase("svg-file", PrintAndExportStart.CourseSvg, MapPresentation.Display, "p-Exchg-1.svgz", "p-Exchg-2.svgz") {
                CreateSettings = (openEvent, isChosen) => new CourseSvgSettings {
                    FileCreation = isChosen ? CoursePdfSettings.PdfFileCreation.FilePerCoursePart : CoursePdfSettings.PdfFileCreation.FilePerCourse, WriteMapContent = !isChosen,
                    BitmapHandling = isChosen ? (SvgBitmapHandling)1 : SvgBitmapHandling.Embedded, JpegQuality = isChosen ? 55 : 90, Compress = isChosen,
                    DrawAreaPatternsAndDashesAsSeparateShapes = isChosen, UseUnionForm = isChosen,
                },
                Choose = dialog => {
                    dialog.FilesTab.FileDivisionIndex = 2;
                    dialog.FormatTab.SvgBitmapsIndex = 1;
                    dialog.FormatTab.SvgJpegQuality = 55;
                    dialog.FormatTab.SvgIsCompressed = true;
                    dialog.FormatTab.SvgPatternsAsShapes = true;
                    dialog.FormatTab.SvgUnionForm = true;
                    dialog.FormatTab.MapContent = false;
                },
            },

            new RouteCase("image-file", PrintAndExportStart.CourseImages, MapPresentation.PlatePrinting, "GRC - Exchg-1.jgw", "GRC - Exchg-1.jpg", "GRC - Exchg-2.jgw", "GRC - Exchg-2.jpg") {
                CreateSettings = (openEvent, isChosen) => new BitmapCreationSettings {
                    ExportedBitmapKind = isChosen ? BitmapCreationSettings.BitmapKind.Jpeg : BitmapCreationSettings.BitmapKind.Png, Dpi = isChosen ? 40 : 200, Quality = isChosen ? 60 : 80,
                    WorldFile = isChosen, PrefixIsEventFileName = isChosen,
                },
                Choose = dialog => {
                    dialog.FormatTab.ImageFormat = dialog.FormatTab.ImageFormats.Single(format => format.Kind == BitmapCreationSettings.BitmapKind.Jpeg);
                    dialog.FormatTab.ImageResolutionText = "40";
                    dialog.FormatTab.ImageQuality = 60;
                    dialog.FormatTab.WorldFile = true;
                    dialog.FilesTab.PrefixIsEventFileName = true;
                },
            },
            new RouteCase("separated-tiff-file", PrintAndExportStart.CourseImages, MapPresentation.ScreenedLaserPrinting, "GRC - Exchg-1.tfw", "GRC - Exchg-1.tif", "GRC - Exchg-2.tfw", "GRC - Exchg-2.tif") {
                CreateSettings = (openEvent, isChosen) => new BitmapCreationSettings {
                    ExportedBitmapKind = BitmapCreationSettings.BitmapKind.Tiff, TargetDevice = DeviceProfile.Default, WorldFile = isChosen, PrefixIsEventFileName = isChosen,
                },
                Choose = dialog => {
                    dialog.FormatTab.WorldFile = true;
                    dialog.FilesTab.PrefixIsEventFileName = true;
                },
            },

            new RouteCase("map-file", PrintAndExportStart.CourseMapFiles, MapPresentation.Display, "p-Exchg-1.ocd", "p-Exchg-2.ocd") {
                CreateSettings = CreateMapFileSettings,
                Choose = dialog => dialog.FormatTab.MapFileFormat = dialog.FormatTab.MapFileFormats.Single(format => format.Format.version == 9),
            },
            new RouteCase("iof-xml-file", PrintAndExportStart.IofXml, MapPresentation.Display, "chosen.xml") {
                CreateSettings = (openEvent, isChosen) => isChosen ? 2 : 3,
                Choose = dialog => dialog.FormatTab.XmlVersionIndex = 0,
            },
            new RouteCase("gpx-file", PrintAndExportStart.Gpx, MapPresentation.Display, "chosen.gpx") {
                CreateSettings = (openEvent, isChosen) => new GpxCreationSettings { CodePrefix = isChosen ? "W" : "" },
                Choose = dialog => dialog.FormatTab.WaypointPrefix = "W",
            },
            new RouteCase("kml-file", PrintAndExportStart.Kml, MapPresentation.Display, "p-GRC.kml") {
                CreateSettings = (openEvent, isChosen) => new ExportKmlSettings { FileCreation = isChosen ? ExportKmlSettings.KmlFileCreation.SingleFile : ExportKmlSettings.KmlFileCreation.FilePerCourse },
                Choose = dialog => dialog.FilesTab.FileDivisionIndex = 0,
            },
            new RouteCase("route-gadget-files", PrintAndExportStart.RouteGadget, MapPresentation.Display, "chosen.gfw", "chosen.gif", "chosen.xml") {
                CreateSettings = (openEvent, isChosen) => isChosen ? 2 : 3,
                Choose = dialog => dialog.FormatTab.XmlVersionIndex = 0,
            },
        };

        private RouteCase(string route, PrintAndExportStart start, MapPresentation presentation, params string[] files)
        {
            Route = route;
            Start = start;
            Presentation = presentation;
            Files = files;
        }

        /// <summary>The identifier of the route.</summary>
        public string Route { get; }

        /// <summary>The content and the destination with which the dialog opens.</summary>
        public PrintAndExportStart Start { get; }

        /// <summary>Whether the platform takes the pages as a PDF.</summary>
        public bool PrintUsingPdf { get; private init; } = true;

        /// <summary>The presentation that the map view shows, which the route can draw when it draws one.</summary>
        public MapPresentation Presentation { get; }

        /// <summary>The names of the files of the course with a map exchange, or none for the printer.</summary>
        public IReadOnlyList<string> Files { get; }

        // Whether the content has paper.
        private bool HasPaper => Start.Content != PrintContent.Courses;

        // Creates the settings of the class with the choices or without them, apart from the settings that several classes have.
        private Func<OpenEvent, bool, object> CreateSettings { get; init; } = null!;

        // Makes the choices of the route in the dialog, apart from those that several routes have.
        private Action<PrintAndExportDialogViewModel> Choose { get; init; } = null!;

        /// <summary>
        /// Shows the presentation in the map view, opens the dialog, and makes the choices.
        /// </summary>
        /// <param name="openEvent">The event.</param>
        /// <param name="choices">The choices, or null when the user changes nothing.</param>
        internal PrintAndExportDialogViewModel OpenDialog(OpenEvent openEvent, DialogChoices? choices)
        {
            openEvent.Printing = new StandInPrinting(PrintUsingPdf);
            openEvent.Show(Presentation);
            PrintAndExportDialogViewModel dialog = openEvent.OpenDialog(Start);
            if (choices != null)
                MakeChoices(dialog, choices);
            return dialog;
        }

        // Makes the choices in the dialog.
        private void MakeChoices(PrintAndExportDialogViewModel dialog, DialogChoices choices)
        {
            Choose(dialog);
            SelectCoursesAndFileName(dialog, choices);
            if (dialog.ContentTab.HasMapExchangeChoice)
                dialog.ContentTab.HasMapExchangesOnOneMap = choices.HasMapExchangesOnOneMap;
            if (dialog.PageTab.HasPrintAreaChoice)
                dialog.PageTab.PrintAreaIndex = 1;
            if (dialog.PageTab.HasTurnChoice)
                dialog.PageTab.TurnsWidePage = true;
            if (dialog.FilesTab.HasPrefixChoice)
                dialog.FilesTab.FileNamePrefix = FileNamePrefix;
            if (HasPaper)
                dialog.PageTab.Paper.PaperSizeWithMargins = DialogChoices.Paper;
            if (dialog.FilesTab.HasChoices) {
                dialog.FilesTab.IsOtherFolder = true;
                dialog.FilesTab.OtherFolder = choices.Folder;
            }
        }

        /// <summary>
        /// Makes the choices that belong to the event, which a preset does not have.
        /// </summary>
        /// <param name="dialog">The dialog.</param>
        /// <param name="choices">The choices.</param>
        public static void SelectCoursesAndFileName(PrintAndExportDialogViewModel dialog, DialogChoices choices)
        {
            if (dialog.ContentTab.HasCourseSelection)
                dialog.ContentTab.SelectCourses(choices.CourseIds, choices.Variations);
            if (dialog.FilesTab.HasFileNameChoice)
                dialog.FilesTab.FileName = DialogChoices.FileName;
        }

        /// <summary>
        /// The settings that the class of the route gets, and the paper, as PrintAndExportRouteTests describes them.
        /// </summary>
        /// <param name="openEvent">The event.</param>
        /// <param name="choices">The choices, or null when the user changes nothing.</param>
        internal string DescribeSettings(OpenEvent openEvent, DialogChoices? choices)
        {
            bool isChosen = choices != null, hasAllControls = Route == "gpx-file";
            object settings = CreateSettings(openEvent, isChosen);
            foreach ((string name, object value) in new (string, object)[] {
                ("CourseIds", choices?.CourseIds ?? CourseSelection.AllOf(openEvent.Controller.GetEventDB(), hasAllControls).CourseIds),
                ("AllCourses", !isChosen),
                ("VariationChoicesPerCourse", choices?.Variations ?? new Dictionary<Id<Course>, VariationChoices>()),
                ("Presentation", Presentation),
                ("PageChoices", new CoursePageChoices { HasMapExchangesOnOneMap = choices?.HasMapExchangesOnOneMap == true, CropsLargePrintArea = !isChosen || Route is "image-file" or "separated-tiff-file", TurnsWidePage = isChosen }),
                ("outputDirectory", choices?.Folder ?? openEvent.Folder),
                ("filePrefix", isChosen ? FileNamePrefix : ""),
            })
                settings.GetType().GetField(name, BindingFlags.Public | BindingFlags.Instance)?.SetValue(settings, value);

            PrintingPaperSizeWithMargins letter = new PrintingPaperSizeWithMargins(PrintingStandards.StandardPaperSizes[PrintingStandards.DefaultEnglishPaperSizeIndex],
                                                                                   new PrintingMarginSize(PrintingStandards.DefaultDescriptionsEnglishMarginInHundreths));
            return SettingsDescription.Of(settings, !HasPaper ? null : isChosen ? DialogChoices.Paper : letter);
        }

        /// <summary>The name of the case, which NUnit shows.</summary>
        public override string ToString()
        {
            return Start.Content + " " + Route + (PrintUsingPdf ? "" : " without a PDF");
        }

        // ===== The routes that are here several times =====

        private static RouteCase PrintingOfCourses(bool printUsingPdf)
        {
            return new RouteCase("system-raster", PrintAndExportStart.PrintCourses, MapPresentation.PlatePrinting) {
                PrintUsingPdf = printUsingPdf,
                CreateSettings = (openEvent, isChosen) => new CoursePrintSettings { Count = isChosen ? 2 : 1, PauseAfterCourseOrPart = isChosen },
                Choose = dialog => {
                    dialog.JobTab.Copies = 2;
                    dialog.JobTab.PauseAfterCourse = true;
                },
            };
        }

        private static RouteCase Descriptions(string route, PrintAndExportStart start, bool printUsingPdf, params string[] files)
        {
            return new RouteCase(route, start, MapPresentation.Display, files) {
                PrintUsingPdf = printUsingPdf,
                CreateSettings = (openEvent, isChosen) => isChosen ? new DescriptionPrintSettings {
                    CountKind = CorePrintingCountKind.DescriptionCount, Count = 4, BoxSize = 5.5F, UseCourseDefault = false, DescKind = DescriptionKind.SymbolsAndText,
                } : new DescriptionPrintSettings(),
                Choose = dialog => {
                    dialog.ContentTab.DescriptionLayoutIndex = 2;
                    dialog.ContentTab.DescriptionCount = 4;
                    dialog.ContentTab.DescriptionKindIndex = 3;
                    dialog.ContentTab.DescriptionLineSize = 5.5m;
                },
            };
        }

        private static RouteCase PunchCards(string route, PrintAndExportStart start, bool printUsingPdf, params string[] files)
        {
            return new RouteCase(route, start, MapPresentation.Display, files) {
                PrintUsingPdf = printUsingPdf,
                CreateSettings = (openEvent, isChosen) => isChosen ? new CorePunchPrintSettings { Count = 2, BoxSize = 15.5F } : new CorePunchPrintSettings(),
                Choose = dialog => {
                    dialog.ContentTab.PunchCardCopies = 2;
                    dialog.ContentTab.PunchBoxSize = 15.5m;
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
    /// The courses, the paper and the files that a test chooses in the dialog.
    /// </summary>
    public sealed class DialogChoices
    {
        /// <summary>The name of the file of a route that writes one.</summary>
        public const string FileName = "chosen";

        /// <summary>The paper of the descriptions and of the punch cards.</summary>
        public static readonly PrintingPaperSizeWithMargins Paper = new PrintingPaperSizeWithMargins(new PrintingPaperSize(true, new PrintingPaperSize("A5", 583, 827)), new PrintingMarginSize(33, 34, 35, 36));

        // openEvent: the event.
        // folder: the name of the folder of the files, which is made in the folder of the event.
        // courseIds: the courses, where None is all the controls.
        internal DialogChoices(OpenEvent openEvent, string folder, params Id<Course>[] courseIds)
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
