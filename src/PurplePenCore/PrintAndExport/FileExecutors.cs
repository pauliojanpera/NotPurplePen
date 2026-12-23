using System;
using System.Collections.Generic;
using System.Drawing;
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
                Presentation = CreatePresentation(MapPresentation.OfColorModel(Settings.ColorModel.Value)),
                PrintMapExchangesOnOneMap = ContentSettings.MapExchangesOnOneMap,
                FileCreation = Settings.FileDivision.Value,
                ShowProgressDialog = Request.ShowsProgress,
                fileDirectory = Settings.Folder == OutputFolder.EventFile,
                mapDirectory = Settings.Folder == OutputFolder.MapFile,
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

        public override void DrawPreview(IPrintingTarget printingTarget)
        {
            CreateExport().DrawPreview(printingTarget);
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
                Presentation = CreatePresentation(MapPresentation.OfColorModel(Settings.ColorModel.Value)),
                PrintMapExchangesOnOneMap = ContentSettings.MapExchangesOnOneMap,
                FileCreation = Settings.FileDivision.Value,
                ShowProgressDialog = Request.ShowsProgress,
                fileDirectory = Settings.Folder == OutputFolder.EventFile,
                mapDirectory = Settings.Folder == OutputFolder.MapFile,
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

        protected override void WriteFiles()
        {
            CreateExport().CreateSvgs();
        }
    }

    // Writes the courses into image files, or into TIFF files of the colorant separations.
    internal sealed class CourseImageExecutor : RequestExecutor<BitmapCreationSettings>
    {
        public CourseImageExecutor(RequestContext context) : base(context)
        {
        }

        private bool IsSeparatedTiff {
            get { return Route.Template.Format == PrintFormat.SeparatedTiff; }
        }

        // The end product of the files. For a TIFF, NotPurplePen makes the dots: as the map view shows them, or without such a view, as
        // the first such end product of the user settings has them.
        private MapPresentation Presentation {
            get {
                return CreatePresentation(!IsSeparatedTiff ? MapPresentation.PlatePrinting
                    : MapPresentations.ReadFrom(UserSettings.Current).All.Prepend(Controller.Presentation).Append(MapPresentation.ScreenedLaserPrinting)
                        .First(presentation => presentation.Rasterizer == PresentationRasterizer.NotPurplePen));
            }
        }

        protected override BitmapCreationSettings CreateClassSettings()
        {
            BitmapCreationSettings settings = new BitmapCreationSettings {
                CourseIds = Courses.CourseIds,
                AllCourses = Courses.IsAllCourses,
                VariationChoicesPerCourse = Courses.VariationChoicesPerCourse,
                Presentation = Presentation,
                PrintMapExchangesOnOneMap = ContentSettings.MapExchangesOnOneMap,
                ExportedBitmapKind = BitmapCreationSettings.BitmapKind.Tiff,
                WorldFile = Settings.WorldFile.Value,
                fileDirectory = Settings.Folder == OutputFolder.EventFile,
                mapDirectory = Settings.Folder == OutputFolder.MapFile,
                outputDirectory = OutputDirectory,
                filePrefix = Settings.FileNamePrefix,
                PrefixIsEventFileName = Settings.PrefixIsEventFileName.Value,
            };
            if (!IsSeparatedTiff) {
                settings.ExportedBitmapKind = Settings.ImageFormat.Value;
                settings.Dpi = Settings.ImageResolution.Value;
                settings.Quality = Settings.ImageQuality.Value;
            }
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

        // The reader of the print queue takes a TIFF up to a size. The first course whose TIFF is larger is the obstacle.
        public override IEnumerable<PrintAndExportFinding> Check()
        {
            if (!IsSeparatedTiff)
                return base.Check();

            MapPresentation presentation = Presentation;
            return (from designator in EnumeratePrintAreas()
                    let courseView = CourseView.CreatePrintingCourseView(EventDB, designator)
                    let page = Controller.GetCurrentPrintAreaRectangle(designator)
                    let tooLarge = ExportBitmap.DescribeTooLargeTiff(page, courseView.ScaleRatio, presentation.IsTurned(page))
                    where tooLarge != null
                    select new PrintAndExportFinding(courseView.CourseNameAndPart + ": " + tooLarge, isObstacle: true)).Take(1);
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
                fileDirectory = Settings.Folder == OutputFolder.EventFile,
                mapDirectory = Settings.Folder == OutputFolder.MapFile,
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
                fileDirectory = Settings.Folder == OutputFolder.EventFile,
                mapDirectory = Settings.Folder == OutputFolder.MapFile,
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
    internal sealed class RouteGadgetExecutor : RequestExecutor<RouteGadgetCreationSettings>
    {
        public RouteGadgetExecutor(RequestContext context) : base(context)
        {
        }

        protected override RouteGadgetCreationSettings CreateClassSettings()
        {
            return new RouteGadgetCreationSettings {
                fileDirectory = Settings.Folder == OutputFolder.EventFile,
                mapDirectory = Settings.Folder == OutputFolder.MapFile,
                outputDirectory = OutputDirectory,
                fileBaseName = FileName,
                xmlVersion = Settings.XmlVersion.Value,
            };
        }

        public override List<string> FindExistingFiles()
        {
            return SelectExisting(FilePath(".xml"), FilePath(".gif"));
        }

        protected override void WriteFiles()
        {
            RouteGadgetCreationSettings settings = CreateClassSettings();
            ExportRouteGadget export = new ExportRouteGadget(SymbolDB, EventDB, Controller, Controller.MapDisplay);
            export.ExportXml(FilePath(".xml"), settings.xmlVersion);
            export.ExportGif(FilePath(".gif"));
        }
    }
}
