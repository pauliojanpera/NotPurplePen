using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PurplePen
{
    using PurplePen.MapModel;

    // A recipe: a named set of choices that makes one output of the map and the courses, pages for a printer or files. It has the values
    // of each step (RecipeStep), and tells which steps the application asks at the run. The values of an asked step are the last answer,
    // which the application suggests. A recipe has nothing of an event: a request gets the courses and the name of the file from the
    // event. It names its destination by the identifier, as a request does. It does not change after it is made.
    public sealed record Recipe
    {
        // The identifiers of the preset recipes.
        public const string PlatePrintingId = "plate-printing";
        public const string ProcessTonesId = "process-tones";
        public const string ScreenedLaserPrintingId = "screened-laser-printing";

        // The settings of the routes by the steps to which they belong.
        private static readonly ILookup<RecipeStep, PropertyInfo> settingsOfSteps = typeof(RouteSettings).GetProperties().ToLookup(setting => setting.Name switch {
            nameof(RouteSettings.Paper) or nameof(RouteSettings.CropsLargePrintArea) or nameof(RouteSettings.TurnsWidePage) => RecipeStep.Page,
            nameof(RouteSettings.TargetDevice) => RecipeStep.Destination,
            nameof(RouteSettings.Copies) or nameof(RouteSettings.PauseAfterCourse) or nameof(RouteSettings.FileDivision)
                or nameof(RouteSettings.Folder) or nameof(RouteSettings.OtherFolder) or nameof(RouteSettings.Subfolder) or nameof(RouteSettings.HasEventSubfolder)
                or nameof(RouteSettings.FileNamePrefix) or nameof(RouteSettings.PrefixIsEventFileName) or nameof(RouteSettings.FileName) => RecipeStep.JobAndFiles,
            _ => RecipeStep.Format,
        });

        private readonly ContentSettings contentSettings = new ContentSettings();
        private readonly RouteSettings routeSettings = new RouteSettings();
        private readonly IReadOnlyList<RecipeStep> askedSteps = Array.Empty<RecipeStep>();

        // The identifier of a preset recipe, which the application has, or null for a recipe of the user.
        public string Id { get; init; }

        // The name of a recipe of the user, or null for a preset recipe, whose name is a text of the user interface. A new recipe that the
        // user has not saved has neither.
        public string Name { get; init; }

        // Is the recipe that of a command of the menu, which goes away after one run? The user can save it by a name.
        [JsonIgnore]
        public bool IsForOneRun { get; init; }

        // What tells the recipe from all the others.
        [JsonIgnore]
        public string Key {
            get { return IsForOneRun ? "one-run:" : (Id != null) ? "application:" + Id : "user:" + Name; }
        }

        // The name that the user sees, or null for a new recipe.
        [JsonIgnore]
        public string DisplayName {
            get {
                switch (Id) {
                    case PlatePrintingId: return MiscText.PlatePrintingRecipeName;
                    case ProcessTonesId: return MiscText.ProcessTonesRecipeName;
                    case ScreenedLaserPrintingId: return MiscText.ScreenedRecipeName;
                    default: return Name;
                }
            }
        }

        // ===== The look: what the map view shows of the recipe =====

        // The presentation of the recipe. It has the depth reduction methods while NotPurplePen makes the dots. A presentation that has
        // methods gives them to the recipe.
        [JsonIgnore]
        public MapPresentation Look {
            get {
                return (LookWithoutMethods.Rasterizer == PresentationRasterizer.NotPurplePen) ? LookWithoutMethods with { DepthReductionMethods = DepthReductionMethods }
                                                                                              : LookWithoutMethods;
            }
            init {
                LookWithoutMethods = value with { DepthReductionMethods = DepthReductionMethods.None };
                if (!value.DepthReductionMethods.IsEmpty)
                    DepthReductionMethods = value.DepthReductionMethods;
            }
        }

        [JsonInclude, JsonPropertyName(nameof(Look))]
        private MapPresentation LookWithoutMethods { get; init; } = new MapPresentation();

        // The depth reduction methods. The recipe keeps them also while the device makes the dots.
        public DepthReductionMethods DepthReductionMethods { get; init; } = DepthReductionMethods.None;

        // ===== The content =====

        public PrintContent Content { get; init; }

        public ContentSettings ContentSettings {
            get { return contentSettings.Clone(); }
            init { contentSettings = value?.Clone(); }
        }

        // Are all the controls among the courses? A recipe that does not ask its content takes all the courses.
        public bool HasAllControls { get; init; }

        // ===== The destination and the format =====

        public string Destination { get; init; }
        public PrintFormat Format { get; init; }

        // The settings of the routes. The recipe keeps also those that its route does not take, as the user can answer with another
        // destination or format. A route has its default for a setting that is null.
        public RouteSettings RouteSettings {
            get { return routeSettings.Clone(); }
            init {
                routeSettings = value?.Clone();
                if (routeSettings != null)
                    routeSettings.FileName = null;      // The name of a file belongs to an event.
            }
        }

        // ===== The questions =====

        // The steps that the application asks at the run, in their order.
        public IReadOnlyList<RecipeStep> AskedSteps {
            get { return askedSteps; }
            init { askedSteps = value?.Distinct().Order().ToArray(); }
        }

        // Does the application always ask for a confirmation before the run?
        public bool AsksConfirmation { get; init; }

        // Does the application ask a step at the run?
        // step: the step.
        public bool Asks(RecipeStep step)
        {
            return askedSteps.Contains(step);
        }

        // The recipe that asks a step at the run, or has decided it.
        // step: the step.
        // isAsked: whether the application asks the step.
        public Recipe Ask(RecipeStep step, bool isAsked)
        {
            return this with { AskedSteps = isAsked ? askedSteps.Append(step).ToArray() : askedSteps.Where(asked => asked != step).ToArray() };
        }

        // ===== The values of the steps =====

        // The value of a step that limits the values of other steps: a value of an enumeration, or the identifier of the destination. The
        // choices of the other steps limit nothing, and they have null.
        // step: the step.
        public object GetValue(RecipeStep step)
        {
            switch (step) {
                case RecipeStep.Content: return Content;
                case RecipeStep.Medium: return Look.Medium;
                case RecipeStep.MapColors: return Look.MapColors;
                case RecipeStep.Colorants: return Look.Colorants;
                case RecipeStep.Rasterizing: return Look.Rasterizer;
                case RecipeStep.Destination: return Destination;
                case RecipeStep.Format: return Format;
                default: return null;
            }
        }

        // The recipe with another value of a step (GetValue).
        // step: the step.
        // value: the value.
        public Recipe WithValue(RecipeStep step, object value)
        {
            switch (step) {
                case RecipeStep.Content: return this with { Content = (PrintContent)value };
                case RecipeStep.Medium: return this with { Look = Look with { Medium = (PresentationMedium)value } };
                case RecipeStep.MapColors: return this with { Look = Look with { MapColors = (PresentationMapColors)value } };
                case RecipeStep.Colorants: return this with { Look = Look with { Colorants = (PresentationColorants)value } };
                case RecipeStep.Rasterizing: return this with { Look = Look with { Rasterizer = (PresentationRasterizer)value } };
                case RecipeStep.Destination: return this with { Destination = (string)value };
                case RecipeStep.Format: return this with { Format = (PrintFormat)value };
                default: return this;
            }
        }

        // The recipe with all the values that a step has in another recipe.
        // other: the other recipe.
        // step: the step.
        public Recipe WithValuesOf(Recipe other, RecipeStep step)
        {
            Recipe changed = WithValue(step, other.GetValue(step));
            switch (step) {
                case RecipeStep.Content:
                    return changed with {
                        ContentSettings = other.ContentSettings, HasAllControls = other.HasAllControls,
                        Look = changed.Look with { HasBaseMap = other.Look.HasBaseMap, HasControlDescriptions = other.Look.HasControlDescriptions },
                    };
                case RecipeStep.MapColors:
                    return changed with { Look = changed.Look with { ShadeTableId = other.Look.ShadeTableId } };
                case RecipeStep.DepthReduction:
                    return changed with { DepthReductionMethods = other.DepthReductionMethods };
                case RecipeStep.Page:
                case RecipeStep.Destination:
                case RecipeStep.Format:
                case RecipeStep.JobAndFiles:
                    RouteSettings settings = RouteSettings;
                    foreach (PropertyInfo setting in FindSettings(step))
                        setting.SetValue(settings, setting.GetValue(other.routeSettings));
                    return changed with { RouteSettings = settings };
                default:
                    return changed;
            }
        }

        // The recipe with a step of another recipe: the values, and whether the application asks them.
        // other: the other recipe.
        // step: the step.
        public Recipe WithStepOf(Recipe other, RecipeStep step)
        {
            return WithValuesOf(other, step).Ask(step, other.Asks(step));
        }

        // Has the recipe the same settings of a step as another recipe?
        // other: the other recipe.
        // step: the step.
        public bool HasSettingsOf(Recipe other, RecipeStep step)
        {
            return FindSettings(step).All(setting => Equals(setting.GetValue(routeSettings), setting.GetValue(other.routeSettings)));
        }

        // The settings of the routes that belong to a step: Page, Destination, Format or JobAndFiles. The others have none.
        // step: the step.
        internal static IEnumerable<PropertyInfo> FindSettings(RecipeStep step)
        {
            return settingsOfSteps[step];
        }

        // ===== The request =====

        // Creates the request that the recipe makes.
        // courses: the courses of the request.
        public PrintAndExportRequest CreateRequest(CourseSelection courses)
        {
            return new PrintAndExportRequest {
                Content = Content, ContentSettings = ContentSettings, Courses = courses, Presentation = (Content == PrintContent.CourseMaps) ? Look : null,
                Destination = Destination, Format = Format, RouteSettings = RouteSettings,
            };
        }

        // Has the recipe what each recipe has? One that another version or a person wrote may lack something.
        public bool IsComplete()
        {
            return (Id == null) != string.IsNullOrWhiteSpace(Name) && LookWithoutMethods?.DepthReductionMethods != null && LookWithoutMethods.IsPossible && DepthReductionMethods != null
                   && contentSettings != null && Destination != null && routeSettings != null && askedSteps != null;
        }

        // Two recipes are equal when they have the same identifier and name, the same values and the same questions. The methods can have large
        // arrays, so they are compared apart from the others.
        public bool Equals(Recipe other)
        {
            return other != null && DepthReductionMethods.Equals(other.DepthReductionMethods) && Describe() == other.Describe();
        }

        public override int GetHashCode()
        {
            return Describe().GetHashCode();
        }

        private string Describe()
        {
            return JsonSerializer.Serialize(this with { DepthReductionMethods = DepthReductionMethods.None }, PrintAndExportJson.Options);
        }
    }
}
