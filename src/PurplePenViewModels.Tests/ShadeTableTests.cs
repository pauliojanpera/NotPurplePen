// ShadeTableTests.cs
//
// The shades of the IOF colors: their colors on a display, and the CMYK values that print them.

using System;
using System.Drawing;
using System.Linq;
using NUnit.Framework;
using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Tests the shade tables PMS and IOF 2024 and the search of the CMYK value of a shade.
    /// </summary>
    [TestFixture]
    public class ShadeTableTests
    {
        /// <summary>The shades have the RGB values of the plan of the presentations, within two levels.</summary>
        /// <param name="name">The name of the IOF color.</param>
        /// <param name="pms">The RGB value in the table PMS.</param>
        /// <param name="iof2024">The RGB value in the table IOF 2024.</param>
        [TestCase("Blue 100%", new[] { 0, 171, 229 }, new[] { 0, 163, 229 })]
        [TestCase("Green 100%", new[] { 62, 184, 41 }, new[] { 2, 164, 62 })]
        [TestCase("Green 60%", new[] { 145, 205, 140 }, new[] { 143, 199, 132 })]
        [TestCase("Yellow 100%", new[] { 255, 204, 59 }, new[] { 251, 192, 73 })]
        [TestCase("Brown 100%", new[] { 197, 104, 34 }, new[] { 192, 91, 44 })]
        [TestCase("Purple 100%", new[] { 203, 49, 190 }, new[] { 174, 71, 145 })]
        [TestCase("Olive green", new[] { 181, 172, 0 }, new[] { 172, 163, 40 })]
        [TestCase("Dark green", new[] { 35, 115, 21 }, new[] { 0, 122, 80 })]
        [TestCase("Orange 100%", new[] { 241, 125, 27 }, new[] { 241, 125, 27 })]
        [TestCase("Black 100%", new[] { 0, 0, 0 }, new[] { 0, 0, 0 })]
        [TestCase("White", new[] { 255, 255, 255 }, new[] { 255, 255, 255 })]
        public void ShadesHaveTheirColors(string name, int[] pms, int[] iof2024)
        {
            IofColor color = IofColor.FromName(name);
            Assert.That(GetLevels(ShadeTable.Pms.GetShade(color).Rgb), Is.EqualTo(pms).Within(2));
            Assert.That(GetLevels(ShadeTable.Iof2024.GetShade(color).Rgb), Is.EqualTo(iof2024).Within(2));
        }

        /// <summary>
        /// The table IOF 2024 has the CMYK value of the guide for each of its 25 colors. Another percentage is between the nearest
        /// percentages, another mixture is the overprint of its parts, and grey is black 23 %.
        /// </summary>
        /// <param name="name">The name of the IOF color.</param>
        /// <param name="cmyk">The CMYK value, in percents.</param>
        [TestCase("Purple 100%", 35, 85, 0, 0)]
        [TestCase("White", 0, 0, 0, 0)]
        [TestCase("Purple 50%", 18, 43, 0, 0)]
        [TestCase("Green for Ski-O 100%", 91, 0, 83, 0)]
        [TestCase("Orange 100%", 0, 60, 100, 0)]
        [TestCase("Black 100%", 0, 0, 0, 100)]
        [TestCase("Blue 100%", 100, 0, 0, 0)]
        [TestCase("Brown 100%", 25, 75, 100, 0)]
        [TestCase("Green 100%", 80, 0, 100, 0)]
        [TestCase("Dark green", 100, 0, 80, 30)]
        [TestCase("Brown 50%", 10, 35, 50, 0)]
        [TestCase("Brown 30%", 6, 23, 33, 0)]
        [TestCase("Black 60%", 0, 0, 0, 60)]
        [TestCase("Black 50%", 0, 0, 0, 50)]
        [TestCase("Black 20%", 0, 0, 0, 20)]
        [TestCase("Blue 70%", 70, 0, 0, 0)]
        [TestCase("Blue 50%", 50, 0, 0, 0)]
        [TestCase("Blue 30%", 30, 0, 0, 0)]
        [TestCase("Olive green", 38, 27, 100, 0)]
        [TestCase("Green 60%", 48, 0, 60, 0)]
        [TestCase("Green 30%", 24, 0, 30, 0)]
        [TestCase("Black 35%", 0, 0, 0, 35)]
        [TestCase("Yellow 100%", 0, 27, 79, 0)]
        [TestCase("Yellow 75%", 0, 20, 59, 0)]
        [TestCase("Yellow 50%", 0, 14, 40, 0)]
        [TestCase("Grey 100%", 0, 0, 0, 23)]
        [TestCase("Black 30%", 0, 0, 0, 30)]
        [TestCase("Brown 75%", 17.5, 55, 75, 0)]
        [TestCase("Yellow 25%", 0, 7, 20, 0)]
        [TestCase("Yellow 50% + Green 30%", 24, 14, 58, 0)]
        public void Iof2024HasTheCmykValuesOfTheGuide(string name, params double[] cmyk)
        {
            Shade shade = ShadeTable.Iof2024.GetShade(IofColor.FromName(name));
            Assert.That(GetPercents(shade.Cmyk), Is.EqualTo(cmyk).Within(0.01));
            Assert.That(shade.Color, Is.EqualTo(PaperColorConverter.Instance.ToCielab(shade.Cmyk)));
            Assert.That(shade.DifferenceOfCmyk, Is.Zero);
        }

        /// <summary>
        /// The table PMS has the nearest CMYK values of the shades. Black and grey print with black alone, and no other base color has
        /// black at full tone.
        /// </summary>
        /// <param name="name">The name of the IOF color.</param>
        /// <param name="difference">The difference ΔE2000 between the shade and the color of the CMYK value on the paper.</param>
        /// <param name="cmyk">The CMYK value, in percents.</param>
        [TestCase("Brown 100%", 1.1, 23, 67, 100, 0)]
        [TestCase("Blue 100%", 0.3, 79, 6, 0, 0)]
        [TestCase("Yellow 100%", 3.7, 0, 25, 84, 0)]
        [TestCase("Green 100%", 3.7, 68, 0, 100, 0)]
        [TestCase("Purple 100%", 8.5, 33, 82, 0, 0)]
        [TestCase("Green for Ski-O 100%", 7.7, 80, 0, 89, 0)]
        [TestCase("Orange 100%", 0, 0, 60, 100, 0)]
        [TestCase("Grey 100%", 4.4, 0, 0, 0, 26)]
        [TestCase("Black 100%", 0, 0, 0, 0, 100)]
        [TestCase("Black 50%", 1.2, 0, 0, 0, 50)]
        [TestCase("White", 0, 0, 0, 0, 0)]
        public void PmsHasTheNearestCmykValues(string name, double difference, params int[] cmyk)
        {
            Shade shade = ShadeTable.Pms.GetShade(IofColor.FromName(name));
            Assert.That(GetPercents(shade.Cmyk), Is.EqualTo(cmyk).Within(0.01));
            Assert.That(shade.DifferenceOfCmyk, Is.EqualTo(difference).Within(0.05));
        }

        /// <summary>
        /// No CMYK value in a grid over all the values, and none beside the found one, is nearer to a shade with the same black, and no
        /// value with less black is as near as the search takes for enough.
        /// </summary>
        /// <param name="name">The name of the IOF color.</param>
        [TestCase("Olive green")]
        [TestCase("Dark green")]
        [TestCase("Purple 100%")]
        [TestCase("Brown 100% + Blue 100%")]
        public void FoundCmykValueIsTheNearestOne(string name)
        {
            Shade shade = ShadeTable.Pms.GetShade(IofColor.FromName(name));
            int[] found = GetPercents(shade.Cmyk).Select(percent => (int)Math.Round(percent)).ToArray();

            double FindSmallestDifference(int black)
            {
                int[] grid = Enumerable.Range(0, 21).Select(index => 5 * index).ToArray();
                return (from cyan in grid from magenta in grid from yellow in grid select shade.Color.GetDifference(PaperColorConverter.Instance.ToCielab(CmykColor.FromCmyk(cyan / 100F, magenta / 100F, yellow / 100F, black / 100F)))).Min();
            }
            Assert.That(FindSmallestDifference(found[3]), Is.GreaterThanOrEqualTo(shade.DifferenceOfCmyk));

            double sufficient = Math.Max(2, shade.DifferenceOfCmyk);
            for (int black = 0; black < found[3]; black += 5)
                Assert.That(FindSmallestDifference(black), Is.GreaterThan(sufficient), "with black " + black + " %");
        }

        /// <summary>The shade of an RGB value shows as the same value, and grey prints with black alone.</summary>
        [Test]
        public void ShadeOfAnRgbValueShowsAsTheValue()
        {
            foreach (int argb in new[] { 0x1A9933, 0xFF0000, 0x0000FF, 0xFFCC3B, 0xFFFFFF, 0x000000, 0x808080, 0x7F0A41 }) {
                Color rgb = Color.FromArgb(255, Color.FromArgb(argb));
                Shade shade = Shade.FromRgb(rgb);
                Assert.That(shade.Rgb, Is.EqualTo(rgb));
                Assert.That(GetLevels(shade.Color.ToRgb()), Is.EqualTo(GetLevels(rgb)).Within(1), "the color shows as " + rgb);
                bool isGrey = rgb.R == rgb.G && rgb.G == rgb.B;
                Assert.That(shade.Cmyk.Cyan + shade.Cmyk.Magenta + shade.Cmyk.Yellow == 0, Is.EqualTo(isGrey));
            }
        }

        private static double[] GetPercents(CmykColor value)
        {
            return new[] { value.Cyan, value.Magenta, value.Yellow, value.Black }.Select(share => 100.0 * share).ToArray();
        }

        private static int[] GetLevels(Color color)
        {
            return new int[] { color.R, color.G, color.B };
        }
    }
}
