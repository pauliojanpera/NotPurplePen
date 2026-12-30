// CertaintyMark.cs
//
// The mark that shows how well a part of the proof is known.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using PurplePen;
using System;

namespace AvPurplePen.Controls
{
    /// <summary>
    /// A circle that is the fuller, the better a part of the simulation of a print is known. The circle of a guess is empty and has a dashed line.
    /// </summary>
    public class CertaintyMark : Control
    {
        private const double LineWidth = 1.5;

        /// <summary>Avalonia property backing <see cref="Certainty"/>.</summary>
        public static readonly StyledProperty<Certainty> CertaintyProperty = AvaloniaProperty.Register<CertaintyMark, Certainty>(nameof(Certainty));

        /// <summary>Avalonia property backing <see cref="Foreground"/>.</summary>
        public static readonly StyledProperty<IBrush?> ForegroundProperty = TextElement.ForegroundProperty.AddOwner<CertaintyMark>();

        static CertaintyMark()
        {
            AffectsRender<CertaintyMark>(CertaintyProperty, ForegroundProperty);
        }

        /// <summary>How well the part is known.</summary>
        public Certainty Certainty
        {
            get => GetValue(CertaintyProperty);
            set => SetValue(CertaintyProperty, value);
        }

        /// <summary>The color of the mark, which is that of the text around it unless it has its own.</summary>
        public IBrush? Foreground
        {
            get => GetValue(ForegroundProperty);
            set => SetValue(ForegroundProperty, value);
        }

        /// <inheritdoc/>
        public override void Render(DrawingContext context)
        {
            double radius = (Math.Min(Bounds.Width, Bounds.Height) - LineWidth) / 2;
            Point center = new Rect(Bounds.Size).Center;
            double filledPart = 1 - (double)Certainty / (double)Certainty.Guessed;

            context.DrawEllipse((filledPart == 1) ? Foreground : null, new Pen(Foreground, LineWidth, (filledPart == 0) ? new DashStyle(new[] { 1.5, 1.2 }, 0) : null), center, radius, radius);
            if (filledPart > 0 && filledPart < 1)
                context.DrawGeometry(Foreground, null, CreateSector(center, radius, 2 * Math.PI * filledPart));
        }

        // Create the sector of a circle that begins at the top and goes clockwise.
        // angle: the angle of the sector, in radians.
        private static StreamGeometry CreateSector(Point center, double radius, double angle)
        {
            StreamGeometry sector = new StreamGeometry();
            using (StreamGeometryContext context = sector.Open()) {
                context.BeginFigure(center, isFilled: true);
                context.LineTo(center + new Point(0, -radius));
                context.ArcTo(center + new Point(radius * Math.Sin(angle), -radius * Math.Cos(angle)), new Size(radius, radius), 0, isLargeArc: angle > Math.PI, SweepDirection.Clockwise);
                context.EndFigure(isClosed: true);
            }
            return sector;
        }
    }
}
