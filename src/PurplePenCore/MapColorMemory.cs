using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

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
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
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
                if (FilePath != null && File.Exists(FilePath)) {
                    List<PaletteContent> contents = JsonSerializer.Deserialize<List<PaletteContent>>(File.ReadAllText(FilePath), jsonOptions);
                    return new MapColorMemory(contents.Select(content => new Palette(content)));
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException || e is InvalidDataException || e is ArgumentException || e is NullReferenceException) {
            }
            return new MapColorMemory(Enumerable.Empty<Palette>());
        }

        // Write the memory into its file.
        public void Write()
        {
            if (FilePath == null)
                return;
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            File.WriteAllText(FilePath, JsonSerializer.Serialize(palettes.Select(palette => palette.ToContent()), jsonOptions));
        }

        // The answer of a palette color with a name and an OCAD id in the palette that was identified last and has it, or null.
        // key: the name and the OCAD id.
        public MapColorAnswer FindAnswer(PaletteColorKey key)
        {
            return palettes.Select(palette => palette.Answers.GetAnswer(key)).FirstOrDefault(answer => answer != null);
        }

        // The answers of a palette whose names, OCAD ids and color values are the same as those of a map, or none.
        // colors: the palette colors of the map.
        public MapColorIdentification GetAnswersOfPalette(IEnumerable<SymColor> colors)
        {
            Palette map = new Palette(colors, MapColorIdentification.None);
            return palettes.Find(palette => palette.HasSameColorsAs(map))?.Answers ?? MapColorIdentification.None;
        }

        // Keep the answers of the palette of a map in place of the answers that the same palette had.
        // colors: the palette colors of the map.
        // identification: the answers, of which the palette gets those of its colors.
        public void Remember(IEnumerable<SymColor> colors, MapColorIdentification identification)
        {
            Palette map = new Palette(colors, identification);
            palettes.RemoveAll(palette => palette.HasSameColorsAs(map));
            if (!map.Answers.IsEmpty)
                palettes.Insert(0, map);
        }

        // The palette of a map: its colors by their names, OCAD ids and CMYK values, and their answers.
        private sealed class Palette
        {
            private readonly List<(PaletteColorKey Key, string Cmyk)> colors;

            public Palette(IEnumerable<SymColor> colors, MapColorIdentification identification)
            {
                this.colors = colors.Select(color => (PaletteColorKey.Of(color), string.Join(' ', new float[] { color.CmykColor.Cyan, color.CmykColor.Magenta, color.CmykColor.Yellow, color.CmykColor.Black }.Select(System.Xml.XmlConvert.ToString))))
                    .OrderBy(color => color.Item1.OcadId).ThenBy(color => color.Item1.Name, StringComparer.Ordinal).ThenBy(color => color.Item2, StringComparer.Ordinal).ToList();
                Answers = new MapColorIdentification(this.colors.Select(color => color.Key).Distinct().Select(key => KeyValuePair.Create(key, identification.GetAnswer(key))).Where(answer => answer.Value != null));
            }

            public Palette(PaletteContent content)
            {
                colors = content.Colors.Select(color => (new PaletteColorKey(color.Name, color.OcadId), color.Cmyk)).ToList();
                Answers = new MapColorIdentification(content.Colors.Where(color => color.IofColor != null || color.OwnColor == true).DistinctBy(color => new PaletteColorKey(color.Name, color.OcadId))
                    .Select(color => KeyValuePair.Create(new PaletteColorKey(color.Name, color.OcadId), (color.OwnColor == true) ? MapColorAnswer.OwnColor
                        : new MapColorAnswer(IofColor.FromName(color.IofColor) ?? throw new InvalidDataException(string.Format("'{0}' is no IOF color.", color.IofColor))))));
            }

            public MapColorIdentification Answers { get; }

            public bool HasSameColorsAs(Palette other)
            {
                return colors.SequenceEqual(other.colors);
            }

            public PaletteContent ToContent()
            {
                return new PaletteContent {
                    Colors = colors.Select(color => {
                        MapColorAnswer answer = Answers.GetAnswer(color.Key);
                        return new ColorContent { Name = color.Key.Name, OcadId = color.Key.OcadId, Cmyk = color.Cmyk, IofColor = answer?.IofColor?.Name, OwnColor = (answer != null && answer.IsOwnColor) ? true : null };
                    }).ToList()
                };
            }
        }

        // A palette in the file of the memory.
        private sealed class PaletteContent
        {
            public List<ColorContent> Colors { get; set; }
        }

        // A palette color in the file of the memory: its name, its OCAD id, its CMYK value, and its answer, the name of an IOF
        // color (IofColor.Name) or whether it is an own color.
        private sealed class ColorContent
        {
            public string Name { get; set; }
            public short OcadId { get; set; }
            public string Cmyk { get; set; }
            public string IofColor { get; set; }
            public bool? OwnColor { get; set; }
        }
    }
}
