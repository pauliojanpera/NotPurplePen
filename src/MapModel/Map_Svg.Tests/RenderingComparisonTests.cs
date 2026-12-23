using System.Collections.Generic;
using System.Globalization;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;
using Map_SkiaStd;
using TestingUtils;

namespace Map_Svg.Tests
{
    // The rendering comparison: draws each case through the SVG target, renders the document in Chromium, and
    // compares the image with the case's reference image within the pixel tolerance; and reads the document back into
    // page coordinates and compares its geometry with the case's drawing calls, within what the rounding of its numbers
    // allows (V-10). A case that makes a call the target does not fully implement, or one it cannot honor, is pending, and
    // names the calls it still needs. A case whose image differs from its reference image by a known difference is set
    // apart, with why (KnownDifferences).
    //
    // It runs before the browser check, which takes its documents and Chromium's images of them rather than writing
    // and rendering them again.
    [TestFixture, Parallelizable(ParallelScope.Children), Order(1)]
    public class RenderingComparisonTests
    {
        // The metrics the Skia target lays text out with, which the SVG target lays it out with too (T-1).
        private static readonly ITextMetrics textMetrics = new Skia_TextMetrics();

        // The font data of the faces the Skia target draws text with, cut to the characters each document draws in
        // them, which the documents embed (T-6 to T-9).
        private static readonly IFontSubsetProvider fontSubsets = new SkiaFontSubsetProvider();

        // Why Chromium draws the thinnest lines of a case in the union form otherwise than its reference image: the union
        // of a palette cutter holds each line, as a sliver of its clip path.
        internal const string ThinLinesInTheClip =
            "F-1, ticket 034: in the union form, a line 0.01 to 0.03 mm wide on the map, a fifth of a pixel wide or less in the image, " +
            "is a sliver of the clip path of the union of its palette cutter, which Chromium covers more faintly than the reference " +
            "strokes the line, or not at all; a difference of lines this thin is insignificant on an orienteering map";

        // Why Chromium draws a photo that a template draws sheared otherwise than its reference image: it resamples the
        // photo otherwise.
        internal const string ShearedPhotoResampling =
            "F-1, ticket 040: Chromium resamples a photo that a template draws sheared and scaled unevenly otherwise than the " +
            "reference at a few pixels of its fine detail; a difference of a few pixels of a photo is insignificant";

        // Why Chromium draws a photo that a map draws scaled down otherwise than its reference image: it smooths the photo.
        internal const string ScaledDownPhotoSmoothing =
            "F-1, ticket 075: Chromium smooths a photo that a map draws scaled down, and the reference does not, so they differ at a few " +
            "pixels of its fine detail; a difference of a few pixels of a photo is insignificant";

        // The cases whose images differ from their reference images by a known difference, each with why Chromium draws
        // it otherwise, and how many pixels of its image lay outside the tolerance when it was set apart. As the
        // browser check holds its documents set apart, such a case is still rendered and compared: while its image
        // differs by no more pixels, and it passes the other checks, its test ends as ignored, with the reason, which
        // goes to the loop's results as known-differences/<name>.txt; once it matches, or differs by more, its test
        // fails, so that the table holds only what still differs.
        internal static readonly Dictionary<string, SetApartDocument> KnownDifferences = new Dictionary<string, SetApartDocument> {
            { "simpletext_union", new SetApartDocument(ThinLinesInTheClip, 196) },
            { "simpletext9_union", new SetApartDocument(ThinLinesInTheClip, 196) },
            { "simpletext_light_union", new SetApartDocument(ThinLinesInTheClip, 149) },
            { "simpletext9_light_union", new SetApartDocument(ThinLinesInTheClip, 149) },
            { "midaligntext10_union", new SetApartDocument(ThinLinesInTheClip, 16) },
            { "topaligntext10_union", new SetApartDocument(ThinLinesInTheClip, 122) },
            { "framing_ocad7_union", new SetApartDocument(ThinLinesInTheClip, 48) },
            { "frametext2_union", new SetApartDocument(ThinLinesInTheClip, 62) },
            { "decreasesymbols_union", new SetApartDocument(ThinLinesInTheClip, 1862) },
            { "decreasesymbols6_union", new SetApartDocument(ThinLinesInTheClip, 1862) },
            { "template2", new SetApartDocument(ShearedPhotoResampling, 6) },
            { "layoutbitmap_embed11", new SetApartDocument(ScaledDownPhotoSmoothing, 10) },
        };

        // Make the cases of the drawing cases.
        private static IEnumerable<ComparisonCase> DrawingCases()
        {
            return ComparisonCase.MakeDrawingCases();
        }

        // Make the cases of the map rendering tests' map areas.
        private static IEnumerable<ComparisonCase> MapAreaCases()
        {
            return ComparisonCase.MakeMapAreaCases();
        }

        // Make the cases that check where pattern fills put an area's pattern and its hatchings.
        private static IEnumerable<ComparisonCase> AreaPatternCases()
        {
            return ComparisonCase.MakeAreaPatternCases();
        }

        // Make the cases of the map areas and of the pattern fills in the union form of the SVG export, which writes each
        // palette cutter as one fill under its union (ticket 032). Each is compared with the reference image of its case
        // in the base form, as the Skia encoding draws the two alike.
        private static IEnumerable<ComparisonCase> UnionFormCases()
        {
            return ComparisonCase.MakeMapAreaCases(true).Concat(ComparisonCase.MakeAreaPatternCases(true));
        }

        [TestCaseSource(nameof(DrawingCases))]
        public async Task Drawing(ComparisonCase comparisonCase)
        {
            await CompareWithReferenceAsync(comparisonCase);
        }

        [TestCaseSource(nameof(MapAreaCases))]
        public async Task MapArea(ComparisonCase comparisonCase)
        {
            await CompareWithReferenceAsync(comparisonCase);
        }

        [TestCaseSource(nameof(AreaPatternCases))]
        public async Task AreaPattern(ComparisonCase comparisonCase)
        {
            await CompareWithReferenceAsync(comparisonCase);
        }

        [TestCaseSource(nameof(UnionFormCases))]
        public async Task UnionForm(ComparisonCase comparisonCase)
        {
            await CompareWithReferenceAsync(comparisonCase);
        }

        // Draw a case through the SVG target, render the document in Chromium and compare the image with the case's
        // reference image, and the document's geometry with the case's calls, or end the test as pending. A case with
        // no reference image recorded yet is compared with one rendered now, which goes to the loop's results for
        // recording, and fails. The geometry check reads the elements of the palette color coverages, which the union form
        // keeps only in its hidden hit layer, under the fills of the unions, and the browser check compares the browsers'
        // renderings of the base form, so a case in the union form is compared by its image in Chromium alone. A case of
        // the known differences ends as ignored while its image differs as when it was set apart.
        private static async Task CompareWithReferenceAsync(ComparisonCase comparisonCase)
        {
            string document;
            bool drawsText;
            string geometryDifference;
            string referencePath = TestUtil.GetTestFile(Path.Combine("svg_reference", comparisonCase.ReferenceName + ".png"));
            bool referenceRecorded = File.Exists(referencePath);
            SKBitmap reference;
            using (RecordingGraphicsTarget recording = comparisonCase.Record()) {
                List<string> missingCalls = recording.RecordedCallNames.Where(callName => !Svg_GraphicsTarget.FullyImplements(callName)).ToList();
                if (missingCalls.Count > 0)
                    throw Pending(comparisonCase, missingCalls, null);

                document = WriteDocument(comparisonCase, recording);
                drawsText = DrawsText(recording.RecordedCallNames, document);
                geometryDifference = comparisonCase.UnionForm ? null : SvgGeometryCheck.Describe(comparisonCase, recording, document, textMetrics);
                reference = referenceRecorded ? SKBitmap.Decode(referencePath) : RenderReferenceForRecording(comparisonCase, recording);
            }

            string svgPath = LoopResults.SaveSvg(comparisonCase.Name, document);
            byte[] chromium = await BrowserRenderer.RenderPngAsync(Browser.Chromium, svgPath, comparisonCase.PixelSize);
            if (!comparisonCase.UnionForm)
                BrowserComparisonTests.Offer(comparisonCase.Name, svgPath, comparisonCase.PixelSize, drawsText, chromium);
            using (reference)
            using (SKBitmap rendering = SKBitmap.Decode(chromium)) {
                PixelTolerance tolerance = comparisonCase.UnionForm ? PixelTolerance.UnionForm : drawsText ? PixelTolerance.Text : PixelTolerance.Default;
                string difference = ImageComparison.DescribeDifference(comparisonCase.Name, reference, rendering, tolerance, out int pixelsOutside);
                string knownDifference = null;
                if (KnownDifferences.TryGetValue(comparisonCase.Name, out SetApartDocument setApart)) {
                    if (difference == null) {
                        Assert.Fail(string.Format("Chromium draws {0} as its reference image now: take it off the known differences, which say \"{1}\".",
                                                  comparisonCase.Name, setApart.Why));
                    }
                    if (pixelsOutside < 0 || pixelsOutside > setApart.PixelsOutside) {
                        Assert.Fail(string.Format("Chromium draws {0} otherwise than when it was set apart as a known difference, with {1} pixels outside the tolerance: {2}",
                                                  comparisonCase.Name, setApart.PixelsOutside, difference));
                    }
                    knownDifference = difference;
                    difference = null;
                }
                if (drawsText) {
                    TextPositionMeasurement positions = await MeasureTextPositionsAsync(comparisonCase, svgPath);
                    if (positions.LargestOffset > TextPositionTolerance) {
                        string misplaced = string.Format(CultureInfo.InvariantCulture,
                                                         "Chromium puts a character of {0} {1:0.###} pixels from where Skia's shaping puts its glyph, more than {2} pixels: {3}.",
                                                         comparisonCase.Name, positions.LargestOffset, TextPositionTolerance, positions.Where);
                        difference = difference == null ? misplaced : difference + " " + misplaced;
                    }
                }
                if (geometryDifference != null)
                    difference = difference == null ? geometryDifference : difference + " " + geometryDifference;
                if (!referenceRecorded) {
                    Assert.Fail(string.Format("No reference image of {0} is recorded in svg_reference; the loop's results hold one under references/. Compared with it: {1}",
                                              comparisonCase.Name, difference ?? "Chromium's image matches within the tolerance."));
                }
                if (difference != null)
                    Assert.Fail(difference);
                if (knownDifference != null) {
                    LoopResults.SaveText(Path.Combine("known-differences", comparisonCase.Name + ".txt"), setApart.Why + "\n");
                    Assert.Ignore("Set apart as a known difference: " + setApart.Why + ". " + knownDifference);
                }
            }
        }

        // Whether a drawing draws text, which is compared within the tolerance for text, as Chromium shades glyphs
        // otherwise than Skia does, and whose characters' positions are measured too: its calls draw text, or the encoding
        // wrote text runs of its palette colors into its document.
        // callNames: the names of the calls the drawing makes.
        // document: the document written of the drawing.
        internal static bool DrawsText(IEnumerable<string> callNames, string document)
        {
            return callNames.Any(callName => callName == nameof(Svg_GraphicsTarget.DrawText) || callName == nameof(Svg_GraphicsTarget.DrawTextOutline)) ||
                   CourseSvgPageTests.DrawsText(document);
        }

        // How far, in pixels of the image, Chromium may put a character of a text from where Skia's shaping puts its
        // glyph, which is where the Skia target draws it and the PDF export writes it. The document places each cluster
        // of characters by a position written to a thousandth of a millimetre, so Chromium puts it there within the
        // rounding of that and of the widths the target is given in single precision: over the 78 text cases, within
        // 0.063 pixels. Without the positions it advances each glyph by its own rounding of the advance, which over a
        // line of 40 characters came to 0.6 pixels.
        private const double TextPositionTolerance = 0.1;

        // Measure where Chromium puts the characters of a drawing's texts against where Skia's shaping puts their
        // glyphs, and record it in the loop's results as text-positions/<name>.tsv, each cluster measured in
        // text-positions/<name>.clusters.tsv.
        // comparisonCase: the case.
        // svgPath: the path of its SVG document.
        private static async Task<TextPositionMeasurement> MeasureTextPositionsAsync(ComparisonCase comparisonCase, string svgPath)
        {
            List<DrawnText> texts = await BrowserRenderer.ReadTextPositionsAsync(svgPath, comparisonCase.PixelSize);
            TextPositionMeasurement measurement = TextPositionMeasurement.Measure(texts, textMetrics);
            LoopResults.SaveText(Path.Combine("text-positions", comparisonCase.Name + ".tsv"), measurement.ToTsv());
            LoopResults.SaveText(Path.Combine("text-positions", comparisonCase.Name + ".clusters.tsv"), measurement.ClustersToTsv());
            return measurement;
        }

        // Write the SVG document of a case's recording: one map in one part, shown on a page the size of the image,
        // whose millimetres the renderer makes pixels. A call that the target cannot honor ends the test as pending, and
        // so, for good, does a line of zero width, which the document leaves out where the reference draws a hairline
        // (D-5, DL-6).
        private static string WriteDocument(ComparisonCase comparisonCase, RecordingGraphicsTarget recording)
        {
            try {
                string document = WriteDocument(comparisonCase, recording, textMetrics, fontSubsets, out IReadOnlyList<string> callsLeftOut);
                if (callsLeftOut.Count > 0)
                    throw Pending(comparisonCase, callsLeftOut, Svg_GraphicsTarget.WhyStrokesOfNoWidthAreLeftOut);
                return document;
            }
            catch (Svg_UnsupportedCallException unsupportedCall) {
                throw Pending(comparisonCase, new[] { unsupportedCall.CallName }, unsupportedCall.WhyNeverHonored);
            }
        }

        // Write the SVG document of a case's recording, as the comparison writes it, and the calls whose drawing it left
        // out. A call that the target cannot honor raises its error.
        // comparisonCase: the case.
        // recording: its recording.
        // metrics: the metrics to lay text out with.
        // subsets: the provider of the embedded faces' subsets.
        // callsLeftOut: receives the names of the calls whose drawing the document left out.
        internal static string WriteDocument(ComparisonCase comparisonCase, RecordingGraphicsTarget recording, ITextMetrics metrics,
                                             IFontSubsetProvider subsets, out IReadOnlyList<string> callsLeftOut)
        {
            using (Svg_GraphicsTarget target = new Svg_GraphicsTarget(DisplayColorConverter.Instance, TestCmykProfile.Data, SvgBitmapOptions.Default, metrics, subsets))
            using (Matrix areaToImage = comparisonCase.CreateAreaToImageTransform()) {
                object part = new object();
                target.BeginPart(part);
                target.BeginMap(comparisonCase, comparisonCase.Name);
                recording.Playback(target);
                target.EndMap();
                target.EndPart();
                target.AddPage(new SizeF(comparisonCase.PixelSize.Width, comparisonCase.PixelSize.Height), comparisonCase.Area, areaToImage, new object[] { part }, null);
                string document = target.FinishDocument();
                callsLeftOut = target.CallsLeftOut;
                return document;
            }
        }

        // Render a case's reference image from its recording, and save it in the loop's results as references/<name>.png,
        // with the name of the reference image that the case is compared with, from where it is recorded into
        // TestFiles/svg_reference.
        // comparisonCase: the case.
        // recording: the recording of its drawing.
        private static SKBitmap RenderReferenceForRecording(ComparisonCase comparisonCase, RecordingGraphicsTarget recording)
        {
            SKBitmap reference = comparisonCase.RenderReference(recording);
            LoopResults.SaveImage(Path.Combine("references", comparisonCase.ReferenceName + ".png"), reference);
            return reference;
        }

        // Record in the loop's results that a case is pending on calls, until the target implements them or for good,
        // and create the exception that ends its test as pending.
        // comparisonCase: the case.
        // callNames: the names of the calls.
        // whyNeverHonored: why the target will never honor the calls as the case makes them, or null when it does not
        //                  honor them yet.
        private static IgnoreException Pending(ComparisonCase comparisonCase, IEnumerable<string> callNames, string whyNeverHonored)
        {
            List<string> calls = callNames.ToList();
            LoopResults.SavePendingCase(comparisonCase.Name, calls, whyNeverHonored);
            return new IgnoreException(whyNeverHonored == null
                ? "Pending until the SVG target implements " + string.Join(", ", calls) + "."
                : "Pending for good: the SVG target will never honor " + string.Join(", ", calls) + " as the case makes it: " + whyNeverHonored + ".");
        }
    }
}
