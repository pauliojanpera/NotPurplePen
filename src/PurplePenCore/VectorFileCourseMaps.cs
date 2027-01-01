using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;

namespace PurplePen
{
    using PurplePen.Graphics2D;
    using PurplePen.MapModel;

    // Draws the background map and the courses of a map display on a graphics target that writes a vector file, and gives the
    // target what the document of the file records of them (VectorFileDocument). The background map is one map of the
    // document, and each course part is one, in however many layers and on however many pages they are drawn. The SVG export,
    // the PDF export and the printing to PDF draw through it.
    internal class VectorFileCourseMaps
    {
        private readonly EventDB eventDB;
        private readonly MapDisplay mapDisplay;
        private readonly object backgroundMapKey = new object();
        private IIofInkSource iofInks;                  // The IOF inks of the event, after the first drawing.
        private IDepthReductionMethodSource depthReductionMethods;  // The depth reduction methods of the presentation, after the first drawing.

        // Create the drawing of the maps of a map display.
        // eventDB: the event.
        // mapDisplay: the map display, which holds the background map and the course to draw.
        public VectorFileCourseMaps(EventDB eventDB, MapDisplay mapDisplay)
        {
            this.eventDB = eventDB;
            this.mapDisplay = mapDisplay;
        }

        // Draw the background map and the course of the map display in their layers, and describe the course.
        // target: the graphics target.
        // courseLabel: what the map of the course is called.
        // courseDesignator: the course or course part.
        // layout: the course layout that the map display has, which is also the key of the map of the course, or null for the background map alone.
        // mapArea: the area of the map to draw.
        // minResolution: the smallest distance worth drawing, in map coordinates.
        public void DrawCourse(IVectorFileTarget target, string courseLabel, CourseDesignator courseDesignator, CourseLayout layout, RectangleF mapArea, float minResolution)
        {
            DrawBackgroundLayer(target, MapDisplayLayer.MapBelowCourse, mapArea, minResolution);
            if (layout != null)
                DrawLayer(target, MapDisplayLayer.CourseLower, layout, courseLabel, mapArea, minResolution);
            if (mapDisplay.HasLayersAboveCourse) {
                DrawBackgroundLayer(target, MapDisplayLayer.MapAboveCourse, mapArea, minResolution);
                if (layout != null)
                    DrawLayer(target, MapDisplayLayer.CourseUpper, layout, courseLabel, mapArea, minResolution);
            }
            if (layout != null)
                DescribeCourse(target, layout, courseDesignator, layout);
        }

        // Draw a layer of the background map, named after its file, and record where the map lies in the real world (G-1, G-2).
        // Without a background map, or in a presentation without the map, nothing is drawn.
        // target: the graphics target.
        // layer: the layer: MapBelowCourse or MapAboveCourse.
        // mapArea: the area of the map to draw.
        // minResolution: the smallest distance worth drawing, in map coordinates.
        public void DrawBackgroundLayer(IVectorFileTarget target, MapDisplayLayer layer, RectangleF mapArea, float minResolution)
        {
            if (mapDisplay.MapType == MapType.None || !mapDisplay.Drawing.Presentation.HasMap)
                return;

            DrawLayer(target, layer, backgroundMapKey, Path.GetFileName(mapDisplay.FileName), mapArea, minResolution);
            CoordinateMapper coordinateMapper = mapDisplay.CoordinateMapper;
            MapGeoreference georeference = (coordinateMapper != null) ? coordinateMapper.GetMapGeoreference() : null;
            if (georeference != null)
                target.SetGeoreference(backgroundMapKey, georeference);
        }

        // Draw a layer of the map display within the map that it is of, and record the depth reduction methods of its presentation
        // and the IOF inks of the event.
        // target: the graphics target.
        // layer: the layer.
        // mapKey: the key of the map: the same in each of its layers.
        // label: what the map is called.
        // mapArea: the area of the map to draw.
        // minResolution: the smallest distance worth drawing, in map coordinates.
        public void DrawLayer(IVectorFileTarget target, MapDisplayLayer layer, object mapKey, string label, RectangleF mapArea, float minResolution)
        {
            target.BeginMap(mapKey, label);
            depthReductionMethods ??= mapDisplay.DepthReductionMethodSource;
            target.SetDepthReductionMethods(mapKey, depthReductionMethods);
            iofInks ??= mapDisplay.GetMapColorAnswers(eventDB.GetEvent().mapColorIdentification);
            target.IofInks = iofInks;
            mapDisplay.Draw(target, layer, mapArea, minResolution, null);
            target.EndMap();
        }

        // Describe, with the map of a course, the course (CD-1), and each course object of its course layout by the text form
        // of its key, on which the symbol keys of its symbols in the map of the course build: its kind and the controls of
        // the course that it belongs to (CD-2, CD-3).
        // target: the graphics target, on which the map of the course has begun.
        // courseKey: the key of the map of the course.
        // courseDesignator: the course or course part.
        // layout: the course layout, whose course objects made the map of the course.
        public void DescribeCourse(IVectorFileTarget target, object courseKey, CourseDesignator courseDesignator, CourseLayout layout)
        {
            CourseView courseView = CourseView.CreatePrintingCourseView(eventDB, courseDesignator);
            CourseRecord course = new CourseRecord {
                Id = courseDesignator.IsAllControls ? null : courseDesignator.CourseId.id.ToString(CultureInfo.InvariantCulture),
                Name = courseView.CourseName,
                Part = courseDesignator.AllParts ? 0 : courseDesignator.Part + 1,
                Variation = courseDesignator.IsVariation ? courseDesignator.VariationInfo.CodeString : null,
                PrintScale = courseView.PrintScale,
            };
            Dictionary<Id<CourseControl>, int> placeOfCourseControl = new Dictionary<Id<CourseControl>, int>();
            Dictionary<Id<ControlPoint>, int> placeOfControl = new Dictionary<Id<ControlPoint>, int>();
            foreach (CourseView.ControlView controlView in courseView.ControlViews) {
                ControlPoint control = eventDB.GetControl(controlView.controlId);
                course.Controls.Add(new CourseControlRecord {
                    Id = controlView.controlId.id.ToString(CultureInfo.InvariantCulture), Code = control.code,
                    Kind = ControlPoint.KindText(control.kind), Position = control.location,
                });
                if (!placeOfControl.ContainsKey(controlView.controlId))
                    placeOfControl.Add(controlView.controlId, course.Controls.Count);
                if (controlView.courseControlIds != null) {
                    foreach (Id<CourseControl> courseControlId in controlView.courseControlIds) {
                        if (!placeOfCourseControl.ContainsKey(courseControlId))
                            placeOfCourseControl.Add(courseControlId, course.Controls.Count);
                    }
                }
            }
            target.DescribeCourse(courseKey, course);

            // A course object without a key gives its symbols keys from the counter of the map, and is not described.
            Dictionary<string, CourseObjectRecord> objects = new Dictionary<string, CourseObjectRecord>(StringComparer.Ordinal);
            foreach (CourseObj courseObject in layout) {
                CourseObjKey key = courseObject.Key;
                if (key != null)
                    objects[key.Text] = DescribeObject(courseObject, placeOfCourseControl, placeOfControl);
            }
            target.DescribeObjects(courseKey, objects);
        }

        // What a course object draws: its kind and the places of the course's controls it belongs to, its control, or
        // a leg's two. An object of a page of all controls belongs to no course control, and to its control point
        // instead.
        // courseObject: the course object.
        // placeOfCourseControl: the place, from 1, of each course control in the course's list of controls.
        // placeOfControl: the first place, from 1, of each control point in the course's list of controls.
        private static CourseObjectRecord DescribeObject(CourseObj courseObject, Dictionary<Id<CourseControl>, int> placeOfCourseControl,
                                                         Dictionary<Id<ControlPoint>, int> placeOfControl)
        {
            List<int> controls = new List<int>();
            int place;
            if (courseObject.courseControlId.IsNotNone && placeOfCourseControl.TryGetValue(courseObject.courseControlId, out place))
                controls.Add(place);
            else if (courseObject.courseControlId.IsNone && courseObject.controlId.IsNotNone && placeOfControl.TryGetValue(courseObject.controlId, out place))
                controls.Add(place);
            LineCourseObj line = courseObject as LineCourseObj;
            if (line != null && line.courseControlId2.IsNotNone && placeOfCourseControl.TryGetValue(line.courseControlId2, out place))
                controls.Add(place);
            return new CourseObjectRecord { Kind = KindOf(courseObject), Controls = controls.ToArray() };
        }

        // The kind of a course object, as the document names it: from its class, such as control-number for a
        // ControlNumberCourseObj, with a few named apart.
        // courseObject: the course object.
        private static string KindOf(CourseObj courseObject)
        {
            string name = courseObject.GetType().Name;
            if (name.EndsWith("CourseObj", StringComparison.Ordinal))
                name = name.Substring(0, name.Length - "CourseObj".Length);
            switch (name) {
                case "OOB": return "out-of-bounds";
                case "RegMark": return "registration-mark";
                case "TempConstruction": return "construction";
                case "TopologyLeg": return "leg";
                case "LineSpecial": return "line";
                case "RectSpecial": return "rectangle";
                case "BasicText": return "text";
            }
            StringBuilder kind = new StringBuilder(name.Length + 4);
            for (int index = 0; index < name.Length; ++index) {
                if (char.IsUpper(name[index]) && index > 0)
                    kind.Append('-');
                kind.Append(char.ToLowerInvariant(name[index]));
            }
            return kind.ToString();
        }
    }
}
