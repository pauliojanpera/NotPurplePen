using System;
using System.Linq;

namespace PurplePen
{
    using PurplePen.Graphics2D;
    using PurplePen.MapModel;

    // What a map display draws a presentation into.
    public enum DrawingTarget
    {
        Raster,             // The map view, a preview or an image file. Its edges are smooth.
        PrinterRaster,      // The raster of a printer, whose resolution is high enough for sharp edges.
        PdfFile,
        SvgFile,
        Separations         // The colorant separations whose depth the four-color route reduces (FourColorRoute).
    }

    // The drawing of a presentation into a target. The map view and each export prepare their map display with it
    // (MapDisplay.Drawing), so an export draws what the map view shows. It does not change after it is made, and two are equal when
    // they draw alike, whatever the names of their presentations are.
    public sealed record PresentationDrawing
    {
        // presentation: the presentation.
        // target: what the map display draws into.
        // screenedView: the bits that a target device gets, for a map view of a presentation whose dots NotPurplePen makes, or null.
        public PresentationDrawing(MapPresentation presentation, DrawingTarget target, ScreenedView screenedView = null)
        {
            Presentation = presentation;
            Target = target;
            ScreenedView = screenedView;
        }

        public MapPresentation Presentation { get; }
        public DrawingTarget Target { get; }
        public ScreenedView ScreenedView { get; }

        // The drawing of the proof of a page. When a printer prints the page, the proof shows its paper, with the dots that NotPurplePen or the printer has
        // made. The proof of another page has no dots, and is the drawing into the target.
        // presentation: the presentation.
        // target: what the output draws into.
        // page: the page on the map, as the bits of the printer show it (ScreenedView), or null when no printer prints the page.
        public static PresentationDrawing OfProof(MapPresentation presentation, DrawingTarget target, ScreenedView page)
        {
            return new PresentationDrawing(presentation, target, (page != null) ? page with { ShowsPaper = true, Rasterizer = presentation.Rasterizer } : null);
        }

        // The palette colors of a presentation in RGB are drawn as one color each, and those of a print by its colorants. A vector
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
        public IInkSource GetInkSource(MapColorAnswers answers)
        {
            if (Presentation.MapColors == PresentationMapColors.IofColors)
                return new InksOfShades(Presentation, answers);
            if (Presentation.Medium == PresentationMedium.Display)
                return InksOfMaps.Display;
            return (Presentation.Colorants == PresentationColorants.SpotColors) ? InksOfMaps.PlatePrinting : InksOfMaps.LaserPrinting;
        }

        // The conversion of a CMYK value to the color in which a display shows the presentation. Beside the shades of the IOF colors, a
        // CMYK value has its color on the paper on a display too. A screened view shows the colorants of the device, which are on paper.
        public IColorConverter ColorConverter
        {
            get {
                bool isAsOnDisplay = ScreenedView == null && Presentation.Medium == PresentationMedium.Display && Presentation.MapColors == PresentationMapColors.NumbersOfMap;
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
            return other != null && Presentation == other.Presentation && Target == other.Target && Equals(ScreenedView, other.ScreenedView);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Presentation, Target, ScreenedView);
        }
    }
}
