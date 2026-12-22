// PrintAndExportEventChoices.cs
//
// The last choices of the print and export dialog that belong to the open event: the courses, and the names of the files.
// They are in memory only. The other choices are in the user settings (PrintAndExportMemory).

using System.Collections.Generic;
using System.Linq;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The courses and the name of the file of the last request on each route for the open event, and those of the last run of each
    /// preset.
    /// </summary>
    public sealed class PrintAndExportEventChoices
    {
        private readonly EventDB eventDB;
        private readonly Dictionary<(PrintContent Content, string Destination, string Route), PrintAndExportRequest> lastRequests = new();
        private readonly Dictionary<string, IReadOnlyList<PrintAndExportRequest>> lastRequestsOfPresets = new();

        /// <summary>
        /// Creates the choices of an event, which has none yet.
        /// </summary>
        /// <param name="eventDB">The event.</param>
        public PrintAndExportEventChoices(EventDB eventDB)
        {
            this.eventDB = eventDB;
        }

        /// <summary>
        /// Whether the choices belong to an event.
        /// </summary>
        /// <param name="otherEventDB">The event.</param>
        public bool BelongTo(EventDB otherEventDB)
        {
            return ReferenceEquals(eventDB, otherEventDB);
        }

        /// <summary>
        /// Remembers the choices of a request.
        /// </summary>
        /// <param name="request">The request.</param>
        public void Remember(PrintAndExportRequest request)
        {
            lastRequests[(request.Content, request.Destination, request.Route)] = request;
        }

        /// <summary>
        /// Remembers the choices of the requests of a preset.
        /// </summary>
        /// <param name="preset">The preset.</param>
        /// <param name="requests">The requests, which have the same courses.</param>
        public void Remember(PrintAndExportPreset preset, IReadOnlyList<PrintAndExportRequest> requests)
        {
            lastRequestsOfPresets[preset.Key] = requests;
        }

        /// <summary>
        /// Finds the courses of the last request on a route, without those that the event does not have any more. When they
        /// were all the courses, they are now all the courses too.
        /// </summary>
        /// <param name="route">The route.</param>
        /// <returns>The courses, or null when there was no request on the route.</returns>
        public CourseSelection? FindCourses(PrintRoute route)
        {
            return FollowEvent(FindLastRequest(route)?.Courses);
        }

        /// <summary>
        /// Finds the courses of the last run of a preset, as FindCourses finds those of a route.
        /// </summary>
        /// <param name="preset">The preset.</param>
        /// <returns>The courses, or null when the preset has not run.</returns>
        public CourseSelection? FindCourses(PrintAndExportPreset preset)
        {
            return FollowEvent(lastRequestsOfPresets.GetValueOrDefault(preset.Key)?.First().Courses);
        }

        // The courses that the event has now of some courses that it had.
        // courses: the courses, or null.
        private CourseSelection? FollowEvent(CourseSelection? courses)
        {
            if (courses == null)
                return null;
            if (courses.IsAllCourses)
                return CourseSelection.AllOf(eventDB, courses.HasAllControls, courses.VariationChoicesPerCourse);
            return CourseSelection.Of(eventDB, courses.CourseIds.Where(id => id.IsNone || eventDB.IsCoursePresent(id)).ToArray(), courses.VariationChoicesPerCourse);
        }

        /// <summary>
        /// Finds the name of the file of the last request on a route.
        /// </summary>
        /// <param name="route">The route.</param>
        /// <returns>The name, or null when there is none.</returns>
        public string? FindFileName(PrintRoute route)
        {
            return FindLastRequest(route)?.RouteSettings.FileName;
        }

        /// <summary>
        /// Finds the name of the file of an output in the last run of a preset.
        /// </summary>
        /// <param name="preset">The preset.</param>
        /// <param name="route">The route of the output.</param>
        /// <returns>The name, or null when there is none.</returns>
        public string? FindFileName(PrintAndExportPreset preset, PrintRoute route)
        {
            return lastRequestsOfPresets.GetValueOrDefault(preset.Key)?.FirstOrDefault(request => route.IsNamed(request.Content, request.Destination, request.Route))?.RouteSettings.FileName;
        }

        private PrintAndExportRequest? FindLastRequest(PrintRoute route)
        {
            return lastRequests.GetValueOrDefault((route.Template.Content, route.Destination.Id, route.Id));
        }
    }
}
