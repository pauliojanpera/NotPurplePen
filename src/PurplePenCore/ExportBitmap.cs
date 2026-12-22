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

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

using PurplePen.MapModel;
using PurplePen.Graphics2D;
using System.IO;
using System.Globalization;

namespace PurplePen
{
    // Class for exporting the map to a bitmap file..
    public class ExportBitmap
    {
        private MapDisplay mapDisplay;

        // Create an instance for displaying the given mapDisplay. This should be a clone, since it will be changed.
        // The images are drawn in the rendering mode Colorants, with all the colorants.
        public ExportBitmap(MapDisplay mapDisplay)
        {
            this.mapDisplay = mapDisplay;
            this.mapDisplay.AntiAlias = true;
            this.mapDisplay.MapIntensity = 1.0F;
            this.mapDisplay.Printing = false;
            this.mapDisplay.RenderingMode = RenderingMode.Colorants;
            this.mapDisplay.HiddenColorants = null;
        }

        // Create a bitmap file of the mapDisplay supplied at construction.
        // If mapperForWorldFile is not null and real world coords are defined, also create a world file.
        public void CreateBitmap(string fileName, RectangleF rect, GraphicsBitmapFormat imageFormat, float dpi, CoordinateMapper mapperForWorldFile, float scaleRatio = 1.0F, bool autoRotate = false, int quality = 80)
        {
            float bitmapWidth, bitmapHeight; // size of the bitmap in pixels.
            int pixelWidth, pixelHeight; // bitmapWidth/Height, rounded up to integer.

            bitmapWidth = (rect.Width / 25.4F) * (dpi / scaleRatio);
            bitmapHeight = (rect.Height / 25.4F) * (dpi / scaleRatio);
            pixelWidth = (int)Math.Ceiling(bitmapWidth);
            pixelHeight = (int)Math.Ceiling(bitmapHeight);

            // Landscape output is turned to portrait by drawing through a rotated transform into a
            // bitmap with swapped dimensions, rather than rotating the pixels after the fact.
            bool rotate = autoRotate && bitmapWidth > bitmapHeight;

            IGraphicsBitmap bitmap = Services.BitmapLoader.CreateEmptyBitmap(rotate ? pixelHeight : pixelWidth, rotate ? pixelWidth : pixelHeight);
            bitmap.HorizontalResolution = dpi;
            bitmap.VerticalResolution = dpi;

            // Set the transform
            Matrix transform = Geometry.CreateInvertedRectangleTransform(rect, new RectangleF(0, 0, bitmapWidth, bitmapHeight));
            if (rotate) {
                // Quarter turn clockwise: (x, y) -> (bitmapHeight - y, x).
                transform.Multiply(new Matrix(0, 1, -1, 0, bitmapHeight, 0), MatrixOrder.Append);
            }

            // And draw.
            mapDisplay.Draw(bitmap, transform);

            // JPEG and GIF have special code paths because the default Save method isn't
            // really good enough.
            using (Stream stream = new FileStream(fileName, FileMode.Create, FileAccess.Write)) {
                bitmap.WriteToStream(imageFormat, stream, quality);
            }

            bitmap.Dispose();

            if (mapperForWorldFile != null && mapperForWorldFile.HasRealWorldCoords) {
                string extension = Path.GetExtension(fileName);
                string worldFileName = Path.ChangeExtension(fileName, WorldFileExtension(extension));
                CreateWorldFile(worldFileName, rect, bitmapWidth, bitmapHeight, rotate, mapperForWorldFile);
            }
        }

        public void CreateBitmapAutoDpi(string fileName, RectangleF rect, GraphicsBitmapFormat imageFormat, int maxPixelWidth, float minDpi, float maxDpi, CoordinateMapper mapperForWorldFile = null)
        {
            float dpi = maxPixelWidth * 25.4F / Math.Max(rect.Width, rect.Height);

            if (dpi > maxDpi)
                dpi = maxDpi;
            else if (dpi < minDpi)
                dpi = minDpi;
            else {
                dpi = (float)Math.Round(dpi / 10F) * 10F;
            }

            CreateBitmap(fileName, rect, imageFormat, dpi, mapperForWorldFile);
        }

        // The most samples across and down that the reader of the print queue of orienteering-tools takes in a TIFF.
        public const int MaxTiffWidth = 9984;
        public const int MaxTiffHeight = 9472;

        // The subsamples of a result pixel of the TIFF, across and down: on the grid of 1200 × 600 samples to an inch, they
        // are squares of 1/2400 in.
        public const int SubsamplesAcross = 2;
        public const int SubsamplesDown = 4;

        // The most bytes that the drawing of a band takes, and the bytes of a subsample: 4 of the target, 4 of the colorant
        // separations, 2 of the context layer and 1 of the coverage mask.
        private const int MaxBandBytes = 64 << 20;
        private const int BytesOfSubsample = 11;

        // Create a TIFF of the colorant separations of the process colorants of the mapDisplay supplied at construction, 1
        // bit to a sample at 1200 × 600 samples to an inch (SeparatedTiffWriter), on the four-color route. The map display
        // draws in the rendering mode Colorants with laser printing, which has only the process colorants
        // (MapDisplay.ColoringTechnique), supersampled and without antialiasing: each result pixel of the TIFF is
        // SubsamplesAcross × SubsamplesDown subsamples. The drawing gives the colorant separations of the subsamples and
        // its context layer to the composite depth reduction function (CompositeDepthReduction), which reduces each result
        // pixel once with the methods of the ink of its topmost palette color. A palette color has the method that the
        // export gives to it, and otherwise its colorants have the default of the export: the methods that the export
        // gives to the process colorants, or the default screens (DepthReductionMethod.OfProcessColorant). The drawing is
        // made in bands of rows, so that a band of it is the memory that the drawing takes, and the function goes through
        // the bands in order. If mapperForWorldFile is not null and real world coords are defined, also create a world
        // file.
        // depthReductionMethods: the depth reduction methods of the export, or null for none.
        public void CreateSeparatedTiff(string fileName, RectangleF rect, CoordinateMapper mapperForWorldFile, float scaleRatio = 1.0F, bool autoRotate = false,
                                        IDepthReductionMethodSource depthReductionMethods = null)
        {
            float widthInches = rect.Width / 25.4F / scaleRatio;
            float heightInches = rect.Height / 25.4F / scaleRatio;
            bool rotate = autoRotate && widthInches > heightInches;

            // The map in inches, turned a quarter turn clockwise to portrait on request, in samples.
            Matrix transform = Geometry.CreateInvertedRectangleTransform(rect, new RectangleF(0, 0, widthInches, heightInches));
            if (rotate)
                transform.Multiply(new Matrix(0, 1, -1, 0, heightInches, 0), MatrixOrder.Append);
            transform.Multiply(new Matrix(SeparatedTiffWriter.SamplesPerInchAcross, 0, 0, SeparatedTiffWriter.SamplesPerInchDown, 0, 0), MatrixOrder.Append);

            int width = TiffSamples(rotate ? heightInches : widthInches, SeparatedTiffWriter.SamplesPerInchAcross);
            int height = TiffSamples(rotate ? widthInches : heightInches, SeparatedTiffWriter.SamplesPerInchDown);
            string tooLarge = DescribeTooLargeTiff(rect, scaleRatio, autoRotate);
            if (tooLarge != null)
                throw new ApplicationException(tooLarge);

            mapDisplay.ColoringTechnique = ColoringTechnique.LaserPrinting;
            mapDisplay.ColorModel = ColorModel.RGB;
            mapDisplay.HiddenColorants = null;
            mapDisplay.Printing = true;
            mapDisplay.AntiAliasWhenPrinting = false;

            Func<Colorant, DepthReductionMethod> defaultOfExport = colorant =>
                ((depthReductionMethods != null) ? depthReductionMethods.GetMethodOfProcessColorant(colorant) : null) ?? DepthReductionMethod.OfProcessColorant(colorant);
            CompositeDepthReduction reduction = new CompositeDepthReduction(width, SubsamplesAcross, SubsamplesDown,
                color => DepthReductionMethod.SelectMethods(InkOfLaserPrinting(color, depthReductionMethods), Colorant.ProcessColorants, defaultOfExport),
                DepthReductionMethod.SelectMethods(null, Colorant.ProcessColorants, defaultOfExport));
            SeparatedTiffWriter tiff = new SeparatedTiffWriter(width, height);
            BandReduction bands = new BandReduction(reduction, tiff);

            Matrix subsampleTransform = transform.Clone();
            subsampleTransform.Multiply(new Matrix(SubsamplesAcross, 0, 0, SubsamplesDown, 0, 0), MatrixOrder.Append);
            int subsampleWidth = width * SubsamplesAcross;
            int bandHeight = Math.Max(1, Math.Min(height, MaxBandBytes / (BytesOfSubsample * subsampleWidth * SubsamplesDown)));

            mapDisplay.ColorantSeparationReceiver = bands;
            try {
                using (IGraphicsBitmap band = Services.BitmapLoader.CreateEmptyBitmap(subsampleWidth, bandHeight * SubsamplesDown)) {
                    for (int top = 0; top < height; top += bandHeight) {
                        Matrix bandTransform = subsampleTransform.Clone();
                        bandTransform.Translate(0, -top * SubsamplesDown, MatrixOrder.Append);
                        bands.Begin(Math.Min(bandHeight, height - top));
                        mapDisplay.Draw(band, bandTransform);
                        bands.End();
                    }
                }
            }
            finally {
                mapDisplay.ColorantSeparationReceiver = null;
            }

            using (Stream stream = new FileStream(fileName, FileMode.Create, FileAccess.Write)) {
                tiff.Save(stream);
            }

            if (mapperForWorldFile != null && mapperForWorldFile.HasRealWorldCoords) {
                Matrix sampleToMap = transform.Clone();
                sampleToMap.Invert();
                string worldFileName = Path.ChangeExtension(fileName, WorldFileExtension(Path.GetExtension(fileName)));
                CreateWorldFile(worldFileName, sampleToMap, mapperForWorldFile);
            }
        }

        // Tell why a TIFF of a rectangle of the map is larger than the reader of the print queue takes, or null when it takes the
        // TIFF.
        // rect: the rectangle.
        // scaleRatio: the ratio of the print scale to the map scale.
        // autoRotate: whether a page that is wider than it is tall is turned to portrait.
        public static string DescribeTooLargeTiff(RectangleF rect, float scaleRatio, bool autoRotate)
        {
            float widthInches = rect.Width / 25.4F / scaleRatio;
            float heightInches = rect.Height / 25.4F / scaleRatio;
            Size upright = new Size(TiffSamples(widthInches, SeparatedTiffWriter.SamplesPerInchAcross), TiffSamples(heightInches, SeparatedTiffWriter.SamplesPerInchDown));
            Size turned = new Size(TiffSamples(heightInches, SeparatedTiffWriter.SamplesPerInchAcross), TiffSamples(widthInches, SeparatedTiffWriter.SamplesPerInchDown));
            bool isTurned = autoRotate && widthInches > heightInches;
            Size size = isTurned ? turned : upright;
            if (IsTiffSizeTaken(size))
                return null;
            return string.Format(!isTurned && IsTiffSizeTaken(turned) ? MiscText.TiffTooLargeUnlessTurned : MiscText.TiffTooLarge,
                                 size.Width, size.Height, MaxTiffWidth, MaxTiffHeight);
        }

        // Does the reader of the print queue take a TIFF of a size?
        // size: the size, in samples.
        private static bool IsTiffSizeTaken(Size size)
        {
            return size.Width <= MaxTiffWidth && size.Height <= MaxTiffHeight;
        }

        // The ink of the CMYK process colorants of laser printing of a palette color, with the method that the export gives
        // to the palette color, or the ink as it is.
        // color: the palette color.
        // methods: the depth reduction methods of the export, or null.
        private static Ink InkOfLaserPrinting(SymColor color, IDepthReductionMethodSource methods)
        {
            Ink ink = color.GetInk(ColoringTechnique.LaserPrinting);
            DepthReductionMethod method = (ink != null && methods != null) ? methods.GetMethodOfPaletteColor(color) : null;
            return (method != null) ? ink.WithDepthReductionMethod(method) : ink;
        }

        // The reduction of the bands of a TIFF: it gets the colorant separations of the drawing of each band, reduces the
        // result rows of the band with the composite depth reduction function, and writes them into the TIFF. A band whose
        // drawing gives no colorant separations is blank.
        private sealed class BandReduction : IColorantSeparationReceiver
        {
            private readonly CompositeDepthReduction reduction;
            private readonly SeparatedTiffWriter tiff;
            private int rows;
            private bool received;

            public BandReduction(CompositeDepthReduction reduction, SeparatedTiffWriter tiff)
            {
                this.reduction = reduction;
                this.tiff = tiff;
            }

            // Begin the drawing of a band.
            // rows: the result rows of the band.
            public void Begin(int rows)
            {
                this.rows = rows;
                received = false;
            }

            public void Receive(ColorantSeparations separations)
            {
                if (received)
                    throw new InvalidOperationException("The drawing of a band gives its colorant separations once.");
                received = true;
                Reduce(separations);
            }

            // End the drawing of a band: a band whose drawing gave no colorant separations is blank.
            public void End()
            {
                if (!received)
                    Reduce(null);
            }

            private void Reduce(ColorantSeparations separations)
            {
                reduction.ReduceRows(separations, rows, bits => {
                    for (int plane = 0; plane < bits.Length; ++plane)
                        tiff.WriteRow(plane, bits[plane]);
                });
            }
        }

        // The samples of a TIFF across a length, in inches, at a number of samples to an inch.
        private static int TiffSamples(float inches, int samplesPerInch)
        {
            return (int)Math.Ceiling(inches * samplesPerInch);
        }

        // Get the file extension for a world file.
        private string WorldFileExtension(string extension)
        {
            if (extension.Length == 4) {
                return "." + extension[1].ToString() + extension[3].ToString() + "w";
            }
            else {
                return extension + "w";
            }
        }

        // Create a world file using the given coordinate mapper.
        // See https://en.wikipedia.org/wiki/World_file
        private void CreateWorldFile(string worldFileName, RectangleF rect, float bitmapWidth, float bitmapHeight, bool rotated, CoordinateMapper mapperForWorldFile)
        {
            Matrix transform = Geometry.CreateInvertedRectangleTransform(new RectangleF(0, 0, bitmapWidth, bitmapHeight), rect);
            if (rotated) {
                // The bitmap's coordinates are a quarter turn clockwise from the drawing's, so
                // (x, y) -> (y, bitmapHeight - x) takes a pixel back to where it was drawn.
                transform.Multiply(new Matrix(0, -1, 1, 0, 0, bitmapHeight), MatrixOrder.Prepend);
            }
            CreateWorldFile(worldFileName, transform, mapperForWorldFile);
        }

        // Create a world file of an image whose pixels the given transform takes to the map.
        private void CreateWorldFile(string worldFileName, Matrix transform, CoordinateMapper mapperForWorldFile)
        {
            double a, b, c, d, e, f;
            PointF[] transformedPoints = Geometry.TransformPoints(new PointF[] { new PointF(0, 0), new PointF(1, 0), new PointF(0, 1) }, transform);
            double[] realX = new double[transformedPoints.Length];
            double[] realY = new double[transformedPoints.Length];
            for (int i = 0; i < transformedPoints.Length; ++i) {
                mapperForWorldFile.GetRealWorld(transformedPoints[i], out realX[i], out realY[i]);
            }

            c = realX[0];
            f = realY[0];
            a = realX[1] - c;
            d = realY[1] - f;
            b = realX[2] - c;
            e = realY[2] - f;

            using (TextWriter writer = new StreamWriter(worldFileName)) {
                writer.WriteLine(a.ToString("F10", CultureInfo.InvariantCulture));
                writer.WriteLine(d.ToString("F10", CultureInfo.InvariantCulture));
                writer.WriteLine(b.ToString("F10", CultureInfo.InvariantCulture));
                writer.WriteLine(e.ToString("F10", CultureInfo.InvariantCulture));
                writer.WriteLine(c.ToString("F5", CultureInfo.InvariantCulture));
                writer.WriteLine(f.ToString("F5", CultureInfo.InvariantCulture));
            }
        }

    }


}
