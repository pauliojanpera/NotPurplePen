// PrintContentTabViewModel.cs
//
// The tab What of the print and export dialog: the content, its courses and its choices.

using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The tab of the content: the courses, the control descriptions or the punch cards, and the choices of each.
    /// </summary>
    public partial class PrintContentTabViewModel : PrintAndExportTabViewModel
    {
        /// <summary>
        /// Creates the tab of an empty dialog, for the designer.
        /// </summary>
        public PrintContentTabViewModel() : this(new PrintAndExportDialogViewModel())
        {
        }

        /// <summary>
        /// Creates the tab.
        /// </summary>
        /// <param name="dialog">The dialog.</param>
        internal PrintContentTabViewModel(PrintAndExportDialogViewModel dialog) : base(dialog, "contentTab")
        {
            Contents = Enum.GetValues<PrintContent>().Select(content =>
                new PrintAndExportOption(ReferToText("content_" + content), null, () => Dialog.Content == content, () => Dialog.SelectContent(content))).ToArray();
        }

        /// <summary>The contents.</summary>
        public IReadOnlyList<PrintAndExportOption> Contents { get; }

        // ===== The courses =====

        /// <summary>
        /// Raised before the dialog uses the courses. The view gives the ones of its course selector (SelectCourses), which tells
        /// of no change of the variations.
        /// </summary>
        public event Action? ReadingCourses;

        /// <summary>The event, or null in the designer.</summary>
        public EventDB? EventDB => Dialog.Controller?.GetEventDB();

        /// <summary>The selected courses.</summary>
        public CourseSelection Courses => Dialog.Courses;

        /// <summary>Whether the route takes some of the courses. If not, it takes the whole event.</summary>
        public bool HasCourseSelection => Template.CourseChoices.HasFlag(CourseChoices.Selection);

        /// <summary>Whether the route takes some of the variations of a course.</summary>
        public bool HasVariationSelection => Template.CourseChoices.HasFlag(CourseChoices.Variations);

        /// <summary>
        /// Selects the courses of the content.
        /// </summary>
        /// <param name="courseIds">The courses, where None is all the controls.</param>
        /// <param name="variationChoicesPerCourse">The variations of each course.</param>
        public void SelectCourses(Id<Course>[] courseIds, Dictionary<Id<Course>, VariationChoices> variationChoicesPerCourse)
        {
            if (EventDB != null)
                Dialog.Courses = CourseSelection.Of(EventDB, courseIds, variationChoicesPerCourse);
        }

        /// <summary>
        /// Reads the courses from the view, when there is one.
        /// </summary>
        internal void ReadCourses()
        {
            ReadingCourses?.Invoke();
        }

        // ===== The choices of the courses =====

        /// <summary>Whether the tab shows the choices of the drawing of the courses.</summary>
        public bool HasDrawingChoices => HasMapExchangeChoice || HasBaseMapChoice || HasControlDescriptionChoice;

        /// <summary>Whether the parts of a course can be on one map: the route can put them there, and the event has a course with parts.</summary>
        public bool HasMapExchangeChoice => Template.CourseChoices.HasFlag(CourseChoices.MapExchangesOnOneMap) && Dialog.Controller?.AnyMultipart() == true;

        /// <summary>Whether the parts of a course with map exchanges are on one map.</summary>
        public bool MapExchangesOnOneMap
        {
            get => Dialog.ContentSettings.MapExchangesOnOneMap;
            set => ChangeChoice(MapExchangesOnOneMap, value, newValue => Dialog.ContentSettings.MapExchangesOnOneMap = newValue);
        }

        /// <summary>Whether the route can leave the base map out.</summary>
        public bool HasBaseMapChoice => Template.CourseChoices.HasFlag(CourseChoices.WithoutBaseMap);

        /// <summary>0 for the course and the map, and 1 for the course only.</summary>
        public int BaseMapIndex
        {
            get => Dialog.ContentSettings.BaseMap ? 0 : 1;
            set => ChangeIndex(BaseMapIndex, value, newIndex => Dialog.ContentSettings.BaseMap = (newIndex == 0));
        }

        /// <summary>Whether the route can leave out the control descriptions that the courses have on the map.</summary>
        public bool HasControlDescriptionChoice => Template.CourseChoices.HasFlag(CourseChoices.WithoutControlDescriptions);

        /// <summary>Whether the control descriptions of the courses are drawn on the map.</summary>
        public bool ControlDescriptions
        {
            get => Dialog.ContentSettings.ControlDescriptions;
            set => ChangeChoice(ControlDescriptions, value, newValue => Dialog.ContentSettings.ControlDescriptions = newValue);
        }

        // ===== The choices of the control descriptions =====

        /// <summary>Whether the content is the control descriptions.</summary>
        public bool IsDescriptions => Dialog.Content == PrintContent.Descriptions;

        /// <summary>The layout of the descriptions, an index of CorePrintingCountKind.</summary>
        public int DescriptionLayoutIndex
        {
            get => (int)Dialog.ContentSettings.DescriptionLayout;
            set {
                ChangeIndex(DescriptionLayoutIndex, value, newIndex => Dialog.ContentSettings.DescriptionLayout = (CorePrintingCountKind)newIndex);
                OnPropertyChanged(nameof(IsDescriptionCountEnabled));
            }
        }

        /// <summary>Whether the layout takes the number of descriptions for each course.</summary>
        public bool IsDescriptionCountEnabled => Dialog.ContentSettings.DescriptionLayout == CorePrintingCountKind.DescriptionCount;

        /// <summary>The least number of descriptions for each course.</summary>
        public decimal DescriptionCount
        {
            get => Dialog.ContentSettings.DescriptionCount;
            set => ChangeChoice(DescriptionCount, value, newValue => Dialog.ContentSettings.DescriptionCount = (int)newValue);
        }

        /// <summary>The kind of the descriptions: 0 for the kind of each course, and then an index of DescriptionKind + 1.</summary>
        public int DescriptionKindIndex
        {
            get => (Dialog.ContentSettings.DescriptionKind is DescriptionKind kind) ? (int)kind + 1 : 0;
            set => ChangeIndex(DescriptionKindIndex, value, newIndex => Dialog.ContentSettings.DescriptionKind = (newIndex == 0) ? null : (DescriptionKind)(newIndex - 1));
        }

        /// <summary>The height of a line of the descriptions, in millimeters.</summary>
        public decimal DescriptionLineSize
        {
            get => (decimal)Dialog.ContentSettings.DescriptionLineSize;
            set => ChangeChoice(DescriptionLineSize, value, newValue => Dialog.ContentSettings.DescriptionLineSize = (float)newValue);
        }

        // ===== The choices of the punch cards =====

        /// <summary>Whether the content is the punch cards.</summary>
        public bool IsPunchCards => Dialog.Content == PrintContent.PunchCards;

        /// <summary>The number of copies of the punch cards.</summary>
        public decimal PunchCardCopies
        {
            get => Dialog.ContentSettings.PunchCardCopies;
            set => ChangeChoice(PunchCardCopies, value, newValue => Dialog.ContentSettings.PunchCardCopies = (int)newValue);
        }

        /// <summary>The size of a box of a punch card, in millimeters.</summary>
        public decimal PunchBoxSize
        {
            get => (decimal)Dialog.ContentSettings.PunchBoxSize;
            set => ChangeChoice(PunchBoxSize, value, newValue => Dialog.ContentSettings.PunchBoxSize = (float)newValue);
        }

        /// <summary>
        /// Shows the dialog of the layout of the punch cards, which changes the event.
        /// </summary>
        [RelayCommand]
        private async Task ShowPunchCardLayout()
        {
            if (Dialog.Controller == null)
                return;

            PunchcardFormat format = Dialog.Controller.GetPunchcardFormat();
            PunchCardLayoutDialogViewModel layout = new PunchCardLayoutDialogViewModel { PunchcardFormat = format };
            if (await Services.DialogService.ShowDialogAsync(layout) && !layout.PunchcardFormat.Equals(format))
                Dialog.Controller.SetPunchcardFormat(layout.PunchcardFormat);
        }

        /// <inheritdoc/>
        protected override IEnumerable<TextReference> DescribeChoices()
        {
            yield return Contents.Single(content => content.IsSelected).Name;

            if (!HasCourseSelection)
                yield return ReferToText("wholeEvent");
            else if (Courses.CourseCount == 1)
                yield return ReferToText("oneCourse");
            else if (Courses.CourseCount > 1 || !Courses.HasAllControls)
                yield return ReferToText("courseCount", Courses.CourseCount);
            if (HasCourseSelection && Courses.HasAllControls)
                yield return TextReference.Literal(MiscText.AllControls);
        }
    }
}
