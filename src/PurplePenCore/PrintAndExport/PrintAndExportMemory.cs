using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PurplePen
{
    // The last choices of the user, which the user settings keep and a new recipe suggests: the choices of the contents, and the settings
    // of each route. The courses belong to an event, so the memory does not have them.
    public sealed class PrintAndExportMemory
    {
        // The last use of a route, by a content, a connection and a format, as in a request. One in the user settings always tells its connection.
        public sealed class LastUse
        {
            public PrintContent Content { get; set; }
            [JsonRequired]
            public DeviceConnection Connection { get; set; }
            public PrintFormat Format { get; set; }
            public RouteSettings Settings { get; set; }

            internal bool IsOf(PrintRoute route)
            {
                return PrintRoute.Find(Content, Connection, Format) == route;
            }
        }

        // The formats of images that have their settings together. What the user selects for one of them, for example the resolution, is for all.
        private static readonly PrintFormat[] formatsOfImages = { PrintFormat.Png, PrintFormat.Jpeg, PrintFormat.Gif };

        public ContentSettings ContentSettings { get; set; } = new ContentSettings();

        // The last use of each route, the latest first.
        public List<LastUse> Uses { get; set; } = new List<LastUse>();

        // Read the memory from user settings. Settings without a memory, or with one that cannot be read, give an empty one.
        // userSettings: the user settings.
        public static PrintAndExportMemory ReadFrom(UserSettings userSettings)
        {
            try {
                return userSettings.PrintAndExportMemory.Deserialize<PrintAndExportMemory>(PrintAndExportJson.Options) ?? new PrintAndExportMemory();
            }
            catch (JsonException) {
                return new PrintAndExportMemory();
            }
        }

        // Write the memory into user settings.
        // userSettings: the user settings.
        public void WriteTo(UserSettings userSettings)
        {
            userSettings.PrintAndExportMemory = JsonSerializer.SerializeToNode(this, PrintAndExportJson.Options);
        }

        // Remember the choices of a request. The numbers of copies and the name of the file are not remembered: a new recipe begins with
        // one copy, and the name belongs to the event.
        // request: the request.
        public void Remember(PrintAndExportRequest request)
        {
            ContentSettings = request.ContentSettings.Clone();
            ContentSettings.PunchCardCopies = 1;

            RouteSettings settings = request.RouteSettings.Clone();
            settings.Copies = null;
            settings.FileName = null;
            PrintRoute route = PrintRoute.Find(request.Content, request.Connection, request.Format);
            Uses.RemoveAll(use => use.IsOf(route));
            Uses.Insert(0, new LastUse { Content = request.Content, Connection = request.Connection, Format = request.Format, Settings = settings });
        }

        // The route that was used last among some routes, or null when none of them was used.
        // routes: the routes.
        public PrintRoute FindLastUsed(IReadOnlyCollection<PrintRoute> routes)
        {
            return Uses.Select(use => routes.FirstOrDefault(use.IsOf)).FirstOrDefault(route => route != null);
        }

        // The settings of the last use of a route, or null when it was not used. The images have those of the last use of any of their formats,
        // and from their own last use what that format does not take, as the quality of JPEG.
        // route: the route.
        public RouteSettings FindSettings(PrintRoute route)
        {
            RouteSettings FindLast(params PrintFormat[] formats) => Uses.FirstOrDefault(use => formats.Any(format => use.IsOf(PrintRoute.Find(route.Contents[0], route.Connection, format))))?.Settings;

            RouteSettings ofRoute = FindLast(route.Format);
            if (!formatsOfImages.Contains(route.Format))
                return ofRoute;
            RouteSettings ofImages = FindLast(formatsOfImages);
            return ofRoute?.TakeUnchangedFrom(ofRoute, ofImages) ?? ofImages;
        }
    }
}
