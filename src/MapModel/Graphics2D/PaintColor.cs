using System;
using System.Drawing;

namespace PurplePen.Graphics2D
{
    // The color of a pen or of a brush: an RGB value (RgbColor) or a CMYK value (CmykColor), with an opacity.
    public abstract class PaintColor
    {
        private protected PaintColor(float alpha)
        {
            Alpha = alpha;
        }

        // The opacity, from 0 to 1.
        public float Alpha { get; }

        // This color at an intensity, which moves it toward white.
        // intensity: the intensity, from 0 to 1. 1 gives the color as it is.
        public abstract PaintColor AtIntensity(float intensity);

        // The color in which a display shows this color.
        // colorConverter: the conversion of a CMYK value. A display shows an RGB value as it is.
        public abstract Color ToDisplayColor(IColorConverter colorConverter);

        // A component of a color as a byte.
        // component: the component, from 0 to 1. A value outside the range is bounded to it.
        internal static byte ToByte(float component)
        {
            return (byte)Math.Round(255 * Math.Clamp(component, 0, 1));
        }
    }

    // An RGB value with an opacity: a color of the user interface, or an ink of the display.
    public sealed class RgbColor : PaintColor, IEquatable<RgbColor>
    {
        private RgbColor(float red, float green, float blue, float alpha) : base(alpha)
        {
            Red = red;
            Green = green;
            Blue = blue;
        }

        public static RgbColor FromRgb(float red, float green, float blue)
        {
            return new RgbColor(red, green, blue, 1);
        }

        public static RgbColor FromRgba(float red, float green, float blue, float alpha)
        {
            return new RgbColor(red, green, blue, alpha);
        }

        public static RgbColor FromColor(Color color)
        {
            return new RgbColor(color.R / 255F, color.G / 255F, color.B / 255F, color.A / 255F);
        }

        public float Red { get; }
        public float Green { get; }
        public float Blue { get; }

        public override PaintColor AtIntensity(float intensity)
        {
            float MoveTowardWhite(float component) => 1 - (1 - component) * intensity;
            return (intensity < 1) ? new RgbColor(MoveTowardWhite(Red), MoveTowardWhite(Green), MoveTowardWhite(Blue), Alpha) : this;
        }

        public override Color ToDisplayColor(IColorConverter colorConverter)
        {
            return Color.FromArgb(ToByte(Alpha), ToByte(Red), ToByte(Green), ToByte(Blue));
        }

        public bool Equals(RgbColor other)
        {
            return other != null && Red == other.Red && Green == other.Green && Blue == other.Blue && Alpha == other.Alpha;
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as RgbColor);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Red, Green, Blue, Alpha);
        }
    }
}
