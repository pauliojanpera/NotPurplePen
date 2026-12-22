// PrintAndExportRouteTests.cs
//
// Tests that each route of the print and export dialog does what the old command did: the class of the route gets the same
// settings as from the old dialog with the same choices, and the output is the same. The old commands and their dialogs are
// still in the main window's view model, so the tests run them with their dialogs answered, and run the print and export
// dialog with the same choices on the same event.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NUnit.Framework;
using PurplePen;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Compares the settings that the class of each route gets from the old dialog and from the print and export dialog. The user
    /// cancels each dialog, so the tests share an event.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class PrintAndExportRouteSettingsTests
    {
        private OpenEvent openEvent = null!;

        /// <summary>Opens the event.</summary>
        [OneTimeSetUp]
        public async Task OpenTheEvent()
        {
            openEvent = await OpenEvent.OpenAsync();
        }

        /// <summary>Closes the event.</summary>
        [OneTimeTearDown]
        public void CloseTheEvent()
        {
            openEvent.Dispose();
        }

        /// <summary>Each route template has a case, so that a new route needs one.</summary>
        [Test]
        public void EachRouteIsCompared()
        {
            Assert.That(RouteCase.All.Select(route => (route.Start.Content, route.Route)).Distinct(), Is.EquivalentTo(RouteTemplate.All.Select(template => (template.Content, template.Id))));
        }

        /// <summary>The class of the route gets the settings that it gets from the old dialog, when the user changes nothing.</summary>
        /// <param name="route">The route.</param>
        [TestCaseSource(typeof(RouteCase), nameof(RouteCase.All))]
        public async Task RequestHasTheDefaultsOfTheOldDialog(RouteCase route)
        {
            await CompareSettingsAsync(route, choices: null);
        }

        /// <summary>The class of the route gets the settings that it gets from the old dialog with the same choices.</summary>
        /// <param name="route">The route.</param>
        [TestCaseSource(typeof(RouteCase), nameof(RouteCase.All))]
        public async Task RequestHasTheChoicesOfTheOldDialog(RouteCase route)
        {
            await CompareSettingsAsync(route, new DialogChoices(openEvent, "files", Id<Course>.None, openEvent.FindCourse("Course 1"), openEvent.FindCourse("Relay")));
        }

        // Compares the settings that the class of the route gets from the old dialog and from the new one.
        // route: the route.
        // choices: the choices that the user makes in both dialogs, or null when the user changes nothing.
        private async Task CompareSettingsAsync(RouteCase route, DialogChoices? choices)
        {
            openEvent.Printing = new StandInPrinting(route.PrintUsingPdf);

            string? oldSettings = null;
            openEvent.Answer = dialog => {
                if (choices != null ? route.ChooseInOldDialog(dialog, choices) : route.ChooseFormatInOldDialog(dialog))
                    oldSettings = Describe(route.ReadOldSettings(dialog));
                return Task.FromResult(false);
            };
            await route.OldCommand(openEvent.ViewModel).ExecuteAsync(null);
            Assert.That(oldSettings, Is.Not.Null, "the old dialog opens");

            string? newSettings = null;
            openEvent.Answer = dialog => {
                PrintAndExportDialogViewModel printAndExport = (PrintAndExportDialogViewModel)dialog;
                if (choices != null)
                    route.ChooseInNewDialog(printAndExport, choices);
                else
                    route.ChooseFormatInNewDialog(printAndExport);
                PrintAndExportRequest request = printAndExport.CreateRequest();
                Assert.That(request.Route, Is.EqualTo(route.Route));

                object classSettings = openEvent.CreateRunner().CreateExecutor(request).ClassSettings;
                newSettings = Describe((request.RouteSettings.Paper != null) ? (classSettings, request.RouteSettings.Paper) : classSettings);
                return Task.FromResult(false);
            };
            await openEvent.ViewModel.PrintAndExportCommand.ExecuteAsync(route.Start);
            Assert.That(newSettings, Is.EqualTo(oldSettings));
        }

        /// <summary>Describes settings: each field and property in its own line.</summary>
        /// <param name="settings">The settings.</param>
        internal static string Describe(object? settings)
        {
            StringBuilder description = new StringBuilder();
            Append("", settings);
            return description.ToString();

            void Append(string name, object? value)
            {
                switch (value) {
                    case null or IConvertible:
                        description.Append(name).Append(" = ").Append(Convert.ToString(value, CultureInfo.InvariantCulture)).Append('\n');
                        break;
                    case IDictionary dictionary:
                        foreach (DictionaryEntry entry in dictionary)
                            Append(name + "[" + entry.Key + "]", entry.Value);
                        break;
                    case IEnumerable values:
                        description.Append(name).Append(" = ").Append(string.Join(", ", values.Cast<object>())).Append('\n');
                        break;
                    default:
                        const BindingFlags instanceMembers = BindingFlags.Public | BindingFlags.Instance;
                        foreach (FieldInfo field in value.GetType().GetFields(instanceMembers).OrderBy(field => field.Name))
                            Append(name + "." + field.Name, field.GetValue(value));
                        foreach (PropertyInfo property in value.GetType().GetProperties(instanceMembers).Where(property => property.GetIndexParameters().Length == 0).OrderBy(property => property.Name))
                            Append(name + "." + property.Name, property.GetValue(value));
                        break;
                }
            }
        }
    }

    /// <summary>
    /// Compares the pages that each route prints, or the files that it writes, with those of the old command.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class PrintAndExportRouteOutputTests
    {
        private OpenEvent openEvent = null!;

        /// <summary>Opens the event.</summary>
        [OneTimeSetUp]
        public async Task OpenTheEvent()
        {
            openEvent = await OpenEvent.OpenAsync();
        }

        /// <summary>Closes the event.</summary>
        [OneTimeTearDown]
        public void CloseTheEvent()
        {
            openEvent.Dispose();
        }

        /// <summary>The dialog prints the pages or writes the files that the old command does with the same choices.</summary>
        /// <param name="route">The route.</param>
        [TestCaseSource(typeof(RouteCase), nameof(RouteCase.All))]
        public async Task RequestHasTheOutputOfTheOldCommand(RouteCase route)
        {
            StandInPrinting printing = openEvent.Printing = new StandInPrinting(route.PrintUsingPdf);
            openEvent.Messages.Clear();

            DialogChoices oldChoices = new DialogChoices(openEvent, route + " old", openEvent.FindCourse("Exchg"));
            openEvent.Answer = dialog => {
                bool isOfRoute = route.ChooseInOldDialog(dialog, oldChoices);
                if (dialog is FileSaveViewModel save)
                    save.SelectedFile = Path.Combine(oldChoices.Folder, DialogChoices.FileName + "." + save.DefaultExtension);
                return Task.FromResult(isOfRoute || dialog is FileSaveViewModel);
            };
            await route.OldCommand(openEvent.ViewModel).ExecuteAsync(null);
            List<string> oldJobs = printing.Jobs.ToList();
            printing.Jobs.Clear();

            DialogChoices newChoices = new DialogChoices(openEvent, route + " new", openEvent.FindCourse("Exchg"));
            openEvent.Answer = async dialog => {
                PrintAndExportDialogViewModel printAndExport = (PrintAndExportDialogViewModel)dialog;
                bool isCompleted = false;
                printAndExport.Completed += () => isCompleted = true;
                route.ChooseInNewDialog(printAndExport, newChoices);
                Assert.That(printAndExport.Findings.Where(finding => finding.IsObstacle).Select(finding => finding.Text), Is.Empty);
                await printAndExport.RunCommand.ExecuteAsync(null);
                Assert.That(isCompleted, Is.True);
                return true;
            };
            await openEvent.ViewModel.PrintAndExportCommand.ExecuteAsync(route.Start);

            Assert.That(openEvent.Messages, Is.Empty);
            Dictionary<string, string> oldFiles = DescribeFiles(oldChoices.Folder);
            Assert.That(oldJobs.Count + oldFiles.Count, Is.GreaterThan(0), "the old command prints or writes something");
            Assert.That(string.Join("\n", oldJobs.Concat(oldFiles.Values)), Does.Not.Contain("blank"));
            Assert.That(printing.Jobs, Is.EqualTo(oldJobs));
            Assert.That(DescribeFiles(newChoices.Folder), Is.EquivalentTo(oldFiles));
        }

        // The files in a folder as text or as Base64, without the times at which they were written.
        // folder: the folder.
        private static Dictionary<string, string> DescribeFiles(string folder)
        {
            return Directory.GetFiles(folder).ToDictionary(file => Path.GetFileName(file), file => {
                byte[] content = File.ReadAllBytes(file);
                return (Path.GetExtension(file) is ".xml" or ".pdf") ? Regex.Replace(Encoding.UTF8.GetString(content), "createTime=\"[^\"]*\"|<ModifyDate.*?</ModifyDate>", "", RegexOptions.Singleline)
                                                                      : Convert.ToBase64String(content);
            });
        }
    }
}
