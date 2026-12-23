using System;
using System.Collections.Generic;
using System.Linq;

namespace PurplePen
{
    using PurplePen.Graphics2D;
    using PurplePen.MapModel;

    // What a map display draws an end product into.
    public enum DrawingTarget
    {
        Raster,             // The map view, a preview or an image file. Its edges are smooth.
        PrinterRaster,      // The raster of a printer, whose resolution is high enough for sharp edges.
        PdfFile,
        SvgFile,
        Separations         // The colorant separations whose depth the four-color route reduces (FourColorRoute).
    }

    // The drawing of an end product into a target. The map view and each export prepare their map display with it
    // (MapDisplay.Drawing), so an export draws what the map view shows. It does not change after it is made, and two are equal when
    // they draw alike, whatever the names of their end products are.
    public sealed record PresentationDrawing
    {
        // presentation: the end product.
        // target: what the map display draws into.
        // screenedView: the bits that a target device gets, for a map view of an end product whose dots NotPurplePen makes, or null.
        public PresentationDrawing(MapPresentation presentation, DrawingTarget target, ScreenedView screenedView = null)
        {
            Presentation = presentation;
            Target = target;
            ScreenedView = screenedView;
        }

        public MapPresentation Presentation { get; }
        public DrawingTarget Target { get; }
        public ScreenedView ScreenedView { get; }

        // The palette colors of an end product in RGB are drawn as one color each, and those of a print by its colorants. A vector
        // file has the CMYK values as they are, one color each, and its reader composes them by the process colorants.
        public RenderingMode RenderingMode
        {
            get {
                bool isOneColorEach = Presentation.Colorants == PresentationColorants.Rgb || (Presentation.Colorants == PresentationColorants.Cmyk && IsVectorFile);
                return isOneColorEach ? RenderingMode.PaletteColorOrder : RenderingMode.Colorants;
            }
        }

        // The source of the inks of the palette colors.
        // answers: the answers of the event for the palette colors of its maps, which tell the IOF colors.
        // findUsesOfPaletteColors: finds the palette colors that the drawing can draw, each with what it draws in the symbols of its map.
        public IInkSource GetInkSource(MapColorAnswers answers, Func<IReadOnlyDictionary<SymColor, InkUse>> findUsesOfPaletteColors)
        {
            if (Presentation.HasIofPrintingInks)
                return new InksOfPlates(answers, findUsesOfPaletteColors());
            if (Presentation.MapColors == PresentationMapColors.IofColors)
                return new InksOfShades(Presentation, answers);
            if (Presentation.Medium == PresentationMedium.Display)
                return InksOfMaps.Display;
            return (Presentation.Colorants == PresentationColorants.SpotColors) ? InksOfMaps.PlatePrinting : InksOfMaps.LaserPrinting;
        }

        // Do the palette colors have blend modes (OverprintMode)? On the plates of the printing inks of the IOF, a palette color sets the
        // shares of its colorants, and leaves or erases the others, as in a print.
        public bool HasBlendModes
        {
            get { return !Presentation.HasIofPrintingInks; }
        }

        // The conversion of a CMYK value, and of the colorants of a print on each other, to the color in which a display shows the end
        // product. Beside the shades of the IOF colors, a CMYK value has its color on the paper on a display too.
        public IColorConverter ColorConverter
        {
            get {
                if (Presentation.HasIofPrintingInks)
                    return IofPrintingInkConverter.Instance;
                bool isAsOnDisplay = Presentation.Medium == PresentationMedium.Display && Presentation.MapColors == PresentationMapColors.NumbersOfMap;
                return isAsOnDisplay ? DisplayColorConverter.Instance : PaperColorConverter.Instance;
            }
        }

        // Are the edges of the shapes smooth?
        public bool IsAntiAliased
        {
            get { return Target == DrawingTarget.Raster || Target == DrawingTarget.SvgFile; }
        }

        // Is an image that is the background map scaled smoothly?
        public bool ScalesImagesSmoothly
        {
            get { return Target != DrawingTarget.PrinterRaster && Target != DrawingTarget.PdfFile; }
        }

        private bool IsVectorFile
        {
            get { return Target == DrawingTarget.PdfFile || Target == DrawingTarget.SvgFile; }
        }

        // Does the drawing have a colorant, so that it changes when the colorant is hidden (MapDisplay.HiddenColorants)?
        // colorant: the colorant.
        public bool HasColorant(Colorant colorant)
        {
            if (ScreenedView != null)
                return ScreenedView.TargetDevice.Colorants.Contains(colorant);

            switch (Presentation.Colorants) {
                case PresentationColorants.Rgb:
                    return colorant.ColoringTechnique == ColoringTechnique.Display;
                case PresentationColorants.Cmyk:
                    return colorant.IsProcessColorant;
                default:
                    return colorant.IsProcessColorant || colorant.IsSpotColorant;
            }
        }

        public bool Equals(PresentationDrawing other)
        {
            return other != null && WithoutName(Presentation) == WithoutName(other.Presentation) && Target == other.Target && Equals(ScreenedView, other.ScreenedView);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(WithoutName(Presentation), Target, ScreenedView);
        }

        private static MapPresentation WithoutName(MapPresentation presentation)
        {
            return presentation with { Id = null, Name = null };
        }
    }
}
