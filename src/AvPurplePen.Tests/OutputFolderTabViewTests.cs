// OutputFolderTabViewTests.cs
//
// Tests of the view of the files in the step Destination of the recipe panel: their folder, their number and their names.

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
    /// Writes the path of the folder with the keyboard, and reads what the view shows. Without an event, the current folder has the place of its folder, and there
    /// are no files.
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

                void AssertPath(string path) => Assert.That((panel.DestinationTab.Files.Folder.FolderPath, field.Text), Is.EqualTo((path, path)));
            });
        }

        /// <summary>
        /// Below the fields is the path of the first file, on as many lines as it needs, and below it whether the export makes the folder. Without a file, there
        /// is no path.
        /// </summary>
        [Test]
        public Task FirstFileIsBelowTheFields()
        {
            return RunAsync("en", (panel, window) => {
                Open(panel, window, RecipeStep.Destination);
                TextBlock firstFile = Find<TextBlock>(window, "firstFileLabel"), newFolder = Find<TextBlock>(window, "newFolderLabel");
                Assert.That((firstFile.IsEffectivelyVisible, newFolder.IsEffectivelyVisible), Is.EqualTo((false, false)));

                string file = Path.Combine(folderOfEvent, "Exported to the printers of the club", "of the evening event", "Course 1.pdf");
                panel.DestinationTab.Files.Folder.FolderPath = "Exported to the printers of the club";
                panel.DestinationTab.Files.FirstFile = file;
                window.UpdateLayout();
                Assert.That((firstFile.IsEffectivelyVisible, firstFile.Text, newFolder.IsEffectivelyVisible), Is.EqualTo((true, file, true)));
                Assert.That(firstFile.TextLayout.TextLines, Has.Count.GreaterThan(1));
                double[] tops = new Control[] { Find<TextBox>(window, "fileNamePrefixTextBox"), firstFile, newFolder }.Select(control => control.TranslatePoint(default, window)!.Value.Y).ToArray();
                Assert.That(tops, Is.Ordered);
            });
        }

        /// <summary>The folder is that of the user after the user has selected the direct connection and come back to the files.</summary>
        [Test]
        public Task FolderStaysWhileTheDirectConnectionIsSelected()
        {
            return RunAsync("en", (panel, window) => {
                Open(panel, window, RecipeStep.Destination);
                string path = Path.Combine(Path.GetPathRoot(folderOfEvent)!, "Print");
                Find<ComboBox>(window, "baseFolderComboBox").SelectedIndex = (int)BaseFolder.Other;
                TextBox field = Find<TextBox>(window, "folderPathTextBox");
                PressUntil(window, PhysicalKey.Tab, field);
                field.SelectAll();
                window.KeyTextInput(path);

                FindConnection(panel, DeviceConnection.Direct).IsSelected = true;
                window.UpdateLayout();
                Assert.That(window.GetVisualDescendants().OfType<OutputFolderTabView>(), Is.Empty);
                FindConnection(panel, DeviceConnection.File).IsSelected = true;
                window.UpdateLayout();
                Assert.That((Find<ComboBox>(window, "baseFolderComboBox").SelectedIndex, Find<TextBox>(window, "folderPathTextBox").Text), Is.EqualTo(((int)BaseFolder.Other, path)));
                Assert.That((panel.DestinationTab.Files.Folder.BaseFolderIndex, panel.DestinationTab.Files.Folder.FolderPath), Is.EqualTo(((int)BaseFolder.Other, path)));
            });
        }

        /// <summary>
        /// The folder, the number and the names of the files are below the connection File, each with one flag. Tab goes from the base folder to the flag, and then to
        /// the path, to the button of the folder picker, and through the other rows. A screen reader reads what each of them is.
        /// </summary>
        /// <param name="language">The language of the user interface.</param>
        /// <param name="names">What a screen reader reads of each control.</param>
        [TestCase("en", "Base folder:", "folder: asked every time", "Path:", "Select folder...", "Files:", "number of files: asked every time", "Prefix:", "names: asked every time")]
        [TestCase("fi", "Viitekansio:", "kansio: kysytään joka kerta", "Polku:", "Valitse kansio...", "Tiedostot:", "tiedostojen määrä: kysytään joka kerta", "Etuliite:", "nimet: kysytään joka kerta")]
        public Task FilesAreBelowTheirConnection(string language, params string[] names)
        {
            return RunAsync(language, (panel, window) => {
                Open(panel, window, RecipeStep.Destination);
                ExportFilesTabView view = window.GetVisualDescendants().OfType<ExportFilesTabView>().Single();
                AssertBelowOption(window, view, FindConnection(panel, DeviceConnection.File));
                Assert.That(view.GetVisualDescendants().OfType<ToggleButton>().Count(button => button.Name == "PART_Flag"), Is.EqualTo(3));

                PressUntil(window, PhysicalKey.Tab, Find<ComboBox>(window, "baseFolderComboBox"));
                List<string?> read = new List<string?>();
                for (int control = 0; control < names.Length; ++control) {
                    read.Add(ControlAutomationPeer.CreatePeerForElement(FindFocus(window)!).GetName());
                    Press(window, PhysicalKey.Tab);
                }
                Assert.That(string.Join(" | ", read), Is.EqualTo(string.Join(" | ", names)));
            });
        }

        /// <summary>
        /// The list of the numbers of the files has those that the format does not allow. They are gray, and each tells with which formats it is available. The user
        /// selects another number when the format allows it, and course data has the numbers of its formats.
        /// </summary>
        /// <param name="language">The language of the user interface.</param>
        /// <param name="format">The format.</param>
        /// <param name="numbers">The numbers in the list, with parentheses around those that the user cannot select.</param>
        [TestCase("en", PrintFormat.Png, "One for each course", "(All courses in one, when the format is PDF or SVG)", "(One for each part and variation, when the format is PDF or SVG)")]
        [TestCase("fi", PrintFormat.Png, "Oma joka radalle", "(Kaikki radat samaan, kun muoto on PDF tai SVG)", "(Oma joka osalle ja hajonnalle, kun muoto on PDF tai SVG)")]
        [TestCase("en", PrintFormat.Svg, "One for each course", "All courses in one", "One for each part and variation")]
        [TestCase("en", PrintFormat.Kml, "One for each course", "All courses in one")]
        public Task ListTellsWhenANumberOfTheFilesIsAvailable(string language, PrintFormat format, params string[] numbers)
        {
            return RunAsync(language, (panel, window) => {
                if (format == PrintFormat.Kml)
                    panel.ContentStep.Contents.Single(option => option.Name.Key == "PrintAndExport_content_CourseData").IsSelected = true;
                panel.FormatTab.Groups.SelectMany(group => group.Options).Single(option => option.Name.Key == "PrintAndExport_format_" + format).IsSelected = true;
                Open(panel, window, RecipeStep.Destination);
                ComboBox list = Find<ComboBox>(window, "fileDivisionComboBox");
                list.IsDropDownOpen = true;
                window.UpdateLayout();
                ComboBoxItem[] items = Enumerable.Range(0, list.ItemCount).Select(index => (ComboBoxItem)list.ContainerFromIndex(index)!).ToArray();
                Assert.That(items.Select(Describe), Is.EqualTo(numbers));
                Assert.That((list.SelectedIndex, list.SelectedItem), Is.EqualTo((0, (object)panel.DestinationTab.Files.FileDivision!)));

                list.SelectedIndex = 1;
                bool isAvailable = items[1].IsEnabled;
                list.IsDropDownOpen = false;
                window.UpdateLayout();
                Assert.That(panel.Recipe.GetValue(RecipeQuestion.FileDivision), Is.EqualTo(isAvailable ? CoursePdfSettings.PdfFileCreation.SingleFile : CoursePdfSettings.PdfFileCreation.FilePerCourse));

                static string Describe(ComboBoxItem item)
                {
                    string? text = item.GetVisualDescendants().OfType<TextBlock>().Single().Text;
                    return item.IsEnabled ? text! : "(" + text + ")";
                }
            });
        }
    }
}
