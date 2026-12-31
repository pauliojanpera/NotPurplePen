// PrintAndExportEventChoices.cs
//
// The last choices that belong to the open event: the courses, and the names of the files. They are in memory only. The other
// choices are in the recipes, and those of the last run on each route in the user settings (PrintAndExportMemory).

using System.Collections.Generic;
using System.Linq;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The courses and the names of the files that the user has selected for each recipe, and those of the last request on each route, which
    /// a command of the menu begins with.
    /// </summary>
    public sealed class PrintAndExportEventChoices
    {
        private readonly EventDB eventDB;
        private readonly Dictionary<(PrintContent Content, string Destination, PrintFormat Format), (CourseSelection Courses, string? FileName)> lastRequests = new();
        private readonly Dictionary<string, CourseSelection?> coursesOfRecipes = new();
        private readonly Dictionary<(string Recipe, PrintContent Content, string Destination, PrintFormat Format), string?> fileNamesOfRecipes = new();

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
        /// Remembers the choices of a request that ran.
        /// </summary>
        /// <param name="request">The request.</param>
        public void Remember(PrintAndExportRequest request)
        {
            lastRequests[(request.Content, request.Destination, request.Format)] = (request.Courses, request.RouteSettings.FileName);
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
        /// Remembers the name that the user has given to the file of a recipe.
        /// </summary>
        /// <param name="recipe">The recipe.</param>
        /// <param name="fileName">The name, without its extension, or null when the user gives none.</param>
        public void Remember(Recipe recipe, string? fileName)
        {
            fileNamesOfRecipes[(recipe.Key, recipe.Content, recipe.Destination, recipe.Format)] = fileName;
        }

        /// <summary>
        /// Finds the questions of a recipe whose answers belong to the event: single courses, and a name that the user has given to the file.
        /// </summary>
        /// <param name="recipe">The recipe.</param>
        public IEnumerable<RecipeQuestion> FindQuestions(Recipe recipe)
        {
            if (FindCourses(recipe) != null)
                yield return RecipeQuestion.Courses;
            if (FindFileName(recipe) != null)
                yield return RecipeQuestion.FileNames;
        }

        /// <summary>
        /// Forgets the answers of the event that are changes of a recipe: those to the questions that the saved recipe has decided.
        /// </summary>
        /// <param name="saved">The recipe as it is saved.</param>
        public void ForgetChanges(Recipe saved)
        {
            if (!saved.Asks(RecipeQuestion.Courses))
                coursesOfRecipes.Remove(saved.Key);
            if (!saved.Asks(RecipeQuestion.FileNames))
                ForgetFileNames(saved);
        }

        private void ForgetFileNames(Recipe recipe)
        {
            foreach ((string Recipe, PrintContent, string, PrintFormat) key in fileNamesOfRecipes.Keys.Where(key => key.Recipe == recipe.Key).ToArray())
                fileNamesOfRecipes.Remove(key);
        }

        /// <summary>
        /// Gives a recipe that the user has saved by another name the courses and the names of the files that it had by the former one.
        /// </summary>
        /// <param name="former">The recipe before the user saved it.</param>
        /// <param name="saved">The recipe with the other name.</param>
        public void Copy(Recipe former, Recipe saved)
        {
            if (former.Key == saved.Key)
                return;

            coursesOfRecipes[saved.Key] = coursesOfRecipes.GetValueOrDefault(former.Key);
            ForgetFileNames(saved);
            foreach (KeyValuePair<(string Recipe, PrintContent Content, string Destination, PrintFormat Format), string?> fileName in fileNamesOfRecipes.Where(fileName => fileName.Key.Recipe == former.Key).ToArray())
                fileNamesOfRecipes[fileName.Key with { Recipe = saved.Key }] = fileName.Value;
        }

        /// <summary>
        /// Begins the recipe of a command of the menu with the courses of the last request on its route, and with the names of the files of the
        /// last requests.
        /// </summary>
        /// <param name="recipe">The recipe.</param>
        /// <returns>The recipe, which has all the controls when the last request on its route had them.</returns>
        public Recipe Begin(Recipe recipe)
        {
            CourseSelection? courses = lastRequests.GetValueOrDefault((recipe.Content, recipe.Destination, recipe.Format)).Courses;
            Remember(recipe, (courses?.IsAllCourses == false || courses?.VariationChoicesPerCourse.Count > 0) ? courses.WithAllControls(false) : null);
            foreach (((PrintContent content, string destination, PrintFormat format), (_, string? fileName)) in lastRequests)
                fileNamesOfRecipes[(recipe.Key, content, destination, format)] = fileName;
            return recipe with { HasAllControls = courses?.HasAllControls ?? recipe.HasAllControls };
        }

        /// <summary>
        /// Finds the courses that the user has selected for a recipe, without those that the event does not have any more.
        /// </summary>
        /// <param name="recipe">The recipe.</param>
        /// <returns>The courses, or null for all the courses, which some formats always have.</returns>
        public CourseSelection? FindCourses(Recipe recipe)
        {
            CourseSelection? courses = coursesOfRecipes.GetValueOrDefault(recipe.Key);
            if (courses == null || !RouteTemplate.All.Any(template => template.Content == recipe.Content && template.Format == recipe.Format && template.TakesSelectedCourses))
                return null;
            return courses.IsAllCourses ? CourseSelection.AllOf(eventDB, courses.HasAllControls, courses.VariationChoicesPerCourse)
                                        : CourseSelection.Of(eventDB, courses.CourseIds.Where(eventDB.IsCoursePresent).ToArray(), courses.VariationChoicesPerCourse);
        }

        /// <summary>
        /// Finds the name that the user has given to the file of a recipe.
        /// </summary>
        /// <param name="recipe">The recipe.</param>
        /// <returns>The name, or null when there is none.</returns>
        public string? FindFileName(Recipe recipe)
        {
            return fileNamesOfRecipes.GetValueOrDefault((recipe.Key, recipe.Content, recipe.Destination, recipe.Format));
        }
    }
}
