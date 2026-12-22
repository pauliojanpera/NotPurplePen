using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace PurplePen
{
    using PurplePen.MapModel;

    // The last choices of the print and export dialog, which the user settings keep: the choices of the contents, and the uses of
    // the routes with their settings. The courses belong to an event, so the memory does not have them.
    public sealed class PrintAndExportMemory
    {
        // A use of a route for a content.
        public sealed class RouteUse
        {
            public PrintContent Content { get; set; }
            public string Destination { get; set; }
            public string Route { get; set; }
            public RouteSettings Settings { get; set; }

            // Is this a use of a route?
            // route: the route.
            public bool IsOf(PrintRoute route)
            {
                return route.IsNamed(Content, Destination, Route);
            }
        }

        // The values of enumerations and the formats of the map files are identifiers in JSON, and a setting that a route does not
        // take is left out.
        private static readonly JsonSerializerOptions jsonOptions = new JsonSerializerOptions {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.KebabCaseLower), new PaperConverter(), new MapFileFormatConverter() },
        };

        public ContentSettings ContentSettings { get; set; } = new ContentSettings();

        // The last use of each route for each content, the latest first.
        public List<RouteUse> Uses { get; set; } = new List<RouteUse>();

        // Read the memory from user settings. Settings without a memory, or with one that cannot be read, give an empty one.
        // userSettings: the user settings.
        public static PrintAndExportMemory ReadFrom(UserSettings userSettings)
        {
            try {
                return userSettings.PrintAndExport.Deserialize<PrintAndExportMemory>(jsonOptions) ?? new PrintAndExportMemory();
            }
            catch (JsonException) {
                return new PrintAndExportMemory();
            }
        }

        // Write the memory into user settings.
        // userSettings: the user settings.
        public void WriteTo(UserSettings userSettings)
        {
            userSettings.PrintAndExport = JsonSerializer.SerializeToNode(this, jsonOptions);
        }

        // Remember the choices of a request. The numbers of copies and the name of the file are not remembered: the dialog begins
        // with one copy, and the name belongs to the event.
        // request: the request.
        public void Remember(PrintAndExportRequest request)
        {
            ContentSettings = request.ContentSettings.Clone();
            ContentSettings.PunchCardCopies = 1;

            RouteUse use = new RouteUse { Content = request.Content, Destination = request.Destination, Route = request.Route, Settings = request.RouteSettings.Clone() };
            use.Settings.Copies = null;
            use.Settings.FileName = null;
            Uses.RemoveAll(other => other.Content == use.Content && other.Destination == use.Destination && other.Route == use.Route);
            Uses.Insert(0, use);
        }

        // The route that was used last among some routes, or null when none of them was used.
        // routes: the routes.
        public PrintRoute FindLastUsed(IReadOnlyCollection<PrintRoute> routes)
        {
            return Uses.Select(use => routes.FirstOrDefault(use.IsOf)).FirstOrDefault(route => route != null);
        }

        // The settings of the last use of a route, or null when it was not used.
        // route: the route.
        public RouteSettings FindSettings(PrintRoute route)
        {
            return Uses.FirstOrDefault(use => use.IsOf(route))?.Settings;
        }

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
                writer.WriteStringValue(program + "-" + value.version.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
        }
    }
}
