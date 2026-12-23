using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Drawing;
using System.Linq;

namespace PurplePen.MapModel
{
    using PurplePen.Graphics2D;

    // A coloring technique: a way to produce the colors, which gives the colorants that its inks use. A palette color
    // keeps one ink of each coloring technique (SymColor.GetInk), and a user of its colorants takes the ink of the
    // coloring technique of its target.
    public enum ColoringTechnique
    {
        LaserPrinting,   // The ideal laser printer: its inks are made of the process colorants C, M, Y and K.
        PlatePrinting,   // Plate printing: its inks are made of the spot inks of its plates, and of the process colorants, which
                         // plate printing that uses them prints from plates too.
        Display,         // The display: its inks are made of the additive colorants R, G and B.
        IofBaseColors,   // The base colors of the IOF (Colorant.IofBaseColors): its inks tell which IOF color a color is.
    }

    // An ink: a printing ink, or the color of a display, approximated with the colorants of its coloring technique as a
    // mixture of them, each with its share (InkComponent). An ink of the CMYK process colorants of laser printing has a
    // share of each of the four process colorants, which are its CMYK appearance, an ink of the display has a share of
    // each of red, green and blue, and an ink of plate printing has the colorants of its plates: the spot definition of a palette
    // color has only spot colorants, and the inks of a drawing can have process colorants beside them. An ink of the base colors of
    // the IOF is the ink of an IOF color (IofColor.Ink). An ink does not change after it is made, so that palette colors can share
    // it. Its identity is the object: two inks with the same name and the same shares are two inks.
    public sealed class Ink
    {
        // The coloring techniques, in the order of their values.
        public static readonly ReadOnlyCollection<ColoringTechnique> ColoringTechniques =
            Array.AsReadOnly((ColoringTechnique[])Enum.GetValues(typeof(ColoringTechnique)));

        private readonly string name;
        private readonly ColoringTechnique coloringTechnique;
        private readonly ReadOnlyCollection<InkComponent> components;
        private readonly DepthReductionMethod depthReductionMethod;
        private readonly Lazy<CmykColor> ownAppearance;     // The CMYK appearance that was given to the ink, or null.

        // Make an ink.
        // name: the name of the ink.
        // coloringTechnique: the coloring technique of the ink, which gives the colorants that it can have.
        // components: the colorants of the ink, each with its share, each colorant once. An ink of the CMYK process
        //   colorants of laser printing has each of the four process colorants, and an ink of the display each of red,
        //   green and blue.
        public Ink(string name, ColoringTechnique coloringTechnique, IEnumerable<InkComponent> components)
            : this(name, coloringTechnique, components, null)
        {
        }

        // Make an ink with a depth reduction method, which applies to the whole mixture.
        // name: the name of the ink.
        // coloringTechnique: the coloring technique of the ink, which gives the colorants that it can have.
        // components: the colorants of the ink, each with its share, each colorant once. An ink of the CMYK process
        //   colorants of laser printing has each of the four process colorants, and an ink of the display each of red,
        //   green and blue.
        // depthReductionMethod: the depth reduction method of the ink, or null for none.
        public Ink(string name, ColoringTechnique coloringTechnique, IEnumerable<InkComponent> components, DepthReductionMethod depthReductionMethod)
            : this(name, coloringTechnique, components, depthReductionMethod, null)
        {
        }

        // Make an ink of plate printing with a CMYK appearance of its own.
        // name: the name of the ink.
        // components: the colorants of the ink, each with its share, each colorant once.
        // getAppearance: gives the CMYK value that shows the ink on a device without its colorants. The first user of the appearance
        //   calls it.
        public Ink(string name, IEnumerable<InkComponent> components, Func<CmykColor> getAppearance)
            : this(name, ColoringTechnique.PlatePrinting, components, null, new Lazy<CmykColor>(getAppearance))
        {
        }

        private Ink(string name, ColoringTechnique coloringTechnique, IEnumerable<InkComponent> components, DepthReductionMethod depthReductionMethod, Lazy<CmykColor> ownAppearance)
        {
            if (name == null)
                throw new ArgumentNullException(nameof(name));
            if (components == null)
                throw new ArgumentNullException(nameof(components));

            List<InkComponent> list = new List<InkComponent>();
            foreach (InkComponent component in components) {
                if (component.Colorant == null)
                    throw new ArgumentException("An ink component has a colorant.", nameof(components));
                if (component.Colorant.ColoringTechnique != coloringTechnique && !(coloringTechnique == ColoringTechnique.PlatePrinting && component.Colorant.IsProcessColorant))
                    throw new ArgumentException(string.Format("Colorant '{0}' is not a colorant of the coloring technique {1}.", component.Colorant.Name, coloringTechnique), nameof(components));
                if (list.Exists(existing => existing.Colorant == component.Colorant))
                    throw new ArgumentException(string.Format("Colorant '{0}' is in the ink more than once.", component.Colorant.Name), nameof(components));
                list.Add(component);
            }
            if (coloringTechnique == ColoringTechnique.LaserPrinting && list.Count != Colorant.ProcessColorants.Count)
                throw new ArgumentException("An ink of the CMYK process colorants of laser printing has each of the four process colorants.", nameof(components));
            if (coloringTechnique == ColoringTechnique.Display && list.Count != Colorant.DisplayColorants.Count)
                throw new ArgumentException("An ink of the display has each of the colorants red, green and blue.", nameof(components));

            this.name = name;
            this.coloringTechnique = coloringTechnique;
            this.components = list.AsReadOnly();
            this.depthReductionMethod = depthReductionMethod;
            this.ownAppearance = ownAppearance;
        }

        // Make the ink of the CMYK process colorants of laser printing whose shares are a CMYK value. A value outside
        // the range from 0 to 1 is bounded to it (InkComponent.BoundFactor).
        // name: the name of the ink.
        // cyan, magenta, yellow, black: the shares of the process colorants.
        public static Ink FromCmyk(string name, float cyan, float magenta, float yellow, float black)
        {
            return new Ink(name, ColoringTechnique.LaserPrinting, ComponentsOfCmyk(cyan, magenta, yellow, black));
        }

        // The components of the process colorants whose shares are a CMYK value, in the order cyan, magenta, yellow,
        // black. A value outside the range from 0 to 1 is bounded to it (InkComponent.BoundFactor).
        // cyan, magenta, yellow, black: the shares of the process colorants.
        public static IReadOnlyList<InkComponent> ComponentsOfCmyk(float cyan, float magenta, float yellow, float black)
        {
            return Array.AsReadOnly(new InkComponent[] {
                new InkComponent(Colorant.Cyan, InkComponent.BoundFactor(cyan)), new InkComponent(Colorant.Magenta, InkComponent.BoundFactor(magenta)),
                new InkComponent(Colorant.Yellow, InkComponent.BoundFactor(yellow)), new InkComponent(Colorant.Black, InkComponent.BoundFactor(black)) });
        }

        // Make the ink of the display whose shares are an RGB value. A value outside the range from 0 to 1 is bounded to it
        // (InkComponent.BoundFactor).
        // name: the name of the ink.
        // red, green, blue: the shares of the colorants of the display.
        public static Ink FromRgb(string name, float red, float green, float blue)
        {
            return new Ink(name, ColoringTechnique.Display, new InkComponent[] {
                new InkComponent(Colorant.Red, InkComponent.BoundFactor(red)), new InkComponent(Colorant.Green, InkComponent.BoundFactor(green)),
                new InkComponent(Colorant.Blue, InkComponent.BoundFactor(blue)) });
        }

        // Make the ink of the display whose shares are an RGB value.
        // name: the name of the ink.
        // rgbColor: the RGB value.
        public static Ink FromRgb(string name, RgbColor rgbColor)
        {
            return FromRgb(name, rgbColor.Red, rgbColor.Green, rgbColor.Blue);
        }

        public string Name
        {
            get { return name; }
        }

        // The coloring technique of the ink, which gives the colorants that it uses.
        public ColoringTechnique ColoringTechnique
        {
            get { return coloringTechnique; }
        }

        // The colorants of the ink, each with its share. A colorant that is not in the list is not a component of the
        // ink, which is not the same as a component with the share 0.
        public IReadOnlyList<InkComponent> Components
        {
            get { return components; }
        }

        // The depth reduction method of the ink, which applies to the whole mixture, or null when it has none: then each of
        // its colorants is reduced with the method of the colorant (DepthReductionMethod.SelectMethods).
        public DepthReductionMethod DepthReductionMethod
        {
            get { return depthReductionMethod; }
        }

        // The ink with the same name, coloring technique and shares as this one, and a depth reduction method. It is an
        // ink of its own.
        // method: the depth reduction method, or null for none.
        public Ink WithDepthReductionMethod(DepthReductionMethod method)
        {
            return new Ink(name, coloringTechnique, components, method, ownAppearance);
        }

        // The CMYK value that shows an ink of plate printing on a device without its colorants, when the ink has one of its own, or null
        // when the appearances of its colorants give it (Colorant.GetAppearance).
        public CmykColor OwnAppearance
        {
            get { return ownAppearance?.Value; }
        }

        // The share of a colorant in the ink, or 0 when the colorant is not a component of the ink.
        // colorant: the colorant.
        public float ShareOf(Colorant colorant)
        {
            foreach (InkComponent component in components) {
                if (component.Colorant == colorant)
                    return component.Factor;
            }
            return 0;
        }

        // The ink as one color: the RGB value of an ink of the display, or the CMYK value of an ink of laser printing. It is null for
        // an ink of another coloring technique, whose colorants only a drawing in the rendering mode Colorants shows.
        public PaintColor ToPaintColor()
        {
            switch (coloringTechnique) {
                case ColoringTechnique.Display:
                    return RgbColor.FromRgb(ShareOf(Colorant.Red), ShareOf(Colorant.Green), ShareOf(Colorant.Blue));
                case ColoringTechnique.LaserPrinting:
                    return CmykColor.FromCmyk(ShareOf(Colorant.Cyan), ShareOf(Colorant.Magenta), ShareOf(Colorant.Yellow), ShareOf(Colorant.Black));
                default:
                    return null;
            }
        }

        // The color in which a display shows the ink on the paper, without an opacity: the color of an ink that is one color, or that of
        // the colorants of plate printing on each other (OverprintColors).
        // colorConverter: the color conversion of the drawing.
        public Color ToDisplayColor(IColorConverter colorConverter)
        {
            return ToPaintColor()?.ToDisplayColor(colorConverter)
                ?? OverprintColors.Create(components.Select(component => component.Colorant).ToList(), colorConverter).GetColor(components.Select(component => InkComponent.ToByte(component.Factor)).ToArray());
        }

        public override string ToString()
        {
            return name;
        }
    }

    // The share of one colorant in an ink: the colorant, and the factor of its full tone, from 0 to 1. A component with
    // the factor 0 erases the colorant where the ink is drawn. A colorant that is not a component of an ink is left as
    // it is.
    public struct InkComponent : IEquatable<InkComponent>
    {
        public readonly Colorant Colorant;
        public readonly float Factor;

        public InkComponent(Colorant colorant, float factor)
        {
            if (colorant == null)
                throw new ArgumentNullException("colorant");
            if (!(factor >= 0 && factor <= 1))
                throw new ArgumentOutOfRangeException("factor", factor, "The factor of an ink component is from 0 to 1.");

            Colorant = colorant;
            Factor = factor;
        }

        // Bound a factor that a file gives to the range from 0 to 1. A value that is not a number is 0.
        public static float BoundFactor(float factor)
        {
            if (float.IsNaN(factor))
                return 0;
            else
                return Math.Min(Math.Max(factor, 0), 1);
        }

        // A share from 0 to 1 as a byte, as a colorant separation has it. A value outside the range is bounded to it.
        public static byte ToByte(float share)
        {
            return (byte)Math.Round(255 * BoundFactor(share));
        }

        public bool Equals(InkComponent other)
        {
            return Colorant == other.Colorant && Factor == other.Factor;
        }

        public override bool Equals(object obj)
        {
            return obj is InkComponent && Equals((InkComponent) obj);
        }

        public override int GetHashCode()
        {
            return (Colorant == null ? 0 : Colorant.GetHashCode()) ^ Factor.GetHashCode();
        }

        public override string ToString()
        {
            return string.Format("{0} {1}", Colorant, Factor);
        }
    }
}
