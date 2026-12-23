using System.Drawing;

namespace PurplePen.MapModel
{
    using PurplePen.Graphics2D;

    // The color value of a palette color that a display shows as an ink of the display, whatever the color converter of the
    // drawing (SymColor.ColorValue): the CMYK value, which a channel of CMYK writes, and the shares of red, green and blue of
    // the ink.
    public sealed class DisplayInkColor : CmykColor
    {
        private readonly float shareOfRed, shareOfGreen, shareOfBlue;

        // Make a color value.
        // cmykColor: the CMYK value.
        // ink: the ink of the display.
        public DisplayInkColor(CmykColor cmykColor, Ink ink)
            : this(cmykColor, ink.ShareOf(Colorant.Red), ink.ShareOf(Colorant.Green), ink.ShareOf(Colorant.Blue))
        {
        }

        private DisplayInkColor(CmykColor cmykColor, float shareOfRed, float shareOfGreen, float shareOfBlue)
            : base(cmykColor.Cyan, cmykColor.Magenta, cmykColor.Yellow, cmykColor.Black, cmykColor.Alpha)
        {
            this.shareOfRed = shareOfRed;
            this.shareOfGreen = shareOfGreen;
            this.shareOfBlue = shareOfBlue;
        }

        public override CmykColor AtIntensity(float intensity)
        {
            float MoveTowardWhite(float share) => 1 - (1 - share) * intensity;
            return (intensity < 1) ? new DisplayInkColor(base.AtIntensity(intensity), MoveTowardWhite(shareOfRed), MoveTowardWhite(shareOfGreen), MoveTowardWhite(shareOfBlue)) : this;
        }

        public override Color ToDisplayColor(IColorConverter colorConverter)
        {
            return Color.FromArgb(InkComponent.ToByte(Alpha), InkComponent.ToByte(shareOfRed), InkComponent.ToByte(shareOfGreen), InkComponent.ToByte(shareOfBlue));
        }

        public override bool Equals(object obj)
        {
            DisplayInkColor other = obj as DisplayInkColor;
            return other != null && base.Equals(other) && shareOfRed == other.shareOfRed && shareOfGreen == other.shareOfGreen && shareOfBlue == other.shareOfBlue;
        }

        public override int GetHashCode()
        {
            return ((base.GetHashCode() * 31 + shareOfRed.GetHashCode()) * 31 + shareOfGreen.GetHashCode()) * 31 + shareOfBlue.GetHashCode();
        }
    }
}
