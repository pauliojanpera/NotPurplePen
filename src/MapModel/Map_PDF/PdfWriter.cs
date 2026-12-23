/* Copyright (c) 2011, Peter Golde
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
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;

using SysDraw = System.Drawing;
using PointF = System.Drawing.PointF;
using RectangleF = System.Drawing.RectangleF;
using SizeF = System.Drawing.SizeF;

using PurplePen.MapModel;
using PurplePen.Graphics2D;

using PdfSharp.Pdf;
using PdfSharp.Drawing;
using PdfSharp.Fonts;

namespace PurplePen.MapModel
{
    // These should only be created by PdfWriter.
    internal class PdfDocumentWriter: IPdfDocumentWriter
    {
        private string fileName;
        private PdfDocument document;
        private PdfGlyphSubstituter glyphSubstituter;
        private PdfSharedObjects sharedObjects;    // The objects that the palette colors of the maps share.
        private IColorConverter colorConverter;    // Gives the RGB values of a document in RGB, or null for the conversion of the display.
        private PdfDictionary lastPageImage;    // The image of the last page that AddImagePage added.

        static PdfDocumentWriter()
        {
            // Set our font resolver so we can use our fonts in PDF output. This is tightly
            // coupled with PdfGraphicsTarget because it relies on the same font resolver to get the font data for measuring text.
           GlobalFontSettings.FontResolver = new PdfFontResolver();
        }

        // Create a PdfDocumentWriter with the given title.
        public PdfDocumentWriter(string fileName, string title, bool cmykMode, IColorConverter colorConverter)
        {
            this.fileName = fileName;
            this.colorConverter = colorConverter;
            document = new PdfDocument();
            sharedObjects = new PdfSharedObjects(document);

            // Declare PDF 1.4 rather than PdfSharp's default of 1.7. Everything we emit is within
            // 1.4 -- transparency groups, blend modes and soft masks were all introduced there, and
            // we never write the object or cross-reference streams that would require 1.5. Some
            // print-shop RIPs are conservative about the version in the header, and Purple Pen 3.5.5
            // produced 1.4 files that printed without trouble, so there is nothing to gain by
            // claiming a higher version than we use.
            document.Version = 14;

            document.Info.Title = title;
            document.Options.NoCompression = false;
            document.Options.CompressContentStreams = true;
            document.Options.ColorMode = cmykMode ? PdfColorMode.Cmyk : PdfColorMode.Rgb;

            // Hook text rendering so the graphics targets can hand PDFsharp the glyphs that
            // HarfBuzz shaped, rather than letting PDFsharp map characters to glyphs itself.
            // The event belongs to the document, so it is hooked once here and the substituter
            // is shared by every page's graphics target.
            glyphSubstituter = new PdfGlyphSubstituter();
            document.RenderEvents.RenderTextEvent += glyphSubstituter.OnRenderText;
        }

        // Create an empty page of the given size.
        private PdfPage AddPage(SizeF sizeInInches)
        {
            PdfPage page = document.AddPage();

            // Set the sizes
            var pageSize = new PdfRectangle(new XRect(0, 0, sizeInInches.Width * 72.0F, sizeInInches.Height * 72.0F));
            page.MediaBox = page.ArtBox = page.BleedBox = page.TrimBox = page.CropBox = pageSize;
            return page;
        }

        // Get a page.
        public IGraphicsTarget BeginPage(SizeF sizeInInches)
        {
            PdfPage page = AddPage(sizeInInches);

            // Get an XGraphics object for drawing
            XGraphics gfx = XGraphics.FromPdfPage(page);

            // Get a graphics target
            IGraphicsTarget target = new Pdf_GraphicsTarget(gfx, document.Options.ColorMode == PdfColorMode.Cmyk, glyphSubstituter, colorConverter, sharedObjects);

            // Change units to hundreths of inch from points.
            Matrix matrix = new Matrix();
            matrix.Scale(72F / 100F, 72F / 100F);
            target.PushTransform(matrix);

            return target;
        }

        // Add a page whose only content is an image. The pixels are compressed as they come, so the image is never whole in
        // memory, and it is one image, so a reader that smooths the edges of images shows no seams in it.
        public void AddImagePage(SizeF sizeInInches, SysDraw.Size imageSize, float dpi, Action<Stream> writePixels)
        {
            PdfPage page = AddPage(sizeInInches);
            byte[] data;
            using (MemoryStream compressed = new MemoryStream()) {
                using (ZLibStream pixels = new ZLibStream(compressed, CompressionLevel.Optimal))
                    writePixels(pixels);
                data = compressed.ToArray();
            }

            if (lastPageImage == null || lastPageImage.Elements.GetInteger("/Width") != imageSize.Width || !lastPageImage.Stream.Value.AsSpan().SequenceEqual(data))
                lastPageImage = CreateImage(imageSize, data);

            const string imageName = "/Image";
            PdfDictionary images = new PdfDictionary(document);
            images.Elements[imageName] = lastPageImage.Reference;
            page.Resources.Elements["/XObject"] = images;

            double width = imageSize.Width * 72.0 / dpi, height = imageSize.Height * 72.0 / dpi;
            string content = FormattableString.Invariant($"q {width:0.####} 0 0 {height:0.####} 0 {page.Height.Point - height:0.####} cm {imageName} Do Q");
            page.Contents.AppendContent().CreateStream(Encoding.ASCII.GetBytes(content));
        }

        // Create an image of the document.
        // size: the size of the image, in pixels.
        // data: the pixels as red, green and blue, compressed with Flate.
        private PdfDictionary CreateImage(SysDraw.Size size, byte[] data)
        {
            PdfDictionary image = new PdfDictionary(document);
            image.Elements.SetName("/Type", "/XObject");
            image.Elements.SetName("/Subtype", "/Image");
            image.Elements.SetInteger("/Width", size.Width);
            image.Elements.SetInteger("/Height", size.Height);
            image.Elements.SetName("/ColorSpace", "/DeviceRGB");
            image.Elements.SetInteger("/BitsPerComponent", 8);
            image.Elements.SetName("/Filter", "/FlateDecode");
            image.CreateStream(data);
            document.Internals.AddObject(image);
            return image;
        }

        // Test whether a page is readable. Throws an exception if not.
        public static void TestReadingPage(string pathName, int pageNumber)
        {
            using (PdfImporter importer = new PdfImporter(pathName)) {
                PdfPage page = importer.GetPage(pageNumber);
                XForm xform = importer.GetXForm(pageNumber);
                xform.Dispose();
            }
        }

        // Get a page that is a copy of a PDF page.
        public IGraphicsTarget BeginCopiedPage(string importedPdfPath, int pageNumber)
        {
            using (PdfImporter pdfImporter = new PdfImporter(importedPdfPath)) {
                PdfPage pageToCopy = pdfImporter.GetPage(pageNumber);

                // Create an copy of an existing page
                PdfPage page = document.AddPage(pageToCopy);

                // Get an XGraphics object for drawing
                XGraphics gfx = XGraphics.FromPdfPage(page);

                // Get a graphics target
                IGraphicsTarget target = new Pdf_GraphicsTarget(gfx, document.Options.ColorMode == PdfColorMode.Cmyk, glyphSubstituter, colorConverter, sharedObjects);

                PointF cropBoxOriginInPoints = CropboxOriginInPoints(pageToCopy);

                // Change units to hundreths of inch from points.
                Matrix matrix = new Matrix();

                matrix.Translate(cropBoxOriginInPoints.X, cropBoxOriginInPoints.Y);
                matrix.Scale(72F / 100F, 72F / 100F);
                target.PushTransform(matrix);

                //pageToCopy.Close();

                return target;
            }
        }

        // Get a page that is a copy of a PDF page.
        // sizeInInches is the size of the new page, in inches.
        // partialSourcePageInInches is the rectangle on the source page to copy, in inches. This maps to destinationCropInInches.
        // destinationCropInInches in the rectangle on the destination page to draw into, in inches. If you want the whole page, use new RectangleF(0,0,sizeInInches.Width,sizeInInches.Height)
        // isTurned tells whether the new page is the destination page after a quarter turn clockwise.
        public IGraphicsTarget BeginCopiedPartialPage(string importedPdfPath, int pageNumber, SizeF sizeInInches, RectangleF partialSourcePageInInches, RectangleF destinationCropInInches,
                                                      bool isTurned = false)
        {
            using (PdfImporter pdfImporter = new PdfImporter(importedPdfPath))
            using (XForm xformToCopy = pdfImporter.GetXForm(pageNumber)) {
                PdfPage pageToCopy = pdfImporter.GetPage(pageNumber);

                PointF cropBoxOriginInPoints = CropboxOriginInPoints(pageToCopy);

                IGraphicsTarget target = BeginPage(sizeInInches);
                Matrix turn = isTurned ? new Matrix(0, 1, -1, 0, sizeInInches.Width * 100, 0) : new Matrix();

                // Initial target is entire page. Push a clip to restrict to destinationCropInInches.
                RectangleF destRect = new RectangleF(destinationCropInInches.Left * 100, destinationCropInInches.Top * 100, destinationCropInInches.Width * 100, destinationCropInInches.Height * 100);
                target.PushClip(Geometry.TransformRectangle(turn, destRect));

                // Create transform that maps the source page to the destination crop rect. Destination is in hundreths of inches so must match that.
                RectangleF srcRect = new RectangleF(partialSourcePageInInches.Left * 100, partialSourcePageInInches.Top * 100, partialSourcePageInInches.Width * 100, partialSourcePageInInches.Height * 100);
                srcRect.Offset(cropBoxOriginInPoints.X / 72 * 100, cropBoxOriginInPoints.Y / 72 * 100);
                Matrix transform = Geometry.CreateRectangleTransform(srcRect, destRect);
                transform.Multiply(turn, MatrixOrder.Append);

                target.PushTransform(transform);
                XGraphics xGraphics = ((Pdf_GraphicsTarget)target).XGraphics;
                xGraphics.DrawImage(xformToCopy, new XRect(0, 0, xformToCopy.PointWidth / 72F * 100F, xformToCopy.PointHeight / 72F * 100F));
                target.PopTransform();
                target.PopClip();

                return target;
            }
        }

        private PointF CropboxOriginInPoints(PdfPage pageToCopy)
        {
            PdfRectangle cropRect = pageToCopy.CropBox;
            if (!cropRect.IsZero) {
                double translateX = cropRect.Location.X;
                double translateY = pageToCopy.Height.Point - (cropRect.Location.Y + cropRect.Size.Height);
                return new PointF((float)translateX, (float)translateY);
            }
            else {
                return new PointF();
            }
        }

        public void EndPage(IGraphicsTarget target)
        {
            target.Dispose();
        }

        // Whether the document embeds the content of the maps that began on its pages, and not only the tables of the palette
        // colors and the symbol definitions that they draw.
        public bool WriteMapContent
        {
            get { return sharedObjects.MapDocument.WritesMapContent; }
            set { sharedObjects.MapDocument.WritesMapContent = value; }
        }

        public bool HasOutputIntent { get; set; } = true;

        // Name the output condition of the colors of the document (ISO 32000-1, 14.11.5): that of CMYK values by its name in the
        // registry of the ICC, which needs no profile, and sRGB with the profile that PDFsharp has for it.
        private void AddOutputIntent()
        {
            PdfDictionary outputIntent = new PdfDictionary(document);
            outputIntent.Elements.SetName("/Type", "/OutputIntent");
            outputIntent.Elements.SetString("/RegistryName", "http://www.color.org");
            if (document.Options.ColorMode == PdfColorMode.Cmyk) {
                outputIntent.Elements.SetName("/S", "/GTS_PDFX");
                outputIntent.Elements.SetString("/OutputConditionIdentifier", "FOGRA51");
            }
            else {
                outputIntent.Elements.SetName("/S", "/GTS_PDFA1");
                outputIntent.Elements.SetString("/OutputConditionIdentifier", "sRGB");
                outputIntent.Elements.SetString("/Info", "sRGB IEC61966-2.1");
                outputIntent.Elements.SetReference("/DestOutputProfile", AddProfileOfSrgb());
            }
            document.Internals.Catalog.Elements["/OutputIntents"] = new PdfArray(document, outputIntent);
        }

        // Add the ICC profile of sRGB to the document.
        private PdfDictionary AddProfileOfSrgb()
        {
            PdfDictionary profile = new PdfDictionary(document);
            profile.Elements.SetInteger("/N", 3);
            using (Stream resource = typeof(PdfDocument).Assembly.GetManifestResourceStream("PdfSharp.Resources.sRGB2014.icc")) {
                byte[] data = new byte[resource.Length];
                resource.ReadExactly(data);
                profile.CreateStream(data);
            }
            profile.Stream.Zip();
            document.Internals.AddObject(profile);
            return profile;
        }

        // Save the PDF 
        public void Save()
        {
            sharedObjects.EmbedMapDocument();
            if (HasOutputIntent)
                AddOutputIntent();
            document.Save(fileName);
        }
    }

    // Class that can create PdfDocumentWriter instances.
    public class PdfWriter: IPdfWriter
    {
        public bool CanReadPdfPage(string pdfImport, int pageImport)
        {
            try {
                PdfDocumentWriter.TestReadingPage(pdfImport, pageImport);
            }
            catch (Exception) {
                return false;
            }

            return true;
        }

        public IPdfDocumentWriter CreateDocument(string fileName, string title, bool cmykMode, IColorConverter colorConverter = null)
        {
            return new PdfDocumentWriter(fileName, title, cmykMode, colorConverter);
        }
    }
}
