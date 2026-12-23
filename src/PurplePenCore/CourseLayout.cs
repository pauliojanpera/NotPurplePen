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
using System.IO;
using System.Drawing;

using PurplePen.MapModel;
using PurplePen.Graphics2D;
using System.Diagnostics;

namespace PurplePen
{
    public enum CourseLayer
    {
        // The lower the integer, they are on top. E.g., MainCourse is layered above AllControls.
        All = -1,                        // For filtering to all layers
        MainCourse = 0,                 // The main course in regular purple
        Descriptions,                // The descriptions in black
        OtherCourse1,                // Another course, up to 10.
        OtherCourseMax = OtherCourse1 + CourseLayout.EXTRACOURSECOUNT - 1,
        AllControls,                  // The All Controls layer
        AllVariations,                // The All Variations layer in topology when viewing one variation.
        InvisibleObjects,             // For invisible objects (e.g., the TopologyDropTargets)
        Count
    }

    // A CourseLayout should how a course is laid out on the screen. It primarily
    // encapsulates a list of CourseObj objects, as well as a color.
    public class CourseLayout: IEnumerable<CourseObj>
    {
        List<CourseObj> objects = new List<CourseObj>();

        public const int LAYERCOUNT = (int) CourseLayer.Count;
        public const int EXTRACOURSECOUNT = 10;

        public const short WHITEOUT_COLOR_OCADID = 44;

        short[] ocadColorId = new short[LAYERCOUNT];
        string[] colorName = new string[LAYERCOUNT];
        float[] colorC = new float[LAYERCOUNT];
        float[] colorM = new float[LAYERCOUNT];
        float[] colorY = new float[LAYERCOUNT];
        float[] colorK = new float[LAYERCOUNT];
        bool[] colorOverprint = new bool[LAYERCOUNT];

        // Similar, but for the "lower" version of the layer. This is used when doing upper/lower purple style blending.
        short[] lower_ocadColorId = new short[LAYERCOUNT];
        string[] lower_colorName = new string[LAYERCOUNT];
        float[] lower_colorC = new float[LAYERCOUNT];
        float[] lower_colorM = new float[LAYERCOUNT];
        float[] lower_colorY = new float[LAYERCOUNT];
        float[] lower_colorK = new float[LAYERCOUNT];
        bool[] lower_colorOverprint = new bool[LAYERCOUNT];

        // The IOF color that the color of a layer and its lower color are, or null (SetCourseColors).
        IofColor[] iofColors = new IofColor[LAYERCOUNT];

        // The palette color of another map whose ink of the spot colorants of plate printing the color of a layer, and the
        // lower color, take, or null (SetLayerInks).
        SymColor[] inksOf = new SymColor[LAYERCOUNT];
        SymColor[] lower_inksOf = new SymColor[LAYERCOUNT];


        public static readonly object KeyWhiteOut = "WhiteOutKey";   // key to get the "white out" symdef.
        public static readonly object KeyLayout = "LayoutKey";   // key to get the "layout" symdef.

        // Set the color of a particular layer. Layer 0 is black, layer 1 is the primary course, layer 2 all other controls, 
        // and layers 3 and above for other courses.
        public void SetLayerColor(CourseLayer layer, short ocadColorId, string colorName, float colorC, float colorM, float colorY, float colorK, bool overprint)
        {
            this.ocadColorId[(int) layer] = ocadColorId;
            this.colorName[(int) layer] = colorName;
            this.colorC[(int) layer] = colorC;
            this.colorM[(int) layer] = colorM;
            this.colorY[(int) layer] = colorY;
            this.colorK[(int) layer] = colorK;
            this.colorOverprint[(int)layer] = overprint;
        }

        public void SetLowerLayerColor(CourseLayer layer, short ocadColorId, string colorName, float colorC, float colorM, float colorY, float colorK, bool overprint)
        {
            this.lower_ocadColorId[(int)layer] = ocadColorId;
            this.lower_colorName[(int)layer] = colorName;
            this.lower_colorC[(int)layer] = colorC;
            this.lower_colorM[(int)layer] = colorM;
            this.lower_colorY[(int)layer] = colorY;
            this.lower_colorK[(int)layer] = colorK;
            this.lower_colorOverprint[(int)layer] = overprint;
        }


        // Set the colors of a course on a map: the black of the descriptions, and the purple of the main course, also as its lower
        // color. They are the black and the purple of the IOF, whatever the CMYK value of the purple is.
        // purpleOcadId, purpleC, purpleM, purpleY, purpleK, purpleOverprint: the purple.
        public void SetCourseColors(short purpleOcadId, float purpleC, float purpleM, float purpleY, float purpleK, bool purpleOverprint)
        {
            SetLayerColor(CourseLayer.Descriptions, NormalCourseAppearance.blackColorOcadId, NormalCourseAppearance.blackColorName,
                          NormalCourseAppearance.blackColorC, NormalCourseAppearance.blackColorM, NormalCourseAppearance.blackColorY, NormalCourseAppearance.blackColorK, false);
            SetLayerColor(CourseLayer.MainCourse, purpleOcadId, NormalCourseAppearance.courseColorName, purpleC, purpleM, purpleY, purpleK, purpleOverprint);
            SetLowerLayerColor(CourseLayer.MainCourse, NormalCourseAppearance.lowerPurpleOcadId, NormalCourseAppearance.lowerPurpleColorName, purpleC, purpleM, purpleY, purpleK, purpleOverprint);
            iofColors[(int)CourseLayer.Descriptions] = IofColor.Black;
            iofColors[(int)CourseLayer.MainCourse] = IofColor.Purple;
        }

        // Give the color of a layer, and its lower color, the ink of the spot colorants of plate printing of a palette
        // color of another map, its spot definition, as the purple of the courses takes that of the purple of the map that
        // it comes from (FindPurple.SetPurpleInks). The course map then has the same spot colorants as the other map, and
        // in the palette stack its color is those colorants. The CMYK value of the layer stays its ink of the CMYK process
        // colorants of laser printing, which is the color C of the palette color.
        // layer: the layer.
        // inksOf: the palette color, or null for the ink of the CMYK value of the layer alone.
        public void SetLayerInks(CourseLayer layer, SymColor inksOf)
        {
            this.inksOf[(int)layer] = inksOf;
            this.lower_inksOf[(int)layer] = inksOf;
        }

        // Index to get a course objects.
        public CourseObj this[int i] {
            get {
                return objects[i];
            }
        }

        // Get count of objects.
        public int Count
        {
            get { return objects.Count; }
        }

        // Enumerate the objects in the course.
        public IEnumerator<CourseObj> GetEnumerator()
        {
            return objects.GetEnumerator();
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
        {
            return ((System.Collections.IEnumerable) objects).GetEnumerator();
        }

        // Add a bunch of course objects to this layout.
        public void AddCourseObject(CourseObj newObject)
        {
            objects.Add(newObject);
        }

        // Render a course onto a map.
        public Map RenderToMap(MapRenderOptions mapRenderOptions)
        {
            IReadOnlyList<SymColor> lowerColors;
            return RenderToMap(mapRenderOptions, out lowerColors);
        }

        // Render a course onto a map, and give the lower palette colors of the course map: the palette colors of the layers
        // that have a lower color (SetLowerLayerColor), in which their course objects draw the parts that go below the
        // white-out (CourseObj.AddToMap). In upper/lower purple blending, the palette stack of a map display places them
        // above a palette color of the background map, and the other palette colors of the course map on top (MapDisplay).
        // mapRenderOptions: the options of the course map.
        // lowerColors: the lower palette colors of the course map, in its palette order.
        public Map RenderToMap(MapRenderOptions mapRenderOptions, out IReadOnlyList<SymColor> lowerColors)
        {
            // Create the map to render into.
            Map map = new Map(Services.TextMetricsProvider, null, Services.PathGeometry);
            lowerColors = new SymColor[0];
            if (Count == 0)
                return map;

            SymColor[] colors = new SymColor[LAYERCOUNT];
            SymColor[] lower_colors = new SymColor[LAYERCOUNT];

            using (map.Write()) {
                // Create dictionary for holding Symdef state
                Dictionary<object, SymDef> dict = new Dictionary<object, SymDef>();
                Dictionary<SpecialColor, SymColor> customColors = new Dictionary<SpecialColor, SymColor>();

                if (mapRenderOptions.LowerColorsBelowWhiteOut) {
                    // Create the colors for the "lower" colors, that go below the white-out layer.
                    for (int layerIndex = LAYERCOUNT - 1; layerIndex >= 0; --layerIndex) {
                        if (lower_colorName[layerIndex] != null) {
                            // Create the symColor for rendering.
                            lower_colors[layerIndex] = AddLayerColor(map, lower_colorName[layerIndex], lower_ocadColorId[layerIndex],
                                                              lower_colorC[layerIndex], lower_colorM[layerIndex], lower_colorY[layerIndex], lower_colorK[layerIndex], lower_colorOverprint[layerIndex],
                                                              lower_inksOf[layerIndex], iofColors[layerIndex]);
                        }
                    }
                }

                // Create white color and white-out symdef.
                SymColor white = map.AddColor(CreateCourseColor("White", WHITEOUT_COLOR_OCADID, 0, 0, 0, 0, false, IofColor.White));
                AreaSymDef whiteArea = new AreaSymDef("White out", "890", white, null);
                whiteArea.ToolboxImage = CoreMapUtil.CreateToolboxIcon(ImageResources.WhiteOut_OcadToolbox);
                map.AddSymdef(whiteArea);
                dict[KeyWhiteOut] = whiteArea;

                // Create layout symdef.
                ImageSymDef layoutSymDef = new ImageSymDef(SymLayer.Layout);
                map.AddSymdef(layoutSymDef);
                dict[KeyLayout] = layoutSymDef;

                // Create colors for the special colors.
                short customColorId = 61;
                foreach (CourseObj courseObject in this) {
                    if (courseObject.CustomColor != null && courseObject.CustomColor.Kind == SpecialColor.ColorKind.Custom) {
                        if (!customColors.ContainsKey(courseObject.CustomColor)) {
                            CmykColor cmyk = courseObject.CustomColor.CustomColor;
                            customColors.Add(courseObject.CustomColor, map.AddColor(CreateCourseColor(string.Format("Color {0}", customColorId), customColorId,
                                                                                                      cmyk.Cyan, cmyk.Magenta, cmyk.Yellow, cmyk.Black,
                                                                                                      courseObject.CustomColor.Overprint)));
                            ++customColorId;
                        }
                    }
                }

                // Create colors for the regular colors in the correct order (lower on top).
                for (int layerIndex = LAYERCOUNT-1; layerIndex >= 0; --layerIndex) {
                    if (!mapRenderOptions.LowerColorsBelowWhiteOut && lower_colorName[layerIndex] != null) {
                        // Create the lower symColor for rendering.
                        lower_colors[layerIndex] = AddLayerColor(map, lower_colorName[layerIndex], lower_ocadColorId[layerIndex],
                                                          lower_colorC[layerIndex], lower_colorM[layerIndex], lower_colorY[layerIndex], lower_colorK[layerIndex], lower_colorOverprint[layerIndex],
                                                          lower_inksOf[layerIndex], iofColors[layerIndex]);
                    }

                    if (colorName[layerIndex] != null) {
                        // Create the symColor for rendering.
                        colors[layerIndex] = AddLayerColor(map, colorName[layerIndex], ocadColorId[layerIndex],
                                                          colorC[layerIndex], colorM[layerIndex], colorY[layerIndex], colorK[layerIndex], colorOverprint[layerIndex],
                                                          inksOf[layerIndex], iofColors[layerIndex]);
                    }
                }

                foreach (CourseObj courseObject in this) {
                    int layerIndex = (int) courseObject.layer;

                    if (courseObject.CustomColor != null && courseObject.CustomColor.Kind == SpecialColor.ColorKind.Black) {
                        layerIndex = (int)CourseLayer.Descriptions; 
                    }

                    SymColor color = colors[layerIndex];
                    SymColor lower_color;

                    if (lower_colors[layerIndex] != null)
                        lower_color = lower_colors[layerIndex];
                    else
                        lower_color = color;  // Just use the regular color if a "lower" color wasn't defined.

                    if (courseObject.CustomColor != null && courseObject.CustomColor.Kind == SpecialColor.ColorKind.Custom)
                        color = customColors[courseObject.CustomColor];

                    // The symbols of a course object get their keys from its key and their index among its symbols
                    // (Map.PrefixSymbolKeys), so a course map that is made again gives the same symbol keys to the
                    // same course objects. A course object without a key gives its symbols keys from the counter.
                    CourseObjKey key = courseObject.Key;
                    if (key != null) {
                        using (map.PrefixSymbolKeys(key.Text))
                            courseObject.AddToMap(map, color, lower_color, mapRenderOptions, dict);
                    }
                    else {
                        courseObject.AddToMap(map, color, lower_color, mapRenderOptions, dict);
                    }
                }

                // The lower palette colors, in palette order.
                List<SymColor> lowerColorsOfMap = new List<SymColor>();
                foreach (SymColor mapColor in map.AllColors) {
                    if (Array.IndexOf(lower_colors, mapColor) >= 0)
                        lowerColorsOfMap.Add(mapColor);
                }
                lowerColors = lowerColorsOfMap;
            }

            return map;
        }

        // Find a course object from a point, and a "pixelsize" that says how big one pixel is.
        // If no course object is hit, then we return null. 
        // The layerFilter, if >= 0, limits the objects consider to those in the given layer.
        // The filter, if non-null, is an additional filter (return true to consider)
        public CourseObj HitTest(PointF point, float pixelSize, CourseLayer layerFilter, Predicate<CourseObj> filter)
        {
            return HitTestCollection(this, point, pixelSize, layerFilter, filter);
        }

        // Check a point against a set of course objects. 
        // The layerFilter, if >= 0, limits the objects consider to those in the given layer.
        // The filter, if non-null, is an additional filter (return true to consider)
        public static CourseObj HitTestCollection(IEnumerable<CourseObj> courseObjects, PointF point, float pixelSize, CourseLayer layerFilter, Predicate<CourseObj> filter)
        {
            // We need to hit within 3 pixels of an object to select it.
            double distanceLimit = pixelSize * 3;
            double bestDistance = distanceLimit;
            int bestPriority = -1;
            CourseObj bestObject = null;

            foreach (CourseObj courseObject in courseObjects) {
                if (layerFilter >= 0 && courseObject.layer != layerFilter)
                    continue;
                if (filter != null && !filter(courseObject))
                    continue;

                double dist = courseObject.DistanceFromPoint(point);
                int priority = courseObject.SelectionPriority();
                if (dist < distanceLimit) {
                    // Could be selected. Check if other object is better.
                    if (priority > bestPriority || (priority == bestPriority && dist < bestDistance)) {
                        bestDistance = dist;
                        bestObject = courseObject;
                        bestPriority = priority;
                    }
                }
            }

            return bestObject;
        }

        public RectangleF BoundingRect()
        {
            bool first = true;
            RectangleF rect = new Rectangle();

            foreach (CourseObj courseObject in this) {
                if (first)
                    rect = courseObject.GetHighlightBounds();
                else
                    rect = RectangleF.Union(rect, courseObject.GetHighlightBounds());

                first = false;
            }

            return rect;
        }

        // Dump all the course objects to a text writer
        public void Dump(TextWriter writer)
        {
            writer.WriteLine();
            foreach (CourseObj courseObject in this) {
                writer.WriteLine(courseObject);
            }
        }

        // Determine if two course layouts are equal. Important because is can prevent expensive redraws of the course.
        public override bool Equals(object obj)
        {
            if (obj == null || !(obj is CourseLayout))
                return false;

            if ((object) this == obj)
                return true;              // identical objects are equal.

            CourseLayout other = (CourseLayout)obj;

            for (int i = 0; i < LAYERCOUNT; i++) {
                if (other.colorC[i] != colorC[i] || other.colorK[i] != colorK[i] || other.colorM[i] != colorM[i] || other.colorY[i] != colorY[i] || other.colorOverprint[i] != colorOverprint[i])
                    return false;
                if (other.ocadColorId[i] != ocadColorId[i] || other.colorName[i] != colorName[i])
                    return false;
                if (other.inksOf[i] != inksOf[i] || other.lower_inksOf[i] != lower_inksOf[i])
                    return false;
                if (!object.Equals(other.iofColors[i], iofColors[i]))
                    return false;
            }

            List<CourseObj> otherList = other.objects;

            if (otherList.Count != objects.Count)
                return false;

            for (int i = 0; i < objects.Count; ++i) {
                if (!(objects[i].Equals(otherList[i])))
                    return false;
            }

            return true;
        }

        // Make a palette color of a course map: a color of a CMYK value that overprints, or that has the knockout when
        // it does not overprint (SymColor.Knockout). So in the rendering mode Colorants, a palette color of the course
        // that does not overprint erases the colorants of the maps below it that it has no component for, as it covers
        // them in the rendering mode PaletteColorOrder.
        // name, ocadId, cyan, magenta, yellow, black, overprint: the color.
        // iofColor: the IOF color that it is, whose IOF ink the color gets, or null.
        internal static SymColor CreateCourseColor(string name, short ocadId, float cyan, float magenta, float yellow, float black, bool overprint, IofColor iofColor = null)
        {
            SymColor color = new SymColor(name, ocadId, cyan, magenta, yellow, black, overprint);
            color.Knockout = !overprint;
            if (iofColor is not null)
                color.SetInk(iofColor.Ink);
            return color;
        }

        // Add the palette color of a layer to a course map: a color of a CMYK value, with the spot definition of a
        // palette color of another map, its ink of the spot colorants of plate printing, when the layer takes it
        // (SetLayerInks). The course map gets the spot colorants of the ink that it does not have. The color records the
        // palette color whose inks it takes (SymColor.InksOf).
        // map: the course map.
        // name, ocadId, cyan, magenta, yellow, black, overprint: the color of the layer.
        // inksOf: the palette color whose spot definition the color takes, or null.
        // iofColor: the IOF color that it is, or null.
        static SymColor AddLayerColor(Map map, string name, short ocadId, float cyan, float magenta, float yellow, float black, bool overprint, SymColor inksOf, IofColor iofColor)
        {
            SymColor color = CreateCourseColor(name, ocadId, cyan, magenta, yellow, black, overprint, iofColor);
            color.SetInksOf(inksOf);
            Ink inkOfSpotColorants = (inksOf != null) ? inksOf.GetInk(ColoringTechnique.PlatePrinting) : null;
            if (inkOfSpotColorants != null) {
                foreach (InkComponent component in inkOfSpotColorants.Components) {
                    if (!System.Linq.Enumerable.Contains(map.AllColorants, component.Colorant))
                        map.AddSpotColorant(component.Colorant);
                }
                if (inksOf.SpotColorant != null)
                    color.SetSpotColorant(inksOf.SpotColorant);
                else
                    color.SetSpotComposition(inkOfSpotColorants.Components);
            }
            return map.AddColor(color);
        }

        // override object.GetHashCode
        public override int GetHashCode()
        {
            Debug.Fail("Shouldn't call GetHashCode on this class");
            return 1;
        }

        public class MapRenderOptions
        {
            // If true, images are rendered as templates instead of to the layout layer. Compatible with exporting to OCAD 6-10.
            public bool RenderImagesAsTemplates = false;

            // If true, the lower colors are rendered below the white-out layer (how things should be for upper/lower purple blending mode.
            // If false, the lower colors are rendered immediately below their upper counterparts (and above the white-out layer).
            public bool LowerColorsBelowWhiteOut = false;
        }
    }
}
