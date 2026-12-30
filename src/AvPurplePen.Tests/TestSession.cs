// TestSession.cs
//
// The application that the tests of the views share.

using Avalonia.Headless;
using NUnit.Framework;

namespace AvPurplePen.Tests
{
    /// <summary>
    /// Starts the application before the first test of the assembly, and ends it after the last one.
    /// </summary>
    [SetUpFixture]
    public class TestSession
    {
        /// <summary>The session, whose thread is that of the user interface.</summary>
        internal static HeadlessUnitTestSession Current { get; private set; } = null!;

        /// <summary>Starts the application.</summary>
        [OneTimeSetUp]
        public void StartTheApplication()
        {
            Current = HeadlessUnitTestSession.StartNew(typeof(TestApplication), AvaloniaTestIsolationLevel.PerAssembly);
        }

        /// <summary>Ends the application.</summary>
        [OneTimeTearDown]
        public void EndTheApplication()
        {
            Current.Dispose();
        }
    }
}
