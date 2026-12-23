using System.Globalization;

namespace Map_Svg.Tests
{
    // How far Chromium's image of a document may differ from the image it should match (F-1). Two rasterizers shade
    // the antialiased edges of shapes differently, so a pixel is held not to the one pixel at its place but to the
    // colors the other image has around it: each color channel may lie anywhere in the range that channel takes in
    // the other image within Reach pixels, widened by Slack levels, and this holds both ways round, so neither image
    // may show what the other lacks. Where neither image has an edge within that reach, the rule asks for a match
    // within Slack. Where the edges of two shapes meet in one pixel, each rasterizer mixes their colors and the color
    // beneath its own way, which can fall outside every neighbour's range; such a pixel still passes when the two
    // images, each blurred by a Gaussian of EdgeBlur pixels, differ there in every channel by at most EdgeLevels, and by
    // at most EdgeShare of the contrast around the pixel: the widest range a channel takes in either image within the
    // blur's reach. Held to its contrast, a faint drawing is held as closely as a dark one. Beyond the image the page is
    // blank paper, so both images count as white there.
    public readonly struct PixelTolerance
    {
        // The tolerance of the rendering comparison, chosen from the first 101 drawings the target draws. Their pixels
        // differ by up to 191 levels, along edges, which the two rasterizers shade differently; where the edges of two
        // shapes meet, 55 of them fall up to 102 levels outside the range, while their blurred images differ there by at
        // most 34.6 levels and a third of the contrast around them. The rule passes all 101, and fails each of them
        // shifted by two pixels, the faintest included, or with its features two pixels wider, all but one of the 92
        // with a solid feature with its smallest one removed, and 88 of the 100 with ink to change with their ink six
        // levels redder; the other 12 hold their ink in strokes and dots too thin to have an inside.
        public static readonly PixelTolerance Default = new PixelTolerance(1, 4, 1, 40, 0.4);

        // The tolerance of a drawing that draws text. Chromium shades the edges of glyphs, and of the frames drawn
        // around them, otherwise than Skia does, a whole glyph at a time: over the first 81 drawings with text, their
        // blurred images differ at an edge by up to 75 levels (frametext3), darker or lighter, and by at most 0.37 of
        // the contrast around it. So the edge levels are 80 here, and all else is as Default holds it. The rule passes
        // all 81, and fails each of them shifted by two pixels or with its features two pixels wider, 63 of the 80
        // with a solid feature with its smallest one removed, and 62 of the 81 with their ink six levels redder. Every
        // rule of this form that passes the 81 passes 15 of those removals: their blurred differences are no larger
        // than real ones.
        public static readonly PixelTolerance Text = new PixelTolerance(1, 4, 1, 80, 0.4);

        // The tolerance of a case in the union form of the SVG export, which writes each palette cutter as one fill under a
        // clip path of its union (ticket 032), compared with the reference image of its case in the base form. Chromium
        // anti-aliases the edges of the clip where Skia anti-aliases each shape on its own: the union fills the edge pixels
        // where the parts of a symbol meet, which the separate shapes leave lighter, and a text run is the outlines of its
        // glyphs. In the SVG loop 47445928929, 15 of the 186 cases in the union form fell outside Default. At edges, the
        // joins of the dashes of the double lines of dbldashlengths did by 67 levels and the areas of isomarea by 8, and
        // within the edge levels of Text they pass, so the edge levels are those of Text. The other 10 fell outside at lines
        // a fifth of a pixel wide or less, by 7 to 31 levels, and stay outside here: they are known differences
        // (RenderingComparisonTests.KnownDifferences).
        public static readonly PixelTolerance UnionForm = new PixelTolerance(1, 4, 1, 80, 0.4);

        // No tolerance at all, for shapes on whole pixels, which every rasterizer draws alike.
        public static readonly PixelTolerance Exact = new PixelTolerance(0, 0, 0, 0, 0);

        // How many pixels away a color may come from in the other image.
        public readonly int Reach;

        // How many levels a color channel may lie beyond the range it is held to.
        public readonly int Slack;

        // The standard deviation, in pixels, of the blur under which an edge pixel outside the range is judged.
        public readonly double EdgeBlur;

        // How many levels the blurred images may differ by at such a pixel.
        public readonly int EdgeLevels;

        // What share of the contrast around such a pixel the blurred images may differ by there.
        public readonly double EdgeShare;

        // Create a tolerance.
        // reach: how many pixels away a color may come from in the other image.
        // slack: how many levels a color channel may lie beyond the range it is held to.
        // edgeBlur: the standard deviation of the blur under which an edge pixel outside the range is judged.
        // edgeLevels: how many levels the blurred images may differ by at such a pixel.
        // edgeShare: what share of the contrast around such a pixel the blurred images may differ by there.
        public PixelTolerance(int reach, int slack, double edgeBlur, int edgeLevels, double edgeShare)
        {
            Reach = reach;
            Slack = slack;
            EdgeBlur = edgeBlur;
            EdgeLevels = edgeLevels;
            EdgeShare = edgeShare;
        }

        // This tolerance with two levels more slack, for a document that holds a bitmap whose colors the application has converted
        // from a color profile, and which the export encodes anew as JPEG (B-3). The pixels are not those of JPEG data any more, so
        // the encoding at the export's quality of 90 moves them: of the test card of JpegDataTests, three by 5 levels. In colors that
        // are not converted, thousands of its pixels are tens of levels away.
        public PixelTolerance WithLossOfJpegEncoding()
        {
            return new PixelTolerance(Reach, Slack + 2, EdgeBlur, EdgeLevels, EdgeShare);
        }

        // Describe the tolerance in the words of a test failure.
        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture,
                                 "each color channel within the range the other image takes within {0} pixel{1}, give or take {2} levels, " +
                                 "or at an edge within {3} levels of it, and within {6} of the contrast around it, once both are blurred by {4} pixel{5}",
                                 Reach, Reach == 1 ? "" : "s", Slack, EdgeLevels, EdgeBlur, EdgeBlur == 1 ? "" : "s", EdgeShare);
        }
    }
}
