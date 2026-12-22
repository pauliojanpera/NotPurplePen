using System.Drawing;

namespace PurplePen.MapModel
{
    using PurplePen.Graphics2D;

    // The color value of a palette color that a display does not show as the conversion of its CMYK value
    // (SymColor.ColorValue): the CMYK value, which a channel of CMYK writes, and the ink that a display shows, which is an
    // ink of the display, or the ink of plate printing from which that of the display is derived.
    public sealed class DisplayInkColor : CmykColor
    {
        private readonly Ink ink;
        private readonly float intensity;

        // Make a color value.
        // cmykColor: the CMYK value.
        // ink: the ink that a display shows, an ink of the display or of plate printing.
        public DisplayInkColor(CmykColor cmykColor, Ink ink)
            : this(cmykColor, ink, 1)
        {
        }

        // intensity: the intensity of the ink. The CMYK value has it already.
        private DisplayInkColor(CmykColor cmykColor, Ink ink, float intensity)
            : base(cmykColor.Cyan, cmykColor.Magenta, cmykColor.Yellow, cmykColor.Black, cmykColor.Alpha)
        {
            this.ink = ink;
            this.intensity = intensity;
        }

        public override CmykColor AtIntensity(float intensity)
        {
            return (intensity < 1) ? new DisplayInkColor(base.AtIntensity(intensity), ink, this.intensity * intensity) : this;
        }

        public override Color ToDisplayColor(IColorConverter colorConverter)
        {
            return Color.FromArgb(InkComponent.ToByte(Alpha), ink.ToDisplayColor(intensity, colorConverter));
        }

        public override bool Equals(object obj)
        {
            DisplayInkColor other = obj as DisplayInkColor;
            return other != null && base.Equals(other) && ink == other.ink && intensity == other.intensity;
        }

        public override int GetHashCode()
        {
            return base.GetHashCode() * 31 + ink.GetHashCode();
        }
    }
}
