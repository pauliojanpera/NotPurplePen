using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;

using RectangleF = System.Drawing.RectangleF;

namespace PurplePen.MapModel
{
    // The objects that the content streams of the PDF encoding share in one PDF document, each made once: the transparency
    // groups, the shared shapes of the glyphs, the patterns, the color spaces, the graphics states and the fonts. The pages
    // of the document share them, too.
    internal sealed class PdfSharedObjects
    {
        // The names that a spot colorant cannot have in the document: the names of the process colorants, and the names with a
        // meaning of their own in PDF (ISO 32000-1, 8.6.6.4).
        private static readonly string[] reservedColorantNames = { "Cyan", "Magenta", "Yellow", "Black", "All", "None" };

        // The name of the embedded file of the records of the maps.
        public const string MapDocumentFileName = "npp-document.xml";

        private readonly PdfDocument document;
        private readonly Dictionary<(string Category, object Key), PdfNamedObject> namedObjects = new Dictionary<(string Category, object Key), PdfNamedObject>();
        private readonly Dictionary<Colorant, string> namesOfColorants = new Dictionary<Colorant, string>();
        private readonly HashSet<string> usedColorantNames = new HashSet<string>(reservedColorantNames, StringComparer.Ordinal);

        // Make the shared objects of a document.
        // document: the document.
        public PdfSharedObjects(PdfDocument document)
        {
            this.document = document;
        }

        // The document.
        public PdfDocument Document
        {
            get { return document; }
        }

        // The records of the maps that the document draws, which the document embeds (npp:document).
        public VectorFileDocument MapDocument { get; } = new VectorFileDocument { WritesMapContent = true };

        // Embed the records of the maps in the document as a file, when a map has begun: the element npp:document as an XML
        // document of its own (ISO 32000-1, 7.11.4).
        public void EmbedMapDocument()
        {
            if (MapDocument.Maps.Count == 0)
                return;

            StringBuilder text = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
            MapDocument.Write(text, true, null);
            document.AddEmbeddedFile(MapDocumentFileName, new MemoryStream(new UTF8Encoding(false).GetBytes(text.ToString())));
        }

        // The object of a key, which the first call for the key makes.
        // category: the entry of a resource dictionary that holds the object, for example /XObject.
        // prefix: the letters with which the name of the object begins.
        // key: the key, which is compared by its value.
        // make: the function that makes the object.
        public PdfNamedObject Share(string category, string prefix, object key, Func<PdfObject> make)
        {
            PdfNamedObject namedObject;
            if (!namedObjects.TryGetValue((category, key), out namedObject)) {
                PdfObject pdfObject = make();
                if (pdfObject.Reference == null)
                    document.Internals.AddObject(pdfObject);
                namedObject = new PdfNamedObject(category, "/" + prefix + SvgNumbers.FormatInteger(namedObjects.Count), pdfObject);
                namedObjects.Add((category, key), namedObject);
            }
            return namedObject;
        }

        // The form XObject of a content stream. Content streams with the same operators, bounds and transparency group are one
        // form XObject, as the names in them name the same objects.
        // prefix: the letters with which the name of the form XObject begins.
        // content: the content stream.
        // bounds: the bounds of what it draws.
        // group: the entries of the transparency group dictionary of the form XObject, as PDF writes them, or null for a form
        //   XObject that is not a transparency group.
        public PdfNamedObject ShareForm(string prefix, PdfContentStream content, RectangleF bounds, (string ColorSpace, bool IsIsolated)? group)
        {
            string digest = Convert.ToHexString(SHA256.HashData(Encoding.Latin1.GetBytes(content.Operators)));
            return Share("/XObject", prefix, (digest, bounds, group), () => {
                PdfDictionary form = MakeStream(content, bounds);
                form.Elements.SetName("/Type", "/XObject");
                form.Elements.SetName("/Subtype", "/Form");
                if (group.HasValue) {
                    PdfDictionary groupDictionary = new PdfDictionary(document);
                    groupDictionary.Elements.SetName("/S", "/Transparency");
                    if (group.Value.IsIsolated)
                        groupDictionary.Elements.SetName("/CS", group.Value.ColorSpace);
                    groupDictionary.Elements.SetBoolean("/I", group.Value.IsIsolated);
                    groupDictionary.Elements.SetBoolean("/K", false);
                    form.Elements["/Group"] = groupDictionary;
                }
                return form;
            });
        }

        // Make the stream of a form XObject or of a pattern, with its resources and its bounding box.
        // content: the content stream.
        // bounds: the bounding box.
        public PdfDictionary MakeStream(PdfContentStream content, RectangleF bounds)
        {
            PdfDictionary dictionary = new PdfDictionary(document);
            dictionary.CreateStream(Encoding.Latin1.GetBytes(content.Operators));
            dictionary.Stream.Zip();
            dictionary.Elements["/BBox"] = MakeNumbers(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
            PdfResources resources = new PdfResources(document);
            content.AddResourcesTo(resources);
            dictionary.Elements["/Resources"] = resources;
            return dictionary;
        }

        // Make an array of numbers.
        // numbers: the numbers.
        public PdfArray MakeNumbers(params double[] numbers)
        {
            PdfArray array = new PdfArray(document);
            foreach (double number in numbers)
                array.Elements.Add(new PdfReal(number));
            return array;
        }

        // The name of a colorant in the document, with its slash. A process colorant has its own name, which a device takes as
        // its process colorant (ISO 32000-1, 8.6.6.5). Two spot colorants are two plates also when they have one name, so a
        // spot colorant whose name is taken gets a number after it.
        // colorant: the colorant.
        public string NameOf(Colorant colorant)
        {
            string name;
            if (!namesOfColorants.TryGetValue(colorant, out name)) {
                name = colorant.Name;
                for (int number = 2; !colorant.IsProcessColorant && !usedColorantNames.Add(name); ++number)
                    name = colorant.Name + " " + SvgNumbers.FormatInteger(number);
                namesOfColorants.Add(colorant, name);
            }
            return "/" + name;
        }
    }
}
