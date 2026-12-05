using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using NUnit.Framework;
using PurplePen.Graphics2D;
using PurplePen.MapModel;

namespace Map_Skia.Tests
{
    // The structure of the palette stack (ticket 037), checked without a drawing: the entries of the stack of a map with its
    // templates, the templates that are maps as blocks below and above the palette colors of their maps, the parts that
    // split a map at a palette color, the order in which pass 2 writes the transparency groups of the maps of a stack,
    // with the settings of each map, and the depth of the templates. Each test makes its maps; the templates are maps and
    // images that a file loader of the test gives.
    [TestFixture]
    public class PaletteStackOrderTests
    {
        [Test]
        public void TemplatesThatAreMapsAreBlocksBelowAndAboveThePaletteColorsOfTheirMap()
        {
            // The map draws, from the bottom up, the map below.ocd, the image photo.png, its own palette colors and the map
            // above.ocd. The map below.ocd draws the map nested.ocd above its palette colors.
            TemplateFiles files = new TemplateFiles();
            files.AddMap("nested.ocd", "Nested");
            files.AddMap("below.ocd", "Below", new TemplateOfTest("nested.ocd", true));
            files.AddMap("above.ocd", "Above");
            files.AddImage("photo.png");
            Map map = files.CreateMap("Main", new TemplateOfTest("above.ocd", true), new TemplateOfTest("photo.png", false),
                                      new TemplateOfTest("below.ocd", false));

            PaletteStackMap main = new PaletteStackMap(map, new PaletteStackMapSettings(0.5F, true, OverprintMode.Darken));
            PaletteStack stack;
            using (map.Read()) {
                PaletteStack.Builder builder = new PaletteStack.Builder();
                PaletteStackSlice part = builder.AddPart(main, true, map.AllColors, true);
                stack = builder.ToStack();
                Assert.AreEqual(stack.All, part, "the slice of the part");
            }

            CollectionAssert.AreEqual(new string[] {
                "image below.ocd", "color Below 1", "color Below 2", "layout below.ocd",
                "image nested.ocd", "color Nested 1", "color Nested 2", "layout nested.ocd",
                "template photo.png",
                "image main", "color Main 1", "color Main 2", "layout main",
                "image above.ocd", "color Above 1", "color Above 2", "layout above.ocd",
            }, stack.Entries.Select(Describe), "the entries of the stack, from the bottom up");

            // A template that is a map is a map of the stack of its own, which knows the map whose template it is and is
            // drawn with its settings. A template that is an image is an entry of its map, beside the stack.
            PaletteStackMap below = stack.Entries[0].Map, nested = stack.Entries[4].Map, above = stack.Entries[13].Map;
            Assert.AreSame(main, below.TemplateOf, "below.ocd is a template of the map");
            Assert.AreSame(below, nested.TemplateOf, "nested.ocd is a template of below.ocd");
            Assert.AreSame(main, above.TemplateOf, "above.ocd is a template of the map");
            Assert.IsNull(main.TemplateOf, "the map is no template");
            Assert.AreSame(main.Settings, nested.Settings, "the settings of a template");
            Assert.AreSame(main, stack.Entries[8].Map, "the map whose template the image is");
            foreach (PaletteStackEntry entry in stack.Entries.Where(entry => entry.Kind == PaletteStackEntryKind.PaletteColor))
                Assert.AreSame(entry.Map.Map, entry.Color.ContainingMap, "the map of {0}", entry);
        }

        [Test]
        public void PartsSplitAMapAtAPaletteColor()
        {
            // A map with a template below its palette colors and a template above them, split after its second palette
            // color, as the place of a course splits the background map.
            TemplateFiles files = new TemplateFiles();
            files.AddMap("below.ocd", "Below");
            files.AddMap("above.ocd", "Above");
            Map map = files.CreateMap("Main", 4, new TemplateOfTest("above.ocd", true), new TemplateOfTest("below.ocd", false));

            PaletteStackMap main = new PaletteStackMap(map, PaletteStackMapSettings.Unchanged);
            PaletteStack stack;
            PaletteStackSlice lower, upper;
            using (map.Read()) {
                List<SymColor> colors = map.AllColors.ToList();
                PaletteStack.Builder builder = new PaletteStack.Builder();
                lower = builder.AddPart(main, true, colors.Take(2), false);
                upper = builder.AddPart(main, false, colors.Skip(2), true);
                stack = builder.ToStack();
            }

            // The lower part holds the bottom of the map, and the upper part its top.
            CollectionAssert.AreEqual(new string[] {
                "image below.ocd", "color Below 1", "color Below 2", "layout below.ocd", "image main", "color Main 1", "color Main 2",
            }, stack.EntriesOf(lower).Select(Describe), "the lower part");
            CollectionAssert.AreEqual(new string[] {
                "color Main 3", "color Main 4", "layout main", "image above.ocd", "color Above 1", "color Above 2", "layout above.ocd",
            }, stack.EntriesOf(upper).Select(Describe), "the upper part");
            Assert.AreEqual(lower.End, upper.Begin, "the parts are consecutive");
            Assert.AreEqual(stack.All, new PaletteStackSlice(lower.Begin, upper.End), "the parts are the whole stack");
        }

        [Test]
        public void Pass2WritesTheTransparencyGroupsInTheOrderOfTheStackWithTheSettingsOfTheirMaps()
        {
            // Two maps, each with an overprint color: the map A without settings of its own, and the map B with an
            // intensity, its antialiasing and the overprint mode Darken. The stack places B between two parts of A.
            Map mapA = CreateMapWithOverprintColor("A");
            Map mapB = CreateMapWithOverprintColor("B");
            PaletteStackMap a = new PaletteStackMap(mapA, PaletteStackMapSettings.Unchanged);
            PaletteStackMap b = new PaletteStackMap(mapB, new PaletteStackMapSettings(0.5F, true, OverprintMode.Darken));
            PaletteStack stack;
            PaletteStack.Builder builder = new PaletteStack.Builder();
            using (mapA.Read()) {
                List<SymColor> colors = mapA.AllColors.ToList();
                builder.AddPart(a, true, colors.Take(1), false);
                using (mapB.Read())
                    builder.AddPart(b, true, mapB.AllColors, true);
                builder.AddPart(a, false, colors.Skip(1), true);
                stack = builder.ToStack();
            }

            RecordingEncoding encoding = new RecordingEncoding();
            PaletteStackTests.IEncodingTarget target = PaletteStackTests.CountingTarget.Create(encoding);
            RenderOptions options = new RenderOptions() { minResolution = 0.1F, renderTemplates = RenderTemplateOption.MapAndTemplates, overprintMode = OverprintMode.None };
            using (mapA.Read())
            using (mapB.Read())
                stack.Draw(target, stack.All, RectangleF.FromLTRB(-10, -10, 10, 10), options, null);

            // Pass 2 writes a transparency group of each palette color in the order of the stack, and the overprint mode
            // of the map of each gives its blend mode.
            CollectionAssert.AreEqual(new string[] { "A 1", "B 1", "B 2", "A 2" }, encoding.Groups.Select(group => group.Color.Name), "the groups");
            CollectionAssert.AreEqual(new ColorBlendMode[] { ColorBlendMode.Normal, ColorBlendMode.Normal, ColorBlendMode.Darken, ColorBlendMode.Normal },
                                      encoding.Groups.Select(group => group.BlendMode), "the blend modes");

            // The graphics target has the intensity and the antialiasing of B while the drawing draws B, and its own
            // otherwise.
            CollectionAssert.AreEqual(new string[] { "get_Intensity", "set_Intensity", "PushAntiAliasing", "PopAntiAliasing", "set_Intensity" },
                                      ((PaletteStackTests.CountingTarget)(object)target).Calls, "the calls of the graphics target");
        }

        [Test]
        public void TemplateThatHasItselfAsATemplateStopsAtTheDepthOfTheTemplates()
        {
            // The map self.ocd has itself as a template below its palette colors, as the drawing of a map limits.
            TemplateFiles files = new TemplateFiles();
            files.AddMap("self.ocd", "Self", new TemplateOfTest("self.ocd", false));
            Map map = files.CreateMap("Main", new TemplateOfTest("self.ocd", false));

            PaletteStack stack;
            using (map.Read()) {
                PaletteStack.Builder builder = new PaletteStack.Builder();
                builder.AddPart(new PaletteStackMap(map, PaletteStackMapSettings.Unchanged), true, map.AllColors, true);
                stack = builder.ToStack();
            }

            // The templates that are maps are blocks to the depth of 16 maps, each a template of the one before, and the
            // template of the last is an entry that draws nothing, first in the stack.
            List<PaletteStackMap> templateMaps = stack.Entries.Select(entry => entry.Map).Where(stackMap => stackMap.TemplateOf != null).Distinct().ToList();
            Assert.AreEqual(16, templateMaps.Count, "the templates that are maps");
            for (int i = 1; i < templateMaps.Count; ++i)
                Assert.AreSame(templateMaps[i], templateMaps[i - 1].TemplateOf, "the template at the depth {0}", i + 1);
            PaletteStackEntry deepest = stack.Entries[0];
            Assert.AreEqual(PaletteStackEntryKind.Template, deepest.Kind, "the template past the depth");
            Assert.AreEqual("self.ocd", deepest.TemplateLabel);
            Assert.AreSame(templateMaps[0], deepest.Map, "the map whose template it is");
            Assert.AreEqual(1, stack.Entries.Count(entry => entry.Kind == PaletteStackEntryKind.Template), "entries of templates");
        }

        [Test]
        public void TemplatesAreLabeledWithTheNamesOfTheirFilesWithoutTheirFolders()
        {
            // A map file made on Windows names its templates with Windows paths, whose backslashes separate no folders on
            // the other platforms, and a map file made on another platform names them with slashes. On each platform, the
            // label of a template is the name of its file without its folders, as the record of the template gives it.
            TemplateFiles files = new TemplateFiles();
            files.AddMap(@"C:\Users\Someone\Maps\below.ocd", "Below");
            files.AddImage(@"C:\Users\Someone\Maps\photo.png");
            files.AddMap("/home/someone/maps/above.ocd", "Above");
            Map map = files.CreateMap("Main", new TemplateOfTest("/home/someone/maps/above.ocd", true),
                                      new TemplateOfTest(@"C:\Users\Someone\Maps\photo.png", false),
                                      new TemplateOfTest(@"C:\Users\Someone\Maps\below.ocd", false));

            PaletteStack stack;
            using (map.Read()) {
                PaletteStack.Builder builder = new PaletteStack.Builder();
                builder.AddPart(new PaletteStackMap(map, PaletteStackMapSettings.Unchanged), true, map.AllColors, true);
                stack = builder.ToStack();
            }

            CollectionAssert.AreEqual(new string[] {
                "image below.ocd", "color Below 1", "color Below 2", "layout below.ocd",
                "template photo.png",
                "image main", "color Main 1", "color Main 2", "layout main",
                "image above.ocd", "color Above 1", "color Above 2", "layout above.ocd",
            }, stack.Entries.Select(Describe), "the entries of the stack, from the bottom up");
        }

        [Test]
        public void PartHoldsOnlyPaletteColorsOfItsMap()
        {
            Map mapA = CreateMapWithOverprintColor("A");
            Map mapB = CreateMapWithOverprintColor("B");
            using (mapA.Read())
            using (mapB.Read()) {
                PaletteStack.Builder builder = new PaletteStack.Builder();
                Assert.Throws<ArgumentException>(() => builder.AddPart(new PaletteStackMap(mapA, PaletteStackMapSettings.Unchanged), true, mapB.AllColors, true));
            }
        }

        // Describe an entry of a stack by its kind and its palette color or its file, or the file of its map: "main" for the
        // map that is no template.
        // entry: the entry.
        static string Describe(PaletteStackEntry entry)
        {
            string map = entry.Map.Label ?? "main";
            switch (entry.Kind) {
                case PaletteStackEntryKind.PaletteColor:
                    return "color " + entry.Color.Name;
                case PaletteStackEntryKind.ImageLayer:
                    return "image " + map;
                case PaletteStackEntryKind.LayoutLayer:
                    return "layout " + map;
                default:
                    return "template " + entry.TemplateLabel;
            }
        }

        // A map with two palette colors, "<name> 1" and the overprint color "<name> 2".
        // name: the name of the map.
        static Map CreateMapWithOverprintColor(string name)
        {
            Map map = new Map(new Skia_TextMetrics(), null);
            using (map.Write()) {
                map.AddColor(name + " 1", 1, 0, 0, 0, 1, false);
                map.AddColor(name + " 2", 2, 1, 0, 0, 0, true);
            }
            return map;
        }

        // A template of a map of a test: the name of its file, and whether the map draws it above its palette colors.
        sealed class TemplateOfTest
        {
            public readonly string File;
            public readonly bool Above;

            public TemplateOfTest(string file, bool above)
            {
                File = file;
                Above = above;
            }
        }

        // The files of the templates of a test, which the maps of the test load: maps, each made anew when it is loaded as
        // a file is read again, and images, which load as no bitmap.
        sealed class TemplateFiles : IFileLoader
        {
            private readonly Dictionary<string, Func<Map>> maps = new Dictionary<string, Func<Map>>();
            private readonly HashSet<string> images = new HashSet<string>();

            // Add a map with two palette colors, "<name> 1" and "<name> 2", and templates.
            // file: the name of its file.
            // name: the name of the map.
            // templates: its templates, from the top down.
            public void AddMap(string file, string name, params TemplateOfTest[] templates)
            {
                maps[file] = () => CreateMap(name, templates);
            }

            // Add an image.
            // file: the name of its file.
            public void AddImage(string file)
            {
                images.Add(file);
            }

            // Make a map with two palette colors, "<name> 1" and "<name> 2", whose templates this file loader loads.
            // name: the name of the map.
            // templates: its templates, from the top down.
            public Map CreateMap(string name, params TemplateOfTest[] templates)
            {
                return CreateMap(name, 2, templates);
            }

            // Make a map with palette colors "<name> 1" to "<name> <count>", whose templates this file loader loads.
            // name: the name of the map.
            // count: the number of the palette colors.
            // templates: its templates, from the top down.
            public Map CreateMap(string name, int count, params TemplateOfTest[] templates)
            {
                Map map = new Map(new Skia_TextMetrics(), this);
                using (map.Write()) {
                    for (int i = 1; i <= count; ++i)
                        map.AddColor(name + " " + i, (short)i, 0, 0, 0, 1, false);
                    if (templates.Length > 0) {
                        map.Templates = templates.Select(template => new TemplateInfo(template.File, new PointF(), 96, 0, 1, 1, 0, true, null, template.Above))
                                                 .ToList();
                    }
                }
                return map;
            }

            public FileKind CheckFileKind(string path)
            {
                if (maps.ContainsKey(path))
                    return FileKind.OcadFile;
                return images.Contains(path) ? FileKind.OtherFile : FileKind.DoesntExist;
            }

            public IGraphicsBitmap LoadBitmap(string path, bool isTemplate)
            {
                return null;
            }

            public IGraphicsBitmap LoadBitmapFromData(byte[] data)
            {
                return null;
            }

            public Map LoadMap(string path, Map referencingMap)
            {
                return maps[path]();
            }

            public string SearchForFile(string path)
            {
                return path;
            }
        }

        // An encoding that keeps the transparency groups that it gets.
        sealed class RecordingEncoding : IPaletteStackEncoding
        {
            public readonly List<TransparencyGroup> Groups = new List<TransparencyGroup>();

            // Keep a transparency group, and read its palette color coverages, which pass 2 gives as they are read.
            // group: the transparency group.
            public void WriteTransparencyGroup(TransparencyGroup group)
            {
                Groups.Add(group);
                group.SymbolCoverages.ToList();
            }
        }
    }
}
