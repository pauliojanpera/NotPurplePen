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

        // Create an instance that draws a map display, which is a clone for the output (MapDisplay.CloneForOutput).
        public ExportBitmap(MapDisplay mapDisplay)
        {
            this.mapDisplay = mapDisplay;
        }

        // Create a bitmap file of the mapDisplay supplied at construction.
        // If mapperForWorldFile is not null and real world coords are defined, also create a world file.
        // isTurned: whether the image is turned a quarter turn clockwise.
        public void CreateBitmap(string fileName, RectangleF rect, GraphicsBitmapFormat imageFormat, float dpi, CoordinateMapper mapperForWorldFile, float scaleRatio = 1.0F, int quality = 80, bool isTurned = false)
        {
            Matrix transform = CreateMapToBitmap(rect, dpi, scaleRatio, isTurned, out SizeF unturnedSize, out Size size);
            IGraphicsBitmap bitmap = Services.BitmapLoader.CreateEmptyBitmap(size.Width, size.Height);
            bitmap.HorizontalResolution = dpi;
            bitmap.VerticalResolution = dpi;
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
                CreateWorldFile(worldFileName, rect, unturnedSize.Width, unturnedSize.Height, isTurned, mapperForWorldFile);
            }
        }

        // Create the page of a preview that has the bitmap of a rectangle of the map, as CreateBitmap draws it. A bitmap that a printer prints is on its
        // paper.
        // pageNumber, courseDesignator: as every page of a preview has them.
        // printer: the printer, or null when no printer prints the bitmap.
        internal PreviewPage CreatePreviewPage(int pageNumber, CourseDesignator courseDesignator, RectangleF rect, float dpi, DeviceProfile printer, float scaleRatio, bool isTurned)
        {
            Matrix transform = CreateMapToBitmap(rect, dpi, scaleRatio, isTurned, out _, out Size size);
            MapDisplay proof = CreateProof((printer != null) ? new ScreenedView(printer, rect, scaleRatio) { IsTurned = isTurned, ImageResolution = dpi } : null);
            return (printer != null) ? new MapPreviewPage(pageNumber, courseDesignator, proof, size, new SizeF(dpi, dpi), transform)
                                     : new ImagePreviewPage(pageNumber, courseDesignator, proof, size, dpi, transform);
        }

        // Create the map display of the proof of a page.
        // page: the page, or null when no printer prints it (PresentationDrawing.OfProof).
        private MapDisplay CreateProof(ScreenedView page)
        {
            MapDisplay proof = mapDisplay.Clone();
            proof.Drawing = PresentationDrawing.OfProof(mapDisplay.Drawing.Presentation, DrawingTarget.Raster, page);
            return proof;
        }

        // Create the transformation from the map to the pixels of the bitmap of a rectangle of the map. The bitmap is turned by
        // drawing through the transformation, rather than by rotating the pixels after the fact.
        // unturnedSize: gets the size of the bitmap before the turn, in pixels, with parts of pixels.
        // size: gets the size of the bitmap, in whole pixels.
        private static Matrix CreateMapToBitmap(RectangleF rect, float dpi, float scaleRatio, bool isTurned, out SizeF unturnedSize, out Size size)
        {
            unturnedSize = new SizeF((rect.Width / 25.4F) * (dpi / scaleRatio), (rect.Height / 25.4F) * (dpi / scaleRatio));
            size = new Size((int)Math.Ceiling(unturnedSize.Width), (int)Math.Ceiling(unturnedSize.Height));
            Matrix transform = Geometry.CreateInvertedRectangleTransform(rect, new RectangleF(new PointF(), unturnedSize));
            if (isTurned) {
                // Quarter turn clockwise: (x, y) -> (height - y, x).
                size = new Size(size.Height, size.Width);
                transform.Multiply(new Matrix(0, 1, -1, 0, unturnedSize.Height, 0), MatrixOrder.Append);
            }
            return transform;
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

        // The TIFFs that the reader of the print queue of orienteering-tools takes: their samples to an inch, and the most samples
        // across and down.
        public const int QueueSamplesPerInchAcross = 1200, QueueSamplesPerInchDown = 600;
        public const int MaxQueueTiffWidth = 9984;
        public const int MaxQueueTiffHeight = 9472;

        // Create a TIFF of the colorant separations of the process colorants of the mapDisplay supplied at construction, 1
        // bit to a sample (SeparatedTiffWriter), on the four-color route (FourColorRoute), which draws with laser printing. Its
        // samples are those that a target device gets. If mapperForWorldFile is not null and real world coords are defined, also
        // create a world file.
        // isTurned: whether the page is turned a quarter turn clockwise.
        public void CreateSeparatedTiff(string fileName, RectangleF rect, DeviceProfile targetDevice, CoordinateMapper mapperForWorldFile, float scaleRatio = 1.0F, bool isTurned = false)
        {
            Size size = FourColorRoute.GetPageSize(targetDevice, rect, scaleRatio, isTurned);
            FourColorRoute route = new FourColorRoute(mapDisplay, targetDevice, rect, scaleRatio, isTurned);
            SeparatedTiffWriter tiff = new SeparatedTiffWriter(size.Width, size.Height, targetDevice.SamplesPerInchAcross, targetDevice.SamplesPerInchDown);
            route.Reduce(new Rectangle(new Point(0, 0), size), (band, bits) => {
                foreach (byte[][] row in bits) {
                    for (int plane = 0; plane < row.Length; ++plane)
                        tiff.WriteRow(plane, row[plane]);
                }
            });

            using (Stream stream = new FileStream(fileName, FileMode.Create, FileAccess.Write)) {
                tiff.Save(stream);
            }

            if (mapperForWorldFile != null && mapperForWorldFile.HasRealWorldCoords) {
                Matrix sampleToMap = route.MapToPixels;
                sampleToMap.Invert();
                string worldFileName = Path.ChangeExtension(fileName, WorldFileExtension(Path.GetExtension(fileName)));
                CreateWorldFile(worldFileName, sampleToMap, mapperForWorldFile);
            }
        }

        // Create the page of a preview that shows the paper on which a target device has printed a TIFF, as CreateSeparatedTiff draws it.
        // pageNumber, courseDesignator: as every page of a preview has them.
        internal PreviewPage CreatePreviewPageOfTiff(int pageNumber, CourseDesignator courseDesignator, RectangleF rect, DeviceProfile targetDevice, float scaleRatio, bool isTurned)
        {
            return new MapPreviewPage(pageNumber, courseDesignator, CreateProof(new ScreenedView(targetDevice, rect, scaleRatio) { IsTurned = isTurned }),
                                      FourColorRoute.GetPageSize(targetDevice, rect, scaleRatio, isTurned), new SizeF(targetDevice.SamplesPerInchAcross, targetDevice.SamplesPerInchDown),
                                      FourColorRoute.CreateMapToPixels(targetDevice, rect, scaleRatio, isTurned));
        }

        // Tell why the reader of the print queue does not take the TIFFs of a target device, or null when it takes those that are not
        // too large.
        // targetDevice: the target device.
        public static string DescribeOtherResolution(DeviceProfile targetDevice)
        {
            bool isTaken = targetDevice.SamplesPerInchAcross == QueueSamplesPerInchAcross && targetDevice.SamplesPerInchDown == QueueSamplesPerInchDown;
            return isTaken ? null : string.Format(MiscText.TiffHasOtherResolution, targetDevice.Name, targetDevice.SamplesPerInchAcross, targetDevice.SamplesPerInchDown,
                                                  QueueSamplesPerInchAcross, QueueSamplesPerInchDown);
        }

        // Tell why a TIFF of a rectangle of the map is larger than the reader of the print queue takes, or null when it takes the
        // TIFF.
        // rect: the rectangle.
        // targetDevice: the target device.
        // scaleRatio: the ratio of the print scale to the map scale.
        // isTurned: whether the page is turned a quarter turn.
        public static string DescribeTooLargeTiff(RectangleF rect, DeviceProfile targetDevice, float scaleRatio, bool isTurned)
        {
            Size size = FourColorRoute.GetPageSize(targetDevice, rect, scaleRatio, isTurned);
            if (IsTiffSizeTaken(size))
                return null;
            bool fitsTurned = !isTurned && IsTiffSizeTaken(FourColorRoute.GetPageSize(targetDevice, rect, scaleRatio, true));
            return string.Format(fitsTurned ? MiscText.TiffTooLargeUnlessTurned : MiscText.TiffTooLarge, size.Width, size.Height, MaxQueueTiffWidth, MaxQueueTiffHeight);
        }

        // Does the reader of the print queue take a TIFF of a size?
        // size: the size, in samples.
        private static bool IsTiffSizeTaken(Size size)
        {
            return size.Width <= MaxQueueTiffWidth && size.Height <= MaxQueueTiffHeight;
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
