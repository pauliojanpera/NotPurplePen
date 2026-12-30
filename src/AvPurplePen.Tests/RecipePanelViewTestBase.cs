// RecipePanelViewTestBase.cs
//
// What the tests of the view of the recipe panel share: the panel in a window, and the keyboard.

using System.Globalization;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using AvPurplePen.Views;
using NUnit.Framework;
using PurplePen;
using PurplePen.MapModel;
using PurplePen.ViewModels;

namespace AvPurplePen.Tests
{
    /// <summary>
    /// Shows the recipe panel in a window with the styles of the application. No event is open.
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
                RecipePanelViewModel panel = new RecipePanelViewModel(null, null, new PrintAndExportRunner(null, null, null), Recipes.ReadFrom(new UserSettings()), () => eventChoices);
                panel.Selection.Select(new Recipe { Name = "Maps", Look = MapPresentation.ProcessTones, Destination = PrintDestination.File.Id, Format = PrintFormat.Pdf });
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

        // Finds a control of the window by its name.
        private protected static TControl Find<TControl>(Window window, string name) where TControl : Control
        {
            return window.GetVisualDescendants().OfType<TControl>().Single(control => control.Name == name);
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
        private protected static void PressUntil(Window window, PhysicalKey key, Control target)
        {
            for (int presses = 0; FindFocus(window) != target; ++presses) {
                Assert.That(presses, Is.LessThan(100), key + " does not go to " + target.Name);
                Press(window, key);
            }
        }
    }
}
