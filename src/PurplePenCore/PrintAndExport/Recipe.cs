using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PurplePen
{
    using PurplePen.MapModel;

    // A recipe: a named set of choices that makes one output of the map and the courses, pages for a printer or files. It has an answer to
    // each question (RecipeQuestion), and tells which questions the application asks at the run. The answer to an asked question is the last
    // one, which the application suggests. A recipe has nothing of an event: a request gets the courses and the name of the file from the
    // event. It does not change after it is made.
    public sealed record Recipe
    {
        // The identifiers of the preset recipes.
        public const string PlatePrintingId = "plate-printing";
        public const string ProcessTonesId = "process-tones";
        public const string ScreenedLaserPrintingId = "screened-laser-printing";

        // The settings of the contents and those of the routes, by the questions to which they belong.
        private static readonly ILookup<RecipeQuestion, PropertyInfo> settingsOfContents = GroupByQuestions(typeof(ContentSettings)), settingsOfRoutes = GroupByQuestions(typeof(RouteSettings));

        private readonly ContentSettings contentSettings = new ContentSettings();
        private readonly RouteSettings routeSettings = new RouteSettings();
        private readonly IReadOnlyList<RecipeQuestion> askedQuestions = Array.Empty<RecipeQuestion>();

        // Group the settings by their questions. A setting that is not here has the name of its question.
        private static ILookup<RecipeQuestion, PropertyInfo> GroupByQuestions(Type settings)
        {
            return settings.GetProperties().ToLookup(setting => setting.Name switch {
                nameof(ContentSettings.HasMapExchangesOnOneMap) => RecipeQuestion.CourseDrawing,
                nameof(ContentSettings.DescriptionLayout) or nameof(ContentSettings.DescriptionCount) => RecipeQuestion.DescriptionCopies,
                nameof(ContentSettings.DescriptionKind) or nameof(ContentSettings.DescriptionLineSize) => RecipeQuestion.DescriptionAppearance,
                nameof(ContentSettings.PunchBoxSize) => RecipeQuestion.PunchCardAppearance,
                nameof(RouteSettings.CropsLargePrintArea) => RecipeQuestion.LargePrintArea,
                nameof(RouteSettings.TurnsWidePage) => RecipeQuestion.WidePage,
                nameof(RouteSettings.SvgJpegQuality) => RecipeQuestion.SvgBitmaps,
                nameof(RouteSettings.SvgIsCompressed) => RecipeQuestion.SvgCompression,
                nameof(RouteSettings.SvgPatternsAsShapes) => RecipeQuestion.SvgPatterns,
                nameof(RouteSettings.MapFileFormat) => RecipeQuestion.MapFileVersion,
                nameof(RouteSettings.PauseAfterCourse) => RecipeQuestion.Pauses,
                nameof(RouteSettings.FileNamePrefix) or nameof(RouteSettings.PrefixIsEventFileName) or nameof(RouteSettings.FileName) => RecipeQuestion.FileNames,
                nameof(RouteSettings.OutputFolder) => RecipeQuestion.Folder,
                _ => Enum.Parse<RecipeQuestion>(setting.Name),
            });
        }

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

        // The presentation of the recipe. It has the courses and the map that the content has, also the map that the open event lacks, and the depth
        // reduction methods while NotPurplePen makes the dots. A presentation that has methods gives them to the recipe.
        [JsonIgnore]
        public MapPresentation Look {
            get {
                return OwnLook with {
                    HasCourses = Content != PrintContent.Map, HasMap = Content != PrintContent.Courses || IsMapMissing,
                    DepthReductionMethods = (OwnLook.Rasterizer == PresentationRasterizer.NotPurplePen) ? DepthReductionMethods : DepthReductionMethods.None,
                };
            }
            init {
                OwnLook = value with { HasCourses = true, HasMap = true, DepthReductionMethods = DepthReductionMethods.None };
                if (!value.DepthReductionMethods.IsEmpty)
                    DepthReductionMethods = value.DepthReductionMethods;
            }
        }

        // The look without what other properties of the recipe tell.
        [JsonInclude, JsonPropertyName(nameof(Look))]
        private MapPresentation OwnLook { get; init; } = new MapPresentation();

        // The depth reduction methods. The recipe keeps them also while the device makes the dots.
        public DepthReductionMethods DepthReductionMethods { get; init; } = DepthReductionMethods.None;

        // ===== The content =====

        // What goes out. In an event without a map, it is the courses alone when the recipe has the map too (IsMapMissing).
        public PrintContent Content { get; init; }

        // Has the recipe the map beside the courses although the open event has none? RecipeSelection tells it.
        [JsonIgnore]
        public bool IsMapMissing { get; private init; }

        public ContentSettings ContentSettings {
            get { return contentSettings.Clone(); }
            init { contentSettings = value?.Clone(); }
        }

        // Are all the controls among the courses? A recipe that does not ask the courses takes all of them.
        public bool HasAllControls { get; init; }

        // ===== The destination and the format =====

        // The destination: the device on which the output is seen, and the connection to it. A recipe in the user settings always tells them.
        [JsonRequired]
        public PresentationDevice PresentationDevice { get; init; }
        [JsonRequired]
        public DeviceConnection Connection { get; init; }
        public PrintFormat Format { get; init; }

        // The settings of the routes. The recipe keeps also those that its route does not take, as the user can answer with another
        // connection or format. A route has its default for a setting that is null.
        public RouteSettings RouteSettings {
            get { return routeSettings.Clone(); }
            init {
                routeSettings = value?.Clone();
                if (routeSettings != null)
                    routeSettings.FileName = null;      // The name of a file belongs to an event.
            }
        }

        // ===== The questions =====

        // The questions that the application asks at the run, in their order. A recipe in the user settings always tells them.
        [JsonRequired]
        public IReadOnlyList<RecipeQuestion> AskedQuestions {
            get { return askedQuestions; }
            init { askedQuestions = value?.Distinct().Order().ToArray(); }
        }

        // The questions whose answers belong to the open event, as single courses do. A recipe cannot decide them, so the application asks them,
        // also when they are not among the asked questions. RecipeSelection tells them.
        [JsonIgnore]
        public IReadOnlyCollection<RecipeQuestion> QuestionsOfEvent { get; init; } = Array.Empty<RecipeQuestion>();

        // Does the application always ask for a confirmation before the run?
        public bool AsksConfirmation { get; init; }

        // Does the application ask a question at the run?
        // question: the question.
        public bool Asks(RecipeQuestion question)
        {
            return askedQuestions.Contains(question) || QuestionsOfEvent.Contains(question);
        }

        // The recipe that asks a question at the run, or has decided it.
        // question: the question.
        // isAsked: whether the application asks the question.
        public Recipe Ask(RecipeQuestion question, bool isAsked)
        {
            return this with { AskedQuestions = isAsked ? askedQuestions.Append(question).ToArray() : askedQuestions.Where(asked => asked != question).ToArray() };
        }

        // The recipe without the open event. It asks the questions whose answers belong to the event, and has the map that the event lacks.
        public Recipe WithoutEvent()
        {
            return WithMapOfEvent(true) with { AskedQuestions = askedQuestions.Concat(QuestionsOfEvent).ToArray(), QuestionsOfEvent = Array.Empty<RecipeQuestion>() };
        }

        // The recipe in an event that has a map, or in one that has none. Without a map, the courses go out alone when the format takes them alone.
        // hasMap: whether the event has a map.
        public Recipe WithMapOfEvent(bool hasMap)
        {
            bool isMapMissing = !hasMap && (IsMapMissing || Content == PrintContent.CoursesAndMap) && PrintRoute.Find(PrintContent.Courses, Connection, Format) != null;
            if (isMapMissing == IsMapMissing)
                return this;
            return this with { Content = isMapMissing ? PrintContent.Courses : PrintContent.CoursesAndMap, IsMapMissing = isMapMissing };
        }

        // ===== The answers =====

        // The answer to a question whose answers and those to other questions limit each other: a value of an enumeration. The others have null. The
        // selected courses are an answer of the event. The number of the files is one that the format allows, and it is null when no courses go into files.
        // question: the question.
        public object GetValue(RecipeQuestion question)
        {
            switch (question) {
                case RecipeQuestion.Content: return Content;
                case RecipeQuestion.Courses: return QuestionsOfEvent.Contains(RecipeQuestion.Courses) ? CourseRange.SelectedCourses : CourseRange.AllCourses;
                case RecipeQuestion.PresentationDevice: return PresentationDevice;
                case RecipeQuestion.Connection: return Connection;
                case RecipeQuestion.FileDivision: return PrintRoute.Find(Content, Connection, Format)?.FindFileDivision(Content, routeSettings);
                case RecipeQuestion.Format: return Format;
                case RecipeQuestion.Medium: return Look.Medium;
                case RecipeQuestion.MapColors: return Look.MapColors;
                case RecipeQuestion.Colorants: return Look.Colorants;
                case RecipeQuestion.Rasterizing: return Look.Rasterizer;
                default: return null;
            }
        }

        // The recipe with another answer to a question that has a value (GetValue).
        // question: the question.
        // value: the answer.
        public Recipe WithValue(RecipeQuestion question, object value)
        {
            switch (question) {
                case RecipeQuestion.Content: return this with { Content = (PrintContent)value, IsMapMissing = false };
                case RecipeQuestion.Courses:
                    IEnumerable<RecipeQuestion> others = QuestionsOfEvent.Where(other => other != RecipeQuestion.Courses);
                    return this with { QuestionsOfEvent = (((CourseRange)value == CourseRange.SelectedCourses) ? others.Append(RecipeQuestion.Courses) : others).Order().ToArray() };
                case RecipeQuestion.PresentationDevice: return this with { PresentationDevice = (PresentationDevice)value };
                case RecipeQuestion.Connection: return this with { Connection = (DeviceConnection)value };
                case RecipeQuestion.FileDivision:
                    RouteSettings settings = RouteSettings;
                    settings.FileDivision = (CoursePdfSettings.PdfFileCreation?)value;
                    return this with { RouteSettings = settings };
                case RecipeQuestion.Format: return this with { Format = (PrintFormat)value };
                case RecipeQuestion.Medium: return this with { Look = Look with { Medium = (PresentationMedium)value } };
                case RecipeQuestion.MapColors: return this with { Look = Look with { MapColors = (PresentationMapColors)value } };
                case RecipeQuestion.Colorants: return this with { Look = Look with { Colorants = (PresentationColorants)value } };
                case RecipeQuestion.Rasterizing: return this with { Look = Look with { Rasterizer = (PresentationRasterizer)value } };
                default: return this;
            }
        }

        // The recipe with the answer of another recipe to a question.
        // other: the other recipe.
        // question: the question.
        public Recipe WithAnswerOf(Recipe other, RecipeQuestion question)
        {
            switch (question) {
                case RecipeQuestion.Courses:
                    return this with { HasAllControls = other.HasAllControls };
                case RecipeQuestion.CourseDrawing:
                    return WithSettingsOf(other, question) with { Look = Look with { HasControlDescriptions = other.Look.HasControlDescriptions } };
                case RecipeQuestion.Shades:
                    return this with { Look = Look with { ShadeTableId = other.Look.ShadeTableId } };
                case RecipeQuestion.DepthReduction:
                    return this with { DepthReductionMethods = other.DepthReductionMethods };
                default:
                    return WithValue(question, other.GetValue(question)).WithSettingsOf(other, question);
            }
        }

        // The recipe with the settings of another recipe that belong to a question.
        private Recipe WithSettingsOf(Recipe other, RecipeQuestion question)
        {
            ContentSettings settingsOfContent = ContentSettings;
            foreach (PropertyInfo setting in settingsOfContents[question])
                setting.SetValue(settingsOfContent, setting.GetValue(other.contentSettings));
            RouteSettings settingsOfRoute = RouteSettings;
            foreach (PropertyInfo setting in FindSettings(question))
                setting.SetValue(settingsOfRoute, setting.GetValue(other.routeSettings));
            return this with { ContentSettings = settingsOfContent, RouteSettings = settingsOfRoute };
        }

        // The recipe with a question of another recipe: the answer, and whether the application asks it.
        // other: the other recipe.
        // question: the question.
        public Recipe WithQuestionOf(Recipe other, RecipeQuestion question)
        {
            return WithAnswerOf(other, question).Ask(question, other.Asks(question));
        }

        // Has the recipe the same settings of the routes that belong to a question as another recipe?
        // other: the other recipe.
        // question: the question.
        public bool HasSettingsOf(Recipe other, RecipeQuestion question)
        {
            return HaveSameSettings(routeSettings, other.routeSettings, question);
        }

        // Have two settings of a route the same ones that belong to a question?
        // settings, others: the settings.
        // question: the question.
        public static bool HaveSameSettings(RouteSettings settings, RouteSettings others, RecipeQuestion question)
        {
            return FindSettings(question).All(setting => Equals(setting.GetValue(settings), setting.GetValue(others)));
        }

        // The settings of the routes that belong to a question. Some questions have none.
        // question: the question.
        internal static IEnumerable<PropertyInfo> FindSettings(RecipeQuestion question)
        {
            return settingsOfRoutes[question];
        }

        // ===== The request =====

        // Creates the request that the recipe makes.
        // courses: the courses of the request.
        public PrintAndExportRequest CreateRequest(CourseSelection courses)
        {
            return new PrintAndExportRequest {
                Content = Content, ContentSettings = ContentSettings, Courses = courses, Presentation = (PrintRoute.Find(Content, Connection, Format)?.DrawsPresentation == true) ? Look : null,
                PresentationDevice = PresentationDevice, Connection = Connection, Format = Format, RouteSettings = RouteSettings,
            };
        }

        // Has the recipe what each recipe has? One that another version or a person wrote may lack something.
        public bool IsComplete()
        {
            return (Id == null) != string.IsNullOrWhiteSpace(Name) && OwnLook?.DepthReductionMethods != null && OwnLook.IsPossible && DepthReductionMethods != null
                   && contentSettings != null && routeSettings != null && askedQuestions != null;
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
