using System;
using System.Collections.Generic;
using System.Drawing;

namespace PurplePen.MapModel
{
    using PurplePen.Graphics2D;

    // The paths of the shapes, of which the outlines of the clipping objects are made (ClippingObject.GetOutlines), each
    // in the coordinates of its shape: a path is its parts, an offset path is its offset curve, an ellipse and an arc are
    // conics, which give them exactly, and a text run is the outlines of its glyphs.
    internal static class ShapeOutlines
    {
        // The weight of the conic of a quarter of an ellipse: the cosine of half of its angle.
        private static readonly float QuarterWeight = (float)(Math.Sqrt(2) / 2);

        // The parts of the path of a shape.
        // shape: the shape.
        // pathGeometry: the geometric conversions that make the outlines of the glyphs of a text run.
        internal static IReadOnlyList<GraphicsPathPart> GetParts(Shape shape, IPathGeometry pathGeometry)
        {
            PathShape path = shape as PathShape;
            if (path != null)
                return path.Parts;

            OffsetPathShape offsetPath = shape as OffsetPathShape;
            if (offsetPath != null)
                return offsetPath.OffsetCurve.Parts;

            EllipseShape ellipse = shape as EllipseShape;
            if (ellipse != null)
                return GetEllipseParts(ellipse.Center, Math.Abs(ellipse.RadiusX), Math.Abs(ellipse.RadiusY));

            ArcShape arc = shape as ArcShape;
            if (arc != null)
                return GetArcParts(arc);

            TextShape text = shape as TextShape;
            if (text != null)
                return GetTextParts(text, pathGeometry);

            throw new ArgumentException("A shape is a path, an offset path, an ellipse, an arc or a text run.", nameof(shape));
        }

        // The closed path of an ellipse whose axes are the axes of its coordinates: four conics of a quarter of it each,
        // from the end of its axis on the right, through the corners of the rectangle that bounds it.
        // center: the center.
        // radiusX, radiusY: the radii along the axes.
        internal static IReadOnlyList<GraphicsPathPart> GetEllipseParts(PointF center, float radiusX, float radiusY)
        {
            float left = center.X - radiusX, right = center.X + radiusX, top = center.Y - radiusY, bottom = center.Y + radiusY;
            PointF[] points = {
                new PointF(right, bottom), new PointF(center.X, bottom),
                new PointF(left, bottom), new PointF(left, center.Y),
                new PointF(left, top), new PointF(center.X, top),
                new PointF(right, top), new PointF(right, center.Y) };
            return new GraphicsPathPart[] {
                new GraphicsPathPart(GraphicsPathPartKind.Start, new PointF[] { new PointF(right, center.Y) }),
                new GraphicsPathPart(GraphicsPathPartKind.Conics, points, new float[] { QuarterWeight, QuarterWeight, QuarterWeight, QuarterWeight }),
                new GraphicsPathPart(GraphicsPathPartKind.Close, null) };
        }

        // The open path of an arc of a circle, as IGraphicsTarget.DrawArc draws it: from its start angle by its sweep angle,
        // in conics of at most a quarter of a turn each. A conic of the angle θ has its control point where the tangents
        // at its ends meet, at the distance r / cos(θ/2) from the center, and the weight cos(θ/2). An arc of a full turn
        // is the whole circle.
        // arc: the arc.
        internal static IReadOnlyList<GraphicsPathPart> GetArcParts(ArcShape arc)
        {
            PointF center = arc.Center;
            float radius = Math.Abs(arc.Radius);
            if (Math.Abs(arc.SweepAngle) >= 360)
                return GetEllipseParts(center, radius, radius);

            int count = Math.Max(1, (int)Math.Ceiling(Math.Abs(arc.SweepAngle) / 90 - 1E-6));
            double step = arc.SweepAngle / count * Math.PI / 180;
            double start = arc.StartAngle * Math.PI / 180;
            double toControl = radius / Math.Cos(step / 2);
            PointF[] points = new PointF[2 * count];
            float[] weights = new float[count];
            for (int index = 0; index < count; ++index) {
                double from = start + index * step, to = from + step, middle = from + step / 2;
                points[2 * index] = new PointF((float)(center.X + toControl * Math.Cos(middle)), (float)(center.Y + toControl * Math.Sin(middle)));
                points[2 * index + 1] = new PointF((float)(center.X + radius * Math.Cos(to)), (float)(center.Y + radius * Math.Sin(to)));
                weights[index] = (float)Math.Cos(step / 2);
            }

            PointF startPoint = new PointF((float)(center.X + radius * Math.Cos(start)), (float)(center.Y + radius * Math.Sin(start)));
            return new GraphicsPathPart[] {
                new GraphicsPathPart(GraphicsPathPartKind.Start, new PointF[] { startPoint }),
                new GraphicsPathPart(GraphicsPathPartKind.Conics, points, weights) };
        }

        // The outlines of the glyphs of a text run, in the coordinates of the run, whose Y axis points up. The geometric
        // conversions lay out the text with its Y axis down, at the top left corner with the opposite y coordinate, as
        // the drawing draws it (IGraphicsTarget.DrawText), and the mirror of the Y axis takes the outlines to the
        // coordinates of the run.
        // text: the text run.
        // pathGeometry: the geometric conversions.
        internal static IReadOnlyList<GraphicsPathPart> GetTextParts(TextShape text, IPathGeometry pathGeometry)
        {
            IReadOnlyList<GraphicsPathPart> laidOut = pathGeometry.GetTextOutlines(text.Text, text.FontFamily, text.EmHeight, text.Effects,
                                                                                   new PointF(text.UpperLeft.X, -text.UpperLeft.Y));
            Matrix mirror = new Matrix();
            mirror.Scale(1, -1);
            return Transform(laidOut, mirror);
        }

        // The parts of a path in other coordinates. An affine transformation takes a Bezier curve and a conic to curves of
        // their kinds, whose control points are the transformed control points, and the weights of the conics stay.
        // parts: the parts.
        // matrix: the transformation.
        internal static IReadOnlyList<GraphicsPathPart> Transform(IReadOnlyList<GraphicsPathPart> parts, Matrix matrix)
        {
            List<GraphicsPathPart> transformed = new List<GraphicsPathPart>(parts.Count);
            foreach (GraphicsPathPart part in parts) {
                PointF[] points = null;
                if (part.Points != null) {
                    points = (PointF[])part.Points.Clone();
                    matrix.TransformPoints(points);
                }
                transformed.Add(new GraphicsPathPart(part.Kind, points, (part.Weights == null) ? null : (float[])part.Weights.Clone()));
            }
            return transformed.AsReadOnly();
        }

        // The largest scale of an affine transformation: the largest singular value of its linear part, the most by which
        // it lengthens a vector. A transformation that lengthens nothing gives 1.
        // matrix: the transformation.
        internal static float GetLargestScale(Matrix matrix)
        {
            float[] e = matrix.Elements;
            double sum = (double)e[0] * e[0] + (double)e[1] * e[1] + (double)e[2] * e[2] + (double)e[3] * e[3];
            double determinant = (double)e[0] * e[3] - (double)e[1] * e[2];
            double largest = Math.Sqrt((sum + Math.Sqrt(Math.Max(0, sum * sum - 4 * determinant * determinant))) / 2);
            return (largest > 0) ? (float)largest : 1;
        }
    }
}
