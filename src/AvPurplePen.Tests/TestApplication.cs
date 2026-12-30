// TestApplication.cs
//
// The application as the tests of the views use it.

using Avalonia;
using Avalonia.Headless;

namespace AvPurplePen.Tests
{
    /// <summary>
    /// The application with its styles and its texts, on a platform without a screen (Avalonia.Headless). It opens none of its own windows.
    /// </summary>
    public sealed class TestApplication : App
    {
        /// <summary>Configures the application. The session of the tests calls it.</summary>
        public static AppBuilder BuildAvaloniaApp()
        {
            return AppBuilder.Configure<TestApplication>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
        }

        /// <summary>Leaves out the first window of the application, and the search for a newer version.</summary>
        public override void OnFrameworkInitializationCompleted()
        {
        }
    }
}
