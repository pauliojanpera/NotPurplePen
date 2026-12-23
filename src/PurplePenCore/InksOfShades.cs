using System.Drawing;

namespace PurplePen
{
    using PurplePen.Graphics2D;
    using PurplePen.MapModel;

    // The inks of an end product whose map colors are IOF colors. An IOF color, of a map or of a course, has its shade from the shade
    // table of the end product, whatever the numbers of the map are, and an own color has the shade that the user has given it. The
    // other palette colors have their own numbers.
    public sealed class InksOfShades : IInkSource
    {
        private readonly MapPresentation presentation;
        private readonly MapColorAnswers answers;
        private readonly ShadeTable shadeTable;

        // presentation: the end product.
        // answers: the answers of the event for the palette colors of its maps.
        public InksOfShades(MapPresentation presentation, MapColorAnswers answers)
        {
            this.presentation = presentation;
            this.answers = answers;
            shadeTable = ShadeTable.Find(presentation.ShadeTableId);
        }

        public Ink GetInk(SymColor color)
        {
            Shade shade = GetShade(color);
            if (shade == null)
                return GetInkOfNumbers(color);
            if (presentation.Colorants == PresentationColorants.Rgb)
                return Ink.FromRgb(color.Name ?? "", RgbColor.FromColor(shade.Rgb));
            return Ink.FromCmyk(color.Name ?? "", shade.Cmyk.Cyan, shade.Cmyk.Magenta, shade.Cmyk.Yellow, shade.Cmyk.Black);
        }

        // The shade of a palette color, or null for one that has none: one that is not identified, or an own color to which the user has
        // given no shade.
        private Shade GetShade(SymColor color)
        {
            Ink iofInkOfCourse = color.GetInk(ColoringTechnique.IofBaseColors);
            if (iofInkOfCourse != null)
                return shadeTable.GetShade(IofColor.FromInk(iofInkOfCourse));

            MapColorAnswer answer = answers.GetAnswer(color);
            if (answer?.IofColor != null)
                return shadeTable.GetShade(answer.IofColor);
            return (answer?.OwnShade is Color ownShade) ? Shade.FromRgb(ownShade) : null;
        }

        // The ink of the own numbers of a palette color: its CMYK value, or on a display the RGB value that a Mapper map gives it. An RGB
        // value that Mapper derives from the spot colorants is that of their appearances on the paper.
        private Ink GetInkOfNumbers(SymColor color)
        {
            ColoringTechnique? source = color.GetInkSource(ColoringTechnique.Display);
            if (presentation.Medium == PresentationMedium.Paper || source == ColoringTechnique.LaserPrinting)
                return color.GetInk(ColoringTechnique.LaserPrinting);
            return (source == null) ? color.GetInk(ColoringTechnique.Display)
                                    : Ink.FromRgb(color.Name ?? "", RgbColor.FromColor(color.GetInk(source.Value).ToDisplayColor(PaperColorConverter.Instance)));
        }
    }
}
