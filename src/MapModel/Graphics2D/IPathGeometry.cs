using System;
using System.Collections.Generic;
using System.Drawing;

namespace PurplePen.Graphics2D
{
    // A filled path: the parts of a path, and the rule that finds the points that the path encloses. It keeps a copy of
    // the parts and their points.
    public sealed class FilledPath
    {
        private readonly GraphicsPathPart[] parts;
        private readonly AreaFillMode fillRule;
        private readonly RectangleF bounds;

        // Make a filled path.
        // parts: the parts of the path.
        // fillRule: the rule that finds the points that the path encloses.
        public FilledPath(IEnumerable<GraphicsPathPart> parts, AreaFillMode fillRule)
        {
            if (parts == null)
                throw new ArgumentNullException(nameof(parts));

            List<GraphicsPathPart> copies = new List<GraphicsPathPart>();
            float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
            foreach (GraphicsPathPart part in parts) {
                PointF[] points = (part.Points == null) ? null : (PointF[])part.Points.Clone();
                float[] weights = (part.Weights == null) ? null : (float[])part.Weights.Clone();
                copies.Add(new GraphicsPathPart(part.Kind, points, weights));
                if (points != null) {
                    foreach (PointF point in points) {
                        left = Math.Min(left, point.X);
                        top = Math.Min(top, point.Y);
                        right = Math.Max(right, point.X);
                        bottom = Math.Max(bottom, point.Y);
                    }
                }
            }

            this.parts = copies.ToArray();
            this.fillRule = fillRule;
            this.bounds = (left > right) ? RectangleF.Empty : RectangleF.FromLTRB(left, top, right, bottom);
        }

        // The parts of the path. Their points must not change.
        public IReadOnlyList<GraphicsPathPart> Parts
        {
            get { return parts; }
        }

        // The rule that finds the points that the path encloses.
        public AreaFillMode FillRule
        {
            get { return fillRule; }
        }

        // The bounds of the points of the path, its control points too, which hold the points that it encloses. A path
        // without points has empty bounds.
        public RectangleF Bounds
        {
            get { return bounds; }
        }
    }

    // The geometric conversions of a graphics library, which a map gets as it gets the metrics of the fonts (ITextMetrics)
    // and makes derived values with: the stroke shape of a path, the union of filled paths, and the outlines of the
    // glyphs of a text. Their results keep the curves of the paths of the library: lines, quadratic and cubic Bezier
    // curves and conics (GraphicsPathPartKind). Several threads can call the conversions at the same time.
    public interface IPathGeometry
    {
        // The stroke shape of a path for a pen without dashes: the outline of the band that the pen covers along the path,
        // a path that the nonzero rule fills. The offset of a curve is not a curve of its kind, so the outline is an
        // approximation, and the tolerance is the largest distance of the outline from the exact stroke shape.
        // path: the parts of the path.
        // width, caps, join, miterLimit: the pen, as IGraphicsTarget.CreatePen takes it.
        // tolerance: the tolerance, in the coordinates of the path.
        IReadOnlyList<GraphicsPathPart> GetStrokeShape(IReadOnlyList<GraphicsPathPart> path, float width, LineCapMode caps, LineJoinMode join,
                                                       float miterLimit, float tolerance);

        // The union of filled paths: the points that any of the paths encloses, as a path whose contours do not cross or
        // overlap, and in which a hole winds against the contour that holds it, so that each fill rule fills the same
        // points. Its edges are pieces of the lines and the curves of the paths, divided where they cut each other. A
        // library whose operations cannot unite a kind of curve right makes the curves of that kind curves of another
        // kind within the tolerance first. It is null when the library cannot make the union.
        // paths: the filled paths.
        // tolerance: the largest distance by which a curve may move, in the coordinates of the paths.
        IReadOnlyList<GraphicsPathPart> Unite(IReadOnlyList<FilledPath> paths, float tolerance);

        // The difference of two filled paths: the points that the first path encloses and the second does not, as a path
        // whose contours do not cross or overlap, and in which a hole winds against the contour that holds it, as Unite
        // gives a union. It is null when the library cannot make the difference.
        // minuend: the path from which the other is taken away.
        // subtrahend: the path that is taken away.
        // tolerance: the largest distance by which a curve may move, in the coordinates of the paths.
        IReadOnlyList<GraphicsPathPart> Subtract(FilledPath minuend, FilledPath subtrahend, float tolerance);

        // The outlines of the glyphs of a text, which IGraphicsTarget.DrawText draws in a font at a point, in coordinates
        // whose Y axis points down: a path that the nonzero rule fills.
        // text: the text.
        // fontFamily: the family of the font.
        // emHeight: the size of the font: the height of its em square.
        // effects: the effects of the font.
        // upperLeft: the top left corner of the text.
        IReadOnlyList<GraphicsPathPart> GetTextOutlines(string text, string fontFamily, float emHeight, TextEffects effects, PointF upperLeft);
    }
}
