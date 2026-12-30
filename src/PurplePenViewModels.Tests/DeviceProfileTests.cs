// DeviceProfileTests.cs
//
// Tests the device profile of a target device: what a device can have, its file, the folder of the files of the user, and the
// spread of the printer that is measured.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Tests DeviceProfile and DeviceProfiles. Each test has user settings of its own, in a settings file in a folder of
    /// its own, beside which the device profiles are.
    /// </summary>
    [TestFixture, NonParallelizable]
    public class DeviceProfileTests
    {
        private UserSettingsOfTest settings = null!;

        /// <summary>Makes the user settings of the test.</summary>
        [SetUp]
        public void Initialize()
        {
            settings = new UserSettingsOfTest();
        }

        /// <summary>Puts the user settings of the other tests back.</summary>
        [TearDown]
        public void CleanUp()
        {
            settings.Dispose();
        }

        /// <summary>The device profile that is read from a file is the one that was written into it.</summary>
        [Test]
        public void FileGivesTheDeviceProfileThatWasWritten()
        {
            DevicePaper paper = new DevicePaper("Paperi \"A\"", new Dictionary<Colorant, ColorantSpread> { { Colorant.Cyan, new ColorantSpread(12.5F, 0, 21.5F, new GapClosing(30, 300, 400)) }, { Colorant.Black, new ColorantSpread(0, 100) } });
            DeviceProfile profile = new DeviceProfile("Kirjuri \"4\" × 1", 2400, 600, new[] { Colorant.Black, Colorant.Cyan }, paper);
            string fileName = Path.Combine(settings.Folder, "new folder", "profile.json");
            profile.Write(fileName);

            DeviceProfile read = DeviceProfile.Read(fileName);
            Assert.That(read, Is.EqualTo(profile));
            Assert.That(read.GetHashCode(), Is.EqualTo(profile.GetHashCode()));
            Assert.That(read.Name, Is.EqualTo("Kirjuri \"4\" × 1"));
            Assert.That((read.SamplesPerInchAcross, read.SamplesPerInchDown), Is.EqualTo((2400, 600)));
            Assert.That(read.Colorants, Is.EqualTo(new[] { Colorant.Cyan, Colorant.Black }), "in the order of the process colorants");
            Assert.That((read.IsMeasured, read.Paper.Name, read.Paper.GetSpread(Colorant.Cyan)), Is.EqualTo((true, "Paperi \"A\"", new ColorantSpread(12.5F, 0, 21.5F, new GapClosing(30, 300, 400)))));
            Assert.That(read.Paper.GetSpread(Colorant.Black), Is.EqualTo(new ColorantSpread(0, 100)), "the usual blur, and no closing of the gaps");
        }

        /// <summary>
        /// The file of a device that is not measured has no paper, as that of an earlier version. The device has the spread of the generic laser
        /// printer on plain paper.
        /// </summary>
        [Test]
        public void DeviceThatIsNotMeasuredHasTheDefaultSpread()
        {
            DeviceProfile profile = new DeviceProfile("Kirjuri", 600, 600, Colorant.ProcessColorants);
            string fileName = Path.Combine(settings.Folder, "profile.json");
            profile.Write(fileName);
            Assert.That(File.ReadAllText(fileName), Does.Not.Contain("paper"));

            DeviceProfile read = DeviceProfile.Read(fileName);
            Assert.That((read.IsMeasured, read.Paper), Is.EqualTo((false, DeviceProfile.Default.Paper)));
            Assert.That(read, Is.EqualTo(profile).And.Not.EqualTo(new DeviceProfile("Kirjuri", 600, 600, Colorant.ProcessColorants, DevicePaper.MultiCopy)));
        }

        /// <summary>The file has the name, the resolution, the colorants and the paper, and a field that is not known is left out.</summary>
        [Test]
        public void FileHasTheNameTheResolutionTheColorantsAndThePaper()
        {
            string fileName = Path.Combine(settings.Folder, "profile.json");
            File.WriteAllText(fileName, "{\n" +
                "  \"name\": \"Device\",\n" +
                "  \"samplesPerInchAcross\": 600,\n" +
                "  \"samplesPerInchDown\": 1200,\n" +
                "  \"colorants\": [ { \"name\": \"Black\", \"transferCurve\": [ 0, 1 ] } ],\n" +
                "  \"paper\": { \"name\": \"Paper\", \"spread\": [ { \"colorant\": \"Black\", \"across\": 6.5, \"down\": 10, \"blur\": 17, \"gapClosing\": { \"largest\": 54, \"widestGap\": 254, \"wideInk\": 423 } } ], \"whiteness\": 168 },\n" +
                "  \"margins\": 4.2\n" +
                "}\n");
            DevicePaper paper = new DevicePaper("Paper", new Dictionary<Colorant, ColorantSpread> { { Colorant.Black, new ColorantSpread(6.5F, 10, 17, new GapClosing(54, 254, 423)) } });
            Assert.That(DeviceProfile.Read(fileName), Is.EqualTo(new DeviceProfile("Device", 600, 1200, new[] { Colorant.Black }, paper)));
        }

        /// <summary>A file that holds no device profile is an error that names the file.</summary>
        /// <param name="content">The content of the file.</param>
        [TestCase("", TestName = "InvalidFile(empty)")]
        [TestCase("null", TestName = "InvalidFile(null)")]
        [TestCase("{", TestName = "InvalidFile(cut)")]
        [TestCase("{ \"name\": \"Device\" }", TestName = "InvalidFile(name only)")]
        [TestCase("{ \"samplesPerInchAcross\": 600, \"samplesPerInchDown\": 600, \"colorants\": [ { \"name\": \"Black\" } ] }", TestName = "InvalidFile(no name)")]
        [TestCase("{ \"name\": \"Device\", \"samplesPerInchAcross\": 600, \"samplesPerInchDown\": 600 }", TestName = "InvalidFile(no colorants)")]
        [TestCase("{ \"name\": \"Device\", \"samplesPerInchAcross\": 600, \"samplesPerInchDown\": 600, \"colorants\": [] }", TestName = "InvalidFile(empty colorants)")]
        [TestCase("{ \"name\": \"Device\", \"samplesPerInchAcross\": 600, \"samplesPerInchDown\": 600, \"colorants\": [ { \"name\": \"Purple\" } ] }", TestName = "InvalidFile(unknown colorant)")]
        [TestCase("{ \"name\": \"Device\", \"samplesPerInchAcross\": 1200, \"samplesPerInchDown\": 700, \"colorants\": [ { \"name\": \"Black\" } ] }", TestName = "InvalidFile(resolutions)")]
        [TestCase("{ \"name\": \"Device\", \"samplesPerInchAcross\": 600, \"samplesPerInchDown\": 600, \"colorants\": [ { \"name\": \"Black\" } ], \"paper\": { \"spread\": [] } }", TestName = "InvalidFile(paper without a name)")]
        [TestCase("{ \"name\": \"Device\", \"samplesPerInchAcross\": 600, \"samplesPerInchDown\": 600, \"colorants\": [ { \"name\": \"Black\" } ], \"paper\": { \"name\": \"Paper\", \"spread\": [ { \"colorant\": \"Black\", \"across\": 5, \"down\": 5, \"blur\": -1 } ] } }", TestName = "InvalidFile(blur)")]
        [TestCase("{ \"name\": \"Device\", \"samplesPerInchAcross\": 600, \"samplesPerInchDown\": 600, \"colorants\": [ { \"name\": \"Black\" } ], \"paper\": { \"name\": \"Paper\", \"spread\": [ { \"colorant\": \"Black\", \"across\": 5, \"down\": 5, \"gapClosing\": { \"largest\": 54, \"widestGap\": 5000, \"wideInk\": 423 } } ] } }", TestName = "InvalidFile(gap)")]
        [TestCase("{ \"name\": \"Device\", \"samplesPerInchAcross\": 600, \"samplesPerInchDown\": 600, \"colorants\": [ { \"name\": \"Black\" } ], \"paper\": { \"name\": \"Paper\", \"spread\": [ { \"colorant\": \"Black\", \"across\": -1, \"down\": 10 } ] } }", TestName = "InvalidFile(spread)")]
        public void InvalidFile(string content)
        {
            string fileName = Path.Combine(settings.Folder, "profile.json");
            File.WriteAllText(fileName, content);
            Assert.That(() => DeviceProfile.Read(fileName), Throws.TypeOf<InvalidDataException>().With.Message.Contains(fileName));
        }

        /// <summary>
        /// The folder gives the device profiles by the names of their files, without the files that hold none. A new file has
        /// the name of its device, and a number when there is a file of that name.
        /// </summary>
        [Test]
        public void FolderGivesTheDeviceProfilesByTheirFiles()
        {
            Assert.That(DeviceProfiles.ReadAll(), Is.Empty, "the folder does not exist");

            DeviceProfile first = new DeviceProfile("A/B", 600, 600, Colorant.ProcessColorants), second = new DeviceProfile("A/B", 1200, 600, Colorant.ProcessColorants);
            string firstFile = DeviceProfiles.Write(first), secondFile = DeviceProfiles.Write(second);
            Assert.That((firstFile, secondFile), Is.EqualTo(("A_B.json", "A_B 2.json")));
            File.WriteAllText(Path.Combine(DeviceProfiles.Folder, "other.json"), "{}");
            Assert.That(DeviceProfiles.ReadAll(), Is.EquivalentTo(new Dictionary<string, DeviceProfile> { { firstFile, first }, { secondFile, second } }));

            Assert.That(DeviceProfiles.Write(second, firstFile), Is.EqualTo(firstFile));
            DeviceProfiles.Delete(secondFile);
            Assert.That(DeviceProfiles.ReadAll(), Is.EquivalentTo(new Dictionary<string, DeviceProfile> { { firstFile, second } }));
        }

        /// <summary>A device of the application is found by its identifier, and one of the user by the name of its file.</summary>
        [Test]
        public void DeviceIsFoundByItsIdentifierOrItsFile()
        {
            Assert.That(new[] { DeviceProfiles.Find(null), DeviceProfiles.Find(DeviceProfiles.DefaultId) }, Is.All.EqualTo(DeviceProfile.Default));
            Assert.That(DeviceProfiles.Find(DeviceProfiles.BrotherMfcL9550CdwId), Is.EqualTo(DeviceProfile.BrotherMfcL9550Cdw));

            DeviceProfile profile = new DeviceProfile("Device", 600, 600, Colorant.ProcessColorants);
            string fileName = DeviceProfiles.Write(profile);
            Assert.That(DeviceProfiles.Find(fileName), Is.EqualTo(profile));

            File.WriteAllText(Path.Combine(DeviceProfiles.Folder, fileName), "{}");
            Assert.That(DeviceProfiles.Find(fileName), Is.Null, "a file without a device profile");
            DeviceProfiles.Delete(fileName);
            Assert.That(DeviceProfiles.Find(fileName), Is.Null, "a file that does not exist");
        }

        /// <summary>
        /// The application has a generic laser printer, whose name and paper are in the language of the user interface, and the printer that is
        /// measured. The first is the default device. Each has numbers of its own: the generic one the usual blur, and the same edges for each
        /// colorant, and only the measured one a closing of the gaps.
        /// </summary>
        [Test]
        public void ApplicationHasAGenericPrinterAndTheMeasuredOne()
        {
            Assert.That((DeviceProfile.Default.SamplesPerInchAcross, DeviceProfile.Default.SamplesPerInchDown, DeviceProfile.Default.IsMeasured), Is.EqualTo((600, 600, false)));
            Assert.That((DeviceProfile.BrotherMfcL9550Cdw.SamplesPerInchAcross, DeviceProfile.BrotherMfcL9550Cdw.SamplesPerInchDown, DeviceProfile.BrotherMfcL9550Cdw.IsMeasured), Is.EqualTo((1200, 600, true)));
            Assert.That((DeviceProfile.BrotherMfcL9550Cdw.Name, DeviceProfile.BrotherMfcL9550Cdw.Paper.Name), Is.EqualTo(("Brother MFC-L9550CDW", "MultiCopy 100 g/m²")));
            Assert.That(Colorant.ProcessColorants.Select(DeviceProfile.Default.Paper.GetSpread), Is.All.EqualTo(new ColorantSpread(10, 10)));
            Assert.That(Colorant.ProcessColorants.Select(DeviceProfile.BrotherMfcL9550Cdw.Paper.GetSpread).Select(spread => (spread.Blur, spread.GapClosing)), Is.All.EqualTo((17F, new GapClosing(54, 254, 423))));

            CultureInfo language = CultureInfo.CurrentUICulture;
            try {
                foreach ((string name, string printer, string paper) in new[] { ("en", "Generic Laser Printer", "Plain Paper"), ("fi", "Tavallinen lasertulostin", "Tavallinen paperi") }) {
                    CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(name);
                    Assert.That((DeviceProfile.Default.Name, DeviceProfile.Default.Paper.Name), Is.EqualTo((printer, paper)));
                }
            }
            finally {
                CultureInfo.CurrentUICulture = language;
            }
        }

        private static readonly TestCaseData[] devicesOfTheApplication = {
            new TestCaseData(DeviceProfile.Default).SetArgDisplayNames("generic"), new TestCaseData(DeviceProfile.BrotherMfcL9550Cdw).SetArgDisplayNames("Brother"),
        };

        /// <summary>
        /// The CMYK value of a flat area is the name of a color of the printing condition FOGRA51. When the model-based error diffusion makes the dots
        /// of the area, their colorant covers so much of the paper of the device that the paper has the light of this color, from the lightest tone to
        /// the darkest one. The light is the tristimulus value that the colorant takes the most of. A value of 50 % covers 66 % of the paper, as the
        /// tone value increases by 16 % in this printing condition (ISO 12647-2).
        /// </summary>
        /// <param name="device">The target device.</param>
        [TestCaseSource(nameof(devicesOfTheApplication))]
        public void FlatAreaOfTheErrorDiffusionHasTheLightOfItsColor(DeviceProfile device)
        {
            const int beside = 32;
            Size size = new Size(320, 192);
            foreach ((Colorant colorant, int k) in Colorant.ProcessColorants.Select((colorant, k) => (colorant, k))) {
                SpreadModel model = device.SpreadModels[k];
                double GetLight(float share)
                {
                    float[] shares = Colorant.ProcessColorants.Select(other => (other == colorant) ? share : 0).ToArray();
                    Vector3 light = PaperColorConverter.Instance.ToCielab(CmykColor.FromCmyk(shares[0], shares[1], shares[2], shares[3])).ToXyz();
                    return (colorant == Colorant.Cyan) ? light.X : (colorant == Colorant.Yellow) ? light.Z : light.Y;
                }

                foreach (int percent in new[] { 2, 5, 10, 18, 30, 40, 50, 56, 70, 80, 90, 96 }) {
                    int[] targets = new int[size.Width * size.Height];
                    Array.Fill(targets, device.Diffusions[k].GetTarget((byte)Math.Round(percent * 2.55)));
                    byte[] dots = new byte[targets.Length];
                    device.Diffusions[k].Reduce(targets, size, new Point(), dots);

                    double coverage = FindCoverage(model, size, beside, row => PackBits(dots.AsSpan(row * size.Width, size.Width)));
                    Assert.That(1 - coverage * (1 - GetLight(1)), Is.EqualTo(GetLight(percent / 100F)).Within(0.006), $"{colorant} {percent} %");
                    if (percent == 50)
                        Assert.That(coverage, Is.EqualTo(0.66).Within(0.03), $"{colorant} 50 %");
                }
            }
        }

        private static readonly TestCaseData[] devicesWithTheirOwnDots = devicesOfTheApplication.Append(new TestCaseData(new DeviceProfile("Device", 1200, 1200, Colorant.ProcessColorants,
            new DevicePaper("Paper", new Dictionary<Colorant, ColorantSpread> { { Colorant.Cyan, new ColorantSpread(0, 0) }, { Colorant.Magenta, new ColorantSpread(5, 20) } }))).SetArgDisplayNames("measured")).ToArray();

        /// <summary>
        /// The own dots of a device cover with their spread the part of the paper that a tone means, from the lightest tone to the darkest one: that whose color on
        /// the paper is the one that FOGRA51 gives the tone. The smallest step between two sizes of the dots is one sample of a cell of the screen, so a tone can be
        /// a few percents beside.
        /// </summary>
        /// <param name="device">The device.</param>
        [TestCaseSource(nameof(devicesWithTheirOwnDots))]
        public void OwnDotsOfTheDeviceCoverThePartThatTheToneMeans(DeviceProfile device)
        {
            const int beside = 32;
            Size size = new Size(1024, 256);
            foreach ((Colorant colorant, int k) in Colorant.ProcessColorants.Select((colorant, k) => (colorant, k))) {
                ThresholdMethod dots = (ThresholdMethod)device.OwnRasterizer.GetDefaultMethod(colorant);
                foreach (int percent in new[] { 0, 2, 5, 10, 18, 30, 40, 50, 60, 70, 80, 90, 95, 98, 100 }) {
                    byte share = (byte)Math.Round(percent * 2.55);
                    byte[] shares = Enumerable.Repeat(share, size.Width).ToArray();
                    double coverage = FindCoverage(device.OwnRasterizer.SpreadModels[k], size, beside, row => {
                        byte[] bits = new byte[size.Width / 8];
                        dots.ReduceRow(row, shares, size.Width, bits);
                        return bits;
                    });
                    Assert.That(coverage, Is.EqualTo(PaperColorConverter.Instance.GetCoverages(colorant)[share]).Within(0.03), $"{colorant} {percent} %");
                }
            }
        }

        /// <summary>
        /// The printer whose screens are known has its own, and each other device has the usual ones. The own dots have the resolution of the pixels of the device
        /// down the page, and finer samples across it.
        /// </summary>
        [Test]
        public void DeviceHasItsOwnScreens()
        {
            DeviceProfile added = new DeviceProfile("Device", 1200, 600, Colorant.ProcessColorants, DeviceProfile.BrotherMfcL9550Cdw.Paper);
            Assert.That((DeviceProfile.BrotherMfcL9550Cdw.OwnScreens.Certainty, DeviceProfile.Default.OwnScreens.Certainty, added.OwnScreens), Is.EqualTo((Certainty.Inferred, Certainty.Guessed, DeviceProfile.Default.OwnScreens)));
            Assert.That(Colorant.ProcessColorants.Select(DeviceProfile.BrotherMfcL9550Cdw.OwnScreens.GetScreen),
                        Is.EqualTo(new[] { new ColorantScreen(145.5F, 76), new ColorantScreen(145.5F, 14), new ColorantScreen(189.7F, 71.6F), new ColorantScreen(106.1F, 45) }));
            Assert.That(new[] { DeviceProfile.BrotherMfcL9550Cdw, DeviceProfile.Default, added }.Select(device => (device.OwnRasterizer.SamplesPerInchAcross, device.OwnRasterizer.SamplesPerInchDown, device.OwnRasterizer.HasOwnDots, device.HasOwnDots)),
                        Is.All.EqualTo((2400, 600, true, false)));
            Assert.That((DeviceProfile.BrotherMfcL9550Cdw.CertaintyOfSpread, DeviceProfile.Default.CertaintyOfSpread, added.CertaintyOfSpread), Is.EqualTo((Certainty.Measured, Certainty.Guessed, Certainty.Measured)));
        }

        // The part of the paper that a colorant covers in the middle of an area.
        // model: the spread of the colorant.
        // size: the samples of the area.
        // beside: the samples at each border that only spread to the middle.
        // getBits: gives the bits of a row.
        private static double FindCoverage(SpreadModel model, Size size, int beside, Func<int, byte[]> getBits)
        {
            CoveredPaper paper = new CoveredPaper(model, size.Width, row => (row >= 0 && row < size.Height) ? getBits(row) : null);
            long covered = 0;
            for (int row = beside; row < size.Height - beside; ++row)
                covered += paper.Cover(row)?.Skip(beside).Take(size.Width - 2 * beside).Sum(BitOperations.PopCount) ?? 0;
            return (double)covered / ((size.Width - 2 * beside) * model.CellsOfSample * (size.Height - 2 * beside) * model.StripsOfRow);
        }

        // Pack the dots of a row into bits, the first in the high bit of the first byte.
        private static byte[] PackBits(ReadOnlySpan<byte> dots)
        {
            byte[] bits = new byte[(dots.Length + 7) / 8];
            for (int x = 0; x < dots.Length; ++x)
                bits[x / 8] |= (byte)(dots[x] << (7 - x % 8));
            return bits;
        }

        // The measured edges of the MFC-L9550CDW on MultiCopy 100 g/m², in device pixels of 1/600 in: how far an edge of a line moves outward, and an
        // edge of a gap inward. They are the means over the lines and the gaps of 3 to 8 device pixels, across and down the page, and those of
        // the line and the gap of 3 device pixels across the page.
        private static readonly TestCaseData[] measuredEdges = {
            new TestCaseData(Colorant.Cyan, new[] { 0.24, 0.31, 0.235, 0.415 }, new[] { 0.32, 0.26 }).SetArgDisplayNames("C"),
            new TestCaseData(Colorant.Magenta, new[] { 0.25, 0.31, 0.27, 0.425 }, new[] { 0.44, 0.24 }).SetArgDisplayNames("M"),
            new TestCaseData(Colorant.Yellow, new[] { 0.06, 0.13, 0.06, 0.215 }, new[] { 0.24, 0.08 }).SetArgDisplayNames("Y"),
            new TestCaseData(Colorant.Black, new[] { 0.14, 0.19, 0.14, 0.28 }, new[] { 0.27, 0.22 }).SetArgDisplayNames("K"),
        };

        /// <summary>
        /// The spread model gives the lines and the gaps of the measured printer the widths that they have on the paper, with the exactness of the
        /// measurements: an edge of one line in one strip differs by up to 0.11 device pixels RMS from the mean. A gap of one device pixel across
        /// the page fills, and one of two stays open. Down the page, a gap of one device pixel does not open to a half of its width, and one of two
        /// stays open. A field of dots of one device pixel, one in each square of four, has 5 to 9 % of the darkness of the full tone.
        /// </summary>
        /// <param name="colorant">The colorant.</param>
        /// <param name="across">The measured edges across the page.</param>
        /// <param name="down">The measured edges down the page.</param>
        [TestCaseSource(nameof(measuredEdges))]
        public void MeasuredPrinterHasItsMeasuredLinesAndGaps(Colorant colorant, double[] across, double[] down)
        {
            const double variation = 0.11;
            foreach (int samplesOfPixel in new[] { 1, 2 }) {
                SpreadModel model = new SpreadModel(DeviceProfile.BrotherMfcL9550Cdw.Paper.GetSpread(colorant), 600 * samplesOfPixel, 600);
                int[] widths = { 3, 4, 5, 6, 7, 8 };
                double[] edges = { widths.Average(width => FindEdge(width, true, true)), widths.Average(width => FindEdge(width, false, true)), FindEdge(3, true, true), FindEdge(3, false, true) };
                double[] edgesDown = { widths.Average(width => FindEdge(width, true, false)), widths.Average(width => FindEdge(width, false, false)) };
                Assert.That(edges, Is.EqualTo(across).Within(variation), "across the page");
                Assert.That(edgesDown, Is.EqualTo(down).Within(variation + 0.5 / model.StripsOfRow), "down the page, to the nearest strip");
                Assert.That((FindEdge(1, false, true), FindEdge(2, false, true) < 0.75, FindEdge(1, false, false) >= 0.25, FindEdge(2, false, false) < 0.75), Is.EqualTo((0.5, true, true, true)));
                Assert.That(FindCoverage(40, 40, (x, y) => x % 4 == 1 && y % 4 == 1), Is.InRange(0.045, 0.11), "a field of dots");

                // How far the edges of a line or of a gap move, with 10 device pixels of paper or of ink on each side of it.
                double FindEdge(int width, bool isLine, bool isAcross)
                {
                    int count = 20 + width;
                    double covered = count * (isAcross ? FindCoverage(count, 5, (x, y) => (x >= 10 && x < 10 + width) == isLine) : FindCoverage(1, count, (x, y) => (y >= 10 && y < 10 + width) == isLine));
                    return (covered - (isLine ? width : 20)) / 2;
                }

                // The part of the paper that ink covers, by the device pixels that have ink. The ink goes on beside them.
                double FindCoverage(int pixels, int rows, Func<int, int, bool> isInked)
                {
                    const int beside = 4;
                    int width = (pixels + 2 * beside) * samplesOfPixel;
                    byte[][] bits = Enumerable.Range(-beside, rows + 2 * beside).Select(row => {
                        byte[] bitsOfRow = new byte[(width + 7) / 8];
                        for (int x = 0; x < width; ++x) {
                            if (isInked((x / samplesOfPixel - beside + pixels) % pixels, (row + rows) % rows))
                                bitsOfRow[x / 8] |= (byte)(0x80 >> (x % 8));
                        }
                        return bitsOfRow;
                    }).ToArray();
                    CoveredPaper paper = new CoveredPaper(model, width, row => (row >= 0 && row < bits.Length) ? bits[row] : null);
                    int covered = 0;
                    for (int row = beside; row < beside + rows; ++row)
                        covered += paper.Cover(row)?.Skip(beside * samplesOfPixel).Take(pixels * samplesOfPixel).Sum(BitOperations.PopCount) ?? 0;
                    return (double)covered / (pixels * samplesOfPixel * model.CellsOfSample * rows * model.StripsOfRow);
                }
            }
        }
    }
}
