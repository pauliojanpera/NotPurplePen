// ColorConverterTests.cs
//
// Tests of the two conversions of the CMYK values of the colors: that of the paper (PaperColorConverter), which has the colors of
// the offset printing FOGRA51, and that of the display (DisplayColorConverter), which is the formula of OCAD and of
// OpenOrienteering Mapper.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using System.Text;
using NUnit.Framework;
using PurplePen;
using PurplePen.Graphics2D;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Converts CMYK values, and compares the colors with the measured ones and with the values of the formula.
    /// </summary>
    [TestFixture]
    public class ColorConverterTests
    {
        /// <summary>
        /// A device that gets RGB colors separates them into the process colorants with which the paper has the colors. The colors between the steps of the
        /// separation differ a little. A grey has black alone.
        /// </summary>
        [Test]
        public void SeparatedRgbColorIsOnThePaper()
        {
            foreach (byte level in new byte[] { 0, 1, 60, 128, 200, 254, 255 }) {
                Vector4 shares = RgbSeparation.Separate(new Vector3(level));
                Assert.That((shares.X, shares.Y, shares.Z), Is.EqualTo((0F, 0F, 0F)));
                Assert.That(shares.W, (level < 2) ? Is.EqualTo(255F) : (level == 255) ? Is.EqualTo(0F) : Is.InRange(0.5F, 254F));
            }

            float[] parts = { 0, 0.3F, 0.75F };
            double[] differences = (from cyan in parts from magenta in parts from yellow in parts from black in new[] { 0, 0.2F } select CmykColor.FromCmyk(cyan, magenta, yellow, black)).Select(value => {
                Color color = PaperColorConverter.Instance.ToColor(value);
                Vector4 shares = RgbSeparation.Separate(new Vector3(color.R, color.G, color.B)) / 255;
                return CielabColor.FromRgb(color).GetDifference(PaperColorConverter.Instance.ToCielab(CmykColor.FromCmyk(shares.X, shares.Y, shares.Z, shares.W)));
            }).ToArray();
            Assert.That((differences.Average(), differences.Max()), Is.LessThan((2.0, 6.0)));
        }

        /// <summary>
        /// The paper has the measured colors of the characterization data FOGRA51 within 1 ΔE2000, in this sample of its patches. The
        /// measured colors are relative to a white that reflects all the light, and those of the paper to its own white.
        /// </summary>
        /// <param name="cyan">The percentage of cyan of the patch.</param>
        /// <param name="magenta">The percentage of magenta.</param>
        /// <param name="yellow">The percentage of yellow.</param>
        /// <param name="black">The percentage of black.</param>
        /// <param name="l">The measured L*.</param>
        /// <param name="a">The measured a*.</param>
        /// <param name="b">The measured b*.</param>
        [TestCase(0, 0, 0, 0, 95.00F, 1.50F, -6.00F)]
        [TestCase(100, 0, 0, 0, 56.12F, -34.90F, -52.52F)]
        [TestCase(0, 100, 0, 0, 48.06F, 75.29F, -5.18F)]
        [TestCase(0, 0, 100, 0, 88.94F, -4.04F, 92.37F)]
        [TestCase(0, 0, 0, 100, 16.00F, 0.07F, -0.33F)]
        [TestCase(100, 100, 0, 0, 24.74F, 21.12F, -47.45F)]
        [TestCase(0, 100, 100, 0, 47.99F, 69.33F, 45.87F)]
        [TestCase(100, 0, 100, 0, 49.45F, -65.93F, 24.34F)]
        [TestCase(100, 100, 100, 0, 23.26F, -1.43F, -1.68F)]
        [TestCase(100, 100, 100, 100, 12.71F, 0.53F, 4.89F)]
        [TestCase(3, 0, 0, 0, 93.93F, 0.25F, -7.56F)]
        [TestCase(50, 0, 0, 0, 75.02F, -16.20F, -29.84F)]
        [TestCase(0, 50, 0, 0, 70.47F, 36.07F, -9.54F)]
        [TestCase(0, 0, 50, 0, 91.62F, -3.44F, 39.94F)]
        [TestCase(0, 0, 0, 5, 91.93F, 1.35F, -5.95F)]
        [TestCase(0, 0, 0, 20, 82.71F, 0.94F, -5.62F)]
        [TestCase(0, 0, 0, 50, 62.72F, 0.31F, -4.44F)]
        [TestCase(30, 0, 40, 0, 80.13F, -15.20F, 14.20F)]
        [TestCase(70, 0, 100, 0, 59.63F, -42.60F, 43.88F)]
        [TestCase(85, 0, 85, 0, 54.46F, -54.22F, 23.01F)]
        [TestCase(0, 40, 100, 0, 70.62F, 24.83F, 71.77F)]
        [TestCase(0, 55, 100, 0, 63.88F, 36.93F, 64.40F)]
        [TestCase(0, 40, 100, 20, 61.20F, 20.10F, 61.93F)]
        [TestCase(10, 40, 40, 20, 61.17F, 16.76F, 13.44F)]
        [TestCase(20, 70, 100, 40, 37.96F, 25.36F, 33.13F)]
        [TestCase(100, 40, 0, 0, 43.67F, -14.81F, -50.35F)]
        [TestCase(40, 100, 0, 0, 37.42F, 55.26F, -24.13F)]
        public void PaperHasTheMeasuredColors(int cyan, int magenta, int yellow, int black, float l, float a, float b)
        {
            CielabColor paper = PaperColorConverter.Instance.Profile.Paper, converted = PaperColorConverter.Instance.ToCielab(FromPercentages(cyan, magenta, yellow, black));
            CielabColor measured = CielabColor.FromXyz(new CielabColor(l, a, b).ToXyz() / paper.ToXyz());
            Assert.That(converted.GetDifference(measured), Is.LessThanOrEqualTo(1));
        }

        /// <summary>
        /// The color of a CMYK value on the paper, within two levels, and on the display. White and full black are the same on both.
        /// </summary>
        /// <param name="cyan">The percentage of cyan.</param>
        /// <param name="magenta">The percentage of magenta.</param>
        /// <param name="yellow">The percentage of yellow.</param>
        /// <param name="black">The percentage of black.</param>
        /// <param name="onPaper">Red, green and blue on the paper.</param>
        /// <param name="onDisplay">Red, green and blue on the display.</param>
        [TestCase(0, 0, 0, 0, new[] { 255, 255, 255 }, new[] { 255, 255, 255 })]
        [TestCase(0, 0, 0, 100, new[] { 0, 0, 0 }, new[] { 0, 0, 0 })]
        [TestCase(40, 20, 60, 100, new[] { 0, 0, 0 }, new[] { 0, 0, 0 })]
        [TestCase(76, 0, 91, 0, new[] { 43, 169, 75 }, new[] { 61, 255, 23 })]
        [TestCase(0, 56, 100, 18, new[] { 209, 118, 26 }, new[] { 209, 92, 0 })]
        public void CmykValueHasAColorOnThePaperAndOnTheDisplay(int cyan, int magenta, int yellow, int black, int[] onPaper, int[] onDisplay)
        {
            CmykColor color = FromPercentages(cyan, magenta, yellow, black);
            Color paperColor = PaperColorConverter.Instance.ToColor(color), displayColor = DisplayColorConverter.Instance.ToColor(color);
            Assert.That(GetLevels(paperColor), Is.EqualTo(onPaper).Within((cyan + magenta + yellow > 0 && black < 100) ? 2 : 0));
            Assert.That(GetLevels(displayColor), Is.EqualTo(onDisplay));

            CmykColor translucent = CmykColor.FromCmyka(color.Cyan, color.Magenta, color.Yellow, color.Black, 0.4F);
            Assert.That(PaperColorConverter.Instance.ToColor(translucent), Is.EqualTo(Color.FromArgb(102, paperColor)));
            Assert.That(DisplayColorConverter.Instance.ToColor(translucent), Is.EqualTo(Color.FromArgb(102, displayColor)));
        }

        /// <summary>An RGB color of the user interface is drawn as it is, whatever the conversion of the CMYK values is.</summary>
        [Test]
        public void RgbColorIsDrawnAsItIs()
        {
            int[] levels = Enumerable.Range(0, 52).Select(step => 5 * step).ToArray();
            IEnumerable<Color> colors = levels.SelectMany(red => levels.SelectMany(green => levels.Select(blue => Color.FromArgb(red, green, blue))));
            foreach (IColorConverter converter in new IColorConverter[] { DisplayColorConverter.Instance, PaperColorConverter.Instance })
                Assert.That(colors.Where(color => RgbColor.FromColor(color).ToDisplayColor(converter) != color).Take(3), Is.Empty);
        }

        /// <summary>The color difference is CIEDE2000, with the values that Sharma, Wu and Dalal published for its tests.</summary>
        /// <param name="first">L*, a* and b* of a color.</param>
        /// <param name="second">L*, a* and b* of another color.</param>
        /// <param name="difference">The difference.</param>
        [TestCase(new[] { 50, 2.6772, -79.7751 }, new[] { 50, 0, -82.7485 }, 2.0425)]
        [TestCase(new[] { 50, 0.0, 0 }, new[] { 50, -1.0, 2 }, 2.3669)]
        [TestCase(new[] { 50, 2.49, -0.001 }, new[] { 50, -2.49, 0.0009 }, 7.1792)]
        [TestCase(new[] { 50, 2.49, -0.001 }, new[] { 50, -2.49, 0.0011 }, 7.2195)]
        [TestCase(new[] { 50, 2.5, 0 }, new[] { 73, 25.0, -18 }, 27.1492)]
        [TestCase(new[] { 50, 2.5, 0 }, new[] { 61, -5.0, 29 }, 22.8977)]
        [TestCase(new[] { 60.2574, -34.0099, 36.2677 }, new[] { 60.4626, -34.1751, 39.4387 }, 1.2644)]
        [TestCase(new[] { 35.0831, -44.1164, 3.7933 }, new[] { 35.0232, -40.0716, 1.5901 }, 1.8645)]
        [TestCase(new[] { 90.8027, -2.0831, 1.441 }, new[] { 91.1528, -1.6435, 0.0447 }, 1.4441)]
        [TestCase(new[] { 2.0776, 0.0795, -1.135 }, new[] { 0.9033, -0.0636, -0.5514 }, 0.9082)]
        public void DifferenceIsCiede2000(double[] first, double[] second, double difference)
        {
            CielabColor firstColor = new CielabColor((float)first[0], (float)first[1], (float)first[2]), secondColor = new CielabColor((float)second[0], (float)second[1], (float)second[2]);
            Assert.That(firstColor.GetDifference(secondColor), Is.EqualTo(difference).Within(0.0001));
            Assert.That(secondColor.GetDifference(firstColor), Is.EqualTo(difference).Within(0.0001));
        }

        /// <summary>
        /// The profile of the paper is an output profile from CMYK to CIELAB of ICC version 2, and it names the printing condition, so
        /// other programs can read it from an SVG file.
        /// </summary>
        [Test]
        public void ProfileIsAnOutputProfileOfThePrintingCondition()
        {
            byte[] profile = PaperColorConverter.Instance.Profile.ToArray();
            string ReadText(int offset, int length) => Encoding.ASCII.GetString(profile, offset, length);
            int ReadNumber(int offset) => BinaryPrimitives.ReadInt32BigEndian(profile.AsSpan(offset));

            Assert.That(ReadNumber(0), Is.EqualTo(profile.Length), "the size");
            Assert.That(profile[8], Is.EqualTo(2), "the version");
            Assert.That(ReadText(12, 12), Is.EqualTo("prtrCMYKLab "));
            Assert.That(ReadText(36, 4), Is.EqualTo("acsp"));

            Dictionary<string, int> tags = Enumerable.Range(0, ReadNumber(128)).Select(index => 132 + 12 * index).ToDictionary(entry => ReadText(entry, 4), entry => ReadNumber(entry + 4));
            Assert.That(tags.Keys, Is.SupersetOf(new[] { "desc", "cprt", "wtpt", "targ", "A2B0" }));
            Assert.That(ReadText(tags["targ"] + 8, 15), Is.EqualTo("ICCHDAT FOGRA51"));
        }

        private static CmykColor FromPercentages(int cyan, int magenta, int yellow, int black)
        {
            return CmykColor.FromCmyk(cyan / 100F, magenta / 100F, yellow / 100F, black / 100F);
        }

        private static int[] GetLevels(Color color)
        {
            return new int[] { color.R, color.G, color.B };
        }
    }
}
