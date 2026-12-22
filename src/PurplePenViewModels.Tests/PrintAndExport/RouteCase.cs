// RouteCase.cs
//
// The routes of the print and export dialog, each with the old command and the old dialog that do the same, and the choices
// that a test makes in both dialogs.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.Input;
using PurplePen;
using PurplePen.MapModel;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// A route, and the old command and dialog that do the same.
    /// </summary>
    public sealed class RouteCase
    {
        /// <summary>
        /// The routes, each with the old command that does the same. The routes to the printer are here twice: on a platform that
        /// takes the pages as a PDF, and on one that does not.
        /// </summary>
        public static readonly RouteCase[] All = {
            PrintingOfCourses("system-raster", printUsingPdf: false),
            PrintingOfCourses("system-raster", printUsingPdf: true),
            Descriptions("system-raster", PrintAndExportStart.PrintDescriptions, printUsingPdf: false, viewModel => viewModel.PrintDescriptionsCommand),
            Descriptions("system-raster", PrintAndExportStart.PrintDescriptions, printUsingPdf: true, viewModel => viewModel.PrintDescriptionsCommand),
            Descriptions("pdf-file", PrintAndExportStart.DescriptionPdf, printUsingPdf: true, viewModel => viewModel.CreateDescriptionPdfCommand),
            PunchCards("system-raster", PrintAndExportStart.PrintPunchCards, printUsingPdf: false, viewModel => viewModel.PrintPunchCardsCommand),
            PunchCards("system-raster", PrintAndExportStart.PrintPunchCards, printUsingPdf: true, viewModel => viewModel.PrintPunchCardsCommand),
            PunchCards("pdf-file", PrintAndExportStart.PunchCardPdf, printUsingPdf: true, viewModel => viewModel.CreatePunchcardPdfCommand),

            Of<CreatePdfCoursesDialogViewModel>("pdf-file", PrintAndExportStart.CoursePdf, viewModel => viewModel.CreateCoursePdfCommand, old => old.Settings,
                (old, choices) => {
                    old.SelectedCourseDesignators = choices.Designators;
                    old.VariationChoicesPerCourse = choices.Variations;
                    old.MultiPageIndex = 1;
                    old.PrintBaseMapIndex = 1;
                    old.ColorModelIndex = 0;
                    old.MergeParts = true;
                    old.FileFormatIndex = 2;
                    old.FilePrefix = "p-";
                    (old.UseFileDirectory, old.UseOtherDirectory, old.OutputDirectory) = (false, true, choices.Folder);
                },
                (dialog, choices) => {
                    ChooseDrawing(dialog, choices);
                    dialog.PageTab.PrintAreaIndex = 1;
                    dialog.ColorTab.ColorModelIndex = 0;
                    dialog.FilesTab.FileDivisionIndex = 2;
                    ChoosePrefixAndFolder(dialog, choices);
                }),

            Of<CreateSvgCoursesDialogViewModel>("svg-file", PrintAndExportStart.CourseSvg, viewModel => viewModel.CreateCourseSvgCommand, old => old.Settings,
                (old, choices) => {
                    old.SelectedCourseDesignators = choices.Designators;
                    old.VariationChoicesPerCourse = choices.Variations;
                    old.MultiPageIndex = 1;
                    old.PrintBaseMapIndex = 1;
                    old.ColorModelIndex = 0;
                    old.MergeParts = true;
                    old.FileFormatIndex = 2;
                    old.FilePrefix = "p-";
                    old.BitmapHandlingIndex = 1;
                    old.JpegQuality = 55;
                    old.Compress = true;
                    old.DrawAreaPatternsAndDashesAsSeparateShapes = true;
                    old.UseUnionForm = true;
                    old.WriteMapContent = false;
                    (old.UseFileDirectory, old.UseOtherDirectory, old.OutputDirectory) = (false, true, choices.Folder);
                },
                (dialog, choices) => {
                    ChooseDrawing(dialog, choices);
                    dialog.PageTab.PrintAreaIndex = 1;
                    dialog.ColorTab.ColorModelIndex = 0;
                    dialog.FilesTab.FileDivisionIndex = 2;
                    dialog.FormatTab.SvgBitmapsIndex = 1;
                    dialog.FormatTab.SvgJpegQuality = 55;
                    dialog.FormatTab.SvgIsCompressed = true;
                    dialog.FormatTab.SvgPatternsAsShapes = true;
                    dialog.FormatTab.SvgUnionForm = true;
                    dialog.FormatTab.MapContent = false;
                    ChoosePrefixAndFolder(dialog, choices);
                }),

            Images("image-file", PrintFormat.Image,
                old => {
                    old.SelectedFileFormat = old.AvailableFileFormats.Single(format => format.Kind == BitmapCreationSettings.BitmapKind.Jpeg);
                    old.DpiText = "40";
                    old.Quality = 60;
                    old.ColorModelIndex = 0;
                },
                dialog => {
                    dialog.FormatTab.ImageFormat = dialog.FormatTab.ImageFormats.Single(format => format.Kind == BitmapCreationSettings.BitmapKind.Jpeg);
                    dialog.FormatTab.ImageResolutionText = "40";
                    dialog.FormatTab.ImageQuality = 60;
                    dialog.ColorTab.ColorModelIndex = 0;
                }),
            Images("separated-tiff-file", PrintFormat.SeparatedTiff,
                old => old.SelectedFileFormat = old.AvailableFileFormats.Single(format => format.Kind == BitmapCreationSettings.BitmapKind.Tiff),
                dialog => { }),

            Of<CreateOcadFilesDialogViewModel>("map-file", PrintAndExportStart.CourseMapFiles, viewModel => viewModel.CreateOcadFilesCommand, old => old.Settings,
                (old, choices) => {
                    old.SelectedCourseDesignators = choices.Designators;
                    old.VariationChoicesPerCourse = choices.Variations;
                    old.SelectedFileFormat = old.AvailableFileFormats.Single(format => format.Format.version == 9);
                    old.FilePrefix = "p-";
                    (old.UseFileDirectory, old.UseOtherDirectory, old.OutputDirectory) = (false, true, choices.Folder);
                },
                (dialog, choices) => {
                    dialog.ContentTab.SelectCourses(choices.CourseIds, choices.Variations);
                    dialog.FormatTab.MapFileFormat = dialog.FormatTab.MapFileFormats.Single(format => format.Format.version == 9);
                    ChoosePrefixAndFolder(dialog, choices);
                }),

            // The old command only asks for the file, whose type gives the version.
            Of<FileSaveViewModel>("iof-xml-file", PrintAndExportStart.IofXml, viewModel => viewModel.CreateXmlCommand, old => (old.FileFilterIndex == 2) ? 2 : 3,
                (old, choices) => old.FileFilterIndex = 2,
                (dialog, choices) => {
                    dialog.FormatTab.XmlVersionIndex = 0;
                    ChooseFileAndFolder(dialog, choices);
                }),

            Of<CreateGpxDialogViewModel>("gpx-file", PrintAndExportStart.Gpx, viewModel => viewModel.CreateGpxCommand, ReadGpxSettings,
                (old, choices) => {
                    old.SelectedCourses = choices.CourseIds;
                    old.AllCoursesSelected = false;
                    old.CodePrefix = "W";
                },
                (dialog, choices) => {
                    dialog.ContentTab.SelectCourses(choices.CourseIds, choices.Variations);
                    dialog.FormatTab.WaypointPrefix = "W";
                    ChooseFileAndFolder(dialog, choices);
                }),

            Of<CreateKmlFilesDialogViewModel>("kml-file", PrintAndExportStart.Kml, viewModel => viewModel.CreateKmlFilesCommand, old => old.Settings,
                (old, choices) => {
                    old.SelectedCourseDesignators = choices.Designators;
                    old.VariationChoicesPerCourse = choices.Variations;
                    old.FileCreation = ExportKmlSettings.KmlFileCreation.SingleFile;
                    old.FilePrefix = "p-";
                    (old.UseFileDirectory, old.UseOtherDirectory, old.OutputDirectory) = (false, true, choices.Folder);
                },
                (dialog, choices) => {
                    dialog.ContentTab.SelectCourses(choices.CourseIds, choices.Variations);
                    dialog.FilesTab.FileDivisionIndex = 0;
                    ChoosePrefixAndFolder(dialog, choices);
                }),

            Of<CreateRouteGadgetDialogViewModel>("route-gadget-files", PrintAndExportStart.RouteGadget, viewModel => viewModel.CreateRouteGadgetFilesCommand, old => old.Settings,
                (old, choices) => {
                    old.FileBaseName = DialogChoices.FileName;
                    old.XmlVersion = 2;
                    (old.UseFileDirectory, old.UseOtherDirectory, old.OutputDirectory) = (false, true, choices.Folder);
                },
                (dialog, choices) => {
                    dialog.FormatTab.XmlVersionIndex = 0;
                    ChooseFileAndFolder(dialog, choices);
                }),
        };

        private RouteCase(string route, PrintAndExportStart start, bool printUsingPdf, Func<MainWindowViewModel, IAsyncRelayCommand> oldCommand)
        {
            Route = route;
            Start = start;
            PrintUsingPdf = printUsingPdf;
            OldCommand = oldCommand;
        }

        /// <summary>The identifier of the route.</summary>
        public string Route { get; }

        /// <summary>The content and the destination with which the new dialog opens.</summary>
        public PrintAndExportStart Start { get; }

        /// <summary>Whether the platform takes the pages as a PDF.</summary>
        public bool PrintUsingPdf { get; }

        /// <summary>The old command.</summary>
        public Func<MainWindowViewModel, IAsyncRelayCommand> OldCommand { get; }

        /// <summary>Makes the choices in a dialog of the old command, and tells whether it is the one that has the settings.</summary>
        public Func<object, DialogChoices, bool> ChooseInOldDialog { get; private init; } = null!;

        /// <summary>Selects the format in a dialog of the old command, when the dialog has several routes, and tells whether it is the one that has the settings.</summary>
        public Func<object, bool> ChooseFormatInOldDialog { get; private init; } = null!;

        /// <summary>The settings of the old dialog.</summary>
        public Func<object, object?> ReadOldSettings { get; private init; } = null!;

        /// <summary>Makes the same choices in the new dialog.</summary>
        public Action<PrintAndExportDialogViewModel, DialogChoices> ChooseInNewDialog { get; private init; } = null!;

        /// <summary>Selects the route in the new dialog, when the start has several.</summary>
        public Action<PrintAndExportDialogViewModel> ChooseFormatInNewDialog { get; private init; } = dialog => { };

        /// <summary>
        /// Describes a route whose old dialog has a view model of a type.
        /// </summary>
        public static RouteCase Of<TOldDialog>(string route, PrintAndExportStart start, Func<MainWindowViewModel, IAsyncRelayCommand> oldCommand,
                                               Func<TOldDialog, object?> readOldSettings, Action<TOldDialog, DialogChoices> chooseInOldDialog,
                                               Action<PrintAndExportDialogViewModel, DialogChoices> chooseInNewDialog, bool printUsingPdf = true) where TOldDialog : class
        {
            return new RouteCase(route, start, printUsingPdf, oldCommand) {
                ReadOldSettings = dialog => readOldSettings((TOldDialog)dialog),
                ChooseFormatInOldDialog = dialog => dialog is TOldDialog,
                ChooseInOldDialog = (dialog, choices) => {
                    if (dialog is not TOldDialog oldDialog)
                        return false;
                    chooseInOldDialog(oldDialog, choices);
                    return true;
                },
                ChooseInNewDialog = chooseInNewDialog,
            };
        }

        /// <summary>
        /// The case of one of the formats of the old dialog of the images.
        /// </summary>
        internal RouteCase WithFormat(PrintFormat format, Action<CreateImageFilesDialogViewModel> chooseInOldDialog, Action<PrintAndExportDialogViewModel> chooseInNewDialog)
        {
            Action<PrintAndExportDialogViewModel> selectDestination = dialog => dialog.SelectDestination(PrintDestination.OfFiles(format));
            return new RouteCase(Route, Start, PrintUsingPdf, OldCommand) {
                ReadOldSettings = ReadOldSettings,
                ChooseFormatInOldDialog = dialog => {
                    if (dialog is not CreateImageFilesDialogViewModel oldDialog)
                        return false;
                    if (format == PrintFormat.SeparatedTiff)
                        chooseInOldDialog(oldDialog);
                    return true;
                },
                ChooseInOldDialog = (dialog, choices) => {
                    if (dialog is CreateImageFilesDialogViewModel oldDialog)
                        chooseInOldDialog(oldDialog);
                    return ChooseInOldDialog(dialog, choices);
                },
                ChooseFormatInNewDialog = selectDestination,
                ChooseInNewDialog = (dialog, choices) => {
                    selectDestination(dialog);
                    chooseInNewDialog(dialog);
                    ChooseInNewDialog(dialog, choices);
                },
            };
        }

        /// <summary>The name of the case, which NUnit shows.</summary>
        public override string ToString()
        {
            return Start.Content + " " + Route + (PrintUsingPdf ? "" : " without a PDF");
        }

        // ===== The choices that several dialogs share =====

        private static RouteCase PrintingOfCourses(string route, bool printUsingPdf)
        {
            return Of<PrintCoursesDialogViewModel>(route, PrintAndExportStart.PrintCourses, viewModel => viewModel.PrintCoursesCommand, old => old.Settings,
                (old, choices) => {
                    old.SelectedCourseDesignators = choices.Designators;
                    old.VariationChoicesPerCourse = choices.Variations;
                    old.Copies = 2;
                    old.PausePrinting = true;
                    old.MultiPageIndex = 1;
                    old.ColorModelIndex = 0;
                    old.MergeParts = true;
                },
                (dialog, choices) => {
                    dialog.ContentTab.SelectCourses(choices.CourseIds, choices.Variations);
                    dialog.ContentTab.MapExchangesOnOneMap = true;
                    dialog.JobTab.Copies = 2;
                    dialog.JobTab.PauseAfterCourse = true;
                    dialog.PageTab.PrintAreaIndex = 1;
                    dialog.ColorTab.ColorModelIndex = 0;
                }, printUsingPdf);
        }

        private static RouteCase Descriptions(string route, PrintAndExportStart start, bool printUsingPdf, Func<MainWindowViewModel, IAsyncRelayCommand> oldCommand)
        {
            return Of<PrintDescriptionsDialogViewModel>(route, start, oldCommand, old => (old.Settings, old.PaperSizeWithMargins),
                (old, choices) => {
                    old.SelectedCourseDesignators = choices.Designators;
                    old.VariationChoicesPerCourse = choices.Variations;
                    old.CopiesIndex = 2;
                    old.DescriptionCount = 4;
                    old.DescriptionKindIndex = 3;
                    old.BoxSize = 5.5m;
                    old.PaperSizeWithMargins = DialogChoices.Paper;
                },
                (dialog, choices) => {
                    dialog.ContentTab.SelectCourses(choices.CourseIds, choices.Variations);
                    dialog.ContentTab.DescriptionLayoutIndex = 2;
                    dialog.ContentTab.DescriptionCount = 4;
                    dialog.ContentTab.DescriptionKindIndex = 3;
                    dialog.ContentTab.DescriptionLineSize = 5.5m;
                    dialog.PageTab.Paper.PaperSizeWithMargins = DialogChoices.Paper;
                    if (dialog.FilesTab.HasChoices)
                        ChooseFileAndFolder(dialog, choices);
                }, printUsingPdf);
        }

        private static RouteCase PunchCards(string route, PrintAndExportStart start, bool printUsingPdf, Func<MainWindowViewModel, IAsyncRelayCommand> oldCommand)
        {
            return Of<PrintPunchesDialogViewModel>(route, start, oldCommand, old => (old.Settings, old.PaperSizeWithMargins),
                (old, choices) => {
                    old.SelectedCourseDesignators = choices.Designators;
                    old.VariationChoicesPerCourse = choices.Variations;
                    old.Count = 2;
                    old.BoxSize = 15.5m;
                    old.PaperSizeWithMargins = DialogChoices.Paper;
                },
                (dialog, choices) => {
                    dialog.ContentTab.SelectCourses(choices.CourseIds, choices.Variations);
                    dialog.ContentTab.PunchCardCopies = 2;
                    dialog.ContentTab.PunchBoxSize = 15.5m;
                    dialog.PageTab.Paper.PaperSizeWithMargins = DialogChoices.Paper;
                    if (dialog.FilesTab.HasChoices)
                        ChooseFileAndFolder(dialog, choices);
                }, printUsingPdf);
        }

        private static RouteCase Images(string route, PrintFormat format, Action<CreateImageFilesDialogViewModel> chooseFormatInOldDialog, Action<PrintAndExportDialogViewModel> chooseFormatInNewDialog)
        {
            return Of<CreateImageFilesDialogViewModel>(route, PrintAndExportStart.CourseImages, viewModel => viewModel.CreateImageFilesCommand, ReadImageSettings,
                (old, choices) => {
                    old.SelectedCourseDesignators = choices.Designators;
                    old.VariationChoicesPerCourse = choices.Variations;
                    old.AutoRotate = true;
                    old.WorldFileIndex = 1;
                    old.PrintBaseMapIndex = 1;
                    old.FilePrefix = "p-";
                    old.PrefixIsEventFileName = true;
                    (old.UseFileDirectory, old.UseOtherDirectory, old.OutputDirectory) = (false, true, choices.Folder);
                },
                (dialog, choices) => {
                    dialog.ContentTab.SelectCourses(choices.CourseIds, choices.Variations);
                    dialog.ContentTab.BaseMapIndex = 1;
                    dialog.ContentTab.MapExchangesOnOneMap = false;     // The old dialog has no such choice, and its images have a part each.
                    dialog.PageTab.AutoRotate = true;
                    dialog.FormatTab.WorldFile = true;
                    ChoosePrefixAndFolder(dialog, choices);
                    dialog.FilesTab.PrefixIsEventFileName = true;
                })
                .WithFormat(format, chooseFormatInOldDialog, chooseFormatInNewDialog);
        }

        private static void ChooseDrawing(PrintAndExportDialogViewModel dialog, DialogChoices choices)
        {
            dialog.ContentTab.SelectCourses(choices.CourseIds, choices.Variations);
            dialog.ContentTab.BaseMapIndex = 1;
            dialog.ContentTab.MapExchangesOnOneMap = true;
        }

        private static void ChoosePrefixAndFolder(PrintAndExportDialogViewModel dialog, DialogChoices choices)
        {
            dialog.FilesTab.FileNamePrefix = "p-";
            dialog.FilesTab.IsOtherFolder = true;
            dialog.FilesTab.OtherFolder = choices.Folder;
        }

        private static void ChooseFileAndFolder(PrintAndExportDialogViewModel dialog, DialogChoices choices)
        {
            dialog.FilesTab.FileName = DialogChoices.FileName;
            dialog.FilesTab.IsOtherFolder = true;
            dialog.FilesTab.OtherFolder = choices.Folder;
        }

        // The settings of the old dialog of the images, without the ones that its class does not use for a TIFF.
        // old: the old dialog.
        private static BitmapCreationSettings ReadImageSettings(CreateImageFilesDialogViewModel old)
        {
            BitmapCreationSettings settings = old.Settings;
            if (settings.ExportedBitmapKind == BitmapCreationSettings.BitmapKind.Tiff) {
                BitmapCreationSettings unusedSettings = new BitmapCreationSettings();
                (settings.Dpi, settings.Quality, settings.ColorModel) = (unusedSettings.Dpi, unusedSettings.Quality, unusedSettings.ColorModel);
            }
            return settings;
        }

        // The settings of the old GPX dialog, with the identifiers of all the courses, which its view gives when the user changes nothing.
        // old: the old dialog.
        private static GpxCreationSettings ReadGpxSettings(CreateGpxDialogViewModel old)
        {
            GpxCreationSettings settings = old.Settings;
            if (settings.AllCourses)
                settings.CourseIds = CourseSelection.AllOf(old.EventDB, settings.CourseIds.Contains(Id<Course>.None)).CourseIds;
            return settings;
        }
    }

    /// <summary>
    /// The choices that a test makes in the old dialog and in the new one.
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

        /// <summary>The courses as the old dialogs keep them.</summary>
        public CourseDesignator[] Designators => CourseIds.Select(id => new CourseDesignator(id)).ToArray();

        /// <summary>The variations of the courses.</summary>
        public Dictionary<Id<Course>, VariationChoices> Variations { get; }
    }
}
