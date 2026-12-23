using System;
using System.Collections.Generic;
using System.Text;

using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;
using PurplePen.Graphics2D;

using PointF = System.Drawing.PointF;
using RectangleF = System.Drawing.RectangleF;

namespace PurplePen.MapModel
{
    // An object of a PDF document that content streams name as a resource. Its name is the same in all the form XObjects and
    // patterns of the document, so that content streams with the same operators draw the same.
    internal sealed class PdfNamedObject
    {
        // Make a named object.
        // category: the entry of a resource dictionary that holds the object, for example /XObject.
        // name: the name of the object in the category, with its slash.
        // pdfObject: the object, which the document has as an indirect object.
        public PdfNamedObject(string category, string name, PdfObject pdfObject)
        {
            Category = category;
            Name = name;
            Object = pdfObject;
        }

        public string Category { get; }

        public string Name { get; }

        public PdfObject Object { get; }
    }

    // A content stream of PDF that the PDF encoding writes: its operators, and the resources that they name. The
    // coordinates are those of a map, millimetres with the Y axis up, and each number has as few decimals as it needs
    // (SvgNumbers.FormatDecimal).
    internal sealed class PdfContentStream
    {
        private const int PointDecimals = 4;        // Of a millimetre, in a point, a pen width and the size of a font.
        private const int DashDecimals = 6;         // Of a millimetre, in a dash pattern, so that a long run does not drift.
        private const int LinearDecimals = 7;       // In the linear part of a matrix.
        private const int ColorDecimals = 5;        // In a component of a color.

        // The tag of the marked content that refers to the records of the maps.
        private const string ReferenceTag = "/NPP";

        // The distance of the control points of a quarter of a circle of radius 1 from its ends.
        private const double QuarterCircleControl = 0.5522847498307936;

        private readonly StringBuilder operators = new StringBuilder();
        private readonly SortedDictionary<string, PdfNamedObject> resources = new SortedDictionary<string, PdfNamedObject>(StringComparer.Ordinal);
        private readonly Stack<PenState> savedPens = new Stack<PenState>();
        private PenState pen;                       // The pen of the graphics state, as far as the stream has set it.

        // The operators of the stream, in its present state.
        public string Operators
        {
            get { return operators.ToString(); }
        }

        // Add the resources that the operators name to a resource dictionary.
        // resourceDictionary: the resource dictionary.
        public void AddResourcesTo(PdfResources resourceDictionary)
        {
            foreach (PdfNamedObject resource in resources.Values) {
                PdfDictionary category = (PdfDictionary)resourceDictionary.Elements.GetValue(resource.Category, VCF.Create);
                category.Elements[resource.Name] = resource.Object.Reference;
            }
        }

        // Save the graphics state (q).
        public void Save()
        {
            savedPens.Push(pen);
            operators.Append("q\n");
        }

        // Restore the graphics state (Q).
        public void Restore()
        {
            pen = savedPens.Pop();
            operators.Append("Q\n");
        }

        // Prepend a transformation to the current transformation matrix (cm).
        // matrix: the transformation.
        public void Transform(Matrix matrix)
        {
            float[] elements = matrix.Elements;
            Transform(elements[0], elements[1], elements[2], elements[3], elements[4], elements[5]);
        }

        // Prepend a transformation to the current transformation matrix (cm).
        // m11, m12, m21, m22: the linear part.
        // dx, dy: the translation.
        public void Transform(double m11, double m12, double m21, double m22, double dx, double dy)
        {
            Append(m11, LinearDecimals).Append(m12, LinearDecimals).Append(m21, LinearDecimals).Append(m22, LinearDecimals);
            Append(dx, PointDecimals).Append(dy, PointDecimals).End("cm");
        }

        // Set the parameters of the graphics state that a graphics state dictionary gives (gs).
        // graphicsState: the graphics state dictionary.
        public void SetGraphicsState(PdfNamedObject graphicsState)
        {
            Append(graphicsState).End("gs");
        }

        // Set the color of the fills or of the strokes.
        // colorOperator: the operator: k, K, rg or RG for the components of a device color space, and scn or SCN for those of
        //   the color space set.
        // components: the components of the color.
        // pattern: the pattern that paints in the color, or null.
        public void SetColor(string colorOperator, IReadOnlyList<float> components, PdfNamedObject pattern = null)
        {
            foreach (float component in components)
                Append(component, ColorDecimals);
            if (pattern != null)
                Append(pattern);
            End(colorOperator);
        }

        // Set the color space of the fills or of the strokes.
        // colorSpaceOperator: the operator: cs or CS.
        // colorSpace: the color space.
        public void SetColorSpace(string colorSpaceOperator, PdfNamedObject colorSpace)
        {
            Append(colorSpace).End(colorSpaceOperator);
        }

        // Set the parameters of the strokes that a pen gives, each only when the graphics state has another value of it, or
        // when the stream has not set it.
        // stroke: the pen.
        public void SetPen(Stroke stroke)
        {
            string width = SvgNumbers.FormatDecimal(stroke.Width, PointDecimals);
            if (width != pen.Width)
                Append(width).End("w");
            pen.Width = width;

            string cap = (stroke.Caps == LineCapMode.Round) ? "1" : (stroke.Caps == LineCapMode.Square) ? "2" : "0";
            if (cap != pen.Cap)
                Append(cap).End("J");
            pen.Cap = cap;

            string join = (stroke.Join == LineJoinMode.Round) ? "1" : (stroke.Join == LineJoinMode.Bevel) ? "2" : "0";
            if (join != pen.Join)
                Append(join).End("j");
            pen.Join = join;

            if (join == "0") {
                string miterLimit = SvgNumbers.FormatDecimal(stroke.MiterLimit, PointDecimals);
                if (miterLimit != pen.MiterLimit)
                    Append(miterLimit).End("M");
                pen.MiterLimit = miterLimit;
            }

            string dashes = FormatDashes(stroke);
            if (dashes != pen.Dashes)
                Append(dashes).End("d");
            pen.Dashes = dashes;
        }

        // The operands of the dash pattern of a pen: the lengths of the dashes and the gaps, and the phase, which PDF has at 0
        // or above.
        // stroke: the pen.
        private static string FormatDashes(Stroke stroke)
        {
            if (stroke.DashPattern == null)
                return "[] 0";

            StringBuilder dashes = new StringBuilder("[");
            double period = 0;
            foreach (float length in stroke.DashPattern) {
                dashes.Append(period == 0 ? "" : " ").Append(SvgNumbers.FormatDecimal(length, DashDecimals));
                period += length;
            }
            double phase = stroke.DashPhase - Math.Floor(stroke.DashPhase / period) * period;
            return dashes.Append("] ").Append(SvgNumbers.FormatDecimal(phase, DashDecimals)).ToString();
        }

        // The transformation of the points of the figures that are appended to the current path, or null. The operators have no
        // transformation within a path (ISO 32000-1, 8.2), so it is how one path has a shape at several poses.
        public Matrix PathTransformation { get; set; }

        // Append figures of lines and Bezier curves to the current path (m, l, c and h).
        // parts: the parts of the figures.
        public void AppendPath(IReadOnlyList<GraphicsPathPart> parts)
        {
            foreach (GraphicsPathPart part in parts) {
                PointF[] points = part.Points;
                switch (part.Kind) {
                    case GraphicsPathPartKind.Start:
                        AppendPoint(points[0]).End("m");
                        break;
                    case GraphicsPathPartKind.Lines:
                        foreach (PointF point in points)
                            AppendPoint(point).End("l");
                        break;
                    case GraphicsPathPartKind.Beziers:
                        for (int index = 0; index + 2 < points.Length; index += 3)
                            AppendPoint(points[index]).AppendPoint(points[index + 1]).AppendPoint(points[index + 2]).End("c");
                        break;
                    case GraphicsPathPartKind.Close:
                        End("h");
                        break;
                }
            }
        }

        // Append a rectangle to the current path (re). The path transformation does not apply to it.
        // rectangle: the rectangle.
        public void AppendRectangle(RectangleF rectangle)
        {
            Append(rectangle.X, PointDecimals).Append(rectangle.Y, PointDecimals);
            Append(rectangle.Width, PointDecimals).Append(rectangle.Height, PointDecimals).End("re");
        }

        // Append an ellipse with its axes along the axes of the coordinates to the current path, as four Bezier curves.
        // center: the center.
        // radiusX, radiusY: the radii.
        public void AppendEllipse(PointF center, double radiusX, double radiusY)
        {
            AppendArc(center, radiusX, radiusY, 0, 360);
            End("h");
        }

        // Append an arc of an ellipse to the current path as a figure of its own, a Bezier curve for each quarter of a turn or
        // less.
        // center: the center.
        // radiusX, radiusY: the radii.
        // startAngle, sweepAngle: the angles in degrees, from the X axis toward the Y axis.
        public void AppendArc(PointF center, double radiusX, double radiusY, double startAngle, double sweepAngle)
        {
            int curves = Math.Max(1, (int)Math.Ceiling(Math.Abs(sweepAngle) / 90 - 1E-6));
            double step = sweepAngle / curves * Math.PI / 180;
            double control = (Math.Abs(sweepAngle) == 90 * curves) ? Math.Sign(sweepAngle) * QuarterCircleControl : 4.0 / 3.0 * Math.Tan(step / 4);
            double angle = startAngle * Math.PI / 180;
            double cos = Math.Cos(angle), sin = Math.Sin(angle);
            AppendPoint(center.X + radiusX * cos, center.Y + radiusY * sin).End("m");
            for (int curve = 1; curve <= curves; ++curve) {
                double nextCos = Math.Cos(angle + curve * step), nextSin = Math.Sin(angle + curve * step);
                AppendPoint(center.X + radiusX * (cos - control * sin), center.Y + radiusY * (sin + control * cos));
                AppendPoint(center.X + radiusX * (nextCos + control * nextSin), center.Y + radiusY * (nextSin - control * nextCos));
                AppendPoint(center.X + radiusX * nextCos, center.Y + radiusY * nextSin).End("c");
                cos = nextCos;
                sin = nextSin;
            }
        }

        // Fill the current path (f or f*).
        // fillRule: the fill rule.
        public void Fill(AreaFillMode fillRule)
        {
            End(fillRule == AreaFillMode.Alternate ? "f*" : "f");
        }

        // Stroke the current path (S).
        public void Stroke()
        {
            End("S");
        }

        // Intersect the clipping path with the current path (W or W*), and end the path.
        // fillRule: the fill rule.
        public void Clip(AreaFillMode fillRule)
        {
            End(fillRule == AreaFillMode.Alternate ? "W* n" : "W n");
        }

        // Paint an XObject (Do).
        // xObject: the XObject.
        public void Paint(PdfNamedObject xObject)
        {
            Append(xObject).End("Do");
        }

        // Show glyphs upright, each at its own position, as a text object: filled, or stroked with the pen set.
        // glyphs: the font of each glyph, the glyph index in it, and the position of its origin on the baseline.
        // emHeight: the size of the fonts.
        // isOutline: whether the outlines of the glyphs are stroked.
        public void ShowGlyphs(IEnumerable<(PdfNamedObject Font, ushort Glyph, PointF Position)> glyphs, float emHeight, bool isOutline)
        {
            End("BT");
            if (isOutline)
                Append("1").End("Tr");
            PdfNamedObject currentFont = null;
            double lineX = 0, lineY = 0;
            foreach ((PdfNamedObject font, ushort glyph, PointF position) in glyphs) {
                if (font != currentFont)
                    Append(font).Append(emHeight, PointDecimals).End("Tf");
                currentFont = font;
                double x = Math.Round(position.X, PointDecimals), y = Math.Round(position.Y, PointDecimals);
                Append(x - lineX, PointDecimals).Append(y - lineY, PointDecimals).End("Td");
                lineX = x;
                lineY = y;
                Append("<" + glyph.ToString("X4") + ">").End("Tj");
            }
            if (isOutline)
                Append("0").End("Tr");
            End("ET");
        }

        // Begin a marked-content sequence whose property list refers to the records of the maps (BDC). The references have
        // the letters of the attributes of an SVG file: m for the number of the map, c for the position of the palette color,
        // s for the number of the symbol definition, k for the symbol keys, separated by spaces, and g for the place of the
        // coverage prototype (ISO 32000-1, 14.6).
        // references: each reference, its letter and its value: an integer or a text.
        public void BeginReferences(params (char Letter, object Value)[] references)
        {
            StringBuilder properties = new StringBuilder("<<");
            foreach ((char letter, object value) in references) {
                properties.Append('/').Append(letter).Append(' ');
                string text = value as string;
                properties.Append(text != null ? FormatText(text) : SvgNumbers.FormatInteger((int)value));
            }
            Append(ReferenceTag).Append(properties.Append(">>").ToString()).End("BDC");
        }

        // End the marked-content sequence that began last (EMC).
        public void EndReferences()
        {
            End("EMC");
        }

        // A text as a text string of PDF: a literal string for ASCII, and otherwise UTF-16 with a byte order mark in
        // hexadecimal digits.
        // text: the text.
        private static string FormatText(string text)
        {
            StringBuilder literal = new StringBuilder("(");
            foreach (char character in text) {
                if (character < ' ' || character > '~')
                    return "<FEFF" + Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(text)) + ">";
                if (character == '(' || character == ')' || character == '\\')
                    literal.Append('\\');
                literal.Append(character);
            }
            return literal.Append(')').ToString();
        }

        // Append the coordinates of a point.
        private PdfContentStream AppendPoint(PointF point)
        {
            return AppendPoint(point.X, point.Y);
        }

        // Append the coordinates of a point, which the path transformation has moved.
        private PdfContentStream AppendPoint(double x, double y)
        {
            if (PathTransformation != null) {
                float[] elements = PathTransformation.Elements;
                (x, y) = (x * elements[0] + y * elements[2] + elements[4], x * elements[1] + y * elements[3] + elements[5]);
            }
            return Append(x, PointDecimals).Append(y, PointDecimals);
        }

        // Append the name of a resource, and keep the resource.
        private PdfContentStream Append(PdfNamedObject resource)
        {
            resources[resource.Category + resource.Name] = resource;
            return Append(resource.Name);
        }

        // Append a number with at most a number of decimals.
        private PdfContentStream Append(double number, int decimals)
        {
            return Append(SvgNumbers.FormatDecimal(number, decimals));
        }

        // Append an operand.
        private PdfContentStream Append(string operand)
        {
            operators.Append(operand).Append(' ');
            return this;
        }

        // Append an operator, which ends the line.
        private void End(string pdfOperator)
        {
            operators.Append(pdfOperator).Append('\n');
        }

        // The operands of the parameters of the strokes that the graphics state has, each null when the stream has not set it.
        private struct PenState
        {
            public string Width, Cap, Join, MiterLimit, Dashes;
        }
    }
}
