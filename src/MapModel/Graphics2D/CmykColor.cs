using System;
using System.Drawing;

namespace PurplePen.Graphics2D
{
    // A CMYK value with an opacity: the shares of the process colorants, from 0 to 1.
    public sealed class CmykColor : PaintColor, IEquatable<CmykColor>
    {
        private CmykColor(float cyan, float magenta, float yellow, float black, float alpha) : base(alpha)
        {
            Cyan = cyan;
            Magenta = magenta;
            Yellow = yellow;
            Black = black;
        }

        public static CmykColor FromCmyk(float cyan, float magenta, float yellow, float black)
        {
            return new CmykColor(cyan, magenta, yellow, black, 1);
        }

        public static CmykColor FromCmyka(float cyan, float magenta, float yellow, float black, float alpha)
        {
            return new CmykColor(cyan, magenta, yellow, black, alpha);
        }

        public float Cyan { get; }
        public float Magenta { get; }
        public float Yellow { get; }
        public float Black { get; }

        // This color at an intensity, which moves it toward white: its CMYK shares times the intensity.
        public override CmykColor AtIntensity(float intensity)
        {
            return (intensity < 1) ? new CmykColor(Cyan * intensity, Magenta * intensity, Yellow * intensity, Black * intensity, Alpha) : this;
        }

        public override Color ToDisplayColor(IColorConverter colorConverter)
        {
            return colorConverter.ToColor(this);
        }

        public bool Equals(CmykColor other)
        {
            return other != null && Cyan == other.Cyan && Magenta == other.Magenta && Yellow == other.Yellow && Black == other.Black && Alpha == other.Alpha;
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as CmykColor);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Cyan, Magenta, Yellow, Black, Alpha);
        }
    }

    public static class ColorConverter
    {
        public static void RgbToHsv(float r, float g, float b, out float h, out float s, out float v)
        {
            float min, max, delta;
            min = Math.Min(r, Math.Min(g, b));
            max = Math.Max(r, Math.Max(g, b));

            v = max;				// v
            delta = max - min;
            if (max != 0)
                s = delta / max;		// s
            else {
                // r = g = b = 0		// s = 0, v is undefined
                s = 0;
                h = 0;
                return;
            }
            if (s == 0)
                h = 0;			// no s, so h is undefined
            else {
                if (r == max)
                    h = (g - b) / delta;		// between yellow & magenta
                else if (g == max)
                    h = 2 + (b - r) / delta;	// between cyan & yellow
                else
                    h = 4 + (r - g) / delta;	// between magenta & cyan
                h /= 6;				// to get 0-1.
                if (h < 0)
                    h += 1F;
            }
        }
    }

    // The conversion of the display: a CMYK value has the RGB value that OCAD and OpenOrienteering Mapper show for it.
    public sealed class DisplayColorConverter : IColorConverter
    {
        public static DisplayColorConverter Instance { get; } = new DisplayColorConverter();

        private DisplayColorConverter()
        {
        }

        // The RGB value of a CMYK value, with the opacity of the value.
        // cmykColor: the CMYK value.
        public static RgbColor ToRgb(CmykColor cmykColor)
        {
            float ToLight(float share) => Math.Max(0F, (1 - share) * (1 - cmykColor.Black));
            return RgbColor.FromRgba(ToLight(cmykColor.Cyan), ToLight(cmykColor.Magenta), ToLight(cmykColor.Yellow), cmykColor.Alpha);
        }

        public Color ToColor(CmykColor cmykColor)
        {
            return ToRgb(cmykColor).ToDisplayColor(this);
        }
    }
}
