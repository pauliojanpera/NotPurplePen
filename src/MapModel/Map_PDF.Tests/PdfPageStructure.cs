using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.Content;
using PdfSharp.Pdf.Content.Objects;
using PdfSharp.Pdf.IO;

namespace Map_PDF.Tests
{
    // A transparency group that a page of a PDF file paints, as the file gives it.
    internal sealed class PaintedGroup
    {
        // The graphics state at its painting: its blend mode, and the opacities of the fills and the strokes.
        public string BlendMode;
        public double FillOpacity, StrokeOpacity;

        // Whether the group is isolated (/I), and its color space (/CS), or null.
        public bool IsIsolated;
        public string ColorSpace;

        // The references of the marked content around its painting, by their letters: m and c.
        public Dictionary<char, string> References;

        // The form XObject, and the operators of its content stream: the name of each, and its operands as text.
        public PdfDictionary Form;
        public List<(string Name, string[] Operands)> Operators;

        // The references of each drawn object of the group, those of the marked content around it included: m, c, s, k and g.
        public List<Dictionary<char, string>> DrawnObjects;

        // Whether the content of the group sets the overprint.
        public bool Overprints;

        public override string ToString()
        {
            return FormattableString.Invariant($"{BlendMode} {FillOpacity}");
        }
    }

    // Reads the structure that the PDF encoding writes: the transparency groups that the pages of a PDF file paint, with their
    // graphics states and references, and the embedded document of the maps (npp:document).
    internal sealed class PdfPageStructure
    {
        public static readonly XNamespace Npp = "https://pauliojanpera.github.io/NotPurplePen/svg";

        private readonly PdfDocument document;

        // Open a PDF file.
        // fileName: the file.
        public PdfPageStructure(string fileName)
        {
            document = PdfReader.Open(fileName, PdfDocumentOpenMode.Import);
            Pages = document.Pages.Cast<PdfPage>().Select(ReadGroups).ToList();
        }

        // The transparency groups that each page paints, in their order.
        public IReadOnlyList<IReadOnlyList<PaintedGroup>> Pages { get; }

        // The document of the maps that the file embeds, or null.
        public XDocument ReadMapDocument()
        {
            PdfDictionary names = document.Internals.Catalog.Elements.GetDictionary("/Names");
            PdfDictionary embeddedFiles = (names != null) ? names.Elements.GetDictionary("/EmbeddedFiles") : null;
            if (embeddedFiles == null)
                return null;
            PdfArray entries = embeddedFiles.Elements.GetArray("/Names");
            PdfDictionary fileSpecification = entries.Elements.GetDictionary(1);
            PdfDictionary file = fileSpecification.Elements.GetDictionary("/EF").Elements.GetDictionary("/F");
            using (MemoryStream stream = new MemoryStream(file.Stream.UnfilteredValue))
                return XDocument.Load(stream);
        }

        // The operators of the content stream of a form XObject or a pattern.
        // stream: the form XObject or the pattern.
        public static List<(string Name, string[] Operands)> ReadOperators(PdfDictionary stream)
        {
            return ReadOperators(ContentReader.ReadContent(stream.Stream.UnfilteredValue));
        }

        // The resource that a content stream names.
        // resources: the resource dictionary of the content stream.
        // category: the entry of the resource dictionary, for example /XObject.
        // name: the name.
        public static PdfItem FindResource(PdfDictionary resources, string category, string name)
        {
            PdfItem item = resources.Elements.GetDictionary(category).Elements[name];
            PdfReference reference = item as PdfReference;
            return (reference != null) ? reference.Value : item;
        }

        // The operators of parsed content. The reader gives the operands of a marked content with a property list to an operator
        // of its own before the operator BDC, which gets them back here.
        private static List<(string Name, string[] Operands)> ReadOperators(CSequence content)
        {
            List<(string Name, string[] Operands)> operators = new List<(string Name, string[] Operands)>();
            string[] operandsOfPropertyList = null;
            foreach (COperator pdfOperator in content.OfType<COperator>()) {
                string[] operands = pdfOperator.Operands.Select(FormatOperand).ToArray();
                if (pdfOperator.OpCode.OpCodeName == OpCodeName.Dictionary)
                    operandsOfPropertyList = operands;
                else {
                    operators.Add((pdfOperator.Name, (pdfOperator.OpCode.OpCodeName == OpCodeName.BDC) ? operandsOfPropertyList : operands));
                    operandsOfPropertyList = null;
                }
            }
            return operators;
        }

        // An operand as text: a string gives its characters, and the others are as PDF writes them.
        private static string FormatOperand(CObject operand)
        {
            CString text = operand as CString;
            return (text != null) ? text.Value : operand.ToString();
        }

        // The references of the property list of a marked content, by their letters.
        // propertyList: the property list as PDF writes it, for example <</s 3/k (12 15)>>.
        private static Dictionary<char, string> ReadReferences(string propertyList)
        {
            Dictionary<char, string> references = new Dictionary<char, string>();
            foreach (Match match in Regex.Matches(propertyList, @"/(\w) (?:(\d+)|\(((?:[^()\\]|\\.)*)\)|<FEFF([0-9A-F]*)>)")) {
                string value = match.Groups[2].Success ? match.Groups[2].Value
                             : match.Groups[3].Success ? Regex.Replace(match.Groups[3].Value, @"\\(.)", "$1")
                             : Encoding.BigEndianUnicode.GetString(Convert.FromHexString(match.Groups[4].Value));
                references.Add(match.Groups[1].Value[0], value);
            }
            return references;
        }

        // The transparency groups that a page paints.
        private static IReadOnlyList<PaintedGroup> ReadGroups(PdfPage page)
        {
            List<PaintedGroup> groups = new List<PaintedGroup>();
            Stack<Dictionary<char, string>> references = new Stack<Dictionary<char, string>>();
            references.Push(new Dictionary<char, string>());
            Stack<PdfDictionary> states = new Stack<PdfDictionary>();
            PdfDictionary state = null;
            foreach ((string name, string[] operands) in ReadOperators(ContentReader.ReadContent(page))) {
                switch (name) {
                    case "q":
                        states.Push(state);
                        break;
                    case "Q":
                        state = states.Pop();
                        break;
                    case "gs":
                        state = (PdfDictionary)FindResource(page.Resources, "/ExtGState", operands[0]);
                        break;
                    case "BDC":
                        references.Push(Add(references.Peek(), ReadReferences(operands[1])));
                        break;
                    case "EMC":
                        references.Pop();
                        break;
                    case "Do":
                        PdfDictionary form = (PdfDictionary)FindResource(page.Resources, "/XObject", operands[0]);
                        PdfDictionary group = form.Elements.GetDictionary("/Group");
                        if (group != null)
                            groups.Add(ReadGroup(form, group, state, references.Peek()));
                        break;
                }
            }
            return groups;
        }

        // A transparency group.
        // form: its form XObject.
        // group: its transparency group dictionary.
        // state: the graphics state dictionary at its painting.
        // references: the references of the marked content around its painting.
        private static PaintedGroup ReadGroup(PdfDictionary form, PdfDictionary group, PdfDictionary state, Dictionary<char, string> references)
        {
            PaintedGroup painted = new PaintedGroup {
                BlendMode = state.Elements.GetName("/BM").TrimStart('/'),
                FillOpacity = state.Elements.GetReal("/ca"),
                StrokeOpacity = state.Elements.GetReal("/CA"),
                IsIsolated = group.Elements.GetBoolean("/I"),
                ColorSpace = group.Elements.ContainsKey("/CS") ? group.Elements.GetName("/CS") : null,
                References = references,
                Form = form,
                Operators = ReadOperators(form),
                DrawnObjects = new List<Dictionary<char, string>>(),
            };

            Stack<Dictionary<char, string>> openReferences = new Stack<Dictionary<char, string>>();
            openReferences.Push(references);
            foreach ((string name, string[] operands) in painted.Operators) {
                if (name == "BDC") {
                    openReferences.Push(Add(openReferences.Peek(), ReadReferences(operands[1])));
                    if (openReferences.Peek().ContainsKey('k'))
                        painted.DrawnObjects.Add(openReferences.Peek());
                }
                else if (name == "EMC")
                    openReferences.Pop();
                else if (name == "gs")
                    painted.Overprints = ((PdfDictionary)FindResource(form.Elements.GetDictionary("/Resources"), "/ExtGState", operands[0])).Elements.GetBoolean("/op");
            }
            return painted;
        }

        // The references of a marked content with those of the marked content around it.
        private static Dictionary<char, string> Add(Dictionary<char, string> around, Dictionary<char, string> references)
        {
            Dictionary<char, string> all = new Dictionary<char, string>(around);
            foreach (KeyValuePair<char, string> reference in references)
                all[reference.Key] = reference.Value;
            return all;
        }
    }
}
