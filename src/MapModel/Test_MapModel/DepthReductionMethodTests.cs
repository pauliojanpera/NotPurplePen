#if TEST
using System;
using System.Linq;
using NUnit.Framework;
using PurplePen.Graphics2D;

namespace PurplePen.MapModel.Tests
{
    // Tests of the depth reduction methods of the inks and the colorants: the threshold methods, the AM screens on the
    // grid of the device, and the method that reduces each colorant of an ink.
    [TestFixture]
    public class DepthReductionMethodTests
    {
        static readonly CmykColor Brown = CmykColor.FromCmyk(0, 0.56F, 1, 0.18F);

        [Test]
        public void AmScreenOfTheDefaultScreensMakesTheirArrays()
        {
            foreach (Colorant colorant in Colorant.ProcessColorants) {
                ThresholdMethod defaultMethod = (ThresholdMethod)DepthReductionMethod.OfProcessColorant(colorant);
                Assert.IsTrue(defaultMethod.IsAmScreen, colorant.Name);
                ThresholdMethod screen = ThresholdMethod.AmScreen("Same", defaultMethod.Frequency, defaultMethod.Angle, SpotFunction.Euclidean);
                Assert.AreEqual(defaultMethod.TileWidth, screen.TileWidth, colorant.Name);
                Assert.AreEqual(defaultMethod.TileHeight, screen.TileHeight, colorant.Name);
                CollectionAssert.AreEqual(defaultMethod.GetThresholds(), screen.GetThresholds(), colorant.Name);
            }
        }

        [Test]
        public void AmScreenTakesTheNearestLatticeOfTheGrid()
        {
            // 150 lines to an inch at 45 degrees is the vector (2.83, 2.83) of device pixels, whose nearest lattice is
            // (3, 3): 141.4 lines to an inch. The method keeps the frequency and the angle that it got.
            ThresholdMethod screen = ThresholdMethod.AmScreen("Lines", 150, 45, SpotFunction.Euclidean);
            Assert.AreEqual(150F, screen.Frequency);
            Assert.AreEqual(45F, screen.Angle);
            Assert.AreEqual("AM 141.4 lpi 45°", ThresholdMethod.ClusteredDotScreen(3, 3).Name);
            CollectionAssert.AreEqual(ThresholdMethod.ClusteredDotScreen(3, 3).GetThresholds(), screen.GetThresholds());

            // A lattice turned by 90 degrees is the same lattice.
            byte[] at15 = ThresholdMethod.AmScreen("15", 100, 15, SpotFunction.Euclidean).GetThresholds();
            CollectionAssert.AreEqual(ThresholdMethod.ClusteredDotScreen(6, 2).GetThresholds(), at15);
            CollectionAssert.AreEqual(at15, ThresholdMethod.AmScreen("105", 100, 105, SpotFunction.Euclidean).GetThresholds());
            CollectionAssert.AreEqual(at15, ThresholdMethod.AmScreen("-75", 100, -75, SpotFunction.Euclidean).GetThresholds());

            // A frequency above the grid gives the finest lattice.
            CollectionAssert.AreEqual(ThresholdMethod.ClusteredDotScreen(1, 0).GetThresholds(), ThresholdMethod.AmScreen("Fine", 1000, 80, SpotFunction.Euclidean).GetThresholds());
        }

        // On the grid of another device, an AM screen has the lattice nearest to its frequency and angle there: the same
        // lattice of squares of 1/600 in with one sample or with eight in each, and a finer one on 1200 samples to an inch in
        // both directions. An array that is given as such stays.
        [Test]
        public void AmScreenMakesItsArrayForTheGridOfADevice()
        {
            ThresholdMethod screen = ThresholdMethod.ClusteredDotScreen(6, 2);
            Assert.AreSame(screen, screen.OnGrid(1200, 600));
            foreach (var (across, down, width, height, levels) in new[] { (600, 600, 20, 20, 40), (4800, 600, 160, 20, 320), (600, 1200, 20, 40, 80), (1200, 1200, 40, 40, 160) }) {
                ThresholdMethod onGrid = (ThresholdMethod)screen.OnGrid(across, down);
                string grid = across + " × " + down;
                Assert.AreEqual(width, onGrid.TileWidth, grid);
                Assert.AreEqual(height, onGrid.TileHeight, grid);
                Assert.AreEqual(screen.Frequency, onGrid.Frequency, grid);
                Assert.AreEqual(screen.Angle, onGrid.Angle, grid);
                Assert.AreEqual(screen.Name, onGrid.Name, grid);
                Assert.AreNotEqual(screen, onGrid, grid);

                // A cell of the lattice has one sample of each level, so half the share inks half the samples of the tile.
                int inked = onGrid.GetThresholds().Count(threshold => threshold <= 128);
                Assert.AreEqual(width * height / 2, inked, (double)width * height / levels, grid);
            }

            ThresholdMethod array = new ThresholdMethod("Array", 2, 1, new byte[] { 1, 128 });
            Assert.AreSame(array, array.OnGrid(600, 600));
        }

        // The array of thresholds tiles the plane, also at negative places.
        [Test]
        public void ThresholdsOfARowTileThePlane()
        {
            ThresholdMethod method = new ThresholdMethod("Array", 3, 2, new byte[] { 1, 2, 3, 4, 5, 6 });
            byte[] row = new byte[8];
            method.CopyThresholds(-4, -1, row);
            CollectionAssert.AreEqual(new byte[] { 6, 4, 5, 6, 4, 5, 6, 4 }, row);
            for (int x = 0; x < row.Length; ++x)
                Assert.AreEqual(row[x], method.ThresholdAt(x - 4, -1));
        }

        [Test]
        public void AmScreenHasAFrequencyAndAnAngle()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => ThresholdMethod.AmScreen("None", 0, 45, SpotFunction.Euclidean));
            Assert.Throws<ArgumentOutOfRangeException>(() => ThresholdMethod.AmScreen("None", float.NaN, 45, SpotFunction.Euclidean));
            Assert.Throws<ArgumentOutOfRangeException>(() => ThresholdMethod.AmScreen("None", 100, float.PositiveInfinity, SpotFunction.Euclidean));
        }

        [Test]
        public void ColorantOfPlatePrintingHasTheMethodOfItsScreen()
        {
            Colorant brown = new Colorant("PMS471_Ruskea", Brown, new ColorantScreen(150, 45));
            ThresholdMethod method = (ThresholdMethod)brown.DepthReductionMethod;
            Assert.IsTrue(method.IsAmScreen);
            Assert.AreEqual(150F, method.Frequency);
            Assert.AreEqual(45F, method.Angle);
            Assert.AreEqual(SpotFunction.Euclidean, method.SpotFunction);
            Assert.AreSame(method, brown.DepthReductionMethod);

            Assert.IsNull(new Colorant("No screen", Brown, null).DepthReductionMethod);
            Assert.IsNull(new Colorant("No frequency", Brown, new ColorantScreen(0, 45)).DepthReductionMethod);
            foreach (Colorant colorant in Colorant.ProcessColorants)
                Assert.IsNull(colorant.DepthReductionMethod, colorant.Name);
        }

        [Test]
        public void InkWithAMethodKeepsItsMixture()
        {
            Ink ink = Ink.FromCmyk("Brown", 0, 0.56F, 1, 0.18F);
            DepthReductionMethod method = ThresholdMethod.AmScreen("Lines", 150, 45, SpotFunction.Euclidean);
            Ink withMethod = ink.WithDepthReductionMethod(method);
            Assert.IsNull(ink.DepthReductionMethod);
            Assert.AreSame(method, withMethod.DepthReductionMethod);
            Assert.AreNotSame(ink, withMethod);
            Assert.AreEqual(ink.Name, withMethod.Name);
            Assert.AreEqual(ink.ColoringTechnique, withMethod.ColoringTechnique);
            CollectionAssert.AreEqual(ink.Components, withMethod.Components);
        }

        [Test]
        public void TheMethodOfAnInkReducesAllItsColorants()
        {
            DepthReductionMethod method = ThresholdMethod.AmScreen("Lines", 150, 45, SpotFunction.Euclidean);
            Ink ink = Ink.FromCmyk("Brown", 0, 0.56F, 1, 0.18F).WithDepthReductionMethod(method);
            DepthReductionMethod[] methods = DepthReductionMethod.SelectMethods(ink, Colorant.ProcessColorants, DepthReductionMethod.OfProcessColorant);
            Assert.AreEqual(4, methods.Length);
            Assert.IsTrue(methods.All(selected => selected == method));
        }

        [Test]
        public void InkWithoutAMethodTakesTheMethodsOfItsColorants()
        {
            Ink green = Ink.FromCmyk("Green", 0.76F, 0, 0.91F, 0);
            DepthReductionMethod[] methods = DepthReductionMethod.SelectMethods(green, Colorant.ProcessColorants, DepthReductionMethod.OfProcessColorant);
            CollectionAssert.AreEqual(Colorant.ProcessColorants.Select(DepthReductionMethod.OfProcessColorant).ToArray(), methods);

            DepthReductionMethod lines = ThresholdMethod.AmScreen("Lines", 150, 45, SpotFunction.Euclidean);
            methods = DepthReductionMethod.SelectMethods(green, Colorant.ProcessColorants, colorant => (colorant == Colorant.Black) ? lines : DepthReductionMethod.OfProcessColorant(colorant));
            Assert.AreSame(lines, methods[3]);
            Assert.AreSame(DepthReductionMethod.OfProcessColorant(Colorant.Cyan), methods[0]);

            Colorant brown = new Colorant("PMS471_Ruskea", Brown, new ColorantScreen(150, 45));
            Ink spotInk = new Ink("Brown", ColoringTechnique.PlatePrinting, new[] { new InkComponent(brown, 1) });
            Assert.AreSame(brown.DepthReductionMethod, DepthReductionMethod.SelectMethods(spotInk, new[] { brown }, null)[0]);
        }

        [Test]
        public void ExportFailsForAColorantWithoutAMethod()
        {
            Colorant yellow = new Colorant("PMS136_Keltainen", CmykColor.FromCmyk(0, 0.27F, 0.79F, 0), null);
            Ink ink = new Ink("Yellow", ColoringTechnique.PlatePrinting, new[] { new InkComponent(yellow, 1) });
            MissingDepthReductionMethodException failure = Assert.Throws<MissingDepthReductionMethodException>(() => DepthReductionMethod.SelectMethods(ink, new[] { yellow }, colorant => null));
            Assert.AreSame(yellow, failure.Colorant);
            Assert.AreSame(ink, failure.Ink);
            StringAssert.Contains("PMS136_Keltainen", failure.Message);
            StringAssert.Contains("Yellow", failure.Message);

            failure = Assert.Throws<MissingDepthReductionMethodException>(() => DepthReductionMethod.SelectMethods(null, new[] { yellow }, null));
            Assert.IsNull(failure.Ink);
            StringAssert.Contains("PMS136_Keltainen", failure.Message);
        }

        [Test]
        public void ThresholdMethodsAreEqualByTheirNamesAndParameters()
        {
            Assert.AreEqual(ThresholdMethod.AmScreen("Lines", 150, 45, SpotFunction.Euclidean), ThresholdMethod.AmScreen("Lines", 150, 45, SpotFunction.Euclidean));
            Assert.AreNotEqual(ThresholdMethod.AmScreen("Lines", 150, 45, SpotFunction.Euclidean), ThresholdMethod.AmScreen("Areas", 150, 45, SpotFunction.Euclidean));
            Assert.AreNotEqual(ThresholdMethod.AmScreen("Lines", 150, 45, SpotFunction.Euclidean), ThresholdMethod.AmScreen("Lines", 151, 45, SpotFunction.Euclidean));

            ThresholdMethod array = new ThresholdMethod("Array", 2, 1, new byte[] { 1, 128 });
            Assert.AreEqual(array, new ThresholdMethod("Array", 2, 1, new byte[] { 1, 128 }));
            Assert.AreEqual(array.GetHashCode(), new ThresholdMethod("Array", 2, 1, new byte[] { 1, 128 }).GetHashCode());
            Assert.AreNotEqual(array, new ThresholdMethod("Array", 2, 1, new byte[] { 1, 129 }));
            Assert.AreNotEqual(array, new ThresholdMethod("Array", 1, 2, new byte[] { 1, 128 }));
            Assert.IsFalse(array.IsAmScreen);
        }
    }
}
#endif
