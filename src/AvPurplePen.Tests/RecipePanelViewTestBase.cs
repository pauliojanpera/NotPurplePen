// RecipePanelViewTestBase.cs
//
// What the tests of the view of the recipe panel share: the panel in a window, and the keyboard.

using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using AvPurplePen.Views;
using NUnit.Framework;
using PurplePen;
using PurplePen.MapModel;
using PurplePen.ViewModels;
using PurplePenViewModels.Tests;

namespace AvPurplePen.Tests
{
    /// <summary>
    /// Shows the recipe panel in a window with the styles of the application. No event is open, and the platform has a printer.
    /// </summary>
    public abstract class RecipePanelViewTestBase
    {
        // Shows the panel with all the steps of a recipe that has decided all its questions, and runs a test. The recipe exports the course maps into PDF files.
        // language: the language of the user interface.
        // test: the test.
        private protected static Task RunAsync(string language, Action<RecipePanelViewModel, Window> test)
        {
            return TestSession.Current.Dispatch(() => {
                CultureInfo.CurrentUICulture = new CultureInfo(language);
                LocalizedStringManager.Instance.NotifyLanguageChanged();
                PrintAndExportEventChoices eventChoices = new PrintAndExportEventChoices(new EventDB(new UndoMgr(5)));
                StandInPrinting printing = new StandInPrinting(printUsingPdf: true);
                RecipePanelViewModel panel = new RecipePanelViewModel(null, printing, new PrintAndExportRunner(null, null, printing), Recipes.ReadFrom(new UserSettings()), () => eventChoices);
                panel.Selection.Select(new Recipe {
                    Name = "Maps", Look = MapPresentation.ProcessTones, PresentationDevice = PresentationDevice.Printer, Connection = DeviceConnection.File, Format = PrintFormat.Pdf,
                    RouteSettings = new RouteSettings { FileNamePrefix = "" },
                });
                panel.EditCommand.Execute(null);
                Window window = new Window { Width = 620, Height = 1000, Content = new RecipePanel { DataContext = panel } };
                window.Show();
                try {
                    test(panel, window);
                }
                finally {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        // Opens a step of the panel.
        private protected static void Open(RecipePanelViewModel panel, Window window, RecipeStep step)
        {
            panel.SelectedStep = panel.Steps.Single(candidate => candidate.Step == step);
            window.UpdateLayout();
        }

        // Finds the option of a connection in the step Destination.
        private protected static PrintAndExportOption FindConnection(RecipePanelViewModel panel, DeviceConnection connection)
        {
            return panel.DestinationTab.Connections.Single(option => option.Name.Key == "PrintAndExport_connection_" + connection);
        }

        // Finds the option of a presentation device in the step Destination.
        private protected static PrintAndExportOption FindDevice(RecipePanelViewModel panel, PresentationDevice device)
        {
            return panel.DestinationTab.Devices.Single(option => option.Name.Key == "PrintAndExport_device_" + device);
        }

        // Finds a control of the window by its name.
        private protected static TControl Find<TControl>(Window window, string name) where TControl : Control
        {
            return window.GetVisualDescendants().OfType<TControl>().Single(control => control.Name == name);
        }

        // Checks that a part of a step is below an option, indented as the text of the option.
        private protected static void AssertBelowOption(Window window, Control part, PrintAndExportOption option)
        {
            PrintAndExportOptionView view = window.GetVisualDescendants().OfType<PrintAndExportOptionView>().Single(candidate => candidate.DataContext == option);
            RadioButton button = view.GetVisualDescendants().OfType<RadioButton>().First();
            Assert.That((part.IsEffectivelyVisible, view.IsVisualAncestorOf(part)), Is.EqualTo((true, true)), option.Name.ToString());
            Assert.That(part.TranslatePoint(new Point(0, 0), window)!.Value.Y, Is.GreaterThanOrEqualTo(button.TranslatePoint(new Point(0, button.Bounds.Height), window)!.Value.Y), option.Name.ToString());
            Assert.That(part.TranslatePoint(new Point(0, 0), button)!.Value.X, Is.EqualTo(button.GetVisualDescendants().OfType<TextBlock>().First().TranslatePoint(new Point(0, 0), button)!.Value.X).Within(1), option.Name.ToString());
        }

        private protected static Control? FindFocus(Window window)
        {
            return window.FocusManager!.GetFocusedElement() as Control;
        }

        // Presses a key and lets it go.
        private protected static void Press(Window window, PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
        {
            window.KeyPressQwerty(key, modifiers);
            window.KeyReleaseQwerty(key, modifiers);
        }

        // Presses a key until a control has the focus.
        private protected static void PressUntil(Window window, PhysicalKey key, Control target, RawInputModifiers modifiers = RawInputModifiers.None)
        {
            for (int presses = 0; FindFocus(window) != target; ++presses) {
                Assert.That(presses, Is.LessThan(100), key + " does not go to " + target.Name);
                Press(window, key, modifiers);
            }
        }
    }
}
