using System;
using System.Collections.Generic;
using System.Drawing;

namespace PurplePen.Graphics2D
{
    // A line or a curve of a path, from its start: a line (2 points), a quadratic Bezier curve or a conic (3 points), or a
    // cubic Bezier curve (4 points), and the weight of a conic. A conic of the weight 1 is a quadratic Bezier curve.
    public readonly struct GraphicsPathSegment
    {
        public readonly PointF[] Points;
        public readonly float Weight;

        // Make a line or a curve.
        // points: its start and the points after it.
        // weight: the weight of a conic, and 1 for the other kinds.
        public GraphicsPathSegment(PointF[] points, float weight)
        {
            Points = points;
            Weight = weight;
        }

        // The start of the line or the curve.
        public PointF Start
        {
            get { return Points[0]; }
        }

        // The end of the line or the curve.
        public PointF End
        {
            get { return Points[Points.Length - 1]; }
        }

        // Whether it is a line.
        public bool IsLine
        {
            get { return Points.Length == 2; }
        }
    }

    // The geometry of the lines and the curves of paths, which the outline index (OutlineIndex) and the union of a
    // palette cutter use: the figures of a path, the halves and the pieces of curves, distances, the winding of a path at
    // a point, and the crossings of a curve with a line. The curves are the curves of GraphicsPathPart: quadratic and
    // cubic Bezier curves, and conics, whose halves are curves of their kinds (de Casteljau).
    public static class PathCurves
    {
        // The figures of a path: the lines and the curves of each figure in their order. Each figure is closed: where its
        // last point is not its first, a line from its last point to its first closes it, as a fill closes it. A line of
        // length 0 is left out.
        // parts: the parts of the path.
        public static List<List<GraphicsPathSegment>> GetFigures(IReadOnlyList<GraphicsPathPart> parts)
        {
            List<List<GraphicsPathSegment>> figures = new List<List<GraphicsPathSegment>>();
            List<GraphicsPathSegment> figure = null;
            PointF start = PointF.Empty, current = PointF.Empty;

            // Close the figure under way with a line to its start, and keep it if it has a line or a curve.
            void EndFigure()
            {
                if (figure == null)
                    return;
                if (current != start)
                    figure.Add(new GraphicsPathSegment(new PointF[] { current, start }, 1));
                if (figure.Count > 0)
                    figures.Add(figure);
                figure = null;
                current = start;
            }

            foreach (GraphicsPathPart part in parts) {
                switch (part.Kind) {
                    case GraphicsPathPartKind.Start:
                        EndFigure();
                        figure = new List<GraphicsPathSegment>();
                        start = current = part.Points[0];
                        break;
                    case GraphicsPathPartKind.Lines:
                        if (figure == null)
                            figure = new List<GraphicsPathSegment>();
                        foreach (PointF point in part.Points) {
                            if (point != current)
                                figure.Add(new GraphicsPathSegment(new PointF[] { current, point }, 1));
                            current = point;
                        }
                        break;
                    case GraphicsPathPartKind.Beziers:
                    case GraphicsPathPartKind.Quadratics:
                    case GraphicsPathPartKind.Conics:
                        if (figure == null)
                            figure = new List<GraphicsPathSegment>();
                        int step = (part.Kind == GraphicsPathPartKind.Beziers) ? 3 : 2;
                        for (int index = 0; index + step - 1 < part.Points.Length; index += step) {
                            PointF[] points = new PointF[step + 1];
                            points[0] = current;
                            Array.Copy(part.Points, index, points, 1, step);
                            float weight = (part.Kind == GraphicsPathPartKind.Conics) ? part.Weights[index / 2] : 1;
                            figure.Add(new GraphicsPathSegment(points, weight));
                            current = points[step];
                        }
                        break;
                    case GraphicsPathPartKind.Close:
                        EndFigure();
                        break;
                }
            }
            EndFigure();
            return figures;
        }

        // The parts of a path whose figures are closed lines and curves: a start, a part for each run of lines or curves of
        // one kind, and a close for each figure. A curve whose weight is 1 is a quadratic Bezier curve.
        // figures: the figures, each closed, from the start of its first line or curve.
        public static List<GraphicsPathPart> GetParts(IEnumerable<IReadOnlyList<GraphicsPathSegment>> figures)
        {
            List<GraphicsPathPart> parts = new List<GraphicsPathPart>();
            List<PointF> points = new List<PointF>();
            List<float> weights = new List<float>();
            GraphicsPathPartKind kind = GraphicsPathPartKind.Start;

            // End the run of lines or curves under way.
            void EndRun()
            {
                if (points.Count > 0)
                    parts.Add(new GraphicsPathPart(kind, points.ToArray(), (kind == GraphicsPathPartKind.Conics) ? weights.ToArray() : null));
                points.Clear();
                weights.Clear();
            }

            foreach (IReadOnlyList<GraphicsPathSegment> figure in figures) {
                if (figure.Count == 0)
                    continue;
                parts.Add(new GraphicsPathPart(GraphicsPathPartKind.Start, new PointF[] { figure[0].Start }));
                kind = GraphicsPathPartKind.Start;
                foreach (GraphicsPathSegment segment in figure) {
                    GraphicsPathPartKind segmentKind = KindOf(segment);
                    if (segmentKind != kind) {
                        EndRun();
                        kind = segmentKind;
                    }
                    for (int index = 1; index < segment.Points.Length; ++index)
                        points.Add(segment.Points[index]);
                    if (segmentKind == GraphicsPathPartKind.Conics)
                        weights.Add(segment.Weight);
                }
                EndRun();
                parts.Add(new GraphicsPathPart(GraphicsPathPartKind.Close, null));
            }
            return parts;
        }

        // The kind of the part that holds a line or a curve.
        // segment: the line or the curve.
        private static GraphicsPathPartKind KindOf(GraphicsPathSegment segment)
        {
            switch (segment.Points.Length) {
                case 2:
                    return GraphicsPathPartKind.Lines;
                case 4:
                    return GraphicsPathPartKind.Beziers;
                default:
                    return (segment.Weight == 1) ? GraphicsPathPartKind.Quadratics : GraphicsPathPartKind.Conics;
            }
        }

        // The bounds of points.
        // points: the points, at least one.
        public static RectangleF BoundsOf(PointF[] points)
        {
            float left = points[0].X, top = points[0].Y, right = left, bottom = top;
            for (int index = 1; index < points.Length; ++index) {
                left = Math.Min(left, points[index].X);
                right = Math.Max(right, points[index].X);
                top = Math.Min(top, points[index].Y);
                bottom = Math.Max(bottom, points[index].Y);
            }
            return RectangleF.FromLTRB(left, top, right, bottom);
        }

        // A bound of the distance of a curve from its chord: a quarter of the length of the second difference of its
        // control points, three times as much for a cubic curve, and the weight of a conic times as much when it is more
        // than 1. A line lies on its chord.
        // points: the points of the curve.
        // weight: the weight of a conic, and 1 for the other kinds.
        public static double Flatness(PointF[] points, float weight)
        {
            if (points.Length == 2)
                return 0;
            double second = SecondDifference(points[0], points[1], points[2]);
            if (points.Length == 4)
                second = 3 * Math.Max(second, SecondDifference(points[1], points[2], points[3]));
            return second * Math.Max(1, weight) / 4;
        }

        // The length of the second difference of three points: P0 - 2·P1 + P2.
        private static double SecondDifference(PointF p0, PointF p1, PointF p2)
        {
            double x = (double)p0.X - 2.0 * p1.X + p2.X, y = (double)p0.Y - 2.0 * p1.Y + p2.Y;
            return Math.Sqrt(x * x + y * y);
        }

        // The halves of a curve at the parameter 1/2 (de Casteljau), and the weight of the halves of a conic, which is 1 for
        // a quadratic curve. A line is halved at its middle.
        // points: the points of the curve.
        // weight: the weight of a conic, and 1 for the other kinds.
        // first, second: receive the points of the halves.
        // halfWeight: receives the weight of each half.
        public static void Halve(PointF[] points, float weight, out PointF[] first, out PointF[] second, out float halfWeight)
        {
            if (points.Length == 2) {
                PointF middle = Middle(points[0], points[1]);
                first = new PointF[] { points[0], middle };
                second = new PointF[] { middle, points[1] };
                halfWeight = 1;
                return;
            }
            if (points.Length == 4) {
                PointF ab = Middle(points[0], points[1]), bc = Middle(points[1], points[2]), cd = Middle(points[2], points[3]);
                PointF abc = Middle(ab, bc), bcd = Middle(bc, cd), middle = Middle(abc, bcd);
                first = new PointF[] { points[0], ab, abc, middle };
                second = new PointF[] { middle, bcd, cd, points[3] };
                halfWeight = 1;
                return;
            }
            PointF firstControl, middlePoint, secondControl;
            DivideConic(points[0], points[1], points[2], weight, out firstControl, out middlePoint, out secondControl, out halfWeight);
            first = new PointF[] { points[0], firstControl, middlePoint };
            second = new PointF[] { middlePoint, secondControl, points[2] };
        }

        // Divide a conic in halves, at its parameter 1/2, by the algorithm of de Casteljau in homogeneous coordinates: the
        // middle is (P0 + 2w·P1 + P2) / (2 + 2w), the control points of the halves are (P0 + w·P1) / (1 + w) and
        // (w·P1 + P2) / (1 + w), and the weight of each half is sqrt((1 + w) / 2). A quadratic curve is a conic of the
        // weight 1.
        // start, control, end: the points of the conic.
        // weight: its weight.
        // firstControl, middle, secondControl: receive the control point of the first half, the point between the halves
        //   and the control point of the second half.
        // halfWeight: receives the weight of each half.
        public static void DivideConic(PointF start, PointF control, PointF end, float weight, out PointF firstControl, out PointF middle,
                                       out PointF secondControl, out float halfWeight)
        {
            double w = weight;
            middle = new PointF((float)((start.X + 2 * w * control.X + end.X) / (2 + 2 * w)), (float)((start.Y + 2 * w * control.Y + end.Y) / (2 + 2 * w)));
            firstControl = new PointF((float)((start.X + w * control.X) / (1 + w)), (float)((start.Y + w * control.Y) / (1 + w)));
            secondControl = new PointF((float)((w * control.X + end.X) / (1 + w)), (float)((w * control.Y + end.Y) / (1 + w)));
            halfWeight = (float)Math.Sqrt((1 + w) / 2);
        }

        // The pieces of a line or a curve before and after a parameter: a line at a point between its ends, and a curve by
        // the algorithm of de Casteljau, a conic in homogeneous coordinates, so each piece is a curve of its kind. The two
        // pieces share the point at the parameter.
        // segment: the line or the curve.
        // t: the parameter, between 0 and 1.
        // first, second: receive the pieces.
        public static void Split(GraphicsPathSegment segment, double t, out GraphicsPathSegment first, out GraphicsPathSegment second)
        {
            PointF[] p = segment.Points;
            double u = 1 - t;
            if (p.Length == 2) {
                PointF at = new PointF((float)(u * p[0].X + t * p[1].X), (float)(u * p[0].Y + t * p[1].Y));
                first = new GraphicsPathSegment(new PointF[] { p[0], at }, 1);
                second = new GraphicsPathSegment(new PointF[] { at, p[1] }, 1);
                return;
            }
            if (p.Length == 4) {
                double abX = u * p[0].X + t * p[1].X, abY = u * p[0].Y + t * p[1].Y;
                double bcX = u * p[1].X + t * p[2].X, bcY = u * p[1].Y + t * p[2].Y;
                double cdX = u * p[2].X + t * p[3].X, cdY = u * p[2].Y + t * p[3].Y;
                double abcX = u * abX + t * bcX, abcY = u * abY + t * bcY;
                double bcdX = u * bcX + t * cdX, bcdY = u * bcY + t * cdY;
                PointF at = new PointF((float)(u * abcX + t * bcdX), (float)(u * abcY + t * bcdY));
                first = new GraphicsPathSegment(new PointF[] { p[0], new PointF((float)abX, (float)abY), new PointF((float)abcX, (float)abcY), at }, 1);
                second = new GraphicsPathSegment(new PointF[] { at, new PointF((float)bcdX, (float)bcdY), new PointF((float)cdX, (float)cdY), p[3] }, 1);
                return;
            }

            // A conic in homogeneous coordinates: (P0, 1), (w·P1, w) and (P2, 1). The halves have the weight 1 at their ends
            // when the weight of their control points is divided by the square root of the weight of the point between them.
            double w = segment.Weight;
            double q0X = u * p[0].X + t * w * p[1].X, q0Y = u * p[0].Y + t * w * p[1].Y, q0W = u + t * w;
            double q1X = u * w * p[1].X + t * p[2].X, q1Y = u * w * p[1].Y + t * p[2].Y, q1W = u * w + t;
            double rX = u * q0X + t * q1X, rY = u * q0Y + t * q1Y, rW = u * q0W + t * q1W;
            PointF point = new PointF((float)(rX / rW), (float)(rY / rW));
            double root = Math.Sqrt(rW);
            first = new GraphicsPathSegment(new PointF[] { p[0], new PointF((float)(q0X / q0W), (float)(q0Y / q0W)), point }, (float)(q0W / root));
            second = new GraphicsPathSegment(new PointF[] { point, new PointF((float)(q1X / q1W), (float)(q1Y / q1W)), p[2] }, (float)(q1W / root));
        }

        // The point of a line or a curve at a parameter.
        // segment: the line or the curve.
        // t: the parameter, between 0 and 1.
        public static PointF PointAt(GraphicsPathSegment segment, double t)
        {
            GraphicsPathSegment first, second;
            Split(segment, t, out first, out second);
            return second.Start;
        }

        // The middle of two points.
        public static PointF Middle(PointF a, PointF b)
        {
            return new PointF((a.X + b.X) / 2, (a.Y + b.Y) / 2);
        }

        // The distance of a point from a segment.
        // point: the point.
        // from, to: the ends of the segment.
        public static double DistanceToSegment(PointF point, PointF from, PointF to)
        {
            double dx = (double)to.X - from.X, dy = (double)to.Y - from.Y;
            double lengthSquared = dx * dx + dy * dy;
            double t = (lengthSquared == 0) ? 0 : Math.Max(0, Math.Min(1, (((double)point.X - from.X) * dx + ((double)point.Y - from.Y) * dy) / lengthSquared));
            double x = from.X + t * dx - point.X, y = from.Y + t * dy - point.Y;
            return Math.Sqrt(x * x + y * y);
        }

        // The distance between two segments: 0 where they cross, and otherwise the least distance of an end of one from
        // the other.
        // a0, a1: the ends of the first segment.
        // b0, b1: the ends of the second segment.
        public static double DistanceBetweenSegments(PointF a0, PointF a1, PointF b0, PointF b1)
        {
            if (SegmentsCross(a0, a1, b0, b1))
                return 0;
            return Math.Min(Math.Min(DistanceToSegment(a0, b0, b1), DistanceToSegment(a1, b0, b1)),
                            Math.Min(DistanceToSegment(b0, a0, a1), DistanceToSegment(b1, a0, a1)));
        }

        // Whether two segments cross or touch: the ends of each lie on different sides of the other, or on it.
        private static bool SegmentsCross(PointF a0, PointF a1, PointF b0, PointF b1)
        {
            double d1 = Cross(b0, b1, a0), d2 = Cross(b0, b1, a1), d3 = Cross(a0, a1, b0), d4 = Cross(a0, a1, b1);
            return ((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0));
        }

        // The cross product of (b - a) and (c - a): positive when c lies to the left of the line from a to b.
        private static double Cross(PointF a, PointF b, PointF c)
        {
            return ((double)b.X - a.X) * ((double)c.Y - a.Y) - ((double)b.Y - a.Y) * ((double)c.X - a.X);
        }

        // The distance of a point from a rectangle: 0 inside it.
        // rectangle: the rectangle.
        // point: the point.
        public static double DistanceToRectangle(RectangleF rectangle, PointF point)
        {
            double x = Math.Max(0, Math.Max((double)rectangle.Left - point.X, (double)point.X - rectangle.Right));
            double y = Math.Max(0, Math.Max((double)rectangle.Top - point.Y, (double)point.Y - rectangle.Bottom));
            return Math.Sqrt(x * x + y * y);
        }

        // The distance between two rectangles: 0 where they overlap or touch.
        // a, b: the rectangles.
        public static double DistanceBetweenRectangles(RectangleF a, RectangleF b)
        {
            double x = Math.Max(0, Math.Max((double)a.Left - b.Right, (double)b.Left - a.Right));
            double y = Math.Max(0, Math.Max((double)a.Top - b.Bottom, (double)b.Top - a.Bottom));
            return Math.Sqrt(x * x + y * y);
        }

        // The winding number of a path at a point, as the nonzero rule counts it: the signed number of the crossings of the
        // figures of the path with a ray from the point to the right, each figure closed. A curve that lies wholly to the
        // right of the point crosses the ray as its chord does, as the curve and the chord bound a figure that does not hold
        // the point. A curve is otherwise halved until it lies within the flatness of its chord, which must be less than the
        // distance of the point from the path.
        // parts: the parts of the path.
        // point: the point.
        // flatness: the largest distance of a curve from its chord at which the chord stands for it.
        public static int GetWinding(IReadOnlyList<GraphicsPathPart> parts, PointF point, double flatness)
        {
            return GetWinding(GetFigures(parts), point, flatness);
        }

        // The winding number at a point of the lines and the curves of closed figures, as GetWinding of the parts of a path
        // counts it. The lines and the curves may be any of those of the figures that cross the ray from the point to the
        // right, for example those whose bounds reach the height of the point.
        // figures: the lines and the curves of the figures.
        // point: the point.
        // flatness: the largest distance of a curve from its chord at which the chord stands for it.
        public static int GetWinding(IEnumerable<IReadOnlyList<GraphicsPathSegment>> figures, PointF point, double flatness)
        {
            int winding = 0;
            foreach (IReadOnlyList<GraphicsPathSegment> figure in figures) {
                foreach (GraphicsPathSegment segment in figure)
                    winding += CrossingsOf(segment.Points, segment.Weight, point, flatness, 0);
            }
            return winding;
        }

        // The signed crossings of a line or a curve with the ray from a point to the right: +1 for each crossing upwards in
        // y and -1 downwards, with the lower end of a line counted and the upper end not, so that two lines that meet on
        // the ray count once.
        private static int CrossingsOf(PointF[] points, float weight, PointF point, double flatness, int depth)
        {
            RectangleF bounds = BoundsOf(points);
            if (point.Y < bounds.Top || point.Y > bounds.Bottom || point.X > bounds.Right)
                return 0;
            if (points.Length == 2 || point.X < bounds.Left || Flatness(points, weight) <= flatness || depth >= 32)
                return CrossingsOfLine(points[0], points[points.Length - 1], point);
            PointF[] first, second;
            float halfWeight;
            Halve(points, weight, out first, out second, out halfWeight);
            return CrossingsOf(first, halfWeight, point, flatness, depth + 1) + CrossingsOf(second, halfWeight, point, flatness, depth + 1);
        }

        // The signed crossing of a line with the ray from a point to the right.
        private static int CrossingsOfLine(PointF from, PointF to, PointF point)
        {
            if (from.Y <= point.Y) {
                if (to.Y > point.Y && Cross(from, to, point) > 0)
                    return 1;
            }
            else if (to.Y <= point.Y && Cross(from, to, point) < 0) {
                return -1;
            }
            return 0;
        }

        // The parameters at which a line or a curve crosses a line through a point, in a direction: the curve is halved
        // until each piece lies within the flatness of its chord, and the parameter where the chord crosses the line is
        // taken, the start of each piece included and its end not, so that a crossing at a point between two pieces counts
        // once.
        // segment: the line or the curve.
        // through: a point of the line.
        // direction: the direction of the line.
        // flatness: the largest distance of a piece from its chord.
        public static List<double> CrossingsWithLine(GraphicsPathSegment segment, PointF through, PointF direction, double flatness)
        {
            List<double> crossings = new List<double>();
            AddCrossings(segment.Points, segment.Weight, 0, 1, through, direction, flatness, 0, crossings);
            return crossings;
        }

        // Add the parameters at which a piece of a curve, between two parameters of the curve, crosses a line.
        private static void AddCrossings(PointF[] points, float weight, double from, double to, PointF through, PointF direction, double flatness,
                                         int depth, List<double> crossings)
        {
            // The signed distances of the control points from the line, which bound the distances of the piece.
            double nx = -direction.Y, ny = direction.X;
            double least = double.MaxValue, most = double.MinValue;
            foreach (PointF point in points) {
                double side = ((double)point.X - through.X) * nx + ((double)point.Y - through.Y) * ny;
                least = Math.Min(least, side);
                most = Math.Max(most, side);
            }
            if (least > 0 || most < 0)
                return;

            if (points.Length == 2 || Flatness(points, weight) <= flatness || depth >= 40) {
                PointF start = points[0], end = points[points.Length - 1];
                double sideStart = ((double)start.X - through.X) * nx + ((double)start.Y - through.Y) * ny;
                double sideEnd = ((double)end.X - through.X) * nx + ((double)end.Y - through.Y) * ny;
                if (sideStart == 0) {
                    crossings.Add(from);
                }
                else if ((sideStart < 0) != (sideEnd < 0) && sideEnd != 0) {
                    double fraction = sideStart / (sideStart - sideEnd);
                    crossings.Add(from + (to - from) * fraction);
                }
                return;
            }
            PointF[] first, second;
            float halfWeight;
            Halve(points, weight, out first, out second, out halfWeight);
            double middle = (from + to) / 2;
            AddCrossings(first, halfWeight, from, middle, through, direction, flatness, depth + 1, crossings);
            AddCrossings(second, halfWeight, middle, to, through, direction, flatness, depth + 1, crossings);
        }
    }
}
