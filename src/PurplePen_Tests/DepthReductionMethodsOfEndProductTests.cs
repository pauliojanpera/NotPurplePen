#if TEST

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using TestingUtils;

namespace PurplePen.Tests
{
    // The depth reduction methods of an end product (MapPresentation.DepthReductionMethods), which reduce each map.
    [TestClass]
    public class DepthReductionMethodsOfEndProductTests : TestFixtureBase
    {
        private static readonly Dictionary<InkUse, DepthReductionMethod> methods = new Dictionary<InkUse, DepthReductionMethod> {
            { InkUse.Points, ThresholdMethod.ClusteredDotScreen(4, 4) }, { InkUse.Lines, ThresholdMethod.ClusteredDotScreen(3, 3) }, { InkUse.Areas, ThresholdMethod.ClusteredDotScreen(6, 2) },
        };

        // The same end product reduces a map of Mapper and a map of OCAD, which have different palettes, with its methods. The bits
        // that change with the method of one use are those of the result pixels whose topmost use it is. Each use has such bits in
        // both maps, and they are the bits of a reduction of all the uses with that method.
        [TestMethod]
        public void EachUseHasItsMethodInEachMap()
        {
            MapPresentation presentation = MakePresentation(methods);
            foreach (string mapFile in new[] { "openmapper\\Hakola malli.omap", "marymoor.ocd" }) {
                MapDisplay display = new MapDisplay();
                display.SetMapFile(MapType.OCAD, TestUtil.GetTestFile("..\\MapModel\\TestFiles\\" + mapFile));
                byte[] bits = Reduce(display, presentation);
                foreach (InkUse use in InkUses.All) {
                    byte[] withAnotherMethod = Reduce(display, MakePresentation(new Dictionary<InkUse, DepthReductionMethod>(methods) { [use] = ThresholdMethod.ClusteredDotScreen(5, 1) }));
                    byte[] ofAllUses = Reduce(display, MakePresentation(InkUses.All.ToDictionary(all => all, all => methods[use])));
                    int bitsOfUse = 0;
                    for (int i = 0; i < bits.Length; ++i) {
                        int changed = bits[i] ^ withAnotherMethod[i];
                        Assert.AreEqual(0, changed & (bits[i] ^ ofAllUses[i]), $"{mapFile}, {use}, byte {i}");
                        bitsOfUse += BitOperations.PopCount((uint)changed);
                    }
                    Assert.IsTrue(bitsOfUse > 100, $"{mapFile}: {bitsOfUse} bits change with the method of the {use}");
                }
            }
        }

        private static MapPresentation MakePresentation(IReadOnlyDictionary<InkUse, DepthReductionMethod> methodsOfUses)
        {
            return MapPresentation.ScreenedLaserPrinting with { DepthReductionMethods = new DepthReductionMethods(methodsOfUses, null) };
        }

        // Reduce a page in the middle of a map for the device of the TIFF export. Returns the bits of the process colorants, row by row.
        // display: the map display, which shows the end product.
        // presentation: the end product.
        private static byte[] Reduce(MapDisplay display, MapPresentation presentation)
        {
            display.Drawing = new PresentationDrawing(presentation, DrawingTarget.Raster);
            RectangleF page = Geometry.RectangleFromCenterSize(display.Bounds.Center(), new SizeF(40, 30));
            List<byte> reduced = new List<byte>();
            new FourColorRoute(display, DeviceProfile.Default, page, 1, false).Reduce(new Rectangle(new Point(0, 0), FourColorRoute.GetPageSize(DeviceProfile.Default, page, 1, false)),
                (band, bits) => reduced.AddRange(bits.SelectMany(row => row).SelectMany(bitsOfColorant => bitsOfColorant)));
            return reduced.ToArray();
        }
    }
}

#endif
