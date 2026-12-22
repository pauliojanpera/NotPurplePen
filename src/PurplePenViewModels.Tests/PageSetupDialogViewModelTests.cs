// PageSetupDialogViewModelTests.cs
//
// Tests of the view model of the Page Setup dialog: the paper size that it takes and gives.

using System.Drawing;
using System.Linq;
using NUnit.Framework;
using PurplePen;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Tests that a paper size comes out of the dialog as it went in, with the name of a standard paper size.
    /// </summary>
    [TestFixture]
    public class PageSetupDialogViewModelTests
    {
        /// <summary>A standard paper size keeps its name in both orientations.</summary>
        /// <param name="isLandscape">Whether the paper is in landscape orientation.</param>
        [Test]
        public void StandardPaperSizeKeepsItsName([Values] bool isLandscape)
        {
            foreach (PrintingPaperSize standard in PrintingStandards.StandardPaperSizes) {
                PrintingPaperSize paperSize = PassThroughDialog(new PrintingPaperSize(isLandscape, standard));
                Assert.That((paperSize.Name, paperSize.Landscape), Is.EqualTo((standard.Name, isLandscape)));
                Assert.That(paperSize.SizeInHundreths, Is.EqualTo(new PrintingPaperSize(isLandscape, standard).SizeInHundreths));
            }
        }

        /// <summary>Another paper size is a custom one.</summary>
        [Test]
        public void AnotherPaperSizeIsCustom()
        {
            PrintingPaperSize paperSize = PassThroughDialog(new PrintingPaperSize(1181, 787));
            Assert.That((paperSize.Name, paperSize.SizeInHundreths), Is.EqualTo(("Custom", new SizeF(1181, 787))));
        }

        /// <summary>A size is that of a standard paper only in portrait orientation, and to the hundredth of an inch.</summary>
        [Test]
        public void StandardPaperSizeIsFoundByItsDimensions()
        {
            Assert.That(PrintingStandards.StandardPaperSizes.Select(paperSize => PrintingStandards.FindStandardPaperSize((int)paperSize.SizeInHundreths.Width, (int)paperSize.SizeInHundreths.Height)),
                        Is.EqualTo(PrintingStandards.StandardPaperSizes));
            Assert.That(PrintingStandards.FindStandardPaperSize(1169, 827), Is.Null);
            Assert.That(PrintingStandards.FindStandardPaperSize(827, 1168), Is.Null);
        }

        // Gives a paper size to the dialog, and returns the one that the dialog gives.
        private static PrintingPaperSize PassThroughDialog(PrintingPaperSize paperSize)
        {
            PageSetupDialogViewModel dialog = new PageSetupDialogViewModel { PaperSizeWithMargins = new PrintingPaperSizeWithMargins(paperSize, new PrintingMarginSize(25)) };
            return dialog.PaperSizeWithMargins.PaperSize;
        }
    }
}
