using System.Drawing;
using NUnit.Framework;

namespace Graphics2D.Tests
{
    using PurplePen.Graphics2D;

    // Tests of the color of a pen or of a brush, which is an RGB value or a CMYK value.
    [TestFixture]
    public class PaintColorTests
    {
        // A color converter that gives each CMYK value one color.
        private sealed class PinkColorConverter : IColorConverter
        {
            public Color ToColor(CmykColor cmykColor) => Color.HotPink;
        }

        [Test]
        public void DisplayShowsAnRgbValueAsItIs()
        {
            foreach (Color color in new[] { Color.Red, Color.DarkBlue, Color.FromArgb(64, 1, 128, 254), Color.White, Color.Black }) {
                Color shown = RgbColor.FromColor(color).ToDisplayColor(new PinkColorConverter());
                Assert.AreEqual(color.ToArgb(), shown.ToArgb());
            }
            Assert.AreEqual(Color.FromArgb(255, 255, 0, 128).ToArgb(), RgbColor.FromRgb(1.2F, -0.1F, 0.5F).ToDisplayColor(new PinkColorConverter()).ToArgb(), "values outside the range");
        }

        [Test]
        public void ConverterGivesTheColorOfACmykValue()
        {
            CmykColor green = CmykColor.FromCmyka(0.76F, 0, 0.91F, 0, 0.4F);
            Assert.AreEqual(Color.HotPink, green.ToDisplayColor(new PinkColorConverter()));
            Assert.AreEqual(Color.FromArgb(102, 61, 255, 23), green.ToDisplayColor(DisplayColorConverter.Instance));

            RgbColor onDisplay = DisplayColorConverter.ToRgb(CmykColor.FromCmyk(0, 0.56F, 1, 0.18F));
            Assert.AreEqual(0.82F, onDisplay.Red, 0.0001F);
            Assert.AreEqual(0.3608F, onDisplay.Green, 0.0001F);
            Assert.AreEqual(0, onDisplay.Blue);
        }

        [Test]
        public void IntensityMovesAColorTowardWhite()
        {
            PaintColor rgb = RgbColor.FromRgba(0, 0.5F, 1, 0.25F), cmyk = CmykColor.FromCmyka(1, 0.5F, 0, 0.2F, 0.25F);
            Assert.AreEqual(RgbColor.FromRgba(0.5F, 0.75F, 1, 0.25F), rgb.AtIntensity(0.5F));
            Assert.AreEqual(CmykColor.FromCmyka(0.5F, 0.25F, 0, 0.1F, 0.25F), cmyk.AtIntensity(0.5F));
            Assert.AreSame(rgb, rgb.AtIntensity(1));
            Assert.AreSame(cmyk, cmyk.AtIntensity(1));
        }

        [Test]
        public void ColorsAreEqualByTheirKindAndValues()
        {
            Assert.AreEqual(RgbColor.FromColor(Color.White), RgbColor.FromRgb(1, 1, 1));
            Assert.AreEqual(RgbColor.FromColor(Color.White).GetHashCode(), RgbColor.FromRgb(1, 1, 1).GetHashCode());
            Assert.AreNotEqual(RgbColor.FromRgb(1, 1, 1), RgbColor.FromRgba(1, 1, 1, 0.5F));
            Assert.AreEqual(CmykColor.FromCmyk(0, 0, 0, 1), CmykColor.FromCmyka(0, 0, 0, 1, 1));
            Assert.AreNotEqual(CmykColor.FromCmyk(0, 0, 0, 1), CmykColor.FromCmyk(1, 1, 1, 1));
            Assert.AreNotEqual(RgbColor.FromRgb(1, 1, 1), CmykColor.FromCmyk(0, 0, 0, 0), "the two whites");
        }
    }
}
