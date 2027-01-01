// PrintAndExportOptionViewTests.cs
//
// Tests of the options in the view of the recipe panel that have the questions which refine them below them.

using Avalonia;
using Avalonia.Controls;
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
    /// Selects the options of the panel, and looks where the questions that refine them are.
    /// </summary>
    [TestFixture]
    public class PrintAndExportOptionViewTests : RecipePanelViewTestBase
    {
        /// <summary>The settings of the selected format are below it and above the next format. A format without settings has nothing below it.</summary>
        /// <param name="content">The content.</param>
        /// <param name="format">The format.</param>
        /// <param name="controls">The controls of the settings that the format has without an event.</param>
        [TestCase(PrintContent.CoursesAndMap, PrintFormat.Pdf, "mapContentCheckBox")]
        [TestCase(PrintContent.CoursesAndMap, PrintFormat.Svg, "svgBitmapsComboBox", "svgJpegQualityUpDown", "svgCompressionCheckBox", "svgPatternsAsShapesCheckBox", "svgUnionFormCheckBox", "mapContentCheckBox")]
        [TestCase(PrintContent.CoursesAndMap, PrintFormat.Png, "imageResolutionComboBox")]
        [TestCase(PrintContent.CoursesAndMap, PrintFormat.Jpeg, "imageResolutionComboBox", "imageQualityUpDown")]
        [TestCase(PrintContent.CoursesAndMap, PrintFormat.Gif, "imageResolutionComboBox")]
        [TestCase(PrintContent.CoursesAndMap, PrintFormat.MapFile, "mapFileFormatComboBox")]
        [TestCase(PrintContent.Courses, PrintFormat.IofXml, "xmlVersionComboBox")]
        [TestCase(PrintContent.Courses, PrintFormat.Gpx, "waypointPrefixTextBox")]
        [TestCase(PrintContent.Courses, PrintFormat.Kml)]
        [TestCase(PrintContent.CoursesAndMap, PrintFormat.RouteGadget, "xmlVersionComboBox")]
        public Task SettingsAreBelowTheSelectedFormat(PrintContent content, PrintFormat format, params string[] controls)
        {
            return RunAsync("en", (panel, window) => {
                panel.ContentStep.Contents.Single(option => option.Name.Key == "PrintAndExport_content_" + content).IsSelected = true;
                Open(panel, window, RecipeStep.Format);
                PrintAndExportOption[] formats = panel.FormatTab.Groups.SelectMany(group => group.Options).ToArray();
                PrintAndExportOption selected = formats.Single(option => option.Name.Key == "PrintAndExport_format_" + format);
                selected.IsSelected = true;
                window.UpdateLayout();

                FormatSettingsTabView[] settings = window.GetVisualDescendants().OfType<FormatSettingsTabView>().ToArray();
                Assert.That(settings.SelectMany(FindSettings).Select(control => control.Name), Is.EqualTo(controls));
                Assert.That(settings, Has.Length.EqualTo(Math.Sign(controls.Length)));
                foreach (FormatSettingsTabView view in settings) {
                    AssertBelowOption(window, view, selected);
                    foreach (PrintAndExportOption next in formats.SkipWhile(option => option != selected).Skip(1).Take(1))
                        Assert.That(FindTop(window, FindView(window, next)), Is.GreaterThanOrEqualTo(FindTop(window, view) + view.Bounds.Height));
                }
            });
        }

        /// <summary>
        /// The model is below the printer, and no other device has one. The print job is below the direct connection, and the files are below the other. Beside the name of
        /// each other device, or below a long one, is what it is.
        /// </summary>
        /// <param name="language">The language of the user interface.</param>
        /// <param name="devices">The names of the devices, with what they are.</param>
        [TestCase("en", "Printer", "Printing press, print shop", "Display, web page, phone or watch", "No presentation device, another program, such as OCAD")]
        [TestCase("fi", "Tulostin", "Painokone, painotalo", "Näyttö, verkkosivu, puhelin tai kello", "Ei esityslaitetta, toinen ohjelma, kuten OCAD")]
        public Task ModelAndTheJobOrTheFilesAreBelowTheirOptions(string language, params string[] devices)
        {
            return RunAsync(language, (panel, window) => {
                Open(panel, window, RecipeStep.Destination);
                Assert.That(panel.DestinationTab.Devices.Select(device => string.Join(", ", FindView(window, device).GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible && text.FindAncestorOfType<TargetDeviceTabView>() == null).Select(text => text.Text))), Is.EqualTo(devices));
                AssertParts(FindDevice(panel, PresentationDevice.Printer), typeof(TargetDeviceTabView), typeof(ExportFilesTabView));
                FindConnection(panel, DeviceConnection.Direct).IsSelected = true;
                AssertParts(FindDevice(panel, PresentationDevice.Printer), typeof(TargetDeviceTabView), typeof(PrintJobTabView));
                foreach (PresentationDevice device in new[] { PresentationDevice.PrintingPress, PresentationDevice.Display, PresentationDevice.None }) {
                    FindDevice(panel, device).IsSelected = true;
                    AssertParts(null, typeof(ExportFilesTabView));
                }

                // Checks which parts the step has, and that each is below its option.
                void AssertParts(PrintAndExportOption? printer, params Type[] types)
                {
                    window.UpdateLayout();
                    UserControl[] parts = window.GetVisualDescendants().OfType<UserControl>().Where(view => view is TargetDeviceTabView or PrintJobTabView or ExportFilesTabView).ToArray();
                    Assert.That(parts.Select(part => part.GetType()), Is.EqualTo(types));
                    AssertBelowOption(window, parts[^1], FindConnection(panel, (parts[^1] is PrintJobTabView) ? DeviceConnection.Direct : DeviceConnection.File));
                    if (printer != null)
                        AssertBelowOption(window, parts[0], printer);
                }
            });
        }

        /// <summary>The user changes each setting of a format in its control, selects another format and comes back. The settings are those that the user gave.</summary>
        /// <param name="content">The content.</param>
        /// <param name="format">The format.</param>
        /// <param name="other">The other format.</param>
        /// <param name="expected">The settings, each by its control.</param>
        [TestCase(PrintContent.CoursesAndMap, PrintFormat.Svg, PrintFormat.Pdf, "svgBitmapsComboBox: 1, svgJpegQualityUpDown: 37, svgCompressionCheckBox: True, svgPatternsAsShapesCheckBox: True, svgUnionFormCheckBox: True, mapContentCheckBox: True")]
        [TestCase(PrintContent.CoursesAndMap, PrintFormat.Jpeg, PrintFormat.Png, "imageResolutionComboBox: 345, imageQualityUpDown: 37")]
        [TestCase(PrintContent.CoursesAndMap, PrintFormat.Jpeg, PrintFormat.Pdf, "imageResolutionComboBox: 345, imageQualityUpDown: 37")]
        [TestCase(PrintContent.CoursesAndMap, PrintFormat.MapFile, PrintFormat.Kml, "mapFileFormatComboBox: 0")]
        [TestCase(PrintContent.CoursesAndMap, PrintFormat.IofXml, PrintFormat.RouteGadget, "xmlVersionComboBox: 0")]
        [TestCase(PrintContent.Courses, PrintFormat.IofXml, PrintFormat.Kml, "xmlVersionComboBox: 0")]
        [TestCase(PrintContent.Courses, PrintFormat.Gpx, PrintFormat.IofXml, "waypointPrefixTextBox: XY")]
        public Task SettingsStayWhileAnotherFormatIsSelected(PrintContent content, PrintFormat format, PrintFormat other, string expected)
        {
            return RunAsync("en", (panel, window) => {
                panel.ContentStep.Contents.Single(option => option.Name.Key == "PrintAndExport_content_" + content).IsSelected = true;
                Open(panel, window, RecipeStep.Format);
                Select(format);
                foreach (Control control in FindControls())
                    Change(control);
                Assert.That(string.Join(", ", FindControls().Select(Describe)), Is.EqualTo(expected));
                Select(other);
                Select(format);
                Assert.That(string.Join(", ", FindControls().Select(Describe)), Is.EqualTo(expected));

                void Select(PrintFormat selected)
                {
                    panel.FormatTab.Groups.SelectMany(group => group.Options).Single(option => option.Name.Key == "PrintAndExport_format_" + selected).IsSelected = true;
                    window.UpdateLayout();
                }

                Control[] FindControls() => window.GetVisualDescendants().OfType<FormatSettingsTabView>().SelectMany(FindSettings).ToArray();
            });

            static void Change(Control control)
            {
                switch (control) {
                    case ComboBox { IsEditable: true } editable: editable.Text = "345"; break;
                    case ComboBox list: list.SelectedIndex = (list.SelectedIndex + 1) % list.ItemCount; break;
                    case NumericUpDown number: number.Value = 37; break;
                    case CheckBox checkBox: checkBox.IsChecked = !checkBox.IsChecked; break;
                    case TextBox text: text.Text = "XY"; break;
                }
            }

            static string Describe(Control control)
            {
                return control.Name + ": " + control switch {
                    ComboBox { IsEditable: true } editable => editable.Text,
                    ComboBox list => list.SelectedIndex,
                    NumericUpDown number => number.Value,
                    CheckBox checkBox => checkBox.IsChecked,
                    TextBox text => text.Text,
                    _ => null,
                };
            }
        }

        /// <summary>
        /// The user writes a setting of a format, goes to the next format with Tab and selects it with Space, and comes back in the same way. The settings go
        /// from format to format, the focus stays at the format, and the setting has the value that the user wrote.
        /// </summary>
        [Test]
        public Task WrittenSettingStaysWhileAnotherFormatIsSelected()
        {
            return RunAsync("en", (panel, window) => {
                Open(panel, window, RecipeStep.Format);
                SelectWithTheKeyboard(PrintFormat.Jpeg);
                TextBox quality = FindTextOf(Find<NumericUpDown>(window, "imageQualityUpDown"));
                PressUntil(window, PhysicalKey.Tab, quality);
                quality.SelectAll();
                window.KeyTextInput("55");
                SelectWithTheKeyboard(PrintFormat.Gif);
                Assert.That((panel.FormatTab.FormatSettings.ImageQuality, window.GetVisualDescendants().OfType<NumericUpDown>().Any(control => control.IsEffectivelyVisible)), Is.EqualTo((55M, false)));
                SelectWithTheKeyboard(PrintFormat.Jpeg, RawInputModifiers.Shift);
                Assert.That((FindTextOf(Find<NumericUpDown>(window, "imageQualityUpDown")).Text, panel.FormatTab.FormatSettings.ImageQuality), Is.EqualTo(("55", 55M)));

                void SelectWithTheKeyboard(PrintFormat format, RawInputModifiers modifiers = RawInputModifiers.None)
                {
                    PrintAndExportOption option = panel.FormatTab.Groups.SelectMany(group => group.Options).Single(candidate => candidate.Name.Key == "PrintAndExport_format_" + format);
                    RadioButton button = FindView(window, option).GetVisualDescendants().OfType<RadioButton>().First();
                    PressUntil(window, PhysicalKey.Tab, button, modifiers);
                    Press(window, PhysicalKey.Space);
                    window.UpdateLayout();
                    Assert.That((option.IsSelected, FindFocus(window)), Is.EqualTo((true, (Control)button)), format.ToString());
                }

                static TextBox FindTextOf(NumericUpDown field) => field.GetVisualDescendants().OfType<TextBox>().First();
            });
        }

        /// <summary>An option that the recipe cannot have is gray, and the sentence that tells what it needs is below it, indented as the name of the option.</summary>
        /// <param name="language">The language of the user interface.</param>
        /// <param name="needOfTiff">What the TIFF needs in a recipe for a display.</param>
        /// <param name="needOfCourses">What the selected courses need in a recipe that has decided IOF XML.</param>
        [TestCase("en", "Available when the presentation device is a printer.", "The format is decided: IOF XML.")]
        [TestCase("fi", "Käytettävissä, kun esityslaite on tulostin.", "Muodoksi on päätetty IOF XML.")]
        public Task GrayOptionTellsWhatItNeeds(string language, string needOfTiff, string needOfCourses)
        {
            return RunAsync(language, (panel, window) => {
                FindDevice(panel, PresentationDevice.Display).IsSelected = true;
                Open(panel, window, RecipeStep.Format);
                AssertGray(FindFormat("SeparatedTiff"), needOfTiff);

                panel.ContentStep.Contents.Single(option => option.Name.Key == "PrintAndExport_content_Courses").IsSelected = true;
                FindFormat("IofXml").IsSelected = true;
                Open(panel, window, RecipeStep.Content);
                AssertGray(panel.ContentStep.SelectedCoursesOption, needOfCourses);
                Assert.That(Find<CheckBox>(window, "allControlsCheckBox").IsEffectivelyVisible, Is.False, "IOF XML always has all the controls");

                PrintAndExportOption FindFormat(string format) => panel.FormatTab.Groups.SelectMany(group => group.Options).Single(option => option.Name.Key == "PrintAndExport_format_" + format);

                void AssertGray(PrintAndExportOption option, string need)
                {
                    PrintAndExportOptionView view = FindView(window, option);
                    Assert.That(view.GetVisualDescendants().OfType<RadioButton>().Single().IsEffectivelyEnabled, Is.False, need);
                    AssertBelowOption(window, view.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == need), option);
                }
            });
        }

        /// <summary>When the application asks the model, the folder and a setting of the format without the device, the connection and the format, each is without its option.</summary>
        [Test]
        public Task PartIsAloneWithoutItsOption()
        {
            return RunAsync("en", (panel, window) => {
                panel.DestinationTab.TargetDevice.DeviceQuestion.IsAsked = true;
                panel.DestinationTab.Files.Folder.FolderQuestion.IsAsked = true;
                panel.FormatTab.FormatSettings.MapContentQuestion.IsAsked = true;
                panel.ToggleAllStepsCommand.Execute(null);
                Assert.That(panel.ShownSteps, Is.EqualTo(new[] { panel.Steps[(int)RecipeStep.Destination], panel.Steps[(int)RecipeStep.Format] }));
                AssertAlone<TargetDeviceTabView>(RecipeStep.Destination, "devicesComboBox");
                AssertAlone<OutputFolderTabView>(RecipeStep.Destination, "folderPathTextBox");
                Assert.That(window.GetVisualDescendants().OfType<RecipeQuestionView>().Where(view => view.IsEffectivelyVisible).Select(view => view.Question!.Question), Is.EqualTo(new[] { RecipeQuestion.TargetDevice, RecipeQuestion.Folder }));
                AssertAlone<FormatSettingsTabView>(RecipeStep.Format, "mapContentCheckBox");

                void AssertAlone<TView>(RecipeStep step, string control) where TView : Control
                {
                    Open(panel, window, step);
                    Assert.That((window.GetVisualDescendants().OfType<TView>().Single().IsEffectivelyVisible, Find<Control>(window, control).IsEffectivelyVisible), Is.EqualTo((true, true)), step.ToString());
                    Assert.That(window.GetVisualDescendants().OfType<PrintAndExportOptionView>().Where(option => option.IsEffectivelyVisible), Is.Empty, step.ToString());
                }
            });
        }

        // ===== Helpers =====

        // Finds the controls of the settings that the user sees.
        private static IEnumerable<Control> FindSettings(FormatSettingsTabView view)
        {
            return view.GetVisualDescendants().OfType<Control>().Where(control => control.IsEffectivelyVisible && control.Name != null && control.TemplatedParent == null);
        }

        private static PrintAndExportOptionView FindView(Window window, PrintAndExportOption option)
        {
            return window.GetVisualDescendants().OfType<PrintAndExportOptionView>().Single(view => view.DataContext == option);
        }

        private static double FindTop(Window window, Control control)
        {
            return control.TranslatePoint(default, window)!.Value.Y;
        }
    }
}
