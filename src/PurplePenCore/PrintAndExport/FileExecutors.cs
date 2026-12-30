using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;

namespace PurplePen
{
    using PurplePen.MapModel;

    // Writes the courses into PDF files.
    internal sealed class CoursePdfExecutor : RequestExecutor<CoursePdfSettings>
    {
        public CoursePdfExecutor(RequestContext context) : base(context)
        {
        }

        protected override CoursePdfSettings CreateClassSettings()
        {
            return new CoursePdfSettings {
                CourseIds = Courses.CourseIds,
                AllCourses = Courses.IsAllCourses,
                VariationChoicesPerCourse = Courses.VariationChoicesPerCourse,
                Presentation = Presentation,
                PageChoices = PageChoices,
                FileCreation = Settings.FileDivision.Value,
                ShowProgressDialog = Request.ShowsProgress,
                outputDirectory = OutputDirectory,
                WriteMapContent = Settings.MapContent.Value,
                filePrefix = Settings.FileNamePrefix,
            };
        }

        private CoursePdf CreateExport()
        {
            return new CoursePdf(EventDB, SymbolDB, Controller, Controller.MapDisplay, CreateClassSettings(), CourseAppearance);
        }

        public override List<string> FindExistingFiles()
        {
            return CreateExport().OverwrittenFiles();
        }

        public override IEnumerable<PrintAndExportFinding> Check()
        {
            return CheckCroppedPrintAreas();
        }

        // The base map of a PDF map is drawn as the map view draws it, and not copied from its file.
        public override RequestPreview CreatePreview()
        {
            return CreatePreviewOfPaper(DrawingTarget.Raster);
        }

        protected override void WriteFiles()
        {
            CreateExport().CreatePdfs();
        }
    }

    // Writes the courses into SVG files.
    internal sealed class CourseSvgExecutor : RequestExecutor<CourseSvgSettings>
    {
        public CourseSvgExecutor(RequestContext context) : base(context)
        {
        }

        protected override CourseSvgSettings CreateClassSettings()
        {
            return new CourseSvgSettings {
                CourseIds = Courses.CourseIds,
                AllCourses = Courses.IsAllCourses,
                VariationChoicesPerCourse = Courses.VariationChoicesPerCourse,
                Presentation = Presentation,
                PageChoices = PageChoices,
                FileCreation = Settings.FileDivision.Value,
                ShowProgressDialog = Request.ShowsProgress,
                outputDirectory = OutputDirectory,
                filePrefix = Settings.FileNamePrefix,
                BitmapHandling = Settings.SvgBitmaps.Value,
                JpegQuality = Settings.SvgJpegQuality.Value,
                Compress = Settings.SvgIsCompressed.Value,
                DrawAreaPatternsAndDashesAsSeparateShapes = Settings.SvgPatternsAsShapes.Value,
                UseUnionForm = Settings.SvgUnionForm.Value,
                WriteMapContent = Settings.MapContent.Value,
            };
        }

        private CourseSvg CreateExport()
        {
            return new CourseSvg(EventDB, SymbolDB, Controller, Controller.MapDisplay, CreateClassSettings(), CourseAppearance);
        }

        public override List<string> FindExistingFiles()
        {
            return CreateExport().OverwrittenFiles();
        }

        public override IEnumerable<PrintAndExportFinding> Check()
        {
            return CheckCroppedPrintAreas();
        }

        // The pages of the SVG files are laid out as those of the PDF files.
        public override RequestPreview CreatePreview()
        {
            return CreatePreviewOfPaper(DrawingTarget.Raster);
        }

        protected override void WriteFiles()
        {
            CreateExport().CreateSvgs();
        }
    }

    // Writes the courses into image files, of which a TIFF has the colorant separations.
    internal sealed class CourseImageExecutor : RequestExecutor<BitmapCreationSettings>
    {
        public CourseImageExecutor(RequestContext context) : base(context)
        {
        }

        private BitmapCreationSettings.BitmapKind BitmapKind {
            get {
                return Route.Format switch {
                    PrintFormat.Png => BitmapCreationSettings.BitmapKind.Png,
                    PrintFormat.Jpeg => BitmapCreationSettings.BitmapKind.Jpeg,
                    PrintFormat.Gif => BitmapCreationSettings.BitmapKind.Gif,
                    _ => BitmapCreationSettings.BitmapKind.Tiff,
                };
            }
        }

        // The target device of the settings, for which the map view shows the presentation too, or null when its device profile is missing.
        private DeviceProfile TargetDevice {
            get { return DeviceProfiles.Find(Settings.TargetDevice); }
        }

        private string MissingTargetDevice {
            get { return string.Format(MiscText.TargetDeviceIsMissing, Path.GetFileNameWithoutExtension(Settings.TargetDevice)); }
        }

        protected override BitmapCreationSettings CreateClassSettings()
        {
            BitmapCreationSettings settings = new BitmapCreationSettings {
                CourseIds = Courses.CourseIds,
                AllCourses = Courses.IsAllCourses,
                VariationChoicesPerCourse = Courses.VariationChoicesPerCourse,
                Presentation = Presentation,
                PageChoices = PageChoices,
                ExportedBitmapKind = BitmapKind,
                TargetDevice = TargetDevice ?? throw new InvalidOperationException(MissingTargetDevice),
                WorldFile = Settings.WorldFile == true,
                outputDirectory = OutputDirectory,
                filePrefix = Settings.FileNamePrefix,
                PrefixIsEventFileName = Settings.PrefixIsEventFileName.Value,
            };
            settings.Dpi = Settings.ImageResolution ?? settings.Dpi;
            settings.Quality = Settings.ImageQuality ?? settings.Quality;
            return settings;
        }

        private BitmapCreation CreateExport()
        {
            return new BitmapCreation(EventDB, SymbolDB, Controller, Controller.MapDisplay, CreateClassSettings(), CourseAppearance);
        }

        public override List<string> FindExistingFiles()
        {
            return CreateExport().OverwrittenFiles();
        }

        // The note that the reader of the print queue does not take the TIFFs of the target device, or the one of the first course whose TIFF
        // is larger than it takes.
        public override IEnumerable<PrintAndExportFinding> Check()
        {
            if (BitmapKind != BitmapCreationSettings.BitmapKind.Tiff)
                return base.Check();

            DeviceProfile targetDevice = TargetDevice;
            if (targetDevice == null)
                return new[] { new PrintAndExportFinding(MissingTargetDevice, isObstacle: true) { Question = RecipeQuestion.TargetDevice } };

            CoursePageChoices pageChoices = PageChoices;
            IEnumerable<string> tooLarge = from designator in EnumeratePrintAreas()
                                           let courseView = CourseView.CreatePrintingCourseView(EventDB, designator)
                                           let page = Controller.GetCurrentPrintAreaRectangle(designator)
                                           let ofCourse = ExportBitmap.DescribeTooLargeTiff(page, targetDevice, courseView.ScaleRatio, pageChoices.IsTurned(page))
                                           where ofCourse != null
                                           select courseView.CourseNameAndPart + ": " + ofCourse;
            string note = ExportBitmap.DescribeOtherResolution(targetDevice) ?? tooLarge.FirstOrDefault();
            return (note != null) ? new[] { new PrintAndExportFinding(note, isObstacle: false) } : Array.Empty<PrintAndExportFinding>();
        }

        public override RequestPreview CreatePreview()
        {
            return new RequestPreview(CreateExport().CreatePreviewPages(), ColorConverter);
        }

        protected override void WriteFiles()
        {
            CreateExport().CreateBitmaps();
        }
    }

    // Writes the courses into OCAD files or OpenOrienteering Mapper files, as objects of a map.
    internal sealed class CourseMapFileExecutor : RequestExecutor<OcadCreationSettings>
    {
        public CourseMapFileExecutor(RequestContext context) : base(context)
        {
        }

        protected override OcadCreationSettings CreateClassSettings()
        {
            OcadCreationSettings settings = new OcadCreationSettings {
                CourseIds = Courses.CourseIds,
                AllCourses = Courses.IsAllCourses,
                VariationChoicesPerCourse = Courses.VariationChoicesPerCourse,
                fileFormat = Settings.MapFileFormat.Value,
                outputDirectory = OutputDirectory,
                filePrefix = Settings.FileNamePrefix,
            };
            FindPurple.GetPurpleColor(Controller.MapDisplay, CourseAppearance, out settings.colorOcadId,
                                      out settings.cyan, out settings.magenta, out settings.yellow, out settings.black, out settings.purpleOverprint);
            return settings;
        }

        private OcadCreation CreateExport()
        {
            return new OcadCreation(SymbolDB, EventDB, Controller, CourseAppearance, CreateClassSettings());
        }

        public override List<string> FindExistingFiles()
        {
            return CreateExport().OverwrittenFiles();
        }

        public override IEnumerable<PrintAndExportFinding> Check()
        {
            return CreateExport().WarningMessages().Select(warning => new PrintAndExportFinding(warning, isObstacle: false));
        }

        protected override void WriteFiles()
        {
            CreateExport().CreateOcadFiles();
        }
    }

    // Writes the event into an IOF XML file.
    internal sealed class IofXmlExecutor : RequestExecutor<int>
    {
        public IofXmlExecutor(RequestContext context) : base(context)
        {
        }

        protected override int CreateClassSettings()
        {
            return Settings.XmlVersion.Value;
        }

        public override List<string> FindExistingFiles()
        {
            return SelectExisting(FilePath(".xml"));
        }

        protected override void WriteFiles()
        {
            ExportXmlBase export = (CreateClassSettings() == 2) ? new ExportXmlVersion2() : new ExportXmlVersion3();
            export.WriteXml(FilePath(".xml"), EventDB, Controller.MapDisplay.MapBounds, Controller.MapDisplay.CoordinateMapper);
        }
    }

    // Writes the controls and the courses into a GPX file.
    internal sealed class GpxExecutor : RequestExecutor<GpxCreationSettings>
    {
        public GpxExecutor(RequestContext context) : base(context)
        {
        }

        protected override GpxCreationSettings CreateClassSettings()
        {
            return new GpxCreationSettings {
                CourseIds = Courses.CourseIds,
                AllCourses = Courses.IsAllCourses,
                CodePrefix = Settings.WaypointPrefix,
            };
        }

        public override List<string> FindExistingFiles()
        {
            return SelectExisting(FilePath(".gpx"));
        }

        public override IEnumerable<PrintAndExportFinding> Check()
        {
            return CheckGeoreference();
        }

        protected override void WriteFiles()
        {
            new GpxFile(EventDB, Controller.MapDisplay.CoordinateMapper, CreateClassSettings()).WriteGpx(FilePath(".gpx"));
        }
    }

    // Writes the courses into KML files.
    internal sealed class KmlExecutor : RequestExecutor<ExportKmlSettings>
    {
        public KmlExecutor(RequestContext context) : base(context)
        {
        }

        protected override ExportKmlSettings CreateClassSettings()
        {
            return new ExportKmlSettings {
                CourseIds = Courses.CourseIds,
                AllCourses = Courses.IsAllCourses,
                VariationChoicesPerCourse = Courses.VariationChoicesPerCourse,
                FileCreation = (Settings.FileDivision == CoursePdfSettings.PdfFileCreation.SingleFile) ? ExportKmlSettings.KmlFileCreation.SingleFile
                                                                                                       : ExportKmlSettings.KmlFileCreation.FilePerCourse,
                outputDirectory = OutputDirectory,
                filePrefix = Settings.FileNamePrefix,
            };
        }

        private ExportKml CreateExport()
        {
            return new ExportKml(EventDB, CreateClassSettings(), Controller.MapDisplay.CoordinateMapper);
        }

        public override List<string> FindExistingFiles()
        {
            return Check().Any() ? base.FindExistingFiles() : CreateExport().OverwrittenFiles();
        }

        public override IEnumerable<PrintAndExportFinding> Check()
        {
            return CheckGeoreference();
        }

        protected override void WriteFiles()
        {
            CreateExport().CreateKmlFiles();
        }
    }

    // Writes the IOF XML file and the image of the map for RouteGadget.
    internal sealed class RouteGadgetExecutor : RequestExecutor<int>
    {
        public RouteGadgetExecutor(RequestContext context) : base(context)
        {
        }

        protected override int CreateClassSettings()
        {
            return Settings.XmlVersion.Value;
        }

        public override List<string> FindExistingFiles()
        {
            return SelectExisting(FilePath(".xml"), FilePath(".gif"));
        }

        protected override void WriteFiles()
        {
            ExportRouteGadget export = new ExportRouteGadget(SymbolDB, EventDB, Controller, Controller.MapDisplay);
            export.ExportXml(FilePath(".xml"), CreateClassSettings());
            export.ExportGif(FilePath(".gif"));
        }
    }
}
