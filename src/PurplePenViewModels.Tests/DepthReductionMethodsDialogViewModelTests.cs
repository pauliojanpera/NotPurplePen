// DepthReductionMethodsDialogViewModelTests.cs
//
// Tests that the dialog of the depth reduction methods shows the points, the lines, the areas and the process colorants with
// their methods, and gives back the methods of its rows.

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PurplePen.MapModel;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Tests the dialog of the depth reduction methods (DepthReductionMethodsDialogViewModel) and its rows
    /// (DepthReductionMethodRow).
    /// </summary>
    [TestFixture]
    public class DepthReductionMethodsDialogViewModelTests
    {
        [Test]
        public void RowsAreTheUsesAndTheProcessColorantsWithTheirMethods()
        {
            ThresholdMethod black = ThresholdMethod.ClusteredDotScreen(4, 4);
            DepthReductionMethods methods = new DepthReductionMethods(
                new Dictionary<InkUse, DepthReductionMethod> { { InkUse.Lines, ThresholdMethod.AmScreen("Fine", 150, 45, SpotFunction.Euclidean) } },
                new Dictionary<Colorant, DepthReductionMethod> { { Colorant.Black, black } });
            DepthReductionMethodsDialogViewModel vm = new DepthReductionMethodsDialogViewModel(methods);

            Assert.That(vm.Rows.Select(row => row.Title.ToString()), Is.EqualTo(new[] { "Points", "Lines", "Areas", "processColorant(C)", "processColorant(M)", "processColorant(Y)", "processColorant(K)" }
                .Select(text => "DepthReductionMethodsDialog_" + text)));
            Assert.That(vm.SelectedRow, Is.SameAs(vm.Rows[0]));
            Assert.That(vm.Rows.Select(row => row.HasNoMethod), Is.EqualTo(new[] { true, false, true, true, true, true, false }));
            Assert.That(vm.Rows[0].MethodSummary, Is.Empty);

            DepthReductionMethodRow lines = vm.Rows[1];
            Assert.That(lines.IsAmScreen);
            Assert.That((lines.Frequency, lines.Angle, lines.MethodName), Is.EqualTo((150m, 45m, "Fine")));

            Assert.That(vm.Rows[6].MethodName, Is.Empty, "an AM screen named by its frequency and angle has no name of its own");
            Assert.That(vm.Rows[6].MethodSummary, Is.EqualTo(black.Name));
            Assert.That(vm.Methods, Is.EqualTo(methods), "the dialog gives back the methods that it shows");
        }

        [Test]
        public void TheMethodsAreThoseOfTheRows()
        {
            DepthReductionMethodsDialogViewModel vm = new DepthReductionMethodsDialogViewModel();
            DepthReductionMethodRow areas = vm.Rows[2], cyan = vm.Rows[3];
            areas.IsAmScreen = true;
            areas.Frequency = 100;
            areas.Angle = 15;
            cyan.IsAmScreen = true;
            cyan.MethodName = "Fine cyan";
            Assert.That(vm.Methods, Is.EqualTo(new DepthReductionMethods(
                new Dictionary<InkUse, DepthReductionMethod> { { InkUse.Areas, ThresholdMethod.AmScreen("AM 100 lpi 15°", 100, 15, SpotFunction.Euclidean) } },
                new Dictionary<Colorant, DepthReductionMethod> { { Colorant.Cyan, ThresholdMethod.AmScreen("Fine cyan", 150, 45, SpotFunction.Euclidean) } })));

            areas.HasNoMethod = true;
            cyan.HasNoMethod = true;
            Assert.That(vm.Methods.IsEmpty);
        }

        [Test]
        public void AnArrayOfThresholdsWithoutAnImageIsNoMethod()
        {
            DepthReductionMethodsDialogViewModel vm = new DepthReductionMethodsDialogViewModel();
            vm.Rows[0].IsThresholdArray = true;
            Assert.That(vm.Rows[0].ToMethod(), Is.Null);
            Assert.That(vm.Methods.IsEmpty);
        }

        [Test]
        public void AnArrayOfThresholdsKeepsItsNameAndThresholds()
        {
            DepthReductionMethods methods = new DepthReductionMethods(
                new Dictionary<InkUse, DepthReductionMethod> { { InkUse.Points, new ThresholdMethod("Blue noise", 2, 1, new byte[] { 1, 200 }) } }, null);
            DepthReductionMethodsDialogViewModel vm = new DepthReductionMethodsDialogViewModel(methods);
            Assert.That(vm.Rows[0].IsThresholdArray);
            Assert.That(vm.Rows[0].ThresholdArraySizeText, Is.EqualTo("2 × 1"));
            Assert.That(vm.Rows[0].MethodSummary, Is.EqualTo("Blue noise"));
            Assert.That(vm.Methods, Is.EqualTo(methods));
        }
    }
}
