// ColorDefinitionsDialogViewModelTests.cs
//
// Tests that the color definition dialog shows the process colorants and the palette colors of the map with the depth
// reduction methods of the event, and gives back the methods of its rows.

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Tests the color definition dialog (ColorDefinitionsDialogViewModel) and its rows (ColorDefinitionRow).
    /// </summary>
    [TestFixture]
    public class ColorDefinitionsDialogViewModelTests
    {
        private static Controller.PaletteColorInfo PaletteColor(string name, short ocadId, float cyan, float magenta, float yellow, float black)
        {
            return new Controller.PaletteColorInfo { name = name, ocadId = ocadId, cmyk = CmykColor.FromCmyk(cyan, magenta, yellow, black) };
        }

        // The palette colors of a map, from top to bottom. The yellow is in the map twice with the same name and OCAD id.
        private static readonly Controller.PaletteColorInfo[] MapColors = {
            PaletteColor("Ruskea 100% - Viivakohde", 23, 0, 0.56F, 1, 0.18F),
            PaletteColor("Keltainen", 12, 0, 0.27F, 0.79F, 0),
            PaletteColor("Keltainen", 12, 0, 0.27F, 0.79F, 0),
        };

        [Test]
        public void RowsAreTheProcessColorantsAndThePaletteColorsWithTheMethodsOfTheEvent()
        {
            ThresholdMethod lines = ThresholdMethod.AmScreen("Lines", 150, 45, SpotFunction.Euclidean);
            ThresholdMethod black = ThresholdMethod.ClusteredDotScreen(4, 4);
            DepthReductionMethods methods = new DepthReductionMethods(new[] { new PaletteColorMethod("Ruskea 100% - Viivakohde", 23, lines) },
                                                                      new[] { new KeyValuePair<Colorant, DepthReductionMethod>(Colorant.Black, black) });
            ColorDefinitionsDialogViewModel vm = new ColorDefinitionsDialogViewModel();
            vm.SetColors(MapColors, methods);

            CollectionAssert.AreEqual(new[] { "C", "M", "Y", "K", "Ruskea 100% - Viivakohde", "Keltainen" }, vm.Rows.Select(row => row.Name).ToArray());
            Assert.IsTrue(vm.Rows.Take(4).All(row => row.IsProcessColorant));
            Assert.IsFalse(vm.Rows.Skip(4).Any(row => row.IsProcessColorant));
            Assert.AreSame(vm.Rows[0], vm.SelectedRow);

            ColorDefinitionRow brown = vm.Rows[4];
            Assert.IsTrue(brown.IsAmScreen);
            Assert.AreEqual(150m, brown.Frequency);
            Assert.AreEqual(45m, brown.Angle);
            Assert.AreEqual("Lines", brown.MethodName);
            Assert.AreEqual("23", brown.OcadIdText);
            Assert.AreEqual("0 56 100 18", brown.CmykText);

            ColorDefinitionRow processBlack = vm.Rows[3];
            Assert.IsTrue(processBlack.IsAmScreen);
            Assert.AreEqual("", processBlack.MethodName, "an AM screen named by its frequency and angle has no name of its own");
            Assert.AreEqual(black.Name, processBlack.MethodSummary);

            Assert.IsTrue(vm.Rows[5].HasNoMethod);
            Assert.AreEqual("", vm.Rows[5].MethodSummary);
            Assert.AreEqual(methods, vm.DepthReductionMethods, "the dialog gives back the methods that it shows");
        }

        [Test]
        public void TheMethodsAreThoseOfTheRows()
        {
            ColorDefinitionsDialogViewModel vm = new ColorDefinitionsDialogViewModel();
            vm.SetColors(MapColors, DepthReductionMethods.None);
            ColorDefinitionRow yellow = vm.Rows[5];
            yellow.IsAmScreen = true;
            yellow.Frequency = 100;
            yellow.Angle = 15;
            ColorDefinitionRow cyan = vm.Rows[0];
            cyan.IsAmScreen = true;
            cyan.MethodName = "Fine cyan";

            DepthReductionMethods methods = vm.DepthReductionMethods;
            ThresholdMethod yellowMethod = (ThresholdMethod)methods.GetMethodOfPaletteColor("Keltainen", 12);
            Assert.AreEqual("AM 100 lpi 15°", yellowMethod.Name);
            Assert.AreEqual(100F, yellowMethod.Frequency);
            Assert.AreEqual(15F, yellowMethod.Angle);
            Assert.AreEqual("Fine cyan", methods.GetMethodOfProcessColorant(Colorant.Cyan).Name);
            Assert.AreEqual(150F, ((ThresholdMethod)methods.GetMethodOfProcessColorant(Colorant.Cyan)).Frequency);
            Assert.IsNull(methods.GetMethodOfPaletteColor("Ruskea 100% - Viivakohde", 23));
            Assert.AreEqual(1, methods.MethodsOfPaletteColors.Count);

            yellow.HasNoMethod = true;
            Assert.IsNull(vm.DepthReductionMethods.GetMethodOfPaletteColor("Keltainen", 12));
        }

        [Test]
        public void AnArrayOfThresholdsWithoutAnImageIsNoMethod()
        {
            ColorDefinitionsDialogViewModel vm = new ColorDefinitionsDialogViewModel();
            vm.SetColors(MapColors, DepthReductionMethods.None);
            vm.Rows[4].IsThresholdArray = true;
            Assert.IsNull(vm.Rows[4].ToMethod());
            Assert.IsTrue(vm.DepthReductionMethods.IsEmpty);
        }

        [Test]
        public void AnArrayOfThresholdsKeepsItsNameAndThresholds()
        {
            ThresholdMethod array = new ThresholdMethod("Blue noise", 2, 1, new byte[] { 1, 200 });
            DepthReductionMethods methods = new DepthReductionMethods(new[] { new PaletteColorMethod("Keltainen", 12, array) }, null);
            ColorDefinitionsDialogViewModel vm = new ColorDefinitionsDialogViewModel();
            vm.SetColors(MapColors, methods);

            ColorDefinitionRow yellow = vm.Rows[5];
            Assert.IsTrue(yellow.IsThresholdArray);
            Assert.AreEqual("2 × 1", yellow.ThresholdArraySizeText);
            Assert.AreEqual("Blue noise", yellow.MethodSummary);
            Assert.AreEqual(methods, vm.DepthReductionMethods);
        }

        [Test]
        public void MethodsOfPaletteColorsThatTheMapDoesNotHaveStay()
        {
            PaletteColorMethod water = new PaletteColorMethod("Sininen", 31, ThresholdMethod.AmScreen("Water", 120, 15, SpotFunction.Euclidean));
            DepthReductionMethods methods = new DepthReductionMethods(new[] { water }, null);
            ColorDefinitionsDialogViewModel vm = new ColorDefinitionsDialogViewModel();
            vm.SetColors(MapColors, methods);

            Assert.AreEqual(6, vm.Rows.Count);
            Assert.AreEqual(methods, vm.DepthReductionMethods);
        }
    }
}
