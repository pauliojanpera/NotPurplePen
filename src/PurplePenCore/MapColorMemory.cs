using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml;

using PurplePen.MapModel;

namespace PurplePen
{
    // The answers that the user has confirmed, in each palette that they have identified. They are in a file beside that of
    // the user settings, so that the palette of a map is identified once, also for the events to come.
    public sealed class MapColorMemory
    {
        private const string FileName = "MapColorIdentifications.json";

        private static readonly JsonSerializerOptions jsonOptions = new JsonSerializerOptions {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            WriteIndented = true
        };

        // The palettes, the one identified last first.
        private readonly List<Palette> palettes;

        private MapColorMemory(IEnumerable<Palette> palettes)
        {
            this.palettes = palettes.ToList();
        }

        // The file of the memory, or null when the user settings have no file.
        private static string FilePath
        {
            get { return (UserSettings.SettingsPath != null) ? Path.Combine(Path.GetDirectoryName(UserSettings.SettingsPath), FileName) : null; }
        }

        // Read the memory. It is empty when its file does not exist or cannot be read.
        public static MapColorMemory Read()
        {
            try {
                if (File.Exists(FilePath))
                    return new MapColorMemory((JsonSerializer.Deserialize<List<PaletteContent>>(File.ReadAllText(FilePath), jsonOptions) ?? new List<PaletteContent>()).Select(content => new Palette(content)));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException || e is InvalidDataException) {
            }
            return new MapColorMemory(Enumerable.Empty<Palette>());
        }

        // Write the memory into its file. A memory that cannot be written is lost, and the event keeps its answers.
        public void Write()
        {
            if (FilePath == null)
                return;

            try {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllText(FilePath, JsonSerializer.Serialize(palettes.Select(palette => palette.ToContent()), jsonOptions));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) {
            }
        }

        // The answer of a palette color with a name and an OCAD id in the palette that was identified last and has it, or null.
        // key: the name and the OCAD id.
        public MapColorAnswer FindAnswer(PaletteColorKey key)
        {
            return palettes.Select(palette => palette.Answers.GetAnswer(key)).FirstOrDefault(answer => answer != null);
        }

        // Add to an identification the answers of the palettes of maps, where it has no answer. The answers of a palette are
        // those of a palette in the memory with the same names, OCAD ids and color values.
        // identification: the identification.
        // maps: the maps.
        public MapColorIdentification Complete(MapColorIdentification identification, IEnumerable<Map> maps)
        {
            return new MapColorIdentification(identification.Answers.Concat(maps.Select(map => new Palette(map, MapColorIdentification.None))
                .SelectMany(paletteOfMap => palettes.Find(paletteOfMap.HasSameColorsAs)?.Answers.Answers ?? MapColorIdentification.None.Answers)
                .Where(answer => identification.GetAnswer(answer.Key) == null).DistinctBy(answer => answer.Key)));
        }

        // Keep the answers of the palettes of maps in place of the answers that the same palettes had.
        // maps: the maps.
        // identification: the answers, of which each palette gets those of its colors.
        public void Remember(IEnumerable<Map> maps, MapColorIdentification identification)
        {
            foreach (Palette palette in maps.Select(map => new Palette(map, identification))) {
                palettes.RemoveAll(palette.HasSameColorsAs);
                if (!palette.Answers.IsEmpty)
                    palettes.Insert(0, palette);
            }
        }

        // The palette of a map: its colors by their names, OCAD ids and color values, and their answers.
        private sealed class Palette
        {
            private readonly List<(PaletteColorKey Key, string ColorValue)> colors;

            // Make the palette of a map.
            // map: the map.
            // identification: the answers, of which the palette gets those of its colors.
            public Palette(Map map, MapColorIdentification identification)
            {
                using (map.Read())
                    colors = map.AllColors.Select(color => (PaletteColorKey.Of(color), FormatColorValue(color))).OrderBy(color => color.Item1.OcadId)
                        .ThenBy(color => color.Item1.Name, StringComparer.Ordinal).ThenBy(color => color.Item2, StringComparer.Ordinal).ToList();
                Answers = new MapColorIdentification(colors.Select(color => color.Key).Distinct().Where(key => identification.GetAnswer(key) != null)
                    .Select(key => KeyValuePair.Create(key, identification.GetAnswer(key))));
            }

            // Make a palette from its content in the file of the memory.
            public Palette(PaletteContent content)
            {
                if (content?.Colors == null || content.Colors.Contains(null))
                    throw new InvalidDataException("A palette has its colors.");

                colors = content.Colors.Select(color => (color.Key, color.ColorValue)).ToList();
                Answers = new MapColorIdentification(content.Colors.Where(color => color.HasAnswer).DistinctBy(color => color.Key)
                    .Select(color => KeyValuePair.Create(color.Key, color.ReadAnswer())));
            }

            public MapColorIdentification Answers { get; }

            public bool HasSameColorsAs(Palette other)
            {
                return colors.SequenceEqual(other.colors);
            }

            public PaletteContent ToContent()
            {
                return new PaletteContent { Colors = colors.Select(color => new ColorContent(color.Key, color.ColorValue, Answers.GetAnswer(color.Key))).ToList() };
            }

            // The values that the map gives a palette color: its CMYK value, and its RGB value when the map gives one.
            private static string FormatColorValue(SymColor color)
            {
                string cmyk = FormatNumbers(color.CmykColor.Cyan, color.CmykColor.Magenta, color.CmykColor.Yellow, color.CmykColor.Black);
                Ink inkOfDisplay = color.GetInk(ColoringTechnique.Display);
                return (inkOfDisplay != null) ? cmyk + " rgb " + FormatNumbers(Colorant.DisplayColorants.Select(inkOfDisplay.ShareOf).ToArray()) : cmyk;
            }

            private static string FormatNumbers(params float[] numbers)
            {
                return string.Join(" ", numbers.Select(XmlConvert.ToString));
            }
        }

        // A palette in the file of the memory.
        private sealed class PaletteContent
        {
            public List<ColorContent> Colors { get; set; }
        }

        // A palette color in the file of the memory: its name, its OCAD id, its color value, and its answer, the name of an IOF
        // color (IofColor.Name), or whether it is an own color, with the shade of the own color (MapColorAnswer.OwnShadeText).
        private sealed class ColorContent
        {
            public ColorContent()
            {
            }

            public ColorContent(PaletteColorKey key, string colorValue, MapColorAnswer answer)
            {
                Name = key.Name;
                OcadId = key.OcadId;
                ColorValue = colorValue;
                IofColor = answer?.IofColor?.Name;
                OwnColor = (answer != null && answer.IsOwnColor) ? true : null;
                OwnShade = answer?.OwnShadeText;
            }

            public string Name { get; set; }
            public short OcadId { get; set; }
            public string ColorValue { get; set; }
            public string IofColor { get; set; }
            public bool? OwnColor { get; set; }
            public string OwnShade { get; set; }

            [JsonIgnore]
            public PaletteColorKey Key
            {
                get { return new PaletteColorKey(Name, OcadId); }
            }

            [JsonIgnore]
            public bool HasAnswer
            {
                get { return IofColor != null || OwnColor == true; }
            }

            public MapColorAnswer ReadAnswer()
            {
                if (OwnColor == true)
                    return MapColorAnswer.TryReadOwnColor(OwnShade, out MapColorAnswer ownColor) ? ownColor : throw new InvalidDataException(string.Format("'{0}' is no RGB value.", OwnShade));
                return new MapColorAnswer(MapModel.IofColor.FromName(IofColor) ?? throw new InvalidDataException(string.Format("'{0}' is no IOF color.", IofColor)));
            }
        }
    }
}
