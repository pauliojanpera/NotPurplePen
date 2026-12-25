// SettingsDescription.cs
//
// Describes settings as text, so that a test can compare all of them at once.

using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using PurplePen;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Describes the settings that the class of a route gets: each field and property in its own line.
    /// </summary>
    internal static class SettingsDescription
    {
        /// <summary>
        /// Describes settings.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="paper">The paper that goes with them, or null.</param>
        public static string Of(object settings, PrintingPaperSizeWithMargins? paper = null)
        {
            StringBuilder description = new StringBuilder();
            Append(description, "", settings);
            if (paper != null)
                Append(description, "paper", paper);
            return description.ToString();
        }

        /// <summary>
        /// Describes the settings that the class of the route of a request gets, with the paper of the request.
        /// </summary>
        /// <param name="openEvent">The event.</param>
        /// <param name="request">The request.</param>
        public static string Of(OpenEvent openEvent, PrintAndExportRequest request)
        {
            PrintAndExportRunner runner = openEvent.CreateRunner();
            PrintRoute route = runner.FindRoutes(request.Content).Single(candidate => candidate.IsNamed(request.Content, request.Destination, request.Route));
            return Of(runner.CreateExecutor(request).ClassSettings, runner.CompleteSettings(route, request.RouteSettings).Paper);
        }

        // Appends a value with its name, or each of its members.
        private static void Append(StringBuilder description, string name, object? value)
        {
            switch (value) {
                case null or IConvertible:
                    description.Append(name).Append(" = ").Append(Convert.ToString(value, CultureInfo.InvariantCulture)).Append('\n');
                    break;
                case IDictionary dictionary:
                    foreach (DictionaryEntry entry in dictionary)
                        Append(description, name + "[" + entry.Key + "]", entry.Value);
                    break;
                case IEnumerable values:
                    description.Append(name).Append(" = ").Append(string.Join(", ", values.Cast<object>())).Append('\n');
                    break;
                default:
                    const BindingFlags instanceMembers = BindingFlags.Public | BindingFlags.Instance;
                    foreach (FieldInfo field in value.GetType().GetFields(instanceMembers).OrderBy(field => field.Name))
                        Append(description, name + "." + field.Name, field.GetValue(value));
                    foreach (PropertyInfo property in value.GetType().GetProperties(instanceMembers).Where(property => property.GetIndexParameters().Length == 0).OrderBy(property => property.Name))
                        Append(description, name + "." + property.Name, property.GetValue(value));
                    break;
            }
        }
    }
}
