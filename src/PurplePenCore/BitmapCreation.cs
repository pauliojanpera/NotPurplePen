/* Copyright (c) 2006-2008, Peter Golde
 * All rights reserved. 
 * 
 * Redistribution and use in source and binary forms, with or without 
 * modification, are permitted provided that the following conditions are 
 * met:
 * 
 * 1. Redistributions of source code must retain the above copyright
 * notice, this list of conditions and the following disclaimer.
 * 
 * 2. Redistributions in binary form must reproduce the above copyright
 * notice, this list of conditions and the following disclaimer in the
 * documentation and/or other materials provided with the distribution.
 * 
 * 3. Neither the name of Peter Golde, nor "Purple Pen", nor the names
 * of its contributors may be used to endorse or promote products
 * derived from this software without specific prior written permission.
 * 
 * THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND
 * CONTRIBUTORS "AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES,
 * INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES OF
 * MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
 * DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT OWNER OR
 * CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
 * SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING,
 * BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR
 * SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS
 * INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY,
 * WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING
 * NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE
 * USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY
 * OF SUCH DAMAGE.
 */

using System;
using System.ComponentModel;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Diagnostics;


namespace PurplePen
{
    using PurplePen.Graphics2D;
    using PurplePen.MapModel;
    using System.Drawing.Imaging;
    using System.Globalization;
    using System.IO;
    using System.Linq;

    // Class to output courses to bitmaps
    public class BitmapCreation
    {
        private BitmapCreationSettings bitmapCreationSettings;
        private EventDB eventDB;
        private SymbolDB symbolDB;
        private Controller controller;
        private MapDisplay mapDisplay;
        private CourseAppearance appearance;

        // mapDisplay is a MapDisplay that contains the correct map.
        public BitmapCreation(EventDB eventDB, SymbolDB symbolDB, Controller controller, MapDisplay mapDisplay,
                              BitmapCreationSettings bitmapCreationSettings, CourseAppearance appearance)
        {
            this.eventDB = eventDB;
            this.symbolDB = symbolDB;
            this.controller = controller;
            this.mapDisplay = mapDisplay.CloneForOutput(bitmapCreationSettings.Presentation, DrawingTarget.Raster);
            this.bitmapCreationSettings = bitmapCreationSettings;
            this.appearance = appearance;
        }

        // The files that the export writes.
        public List<string> OutputFiles()
        {
            return GetFilesToCreate().ConvertAll(filePair => filePair.First);
        }

        public void CreateBitmaps()
        {
            List<Pair<string, CourseDesignator>> fileList = GetFilesToCreate();

            foreach (var pair in fileList) {
                CreateOneBitmap(pair.First, pair.Second);
            }
        }

        // Create the pages of a preview, one for each file.
        internal List<PreviewPage> CreatePreviewPages()
        {
            List<PreviewPage> pages = new List<PreviewPage>();
            foreach (CourseDesignator courseDesignator in GetFilesToCreate().Select(file => file.Second)) {
                ExportBitmap exportBitmap = new ExportBitmap(CourseOutputPages.CloneWithCourse(eventDB, symbolDB, mapDisplay, appearance, courseDesignator));
                RectangleF mapRectangle = GetPage(courseDesignator, out float scaleRatio, out bool isTurned);
                pages.Add(IsSeparatedTiff ? exportBitmap.CreatePreviewPageOfTiff(pages.Count + 1, courseDesignator, mapRectangle, bitmapCreationSettings.TargetDevice, scaleRatio, isTurned)
                                          : exportBitmap.CreatePreviewPage(pages.Count + 1, courseDesignator, mapRectangle, bitmapCreationSettings.Dpi, bitmapCreationSettings.TargetDevice, scaleRatio, isTurned));
            }
            return pages;
        }

        // Are the files TIFFs of the colorant separations?
        private bool IsSeparatedTiff
        {
            get { return bitmapCreationSettings.ExportedBitmapKind == BitmapCreationSettings.BitmapKind.Tiff; }
        }

        // Get the rectangle of the map that the bitmap of a course has.
        // courseDesignator: the course.
        // scaleRatio: gets the ratio of the print scale to the map scale.
        // isTurned: gets whether the bitmap is turned a quarter turn clockwise.
        private RectangleF GetPage(CourseDesignator courseDesignator, out float scaleRatio, out bool isTurned)
        {
            RectangleF mapRectangle = controller.GetCurrentPrintAreaRectangle(courseDesignator);
            scaleRatio = CourseView.CreatePrintingCourseView(eventDB, courseDesignator).ScaleRatio;
            isTurned = bitmapCreationSettings.PageChoices.IsTurned(mapRectangle);
            return mapRectangle;
        }

        // Get the files that we should create. along with the corresponding courses on them.
#if TEST
        internal
#endif
        List<Pair<string, CourseDesignator>> GetFilesToCreate()
        {
            List<Pair<string, CourseDesignator>> fileList = new List<Pair<string, CourseDesignator>>();

            // Create a file for each course part or variation (or both)
            foreach (CourseDesignator designator in
                     QueryEvent.EnumerateCourseDesignators(eventDB, bitmapCreationSettings.CourseIds,
                                                           bitmapCreationSettings.VariationChoicesPerCourse, !bitmapCreationSettings.PageChoices.HasMapExchangesOnOneMap)) {
                fileList.Add(new Pair<string, CourseDesignator>(CreateOutputFileName(designator), designator));
            }

            return fileList;
        }

        // Get the full output file name. Uses the name of the course, removes bad characters,
        // checks for duplication of the map file name. Puts in the directory given in the creationSettings. The map alone has
        // the name of the event.
        string CreateOutputFileName(CourseDesignator courseDesignator)
        {
            if (!bitmapCreationSettings.Presentation.HasCourses)
                courseDesignator = null;

            string basename;
            if (bitmapCreationSettings.PrefixIsEventFileName)
                basename = QueryEvent.CreateOutputFileName(eventDB, courseDesignator, Path.GetFileNameWithoutExtension(controller.FileName), "", GetFileExtension(), " - ");
            else
                basename = QueryEvent.CreateOutputFileName(eventDB, courseDesignator, bitmapCreationSettings.filePrefix, "", GetFileExtension());

            return Path.GetFullPath(Path.Combine(bitmapCreationSettings.outputDirectory, basename));
        }

        // Get the file extensions for the type of bitmap file we are creating.
        private string GetFileExtension()
        {
            switch (bitmapCreationSettings.ExportedBitmapKind) {
                case BitmapCreationSettings.BitmapKind.Gif:
                    return ".gif";
                case BitmapCreationSettings.BitmapKind.Png:
                    return ".png";
                case BitmapCreationSettings.BitmapKind.Jpeg:
                    return ".jpg";
                case BitmapCreationSettings.BitmapKind.Tiff:
                    return ".tif";
                default:
                    throw new ApplicationException("Unknown bitmap kind");
            }
        }

        // Get the image format for the type of bitmap file we are creating.
        private GraphicsBitmapFormat GetImageFormat()
        {
            switch (bitmapCreationSettings.ExportedBitmapKind) {
                case BitmapCreationSettings.BitmapKind.Gif:
                    return GraphicsBitmapFormat.GIF;
                case BitmapCreationSettings.BitmapKind.Png:
                    return GraphicsBitmapFormat.PNG;
                case BitmapCreationSettings.BitmapKind.Jpeg:
                    return GraphicsBitmapFormat.JPEG;
                default:
                    throw new ApplicationException("Unknown bitmap kind");
            }
        }

        // Create a single bitmap file
        void CreateOneBitmap(string fileName, CourseDesignator courseDesignator)
        {
            MapDisplay currentMapDisplay = CourseOutputPages.CloneWithCourse(eventDB, symbolDB, mapDisplay, appearance, courseDesignator);
            RectangleF mapRectangle = GetPage(courseDesignator, out float scaleRatio, out bool isTurned);
            CoordinateMapper coordinateMapper = bitmapCreationSettings.WorldFile ? currentMapDisplay.CoordinateMapper : null;

            ExportBitmap exportBitmap = new ExportBitmap(currentMapDisplay);
            if (IsSeparatedTiff) {
                exportBitmap.CreateSeparatedTiff(fileName, mapRectangle, bitmapCreationSettings.TargetDevice, coordinateMapper, scaleRatio, isTurned);
            }
            else {
                exportBitmap.CreateBitmap(fileName, mapRectangle, GetImageFormat(), bitmapCreationSettings.Dpi, coordinateMapper, scaleRatio,
                                          bitmapCreationSettings.Quality, isTurned);
            }
        }
    }
}
