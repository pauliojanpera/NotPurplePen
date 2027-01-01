// Program.cs
//
// Draws the pictures of doc/devdocs/Recipes that show the recipe panel and the menu of the recipes. It opens an event in the real main window on
// the headless platform of Avalonia, with Skia, so it needs no display.
//
//     dotnet run -- <language> <event file> <folder of the pictures> [names]
//
// The language is en or fi. The names are those of the pictures (RecipePictures.All), and without them it draws them all.

using System.Globalization;
using System.Reflection;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Threading;
using AvPurplePen;
using AvPurplePen.Views;
using PurplePen;

(string language, string eventFile, string folder, string[] names) = (args[0], args[1], Directory.CreateDirectory(args[2]).FullName, args[3..]);
string settingsFolder = Directory.CreateTempSubdirectory("recipe-pictures-").FullName;
Exception? error = null;
try {
    // What the application does before it starts, with user settings of its own, in which the map has its full intensity.
    typeof(App).Assembly.GetType("AvPurplePen.Program")!.GetMethod("RegisterServices", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, null);
    UserSettings.Initialize(Path.Combine(settingsFolder, "settings.json"));
    UserSettings.Current.MapIntensity = 1;
    CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = new CultureInfo((language == "fi") ? "fi-FI" : "en-US");
    CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = new CultureInfo(language);
    FontDesc.InitializeFonts();

    AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
        .AfterSetup(_ => Dispatcher.UIThread.Post(DrawAsync, DispatcherPriority.Background)).StartWithClassicDesktopLifetime(new[] { eventFile });
}
finally {
    Directory.Delete(settingsFolder, true);
}
if (error != null)
    Console.Error.WriteLine(error);
return (error == null) ? 0 : 1;

// Draws the pictures when the main window has opened, and closes the application.
async void DrawAsync()
{
    IClassicDesktopStyleApplicationLifetime desktop = (IClassicDesktopStyleApplicationLifetime)Application.Current!.ApplicationLifetime!;
    try {
        while (desktop.MainWindow is not MainWindow { DataContext: not null })
            await Task.Delay(100);
        await new RecipePictures((MainWindow)desktop.MainWindow, isFinnish: language == "fi", folder).DrawAsync(names);
    }
    catch (Exception e) {
        error = e;
    }
    desktop.Shutdown();
}
