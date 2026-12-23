
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using System;
using System.IO;

[TestClass]
public class GlobalTestSetup
{
    private static ServiceProvider serviceProvider;

    [AssemblyInitialize]
    public static void Initialize(TestContext context)
    {
        // Register the service provider for PurplePenCore.
        // Register all the services that PurplePenCore requires.
        ServiceCollection services = new ServiceCollection();
        services.AddSingleton<IGraphicsBitmapLoader, SkiaBitmapGraphicsLoader>();
        services.AddSingleton<IBitmapGraphicsTargetProvider, SkiaBitmapGraphicsTargetProvider>();
        services.AddSingleton<IFontLoader>(SkiaFontLoader.Instance);
        services.AddSingleton<ITextMetrics, Skia_TextMetrics>();
        services.AddSingleton<IFileLoaderProvider, SkiaFileLoaderProvider>();
        services.AddSingleton<IPdfWriter, PdfWriter>();
        services.AddSingleton<IPdfConverter, PurplePen.Tests.PdfConverterService>();
        services.AddTransient<IPdfLoadingStatus, PurplePen.Tests.HeadlessPdfLoadingStatus>();

        serviceProvider = services.BuildServiceProvider();
        Services.RegisterServiceProvider(serviceProvider);

        // Initialize settings to a default state. This ensures that tests start with a clean slate and don't accidentally read/write real user settings.
        string userSettingsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PurplePen_Tests", "UserSettings.json");
        if (File.Exists(userSettingsPath))
            File.Delete(userSettingsPath);
        UserSettings.Initialize(userSettingsPath);


        FontDesc.InitializeFonts();
    }

    [AssemblyCleanup]
    public static void Cleanup()
    {
        serviceProvider.Dispose();
        serviceProvider = null;
    }
}