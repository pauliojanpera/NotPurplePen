// StandIns.cs
//
// What tests of the view models share: user settings of a test's own, and stand-ins for the services that the view models
// ask for.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// The user settings of a test, in a settings file in a folder of its own, which does not exist yet. Disposing puts the
    /// user settings of the other tests back, and deletes the folder.
    /// </summary>
    internal sealed class UserSettingsOfTest : IDisposable
    {
        private readonly UserSettings? otherSettings;
        private readonly string? otherSettingsPath;

        /// <summary>Makes the user settings.</summary>
        public UserSettingsOfTest()
        {
            Folder = Path.Combine(Path.GetTempPath(), "PurplePenViewModels.Tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Folder);
            FileName = Path.Combine(Folder, "NotPurplePenSettings.json");

            otherSettings = UserSettings.Current;
            otherSettingsPath = UserSettings.SettingsPath;
            Read();
        }

        /// <summary>The folder of the test.</summary>
        public string Folder { get; }

        /// <summary>The settings file, in the folder.</summary>
        public string FileName { get; }

        /// <summary>Reads the user settings from the settings file, as the application does when it starts.</summary>
        public void Read()
        {
            Initialize(FileName);
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (otherSettingsPath != null)
                Initialize(otherSettingsPath);
            UserSettings.Current = otherSettings!;
            Directory.Delete(Folder, true);
        }

        // Read the user settings from a settings file, which need not exist.
        // fileName: the settings file.
        private static void Initialize(string fileName)
        {
            UserSettings.Current = null!;
            UserSettings.Initialize(fileName);
        }
    }

    /// <summary>
    /// The services that a view model and its controller ask for: a dialog service that answers the dialogs, text metrics
    /// without faces, as the events lay out no text, and an idle service and an event dispatcher that do nothing, as the
    /// tests update the view models themselves.
    /// </summary>
    internal sealed class StandInServices : IServiceProvider
    {
        private readonly Dictionary<Type, object> services;

        /// <summary>Creates the services.</summary>
        /// <param name="dialogs">The dialog service.</param>
        public StandInServices(IDialogService dialogs)
        {
            services = new Dictionary<Type, object> {
                { typeof(IDialogService), dialogs },
                { typeof(ITextMetrics), new NoTextMetrics() },
                { typeof(IApplicationIdleService), new NoIdleEvents() },
                { typeof(IEventDispatcherService), new NoEventDispatching() },
            };
        }

        /// <summary>Gets a service, or null when there is no stand-in for it.</summary>
        /// <param name="serviceType">The type of the service.</param>
        public object? GetService(Type serviceType)
        {
            return services.TryGetValue(serviceType, out object? service) ? service : null;
        }

        // Text metrics that know no face.
        private sealed class NoTextMetrics : ITextMetrics
        {
            public ITextFaceMetrics GetTextFaceMetrics(string familyName, float emHeight, TextEffects effects)
            {
                throw new NotSupportedException();
            }

            public bool TextFaceIsInstalled(string familyName)
            {
                return false;
            }

            public void Dispose()
            {
            }
        }

        // An idle service that queues no idle event.
        private sealed class NoIdleEvents : IApplicationIdleService
        {
            public void QueueIdleEvent()
            {
            }
        }

        // An event dispatcher that runs nothing posted to it.
        private sealed class NoEventDispatching : IEventDispatcherService
        {
            public void PostMessage(Action action)
            {
            }

            public void ProcessPendingMessages()
            {
            }
        }
    }

    /// <summary>
    /// A dialog service that answers each dialog with the test's function, without showing it.
    /// </summary>
    internal sealed class StandInDialogService : IDialogService
    {
        /// <summary>
        /// How a dialog is answered: the function may change the dialog's view model, and returns whether the dialog is
        /// confirmed. Without one, every dialog is cancelled.
        /// </summary>
        public Func<object, bool>? Answer;

        /// <summary>Answers a dialog.</summary>
        /// <param name="viewModel">The dialog's view model.</param>
        public Task<bool> ShowDialogAsync<TViewModel>(TViewModel viewModel) where TViewModel : class
        {
            return Task.FromResult(Answer != null && Answer(viewModel));
        }

        /// <summary>Not used by the tests.</summary>
        public INonModalDialog<TViewModel> ShowOwnedDialog<TViewModel>(TViewModel viewModel, bool disableOwner) where TViewModel : class
        {
            throw new NotSupportedException();
        }
    }
}
