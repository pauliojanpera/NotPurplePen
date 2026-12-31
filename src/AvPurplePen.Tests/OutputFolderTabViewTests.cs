// OutputFolderTabViewTests.cs
//
// Tests of the view of the folder of the files in the step Destination of the recipe panel.

using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using AvPurplePen.Views;
using NUnit.Framework;
using PurplePen;
using PurplePen.ViewModels;

namespace AvPurplePen.Tests
{
    /// <summary>
    /// Writes the path of the folder with the keyboard, and reads what the view shows. Without an event, the current folder has the place of its folder.
    /// </summary>
    [TestFixture]
    public class OutputFolderTabViewTests : RecipePanelViewTestBase
    {
        private static readonly string folderOfEvent = Directory.GetCurrentDirectory();

        /// <summary>
        /// The field keeps what the user writes, until the user presses Enter or leaves the field. It then shows the path from the base folder, also when the user has
        /// written the absolute path of the present folder.
        /// </summary>
        [Test]
        public Task FieldShowsThePathFromTheBaseFolder()
        {
            return RunAsync("en", (panel, window) => {
                Open(panel, window, RecipeStep.Destination);
                TextBox field = Find<TextBox>(window, "folderPathTextBox");
                PressUntil(window, PhysicalKey.Tab, field);
                window.KeyTextInput(folderOfEvent);
                AssertPath(folderOfEvent);
                window.KeyTextInput(Path.DirectorySeparatorChar + "Exported ");
                AssertPath(Path.Combine(folderOfEvent, "Exported "));
                Press(window, PhysicalKey.Enter);
                AssertPath("Exported");
                Assert.That(FindFocus(window), Is.SameAs(field));

                Write(Path.Combine(folderOfEvent, "Exported"));
                Press(window, PhysicalKey.Enter);
                AssertPath("Exported");

                Write(Path.Combine(Path.GetDirectoryName(folderOfEvent)!, "Print"));
                Press(window, PhysicalKey.Tab);
                AssertPath(Path.Combine("..", "Print"));
                Assert.That(FindFocus(window)?.Name, Is.EqualTo("selectFolderButton"));

                void Write(string path)
                {
                    field.SelectAll();
                    window.KeyTextInput(path);
                }

                void AssertPath(string path) => Assert.That((panel.DestinationTab.Folder.FolderPath, field.Text), Is.EqualTo((path, path)));
            });
        }

        /// <summary>
        /// Below the field is where the files go, when the field does not show it: with a path from a base folder, and with an absolute path that the field cuts.
        /// Below it is whether the export makes the folder.
        /// </summary>
        [Test]
        public Task WholePathIsBelowAFieldThatDoesNotShowIt()
        {
            return RunAsync("en", (panel, window) => {
                Open(panel, window, RecipeStep.Destination);
                OutputFolderTabViewModel folder = panel.DestinationTab.Folder;
                AssertBelow(folderOfEvent, isNew: false);
                folder.FolderPath = "Exported to the printers";
                AssertBelow(Path.Combine(folderOfEvent, "Exported to the printers"), isNew: true);

                folder.BaseFolderIndex = (int)BaseFolder.Other;
                AssertBelow(Path.Combine(folderOfEvent, "Exported to the printers"), isNew: true);
                string root = Path.GetPathRoot(folderOfEvent)!;
                folder.FolderPath = root;
                AssertBelow(null, isNew: false);
                folder.FolderPath = root + "missing";
                AssertBelow(null, isNew: true);
                folder.FolderPath = "";
                AssertBelow(null, isNew: false);
                folder.BaseFolderIndex = (int)BaseFolder.EventFile;
                AssertBelow(folderOfEvent, isNew: false);

                void AssertBelow(string? path, bool isNew)
                {
                    window.UpdateLayout();
                    TextBlock wholePath = Find<TextBlock>(window, "wholePathLabel");
                    Assert.That((wholePath.IsEffectivelyVisible ? wholePath.Text : null, Find<TextBlock>(window, "newFolderLabel").IsEffectivelyVisible), Is.EqualTo((path, isNew)), folder.FolderPath);
                }
            });
        }

        /// <summary>The folder is that of the user after the user has selected the printer and come back to the files.</summary>
        [Test]
        public Task FolderStaysWhileThePrinterIsSelected()
        {
            return RunAsync("en", (panel, window) => {
                Open(panel, window, RecipeStep.Destination);
                string path = Path.Combine(Path.GetPathRoot(folderOfEvent)!, "Print");
                Find<ComboBox>(window, "baseFolderComboBox").SelectedIndex = (int)BaseFolder.Other;
                TextBox field = Find<TextBox>(window, "folderPathTextBox");
                PressUntil(window, PhysicalKey.Tab, field);
                field.SelectAll();
                window.KeyTextInput(path);

                panel.DestinationTab.Printers.Single().IsSelected = true;
                window.UpdateLayout();
                Assert.That(window.GetVisualDescendants().OfType<OutputFolderTabView>(), Is.Empty);
                panel.DestinationTab.File.IsSelected = true;
                window.UpdateLayout();
                Assert.That((Find<ComboBox>(window, "baseFolderComboBox").SelectedIndex, Find<TextBox>(window, "folderPathTextBox").Text), Is.EqualTo(((int)BaseFolder.Other, path)));
                Assert.That((panel.DestinationTab.Folder.BaseFolderIndex, panel.DestinationTab.Folder.FolderPath), Is.EqualTo(((int)BaseFolder.Other, path)));
            });
        }

        /// <summary>
        /// The base folder and the path are below the destination File, and have one flag. Tab goes from the base folder to the flag, and then to the path and to the button
        /// of the folder picker. A screen reader reads what each of them is.
        /// </summary>
        /// <param name="language">The language of the user interface.</param>
        /// <param name="names">What a screen reader reads of the base folder, the flag, the path and the button.</param>
        [TestCase("en", "Base folder:", "folder: asked every time", "Path:", "Select folder...")]
        [TestCase("fi", "Viitekansio:", "kansio: kysytään joka kerta", "Polku:", "Valitse kansio...")]
        public Task FolderIsBelowTheDestinationFile(string language, params string[] names)
        {
            return RunAsync(language, (panel, window) => {
                Open(panel, window, RecipeStep.Destination);
                OutputFolderTabView view = window.GetVisualDescendants().OfType<OutputFolderTabView>().Single();
                AssertBelowOption(window, view, panel.DestinationTab.File);
                Assert.That(view.GetVisualDescendants().OfType<ToggleButton>().Count(button => button.Name == "PART_Flag"), Is.EqualTo(1));

                PressUntil(window, PhysicalKey.Tab, Find<ComboBox>(window, "baseFolderComboBox"));
                List<string?> read = new List<string?>();
                for (int control = 0; control < names.Length; ++control) {
                    read.Add(ControlAutomationPeer.CreatePeerForElement(FindFocus(window)!).GetName());
                    Press(window, PhysicalKey.Tab);
                }
                Assert.That(read, Is.EqualTo(names));
            });
        }
    }
}
