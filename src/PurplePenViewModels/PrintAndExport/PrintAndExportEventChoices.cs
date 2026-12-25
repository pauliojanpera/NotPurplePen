// PrintAndExportEventChoices.cs
//
// The last choices that belong to the open event: the courses, and the names of the files. They are in memory only. The other
// choices of the print and export dialog are in the user settings (PrintAndExportMemory), and those of the recipes in the recipes.

using System.Collections.Generic;
using System.Linq;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The courses and the name of the file of the last request on each route for the open event, those of the last run of each preset,
    /// and those that the user has selected for each recipe.
    /// </summary>
    public sealed class PrintAndExportEventChoices
    {
        private readonly EventDB eventDB;
        private readonly Dictionary<(PrintContent Content, string Destination, string Route), PrintAndExportRequest> lastRequests = new();
        private readonly Dictionary<string, IReadOnlyList<PrintAndExportRequest>> lastRequestsOfPresets = new();
        private readonly Dictionary<string, CourseSelection?> coursesOfRecipes = new();
        private readonly Dictionary<(string Recipe, string Destination, string Route), string?> fileNamesOfRecipes = new();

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
        /// Remembers the courses that the user has selected for a recipe.
        /// </summary>
        /// <param name="recipe">The recipe.</param>
        /// <param name="courses">The courses, or null for all the courses.</param>
        public void Remember(Recipe recipe, CourseSelection? courses)
        {
            coursesOfRecipes[recipe.Key] = courses;
        }

        /// <summary>
        /// Finds the courses that the user has selected for a recipe, without those that the event does not have any more.
        /// </summary>
        /// <param name="recipe">The recipe.</param>
        /// <returns>The courses, or null for all the courses.</returns>
        public CourseSelection? FindCourses(Recipe recipe)
        {
            return FollowEvent(coursesOfRecipes.GetValueOrDefault(recipe.Key));
        }

        /// <summary>
        /// Remembers the name that the user has given to the file of a recipe.
        /// </summary>
        /// <param name="recipe">The recipe.</param>
        /// <param name="fileName">The name, without its extension.</param>
        public void Remember(Recipe recipe, string? fileName)
        {
            fileNamesOfRecipes[(recipe.Key, recipe.Destination, recipe.Route)] = fileName;
        }

        /// <summary>
        /// Finds the name that the user has given to the file of a recipe.
        /// </summary>
        /// <param name="recipe">The recipe.</param>
        /// <returns>The name, or null when there is none.</returns>
        public string? FindFileName(Recipe recipe)
        {
            return fileNamesOfRecipes.GetValueOrDefault((recipe.Key, recipe.Destination, recipe.Route));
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
