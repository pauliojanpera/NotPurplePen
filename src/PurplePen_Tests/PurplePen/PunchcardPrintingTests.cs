/* Copyright (c) 2006-2008, Peter Golde
 * All rights reserved.
 * 
 * Redistribution and use in source and binary forms, with or without 
 * modification, are permitted provided that the following conditions are 
 * met:
 * 
 * 1. Redistributions of source code must retain the above copyright
 * notice, this list of conditions and the following disclaimer.
 * 
 * 2. Redistributions in binary form must reproduce the above copyright
 * notice, this list of conditions and the following disclaimer in the
 * documentation and/or other materials provided with the distribution.
 * 
 * 3. Neither the name of Peter Golde, nor "Purple Pen", nor the names
 * of its contributors may be used to endorse or promote products
 * derived from this software without specific prior written permission.
 * 
 * THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND
 * CONTRIBUTORS "AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES,
 * INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES OF
 * MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
 * DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT OWNER OR
 * CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
 * SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING,
 * BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR
 * SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS
 * INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY,
 * WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING
 * NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE
 * USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY
 * OF SUCH DAMAGE.
 */

#if TEST
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen_Tests.PurplePen;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using TestingUtils;

namespace PurplePen.Tests
{
    [TestClass]
    public class PunchPrintingTests: TestFixtureBase
    {
        TestUI ui;
        Controller controller;

        [TestInitialize]
        public void Setup()
        {
            ui = TestUI.Create();
            controller = ui.controller;
        }

        private void PunchPrintingTest(string basename, CorePunchPrintSettings punchPrintSettings, PrintingPaperSizeWithMargins page)
        {
            // Get the pages of the printing.
            PunchPrinting punchPrinting = new PunchPrinting(controller.GetEventDB(), punchPrintSettings);

            BitmapPrintingTarget bitmapPrintTarget = new BitmapPrintingTarget();

            PrintManager printManager = new PrintManager("", bitmapPrintTarget, punchPrinting);
            printManager.SetDefaultPaperSize(page);
            printManager.DoPrinting();

            // Check all the pages against the baseline.
            SKBitmap[] bitmaps = bitmapPrintTarget.Bitmaps;

            for (int pageIndex = 0; pageIndex < bitmaps.Length; ++pageIndex) {
                string baseFileName = basename + "_page" + (pageIndex + 1).ToString();
                BitmapTestUtil.CheckBitmapsBase(bitmaps[pageIndex], baseFileName);
            }
        }

        private void PunchPdfTest(string basename, CorePunchPrintSettings punchPrintSettings, PrintingPaperSizeWithMargins page)
        {
            string pdfFileName = TestUtil.GetTestFile(basename + ".pdf");

            // Print to PDF file(s).
            PunchPrinting punchPrinting = new PunchPrinting(controller.GetEventDB(), punchPrintSettings);

            PdfPrintTarget pdfPrintTarget = new PdfPrintTarget(pdfFileName, cmykMode: false);

            PrintManager printManager = new PrintManager("", pdfPrintTarget, punchPrinting);
            printManager.SetDefaultPaperSize(page);
            printManager.DoPrinting();

            // Check the pages of the printing.
            CheckPdfDump(pdfFileName, TestUtil.GetTestFile(basename + "_baseline_page%d.png"));
        }

        private void CheckPdfDump(string pdfFile, string expectedPng)
        {
            PdfMapFile mapFile = new PdfMapFile(pdfFile);
            string pngFile = Path.Combine(Path.GetDirectoryName(pdfFile), Path.GetFileNameWithoutExtension(pdfFile) + "_page%d_temp.png");
            mapFile.BeginUncachedConversion(pngFile, 200); // Convert 200 DPI.
            while (mapFile.Status == PdfMapFile.ConversionStatus.Working)
                System.Threading.Thread.Sleep(10);
            Assert.AreEqual(PdfMapFile.ConversionStatus.Success, mapFile.Status);

            int pageNum = 1;
            for (; ; ) {
                string pngExpectedPage = expectedPng.Replace("%d", pageNum.ToString());
                string specificExpectedPage = TestUtil.GetSpecificFileName(pngExpectedPage, throwOnNotFound: false);
                bool expectedPageExists = specificExpectedPage != null;
                string pngActualPage = pngFile.Replace("%d", pageNum.ToString());
                bool actualPageExists = File.Exists(pngActualPage);

                Assert.AreEqual(expectedPageExists, actualPageExists);
                if (expectedPageExists) {
                    BitmapTestUtil.CompareBitmapBaseline(pngActualPage, pngExpectedPage);
                }
                else {
                    break;
                }

                if (!expectedPng.Contains("%d"))
                    break;

                pageNum++;
            }
        }



        [TestMethod]
        public async Task PrintPunches1()
        {
            await controller.LoadInitialFile(TestUtil.GetTestFile("punchcards\\sample1.ppen"), true);

            CorePunchPrintSettings punchPrintSettings = new CorePunchPrintSettings();
            punchPrintSettings.BoxSize = 18;
            punchPrintSettings.CourseIds = new Id<Course>[] { CourseId(1), CourseId(2), CourseId(3), CourseId(4), CourseId(0) };

            PrintingPaperSizeWithMargins page = PurplePenTestUtils.LetterPage(false, new PrintingMarginSize(50));        // 1/2" margins.

            PunchPrintingTest("punchcards\\desc1", punchPrintSettings, page);
        }

        [TestMethod]
        public async Task PrintPunches2()
        {
            await controller.LoadInitialFile(TestUtil.GetTestFile("punchcards\\sample1.ppen"), true);
            CorePunchPrintSettings punchPrintSettings = new CorePunchPrintSettings();
            punchPrintSettings.BoxSize = 9;

            PrintingPaperSizeWithMargins page = PurplePenTestUtils.LetterPage(true, new PrintingMarginSize(50, 200, 50, 200));

            punchPrintSettings.CourseIds = new Id<Course>[] { CourseId(0), CourseId(1), CourseId(2), CourseId(3), CourseId(4), CourseId(5), CourseId(6), CourseId(7) };
            PunchPrintingTest("punchcards\\desc2", punchPrintSettings, page);
        }

        [TestMethod]
        public async Task PrintPunchesRelay1()
        {
            await controller.LoadInitialFile(TestUtil.GetTestFile("controller\\variations.ppen"), true);

            CorePunchPrintSettings punchPrintSettings = new CorePunchPrintSettings();
            punchPrintSettings.BoxSize = 18;

            PrintingPaperSizeWithMargins page = PurplePenTestUtils.LetterPage(false, new PrintingMarginSize(50));        // 1/2" margins.

            punchPrintSettings.CourseIds = new Id<Course>[] { CourseId(2), CourseId(0) };
            PunchPrintingTest("punchcards\\relay1", punchPrintSettings, page);
        }

        [TestMethod]
        public async Task PrintPunchesRelay2()
        {
            await controller.LoadInitialFile(TestUtil.GetTestFile("controller\\variations.ppen"), true);

            CorePunchPrintSettings punchPrintSettings = new CorePunchPrintSettings();
            punchPrintSettings.BoxSize = 18;
            punchPrintSettings.VariationChoicesPerCourse[CourseId(2)] =
                new VariationChoices() {
                    Kind = VariationChoices.VariationChoicesKind.ChosenTeams,
                    FirstTeam = 2,
                    LastTeam = 3
                };

            PrintingPaperSizeWithMargins page = PurplePenTestUtils.LetterPage(false, new PrintingMarginSize(50));        // 1/2" margins.

            punchPrintSettings.CourseIds = new Id<Course>[] { CourseId(2) };
            PunchPrintingTest("punchcards\\relay2", punchPrintSettings, page);
        }

        [TestMethod]
        public async Task PrintPunchesRelay3()
        {
            await controller.LoadInitialFile(TestUtil.GetTestFile("controller\\variations.ppen"), true);

            CorePunchPrintSettings punchPrintSettings = new CorePunchPrintSettings();
            punchPrintSettings.BoxSize = 18;
            punchPrintSettings.VariationChoicesPerCourse[CourseId(2)] =
                new VariationChoices() {
                    Kind = VariationChoices.VariationChoicesKind.Combined
                };

            punchPrintSettings.CourseIds = new Id<Course>[] { CourseId(2) };

            PrintingPaperSizeWithMargins page = PurplePenTestUtils.LetterPage(false, new PrintingMarginSize(50));        // 1/2" margins.

            PunchPrintingTest("punchcards\\relay3", punchPrintSettings, page);
        }

        [TestMethod]
        public async Task PrintPunchesPdf1()
        {
            await controller.LoadInitialFile(TestUtil.GetTestFile("punchcards\\sample1.ppen"), true);

            CorePunchPrintSettings punchPrintSettings = new CorePunchPrintSettings();
            punchPrintSettings.BoxSize = 18;
            punchPrintSettings.CourseIds = new Id<Course>[] { CourseId(1), CourseId(2), CourseId(3), CourseId(4), CourseId(0) };

            PrintingPaperSizeWithMargins page = PurplePenTestUtils.LetterPage(false, new PrintingMarginSize(50));        // 1/2" margins.

            PunchPdfTest("punchcards\\descpdf1", punchPrintSettings, page);
        }

        [TestMethod]
        public async Task PrintPunchesPdf2()
        {
            await controller.LoadInitialFile(TestUtil.GetTestFile("punchcards\\sample1.ppen"), true);

            CorePunchPrintSettings punchPrintSettings = new CorePunchPrintSettings();
            punchPrintSettings.BoxSize = 9;

            punchPrintSettings.CourseIds = new Id<Course>[] { CourseId(0), CourseId(1), CourseId(2), CourseId(3), CourseId(4), CourseId(5), CourseId(6), CourseId(7) };

            PrintingPaperSizeWithMargins page = PurplePenTestUtils.LetterPage(true, new PrintingMarginSize(50, 200, 50, 200));
            PunchPdfTest("punchcards\\descpdf2", punchPrintSettings, page);
        }



        [TestMethod]
        public async Task PrintingException()
        {
            await controller.LoadInitialFile(TestUtil.GetTestFile("punchcards\\sample1.ppen"), true);
            CorePunchPrintSettings punchPrintSettings = new CorePunchPrintSettings();

            punchPrintSettings.CourseIds = new Id<Course>[] { CourseId(1), CourseId(2), CourseId(3) };

            PrintingPaperSizeWithMargins page = PurplePenTestUtils.LetterPage(false, new PrintingMarginSize(50));        // 1/2" margins.


            bool success = controller.PrintPunches(new FailingPrintingTarget("Settings to access printer 'foobar' are not valid."), punchPrintSettings, page);

            Assert.IsFalse(success);
            string expected =
@"ERROR: 'Cannot print 'Marymoor WIOL 2' for the following reason:

Settings to access printer 'foobar' are not valid.'
";

            Assert.AreEqual(expected, ui.output.ToString());
        }


    }
}


#endif //TEST
