using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using RenderingTestCases;
using SkiaSharp;
using TestingUtils;

namespace Map_Svg.Tests
{
    // A case of the rendering comparison: a drawing case, a map area of the map rendering tests, or a map area that
    // checks where pattern fills put an area's pattern, drawn as its reference image is recorded. A map area is drawn
    // anti-aliased, with the blending, layers and intensity that the map rendering tests check it with, and with its
    // regular area patterns and its hatchings drawn as the export draws them: with pattern brushes into a target whose
    // brushes are vectors, as are the SVG target's and those of the recorder that stands in for it. The palette colors of
    // the recording are a deferred drawing, which the encoding of each target that plays the recording back writes: the
    // SVG encoding, and the Skia encoding that draws the reference image (V-9). The comparison thus checks the SVG
    // against the drawing of pass 2 with the Skia encoding, and where the pattern fills put the patterns (S-13).
    public sealed class ComparisonCase
    {
        // The intensity at which the map rendering tests check lightened colors.
        private const float LightenedIntensity = 0.4F;

        // The name of the case, which names its test and its SVG document.
        public readonly string Name;

        // The name of the reference image that the case is compared with: the case's own name, or, for a case in the union
        // form, the name of the same area in the base form, as the Skia encoding draws the two alike.
        public readonly string ReferenceName;

        // Whether the case's document is written in the union form of the SVG export (RenderOptions.useUnionForm), which
        // writes each palette cutter as one fill under its union (ticket 032).
        public readonly bool UnionForm;

        // The area of drawing or map coordinates that the image shows.
        public readonly RectangleF Area;

        // The size of the image in pixels.
        public readonly Size PixelSize;

        // Whether the area is in map coordinates, whose y axis points up: the case draws a map.
        public readonly bool YAxisUp;

        // Draws the case into a graphics target, and returns what the drawing reads at a later playback, such as the map
        // whose palette colors a deferred drawing writes, which the caller disposes when the playback is done; or null.
        private readonly Func<IGraphicsTarget, IDisposable> draw;

        // Create a case.
        private ComparisonCase(string name, string referenceName, bool unionForm, RectangleF area, Size pixelSize, bool yAxisUp,
                               Func<IGraphicsTarget, IDisposable> draw)
        {
            Name = name;
            ReferenceName = referenceName;
            UnionForm = unionForm;
            Area = area;
            PixelSize = pixelSize;
            YAxisUp = yAxisUp;
            this.draw = draw;
        }

        // Make a case of each drawing case.
        public static IEnumerable<ComparisonCase> MakeDrawingCases()
        {
            return DrawingCases.All.Select(drawingCase => new ComparisonCase(
                drawingCase.Name, drawingCase.Name, false, drawingCase.Area, new Size(drawingCase.PixelWidth, drawingCase.PixelHeight), false, target => {
                    drawingCase.Draw(target);
                    return null;
                }));
        }

        // Make a case of each map area that the map rendering tests check with distinct blending or layers, and one
        // more at lightened intensity where a check tests lightened colors. A case is named after its descriptor,
        // with "_overprinted" when it blends colors that overprint and "_light" when it is lightened.
        public static IEnumerable<ComparisonCase> MakeMapAreaCases()
        {
            return MakeMapAreaCases(false);
        }

        // Make the cases of MakeMapAreaCases in the base form or in the union form of the SVG export. A case in the union
        // form is named after its case in the base form with "_union", and is compared with that case's reference image.
        // unionForm: whether the cases are in the union form.
        public static IEnumerable<ComparisonCase> MakeMapAreaCases(bool unionForm)
        {
            List<ComparisonCase> cases = new List<ComparisonCase>();
            Dictionary<string, string> settingsByName = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (MapRenderingCheck check in MapRenderingTestCases.All.SelectMany(test => test.Checks)) {
                // The SVG export draws the palette color order alone.
                if (check.RenderingMode == RenderingMode.Colorants)
                    continue;

                string name = Path.GetFileNameWithoutExtension(check.DescriptorFileName) + (check.BlendOverprintedColors ? "_overprinted" : "");
                string settings = check.DescriptorFileName + "|" + check.BlendOverprintedColors + "|" + check.ColorBeginDrawExclusive + "|" + check.ColorEndDrawInclusive;

                string settingsOfName;
                if (settingsByName.TryGetValue(name, out settingsOfName)) {
                    if (settingsOfName != settings)
                        throw new InvalidOperationException(string.Format("Two map areas of the rendering comparison would both be named {0}.", name));
                    continue;
                }
                settingsByName.Add(name, settings);

                cases.Add(MakeMapAreaCase(name, check, 1.0F, unionForm));
                if (check.TestLightenedColor)
                    cases.Add(MakeMapAreaCase(name + "_light", check, LightenedIntensity, unionForm));
            }

            return cases;
        }

        // Make the cases that check where pattern fills put an area's pattern and its hatchings (S-13): squares of a
        // regular pattern, and squares of two hatchings, turned or not, about the map's origin or about an origin of
        // their own, built for the purpose; and the turned areas of an OpenMapper map, patterned and hatched, each with
        // its own pattern origin, as its import tests draw them.
        public static IEnumerable<ComparisonCase> MakeAreaPatternCases()
        {
            return MakeAreaPatternCases(false);
        }

        // Make the cases of MakeAreaPatternCases in the base form or in the union form of the SVG export, named as
        // MakeMapAreaCases names them.
        // unionForm: whether the cases are in the union form.
        public static IEnumerable<ComparisonCase> MakeAreaPatternCases(bool unionForm)
        {
            return new ComparisonCase[] {
                MakeMapCase("patternorigins", unionForm, PatternedAreaMap.AreaOfEveryPlacement, new Size(800, 800),
                            pathGeometry => PatternedAreaMap.Create(pathGeometry, false, AreaSymDef.PatternFillMode.Clip, PatternedAreaMap.SquaresInEveryPlacement)),
                MakeMapCase("hatchingorigins", unionForm, PatternedAreaMap.AreaOfEveryPlacement, new Size(800, 800),
                            pathGeometry => PatternedAreaMap.CreateHatched(pathGeometry, PatternedAreaMap.SquaresInEveryPlacement)),
                MakeMapCase("rotarea_omap", unionForm, RectangleF.FromLTRB(-37, -13, -10, 2), new Size(1000, 556),
                            pathGeometry => LoadMap(TestUtil.GetTestFile(Path.Combine("openmapper", "rotarea.omap")), pathGeometry)),
            };
        }

        // Make the case of a map's area, drawn as a map area of the map rendering tests is drawn, without blending.
        // name: the name of the case in the base form.
        // unionForm: whether the case is in the union form.
        // area: the area of the map that the image shows.
        // pixelSize: the size of the image in pixels.
        // createMap: creates the map with the geometric conversions that it is given, or with none when it is given null.
        private static ComparisonCase MakeMapCase(string name, bool unionForm, RectangleF area, Size pixelSize, Func<IPathGeometry, Map> createMap)
        {
            return new ComparisonCase(NameInForm(name, unionForm), name, unionForm, area, pixelSize, true, target => {
                Skia_PathGeometry pathGeometry = unionForm ? new Skia_PathGeometry() : null;
                Map map = createMap(pathGeometry);
                RenderOptions renderOptions = new RenderOptions();
                renderOptions.useUnionForm = unionForm;
                MapDrawing.DrawMapArea(target, map, area, pixelSize, renderOptions, GraphicsUtil.PatternBrushesAreVectors(target), false, true);
                return Keep(map, pathGeometry);
            });
        }

        // Load a map file, measuring its text with Skia and finding its templates beside it.
        // path: the path of the map file.
        internal static Map LoadMap(string path)
        {
            return LoadMap(path, null);
        }

        // Load a map file as LoadMap does, with the geometric conversions that make its derived values.
        // path: the path of the map file.
        // pathGeometry: the geometric conversions, or null.
        internal static Map LoadMap(string path, IPathGeometry pathGeometry)
        {
            Map map = new Map(new Skia_TextMetrics(), new Skia_FileLoader(Path.GetDirectoryName(path)), pathGeometry);
            InputOutput.ReadFile(path, map);
            return map;
        }

        // The name of a case in a form: its name in the base form, with "_union" in the union form.
        // name: the name of the case in the base form.
        // unionForm: whether the case is in the union form.
        private static string NameInForm(string name, bool unionForm)
        {
            return unionForm ? name + "_union" : name;
        }

        // What the drawing of a map returns for a later playback to read: the map, with the geometric conversions that make
        // its derived values, disposed of after it, when it has them.
        // map: the map.
        // pathGeometry: its geometric conversions, or null.
        private static IDisposable Keep(Map map, Skia_PathGeometry pathGeometry)
        {
            if (pathGeometry == null)
                return map;
            return new MapWithPathGeometry(map, pathGeometry);
        }

        // A map and the geometric conversions that make its derived values, disposed of together, the map first.
        private sealed class MapWithPathGeometry : IDisposable
        {
            private readonly Map map;
            private readonly Skia_PathGeometry pathGeometry;

            // Keep a map and its geometric conversions.
            public MapWithPathGeometry(Map map, Skia_PathGeometry pathGeometry)
            {
                this.map = map;
                this.pathGeometry = pathGeometry;
            }

            // Dispose of the map, and then of its geometric conversions.
            public void Dispose()
            {
                map.Dispose();
                pathGeometry.Dispose();
            }
        }

        // Make the case of a check's map area at an intensity.
        // name: the name of the case in the base form.
        // check: the check whose descriptor, blending and layers the case takes.
        // intensity: the intensity to draw at, which the drawing sets when it is below 1.
        // unionForm: whether the case is in the union form.
        private static ComparisonCase MakeMapAreaCase(string name, MapRenderingCheck check, float intensity, bool unionForm)
        {
            RenderingDescriptor descriptor = RenderingDescriptor.Read(check.DescriptorPath);
            return new ComparisonCase(NameInForm(name, unionForm), name, unionForm, descriptor.MapArea, descriptor.PixelSize, true, target => {
                if (intensity != 1.0F)
                    target.Intensity = intensity;
                Skia_PathGeometry pathGeometry = unionForm ? new Skia_PathGeometry() : null;
                Map map = descriptor.LoadMap(pathGeometry);
                RenderOptions renderOptions = check.CreateRenderOptions();
                renderOptions.useUnionForm = unionForm;
                MapDrawing.DrawMapArea(target, map, descriptor.MapArea, descriptor.PixelSize, renderOptions,
                                       GraphicsUtil.PatternBrushesAreVectors(target), check.BlendOverprintedColors, true);
                return Keep(map, pathGeometry);
            });
        }

        // Record the case's drawing, with the structure calls that the map code makes to a target that keeps them. The
        // recording keeps what its deferred drawings read at the playback, such as the map, until it is disposed.
        public RecordingGraphicsTarget Record()
        {
            StructuredRecordingGraphicsTarget recording = new StructuredRecordingGraphicsTarget(new SkiaBitmapGraphicsLoader());
            try {
                IDisposable read = draw(recording);
                recording.EndRecording();
                if (read != null)
                    recording.KeepUntilDisposed(read);
                return recording;
            }
            catch {
                recording.Dispose();
                throw;
            }
        }

        // Render the case's reference image by playing its recording back on the Skia target, whose encoding writes the
        // palette colors: anti-aliased, the clips too, on white, with the case's area filling the image (V-9). The Skia
        // target clips with SkiaSharp's default, aliased, while Chromium anti-aliases every clip path whatever its
        // shape-rendering, so an aliased clip edge could not be matched. The reference of a map draws each element of its
        // area patterns and each line of its hatchings, as its target supports no pattern brush; a drawing case draws
        // with the pattern brushes it makes itself.
        // recording: the recording of the case's drawing (Record).
        public SKBitmap RenderReference(RecordingGraphicsTarget recording)
        {
            SKBitmap reference = new SKBitmap(PixelSize.Width, PixelSize.Height);
            using (SKCanvas canvas = new SKCanvas(reference)) {
                canvas.Clear(SKColors.White);
                using (Skia_GraphicsTarget skiaTarget = new Skia_GraphicsTarget(canvas, false))
                using (AntiAliasedClipsTarget target = new AntiAliasedClipsTarget(skiaTarget, !YAxisUp))
                using (Matrix areaToImage = CreateAreaToImageTransform()) {
                    target.PushTransform(areaToImage);
                    target.PushAntiAliasing(true);
                    recording.Playback(target);
                }
            }
            return reference;
        }

        // Create the transform from the case's area to the pixels of its image.
        public Matrix CreateAreaToImageTransform()
        {
            return AreaInImage.CreateTransform(Area, PixelSize, YAxisUp);
        }

        // Return the name of the case, which names its test.
        public override string ToString()
        {
            return Name;
        }
    }
}
