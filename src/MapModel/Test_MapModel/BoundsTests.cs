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
using System.Drawing;
using System.IO;
using TestingUtils;
using NUnit.Framework;
using RenderingTestCases;

namespace PurplePen.MapModel.Tests
{
    [TestFixture]
    public class BoundsTests
    {
        // Draw the map area that a descriptor file names, with the bounds of its symbols, and compare the image with its baseline.
        // filename: the file name of the descriptor in TestFiles/bounds.
        void CheckTest(string filename)
        {
            RenderingDescriptor descriptor = RenderingDescriptor.Read(TestUtil.GetTestFile("bounds\\" + filename));
            Map map = descriptor.LoadMap();

            RenderOptions renderOpts = new RenderOptions();
            renderOpts.usePatternBitmaps = true;
            renderOpts.minResolution = descriptor.MapArea.Width / (float) descriptor.PixelSize.Width;
            renderOpts.showSymbolBounds = true;

            MapImageTestUtil.CheckImage(descriptor.PixelSize, descriptor.MapArea, descriptor.BaselineFilePath, grTarget => {
                using (map.Read())
                    map.Draw(grTarget, descriptor.MapArea, renderOpts, null);
            });
        }

        [Test]
        public void Lines()
        {
            CheckTest("lines.txt");
        }

        [Test]
        public void Areas()
        {
            CheckTest("areas.txt");
        }

        [Test]
        public void Points()
        {
            CheckTest("points.txt");
        }

        [Test]
        public void LineText()
        {
            CheckTest("linetext.txt");
        }

        [Test]
        public void Text()
        {
            CheckTest("text.txt");
        }

        [Test]
        public void TopText() {
            CheckTest("toptext.txt");
        }
        
        [Test]
        public void TextUnderline()
        {
            CheckTest("textunderline.txt");
        }

        [Test]
        public void MidText() {
            CheckTest("midtext.txt");
        }

        [Test]
        public void TextFraming()
        {
            CheckTest("textframing.txt");
        }

        [Test]
        public void LayoutObjects()
        {
            CheckTest("layout_objects11.txt");
        }
    }

}

#endif //TEST
