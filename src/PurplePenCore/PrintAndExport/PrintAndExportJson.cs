using System;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PurplePen
{
    using PurplePen.MapModel;

    // How the user settings keep the recipes and the last choices of the prints and the exports. The values of enumerations and the formats
    // of the map files are identifiers, and a setting that a route does not take is left out.
    internal static class PrintAndExportJson
    {
        public static JsonSerializerOptions Options { get; } = new JsonSerializerOptions {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.KebabCaseLower), new PaperConverter(), new MapFileFormatConverter(), new DepthReductionMethodsConverter() },
        };

        // Paper and margins as an object with the name of the paper and the lengths in hundredths of an inch.
        private sealed class PaperConverter : JsonConverter<PrintingPaperSizeWithMargins>
        {
            private sealed record Paper(string Name, float Width, float Height, float Left, float Top, float Right, float Bottom);

            public override PrintingPaperSizeWithMargins Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                Paper paper = JsonSerializer.Deserialize<Paper>(ref reader, options);
                return new PrintingPaperSizeWithMargins(new PrintingPaperSize(paper.Name, paper.Width, paper.Height),
                                                        new PrintingMarginSize(paper.Left, paper.Top, paper.Right, paper.Bottom));
            }

            public override void Write(Utf8JsonWriter writer, PrintingPaperSizeWithMargins value, JsonSerializerOptions options)
            {
                PrintingPaperSize size = value.PaperSize;
                PrintingMarginSize margins = value.MarginSize;
                JsonSerializer.Serialize(writer, new Paper(size.Name, size.SizeInHundreths.Width, size.SizeInHundreths.Height, margins.LeftInHundreths,
                                                           margins.TopInHundreths, margins.RightInHundreths, margins.BottomInHundreths), options);
            }
        }

        // The format of a map file as an identifier: the program or the extension, and the version of the format, as in "ocad-12" and
        // "omap-9".
        private sealed class MapFileFormatConverter : JsonConverter<MapFileFormat>
        {
            public override MapFileFormat Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                string[] parts = reader.GetString().Split('-');
                if (parts.Length != 2 || !int.TryParse(parts[1], out int version))
                    throw new JsonException();
                return parts[0] switch {
                    "ocad" => new MapFileFormat(MapFileFormatKind.OCAD, version),
                    "omap" => new MapFileFormat(MapFileFormatKind.OpenMapper, OpenMapperSubKind.OMap, version),
                    "xmap" => new MapFileFormat(MapFileFormatKind.OpenMapper, OpenMapperSubKind.XMap, version),
                    _ => throw new JsonException(),
                };
            }

            public override void Write(Utf8JsonWriter writer, MapFileFormat value, JsonSerializerOptions options)
            {
                string program = (value.kind == MapFileFormatKind.OCAD) ? "ocad" : (value.subKind == OpenMapperSubKind.XMap) ? "xmap" : "omap";
                writer.WriteStringValue(program + "-" + value.version.ToString(CultureInfo.InvariantCulture));
            }
        }
    }

    // A target device as its identifier or its file. An empty text is the printer of the print queue, which was the default device of the
    // versions that wrote it.
    internal sealed class TargetDeviceConverter : JsonConverter<string>
    {
        public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            string device = reader.GetString();
            return (device == "") ? DeviceProfiles.BrotherMfcL9550CdwId : device;
        }

        public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
        {
            writer.WriteStringValue(value);
        }
    }
}
