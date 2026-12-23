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
using System.Diagnostics;
using System.Drawing;
using System.Linq;

namespace PurplePen.MapModel
{
    using PurplePen.Graphics2D;

    // Which layer is this in. Only the "Normal" layer has a color and so forth. The
    // Layout layer is above all normal layers, and the Image layer is below.
    public enum SymLayer
    {
        Layout, Normal, Image
    }

    // How a palette color composites over the palette colors below it: the blend modes that OCAD knows.
    // OpenOrienteering Mapper has no blend modes.
    public enum ColorBlendMode
    {
        Normal, Darken, Multiply
    }

    public class SymColor
    {
        // For OCAD and PDF purposes, we save the CMYK instead of the RGB.
        private SymLayer layer;
        private CmykColor cmykColor;        // The shares of the ink of the CMYK process colorants of laser printing.
        private bool overprint;
        private string name;
        private Map map;
		private short ocadId;
        private readonly Dictionary<ColoringTechnique, Ink> inks = new Dictionary<ColoringTechnique, Ink>();   // The inks, by their coloring technique.

        // The sources of the derived inks: the coloring technique of the ink from which the ink of each is derived.
        private readonly Dictionary<ColoringTechnique, ColoringTechnique> inkSources = new Dictionary<ColoringTechnique, ColoringTechnique>();
        private Colorant spotColorant;      // The spot colorant that this palette color is as such, or null.
        private SymColor inksOf;            // The palette color of another map whose inks this one takes, or null.
        private float opacity = 1;
        private ColorBlendMode blendMode = ColorBlendMode.Normal;
        private bool knockout;

        public string Name { get { return name; } set {this.name = value; }}
        public Map ContainingMap { get { return map; }}

        public SymColor(SymLayer layer)
        {
            this.layer = layer;
        }

        // Make a color of the normal layer, with no spot definition. Its CMYK value is its ink of the CMYK process
        // colorants of laser printing, from which its ink of the display is derived.
        public SymColor(string name, short ocadId, float cyan, float magenta, float yellow, float black, bool overprint)
            : this(SymLayer.Normal)
        {
            this.name = name;
            this.ocadId = ocadId;
            KeepCmykValueAsInk(cyan, magenta, yellow, black);
            inkSources.Add(ColoringTechnique.Display, ColoringTechnique.LaserPrinting);
            this.overprint = overprint;
        }

        public SymLayer Layer
        {
            get { return layer; }
        }

        // Does this SymColor denote a special layer -- either the layout layer or the image layer?
        public bool IsSpecialLayer
        {
            get { return (layer != SymLayer.Normal); }
        }

        // The RawColorValue property returns the raw color map, untransformed by the containing map.
        public CmykColor RawColorValue { 
            get {
                Debug.Assert(!IsSpecialLayer);
                return cmykColor;
            } 
        }

        // The color value with which the palette color draws as one color, in the palette color order: its CMYK value, with
        // its ink of the display, which a display shows (GetColorValue).
        public CmykColor ColorValue { 
            get { return GetColorValue(ColoringTechnique.Display); }
        }

        // The color value with which a drawing with the inks of a coloring technique draws the palette color as one color,
        // possibly transformed by the containing map. It is the CMYK value, beside which a display shows the ink of the
        // display in place of a conversion (DisplayInkColor), unless the technique is laser printing, or the map has a color
        // matrix, which transforms the CMYK value.
        // coloringTechnique: the coloring technique of the drawing.
        public CmykColor GetColorValue(ColoringTechnique coloringTechnique)
        {
            if (map != null && map.ColorMatrix != null)
                return map.TransformColor(RawColorValue);

            return (coloringTechnique == ColoringTechnique.LaserPrinting) ? RawColorValue : new DisplayInkColor(RawColorValue, GetDisplayInk());
        }

        // The ink of the display of this palette color, given or derived. A derived one has the RGB value that OpenOrienteering
        // Mapper derives. From the ink of laser printing, it is that of the CMYK value (ColorConverter.CmykToRgb). From the
        // ink of plate printing, it is the product of the tints of the spot colorants.
        public Ink GetDisplayInk()
        {
            ColoringTechnique? source = GetInkSource(ColoringTechnique.Display);
            if (source == null)
                return GetInk(ColoringTechnique.Display);
            if (source == ColoringTechnique.LaserPrinting)
                return Ink.FromRgb(name ?? "", cmykColor.Red, cmykColor.Green, cmykColor.Blue);

            float MultiplyTints(Colorant colorantOfDisplay) => GetInk(ColoringTechnique.PlatePrinting).Components
                .Aggregate(1F, (light, component) => light * (1 - component.Factor * (1 - GetDisplayInkOf(component.Colorant).ShareOf(colorantOfDisplay))));
            return Ink.FromRgb(name ?? "", MultiplyTints(Colorant.Red), MultiplyTints(Colorant.Green), MultiplyTints(Colorant.Blue));
        }

        // The ink of the display that shows a spot colorant at full tone: that of the palette color of the map that is the
        // colorant as such, unless it is derived from the colorant itself, and else the RGB value of the appearance of the
        // colorant.
        // spotColorant: the spot colorant.
        private Ink GetDisplayInkOf(Colorant spotColorant)
        {
            SymColor asSuch = map?.AllColors.FirstOrDefault(color => color.SpotColorant == spotColorant && color.GetInkSource(ColoringTechnique.Display) != ColoringTechnique.PlatePrinting);
            return asSuch?.GetDisplayInk() ?? Ink.FromRgb(spotColorant.Name, spotColorant.Appearance.Red, spotColorant.Appearance.Green, spotColorant.Appearance.Blue);
        }

        public object GetBrushKey(IGraphicsTarget g)
        {
            if (!g.HasBrush(this))
                g.CreateSolidBrush(this, ColorValue);
            return this;
        }

		public short OcadId {
			get { return ocadId; }
			set { 
				Debug.Assert(map == null, "Cannot change color after being attached to a map");
				ocadId = value;
			}
		}

		// Copies everything but the containing map from another color.
		public SymColor CopyFrom(SymColor other) {
            this.layer = other.layer;
            this.cmykColor = other.cmykColor;
            this.overprint = other.overprint;
			this.name = other.name;
			this.ocadId = other.ocadId;
            this.inks.Clear();
            foreach (KeyValuePair<ColoringTechnique, Ink> pair in other.inks)
                this.inks.Add(pair.Key, pair.Value);
            this.inkSources.Clear();
            foreach (KeyValuePair<ColoringTechnique, ColoringTechnique> pair in other.inkSources)
                this.inkSources.Add(pair.Key, pair.Value);
            this.spotColorant = other.spotColorant;
            this.inksOf = other.inksOf;
            this.opacity = other.opacity;
            this.blendMode = other.blendMode;
            this.knockout = other.knockout;
            return this;
		}

        // Update internal values. Only for use by Map.ChangeColorAtIndex
        internal void Update(string name, short ocadId, float cyan, float magenta, float yellow, float black, bool overprint)
        {
			this.name = name;
			this.ocadId = ocadId;
            this.overprint = overprint;
            KeepCmykValueAsInk(cyan, magenta, yellow, black);
        }

        public void FreeGdiObjects()
        {
        }

        internal void SetMap(Map newMap)
        {
            if (map != null && newMap != null && map != newMap)
                throw new MapUsageException("Color can't be added to a map; it is already part of another map.");
            map = newMap;
        }

        public void SetCMYK(float cyan, float magenta, float yellow, float black)
        {
			Debug.Assert(map == null, "Cannot change color after being attached to a map");

            Debug.Assert(!IsSpecialLayer);
            KeepCmykValueAsInk(cyan, magenta, yellow, black);
        }

        // Keep a CMYK value as the ink of the CMYK process colorants of laser printing of this palette color, named as
        // the palette color. A value outside the range from 0 to 1 is bounded to it, as a share of an ink is.
        private void KeepCmykValueAsInk(float cyan, float magenta, float yellow, float black)
        {
            KeepInk(Ink.FromCmyk(name ?? "", cyan, magenta, yellow, black));
        }

        // Keep a given ink in place of the ink of its coloring technique.
        // ink: the ink. The shares of an ink of laser printing are the CMYK value of the palette color.
        private void KeepInk(Ink ink)
        {
            inks[ink.ColoringTechnique] = ink;
            inkSources.Remove(ink.ColoringTechnique);
            if (ink.ColoringTechnique == ColoringTechnique.LaserPrinting)
                cmykColor = CmykColor.FromCmyk(ink.ShareOf(Colorant.Cyan), ink.ShareOf(Colorant.Magenta), ink.ShareOf(Colorant.Yellow),
                                               ink.ShareOf(Colorant.Black));
        }

		public void GetCMYK(out float cyan, out float magenta, out float yellow, out float black) {
			cyan = cmykColor.Cyan;
			magenta = cmykColor.Magenta;
			yellow = cmykColor.Yellow;
            black = cmykColor.Black;
		}

		public void SetRGB(float red, float green, float blue) {
			Debug.Assert(map == null, "Cannot change color after being attached to a map");

            Debug.Assert(!IsSpecialLayer);
            float cyan, magenta, yellow, black;
            ColorConverter.RgbToCmyk(red, green, blue, out cyan, out magenta, out yellow, out black);

			SetCMYK(cyan, magenta, yellow, black);

#if DEBUG
            Color color = ColorConverter.ToColor(RawColorValue);
			Debug.Assert(color.R == (int)Math.Round(red * 255.0));
			Debug.Assert(color.G == (int)Math.Round(green * 255.0));
			Debug.Assert(color.B == (int)Math.Round(blue * 255.0));
#endif
		}

        public CmykColor CmykColor
        {
            get
            {
                Debug.Assert(!IsSpecialLayer);
                return cmykColor;
            }
        }

        public bool OverPrint
        {
            get { return overprint; }
            set
            {
                Debug.Assert(map == null, "Cannot change overprint after being attached to a map");
                overprint = value;
            }
        }

        // The opacity of this palette color, from 0 (transparent) to 1 (opaque). It applies once to all that the
        // palette color covers, and not to each shape of it. It is apart from the CMYK value and its alpha, and from
        // the overprint flag. Pass 2 applies it to the transparency group of the palette color (TransparencyGroup), and
        // the old drawing code does not apply it.
        public float Opacity
        {
            get { return opacity; }
            set
            {
                Debug.Assert(map == null, "Cannot change opacity after being attached to a map");
                Debug.Assert(!IsSpecialLayer);
                if (!(value >= 0 && value <= 1))
                    throw new ArgumentOutOfRangeException("value", value, "The opacity of a color is from 0 to 1.");
                opacity = value;
            }
        }

        // Bound an opacity that a file gives to the range from 0 to 1. A value that is not a number is 1, as a missing
        // value is.
        public static float BoundOpacity(float opacity)
        {
            if (float.IsNaN(opacity))
                return 1;
            else
                return Math.Min(Math.Max(opacity, 0), 1);
        }

        // How this palette color composites over the palette colors below it. It is apart from the overprint flag.
        // Pass 2 applies it to the transparency group of the palette color in the overprint mode ByPaletteColor
        // (OverprintMode), and the old drawing code does not apply it.
        public ColorBlendMode BlendMode
        {
            get { return blendMode; }
            set
            {
                Debug.Assert(map == null, "Cannot change the blend mode after being attached to a map");
                Debug.Assert(!IsSpecialLayer);
                blendMode = value;
            }
        }

        // Whether this palette color erases the colorants below it that it has no component for, as the knockout of a
        // color of OpenOrienteering Mapper erases them in its colorant separations. Without it, such a colorant is left
        // as it is. The rendering mode Colorants applies it (RenderingMode.Colorants). It is apart from the overprint
        // flag: the Mapper import gives it to a palette color with a spot definition whose knockout is on, and OCAD has
        // no such flag.
        public bool Knockout
        {
            get { return knockout; }
            set
            {
                Debug.Assert(map == null, "Cannot change the knockout after being attached to a map");
                Debug.Assert(!IsSpecialLayer);
                knockout = value;
            }
        }

        // The position of the palette color in the color table of its map, counting from 0 at the bottom. The records of the
        // vector files give it, and the drawn palette colors refer to it.
        public int PositionInColorTable
        {
            get
            {
                int position = 0;
                foreach (SymColor other in map.AllColors) {
                    if (other == this)
                        return position;
                    ++position;
                }
                throw new InvalidOperationException("The palette color is not in the color table of its map.");
            }
        }

        // The ink of a coloring technique of this palette color, or null when it has none of the technique. A palette
        // color of the normal layer has an ink of the CMYK process colorants of laser printing, whose shares are its
        // CMYK value (CmykColor), and a palette color with a spot definition has an ink of the spot colorants of plate
        // printing. A user of the colorants of the palette color takes the ink of the coloring technique of its target.
        // An ink of the display that is derived is null here, as the palette color keeps only its source (GetInkSource,
        // GetDisplayInk). A special layer has no inks.
        // coloringTechnique: the coloring technique of the ink.
        public Ink GetInk(ColoringTechnique coloringTechnique)
        {
            Ink ink;
            return inks.TryGetValue(coloringTechnique, out ink) ? ink : null;
        }

        // The coloring technique of the ink of this palette color from which its ink of a coloring technique is derived, or
        // null when that ink is given, or when the palette color has none.
        // coloringTechnique: the coloring technique of the ink.
        public ColoringTechnique? GetInkSource(ColoringTechnique coloringTechnique)
        {
            ColoringTechnique source;
            return inkSources.TryGetValue(coloringTechnique, out source) ? source : (ColoringTechnique?)null;
        }

        // Give this palette color an ink in place of its ink of the same coloring technique. The ink is then given, and not
        // derived.
        // ink: the ink. The shares of an ink of laser printing are the CMYK value of the palette color.
        public void SetInk(Ink ink)
        {
            Debug.Assert(map == null, "Cannot change colorants after being attached to a map");
            Debug.Assert(!IsSpecialLayer);
            if (ink == null)
                throw new ArgumentNullException(nameof(ink));

            KeepInk(ink);
            if (ink.ColoringTechnique == ColoringTechnique.PlatePrinting)
                spotColorant = null;
        }

        // Derive the ink of a coloring technique from another ink of this palette color. An ink of the display loses its
        // shares, which its source gives (GetDisplayInk). Another ink keeps the shares that it has.
        // coloringTechnique: the coloring technique of the derived ink.
        // source: the coloring technique of the ink from which it is derived. An ink of the base colors of the IOF is no
        //   source, as it does not tell with which values the color is printed.
        public void DeriveInk(ColoringTechnique coloringTechnique, ColoringTechnique source)
        {
            Debug.Assert(map == null, "Cannot change colorants after being attached to a map");
            if (source == ColoringTechnique.IofBaseColors)
                throw new ArgumentException("No ink is derived from an ink of the base colors of the IOF.", nameof(source));
            if (GetInk(source) == null && GetInkSource(source) == null)
                throw new InvalidOperationException(string.Format("The palette color '{0}' has no ink of the coloring technique {1}, from which another is derived.", name, source));
            for (ColoringTechnique? current = source; current != null; current = GetInkSource(current.Value)) {
                if (current == coloringTechnique)
                    throw new ArgumentException("An ink is not derived from itself.", nameof(source));
            }

            if (coloringTechnique == ColoringTechnique.Display)
                inks.Remove(coloringTechnique);
            else if (!inks.ContainsKey(coloringTechnique))
                throw new InvalidOperationException(string.Format("The palette color '{0}' has no ink of the coloring technique {1}, whose shares it keeps.", name, coloringTechnique));
            inkSources[coloringTechnique] = source;
        }

        // The inks of this palette color, one of each coloring technique that it has, in the order of the coloring
        // techniques (Ink.ColoringTechniques), without a derived ink of the display (GetDisplayInk).
        public IEnumerable<Ink> Inks
        {
            get
            {
                foreach (ColoringTechnique coloringTechnique in Ink.ColoringTechniques) {
                    Ink ink;
                    if (inks.TryGetValue(coloringTechnique, out ink))
                        yield return ink;
                }
            }
        }

        // Does this palette color have a spot definition, its ink of the spot colorants of plate printing: is it a spot
        // colorant as such, or made of spot colorants?
        public bool HasSpotDefinition
        {
            get { return inks.ContainsKey(ColoringTechnique.PlatePrinting); }
        }

        // The palette color of another map whose inks this palette color takes, as the purple of the courses takes those of
        // the purple of the map that it comes from (CourseLayout.SetLayerInks), or null. A depth reduction method that an
        // event gives to that palette color applies to this one too (DepthReductionMethods.ForMap).
        public SymColor InksOf
        {
            get { return inksOf; }
        }

        // Record the palette color of another map whose inks this palette color takes.
        // color: the palette color, or null for none.
        public void SetInksOf(SymColor color)
        {
            Debug.Assert(map == null, "Cannot change colorants after being attached to a map");
            inksOf = color;
        }

        // Give the ink of a coloring technique of this palette color a depth reduction method, which applies to the whole
        // mixture of the ink (Ink.WithDepthReductionMethod). A reader of a file that keeps the methods of the inks gives
        // them here.
        // coloringTechnique: the coloring technique of the ink, which the palette color has.
        // method: the method, or null for none.
        public void SetDepthReductionMethod(ColoringTechnique coloringTechnique, DepthReductionMethod method)
        {
            Debug.Assert(map == null, "Cannot change colorants after being attached to a map");
            Ink ink;
            if (!inks.TryGetValue(coloringTechnique, out ink))
                throw new InvalidOperationException(string.Format("The palette color '{0}' has no ink of the coloring technique {1}.", name, coloringTechnique));
            inks[coloringTechnique] = ink.WithDepthReductionMethod(method);
        }

        // The spot colorant that this palette color is as such, at full tone, or null if it is not one.
        public Colorant SpotColorant
        {
            get { return spotColorant; }
        }

        // Makes this palette color the given spot colorant as such, at full tone: its ink of the spot colorants of
        // plate printing is the colorant alone, at the share 1. Null leaves it without a spot definition.
        public void SetSpotColorant(Colorant colorant)
        {
            Debug.Assert(map == null, "Cannot change colorants after being attached to a map");
            Debug.Assert(!IsSpecialLayer);
            if (colorant != null && !colorant.IsSpotColorant)
                throw new ArgumentException("A spot definition is made of spot colorants.", "colorant");

            SetInkOfSpotColorants((colorant != null) ? new InkComponent[] { new InkComponent(colorant, 1) } : null);
            spotColorant = colorant;
        }

        // Makes this palette color a composition of the given components of spot colorants: its ink of the spot
        // colorants of plate printing. A colorant that is in the list more than once keeps its first factor. Null or an
        // empty list leaves the palette color without a spot definition.
        public void SetSpotComposition(IEnumerable<InkComponent> components)
        {
            Debug.Assert(map == null, "Cannot change colorants after being attached to a map");
            Debug.Assert(!IsSpecialLayer);

            List<InkComponent> distinctComponents = new List<InkComponent>();
            if (components != null) {
                foreach (InkComponent component in components) {
                    if (component.Colorant == null || !component.Colorant.IsSpotColorant)
                        throw new ArgumentException("A spot definition is made of spot colorants.", "components");
                    if (!distinctComponents.Exists(existing => existing.Colorant == component.Colorant))
                        distinctComponents.Add(component);
                }
            }

            SetInkOfSpotColorants(distinctComponents);
            spotColorant = null;
        }

        // Keep the components of spot colorants as the ink of the spot colorants of plate printing of this palette
        // color, named as the palette color, or keep no such ink when there are none. Without it, an ink of laser printing
        // that was derived from it is given, and an ink of the display that was derived from it is derived from that of
        // laser printing.
        // components: the components, each colorant once, or null.
        private void SetInkOfSpotColorants(IReadOnlyCollection<InkComponent> components)
        {
            if (components != null && components.Count > 0) {
                KeepInk(new Ink(name ?? "", ColoringTechnique.PlatePrinting, components));
                return;
            }

            inks.Remove(ColoringTechnique.PlatePrinting);
            bool isSourceOfDisplayInk = GetInkSource(ColoringTechnique.Display) == ColoringTechnique.PlatePrinting;
            if (isSourceOfDisplayInk || GetInkSource(ColoringTechnique.LaserPrinting) == ColoringTechnique.PlatePrinting)
                inkSources.Remove(ColoringTechnique.LaserPrinting);
            if (isSourceOfDisplayInk)
                inkSources[ColoringTechnique.Display] = ColoringTechnique.LaserPrinting;
        }

        public override string ToString()
        {
            return Name;
        }
    }
}
