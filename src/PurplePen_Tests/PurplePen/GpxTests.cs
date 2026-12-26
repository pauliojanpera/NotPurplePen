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
using System;
using System.Collections.Generic;
using System.Text;
using System.IO;
using System.Xml;
using System.Diagnostics;
using System.Drawing;

using Microsoft.VisualStudio.TestTools.UnitTesting;
using TestingUtils;
using System.Threading.Tasks;

// Things to test:
// -- score course


namespace PurplePen.Tests
{
    [TestClass]
    public class GpxTests: TestFixtureBase
    {
        TestUI ui;
        Controller controller;

        public async Task Setup(string filename)
        {
            ui = TestUI.Create();
            controller = ui.controller;
            bool success = await controller.LoadInitialFile(TestUtil.GetTestFile(filename), true);
            Assert.IsTrue(success);
        }

        // Write courses of the open event into a GPX file.
        private void WriteGpx(string outputFile, GpxCreationSettings settings)
        {
            new GpxFile(controller.GetEventDB(), controller.MapDisplay.CoordinateMapper, settings).WriteGpx(outputFile);
        }

        // Compare a GPX file with the expected one. The mathematics library of the platform decides the last digits of a
        // coordinate, and the tolerance of 1E-12 degrees is 0.1 micrometers on the ground.
        private static void CompareGpx(string outputFile, string expectedFile)
        {
            TextFileTestUtil.CompareTextFileBaseline(outputFile, expectedFile, GpxFile.TestFileExceptionMap(), numberTolerance: 1E-12);
        }


        [TestMethod]
        public async Task ExportGpx()
        {
            string outputFile = TestUtil.GetTestFile("gpx\\lickcreek_actual.gpx");
            string expectedFile = TestUtil.GetTestFile("gpx\\lickcreek_expected.gpx");

            await Setup("gpx\\Lick Creek 2014.ppen");

            WriteGpx(outputFile, new GpxCreationSettings() {
                CourseIds = new Id<Course>[] { Id<Course>.None, new Id<Course>(3), new Id<Course>(4), new Id<Course>(2) },
                CodePrefix = "PR"
            });

            CompareGpx(outputFile, expectedFile);
            Assert.AreEqual("", ui.output.ToString());
        }

        [TestMethod]
        public async Task ExportGpx2()
        {
            string outputFile = TestUtil.GetTestFile("gpx\\lickcreek2_actual.gpx");
            string expectedFile = TestUtil.GetTestFile("gpx\\lickcreek2_expected.gpx");

            await Setup("gpx\\Lick Creek 2014.ppen");

            WriteGpx(outputFile, new GpxCreationSettings() {
                CourseIds = new Id<Course>[] { new Id<Course>(5) },
                CodePrefix = "S"
            });

            CompareGpx(outputFile, expectedFile);
            Assert.AreEqual("", ui.output.ToString());
        }

        [TestMethod]
        public async Task ExportGpxProj1()
        {
            string outputFile = TestUtil.GetTestFile("gpx\\testproj1_actual.gpx");
            string expectedFile = TestUtil.GetTestFile("gpx\\testproj1_expected.gpx");

            await Setup("gpx\\testproj1.ppen");

            WriteGpx(outputFile, new GpxCreationSettings() {
                CourseIds = new Id<Course>[] { Id<Course>.None },
                CodePrefix = ""
            });

            CompareGpx(outputFile, expectedFile);
            Assert.AreEqual("", ui.output.ToString());
        }


        [TestMethod]
        public async Task ExportGpxProj2()
        {
            string outputFile = TestUtil.GetTestFile("gpx\\testproj2_actual.gpx");
            string expectedFile = TestUtil.GetTestFile("gpx\\testproj2_expected.gpx");

            await Setup("gpx\\testproj2.ppen");

            WriteGpx(outputFile, new GpxCreationSettings() {
                CourseIds = new Id<Course>[] { Id<Course>.None },
                CodePrefix = ""
            });

            CompareGpx(outputFile, expectedFile);
            Assert.AreEqual("", ui.output.ToString());
        }

        [TestMethod]
        public async Task ExportGpxProj3()
        {
            string outputFile = TestUtil.GetTestFile("gpx\\testproj3_actual.gpx");
            string expectedFile = TestUtil.GetTestFile("gpx\\testproj3_expected.gpx");

            await Setup("gpx\\testproj3.ppen");

            WriteGpx(outputFile, new GpxCreationSettings() {
                CourseIds = new Id<Course>[] { Id<Course>.None },
                CodePrefix = ""
            });

            CompareGpx(outputFile, expectedFile);
            Assert.AreEqual("", ui.output.ToString());
        }

        [TestMethod]
        public async Task ExportGpxProj4()
        {
            string outputFile = TestUtil.GetTestFile("gpx\\testproj4_actual.gpx");
            string expectedFile = TestUtil.GetTestFile("gpx\\testproj4_expected.gpx");

            await Setup("gpx\\testproj4.ppen");

            WriteGpx(outputFile, new GpxCreationSettings() {
                CourseIds = new Id<Course>[] { Id<Course>.None },
                CodePrefix = ""
            });

            CompareGpx(outputFile, expectedFile);
            Assert.AreEqual("", ui.output.ToString());
        }


        // A map whose coordinates have no known place in the world gives no GPX file, and a message tells why.
        [TestMethod]
        [DataRow("Lincoln Park PDF.ppen", "The map file must be an OCAD file to use GPX files.")]
        [DataRow("Lick Creek 2014 NoRealWorld.ppen", "The OCAD file must have real world coordinates defined to use GPX files.")]
        [DataRow("Lick Creek 2014 NoCoordSystem.ppen", "The OCAD file must have a coordinate system defined to use GPX files.")]
        [DataRow("Lick Creek 2014 UnsupCoordSystem.ppen", "The OCAD file uses a coordinate system that is not supported by NotPurplePen.")]
        public async Task GpxNeedsAPlaceInTheWorld(string eventFile, string expectedMessage)
        {
            await Setup("gpx\\" + eventFile);

            Assert.IsFalse(controller.CanExportGpxOrKml(out string message));
            Assert.AreEqual(expectedMessage, message);
        }
    }
}

#endif //TEST
