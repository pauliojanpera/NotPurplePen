#if TEST
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using NUnit.Framework;
using PurplePen.Graphics2D;
using TestingUtils;
using static PurplePen.MapModel.Tests.MapFileTestUtil;

namespace PurplePen.MapModel.Tests
{
    // Tests of the colorants and the inks of palette colors: the map side, and the import and export of OCAD and Mapper
    // files. The Hakola test maps are one map in three formats, with eight spot colorants.
    [TestFixture]
    public class InkTests
    {
        const string MapperMap = "openmapper\\Hakola malli.omap";
        const string Ocad12Map = "ocadimport\\Hakola malli OCAD12.ocd";
        const string Ocad8Map = "ocadimport\\Hakola malli OCAD8.ocd";

        static readonly string[] SpotColorantNames = {
            "Process Musta", "PMS299_Sininen", "PMS471_Ruskea", "PMS361_Vihrea", "PMS136_Keltainen", "Violetti", "PMS428_Harmaa", "Oranssi"
        };

        static List<Colorant> SpotColorants(Map map)
        {
            using (map.Read())
                return map.AllColorants.Where(colorant => !colorant.IsProcessColorant).ToList();
        }

        static string Number(float value)
        {
            return value.ToString("0.####", CultureInfo.InvariantCulture);
        }

        static string DescribeCmyk(CmykColor cmyk)
        {
            return string.Join(",", new float[] { cmyk.Cyan, cmyk.Magenta, cmyk.Yellow, cmyk.Black }.Select(Number));
        }

        static string DescribeColorant(Colorant colorant)
        {
            string screen = colorant.Screen.HasValue ? Number(colorant.Screen.Value.Frequency) + "@" + Number(colorant.Screen.Value.Angle) : "none";
            return string.Format("colorant {0} {1} screen {2}{3}", colorant.Name, DescribeCmyk(colorant.Appearance), screen, colorant.IsProcessColorant ? " process" : "");
        }

        // The ink of a color that the rendering mode Colorants draws: its ink of the spot colorants of plate printing,
        // or its ink of the CMYK process colorants of laser printing when it has none.
        static Ink InkDrawnInTheRenderingModeColorants(SymColor color)
        {
            return color.GetInk(ColoringTechnique.PlatePrinting) ?? color.GetInk(ColoringTechnique.LaserPrinting);
        }

        static string DescribeComponents(Ink ink)
        {
            return string.Join(", ", ink.Components.Select(component => component.Colorant.Name + " " + Number(component.Factor)));
        }

        static string DescribeComponents(SymColor color)
        {
            return DescribeComponents(InkDrawnInTheRenderingModeColorants(color));
        }

        // A color: its name, its CMYK value, its overprint flag if asked, whether it is a spot colorant as such, and
        // the components of the ink that the rendering mode Colorants draws.
        static string DescribeColor(SymColor color, bool withOverprint)
        {
            string definition = (color.SpotColorant != null) ? "colorant " + color.SpotColorant.Name : (color.HasSpotDefinition ? "spot" : "process");
            return string.Format("color {0} {1}{2} {3}: {4}", color.Name, DescribeCmyk(color.CmykColor),
                                 withOverprint ? (color.OverPrint ? " overprint" : " knockout") : "", definition, DescribeComponents(color));
        }

        // The colorants of a map and every color, the top one first, as lines of text.
        static List<string> DescribeColorantsAndColors(Map map)
        {
            using (map.Read()) {
                return map.AllColorants.Select(DescribeColorant)
                    .Concat(map.AllColors.Reverse().Select(color => DescribeColor(color, true)))
                    .ToList();
            }
        }

        static string DescribeExpectedComponents(object[] colorantNamesAndFactors)
        {
            List<string> expected = new List<string>();
            for (int i = 0; i < colorantNamesAndFactors.Length; i += 2)
                expected.Add(colorantNamesAndFactors[i] + " " + Number(Convert.ToSingle(colorantNamesAndFactors[i + 1], CultureInfo.InvariantCulture)));
            return string.Join(", ", expected);
        }

        // The ink that the rendering mode Colorants draws of a color has the given colorants with the given factors.
        static void AssertComponents(SymColor color, params object[] colorantNamesAndFactors)
        {
            Assert.AreEqual(DescribeExpectedComponents(colorantNamesAndFactors), DescribeComponents(color), color.Name);
        }

        // The ink of a coloring technique of a color is named as the color, and has the given colorants with the given
        // factors.
        static void AssertInk(SymColor color, ColoringTechnique coloringTechnique, params object[] colorantNamesAndFactors)
        {
            Ink ink = color.GetInk(coloringTechnique);
            Assert.IsNotNull(ink, color.Name + ": " + coloringTechnique);
            Assert.AreEqual(coloringTechnique, ink.ColoringTechnique, color.Name);
            Assert.AreEqual(color.Name, ink.Name, color.Name + ": " + coloringTechnique);
            Assert.AreEqual(DescribeExpectedComponents(colorantNamesAndFactors), DescribeComponents(ink), color.Name + ": " + coloringTechnique);
        }

        static void AssertCmyk(SymColor color, float cyan, float magenta, float yellow, float black)
        {
            Assert.AreEqual(cyan, color.CmykColor.Cyan, 1E-6, color.Name);
            Assert.AreEqual(magenta, color.CmykColor.Magenta, 1E-6, color.Name);
            Assert.AreEqual(yellow, color.CmykColor.Yellow, 1E-6, color.Name);
            Assert.AreEqual(black, color.CmykColor.Black, 1E-6, color.Name);
        }

        // Two colors whose inks of the spot colorants of plate printing share a colorant, with at least one color between
        // them, have the same colorant object, which is a colorant of the map.
        static void AssertSameColorantInColorsApart(Map map, string colorName1, string colorName2, string colorantName)
        {
            List<SymColor> colors = ColorsTopFirst(map);
            SymColor color1 = colors.First(color => color.Name == colorName1);
            SymColor color2 = colors.Last(color => color.Name == colorName2);
            Assert.Greater(Math.Abs(colors.IndexOf(color1) - colors.IndexOf(color2)), 1, "The colors are not apart.");

            Colorant colorant1 = color1.GetInk(ColoringTechnique.PlatePrinting).Components.Single(component => component.Colorant.Name == colorantName).Colorant;
            Colorant colorant2 = color2.GetInk(ColoringTechnique.PlatePrinting).Components.Single(component => component.Colorant.Name == colorantName).Colorant;
            Assert.AreSame(colorant1, colorant2);
            Assert.AreSame(SpotColorants(map).Single(colorant => colorant.Name == colorantName), colorant1);
        }

        [Test]
        public void ProcessColorantsAlwaysExist()
        {
            Map map = new Map(new Skia_TextMetrics(), null);
            using (map.Read())
                CollectionAssert.AreEqual(new Colorant[] { Colorant.Cyan, Colorant.Magenta, Colorant.Yellow, Colorant.Black }, map.AllColorants);

            foreach (Map loaded in new Map[] { LoadMap(MapperMap), LoadMap(Ocad12Map), LoadMap(Ocad8Map) }) {
                using (loaded.Read())
                    CollectionAssert.AreEqual(Colorant.ProcessColorants, loaded.AllColorants.Take(4));
            }

            Assert.AreEqual("colorant Cyan 1,0,0,0 screen none process", DescribeColorant(Colorant.Cyan));
            Assert.AreEqual("colorant Black 0,0,0,1 screen none process", DescribeColorant(Colorant.Black));
        }

        [Test]
        public void ColorWithoutSpotDefinitionHasTheInkOfItsCmykValue()
        {
            SymColor color = new SymColor("Brown", 3, 0F, 0.56F, 1F, 0.18F, true);

            Assert.IsFalse(color.HasSpotDefinition);
            Assert.IsNull(color.SpotColorant);
            Assert.IsNull(color.GetInk(ColoringTechnique.PlatePrinting));
            AssertInk(color, ColoringTechnique.LaserPrinting, "Cyan", 0, "Magenta", 0.56, "Yellow", 1, "Black", 0.18);
            Ink ink = color.GetInk(ColoringTechnique.LaserPrinting);
            CollectionAssert.AreEqual(Colorant.ProcessColorants, ink.Components.Select(component => component.Colorant));
            CollectionAssert.AreEqual(new Ink[] { ink }, color.Inks);
        }

        [Test]
        public void ColorantsOfTheDisplayAndTheBaseColorsOfTheIofAreTheSameForAllMaps()
        {
            CollectionAssert.AreEqual(new string[] { "Red", "Green", "Blue" }, Colorant.DisplayColorants.Select(colorant => colorant.Name));
            CollectionAssert.AreEqual(new string[] { "Black", "Brown", "Yellow", "Blue", "Green", "Grey", "Green for Ski-O", "Purple", "Orange" },
                                      Colorant.IofBaseColors.Select(colorant => colorant.Name));
            foreach (Colorant colorant in Colorant.DisplayColorants.Concat(Colorant.IofBaseColors))
                Assert.IsFalse(colorant.IsProcessColorant || colorant.IsSpotColorant, colorant.Name);
            Assert.IsTrue(Colorant.IofBaseColors.All(baseColor => baseColor.Appearance == null && baseColor.ColoringTechnique == ColoringTechnique.IofBaseColors));

            // An ink can use them in each map, and they are no colorants that a map adds.
            SymColor brown = new SymColor("Brown 50%", 3, 0, 0.28F, 0.5F, 0.09F, false);
            brown.SetInk(Ink.FromRgb("Brown 50%", 0.91F, 0.655F, 0.455F));
            brown.SetInk(new Ink("Brown 50%", ColoringTechnique.IofBaseColors, new InkComponent[] { new InkComponent(Colorant.IofBrown, 0.5F) }));
            Map map = new Map(new Skia_TextMetrics(), null);
            using (map.Write()) {
                map.AddColor(brown);
                CollectionAssert.AreEqual(Colorant.ProcessColorants, map.AllColorants);
                Assert.Throws<MapUsageException>(() => map.AddSpotColorant(Colorant.IofBrown));
            }
            AssertInk(brown, ColoringTechnique.Display, "Red", 0.91, "Green", 0.655, "Blue", 0.455);
            AssertInk(brown, ColoringTechnique.IofBaseColors, "Brown", 0.5);
            CollectionAssert.AreEqual(new ColoringTechnique[] { ColoringTechnique.LaserPrinting, ColoringTechnique.Display, ColoringTechnique.IofBaseColors },
                                      brown.Inks.Select(ink => ink.ColoringTechnique));
        }

        // The sources of the inks of a color: the coloring technique of the ink from which that of laser printing and that
        // of the display are derived, or "given".
        static string DescribeSources(SymColor color)
        {
            return string.Join(", ", new ColoringTechnique[] { ColoringTechnique.LaserPrinting, ColoringTechnique.Display }
                .Select(coloringTechnique => coloringTechnique + " " + (color.GetInkSource(coloringTechnique)?.ToString() ?? "given")));
        }

        [Test]
        public void InkIsGivenOrDerivedFromAnotherInkOfItsColor()
        {
            Colorant purple = new Colorant("Purple", CmykColor.FromCmyk(0.3F, 1, 0, 0), null);
            SymColor color = new SymColor("Purple 50%", 12, 0.15F, 0.5F, 0, 0, true);

            // The CMYK value of a color is given, and its ink of the display is derived from it.
            Assert.AreEqual("LaserPrinting given, Display LaserPrinting", DescribeSources(color));
            Assert.IsNull(color.GetInk(ColoringTechnique.Display));

            // An ink is derived from another ink that the color has, and not from itself or from an ink of the base colors of the
            // IOF.
            Assert.Throws<InvalidOperationException>(() => color.DeriveInk(ColoringTechnique.Display, ColoringTechnique.PlatePrinting));
            Assert.Throws<ArgumentException>(() => color.DeriveInk(ColoringTechnique.LaserPrinting, ColoringTechnique.Display));
            Assert.Throws<ArgumentException>(() => color.DeriveInk(ColoringTechnique.Display, ColoringTechnique.Display));
            color.SetInk(new Ink("Purple 50%", ColoringTechnique.IofBaseColors, new InkComponent[] { new InkComponent(Colorant.IofPurple, 0.5F) }));
            Assert.Throws<ArgumentException>(() => color.DeriveInk(ColoringTechnique.Display, ColoringTechnique.IofBaseColors));

            // The derived ink of laser printing keeps its shares.
            color.SetSpotComposition(new InkComponent[] { new InkComponent(purple, 0.5F) });
            color.DeriveInk(ColoringTechnique.LaserPrinting, ColoringTechnique.PlatePrinting);
            color.DeriveInk(ColoringTechnique.Display, ColoringTechnique.PlatePrinting);
            Assert.AreEqual("LaserPrinting PlatePrinting, Display PlatePrinting", DescribeSources(color));
            AssertCmyk(color, 0.15F, 0.5F, 0, 0);
            Assert.AreEqual(DescribeSources(color), DescribeSources(new SymColor(color.Layer).CopyFrom(color)), "a copy");

            // Without their source, the CMYK value is given, and the ink of the display is derived from it.
            color.SetSpotComposition(null);
            Assert.AreEqual("LaserPrinting given, Display LaserPrinting", DescribeSources(color));

            // A given ink of the display can be the source of the CMYK value, and a new CMYK value is given.
            color.SetInk(Ink.FromRgb("Purple 50%", 0.85F, 0.5F, 1));
            color.DeriveInk(ColoringTechnique.LaserPrinting, ColoringTechnique.Display);
            Assert.AreEqual("LaserPrinting Display, Display given", DescribeSources(color));
            color.SetCMYK(0.2F, 0.6F, 0, 0.1F);
            Assert.AreEqual("LaserPrinting given, Display given", DescribeSources(color));
        }

        // A color converter of a drawing whose values are not those of the ink of the display.
        sealed class PinkColorConverter : IColorConverter
        {
            public Color ToColor(CmykColor cmykColor) => Color.HotPink;
        }

        // The color of a palette color on a display at an intensity: red, green and blue. The color converter of the drawing has no
        // effect on it.
        static string DescribeDisplayColor(SymColor color, float intensity = 1)
        {
            PaintColor value = color.ColorValue.AtIntensity(intensity);
            Color shown = value.ToDisplayColor(DisplayColorConverter.Instance);
            Assert.AreEqual(shown, value.ToDisplayColor(new PinkColorConverter()));
            return string.Format("{0},{1},{2}", shown.R, shown.G, shown.B);
        }

        [Test]
        public void DerivedInkOfTheDisplayHasTheRgbValueThatMapperDerives()
        {
            Colorant green = new Colorant("GREEN", CmykColor.FromCmyk(0.76F, 0, 0.91F, 0), null), brown = new Colorant("BROWN", CmykColor.FromCmyk(0, 0.56F, 1, 0.18F), null);
            SymColor greenAsSuch = new SymColor("Green", 1, 0.76F, 0, 0.91F, 0, false), mixture = new SymColor("Mixture", 2, 0.1F, 0.2F, 0.3F, 0, false);
            greenAsSuch.SetSpotColorant(green);
            mixture.SetSpotComposition(new InkComponent[] { new InkComponent(green, 0.3F), new InkComponent(brown, 0.5F) });
            Assert.AreEqual("230,204,178", DescribeDisplayColor(mixture), "the CMYK value");

            // From the spot colorants: the product of 1 - f(1 - r), where f is the share of a colorant and r its red. Without a palette
            // color of the map that is the colorant as such, r is that of its appearance.
            mixture.DeriveInk(ColoringTechnique.Display, ColoringTechnique.PlatePrinting);
            Assert.AreEqual("179,174,93", DescribeDisplayColor(mixture), "0.772 × 0.91, 1 × 0.6804 and 0.727 × 0.5");
            Assert.AreEqual("217,214,174", DescribeDisplayColor(mixture, 0.5F), "halfway to white");

            // With one, r is that of its ink of the display.
            greenAsSuch.SetInk(Ink.FromRgb("Green", 0.1F, 0.6F, 0.2F));
            Map map = new Map(new Skia_TextMetrics(), null);
            using (map.Write()) {
                map.AddSpotColorant(green);
                map.AddSpotColorant(brown);
                map.AddColor(greenAsSuch);
                map.AddColor(mixture);
                Assert.AreEqual("26,153,51", DescribeDisplayColor(greenAsSuch));
                Assert.AreEqual("169,153,97", DescribeDisplayColor(mixture), "0.73 × 0.91, 0.88 × 0.6804 and 0.76 × 0.5");
            }
        }

        // The Mapper test maps of the versions that are read have the RGB values that Mapper derived from CMYK values and from spot
        // colors.
        [Test]
        public void DerivedInksOfTheDisplayAreThoseThatMapperWrote()
        {
            Dictionary<string, int> comparedColors = new Dictionary<string, int> { { "cmyk", 0 }, { "spotcolor", 0 } };
            string folder = TestUtil.GetTestFile("openmapper");
            foreach (string path in Directory.GetFiles(folder, "*.omap").Concat(Directory.GetFiles(folder, "*.xmap")).Where(path => !path.Contains("_temp"))) {
                XElement document = XElement.Load(path);
                if ((int)document.Attribute("version") < 6)
                    continue;

                XElement colors = document.Descendants().First(element => element.Name.LocalName == "colors");
                Map map = ReadMap(path);
                using (map.Read()) {
                    foreach (XElement written in colors.Elements()) {
                        XElement rgb = written.Elements().FirstOrDefault(element => element.Name.LocalName == "rgb");
                        string method = (string)rgb?.Attribute("method");
                        if (method == null || !comparedColors.ContainsKey(method))
                            continue;

                        Ink ink = map.AllColors.Single(color => color.OcadId == (int)written.Attribute("priority")).GetDisplayInk();
                        foreach (Colorant colorant in Colorant.DisplayColorants)
                            Assert.AreEqual((float)rgb.Attribute(colorant.Name.Substring(0, 1).ToLowerInvariant()), ink.ShareOf(colorant), 1 / 255F, "{0}, {1}, {2}", path, ink.Name, colorant.Name);
                        ++comparedColors[method];
                    }
                }
            }
            Assert.Greater(comparedColors.Values.Min(), 500);
        }

        [Test]
        public void InkIsOneColorOnADisplayAndInLaserPrinting()
        {
            // The ink of the display is an RGB value, given or derived from the CMYK value, and the ink of laser printing is the CMYK
            // value. An ink of spot colorants is not one color.
            Colorant green = new Colorant("GREEN", CmykColor.FromCmyk(0.76F, 0, 0.91F, 0), null);
            SymColor color = new SymColor("Green", 1, 0.76F, 0, 0.91F, 0, false);
            Assert.AreEqual(DisplayColorConverter.ToRgb(CmykColor.FromCmyk(0.76F, 0, 0.91F, 0)), color.ColorValue);
            color.SetInk(Ink.FromRgb("Green", 0.1F, 0.6F, 0.2F));
            color.SetSpotColorant(green);

            Assert.AreEqual(RgbColor.FromRgb(0.1F, 0.6F, 0.2F), color.ColorValue);
            Assert.AreEqual(color.ColorValue, InksOfMaps.Display.GetInk(color).ToPaintColor());
            Assert.AreEqual(CmykColor.FromCmyk(0.76F, 0, 0.91F, 0), InksOfMaps.LaserPrinting.GetInk(color).ToPaintColor());
            Assert.AreSame(color.GetInk(ColoringTechnique.PlatePrinting), InksOfMaps.PlatePrinting.GetInk(color));
            Assert.IsNull(InksOfMaps.PlatePrinting.GetInk(color).ToPaintColor());

            SymColor withoutPlates = new SymColor("Blue", 2, 1, 0, 0, 0, false);
            Assert.AreSame(withoutPlates.GetInk(ColoringTechnique.LaserPrinting), InksOfMaps.PlatePrinting.GetInk(withoutPlates));
        }

        [Test]
        public void UndoOfAChangeOfAColorKeepsTheSourcesOfItsInks()
        {
            Colorant purple = new Colorant("Purple", CmykColor.FromCmyk(0.3F, 1, 0, 0), null);
            SymColor color = new SymColor("Purple 50%", 12, 0.15F, 0.5F, 0, 0, true);
            color.SetSpotComposition(new InkComponent[] { new InkComponent(purple, 0.5F) });
            color.DeriveInk(ColoringTechnique.LaserPrinting, ColoringTechnique.PlatePrinting);
            color.DeriveInk(ColoringTechnique.Display, ColoringTechnique.PlatePrinting);

            UndoMgr undoMgr = new UndoMgr(5);
            Map map = new Map(new Skia_TextMetrics(), null);
            using (map.Write()) {
                map.AddSpotColorant(purple);
                map.AddColor(color);
                map.UndoMgr = undoMgr;
            }
            string inks = DescribeColor(color, true);

            using (map.UndoableWrite("Change color"))
                map.ChangeColorAtIndex(0, color.Name, color.OcadId, 0.1F, 0.2F, 0.3F, 0.4F, color.OverPrint);
            Assert.AreEqual("LaserPrinting given, Display PlatePrinting", DescribeSources(color));

            using (map.Write())
                undoMgr.Undo();
            Assert.AreEqual("LaserPrinting PlatePrinting, Display PlatePrinting", DescribeSources(color));
            Assert.AreEqual(inks, DescribeColor(color, true));
        }

        [Test]
        public void ColorKeepsItsInksByTheirColoringTechnique()
        {
            Colorant purple = new Colorant("Purple", CmykColor.FromCmyk(0.3F, 1, 0, 0), null);
            SymColor color = new SymColor("Purple 50%", 12, 0.15F, 0.5F, 0, 0, true);
            color.SetSpotComposition(new InkComponent[] { new InkComponent(purple, 0.5F) });

            Ink inkOfCmykValue = color.GetInk(ColoringTechnique.LaserPrinting);
            Ink inkOfSpotColorants = color.GetInk(ColoringTechnique.PlatePrinting);
            AssertInk(color, ColoringTechnique.LaserPrinting, "Cyan", 0.15, "Magenta", 0.5, "Yellow", 0, "Black", 0);
            AssertInk(color, ColoringTechnique.PlatePrinting, "Purple", 0.5);
            CollectionAssert.AreEqual(new Ink[] { inkOfCmykValue, inkOfSpotColorants }, color.Inks);

            // A new CMYK value is a new ink of the CMYK process colorants of laser printing, whose shares the CMYK value
            // of the color gives, and the ink of the spot colorants stays.
            color.SetCMYK(0.2F, 0.6F, 0, 0.1F);
            AssertInk(color, ColoringTechnique.LaserPrinting, "Cyan", 0.2, "Magenta", 0.6, "Yellow", 0, "Black", 0.1);
            AssertCmyk(color, 0.2F, 0.6F, 0, 0.1F);
            Assert.AreSame(inkOfSpotColorants, color.GetInk(ColoringTechnique.PlatePrinting));

            // A copy has the same inks.
            SymColor copy = new SymColor(color.Layer).CopyFrom(color);
            Assert.AreSame(color.GetInk(ColoringTechnique.LaserPrinting), copy.GetInk(ColoringTechnique.LaserPrinting));
            Assert.AreSame(inkOfSpotColorants, copy.GetInk(ColoringTechnique.PlatePrinting));

            // Without a spot definition, the color has no ink of the spot colorants of plate printing.
            color.SetSpotComposition(null);
            Assert.IsNull(color.GetInk(ColoringTechnique.PlatePrinting));
            CollectionAssert.AreEqual(new Ink[] { color.GetInk(ColoringTechnique.LaserPrinting) }, color.Inks);
        }

        [Test]
        public void CmykValueOutsideTheSharesIsBounded()
        {
            SymColor color = new SymColor("Out of range", 1, 1.5F, -0.25F, float.NaN, 0.5F, false);

            AssertCmyk(color, 1, 0, 0, 0.5F);
            AssertInk(color, ColoringTechnique.LaserPrinting, "Cyan", 1, "Magenta", 0, "Yellow", 0, "Black", 0.5);
        }

        [Test]
        public void InkHasTheColorantsOfItsColoringTechnique()
        {
            Colorant gray = new Colorant("Gray", CmykColor.FromCmyk(0, 0, 0, 0.3F), null);

            Assert.Throws<ArgumentException>(() => new Ink("Gray", ColoringTechnique.LaserPrinting,
                Colorant.ProcessColorants.Take(3).Select(colorant => new InkComponent(colorant, 0)).Concat(new InkComponent[] { new InkComponent(gray, 1) })));
            Assert.Throws<ArgumentException>(() => new Ink("Black", ColoringTechnique.LaserPrinting, new InkComponent[] { new InkComponent(Colorant.Black, 1) }));
            Assert.Throws<ArgumentException>(() => new Ink("Gray", ColoringTechnique.PlatePrinting,
                new InkComponent[] { new InkComponent(gray, 1), new InkComponent(gray, 0.5F) }));

            Assert.Throws<ArgumentException>(() => new Ink("Red", ColoringTechnique.Display, new InkComponent[] { new InkComponent(Colorant.Red, 1) }));
            Assert.Throws<ArgumentException>(() => new Ink("Brown", ColoringTechnique.PlatePrinting, new InkComponent[] { new InkComponent(Colorant.IofBrown, 1) }));

            Ink ink = new Ink("Gray 50%", ColoringTechnique.PlatePrinting, new InkComponent[] { new InkComponent(gray, 0.5F) });
            Assert.AreEqual(0.5F, ink.ShareOf(gray));
            Assert.AreEqual(0F, ink.ShareOf(Colorant.Black));
            Assert.AreEqual("Gray 50%", ink.Name);

            // Plate printing prints the process colorants from plates too, but a spot definition has none of them.
            Ink withBlack = new Ink("Gray 50% and black", ColoringTechnique.PlatePrinting, new InkComponent[] { new InkComponent(gray, 0.5F), new InkComponent(Colorant.Black, 1) });
            Assert.AreEqual(1F, withBlack.ShareOf(Colorant.Black));
            Assert.Throws<ArgumentException>(() => new SymColor("Gray 50% and black", 1, 0, 0, 0, 1, false).SetInk(withBlack));
        }

        // A colorant whose CMYK value does not grow evenly has it at steps of its share, and an ink can have a CMYK value of its own,
        // which its colorants do not give. Both are asked for when they are used.
        [Test]
        public void AppearanceCanBeGivenByTheShareAndByTheInk()
        {
            List<float> askedShares = new List<float>();
            Colorant green = new Colorant("GREEN", 4, share => {
                askedShares.Add(share);
                return CmykColor.FromCmyk(share * share, 0, share, 0);
            });
            int inksAskedFor = 0;
            Ink olive = new Ink("Olive", new InkComponent[] { new InkComponent(green, 0.5F), new InkComponent(Colorant.Black, 0.1F) }, () => {
                ++inksAskedFor;
                return CmykColor.FromCmyk(0.4F, 0.3F, 1, 0);
            }).WithDepthReductionMethod(null);
            Assert.AreEqual(0, askedShares.Count + inksAskedFor);

            Assert.AreEqual("1,0,1,0", DescribeCmyk(green.Appearance));
            Assert.AreEqual("0.25,0,0.5,0", DescribeCmyk(green.GetAppearance(0.5F)));
            Assert.AreEqual("0.4063,0,0.625,0", DescribeCmyk(green.GetAppearance(0.625F)), "halfway between two steps");
            CollectionAssert.AreEqual(new float[] { 0, 0.25F, 0.5F, 0.75F, 1 }, askedShares);
            Assert.AreEqual("0.4,0.3,1,0", DescribeCmyk(olive.OwnAppearance));
            Assert.AreEqual("0.4,0.3,1,0", DescribeCmyk(olive.OwnAppearance));
            Assert.AreEqual(1, inksAskedFor);

            Colorant even = new Colorant("BROWN", CmykColor.FromCmyk(0, 0.56F, 1, 0.18F), null);
            Assert.AreEqual("0,0.28,0.5,0.09", DescribeCmyk(even.GetAppearance(0.5F)));
            Assert.AreEqual(2, even.Appearances.Count);
            Assert.IsNull(new Ink("Brown", ColoringTechnique.PlatePrinting, new InkComponent[] { new InkComponent(even, 1) }).OwnAppearance);
        }

        [TestCase(MapperMap)]
        [TestCase(Ocad12Map)]
        [TestCase(Ocad8Map)]
        public void ImportGivesEachColorTheInksOfItsSpotDefinitionAndOfItsCmykValue(string fileName)
        {
            Map map = LoadMap(fileName);
            foreach (SymColor color in ColorsTopFirst(map)) {
                Ink inkOfCmykValue = color.GetInk(ColoringTechnique.LaserPrinting);
                Assert.IsNotNull(inkOfCmykValue, color.Name);
                Assert.AreEqual(color.Name, inkOfCmykValue.Name);
                CollectionAssert.AreEqual(new float[] { color.CmykColor.Cyan, color.CmykColor.Magenta, color.CmykColor.Yellow, color.CmykColor.Black },
                                          Colorant.ProcessColorants.Select(inkOfCmykValue.ShareOf), color.Name);

                Ink inkOfSpotColorants = color.GetInk(ColoringTechnique.PlatePrinting);
                Assert.AreEqual(color.HasSpotDefinition, inkOfSpotColorants != null, color.Name);
                if (inkOfSpotColorants != null) {
                    Assert.AreEqual(color.Name, inkOfSpotColorants.Name);
                    Assert.IsTrue(inkOfSpotColorants.Components.All(component => !component.Colorant.IsProcessColorant), color.Name);
                }
            }

            // A color without a spot definition has the ink of its CMYK value alone.
            SymColor brown = ColorNamed(map, "Ruskea 100%  - Pistekohde");
            Assert.IsNull(brown.GetInk(ColoringTechnique.PlatePrinting));
            AssertInk(brown, ColoringTechnique.LaserPrinting, "Cyan", 0, "Magenta", 0.56, "Yellow", 1, "Black", 0.18);
        }

        [Test]
        public void MissingComponentIsNotFactorZero()
        {
            Colorant blue = new Colorant("Blue", CmykColor.FromCmyk(0.87F, 0.185F, 0, 0), null);
            Colorant green = new Colorant("Green", CmykColor.FromCmyk(0.76F, 0, 0.91F, 0), new ColorantScreen(150, 45));
            SymColor white = new SymColor("White for blue", 1, 0, 0, 0, 0, false);
            white.SetSpotComposition(new InkComponent[] { new InkComponent(blue, 0), new InkComponent(blue, 1) });

            Assert.IsTrue(white.HasSpotDefinition);
            AssertInk(white, ColoringTechnique.PlatePrinting, "Blue", 0);
            Assert.IsFalse(white.GetInk(ColoringTechnique.PlatePrinting).Components.Any(component => component.Colorant == green));
            AssertCmyk(white, 0, 0, 0, 0);

            white.SetSpotComposition(new InkComponent[0]);
            Assert.IsFalse(white.HasSpotDefinition);

            Assert.Throws<ArgumentOutOfRangeException>(() => new InkComponent(blue, 1.5F));
            Assert.Throws<ArgumentOutOfRangeException>(() => new InkComponent(blue, float.NaN));
            Assert.Throws<ArgumentException>(() => white.SetSpotComposition(new InkComponent[] { new InkComponent(Colorant.Cyan, 1) }));
            Assert.Throws<ArgumentException>(() => white.SetSpotColorant(Colorant.Black));
            Assert.AreEqual(0F, InkComponent.BoundFactor(float.NaN));
            Assert.AreEqual(1F, InkComponent.BoundFactor(1.01F));
        }

        [Test]
        public void SpotColorantIsPaletteEntryAtFullTone()
        {
            Colorant purple = new Colorant("Purple", CmykColor.FromCmyk(0.3F, 1, 0, 0), new ColorantScreen(150, 45));
            SymColor color = new SymColor("Purple", 41, 0.3F, 1, 0, 0, true);
            color.SetSpotColorant(purple);

            Assert.IsTrue(color.HasSpotDefinition);
            Assert.AreSame(purple, color.SpotColorant);
            AssertInk(color, ColoringTechnique.PlatePrinting, "Purple", 1);
        }

        [Test]
        public void ColorUsesOnlyColorantsOfItsMap()
        {
            Map map = new Map(new Skia_TextMetrics(), null);
            Colorant gray = new Colorant("Gray", CmykColor.FromCmyk(0, 0, 0, 0.3F), null);
            SymColor color = new SymColor("Gray 50%", 31, 0, 0, 0, 0.15F, false);
            color.SetSpotComposition(new InkComponent[] { new InkComponent(gray, 0.5F) });

            using (map.Write()) {
                Assert.Throws<MapUsageException>(() => map.AddColor(new SymColor(color.Layer).CopyFrom(color)));

                map.AddSpotColorant(gray);
                SymColor added = map.AddColor(color);
                Assert.Throws<MapUsageException>(() => map.AddSpotColorant(gray));
                Assert.Throws<MapUsageException>(() => map.AddSpotColorant(Colorant.Yellow));
                Assert.Throws<MapUsageException>(() => map.RemoveSpotColorant(gray));

                map.RemoveColorAtIndex(map.AllColors.ToList().IndexOf(added));
                map.RemoveSpotColorant(gray);
                CollectionAssert.AreEqual(Colorant.ProcessColorants, map.AllColorants);
            }
        }

        [Test]
        public void CloneKeepsColorantsAndInks()
        {
            Map map = LoadMap(MapperMap);
            Map clone;
            using (map.Read())
                clone = map.Clone(new Map.CloneOptions() { CloneColors = true });

            CollectionAssert.AreEqual(DescribeColorantsAndColors(map), DescribeColorantsAndColors(clone));
            CollectionAssert.AreEqual(SpotColorants(map), SpotColorants(clone));
        }

        [Test]
        public void MapperImportReadsSpotColorsAsColorants()
        {
            Map map = LoadMap(MapperMap);
            List<Colorant> colorants = SpotColorants(map);
            List<SymColor> colors = ColorsTopFirst(map);

            CollectionAssert.AreEqual(SpotColorantNames, colorants.Select(colorant => colorant.Name));
            Assert.AreEqual("colorant PMS299_Sininen 0.87,0.185,0,0 screen none", DescribeColorant(colorants[1]));
            Assert.AreEqual(74 + 1, colors.Count);  // one extra for registration black.

            // The spot colors as such are the colorants, at the bottom of the palette.
            for (int i = 0; i < colorants.Count; ++i) {
                SymColor color = colors[colors.Count - colorants.Count + i];
                Assert.AreSame(colorants[i], color.SpotColorant);
                Assert.IsTrue(color.OverPrint, color.Name);
            }

            AssertComponents(ColorNamed(map, "#ffffff"), "Process Musta", 0);
            AssertComponents(ColorNamed(map, "Musta 100%"), "Process Musta", 1);
            AssertComponents(colors.First(color => color.Name == "Ruskea 50% - Aluekohde"),
                             "Process Musta", 0, "PMS471_Ruskea", 0.5, "PMS361_Vihrea", 0, "PMS136_Keltainen", 0);
            AssertComponents(ColorNamed(map, "Vihreä 100% + 50% Musta Viivakohde"), "Process Musta", 0.5, "PMS361_Vihrea", 1);
            AssertCmyk(colors.First(color => color.Name == "Sininen 70% - Aluekohde"), 0.7F, 0, 0, 0);

            // Registration black is all the spot colorants at full tone.
            Assert.AreEqual("Registration black", colors[0].Name);
            AssertComponents(colors[0], SpotColorantNames.SelectMany(name => new object[] { name, 1 }).ToArray());

            AssertSameColorantInColorsApart(map, "Sininen 100% - Aluekohde", "Sininen 100% - Aluekohde", "PMS299_Sininen");
            AssertSameColorantInColorsApart(map, "Musta 100%", "Musta Viljelty maa", "Process Musta");
        }

        [Test]
        public void MapperColorOverprintsOnlyWithSpotDefinitionAndNoKnockout()
        {
            Map map = LoadMap(MapperMap);

            // A spot definition without knockout.
            Assert.IsTrue(ColorNamed(map, "Musta 100%").OverPrint);
            Assert.IsTrue(ColorNamed(map, "Sininen 100% - Pohjoisviiva").OverPrint);

            // A spot definition with knockout.
            Assert.IsFalse(ColorNamed(map, "Sininen 100% - Pistekohde").OverPrint);
            Assert.IsFalse(ColorNamed(map, "#000000").OverPrint);

            // No spot definition: Mapper knocks it out.
            SymColor brown = ColorNamed(map, "Ruskea 100%  - Pistekohde");
            Assert.IsFalse(brown.HasSpotDefinition);
            Assert.IsFalse(brown.OverPrint);
            AssertCmyk(brown, 0, 0.56F, 1, 0.18F);
            AssertComponents(brown, "Cyan", 0, "Magenta", 0.56, "Yellow", 1, "Black", 0.18);
            Assert.IsFalse(ColorNamed(map, "SININEN").OverPrint);
        }

        [Test]
        public void MapperImportGivesTheKnockoutToColorsWithSpotDefinition()
        {
            Map map = LoadMap(MapperMap);

            // A spot definition with knockout erases the colorants that the color has no component for.
            Assert.IsTrue(ColorNamed(map, "Sininen 100% - Pistekohde").Knockout);
            Assert.IsTrue(ColorNamed(map, "#000000").Knockout);

            // A spot definition without knockout, and a color without a spot definition, which Mapper leaves out of the
            // separations of its spot colorants.
            Assert.IsFalse(ColorNamed(map, "Musta 100%").Knockout);
            Assert.IsFalse(ColorNamed(map, "Ruskea 100%  - Pistekohde").Knockout);

            // OCAD has no knockout: its separations are erased by a share of 0.
            Assert.IsFalse(ColorsTopFirst(LoadMap(Ocad12Map)).Any(color => color.Knockout));
        }

        [Test]
        public void Ocad12ImportReadsSeparationsAsColorants()
        {
            Map map = LoadMap(Ocad12Map);
            List<Colorant> colorants = SpotColorants(map);
            List<SymColor> colors = ColorsTopFirst(map);

            CollectionAssert.AreEqual(SpotColorantNames, colorants.Select(colorant => colorant.Name));
            Assert.AreEqual("colorant PMS299_Sininen 0.87,0.185,0,0 screen none", DescribeColorant(colorants[1]));
            Assert.AreEqual(67, colors.Count);

            // Registration black is in all the spot color separations.
            Assert.AreEqual("Registration black (all printed colors)", colors[0].Name);
            Assert.IsTrue(colors[0].OverPrint);
            AssertComponents(colors[0], SpotColorantNames.SelectMany(name => new object[] { name, 1 }).ToArray());

            AssertComponents(ColorNamed(map, "#ffffff"), "Process Musta", 0);
            AssertComponents(ColorNamed(map, "Musta 100%"), "Process Musta", 1);
            Assert.IsTrue(ColorNamed(map, "Musta 100%").OverPrint);
            SymColor brown50 = colors.First(color => color.Name == "Ruskea 50% - Aluekohde");
            AssertComponents(brown50, "Process Musta", 0, "PMS471_Ruskea", 0.5, "PMS361_Vihrea", 0, "PMS136_Keltainen", 0);
            Assert.IsFalse(brown50.OverPrint);
            AssertCmyk(brown50, 0, 0.28F, 0.5F, 0.09F);

            // An overprinted color without spot color separations.
            SymColor brown = ColorNamed(map, "Ruskea 100%  - Pistekohde");
            Assert.IsFalse(brown.HasSpotDefinition);
            Assert.IsTrue(brown.OverPrint);
            AssertComponents(brown, "Cyan", 0, "Magenta", 0.56, "Yellow", 1, "Black", 0.18);

            AssertSameColorantInColorsApart(map, "Sininen 100% - Aluekohde", "Sininen 100% - Aluekohde", "PMS299_Sininen");
        }

        [Test]
        public void Ocad8ImportReadsSeparationsAsColorants()
        {
            Map map = LoadMap(Ocad8Map);
            List<Colorant> colorants = SpotColorants(map);
            List<SymColor> colors = ColorsTopFirst(map);

            // OCAD 8 keeps 15 characters of the name of a spot color separation.
            CollectionAssert.AreEqual(SpotColorantNames.Select(name => name.Substring(0, Math.Min(15, name.Length))), colorants.Select(colorant => colorant.Name));
            Assert.AreEqual("colorant PMS299_Sininen 0.87,0.185,0,0 screen none", DescribeColorant(colorants[1]));
            Assert.AreEqual(67, colors.Count);

            AssertComponents(colors[0], colorants.SelectMany(colorant => new object[] { colorant.Name, 1 }).ToArray());

            // The shares are in the order of the spot color separations. 255 is no share, and 0 is a share of 0.
            SymColor brown50 = colors.First(color => color.Name == "Ruskea 50% - Aluekohde");
            AssertComponents(brown50, "Process Musta", 0, "PMS471_Ruskea", 0.5, "PMS361_Vihrea", 0, "PMS136_Keltaine", 0);
            AssertComponents(ColorNamed(map, "#ffffff"), "Process Musta", 0);
            AssertComponents(colors.First(color => color.Name == "Sininen 70% - Aluekohde"),
                             "PMS299_Sininen", 0.7, "PMS471_Ruskea", 0, "PMS361_Vihrea", 0, "PMS136_Keltaine", 0);
            Assert.IsFalse(ColorNamed(map, "Ruskea 100%  - Pistekohde").HasSpotDefinition);

            AssertSameColorantInColorsApart(map, "Sininen 100% - Aluekohde", "Sininen 100% - Aluekohde", "PMS299_Sininen");
        }

        [Test]
        public void OcadImportReadsScreens()
        {
            // An OCAD 7 map whose spot color separations have screens: 150 lines per inch at 45 degrees, yellow at 30
            // degrees.
            List<Colorant> colorants = SpotColorants(LoadMap("io\\isomarea.ocd"));
            Assert.AreEqual("colorant Black 0,0,0,1 screen 150@45", DescribeColorant(colorants[0]));
            Assert.AreEqual("colorant Yellow 0,0.275,0.79,0 screen 150@30", DescribeColorant(colorants[4]));

            // The Mapper map of the same symbol set.
            List<Colorant> mapperColorants = SpotColorants(LoadMap("openmapper\\overprinting.omap"));
            Assert.AreEqual("colorant Yellow 0,0.275,0.79,0 screen 150@30", DescribeColorant(mapperColorants[4]));
        }

        [TestCase(MapperMap, MapFileFormatKind.OpenMapper, 9)]
        [TestCase(Ocad12Map, MapFileFormatKind.OCAD, 12)]
        [TestCase(Ocad12Map, MapFileFormatKind.OCAD, 2018)]
        [TestCase(Ocad8Map, MapFileFormatKind.OCAD, 8)]
        [TestCase("io\\isomarea.ocd", MapFileFormatKind.OCAD, 7)]
        [TestCase("openmapper\\overprinting.omap", MapFileFormatKind.OpenMapper, 9)]
        public void RoundTripKeepsColorantsAndInks(string fileName, MapFileFormatKind kind, int version)
        {
            Map map = LoadMap(fileName);
            Map newMap = WriteAndRead(map, fileName, Format(kind, version));

            CollectionAssert.AreEqual(DescribeColorantsAndColors(map), DescribeColorantsAndColors(newMap));
        }

        [Test]
        public void MapperToOcadKeepsColorantsAndInks()
        {
            Map map = LoadMap(MapperMap);
            Map ocadMap = WriteAndRead(ColorsOnly(map), MapperMap, Format(MapFileFormatKind.OCAD, 12));

            CollectionAssert.AreEqual(SpotColorants(map).Select(DescribeColorant), SpotColorants(ocadMap).Select(DescribeColorant));

            // The spot colors as such below the other colors, which no symbol uses, are spot color separations only.
            // Each other color keeps its ink components.
            List<SymColor> colors = ColorsTopFirst(map);
            List<SymColor> ocadColors = ColorsTopFirst(ocadMap);
            Assert.AreEqual(colors.Count - SpotColorantNames.Length, ocadColors.Count);
            CollectionAssert.AreEqual(colors.Take(ocadColors.Count).Select(DescribeComponents), ocadColors.Select(DescribeComponents));
            CollectionAssert.AreEqual(colors.Take(ocadColors.Count).Select(color => color.OverPrint), ocadColors.Select(color => color.OverPrint));
        }

        [Test]
        public void OcadToMapperKeepsColorantsAndInks()
        {
            Map map = LoadMap(Ocad12Map);
            Map mapperMap = WriteAndRead(map, Ocad12Map, Format(MapFileFormatKind.OpenMapper, 9));

            CollectionAssert.AreEqual(SpotColorants(map).Select(DescribeColorant), SpotColorants(mapperMap).Select(DescribeColorant));

            // Mapper keeps each spot color separation as a spot color as such, below the other colors. Registration
            // black is Mapper's own, and the other colors keep their ink components.
            List<SymColor> colors = ColorsTopFirst(map);
            List<SymColor> mapperColors = ColorsTopFirst(mapperMap);
            int inkCount = SpotColorantNames.Length;
            Assert.AreEqual(colors.Count + inkCount, mapperColors.Count);
            CollectionAssert.AreEqual(SpotColorants(mapperMap), mapperColors.Skip(mapperColors.Count - inkCount).Select(color => color.SpotColorant));
            Assert.AreEqual(DescribeComponents(colors[0]), DescribeComponents(mapperColors[0]));
            CollectionAssert.AreEqual(colors.Skip(1).Select(DescribeComponents), mapperColors.Skip(1).Take(colors.Count - 1).Select(DescribeComponents));

            // And back: the spot colors as such are spot color separations again.
            Map ocadMap = WriteAndRead(ColorsOnly(mapperMap), Ocad12Map, Format(MapFileFormatKind.OCAD, 2018));
            CollectionAssert.AreEqual(SpotColorants(map).Select(DescribeColorant), SpotColorants(ocadMap).Select(DescribeColorant));
            CollectionAssert.AreEqual(colors.Skip(1).Select(DescribeComponents), ColorsTopFirst(ocadMap).Skip(1).Select(DescribeComponents));
        }

        // The elements of the colors of a Mapper file, in the order of the file, the top one first.
        static List<XmlElement> ReadColorElements(string path)
        {
            XmlDocument document = new XmlDocument();
            document.Load(path);
            return document.GetElementsByTagName("color").Cast<XmlElement>().ToList();
        }

        // The values of an element of a Mapper file.
        static string DescribeValues(XmlElement element, params string[] names)
        {
            return string.Join(",", names.Select(name => Number(float.Parse(element.GetAttribute(name), CultureInfo.InvariantCulture))));
        }

        // The element of a color that has a name, for example cmyk or rgb.
        static XmlElement ValueElement(XmlElement color, string name)
        {
            return color.GetElementsByTagName(name).Cast<XmlElement>().Single();
        }

        // The CMYK value and the RGB value of the element of a color, each with the method that gives it. The RGB value is
        // left out when it is derived.
        static string DescribeColorElement(XmlElement color)
        {
            XmlElement cmyk = ValueElement(color, "cmyk"), rgb = ValueElement(color, "rgb");
            return string.Format("{0}: cmyk {1} {2}, rgb {3}{4}", color.GetAttribute("name"), cmyk.GetAttribute("method"), DescribeValues(color, "c", "m", "y", "k"),
                                 rgb.GetAttribute("method"), rgb.GetAttribute("method") == "custom" ? " " + DescribeValues(rgb, "r", "g", "b") : "");
        }

        // The Mapper files have each way in which Mapper gives a CMYK value and an RGB value: custom, from the spot colors,
        // and the RGB value from the CMYK value.
        [TestCase(MapperMap)]
        [TestCase("openmapper\\GeorefTemplate.omap")]
        [TestCase("openmapper\\HG_Mar28.omap")]
        [TestCase("openmapper\\NSeattleCollege.omap")]
        public void MapperFileKeepsWhichInksAreGivenAndWhichAreDerived(string fileName)
        {
            List<XmlElement> elements = ReadColorElements(TestUtil.GetTestFile(fileName));
            Map map = LoadMap(fileName);
            List<SymColor> colors = ColorsTopFirst(map).Skip(1).ToList();  // without registration black.
            Assert.AreEqual(elements.Count, colors.Count);

            Dictionary<string, string> sourcesOfMethods = new Dictionary<string, string> { { "custom", "given" }, { "spotcolor", "PlatePrinting" }, { "cmyk", "LaserPrinting" } };
            for (int i = 0; i < elements.Count; ++i) {
                XmlElement rgb = ValueElement(elements[i], "rgb");
                string rgbMethod = rgb.GetAttribute("method");
                Assert.AreEqual("LaserPrinting " + sourcesOfMethods[ValueElement(elements[i], "cmyk").GetAttribute("method")] + ", Display " + sourcesOfMethods[rgbMethod],
                                DescribeSources(colors[i]), colors[i].Name);
                if (rgbMethod == "custom")
                    AssertInk(colors[i], ColoringTechnique.Display, "Red", rgb.GetAttribute("r"), "Green", rgb.GetAttribute("g"), "Blue", rgb.GetAttribute("b"));
            }

            string path = WriteMap(map, fileName, Format(MapFileFormatKind.OpenMapper, 9));
            CollectionAssert.AreEqual(elements.Select(DescribeColorElement), ReadColorElements(path).Select(DescribeColorElement));
        }

        [Test]
        public void MapperColorCanDeriveItsCmykValueFromItsRgbValue()
        {
            Map map = new Map(new Skia_TextMetrics(), null);
            using (map.Write()) {
                SymColor color = new SymColor("Green", 0, 0.76F, 0, 0.91F, 0, false);
                color.SetInk(Ink.FromRgb("Green", 0.24F, 1, 0.09F));
                color.DeriveInk(ColoringTechnique.LaserPrinting, ColoringTechnique.Display);
                map.AddColor(color);
            }

            string path = WriteMap(map, MapperMap, Format(MapFileFormatKind.OpenMapper, 9));
            Assert.AreEqual("Green: cmyk rgb 0.76,0,0.91,0, rgb custom 0.24,1,0.09", DescribeColorElement(ReadColorElements(path).Single()));
            SymColor read = ColorNamed(ReadMap(path), "Green");
            Assert.AreEqual("LaserPrinting Display, Display given", DescribeSources(read));
            AssertCmyk(read, 0.76F, 0, 0.91F, 0);
        }

        [Test]
        public void MapperExportNumbersColorsByPlace()
        {
            // Mapper finds the color of an id, and the spot color of a component, at that place in the color list.
            Map map = LoadMap(MapperMap);
            string fileName = Path.ChangeExtension(TestUtil.GetTestFile(MapperMap), null) + " places_temp.omap";
            InputOutput.WriteFile(fileName, map, Format(MapFileFormatKind.OpenMapper, 9));

            List<XmlElement> colorElements = ReadColorElements(fileName);

            Assert.AreEqual(74, colorElements.Count);
            for (int place = 0; place < colorElements.Count; ++place)
                Assert.AreEqual(place.ToString(CultureInfo.InvariantCulture), colorElements[place].GetAttribute("priority"));

            foreach (XmlElement component in colorElements.SelectMany(element => element.GetElementsByTagName("component").Cast<XmlElement>())) {
                int spotColor = int.Parse(component.GetAttribute("spotcolor"), CultureInfo.InvariantCulture);
                Assert.AreEqual(1, colorElements[spotColor].GetElementsByTagName("namedcolor").Count);
            }

            XmlElement brown50 = colorElements.First(element => element.GetAttribute("name") == "Ruskea 50% - Aluekohde");
            Assert.AreEqual("true", ValueElement(brown50, "spotcolors").GetAttribute("knockout"));
            XmlElement brown = colorElements.Single(element => element.GetAttribute("name") == "Ruskea 100%  - Pistekohde");
            Assert.AreEqual(0, brown.GetElementsByTagName("spotcolors").Count);
        }
    }
}
#endif
