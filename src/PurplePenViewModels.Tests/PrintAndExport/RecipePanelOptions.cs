// RecipePanelOptions.cs
//
// The options of the steps Content, Destination and Format of the recipe panel, as the tests find and select them.

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PurplePen;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Finds and selects the options of the recipe panel by their values.
    /// </summary>
    internal static class RecipePanelOptions
    {
        /// <summary>Finds the options of the formats that the content has by the selected connection, in the order in which the user sees them.</summary>
        /// <param name="panel">The panel.</param>
        public static IEnumerable<PrintAndExportOption> FindFormats(this RecipePanelViewModel panel)
        {
            return panel.FormatTab.Groups.SelectMany(group => group.Options);
        }

        /// <summary>Finds the option of a content.</summary>
        /// <param name="panel">The panel.</param>
        /// <param name="content">The content.</param>
        public static PrintAndExportOption Find(this RecipePanelViewModel panel, PrintContent content)
        {
            return panel.ContentStep.Contents.Single(option => option.Name.Key == "PrintAndExport_content_" + content);
        }

        /// <summary>Finds the option of a presentation device.</summary>
        /// <param name="panel">The panel.</param>
        /// <param name="device">The device.</param>
        public static PrintAndExportOption Find(this RecipePanelViewModel panel, PresentationDevice device)
        {
            return panel.DestinationTab.Devices.Single(option => option.Name.Key == "PrintAndExport_device_" + device);
        }

        /// <summary>Finds the option of a connection.</summary>
        /// <param name="panel">The panel.</param>
        /// <param name="connection">The connection.</param>
        public static PrintAndExportOption Find(this RecipePanelViewModel panel, DeviceConnection connection)
        {
            return panel.DestinationTab.Connections.Single(option => option.Name.Key == "PrintAndExport_connection_" + connection);
        }

        /// <summary>Finds the option of a format that the content has by the selected connection.</summary>
        /// <param name="panel">The panel.</param>
        /// <param name="format">The format.</param>
        public static PrintAndExportOption Find(this RecipePanelViewModel panel, PrintFormat format)
        {
            return panel.FindFormats().Single(option => option.Name.Key == "PrintAndExport_format_" + format);
        }

        /// <summary>Selects an option, which the user can select.</summary>
        /// <param name="option">The option.</param>
        public static void Select(this PrintAndExportOption option)
        {
            Assert.That(option.Obstacle, Is.Null, option.Name.ToString());
            option.IsSelected = true;
            Assert.That(option.IsSelected, Is.True, option.Name.ToString());
        }

        /// <summary>
        /// Presses the flags of the questions that the application asks, so that the recipe has decided them all. A choice then limits only the steps after it.
        /// </summary>
        /// <param name="panel">The panel.</param>
        public static void Decide(this RecipePanelViewModel panel)
        {
            foreach (RecipeQuestionViewModel question in panel.Steps.SelectMany(step => step.Questions).Where(question => question.IsAsked && question.CanChangeFlag).ToArray())
                question.IsAsked = false;
        }

        /// <summary>Selects how many files the courses go into, which the format allows.</summary>
        /// <param name="files">The choices of the files.</param>
        /// <param name="division">The division of the courses into files.</param>
        public static void Select(this ExportFilesTabViewModel files, CoursePdfSettings.PdfFileCreation division)
        {
            files.FileDivision = files.FileDivisions.Single(candidate => candidate.Value == division);
            Assert.That(files.FileDivision.Value, Is.EqualTo(division));
        }

        /// <summary>Selects a content. The courses and the map are parts of one content, and the one that comes is included before the other one goes.</summary>
        /// <param name="panel">The panel.</param>
        /// <param name="content">The content.</param>
        public static void Select(this RecipePanelViewModel panel, PrintContent content)
        {
            panel.Find(content.FindAlternatives()[0]).Select();
            (ContentPart Part, bool IsIncluded)[] parts = { (panel.ContentStep.CoursesPart, content.HasCourses()), (panel.ContentStep.MapPart, content.HasMap()) };
            foreach ((ContentPart part, bool isIncluded) in parts.Where(_ => content.HasCoursesOrMap()).OrderByDescending(part => part.IsIncluded))
                part.IsIncluded = isIncluded;
            Assert.That(panel.Recipe.Content, Is.EqualTo(content));
        }

        /// <summary>Selects a content, a presentation device that goes with a format, the connection of the format, and the format.</summary>
        /// <param name="panel">The panel.</param>
        /// <param name="content">The content.</param>
        /// <param name="format">The format.</param>
        public static void Select(this RecipePanelViewModel panel, PrintContent content, PrintFormat format)
        {
            panel.Select(content);
            PresentationDevice? needed = format switch {
                PrintFormat.MapFile or PrintFormat.IofXml or PrintFormat.Gpx or PrintFormat.Kml => PresentationDevice.None,
                PrintFormat.RouteGadget => PresentationDevice.Display,
                _ => (panel.Recipe.PresentationDevice == PresentationDevice.None) ? PresentationDevice.Printer : null,
            };
            if (needed is PresentationDevice device)
                panel.Find(device).Select();
            panel.Find(ConnectionOf(format)).Select();
            panel.Find(format).Select();
        }

        /// <summary>The connection by which a content goes out in a format.</summary>
        /// <param name="format">The format.</param>
        public static DeviceConnection ConnectionOf(PrintFormat format)
        {
            return (format == PrintFormat.Raster) ? DeviceConnection.Direct : DeviceConnection.File;
        }

        /// <summary>The first presentation device of an output: the printer, unless the files are for a display or have data for another program.</summary>
        /// <param name="content">The content.</param>
        /// <param name="format">The format.</param>
        /// <param name="look">The look, or null for a content that has none.</param>
        public static PresentationDevice DeviceOf(PrintContent content, PrintFormat format, MapPresentation? look)
        {
            if (format is PrintFormat.MapFile or PrintFormat.IofXml or PrintFormat.Gpx or PrintFormat.Kml)
                return PresentationDevice.None;
            bool isForDisplay = format == PrintFormat.RouteGadget || (content.HasCoursesOrMap() && format != PrintFormat.Raster && look?.Medium == PresentationMedium.Display);
            return isForDisplay ? PresentationDevice.Display : PresentationDevice.Printer;
        }

        /// <summary>The recipe with the first presentation device of its output.</summary>
        /// <param name="recipe">The recipe.</param>
        public static Recipe WithDevice(this Recipe recipe)
        {
            return recipe with { PresentationDevice = DeviceOf(recipe.Content, recipe.Format, recipe.Look) };
        }
    }
}
