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
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using PurplePen.MapModel;
using PurplePen.Graphics2D;
using System.IO;
using System.Linq;
using System.Threading;


namespace PurplePen
{
    // This interface encapsulates something that can be cached for drawing in the ViewCache. It
    // needs to be able to draw itself, and also notify when it has changed. The graphics is always
    // set up in world coordinates, as it the visible rectangle and the changedRegion.
    public interface IMapDisplay
    {
        RectangleF Bounds { get; }

        // The color conversion of a graphics target that shows the drawing.
        IColorConverter ColorConverter { get; }

        void Draw(IGraphicsBitmap bitmap, Matrix transform, RectangleF? clipRect);
        void Draw(IGraphicsTarget grTarget, RectangleF visRect, float minResolution, Action throwOnCancel);

        event MapDisplayChanged Changed;
    }

    public delegate void MapDisplayChanged();

    // The layers a MapDisplay draws a page in, from the bottom up, which are slices of its palette stack: the background map
    // up to the place of the course (MapDisplay.PlaceOfCourse), the lower palette colors of the course, the rest of the
    // background map, and the rest of the course. Without a place of the course, the first is the whole background map and
    // the second the whole course, and the other two draw nothing.
    public enum MapDisplayLayer { MapBelowCourse, CourseLower, MapAboveCourse, CourseUpper };


    // The map display represents everything that is cached in the ViewCache and normally shown
    // on the map. It includes the map proper, as well as the courses and so forth drawn on top.
    // The IMapDisplay interface is the communication channel with the ViewCache and the MapViewer
    // controls -- it simply has to be able to draw itself, and notify when parts change.
    public class MapDisplay : IMapDisplay, IDisposable
    {
        MapType mapType;    // Map type. Note that OpenMapper and OCAD files both called MapType.OCAD. See MapVersion property to distinguish.
        string filename;

        // Used for MapType.Bitmap or MapType.PDF
        IGraphicsBitmap bitmap;     // the bitmap
        IGraphicsBitmap dimmedBitmap;  // the dimmed bitmap.
        float bitmapDpi;     // dpi for bitmap

        MapFileFormat mapVersion;       // OCAD version. (OCAD maps only)
        Map map;                // The map to draw. (OCAD maps only)

        PdfMapFile pdfMapFile;  // pdfMapFile (PDF maps only)

        CourseLayout course;    // The course to display.
        Map courseMap;              // The courses, rendered into a map.
        IReadOnlyList<SymColor> courseLowerColors;  // The lower palette colors of the course map, which the course layout gave as it rendered it.

        float mapIntensity = 1.0F;   // Intensity to display the map at.
        bool antialiased = false;        // anti-alias (high quality) the map display?
        OverprintMode overprintMode = OverprintMode.None; // the blend mode of the colors in the OCAD map (not the purple of the course on top).
        PresentationDrawing drawing = new PresentationDrawing(MapPresentation.PlatePrinting, DrawingTarget.Raster);  // the drawing of the end product.
        MapColorIdentification mapColorIdentification = MapColorIdentification.None;  // which IOF colors the palette colors of the maps are.
        IReadOnlyCollection<Colorant> hiddenColorants = new Colorant[0];  // the colorants that the display does not show.
        bool showBounds = false;       // show symbols bounds (for testing)

        int? lowerPurpleMapLayer;      // If non-null, place the lower purple of the map just above this OCAD ID color.

        // The palette stack of the last drawing, with what it was made from, or null. A drawing that draws from other maps or
        // settings makes the stack again (GetPaletteStack).
        volatile KeptPaletteStack keptPaletteStack;

        // The inks of the last drawing, with what they were made from, or null (GetInks).
        volatile KeptInks keptInks;

        RectangleF? printArea;          // print area to display, or null for none.
        private bool disposed = false;

        // Clones this map display.
        public MapDisplay Clone()
        {
            MapDisplay newMapDisplay = (MapDisplay) MemberwiseClone();

            newMapDisplay.Changed = null;              // the subscribers show the original.
            newMapDisplay.dimmedBitmap = null;         // clones should not share dimmed bitmaps.
            newMapDisplay.UpdateDimmedBitmap();

            return newMapDisplay;
        }

        // Dispose managed resources used by the MapDisplay.
        public void Dispose()
        {
            Dispose(true);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (disposed)
                return;

            if (disposing) {
                try {
                    if (bitmap != null) {
                        bitmap.Dispose();
                        bitmap = null;
                    }

                    if (dimmedBitmap != null) {
                        dimmedBitmap.Dispose();
                        dimmedBitmap = null;
                    }

                    if (map != null) {
                        map.Dispose();
                        map = null;
                    }

                    pdfMapFile = null;
                    mapType = MapType.None;     // the map data is gone, so don't claim to have a map.

                    if (courseMap != null) {
                        courseMap.Dispose();
                        courseMap = null;
                    }
                }
                catch {
                    // Swallow exceptions during dispose to avoid throwing from Dispose.
                }
            }

            disposed = true;
        }

        // Clone this map display for an output of an end product, without the aids of the map view: at full intensity, in high
        // quality and with all the colorants.
        // presentation: the end product.
        // target: what the clone draws into.
        public MapDisplay CloneForOutput(MapPresentation presentation, DrawingTarget target)
        {
            MapDisplay newMapDisplay = (MapDisplay)MemberwiseClone();

            newMapDisplay.Changed = null;              // the subscribers show the original.
            newMapDisplay.dimmedBitmap = null;         // clones should not share dimmed bitmaps.
            newMapDisplay.mapIntensity = 1;
            newMapDisplay.antialiased = true;
            newMapDisplay.hiddenColorants = new Colorant[0];
            newMapDisplay.drawing = new PresentationDrawing(presentation, target);

            return newMapDisplay;
        }

        // Map type we're drawing.
        public MapType MapType
        {
            get
            {
                return mapType;
            }
        }

        // File name of the map.
        public string FileName
        {
            get
            {
                return filename;
            }
        }

        // OCAD version of the map.
        public MapFileFormat MapVersion
        {
            get
            {
                return mapVersion;
            }
        }

        // Scale of the map
        public float MapScale
        {
            get
            {
                if (map != null) {
                    using (map.Read())
                        return map.MapScale;
                }
                else
                    return 0;
            }
        }

        // Dpi of the bitmap
        public float Dpi
        {
            get
            {
                if (mapType == MapType.Bitmap)
                    return bitmapDpi;
                else
                    return 0;
            }

            set
            {
                bitmapDpi = value;
                RaiseChanged();        // redraw everything.
            }
        }

        // Real world coordinates
        public RealWorldCoords RealWorldCoords
        {
            get
            {
                if (map != null) {
                    using (map.Read())
                        return map.RealWorldCoords;
                }
                else {
                    return new RealWorldCoords();
                }
            }
        }

        // Bounds of the map, or empty if no map.
        public RectangleF MapBounds
        {
            get
            {
                switch (mapType) {
                case MapType.Bitmap:
                case MapType.PDF:
                    if (bitmap == null)
                        return new RectangleF();
                    int pixelWidth = bitmap.PixelWidth;
                    int pixelHeight = bitmap.PixelHeight;
                    if (pixelWidth == 0 || pixelHeight == 0) {
                        return new RectangleF();
                    }
                    else {
                        return Geometry.TransformRectangle(BitmapTransform(bitmap), new RectangleF(0, 0, pixelWidth, pixelHeight));
                    }

                    case MapType.OCAD:
                    if (map != null) {
                        using (map.Read())
                            return map.GetBoundsIncludingTemplates();
                    }
                    else
                        return new RectangleF();

                case MapType.None:
                    return new RectangleF();

                default:
                    Debug.Fail("bad maptype");
                    return new RectangleF();
                }
            }
        }

        // Bounds of both the map and the course.
        public RectangleF Bounds
        {
            get
            {
                RectangleF mapBounds = MapBounds;
                RectangleF courseBounds = new RectangleF();
                
                if (courseMap != null) {
                    using (courseMap.Read())
                        courseBounds = courseMap.Bounds;
                }

                if (mapBounds.IsEmpty)
                    return courseBounds;
                else if (courseBounds.IsEmpty)
                    return mapBounds;
                else
                    return RectangleF.Union(mapBounds, courseBounds);
            }
        }


        public List<string> GetReferencedFiles()
        {
             if (mapType == MapType.OCAD && map != null) {
                using (map.Read()) {
                    return map.GetReferencedFiles(1);
                }
            }
            else {
                return new List<string>();
            }
        }

        // Colors in the map, or empty list if no map or bitmap map.
        public List<SymColor> GetMapColors()
        {
            if (mapType == MapType.OCAD && map != null) {
                using (map.Read())
                    return new List<SymColor>(map.AllColors);
            }
            else {
                return new List<SymColor>();
            }
        }

        // The palette colors of the background map and of its templates that are maps, in the order of the palette stack from
        // top to bottom. None when the background map is no OCAD or Mapper map.
        public IReadOnlyList<SymColor> GetPaletteColorsOfMaps()
        {
            return GetPaletteColorsOfMaps(TakeDrawSnapshot(drawing)).Reverse().ToList();
        }

        // The palette colors of the background map of a drawing and of its templates that are maps, from the bottom up.
        private static IEnumerable<SymColor> GetPaletteColorsOfMaps(DrawSnapshot snapshot)
        {
            return snapshot.paletteStack.Stack.Entries
                .Where(entry => entry.Kind == PaletteStackEntryKind.PaletteColor && entry.Map.Map != snapshot.paletteStack.CourseMap).Select(entry => entry.Color);
        }

        // The answers that the user has given for the palette colors of the background map and of its templates that are maps, for
        // an end product that uses them (MapPresentation.UsesMapColorAnswers).
        public MapColorIdentification MapColorIdentification
        {
            get { return mapColorIdentification; }
            set
            {
                if (!mapColorIdentification.Equals(value)) {
                    mapColorIdentification = value;
                    if (drawing.Presentation.UsesMapColorAnswers)
                        RaiseChanged();
                }
            }
        }

        // The answers of an identification for the palette colors of the background map and of its templates that are maps.
        // identification: the identification.
        public MapColorAnswers GetMapColorAnswers(MapColorIdentification identification)
        {
            return identification.ForMaps(GetPaletteColorsOfMaps().Select(color => color.ContainingMap));
        }

        // Templates in the map, or empty list in no map or bitmap map.
        public IList<TemplateInfo> GetMapTemplates()
        {
            if (mapType == MapType.OCAD && map != null) {
                using (map.Read())
                    return map.Templates;
            }
            else {
                return new List<TemplateInfo>();
            }
        }

        // Get a coordinate mapper for the map, or null if mapping coordinates isn't possible.
        public CoordinateMapper CoordinateMapper
        {
            get {
                if (mapType == MapType.OCAD && map != null)
                    return new CoordinateMapper(map);
                else
                    return null;
            }
        }

        // Intensity to draw the map at.
        public float MapIntensity
        {
            get
            {
                return mapIntensity;
            }

            set
            {
                if (MapIntensity != value) {
                    mapIntensity = value;
                    UpdateDimmedBitmap();
                    RaiseChanged();
                }
            }
        }

        public GraphicsBitmapFormat BitmapImageFormat
        {
            get
            {
                if (MapType == MapType.Bitmap && bitmap != null)
                    return bitmap.GetOriginalFormat();
                else
                    return GraphicsBitmapFormat.None;
            }
        }


        // Missing fonts?
        public string[] MissingFonts()
        {
            if (mapType == MapType.OCAD)
                return map.MissingFonts;
            else
                return null;
        }

        // Nonrenderable objects?
        public string[] NonRenderableObjects()
        {
            if (mapType == MapType.OCAD)
                return map.NotRenderableObjects;
            else
                return null;
        }

        // Is the map drawn in high quality, with smooth edges? A target without smooth edges does not take it (PresentationDrawing).
        public bool AntiAlias
        {
            get
            {
                return antialiased;
            }
            set
            {
                if (antialiased != value) {
                    antialiased = value;
                    RaiseChanged();
                }
            }
        }

        // The overprint mode of the OCAD map: the blend mode that the drawing applies to its palette colors. The course map
        // blends its overprint colors with Darken in each mode.
        public OverprintMode OverprintMode
        {
            get
            {
                return overprintMode;
            }
            set
            {
                if (overprintMode != value) {
                    overprintMode = value;
                    RaiseChanged();
                }
            }
        }

        // The drawing of the end product. By default, it is that of plate printing. One that draws alike, whose end product has another
        // name, does not change what the map display shows.
        public PresentationDrawing Drawing
        {
            get { return drawing; }
            set
            {
                bool isAlike = (drawing == value);
                drawing = value;
                if (!isAlike)
                    RaiseChanged();
            }
        }

        // The colorants that the display does not show when its drawing has them (IsInDrawing). By default, all the colorants
        // are shown.
        public IReadOnlyCollection<Colorant> HiddenColorants
        {
            get { return hiddenColorants; }
            set
            {
                IReadOnlyCollection<Colorant> newHiddenColorants = (value != null) ? new List<Colorant>(value).AsReadOnly() : (IReadOnlyCollection<Colorant>) new Colorant[0];
                if (!new HashSet<Colorant>(hiddenColorants).SetEquals(newHiddenColorants)) {
                    hiddenColorants = newHiddenColorants;
                    RaiseChanged();
                }
            }
        }

        // The conversion of the CMYK values of the drawing.
        public IColorConverter ColorConverter
        {
            get { return drawing.ColorConverter; }
        }

        // The source of the inks with which the drawing draws the palette colors.
        public IInkSource InkSource
        {
            get { return GetInks(TakeDrawSnapshot(drawing)).Source; }
        }

        // The source of the depth reduction methods that the end product gives to the palette colors.
        public IDepthReductionMethodSource DepthReductionMethodSource
        {
            get
            {
                DrawSnapshot snapshot = TakeDrawSnapshot(drawing);
                return snapshot.drawing.Presentation.DepthReductionMethods.ForInks(GetMapColorAnswers(snapshot));
            }
        }

        private static MapColorAnswers GetMapColorAnswers(DrawSnapshot snapshot)
        {
            return snapshot.mapColorIdentification.ForMaps(GetPaletteColorsOfMaps(snapshot).Select(color => color.ContainingMap));
        }

        // The plates that print the drawing, in the order in which they are printed: the colorants of which a palette color that the
        // symbols of the maps use has a share, and the process colorants when the drawing has images.
        public IReadOnlyList<Colorant> Plates
        {
            get { return GetInks(TakeDrawSnapshot(drawing)).Plates; }
        }

        // The plates that print an area of the drawing (Plates).
        // area: the area, in the coordinates of the map.
        public IReadOnlyList<Colorant> FindPlates(RectangleF area)
        {
            return GetInks(TakeDrawSnapshot(drawing)).FindPlates(area);
        }

        // Put the plates of drawings of the end product in the order in which they are printed.
        // colorants: the colorants of the plates.
        public IReadOnlyList<Colorant> SortPlates(IReadOnlyCollection<Colorant> colorants)
        {
            return SortPlates(colorants, drawing, PaletteStack);
        }

        private static IReadOnlyList<Colorant> SortPlates(IReadOnlyCollection<Colorant> colorants, PresentationDrawing drawing, PaletteStack paletteStack)
        {
            return drawing.Presentation.HasIofPrintingInks ? IofPrintingInks.Sort(colorants) : GetColorants(paletteStack).Intersect(colorants).Union(colorants).ToList();
        }

        // Get the inks of a drawing: those that the map display keeps, when they were made from the maps, the answers and the end
        // product of the drawing, and otherwise others, which the map display then keeps.
        // snapshot: the fields the drawing draws from.
        private KeptInks GetInks(DrawSnapshot snapshot)
        {
            KeptInks kept = keptInks;
            if (kept == null || !kept.AreMadeFrom(snapshot))
                keptInks = kept = new KeptInks(snapshot);
            return kept;
        }

        // The color in which the drawing shows a palette color of its maps on the paper, without its opacity.
        // color: the palette color.
        public Color GetShownColor(SymColor color)
        {
            using (color.ContainingMap.Read())
                return InkSource.GetInk(color).ToDisplayColor(ColorConverter);
        }

        // The receiver of the colorant separations of a drawing in the rendering mode Colorants, which gets them with the
        // context layer in place of their composition into the target (RenderOptions.colorantSeparationReceiver), or null.
        // The four-color route sets it (FourColorRoute).
        public IColorantSeparationReceiver ColorantSeparationReceiver { get; set; }

        // The colorants that the drawings of the map display can have: those of its palette stack in print (GetColorants),
        // and then the colorants of the display. The plates of a drawing with the printing inks of the IOF are the first ones.
        public IReadOnlyList<Colorant> Colorants
        {
            get {
                IEnumerable<Colorant> plates = drawing.Presentation.HasIofPrintingInks ? Plates : Enumerable.Empty<Colorant>();
                return plates.Union(GetColorants(PaletteStack)).Concat(Colorant.DisplayColorants).ToList().AsReadOnly();
            }
        }

        // Is a colorant in the drawing, so that the drawing changes when the colorant is hidden (HiddenColorants)?
        // colorant: the colorant.
        public bool IsInDrawing(Colorant colorant)
        {
            return drawing.Presentation.HasIofPrintingInks ? Plates.Contains(colorant) : drawing.HasColorant(colorant);
        }

        // The colorants of a palette stack in print: the process colorants, and then the spot colorants of its palette
        // colors, in the order of the stack, each once.
        // stack: the palette stack.
        private static List<Colorant> GetColorants(PaletteStack stack)
        {
            List<Colorant> colorants = new List<Colorant>(Colorant.ProcessColorants);
            foreach (PaletteStackEntry entry in stack.Entries) {
                Ink ink = (entry.Kind == PaletteStackEntryKind.PaletteColor) ? entry.Color.GetInk(ColoringTechnique.PlatePrinting) : null;
                if (ink == null)
                    continue;
                foreach (InkComponent component in ink.Components) {
                    if (!colorants.Contains(component.Colorant))
                        colorants.Add(component.Colorant);
                }
            }
            return colorants;
        }

        // If non-null, place the lower purple of the map just above this OCAD ID color.
        public int? LowerPurpleMapLayer {
            get {
                return lowerPurpleMapLayer;
            }
            set {
                if (lowerPurpleMapLayer != value) {
                    lowerPurpleMapLayer = value;
                    RaiseChanged();
                }
            }
        }


        // Whether area patterns and dashed lines are drawn as separate shapes on every target: each pattern glyph by glyph
        // and each hatching line by line, as printing draws them on a target whose pattern brushes are bitmaps, each area
        // with its own patterns, and each dashed line dash by dash. Off by default, so that a target whose pattern brushes
        // are vectors draws the regular patterns in clip mode, and the hatchings, with pattern brushes.
        public bool AreaPatternsAndDashesAsSeparateShapes { get; set; }

        // Whether an encoding that has a union form writes each palette cutter as one fill under its union, for the
        // transparency flattening (RenderOptions.useUnionForm): the union form of the SVG export.
        public bool UseUnionForm { get; set; }

        // Anti-alias the map display?
        public bool ShowSymbolBounds
        {
            get
            {
                return showBounds;
            }
            set
            {
                if (showBounds != value) {
                    showBounds = value;
                    RaiseChanged();
                }
            }
        }

        // Computer the transform from coordinates of the bitmap to world coordinates
        // bitmap: the bitmap map being drawn.
        Matrix BitmapTransform(IGraphicsBitmap bitmap)
        {
            // (worldcoord in mm) / 25.4F * dpi = pixels
            float scaleFactor = bitmapDpi / 25.4F;

            Matrix matrix = new Matrix();
            matrix.Translate(0, bitmap.PixelHeight);
            matrix.Scale(scaleFactor, -scaleFactor);
            matrix.Invert();
            return matrix;
        }

        // True while SetMapFile is loading a map file. Loading a PDF map pumps the UI thread (to show the
        // "Reading PDF" dialog), so idle-time UI code can run in the middle of a load; it should check this
        // and wait for the load to finish rather than act on the map display.
        public bool IsLoadingMap { get; private set; }

        // Set the map file used to draw.
        // The new map is loaded into locals and only stored into the fields once loading has fully succeeded,
        // so the fields are always mutually consistent (a Bitmap/PDF map type always has a bitmap, an OCAD map
        // type always has a map), both while the load is in progress and if it throws.
        // newMapType: the kind of map file.
        // newFilename: the map file to load, or null if newMapType is None.
        public void SetMapFile(MapType newMapType, string newFilename)
        {
            // Show no map while loading. The file name is set immediately, because Controller.MapDisplay
            // starts a reload whenever the file name doesn't match the event; setting it now prevents a
            // nested reload if UI code runs while the load is pumping messages.
            // Old maps/bitmaps are not disposed, because a background draw may still be using them.
            this.mapType = MapType.None;
            this.filename = newFilename;
            this.map = null;
            this.bitmap = null;
            this.pdfMapFile = null;
            this.mapVersion = new MapFileFormat(MapFileFormatKind.None, 0);
            UpdateDimmedBitmap();

            MapType loadedMapType = newMapType;
            Map loadedMap = null;
            MapFileFormat loadedMapVersion = new MapFileFormat(MapFileFormatKind.None, 0);
            IGraphicsBitmap loadedBitmap = null;
            float loadedBitmapDpi = bitmapDpi;
            PdfMapFile loadedPdfMapFile = null;

            IsLoadingMap = true;
            try {
                if (newMapType == MapType.None) {
                    // Nothing to load.
                }
                else if (newMapType == MapType.OCAD) {
                    loadedMap = new Map(MapUtil.TextMetricsProvider, Services.FileLoaderProvider.GetFileLoaderForDirectory(Path.GetDirectoryName(newFilename)), Services.PathGeometry);
                    loadedMapVersion = InputOutput.ReadFile(newFilename, loadedMap);
                }
                else if (newMapType == MapType.Bitmap) {
                    using (Stream stream = new FileStream(newFilename, FileMode.Open, FileAccess.Read)) {
                        loadedBitmap = Services.BitmapLoader.ReadBitmapFromStream(stream);
                    }

                    loadedBitmapDpi = (float) loadedBitmap.HorizontalResolution;
                }
                else if (newMapType == MapType.PDF) {
                    string errorText;
                    Size bitmapSize;

                    loadedPdfMapFile = CoreMapUtil.ValidatePdf(newFilename, out loadedBitmapDpi, out bitmapSize, out errorText);

                    if (loadedPdfMapFile == null) {
                        loadedMapType = MapType.None;
                    }
                    else {
                        using (Stream stream = new FileStream(loadedPdfMapFile.PngFileName, FileMode.Open, FileAccess.Read)) {
                            loadedBitmap = Services.BitmapLoader.ReadBitmapFromStream(stream);
                        }
                    }
                }
                else {
                    Debug.Fail("bad maptype");
                    loadedMapType = MapType.None;
                }
            }
            finally {
                IsLoadingMap = false;
            }

            // Loading succeeded; publish the new map. Set the bitmap and map before the map type, so a
            // background draw that snapshots the fields never sees a map type without its data.
            this.bitmapDpi = loadedBitmapDpi;
            this.bitmap = loadedBitmap;
            this.map = loadedMap;
            this.pdfMapFile = loadedPdfMapFile;
            this.mapVersion = loadedMapVersion;
            this.mapType = loadedMapType;

            UpdateDimmedBitmap();
            RaiseChanged();        // redraw everything.
        }


        // Set the courses being displayed.
        public void SetCourse(CourseLayout newCourse)
        {
            if (! object.Equals(course, newCourse)) {
                // The ordering of layers depends on whether we have a lower purple map layer.
                CourseLayout.MapRenderOptions renderOptions = new CourseLayout.MapRenderOptions();
                renderOptions.LowerColorsBelowWhiteOut = (LowerPurpleMapLayer != null);

                course = newCourse;
                if (course == null) {
                    courseMap = null;
                    courseLowerColors = null;
                }
                else {
                    IReadOnlyList<SymColor> lowerColors;
                    courseMap = course.RenderToMap(renderOptions, out lowerColors);
                    courseLowerColors = lowerColors;
                }

                RaiseChanged();
            }
        }

        // Set the print area to display, or null to not display print area.
        public void SetPrintArea(RectangleF? printArea)
        {
            if (!this.printArea.Equals(printArea)) {
                this.printArea = printArea;
                RaiseChanged();
            }
        }

        // Update the dimmed bitmap. If the intensity is < 1 and we're using a bitmap, dim it.
        public void UpdateDimmedBitmap()
        {
            if (dimmedBitmap != null)
                dimmedBitmap.Dispose();
            dimmedBitmap = null;

            // Only dim bitmap if size isn't too large. Otherwise takes too much memory.
            if ((mapType == MapType.Bitmap || mapType == MapType.PDF) && bitmap != null && mapIntensity < 0.99F && (bitmap.PixelWidth * bitmap.PixelHeight) < 36000000) {
                // ColorConverter doesn't actually matter since we are just drawing a bitmap.
                using (IBitmapGraphicsTarget grTarget = Services.BitmapGraphicsTargetProvider.CreateBitmapGraphicsTarget(bitmap.PixelWidth, bitmap.PixelHeight, CmykColor.FromCmyk(0, 0, 0, 0), DisplayColorConverter.Instance)) {
                    grTarget.Intensity = mapIntensity;
                    grTarget.DrawBitmap(bitmap, new RectangleF(0, 0, bitmap.PixelWidth, bitmap.PixelHeight), BitmapScaling.NearestNeighbor);
                    dimmedBitmap = grTarget.FinishBitmap();
                }
            }
            else {
                dimmedBitmap = null;
            }
        }


        // Draw the bitmap map part.
        // snapshot: the fields the drawing draws from, with the bitmap map and its dimmed version (may be null).
        void DrawBitmapMap(IGraphicsTarget grTarget, DrawSnapshot snapshot)
        {
            // Setup transform.
            IGraphicsBitmap bitmap = snapshot.bitmap;
            grTarget.PushTransform(BitmapTransform(bitmap));

            // Setup drawing map and intensity.
            BitmapScaling scalingMode = snapshot.scalesImagesSmoothly ? BitmapScaling.MediumQuality : BitmapScaling.NearestNeighbor;
            if (bitmap.PixelHeight * bitmap.PixelWidth > 50000000)
                scalingMode = BitmapScaling.NearestNeighbor;            // Turn off high quality scaling for very large bitmaps.

            // Get source bitmap. Use the dimmed bitmap if there is one.
            IGraphicsBitmap sourceBitmap;
            if (snapshot.dimmedBitmap != null)
                sourceBitmap = snapshot.dimmedBitmap;
            else
                sourceBitmap = bitmap;

            // Draw it.
            grTarget.DrawBitmap(sourceBitmap, new RectangleF(0, 0, bitmap.PixelWidth, bitmap.PixelHeight), scalingMode);

            if (snapshot.mapIntensity < 0.99 && sourceBitmap == bitmap) {
                // Dimming desired, but we don't have a dimmed bitmap. Use an alpha mask instead.
                CmykColor dimmedWhite = CmykColor.FromCmyka(0, 0, 0, 0, 1 - snapshot.mapIntensity);
                object brush = new object();
                grTarget.CreateSolidBrush(brush, dimmedWhite);
                grTarget.FillRectangle(brush, new RectangleF(0, 0, bitmap.PixelWidth, bitmap.PixelHeight));
            }

            // Pop transform
            grTarget.PopTransform();
        }

        // For bitmap or PDF background, write the bitmap to the given file with the given format.
        public void WriteBitmapMap(string fileName, GraphicsBitmapFormat format, out float dpi)
        {
            dpi = this.bitmapDpi;

            using (Stream stream = new FileStream(fileName, FileMode.Create, FileAccess.Write)) {
                bitmap.WriteToStream(format, stream, 100);
            }
        }

        float GetMinResolution(Matrix transform)
        {
            Matrix m = transform.Clone();
            m.Invert();
            return Geometry.TransformDistance(1, m);
        }



        // Draw the map and course onto a graphics target, which converts the colors with its own color converter. The
        // graphics target should support blending to get the right purple blending to be performed.
        public void Draw(IGraphicsTarget grTarget, RectangleF visRect, float minResolution, Action throwOnCancel)
        {
            DrawHelper(grTarget, visRect, minResolution, throwOnCancel);
        }



        // Draw the map and course onto a bitmap of the given size. The given rectangle is mapped onto the whole bitmap, then
        // the given clip region is applied.
        public void Draw(IGraphicsBitmap bitmap, Matrix transform, RectangleF? clipRect = null)
        {
            if (bitmap.PixelHeight == 0 || bitmap.PixelWidth == 0)
                return;

            Debug.Assert(!bitmap.MustCopyBitsForGraphicsTarget, "Bitmap must allow non-copying graphics target");

            using (IBitmapGraphicsTarget grTarget = bitmap.GetGraphicsTarget(false, ColorConverter)) {
                // Clear the bitmap with white.
                RectangleF entireBitmapRect = RectangleF.FromLTRB(-10, -10, bitmap.PixelWidth + 10, bitmap.PixelHeight + 10);
                object whiteBrush = new object();
                grTarget.CreateSolidBrush(whiteBrush, CmykColor.FromCmyk(0, 0, 0, 0));
                grTarget.FillRectangle(whiteBrush, entireBitmapRect);

                grTarget.PushTransform(transform);
                float minResolution = GetMinResolution(transform);
                Matrix transformInverse = transform.Clone();
                transformInverse.Invert();
                RectangleF clipBounds = Geometry.TransformRectangle(transformInverse, new RectangleF(0, 0, bitmap.PixelWidth, bitmap.PixelHeight));

                DrawHelper(grTarget, clipBounds, minResolution, null);

                grTarget.FinishBitmap();
            }
        }

        // Draw one layer of the map and course onto a graphics target, as Draw draws it among the others, so that a target
        // that keeps the structure of what it draws can hold the layers apart. The layer is a slice of the palette stack.
        // grTarget: the target to draw onto.
        // layer: the layer to draw.
        // visRect: the area of the map to draw, in map coordinates.
        // minResolution: the smallest distance worth drawing, in map coordinates.
        // throwOnCancel: called now and then to throw if drawing is to stop, or null.
        public void Draw(IGraphicsTarget grTarget, MapDisplayLayer layer, RectangleF visRect, float minResolution, Action throwOnCancel)
        {
            DrawSnapshot snapshot = TakeDrawSnapshot(drawing);
            DrawLayer(grTarget, layer, snapshot, visRect, CreateRenderOptions(grTarget, minResolution, snapshot), throwOnCancel);
        }

        // Draw the map and course onto a graphics. A helper for the other two draw methods.

        private void DrawHelper(IGraphicsTarget grTarget, RectangleF visRect, float minResolution, Action throwOnCancel)
        {
            if (throwOnCancel != null) { throwOnCancel(); }

            PresentationDrawing drawing = this.drawing;  // Snapshot in case it changes on another thread while we are drawing.
            if (drawing.ScreenedView != null)
                drawing.ScreenedView.Draw(this, grTarget, visRect, minResolution, drawing.ColorConverter, throwOnCancel);
            else
                DrawPaletteStack(grTarget, drawing, visRect, minResolution, throwOnCancel);

            if (throwOnCancel != null) { throwOnCancel(); }
            DrawPrintAreaOutline(grTarget, visRect);

            if (drawing.ScreenedView == null && drawing.RenderingMode == RenderingMode.PaletteColorOrder)
                TakeOutHiddenDisplayColorants(grTarget, visRect);
        }

        // Take the hidden colorants of the display out of the finished drawing, the paper and the images included. Red,
        // green and blue mix apart from each other, so the drawing is darkened with a light that has the others at full
        // tone.
        private void TakeOutHiddenDisplayColorants(IGraphicsTarget grTarget, RectangleF visRect)
        {
            float[] light = Colorant.DisplayColorants.Select(colorant => hiddenColorants.Contains(colorant) ? 0F : 1F).ToArray();
            if (light.All(share => share == 1))
                return;

            object brush = new object();
            grTarget.CreateSolidBrush(brush, RgbColor.FromRgb(light[0], light[1], light[2]));
            grTarget.PushAntiAliasing(false);
            grTarget.PushBlending(BlendMode.Darken);
            grTarget.FillRectangle(brush, visRect);
            grTarget.PopBlending();
            grTarget.PopAntiAliasing();
        }

        // Draw the palette stack of the map and the course, with what they draw beside it, onto a graphics.
        private void DrawPaletteStack(IGraphicsTarget grTarget, PresentationDrawing drawing, RectangleF visRect, float minResolution, Action throwOnCancel)
        {
            // Read the fields that the UI thread can change while we draw on a background thread once, so that every
            // layer draws the same maps from the same palette stack (see DrawSnapshot).
            DrawSnapshot snapshot = TakeDrawSnapshot(drawing);
            RenderOptions renderOptions = CreateRenderOptions(grTarget, minResolution, snapshot);

            // The layers are the slices of the palette stack, from the bottom up: first the background map up to the place
            // of the course, then the course's lower palette colors, and when the course has a place in the background map,
            // the rest of the background map and then the rest of the course. In the rendering mode Colorants, the
            // layers are one colorant composition, so that the colorants of the course composite with those of the map
            // below them.
            bool drawn = false;
            ColorantComposition.Begin(grTarget, renderOptions);
            try {
                DrawLayer(grTarget, MapDisplayLayer.MapBelowCourse, snapshot, visRect, renderOptions, throwOnCancel);
                DrawLayer(grTarget, MapDisplayLayer.CourseLower, snapshot, visRect, renderOptions, throwOnCancel);
                if (snapshot.paletteStack.PlaceOfCourse != null) {
                    DrawLayer(grTarget, MapDisplayLayer.MapAboveCourse, snapshot, visRect, renderOptions, throwOnCancel);
                    if (throwOnCancel != null) { throwOnCancel(); }
                    DrawLayer(grTarget, MapDisplayLayer.CourseUpper, snapshot, visRect, renderOptions, throwOnCancel);
                }

                ColorantComposition.End(grTarget, renderOptions, true);
                drawn = true;
            }
            finally {
                if (!drawn)
                    ColorantComposition.End(grTarget, renderOptions, false);
            }
        }

        // The fields that SetMapFile, SetCourse, LowerPurpleMapLayer and the settings of the drawing can change on the UI
        // thread while a background thread draws, read once for a drawing, with the palette stack that is made from them.
        // Each Map must be locked and drawn through the same reference; re-reading the field after taking the lock can draw
        // a different Map whose lock this thread does not hold (MapUsageException). Old maps and bitmaps are not disposed
        // when replaced, so a snapshot stays usable.
        private struct DrawSnapshot
        {
            public MapType mapType;
            public Map map;
            public Map courseMap;
            public IReadOnlyList<SymColor> courseLowerColors;
            public IGraphicsBitmap bitmap;
            public IGraphicsBitmap dimmedBitmap;
            public int? lowerPurpleMapLayer;
            public float mapIntensity;
            public PresentationDrawing drawing;
            public bool isHighQuality;
            public bool mapAntiAlias;
            public bool courseAntiAlias;
            public bool scalesImagesSmoothly;
            public OverprintMode overprintMode;
            public OverprintMode courseOverprintMode;
            public MapColorIdentification mapColorIdentification;
            public KeptPaletteStack paletteStack;
        }

        // Read the fields a drawing draws from, for all of its layers, and get the palette stack made from them.
        // drawing: the drawing of the end product, which the caller has read.
        private DrawSnapshot TakeDrawSnapshot(PresentationDrawing drawing)
        {
            DrawSnapshot snapshot = new DrawSnapshot();
            snapshot.mapType = this.mapType;
            snapshot.map = this.map;
            snapshot.courseMap = this.courseMap;
            snapshot.courseLowerColors = this.courseLowerColors;
            snapshot.bitmap = this.bitmap;
            snapshot.dimmedBitmap = this.dimmedBitmap;
            snapshot.lowerPurpleMapLayer = this.lowerPurpleMapLayer;
            snapshot.mapIntensity = this.mapIntensity;
            snapshot.drawing = drawing;
            snapshot.isHighQuality = this.antialiased;
            snapshot.mapAntiAlias = drawing.IsAntiAliased && snapshot.isHighQuality;
            snapshot.courseAntiAlias = drawing.IsAntiAliased;    // the course has smooth edges in each quality
            snapshot.scalesImagesSmoothly = drawing.ScalesImagesSmoothly && snapshot.isHighQuality;
            snapshot.overprintMode = drawing.HasBlendModes ? this.overprintMode : OverprintMode.None;
            snapshot.courseOverprintMode = drawing.HasBlendModes ? OverprintMode.Darken : OverprintMode.None;
            snapshot.mapColorIdentification = this.mapColorIdentification;
            snapshot.paletteStack = GetPaletteStack(snapshot);
            return snapshot;
        }

        // Whether the map and the course are drawn in four layers rather than two: the course has a place in the background
        // map (PlaceOfCourse), between whose two parts its lower palette colors go. Without, MapAboveCourse and CourseUpper
        // draw nothing.
        public bool HasLayersAboveCourse
        {
            get { return TakeDrawSnapshot(drawing).paletteStack.PlaceOfCourse != null; }
        }

        // The palette stack that the map display draws: one order of the palette colors of the background map, with the
        // templates of the background map that are maps, and of the course map, with what they draw beside the stack in its
        // places. The map display makes it once from the maps and from the settings, and makes it again when they change.
        public PaletteStack PaletteStack
        {
            get { return TakeDrawSnapshot(drawing).paletteStack.Stack; }
        }

        // The place of the course: the palette color of the background map that the course's lower palette colors are
        // immediately above, in upper/lower purple blending. It is the first palette color of the background map whose
        // OCAD id is LowerPurpleMapLayer, and null when the event puts the whole course on top: without upper/lower purple
        // blending, when the background map is no OCAD or Mapper map, or when it has no palette color of that OCAD id.
        public SymColor PlaceOfCourse
        {
            get { return TakeDrawSnapshot(drawing).paletteStack.PlaceOfCourse; }
        }

        // The slice of the palette stack that a layer of the map display draws.
        // layer: the layer.
        public PaletteStackSlice GetSlice(MapDisplayLayer layer)
        {
            return TakeDrawSnapshot(drawing).paletteStack.Slices[(int)layer];
        }

        // Create the options that every layer of the map and course is drawn with. Area patterns are drawn element by
        // element, each area drawing its own, and dashed lines dash by dash, when AreaPatternsAndDashesAsSeparateShapes
        // says so; otherwise area patterns are drawn with pattern brushes
        // for a target whose brushes are vectors, which draw them, hatchings among them, as well as drawing each element
        // does, and in less; and for the map view and the images with pattern bitmaps, unless zoomed in far with
        // anti-aliasing.
        // grTarget: the target drawn onto.
        // minResolution: the smallest distance worth drawing, in map coordinates.
        // snapshot: the fields the drawing draws from. The rendering mode Colorants shows the colorants of its palette stack
        // unless they are hidden. The palette color order takes the hidden ones out of the finished drawing
        // (TakeOutHiddenDisplayColorants).
        private RenderOptions CreateRenderOptions(IGraphicsTarget grTarget, float minResolution, DrawSnapshot snapshot)
        {
            RenderOptions renderOptions = new RenderOptions();
            renderOptions.minResolution = minResolution;

            if (AreaPatternsAndDashesAsSeparateShapes)
                renderOptions.usePatternBitmaps = false;
            else if (GraphicsUtil.PatternBrushesAreVectors(grTarget))
                renderOptions.usePatternBitmaps = true;
            else if (snapshot.drawing.Target != DrawingTarget.Raster)
                renderOptions.usePatternBitmaps = false;   // the bitmaps of the patterns are too coarse for a printer.
            else if (snapshot.isHighQuality && minResolution < 0.007F)  // use pattern bitmaps unless high quality and zoomed in very far
                renderOptions.usePatternBitmaps = false;
            else
                renderOptions.usePatternBitmaps = true;

            // Drawn as separate shapes, each area draws its own patterns, as a reader that cannot fill an area with a
            // pattern is then given a clip of one outline for each, and the encoding writes each run of dashes dash by dash
            // (S-7, TransparencyGroup.PatternsWithEachArea).
            renderOptions.patternsWithEachArea = AreaPatternsAndDashesAsSeparateShapes;
            renderOptions.useUnionForm = UseUnionForm;

            renderOptions.showSymbolBounds = showBounds;
            renderOptions.renderTemplates = RenderTemplateOption.MapAndTemplates;
            renderOptions.overprintMode = snapshot.overprintMode;
            renderOptions.renderingMode = snapshot.drawing.RenderingMode;
            renderOptions.inkSource = GetInks(snapshot).Source;
            renderOptions.colorantSeparationReceiver = ColorantSeparationReceiver;
            if (renderOptions.renderingMode == RenderingMode.Colorants && hiddenColorants.Count > 0)
                renderOptions.visibleColorants = GetColorants(snapshot.paletteStack.Stack).Union(GetInks(snapshot).Plates).Except(hiddenColorants).ToList();
            return renderOptions;
        }

        // Draw one layer of the map and course, with the options of the drawing it belongs to: the slice of the palette
        // stack that the layer is. Each map of the stack is drawn with its settings (MakePaletteStack). A bitmap or a PDF as
        // the background map is drawn beside the palette stack, at the bottom of the first layer. An end product without the
        // base map has only the layers of the course.
        // grTarget: the target to draw onto.
        // layer: the layer to draw.
        // snapshot: the fields the drawing draws from, read once for all of its layers, with the palette stack.
        // visRect: the area of the map to draw, in map coordinates.
        // renderOptions: the options the drawing draws its layers with.
        // throwOnCancel: called now and then to throw if drawing is to stop, or null.
        private void DrawLayer(IGraphicsTarget grTarget, MapDisplayLayer layer, DrawSnapshot snapshot, RectangleF visRect, RenderOptions renderOptions, Action throwOnCancel)
        {
            KeptPaletteStack paletteStack = snapshot.paletteStack;
            PaletteStackSlice slice = paletteStack.Slices[(int)layer];
            if (!snapshot.drawing.Presentation.HasBaseMap && (layer == MapDisplayLayer.MapBelowCourse || layer == MapDisplayLayer.MapAboveCourse))
                return;

            switch (layer) {
            case MapDisplayLayer.MapBelowCourse:
                // bitmap can be null briefly while SetMapFile is switching maps.
                if ((snapshot.mapType == MapType.Bitmap || snapshot.mapType == MapType.PDF) && snapshot.bitmap != null) {
                    grTarget.PushAntiAliasing(snapshot.mapAntiAlias);       // don't anti-alias on printer
                    ColorantComposition.DrawBeside(grTarget, renderOptions, null, null,
                                              (target, cancel) => DrawBitmapMap(target, snapshot));
                    grTarget.PopAntiAliasing();
                }

                DrawSlice(grTarget, paletteStack, slice, paletteStack.Map, true, visRect, renderOptions, throwOnCancel);
                break;

            case MapDisplayLayer.MapAboveCourse:
                DrawSlice(grTarget, paletteStack, slice, paletteStack.Map, true, visRect, renderOptions, throwOnCancel);
                break;

            case MapDisplayLayer.CourseLower:
            case MapDisplayLayer.CourseUpper:
                // The course is drawn without the cancellation.
                DrawSlice(grTarget, paletteStack, slice, paletteStack.CourseMap, false, visRect, renderOptions, null);
                break;
            }
        }

        // Draw a slice of the palette stack, whose entries are of one map of the stack and of its templates, while the map is
        // locked: the background map is written, so that one drawing at a time draws it and loads its templates, and the
        // course map is read.
        // grTarget: the target to draw onto.
        // paletteStack: the palette stack.
        // slice: the slice.
        // map: the map of the entries of the slice, which is no template, or null when the slice has no entries.
        // write: whether the drawing writes the map, rather than reads it.
        // visRect: the area of the map to draw, in map coordinates.
        // renderOptions: the options of the drawing.
        // throwOnCancel: called now and then to throw if drawing is to stop, or null.
        private static void DrawSlice(IGraphicsTarget grTarget, KeptPaletteStack paletteStack, PaletteStackSlice slice, Map map, bool write, RectangleF visRect,
                                      RenderOptions renderOptions, Action throwOnCancel)
        {
            if (slice.Count == 0 || map == null)
                return;

            using (write ? (IDisposable)map.Write() : map.Read())
                paletteStack.Stack.Draw(grTarget, slice, visRect, renderOptions, throwOnCancel);
        }

        // Get the palette stack of a drawing: the stack that the map display keeps, when it was made from the maps and the
        // settings of the drawing, and otherwise a stack made from them, which the map display then keeps. Several drawings
        // can make stacks at the same time; each draws with the stack of its own snapshot.
        // snapshot: the fields the drawing draws from.
        private KeptPaletteStack GetPaletteStack(DrawSnapshot snapshot)
        {
            KeptPaletteStack kept = keptPaletteStack;
            if (kept == null || !kept.IsMadeFrom(snapshot)) {
                kept = MakePaletteStack(snapshot);
                keptPaletteStack = kept;
            }

            return kept;
        }

        // Make the palette stack of a drawing from its maps and settings. Into the palette order of the background map
        // (Map.AllColors), with the templates of the background map that are maps as blocks below or above its palette
        // colors, the drawing adds the course map: in upper/lower purple blending (LowerPurpleMapLayer), the lower palette
        // colors of the course, which the course layout gave as it rendered the course map, immediately above the place of
        // the course (PlaceOfCourse), and the other palette colors of the course on top. Without a place of the course, all
        // the palette colors of the course are on top. Each part keeps the palette order of its map. The stack reads no OCAD
        // id: the place of the course is resolved here, from LowerPurpleMapLayer, to a palette color of the background map.
        // The layers of the map display are the slices of the stack: the background map up to the place of the course, with
        // the templates below its palette colors and its image layer; the course's lower palette colors, with the image layer
        // of the course map; the rest of the background map, with its layout layer and the templates above its palette
        // colors; and the rest of the course, with the layout layer of the course map. Without a place of the course, the
        // first is the whole background map and the second the whole course map, and the other two are empty.
        // The background map is drawn with the intensity of the map display, its antialiasing and its overprint mode, and so
        // are its templates; the course map is drawn antialiased unless the target has sharp edges, and blends its
        // overprint colors with Darken in each overprint mode. A drawing without blend modes blends neither
        // (PresentationDrawing.HasBlendModes).
        // snapshot: the fields the drawing draws from.
        private static KeptPaletteStack MakePaletteStack(DrawSnapshot snapshot)
        {
            PaletteStack.Builder builder = new PaletteStack.Builder();
            PaletteStackSlice[] slices = new PaletteStackSlice[4];
            int end = 0;

            // The background map up to the place of the course.
            Map map = (snapshot.mapType == MapType.OCAD) ? snapshot.map : null;
            PaletteStackMap background = null;
            List<SymColor> backgroundColors = null;
            SymColor placeOfCourse = null;
            int placeIndex = -1;
            if (map != null) {
                background = new PaletteStackMap(map, new PaletteStackMapSettings(snapshot.mapIntensity, snapshot.mapAntiAlias, snapshot.overprintMode));
                using (map.Write()) {
                    backgroundColors = new List<SymColor>(map.AllColors);
                    if (snapshot.lowerPurpleMapLayer != null) {
                        placeIndex = backgroundColors.FindIndex(color => color.OcadId == snapshot.lowerPurpleMapLayer.Value);
                        if (placeIndex >= 0)
                            placeOfCourse = backgroundColors[placeIndex];
                    }

                    if (placeOfCourse != null)
                        slices[(int)MapDisplayLayer.MapBelowCourse] = builder.AddPart(background, true, backgroundColors.GetRange(0, placeIndex + 1), false);
                    else
                        slices[(int)MapDisplayLayer.MapBelowCourse] = builder.AddPart(background, true, backgroundColors, true);
                }
                end = slices[(int)MapDisplayLayer.MapBelowCourse].End;
            }
            else {
                slices[(int)MapDisplayLayer.MapBelowCourse] = new PaletteStackSlice(end, end);
            }

            // The course's lower palette colors: the lower palette colors of the course map, which the course layout gave as
            // it rendered it, in its palette order; or the whole course map.
            Map courseMap = snapshot.courseMap;
            PaletteStackMap course = null;
            List<SymColor> courseColors = null;
            HashSet<SymColor> lowerColors = new HashSet<SymColor>();
            if (courseMap != null) {
                course = new PaletteStackMap(courseMap, new PaletteStackMapSettings(null, snapshot.courseAntiAlias, snapshot.courseOverprintMode));
                if (snapshot.courseLowerColors != null) {
                    foreach (SymColor color in snapshot.courseLowerColors) {
                        if (color.ContainingMap == courseMap)
                            lowerColors.Add(color);
                    }
                }

                using (courseMap.Read()) {
                    courseColors = new List<SymColor>(courseMap.AllColors);
                    if (placeOfCourse != null)
                        slices[(int)MapDisplayLayer.CourseLower] = builder.AddPart(course, true, courseColors.Where(color => lowerColors.Contains(color)), false);
                    else
                        slices[(int)MapDisplayLayer.CourseLower] = builder.AddPart(course, true, courseColors, true);
                }
                end = slices[(int)MapDisplayLayer.CourseLower].End;
            }
            else {
                slices[(int)MapDisplayLayer.CourseLower] = new PaletteStackSlice(end, end);
            }

            // The rest of the background map above the place of the course, and the rest of the course on top.
            if (placeOfCourse != null) {
                using (map.Write())
                    slices[(int)MapDisplayLayer.MapAboveCourse] = builder.AddPart(background, false, backgroundColors.GetRange(placeIndex + 1, backgroundColors.Count - placeIndex - 1), true);
                end = slices[(int)MapDisplayLayer.MapAboveCourse].End;

                if (courseMap != null) {
                    using (courseMap.Read())
                        slices[(int)MapDisplayLayer.CourseUpper] = builder.AddPart(course, false, courseColors.Where(color => !lowerColors.Contains(color)), true);
                    end = slices[(int)MapDisplayLayer.CourseUpper].End;
                }
                else {
                    slices[(int)MapDisplayLayer.CourseUpper] = new PaletteStackSlice(end, end);
                }
            }
            else {
                slices[(int)MapDisplayLayer.MapAboveCourse] = new PaletteStackSlice(end, end);
                slices[(int)MapDisplayLayer.CourseUpper] = new PaletteStackSlice(end, end);
            }

            return new KeptPaletteStack(snapshot, builder.ToStack(), placeOfCourse, slices);
        }

        // The palette stack of a drawing, with the maps and the settings that it was made from, the place of the course and
        // the slices of the stack that the layers of the map display are.
        private sealed class KeptPaletteStack
        {
            // What the stack was made from.
            private readonly MapType mapType;
            public readonly Map Map;
            public readonly Map CourseMap;
            private readonly IReadOnlyList<SymColor> courseLowerColors;
            private readonly int? lowerPurpleMapLayer;
            private readonly float mapIntensity;
            private readonly bool mapAntiAlias;
            private readonly bool courseAntiAlias;
            private readonly OverprintMode overprintMode;
            private readonly OverprintMode courseOverprintMode;
            private readonly Lazy<IReadOnlyDictionary<SymColor, InkUse>> usesOfPaletteColors;

            // The stack, the place of the course in it, or null, and the slice of each layer, by MapDisplayLayer.
            public readonly PaletteStack Stack;
            public readonly SymColor PlaceOfCourse;
            public readonly PaletteStackSlice[] Slices;

            // Keep a palette stack.
            // snapshot: the fields that the stack was made from.
            // stack: the stack.
            // placeOfCourse: the place of the course, or null.
            // slices: the slice of each layer, by MapDisplayLayer.
            public KeptPaletteStack(DrawSnapshot snapshot, PaletteStack stack, SymColor placeOfCourse, PaletteStackSlice[] slices)
            {
                mapType = snapshot.mapType;
                Map = snapshot.map;
                CourseMap = snapshot.courseMap;
                courseLowerColors = snapshot.courseLowerColors;
                lowerPurpleMapLayer = snapshot.lowerPurpleMapLayer;
                mapIntensity = snapshot.mapIntensity;
                mapAntiAlias = snapshot.mapAntiAlias;
                courseAntiAlias = snapshot.courseAntiAlias;
                overprintMode = snapshot.overprintMode;
                courseOverprintMode = snapshot.courseOverprintMode;
                Stack = stack;
                PlaceOfCourse = placeOfCourse;
                Slices = slices;
                usesOfPaletteColors = new Lazy<IReadOnlyDictionary<SymColor, InkUse>>(() => stack.FindInkUses(null), LazyThreadSafetyMode.PublicationOnly);
            }

            // The palette colors of the stack, each with what it draws in the visible symbols of its map. The first read finds them from
            // the maps. A thread that holds a map waits for no other thread here.
            public IReadOnlyDictionary<SymColor, InkUse> UsesOfPaletteColors
            {
                get { return usesOfPaletteColors.Value; }
            }

            // Whether the stack was made from the maps and the settings of a drawing.
            // snapshot: the fields the drawing draws from.
            public bool IsMadeFrom(DrawSnapshot snapshot)
            {
                return mapType == snapshot.mapType && Map == snapshot.map && CourseMap == snapshot.courseMap && courseLowerColors == snapshot.courseLowerColors &&
                       lowerPurpleMapLayer == snapshot.lowerPurpleMapLayer && mapIntensity == snapshot.mapIntensity && mapAntiAlias == snapshot.mapAntiAlias &&
                       courseAntiAlias == snapshot.courseAntiAlias && overprintMode == snapshot.overprintMode && courseOverprintMode == snapshot.courseOverprintMode;
            }
        }

        // The inks of a drawing, with the palette stack, the answers and the end product that they were made from.
        private sealed class KeptInks
        {
            private readonly KeptPaletteStack paletteStack;
            private readonly MapColorIdentification mapColorIdentification;
            private readonly PresentationDrawing drawing;
            private readonly bool hasImageAsMap;
            private readonly Lazy<IReadOnlyList<Colorant>> plates;

            // snapshot: the fields the drawing draws from.
            public KeptInks(DrawSnapshot snapshot)
            {
                paletteStack = snapshot.paletteStack;
                mapColorIdentification = snapshot.mapColorIdentification;
                drawing = snapshot.drawing;
                hasImageAsMap = snapshot.bitmap != null;
                Source = drawing.GetInkSource(GetMapColorAnswers(snapshot), () => paletteStack.UsesOfPaletteColors);
                plates = new Lazy<IReadOnlyList<Colorant>>(() => FindPlates(null), LazyThreadSafetyMode.PublicationOnly);
            }

            // The source of the inks.
            public IInkSource Source { get; }

            // The plates that print the drawing (MapDisplay.Plates).
            public IReadOnlyList<Colorant> Plates
            {
                get { return plates.Value; }
            }

            // Whether the inks were made from the maps, the answers and the end product of a drawing.
            // snapshot: the fields the drawing draws from.
            public bool AreMadeFrom(DrawSnapshot snapshot)
            {
                return paletteStack == snapshot.paletteStack && mapColorIdentification.Equals(snapshot.mapColorIdentification) && drawing == snapshot.drawing && hasImageAsMap == (snapshot.bitmap != null);
            }

            // Find the plates that print the drawing or an area of it (MapDisplay.FindPlates).
            // area: the area, in the coordinates of the map, or null for the drawing.
            public IReadOnlyList<Colorant> FindPlates(RectangleF? area)
            {
                bool IsDrawn(Map map) => drawing.Presentation.HasBaseMap || map == paletteStack.CourseMap;

                IReadOnlyDictionary<SymColor, InkUse> uses = (area != null) ? paletteStack.Stack.FindInkUses(area) : paletteStack.UsesOfPaletteColors;
                HashSet<Colorant> colorants = uses.Where(color => color.Value != InkUse.None && IsDrawn(color.Key.ContainingMap)).SelectMany(color => Source.GetInk(color.Key).Components)
                    .Where(component => component.Factor > 0).Select(component => component.Colorant).ToHashSet();
                if (paletteStack.Stack.HasImages(area, IsDrawn) || (hasImageAsMap && drawing.Presentation.HasBaseMap))
                    colorants.UnionWith(Colorant.ProcessColorants);
                return SortPlates(colorants, drawing, paletteStack.Stack);
            }
        }

        // Draw a gray outline to show the print area.
        private void DrawPrintAreaOutline(IGraphicsTarget grTargetCourses, RectangleF visRect)
        {
            RectangleF? printArea = this.printArea; // Snapshot in case it changes on another thread while we are drawing.

            grTargetCourses.PushAntiAliasing(false);

            if (printArea.HasValue && !printArea.Value.Contains(visRect)) {
                object printAreaOutline = new object();

                grTargetCourses.CreateSolidBrush(printAreaOutline, RgbColor.FromRgba(0, 0, 0, 0.12F));
                if (printArea.Value.Top > visRect.Top) {
                    RectangleF draw = RectangleF.FromLTRB(visRect.Left, visRect.Top, visRect.Right, printArea.Value.Top);
                    grTargetCourses.FillRectangle(printAreaOutline, draw);
                }
                if (printArea.Value.Bottom < visRect.Bottom) {
                    RectangleF draw = RectangleF.FromLTRB(visRect.Left, printArea.Value.Bottom, visRect.Right, visRect.Bottom);
                    grTargetCourses.FillRectangle(printAreaOutline, draw);
                }
                if (printArea.Value.Left > visRect.Left) {
                    RectangleF draw = RectangleF.FromLTRB(visRect.Left, printArea.Value.Top, printArea.Value.Left, printArea.Value.Bottom);
                    grTargetCourses.FillRectangle(printAreaOutline, draw);
                }
                if (printArea.Value.Right < visRect.Right) {
                    RectangleF draw = RectangleF.FromLTRB(printArea.Value.Right, printArea.Value.Top, visRect.Right, printArea.Value.Bottom);
                    grTargetCourses.FillRectangle(printAreaOutline, draw);
                }
            }

            grTargetCourses.PopAntiAliasing();
        }

        public event MapDisplayChanged Changed;

        // Raise the changed event.
        private void RaiseChanged()
        {
            if (Changed != null)
                Changed();
        }
    }
}
