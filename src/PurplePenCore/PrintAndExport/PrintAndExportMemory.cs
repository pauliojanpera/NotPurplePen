using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace PurplePen
{
    // The last choices of the print and export dialog, which the user settings keep: the choices of the contents, and the uses of
    // the routes with their settings. The courses belong to an event, so the memory does not have them.
    public sealed class PrintAndExportMemory
    {
        public ContentSettings ContentSettings { get; set; } = new ContentSettings();

        // The last use of each route for each content, the latest first.
        public List<RouteUse> Uses { get; set; } = new List<RouteUse>();

        // The preset of the last run (PrintAndExportPreset.Key), or null when the last run was not that of a preset.
        public string LastPreset { get; set; }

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

        // Remember the choices of a request. The numbers of copies and the name of the file are not remembered: the dialog begins
        // with one copy, and the name belongs to the event.
        // request: the request.
        public void Remember(PrintAndExportRequest request)
        {
            ContentSettings = request.ContentSettings.Clone();
            ContentSettings.PunchCardCopies = 1;

            RouteUse use = RouteUse.Of(request);
            use.ContentSettings = null;
            use.Presentation = null;
            use.Settings.Copies = null;
            Uses.RemoveAll(other => other.Content == use.Content && other.Destination == use.Destination && other.Route == use.Route);
            Uses.Insert(0, use);
            LastPreset = null;
        }

        // Remember that the last run was that of a preset. It leaves the last choices of the routes as they are.
        // preset: the preset.
        public void Remember(PrintAndExportPreset preset)
        {
            LastPreset = preset.Key;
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
    }
}
