// CreateSvgCoursesDialogViewModel.cs
//
// ViewModel for the Create SVG Files dialog (A-1, A-2). Follows the Settings-class
// ViewModel pattern of CreatePdfCoursesDialogViewModel (see AGENTS.md): each dialog
// field is an individual ObservableProperty, and CourseSvgSettings is a computed
// property whose getter assembles a fresh settings object and whose setter
// decomposes an incoming one.

using CommunityToolkit.Mvvm.ComponentModel;
using PurplePen.MapModel;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// ViewModel for the Create SVG Files dialog.
    /// Usage: the caller sets <see cref="EventDB"/>, <see cref="ShowMergeParts"/>
    /// and <see cref="EnableChangeCropping"/>, then assigns <see cref="Settings"/>
    /// to seed the dialog. After OK, read <see cref="Settings"/> for the user's
    /// choices, among them which pages go in each file, as for PDF export.
    /// </summary>
    public partial class CreateSvgCoursesDialogViewModel : ViewModelBase
    {
        // ===== Inputs (set by caller before showing) =====

        /// <summary>The event database used to populate the course list.</summary>
        [ObservableProperty]
        private EventDB? eventDB;

        /// <summary>
        /// Whether the "Print Map Exchanges on Same Map" checkbox is visible.
        /// Only meaningful when at least one course has multiple parts.
        /// </summary>
        [ObservableProperty]
        private bool showMergeParts;

        /// <summary>
        /// Whether the user can change the "Crop / Print on multiple pages" combo.
        /// Disabled when the underlying map is a PDF (forced to crop).
        /// </summary>
        [ObservableProperty]
        private bool enableChangeCropping = true;

        // ===== UI state — bound directly to dialog controls =====

        /// <summary>Course designators selected by the user (set by code-behind on Open/OK).</summary>
        [ObservableProperty]
        private CourseDesignator[] selectedCourseDesignators = Array.Empty<CourseDesignator>();

        /// <summary>Per-course variation choices (set by code-behind on Open/OK).</summary>
        [ObservableProperty]
        private Dictionary<Id<Course>, VariationChoices> variationChoicesPerCourse =
            new Dictionary<Id<Course>, VariationChoices>();

        /// <summary>0 = Crop to a single page, 1 = Print on multiple pages.</summary>
        [ObservableProperty]
        private int multiPageIndex;

        /// <summary>0 = Course and map, 1 = Course only.</summary>
        [ObservableProperty]
        private int printBaseMapIndex;

        /// <summary>
        /// 0 = RGB, 1 = CMYK, as <see cref="PurplePen.ColorModel"/> numbers them.
        /// </summary>
        [ObservableProperty]
        private int colorModelIndex = 1;

        /// <summary>"Print Map Exchanges on Same Map" checkbox.</summary>
        [ObservableProperty]
        private bool mergeParts;

        /// <summary>
        /// Whether every area pattern is written element by element, every hatching line by line
        /// and every dashed line dash by dash, rather than as pattern fills and dash patterns (S-7).
        /// </summary>
        [ObservableProperty]
        private bool drawAreaPatternsAndDashesAsSeparateShapes;

        /// <summary>
        /// Whether each palette cutter is written as one fill under its union, for the transparency flattening, with a
        /// hidden hit layer that keeps the references of the symbols: the union form of the export.
        /// </summary>
        [ObservableProperty]
        private bool useUnionForm;

        /// <summary>
        /// Whether the files carry the content of each map that they draw, so that they are self-supporting vector
        /// files: the colorants, the palette colors, the symbol definitions, the symbols with their keys and the templates.
        /// </summary>
        [ObservableProperty]
        private bool writeMapContent = true;

        /// <summary>
        /// How the map's bitmaps reach the files: 0 = embedded in each file,
        /// 1 = saved beside each file and linked, 2 = left out (B-4).
        /// </summary>
        [ObservableProperty]
        private int bitmapHandlingIndex;

        /// <summary>The quality, from 1 to 100, a bitmap whose own format is JPEG is written at (B-3).</summary>
        [ObservableProperty]
        private int jpegQuality = 90;

        /// <summary>Whether the files are written gzip-compressed, as .svgz.</summary>
        [ObservableProperty]
        private bool compress;

        /// <summary>
        /// 0 = One for all courses, 1 = One per course, 2 = One per course part/variation.
        /// Bound to the file-format combo's SelectedIndex.
        /// </summary>
        [ObservableProperty]
        private int fileFormatIndex = 1; // matches CoursePdfSettings.PdfFileCreation

        /// <summary>File name prefix.</summary>
        [ObservableProperty]
        private string filePrefix = "";

        /// <summary>Output folder (only meaningful when <see cref="UseOtherDirectory"/> is true).</summary>
        [ObservableProperty]
        private string outputDirectory = "";

        /// <summary>True when the "Same folder as Purple Pen file" radio is selected.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsOtherDirectoryVisible))]
        private bool useFileDirectory;

        /// <summary>True when the "Same folder as map file" radio is selected.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsOtherDirectoryVisible))]
        private bool useMapDirectory;

        /// <summary>True when the "Other folder" radio is selected.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsOtherDirectoryVisible))]
        private bool useOtherDirectory;

        // ===== Pass-through (set by caller, not UI-bound, preserved through dialog) =====

        /// <summary>Whether to render control descriptions on the page (not exposed in the UI).</summary>
        public bool RenderControlDescriptions { get; set; } = true;

        /// <summary>Whether to show a progress dialog while creating the files (not exposed in the UI).</summary>
        public bool ShowProgressDialog { get; set; } = true;

        // ===== Computed properties =====

        /// <summary>True when the "Other folder" textbox + button should be visible.</summary>
        public bool IsOtherDirectoryVisible => UseOtherDirectory;

        // ===== Settings: assembles / decomposes a CourseSvgSettings =====

        /// <summary>
        /// Bridge between the dialog's individual ViewModel properties and the
        /// <see cref="CourseSvgSettings"/> type the Controller expects.
        /// </summary>
        public CourseSvgSettings Settings
        {
            get
            {
                Id<Course>[] courseIds = SelectedCourseDesignators
                    .Select(d => d.CourseId).ToArray();
                bool allCourses = EventDB != null
                                  && courseIds.Count(c => c != Id<Course>.None) == EventDB.AllCourseIds.Count;

                return new CourseSvgSettings {
                    CourseIds = courseIds,
                    AllCourses = allCourses,
                    DontPrintBaseMap = PrintBaseMapIndex == 1,
                    CropLargePrintArea = MultiPageIndex == 0,
                    PrintMapExchangesOnOneMap = MergeParts,
                    DrawAreaPatternsAndDashesAsSeparateShapes = DrawAreaPatternsAndDashesAsSeparateShapes,
                    UseUnionForm = UseUnionForm,
                    WriteMapContent = WriteMapContent,
                    FileCreation = (CoursePdfSettings.PdfFileCreation)FileFormatIndex,
                    ColorModel = (ColorModel)ColorModelIndex,
                    RenderControlDescriptions = RenderControlDescriptions,
                    ShowProgressDialog = ShowProgressDialog,
                    BitmapHandling = BitmapHandlingIndex == 1 ? SvgBitmapHandling.Linked
                                     : BitmapHandlingIndex == 2 ? SvgBitmapHandling.LeftOut
                                     : SvgBitmapHandling.Embedded,
                    JpegQuality = Math.Clamp(JpegQuality, 1, 100),
                    Compress = Compress,
                    mapDirectory = UseMapDirectory,
                    fileDirectory = UseFileDirectory,
                    outputDirectory = OutputDirectory,
                    filePrefix = FilePrefix,
                    VariationChoicesPerCourse = VariationChoicesPerCourse,
                };
            }
            set
            {
                List<CourseDesignator> designators = new List<CourseDesignator>();
                if (value.AllCourses && EventDB != null) {
                    designators.AddRange(EventDB.AllCourseIds.Select(id => new CourseDesignator(id)));
                    if (value.CourseIds != null && Array.IndexOf(value.CourseIds, Id<Course>.None) >= 0)
                        designators.Add(new CourseDesignator(Id<Course>.None));
                }
                else if (value.CourseIds != null) {
                    designators.AddRange(value.CourseIds.Select(id => new CourseDesignator(id)));
                }
                SelectedCourseDesignators = designators.ToArray();

                VariationChoicesPerCourse = value.VariationChoicesPerCourse
                                            ?? new Dictionary<Id<Course>, VariationChoices>();

                PrintBaseMapIndex = value.DontPrintBaseMap ? 1 : 0;
                MultiPageIndex = value.CropLargePrintArea ? 0 : 1;
                MergeParts = value.PrintMapExchangesOnOneMap;
                DrawAreaPatternsAndDashesAsSeparateShapes = value.DrawAreaPatternsAndDashesAsSeparateShapes;
                UseUnionForm = value.UseUnionForm;
                WriteMapContent = value.WriteMapContent;
                FileFormatIndex = (int)value.FileCreation;
                int colorIndex = (int)value.ColorModel;
                if (colorIndex < 0) colorIndex = 0;
                if (colorIndex > 1) colorIndex = 1;
                ColorModelIndex = colorIndex;

                BitmapHandlingIndex = value.BitmapHandling == SvgBitmapHandling.Linked ? 1
                                      : value.BitmapHandling == SvgBitmapHandling.LeftOut ? 2 : 0;
                JpegQuality = value.JpegQuality;
                Compress = value.Compress;

                RenderControlDescriptions = value.RenderControlDescriptions;
                ShowProgressDialog = value.ShowProgressDialog;

                OutputDirectory = value.outputDirectory ?? "";
                FilePrefix = value.filePrefix ?? "";

                UseMapDirectory = value.mapDirectory;
                UseFileDirectory = value.fileDirectory;
                UseOtherDirectory = !value.mapDirectory && !value.fileDirectory;
            }
        }
    }
}
