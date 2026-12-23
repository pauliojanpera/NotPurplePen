using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace PurplePen
{
    using PurplePen.Graphics2D;
    using PurplePen.MapModel;

    // The choices of what a request prints or exports, apart from the courses, which belong to an event (CourseSelection).
    public sealed class ContentSettings
    {
        // The courses.
        public bool MapExchangesOnOneMap { get; set; }              // Are the parts of a course with map exchanges on one map?
        public bool BaseMap { get; set; } = true;                   // Is the base map drawn below the course?
        public bool ControlDescriptions { get; set; } = true;       // Are the control descriptions of the course drawn on the map?

        // The control descriptions.
        public CorePrintingCountKind DescriptionLayout { get; set; } = CorePrintingCountKind.OneDescription;
        public int DescriptionCount { get; set; } = 1;              // The least number for each course, in the layout DescriptionCount.
        public float DescriptionLineSize { get; set; } = 6F;        // In millimeters.
        public DescriptionKind? DescriptionKind { get; set; }       // Null is the kind that each course has.

        // The punch cards.
        public int PunchCardCopies { get; set; } = 1;
        public float PunchBoxSize { get; set; } = 18F;              // In millimeters.

        public ContentSettings Clone()
        {
            return (ContentSettings)MemberwiseClone();
        }
    }

    // The folder in which a request writes its files.
    public enum OutputFolder { EventFile, MapFile, Other }

    // The settings of a route. A setting that the route does not take is null.
    public sealed class RouteSettings
    {
        private static readonly PropertyInfo[] properties = typeof(RouteSettings).GetProperties();

        // The colors.
        public ColorModel? ColorModel { get; set; }

        // The pages.
        public PrintingPaperSizeWithMargins Paper { get; set; }
        public bool? CropLargePrintArea { get; set; }               // Is a print area larger than the page cropped to it, or divided into pages?
        public bool? AutoRotate { get; set; }                       // Is a page that is wider than it is tall turned to portrait?

        // The print job.
        public int? Copies { get; set; }
        public bool? PauseAfterCourse { get; set; }

        // The files.
        public CoursePdfSettings.PdfFileCreation? FileDivision { get; set; }
        public OutputFolder? Folder { get; set; }
        public string OtherFolder { get; set; }                     // The folder of OutputFolder.Other.
        public string Subfolder { get; set; }                       // The path from that folder to the files, which may begin with "..", or empty.
        public bool? HasEventSubfolder { get; set; }                // Are the files in a folder named after the event file, at the end of that path?
        public string FileNamePrefix { get; set; }                  // Before the name of each course.
        public bool? PrefixIsEventFileName { get; set; }            // Is the prefix the name of the event file, in place of FileNamePrefix?
        public string FileName { get; set; }                        // Of one file, without its extension. Empty is the default of the route.

        // The images.
        public BitmapCreationSettings.BitmapKind? ImageFormat { get; set; }
        public float? ImageResolution { get; set; }                 // In pixels to an inch.
        public int? ImageQuality { get; set; }                      // From 1 to 100, of a JPEG file.
        public bool? WorldFile { get; set; }

        // The SVG files.
        public SvgBitmapHandling? SvgBitmaps { get; set; }
        public int? SvgJpegQuality { get; set; }                    // From 1 to 100, of the bitmaps whose own format is JPEG.
        public bool? SvgIsCompressed { get; set; }
        public bool? SvgPatternsAsShapes { get; set; }
        public bool? SvgUnionForm { get; set; }

        // The SVG and PDF files.
        public bool? MapContent { get; set; }                       // Do the files carry the content of the maps that they draw?

        // The data files.
        public MapFileFormat? MapFileFormat { get; set; }
        public int? XmlVersion { get; set; }                        // Of IOF XML: 2 or 3.
        public string WaypointPrefix { get; set; }                  // Before the codes of the controls in a GPX file.

        // The color model of the pages. A route that does not take one draws them in RGB.
        public ColorModel GetPageColorModel()
        {
            return ColorModel ?? PurplePen.ColorModel.RGB;
        }

        // The settings that a route takes, from these settings, and from its defaults where these lack one.
        // defaults: the defaults of the route, which are null for the settings that it does not take.
        public RouteSettings CompleteFrom(RouteSettings defaults)
        {
            RouteSettings completed = new RouteSettings();
            foreach (PropertyInfo property in properties) {
                object defaultValue = property.GetValue(defaults);
                if (defaultValue != null)
                    property.SetValue(completed, property.GetValue(this) ?? defaultValue);
            }
            return completed;
        }

        // These settings, with the values of others in place of those that have not changed since these were loaded. A setting that the
        // others lack stays.
        // loaded: these settings when they were loaded.
        // others: the settings that have the other values.
        public RouteSettings TakeUnchangedFrom(RouteSettings loaded, RouteSettings others)
        {
            RouteSettings settings = new RouteSettings();
            foreach (PropertyInfo property in properties) {
                object value = property.GetValue(this);
                property.SetValue(settings, Equals(value, property.GetValue(loaded)) ? property.GetValue(others) ?? value : value);
            }
            return settings;
        }

        public RouteSettings Clone()
        {
            return (RouteSettings)MemberwiseClone();
        }
    }

    // The courses of the open event that a request prints or exports, with the variations of each course that has them.
    public sealed class CourseSelection
    {
        // courseIds: the courses, where None is all the controls.
        // isAllCourses: whether they are all the courses of the event.
        // variationChoicesPerCourse: the variations of the courses, or null for all the variations.
        public CourseSelection(Id<Course>[] courseIds, bool isAllCourses, Dictionary<Id<Course>, VariationChoices> variationChoicesPerCourse = null)
        {
            CourseIds = courseIds;
            IsAllCourses = isAllCourses;
            VariationChoicesPerCourse = variationChoicesPerCourse ?? new Dictionary<Id<Course>, VariationChoices>();
        }

        public Id<Course>[] CourseIds { get; }
        public bool IsAllCourses { get; }
        public Dictionary<Id<Course>, VariationChoices> VariationChoicesPerCourse { get; }

        // Are all the controls selected?
        public bool HasAllControls {
            get { return CourseIds.Contains(Id<Course>.None); }
        }

        // The number of courses, without all the controls.
        public int CourseCount {
            get { return CourseIds.Count(id => id.IsNotNone); }
        }

        // The same courses, with or without all the controls.
        // hasAllControls: whether all the controls are selected.
        public CourseSelection WithAllControls(bool hasAllControls)
        {
            if (hasAllControls == HasAllControls)
                return this;

            IEnumerable<Id<Course>> courses = CourseIds.Where(id => id.IsNotNone);
            return new CourseSelection((hasAllControls ? courses.Prepend(Id<Course>.None) : courses).ToArray(), IsAllCourses, VariationChoicesPerCourse);
        }

        // A selection of courses of an event.
        // eventDB: the event.
        // courseIds: the courses, where None is all the controls.
        // variationChoicesPerCourse: the variations of the courses, or null for all the variations.
        public static CourseSelection Of(EventDB eventDB, Id<Course>[] courseIds, Dictionary<Id<Course>, VariationChoices> variationChoicesPerCourse = null)
        {
            return new CourseSelection(courseIds, courseIds.Count(id => id.IsNotNone) == eventDB.AllCourseIds.Count, variationChoicesPerCourse);
        }

        // All the courses of an event, in the order in which the event shows them.
        // eventDB: the event.
        // hasAllControls: whether all the controls are selected too.
        // variationChoicesPerCourse: the variations of the courses, or null for all the variations.
        public static CourseSelection AllOf(EventDB eventDB, bool hasAllControls, Dictionary<Id<Course>, VariationChoices> variationChoicesPerCourse = null)
        {
            IEnumerable<Id<Course>> allControls = hasAllControls ? new[] { Id<Course>.None } : Array.Empty<Id<Course>>();
            return new CourseSelection(allControls.Concat(QueryEvent.SortedCourseIds(eventDB, true)).ToArray(), true, variationChoicesPerCourse);
        }
    }
}
