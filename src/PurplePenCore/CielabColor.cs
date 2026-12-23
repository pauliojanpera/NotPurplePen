using System;
using System.Numerics;

namespace PurplePen
{
    // A color in CIELAB, relative to a white, which is L* 100, a* 0 and b* 0.
    public readonly record struct CielabColor(float L, float A, float B)
    {
        // The value of the function f of CIELAB where its line ends and its cube root begins, and the slope of the line.
        private const float EndOfLine = 6F / 29, SlopeOfLine = 3 * EndOfLine * EndOfLine;

        // The color of tristimulus values.
        // xyz: X, Y and Z, each divided by that of the white.
        public static CielabColor FromXyz(Vector3 xyz)
        {
            float x = Compress(xyz.X), y = Compress(xyz.Y), z = Compress(xyz.Z);
            return new CielabColor(116 * y - 16, 500 * (x - y), 200 * (y - z));

            static float Compress(float ratio) => (ratio > EndOfLine * EndOfLine * EndOfLine) ? MathF.Cbrt(ratio) : ratio / SlopeOfLine + 4F / 29;
        }

        // The tristimulus values X, Y and Z of the color, each divided by that of the white.
        public Vector3 ToXyz()
        {
            float y = (L + 16) / 116;
            return new Vector3(Expand(y + A / 500), Expand(y), Expand(y - B / 200));

            static float Expand(float value) => (value > EndOfLine) ? value * value * value : SlopeOfLine * (value - 4F / 29);
        }

        // The color difference ΔE2000 to another color relative to the same white (CIEDE2000, ISO/CIE 11664-6).
        // other: the other color.
        public double GetDifference(CielabColor other)
        {
            double meanChroma = (Hypotenuse(A, B) + Hypotenuse(other.A, other.B)) / 2;
            double greyCorrection = 1.5 - 0.5 * SaturateChroma(meanChroma);
            double a1 = A * greyCorrection, a2 = other.A * greyCorrection;
            double chroma1 = Hypotenuse(a1, B), chroma2 = Hypotenuse(a2, other.B);
            double hue1 = GetHue(a1, B), hue2 = GetHue(a2, other.B);
            bool hasHues = chroma1 * chroma2 > 0;

            double hueDifference = hasHues ? hue2 - hue1 : 0;
            if (Math.Abs(hueDifference) > 180)
                hueDifference -= 360 * Math.Sign(hueDifference);
            double meanHue = hasHues ? hue1 + hueDifference / 2 : hue1 + hue2;
            double meanLightness = (L + other.L) / 2.0;
            meanChroma = (chroma1 + chroma2) / 2;

            double hueWeight = 1 - 0.17 * CosineOf(meanHue - 30) + 0.24 * CosineOf(2 * meanHue) + 0.32 * CosineOf(3 * meanHue + 6) - 0.2 * CosineOf(4 * meanHue - 63);
            double squareFromGrey = Math.Pow(meanLightness - 50, 2);
            double lightness = (other.L - L) / (1 + 0.015 * squareFromGrey / Math.Sqrt(20 + squareFromGrey));
            double chroma = (chroma2 - chroma1) / (1 + 0.045 * meanChroma);
            double hue = 2 * Math.Sqrt(chroma1 * chroma2) * Math.Sin(ToRadians(hueDifference / 2)) / (1 + 0.015 * meanChroma * hueWeight);
            double blueRotation = -2 * SaturateChroma(meanChroma) * Math.Sin(ToRadians(60 * Math.Exp(-Math.Pow((GetPositiveAngle(meanHue) - 275) / 25, 2))));
            return Math.Sqrt(lightness * lightness + chroma * chroma + hue * hue + blueRotation * chroma * hue);

            static double SaturateChroma(double chroma) => Math.Sqrt(Math.Pow(chroma, 7) / (Math.Pow(chroma, 7) + Math.Pow(25, 7)));
            static double GetHue(double a, double b) => (a == 0 && b == 0) ? 0 : GetPositiveAngle(Math.Atan2(b, a) * 180 / Math.PI);
            static double GetPositiveAngle(double degrees) => (degrees < 0) ? degrees + 360 : (degrees >= 360) ? degrees - 360 : degrees;
            static double Hypotenuse(double a, double b) => Math.Sqrt(a * a + b * b);
            static double CosineOf(double degrees) => Math.Cos(ToRadians(degrees));
            static double ToRadians(double degrees) => degrees * Math.PI / 180;
        }
    }
}
