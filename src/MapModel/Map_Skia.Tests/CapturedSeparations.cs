using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using NUnit.Framework;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;

namespace Map_Skia.Tests
{
    // A copy of the colorant separations of the process colorants that the drawing of an area of a map gives to its receiver,
    // with the context layer.
    internal sealed class CapturedSeparations : IColorantSeparationReceiver
    {
        private readonly RectangleF area;
        private readonly float subsampleSize;

        private CapturedSeparations(RectangleF area, float subsampleSize)
        {
            this.area = area;
            this.subsampleSize = subsampleSize;
        }

        // The colorant separations, whose arrays are as long as the subsamples.
        public ColorantSeparations Separations { get; private set; }

        public int Width
        {
            get { return Separations.Width; }
        }

        public int Height
        {
            get { return Separations.Height; }
        }

        // Draw an area of a map as the four-color route draws it: in the rendering mode Colorants with laser printing and
        // without antialiasing, one pixel to a subsample.
        // map: the map.
        // area: the area.
        // subsampleSize: the size of a subsample, in map coordinates.
        // overprintMode: the overprint mode.
        public static CapturedSeparations Draw(Map map, RectangleF area, float subsampleSize, OverprintMode overprintMode)
        {
            CapturedSeparations capture = new CapturedSeparations(area, subsampleSize);
            RenderOptions options = new RenderOptions() {
                minResolution = subsampleSize,
                usePatternBitmaps = false,
                renderTemplates = RenderTemplateOption.MapOnly,
                overprintMode = overprintMode,
                renderingMode = RenderingMode.Colorants,
                coloringTechnique = ColoringTechnique.LaserPrinting,
                colorantSeparationReceiver = capture,
            };
            int width = (int)Math.Round(area.Width / subsampleSize), height = (int)Math.Round(area.Height / subsampleSize);
            using (Skia_BitmapGraphicsTarget target = new Skia_BitmapGraphicsTarget(width, height, false, CmykColor.FromCmyk(0, 0, 0, 0), area, true)) {
                target.PushAntiAliasing(false);
                using (map.Read())
                    map.Draw(target, area, options, null);
                target.PopAntiAliasing();
                target.FinishBitmap().Dispose();
            }
            Assert.IsNotNull(capture.Separations, "the drawing gives its colorant separations");
            Assert.AreEqual(width, capture.Width);
            Assert.AreEqual(height, capture.Height);
            return capture;
        }

        public void Receive(ColorantSeparations separations)
        {
            int size = separations.Width * separations.Height;
            Dictionary<Colorant, byte[]> planes = new Dictionary<Colorant, byte[]>();
            foreach (Colorant colorant in Colorant.ProcessColorants) {
                byte[] plane = separations.GetPlane(colorant);
                if (plane != null)
                    planes.Add(colorant, plane.AsSpan(0, size).ToArray());
            }
            Separations = new ColorantSeparations(separations.Width, separations.Height, planes, separations.Context.AsSpan(0, size).ToArray(), separations.Uses.ToList());
        }

        // A piece of the input of a depth reduction: the subsamples between two columns.
        // left, width: the first column and the number of columns.
        public DepthReductionInput Cut(int left, int width)
        {
            Dictionary<Colorant, byte[]> planes = Colorant.ProcessColorants.ToDictionary(colorant => colorant, colorant => CutPlane(Separations.GetPlane(colorant), left, width));
            return new DepthReductionInput(new Point(left, 0), new ColorantSeparations(width, Height, planes, CutPlane(Separations.Context, left, width), Separations.Uses));
        }

        private T[] CutPlane<T>(T[] plane, int left, int width)
        {
            return Enumerable.Range(0, Height).SelectMany(row => plane.Skip(row * Width + left).Take(width)).ToArray();
        }

        // The topmost palette color of a subsample and its use, or no palette color.
        // index: the index of the subsample in the planes.
        public PaletteColorUse GetTopmost(int index)
        {
            ushort number = Separations.Context[index];
            return (number == 0) ? default : Separations.Uses[number - 1];
        }

        // The topmost palette color of the subsample at a point of the map and its use, or no palette color.
        public PaletteColorUse TopmostAt(float x, float y)
        {
            return GetTopmost(IndexAt(x, y));
        }

        // The share of a colorant in the subsample at a point of the map.
        public int ShareAt(Colorant colorant, float x, float y)
        {
            return Separations.GetPlane(colorant)[IndexAt(x, y)];
        }

        private int IndexAt(float x, float y)
        {
            int column = (int)Math.Floor((x - area.Left) / subsampleSize);
            int row = (int)Math.Floor((area.Bottom - y) / subsampleSize);
            return row * Width + column;
        }

        // An image of the subsamples.
        // getColor: gives the color of a subsample, by its index in the planes.
        public SKBitmap ToImage(Func<int, SKColor> getColor)
        {
            SKBitmap image = new SKBitmap(new SKImageInfo(Width, Height, SKColorType.Rgba8888, SKAlphaType.Opaque));
            image.Pixels = Enumerable.Range(0, Width * Height).Select(getColor).ToArray();
            return image;
        }
    }
}
