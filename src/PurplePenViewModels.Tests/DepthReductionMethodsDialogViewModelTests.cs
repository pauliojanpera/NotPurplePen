// DepthReductionMethodsDialogViewModelTests.cs
//
// Tests that the dialog of the depth reduction methods shows the points, the lines, the areas and the process colorants with
// their methods, and gives back the methods of its rows.

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PurplePen;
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
            Assert.That(vm.Rows[0].MethodSummary, Is.EqualTo(TextReference.Literal("")));

            DepthReductionMethodRow lines = vm.Rows[1];
            Assert.That(lines.IsAmScreen);
            Assert.That((lines.Frequency, lines.Angle, lines.MethodName), Is.EqualTo((150m, 45m, "Fine")));

            Assert.That(vm.Rows[6].MethodName, Is.Empty, "an AM screen named by its frequency and angle has no name of its own");
            Assert.That(vm.Rows[6].MethodSummary, Is.EqualTo(TextReference.Literal(black.Name)));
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
            Assert.That(vm.Rows[0].MethodSummary, Is.EqualTo(TextReference.Literal("Blue noise")));
            Assert.That(vm.Methods, Is.EqualTo(methods));
        }

        /// <summary>The user can give the model-based error diffusion to everything that can have a method: to each use, to an IOF color of each use, and to each process colorant.</summary>
        [Test]
        public void EverythingCanHaveTheErrorDiffusion()
        {
            DepthReductionMethodsDialogViewModel vm = new DepthReductionMethodsDialogViewModel();
            foreach (InkUse use in InkUses.All) {
                vm.SelectedRow = vm.Rows.Single(row => row.Use == use);
                vm.AddIofColorCommand.Execute(null);
                vm.SelectedIofColor!.Color.SelectedOption = MapColorAnswerChoice.IofColors.Single(option => option.Answer?.IofColor?.Name == "Brown 100%");
            }
            foreach (DepthReductionMethodRow row in vm.Rows) {
                row.IsErrorDiffusion = true;
                Assert.That((row.HasMethod, row.HasNoMethod, row.IsAmScreen, row.IsThresholdArray, row.CanHaveName), Is.EqualTo((true, false, false, false, false)));
                Assert.That(row.MethodSummary, Is.EqualTo(new TextReference("DepthReductionMethodsDialog_errorDiffusion")));
            }

            IofColor brown = IofColor.FromName("Brown 100%");
            DepthReductionMethods methods = new DepthReductionMethods(InkUses.All.ToDictionary(use => use, use => (DepthReductionMethod)ModelBasedErrorDiffusion.Instance),
                Colorant.ProcessColorants.ToDictionary(colorant => colorant, colorant => (DepthReductionMethod)ModelBasedErrorDiffusion.Instance),
                InkUses.All.ToDictionary(use => new IofColorUse(brown, use), use => (DepthReductionMethod)ModelBasedErrorDiffusion.Instance));
            Assert.That((vm.AreIofColorsComplete, vm.Methods), Is.EqualTo((true, methods)));
            DepthReductionMethodsDialogViewModel reopened = new DepthReductionMethodsDialogViewModel(methods);
            Assert.That((reopened.Rows.All(row => row.IsErrorDiffusion), reopened.Methods), Is.EqualTo((true, methods)));

            reopened.Rows[0].IsAmScreen = true;
            Assert.That((reopened.Rows[0].IsErrorDiffusion, reopened.Rows[0].CanHaveName, reopened.Rows[0].ToMethod() is ThresholdMethod), Is.EqualTo((false, true, true)));
        }

        /// <summary>The dialog tells the printer and the paper for which the error diffusion makes the dots, and whether their spread is measured or a default.</summary>
        [Test]
        public void DialogTellsWhetherTheSpreadIsADefault()
        {
            Assert.That(new DepthReductionMethodsDialogViewModel().Printer, Is.EqualTo(new TextReference("MainFrame_genericPrinter", "Generic Laser Printer", "Plain Paper")));
            Assert.That(PrinterOf(DeviceProfile.BrotherMfcL9550Cdw), Is.EqualTo(new TextReference("MainFrame_measuredPrinter", "Brother MFC-L9550CDW", "MultiCopy 100 g/m²")));
            Assert.That(PrinterOf(new DeviceProfile("Kirjuri", 600, 600, Colorant.ProcessColorants)), Is.EqualTo(new TextReference("MainFrame_unmeasuredPrinter", "Kirjuri", "Generic Laser Printer", "Plain Paper")));

            static TextReference PrinterOf(DeviceProfile device) => new DepthReductionMethodsDialogViewModel(DepthReductionMethods.None, device).Printer;
        }

        /// <summary>
        /// An IOF color is added below the use of the selected row, with the method of the use, or with an AM screen when the use has none. The user
        /// selects its color, also as percentages, and removes it. Its method applies to the use of that IOF color only.
        /// </summary>
        [Test]
        public void IofColorHasAMethodOfItsOwnBelowItsUse()
        {
            ThresholdMethod fine = ThresholdMethod.AmScreen("Fine", 150, 45, SpotFunction.Euclidean);
            DepthReductionMethodsDialogViewModel vm = new DepthReductionMethodsDialogViewModel(new DepthReductionMethods(new Dictionary<InkUse, DepthReductionMethod> { { InkUse.Lines, fine } }, null));
            Assert.That((vm.RemoveIofColorCommand.CanExecute(null), vm.AreIofColorsComplete), Is.EqualTo((false, true)));

            vm.SelectedRow = vm.Rows[1];
            vm.AddIofColorCommand.Execute(null);
            IofColorMethodRow lines = vm.SelectedIofColor!;
            Assert.That(vm.Rows.IndexOf(lines), Is.EqualTo(2));
            Assert.That((lines.Use, lines.IofColor, lines.Title.Key), Is.EqualTo((InkUse.Lines, (IofColor?)null, "DepthReductionMethodsDialog_noIofColor")));
            Assert.That(lines.ToMethod(), Is.EqualTo(fine));
            Assert.That((vm.AreIofColorsComplete, vm.IncompleteIofColorsOpacity), Is.EqualTo((false, 1.0)), "the row has no color");
            lines.Color.SelectedOption = lines.Color.Options.Single(option => option.Answer?.IofColor?.Name == "Brown 100%");
            lines.Frequency = 200;
            Assert.That((vm.AreIofColorsComplete, vm.IncompleteIofColorsOpacity), Is.EqualTo((true, 0.0)));
            Assert.That(lines.Title, Is.EqualTo(MapColorAnswerOption.NameOf(IofColor.FromName("Brown 100%"))));

            vm.SelectedRow = vm.Rows.Single(row => row.Use == InkUse.Areas);
            vm.AddIofColorCommand.Execute(null);
            IofColorMethodRow areas = vm.SelectedIofColor!;
            Assert.That((areas.IsAmScreen, vm.Rows.IndexOf(areas)), Is.EqualTo((true, 4)));
            areas.Color.SelectedOption = areas.Color.Options.Last();
            Assert.That((areas.Color.HasPercentages, areas.IofColor), Is.EqualTo((true, (IofColor?)null)));
            areas.Color.Percentages.Single(percentage => percentage.BaseColor == Colorant.IofYellow).Percentage = 50;
            areas.Color.Percentages.Single(percentage => percentage.BaseColor == Colorant.IofGreen).Percentage = 20;

            Assert.That(vm.Methods, Is.EqualTo(new DepthReductionMethods(new Dictionary<InkUse, DepthReductionMethod> { { InkUse.Lines, fine } }, null, new Dictionary<IofColorUse, DepthReductionMethod> {
                { new IofColorUse(IofColor.FromName("Brown 100%"), InkUse.Lines), ThresholdMethod.AmScreen("Fine", 200, 45, SpotFunction.Euclidean) },
                { new IofColorUse(IofColor.FromName("Yellow 50% + Green 20%"), InkUse.Areas), areas.ToMethod()! },
            })));
            DepthReductionMethodsDialogViewModel reopened = new DepthReductionMethodsDialogViewModel(vm.Methods);
            Assert.That(reopened.Rows.Select(row => row.Title), Is.EqualTo(vm.Rows.Select(row => row.Title)));
            Assert.That(reopened.Methods, Is.EqualTo(vm.Methods));

            vm.SelectedRow = lines;
            vm.RemoveIofColorCommand.Execute(null);
            Assert.That(vm.SelectedRow, Is.SameAs(vm.Rows[1]));
            Assert.That(vm.Methods.MethodsOfIofColors.Keys, Is.EqualTo(new[] { new IofColorUse(IofColor.FromName("Yellow 50% + Green 20%"), InkUse.Areas) }));
            vm.SelectedRow = vm.Rows.Last();
            Assert.That((vm.AddIofColorCommand.CanExecute(null), vm.RemoveIofColorCommand.CanExecute(null)), Is.EqualTo((false, false)), "a process colorant");
        }

        /// <summary>The user cannot accept the dialog while a use has the same IOF color twice, or while the array of thresholds of an IOF color is not read.</summary>
        [Test]
        public void IofColorsAreCompleteBeforeTheUserAcceptsThem()
        {
            DepthReductionMethodsDialogViewModel vm = new DepthReductionMethodsDialogViewModel();
            foreach (InkUse use in new[] { InkUse.Lines, InkUse.Lines, InkUse.Areas }) {
                vm.SelectedRow = vm.Rows.First(row => row.Use == use);
                vm.AddIofColorCommand.Execute(null);
                vm.SelectedIofColor!.Color.SelectedOption = MapColorAnswerChoice.IofColors.Single(option => option.Answer?.IofColor?.Name == "Brown 100%");
            }
            Assert.That(vm.AreIofColorsComplete, Is.False, "the lines have the same color twice");
            IofColorMethodRow second = (IofColorMethodRow)vm.Rows[3];
            second.Color.SelectedOption = MapColorAnswerChoice.IofColors.Single(option => option.Answer?.IofColor?.Name == "Brown 50%");
            Assert.That(vm.AreIofColorsComplete, Is.True);
            second.IsThresholdArray = true;
            Assert.That(vm.AreIofColorsComplete, Is.False, "the array of thresholds is not read");
        }
    }
}
