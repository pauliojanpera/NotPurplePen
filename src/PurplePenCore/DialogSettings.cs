using PurplePen.MapModel;
using System;
using System.Collections.Generic;
using System.Drawing.Printing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PurplePen
{
    // Has all the settings for creating OCAD files.
    public class RouteGadgetCreationSettings
    {
        public bool mapDirectory, fileDirectory;   // directory to place output files in
        public string outputDirectory;              // the output directory if mapDirectory and fileDirectoy are false.
        public string fileBaseName;                      // base name for file names which are .xml,.gif
        public int xmlVersion = 3;                      // version of IOF XML to use (2 or 3).

        public RouteGadgetCreationSettings Clone()
        {
            return (RouteGadgetCreationSettings)base.MemberwiseClone();
        }
    }

    // All the information needed to print courses.
    public class CoursePrintSettings
    {
        public Id<Course>[] CourseIds;          // Courses to print, None is all controls.
        public bool AllCourses = true;          // If true, overrides the course ids in CourseIds except for "all controls".

        // variation choices for courses with variations.
        public Dictionary<Id<Course>, VariationChoices> VariationChoicesPerCourse = new Dictionary<Id<Course>, VariationChoices>();

        public int Count = 1;                         // count of copies to print
        public bool CropLargePrintArea = true;       // If true, crop a large print area instead of printing multiple pages 
        public bool PrintMapExchangesOnOneMap = false;
        public bool PauseAfterCourseOrPart = false;  // If true, printing pauses after each course or part of course printed.
        public ColorModel PrintingColorModel = ColorModel.CMYK;
    }

    // All the information needed to print courses.
    public class CoursePdfSettings
    {
        public Id<Course>[] CourseIds;          // Courses to print, None is all controls.
        public bool AllCourses = true;          // If true, overrides CourseIds except for all controls.

        public bool DontPrintBaseMap = false;    // If true, the base map is not rendered, just the course.
        public bool CropLargePrintArea = true;       // If true, crop a large print area instead of printing multiple pages 
        public bool PrintMapExchangesOnOneMap = false;
        public PdfFileCreation FileCreation = PdfFileCreation.FilePerCourse;
        public ColorModel ColorModel = ColorModel.CMYK;
        public bool RenderControlDescriptions = true;
        public bool ShowProgressDialog = true;
        public bool WriteMapContent = true;          // Whether the files carry the content of each map that they draw, so that they are self-supporting vector files (MapContentWriter).
        public RenderingMode RenderingMode = RenderingMode.PaletteColorOrder;        // The rendering mode of the pages. The colorants are composited in CMYK, whatever the color model.
        public ColoringTechnique ColoringTechnique = ColoringTechnique.PlatePrinting;    // The coloring technique whose colorants the rendering mode Colorants draws.

        public bool mapDirectory, fileDirectory;     // directory to place output files in
        public string outputDirectory;               // the output directory if mapDirectory and fileDirectoy are false.
        public string filePrefix;                    // if non-null, non-empty, prefix this an "-" onto the front of files.

        // variation choices for courses with variations.
        public Dictionary<Id<Course>, VariationChoices> VariationChoicesPerCourse = new Dictionary<Id<Course>, VariationChoices>();

        public enum PdfFileCreation { SingleFile, FilePerCourse, FilePerCoursePart };

        public CoursePdfSettings Clone()
        {
            CoursePdfSettings n = (CoursePdfSettings)base.MemberwiseClone();
            return n;
        }
    }

    // Has all the settings for creating SVG files of courses (A-2): PDF export's settings, with its choice of which pages
    // go in each file (L-7), and how the bitmaps the map draws reach the files.
    public class CourseSvgSettings
    {
        public Id<Course>[] CourseIds;          // Courses to write, None is all controls.
        public bool AllCourses = true;          // If true, overrides CourseIds except for all controls.

        public bool DontPrintBaseMap = false;    // If true, the base map is not drawn, just the course.
        public bool CropLargePrintArea = true;       // If true, crop a large print area instead of writing multiple pages
        public bool PrintMapExchangesOnOneMap = false;
        public CoursePdfSettings.PdfFileCreation FileCreation = CoursePdfSettings.PdfFileCreation.FilePerCourse;  // which pages go in each file, as for PDF export
        public ColorModel ColorModel = ColorModel.CMYK;
        public bool RenderControlDescriptions = true;
        public bool ShowProgressDialog = true;

        public bool mapDirectory, fileDirectory;     // directory to place output files in
        public string outputDirectory;               // the output directory if mapDirectory and fileDirectoy are false.
        public string filePrefix;                    // if non-null, non-empty, prefix this an "-" onto the front of files.

        // variation choices for courses with variations.
        public Dictionary<Id<Course>, VariationChoices> VariationChoicesPerCourse = new Dictionary<Id<Course>, VariationChoices>();

        public SvgBitmapHandling BitmapHandling = SvgBitmapHandling.Embedded;   // how the map's bitmaps reach the files (B-4)
        public int JpegQuality = 90;                 // the quality a bitmap whose own format is JPEG is written at (B-3)
        public bool Compress = false;                // whether the files are written gzip-compressed, as .svgz (S-10)
        public bool DrawAreaPatternsAndDashesAsSeparateShapes = false;   // whether area patterns are drawn element by element, hatchings line by line and dashed lines dash by dash, for a reader that cannot fill an area with a pattern or draw a dash pattern (S-7)
        public bool UseUnionForm = false;            // whether each palette cutter is written as one fill under its union, for the transparency flattening (the union form)
        public bool WriteMapContent = true;          // whether the files carry the content of each map that they draw, so that they are self-supporting vector files (MapContentWriter)

        public CourseSvgSettings Clone()
        {
            CourseSvgSettings n = (CourseSvgSettings)base.MemberwiseClone();
            return n;
        }
    }

    // Has all the settings for creating OCAD files.
    public class OcadCreationSettings
    {
        public Id<Course>[] CourseIds;          // Courses to print. Course.None means all controls.
        public bool AllCourses = true;          // If true, overrides CourseIds except for all controls.
        public MapFileFormat fileFormat;         // OCAD version to use/OpenMapper format
        public bool mapDirectory, fileDirectory;   // directory to place output files in
        public string outputDirectory;              // the output directory if mapDirectory and fileDirectoy are false.
        public string filePrefix;                      // if non-null, non-empty, prefix this an "-" onto the front of files.
        public short colorOcadId;                         // ocadID for the purple stuff.
        public float cyan, magenta, yellow, black;   // color to use for the "Purple" stuff.
        public bool purpleOverprint;

        // variation choices for courses with variations.
        public Dictionary<Id<Course>, VariationChoices> VariationChoicesPerCourse = new Dictionary<Id<Course>, VariationChoices>();

        public OcadCreationSettings Clone()
        {
            return (OcadCreationSettings)base.MemberwiseClone();
        }
    }

    // All the information needed to create bitmaps.
    public class BitmapCreationSettings
    {
        public Id<Course>[] CourseIds;          // Courses to print, None is all controls.
        public bool AllCourses = true;          // If true, overrides CourseIds except for all controls.

        public bool DontPrintBaseMap = false;    // If true, the base map is not rendered, just the course.
        public bool PrintMapExchangesOnOneMap = false;
        public BitmapKind ExportedBitmapKind = BitmapCreationSettings.BitmapKind.Png;
        public float Dpi;
        public bool AutoRotate = false;             // Turn a landscape image to portrait?
        public int Quality = 80;                    // Compression quality, for the formats that have one.
        public bool WorldFile;                      // Create a world file?
        public ColorModel ColorModel = ColorModel.CMYK;
        public DepthReductionMethods DepthReductionMethods = DepthReductionMethods.None;    // The depth reduction methods of a TIFF.

        public bool mapDirectory, fileDirectory;     // directory to place output files in
        public string outputDirectory;               // the output directory if mapDirectory and fileDirectoy are false.
        public string filePrefix;                    // if non-null, non-empty, prefix this an "-" onto the front of files.
        public bool PrefixIsEventFileName = false;   // Is the prefix the name of the event file, without its extension, and " - " in place of "-"?

        // variation choices for courses with variations.
        public Dictionary<Id<Course>, VariationChoices> VariationChoicesPerCourse = new Dictionary<Id<Course>, VariationChoices>();

        // Tiff is a TIFF of the colorant separations of the process colorants, 1 bit to a sample at 1200 × 600 samples
        // to an inch (ExportBitmap.CreateSeparatedTiff), which the print queue of orienteering-tools takes.
        public enum BitmapKind { Gif, Png, Jpeg, Tiff };

        public BitmapCreationSettings Clone()
        {
            BitmapCreationSettings n = (BitmapCreationSettings)base.MemberwiseClone();
            return n;
        }
    }
}
