// PrintFormatTabViewModel.cs
//
// The choices of the step Format of the recipe panel: the formats of the content at the destination, and the settings of the selected one.

using System;
using System.Collections.Generic;
using System.Linq;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// Formats that the view shows one below the other.
    /// </summary>
    /// <param name="Title">What the formats have in common, or null when all the formats are in one group.</param>
    /// <param name="Description">What it means, or null.</param>
    /// <param name="Options">The formats.</param>
    public sealed record PrintFormatGroup(TextReference? Title, TextReference? Description, IReadOnlyList<PrintAndExportOption> Options);

    /// <summary>
    /// The formats, of which those of pages are apart from those of images. The selected one has its settings below it.
    /// </summary>
    public partial class PrintFormatTabViewModel : PrintAndExportTabViewModel
    {
        private (PrintContent, PrintDestination)? shownContentAndDestination;      // Those whose formats the groups have.

        /// <summary>
        /// Creates the choices of an empty panel, for the designer.
        /// </summary>
        public PrintFormatTabViewModel() : this(new RecipePanelViewModel())
        {
        }

        /// <summary>
        /// Creates the choices.
        /// </summary>
        /// <param name="choices">The panel.</param>
        internal PrintFormatTabViewModel(RecipePanelViewModel choices) : base(choices)
        {
            FormatQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.Format, DescribeFormat);
            FormatSettings = new FormatSettingsTabViewModel(choices);
            Questions = FormatSettings.Questions.Prepend(FormatQuestion).ToArray();
        }

        /// <summary>In which format the content goes to the destination.</summary>
        public RecipeQuestionViewModel FormatQuestion { get; }

        /// <summary>The formats of the content at the destination.</summary>
        public IReadOnlyList<PrintFormatGroup> Groups { get; private set; } = Array.Empty<PrintFormatGroup>();

        // Creates the groups of the formats. When there is one group, each format tells what it is.
        private PrintFormatGroup[] CreateGroups()
        {
            ILookup<bool, PrintRoute> routes = Choices.FindRoutes().Where(route => route.Destination == Choices.Route.Destination).ToLookup(route => route.Template.MakesImages);
            return routes.Select(group => (routes.Count == 1) ? new PrintFormatGroup(null, null, CreateOptions(group, isDescribed: true))
                : new PrintFormatGroup(ReferToText(group.Key ? "asImages" : "asPages"), ReferToText(group.Key ? "asImages_Description" : "asPages_Description"), CreateOptions(group, isDescribed: false))).ToArray();
        }

        private IReadOnlyList<PrintAndExportOption> CreateOptions(IEnumerable<PrintRoute> routes, bool isDescribed)
        {
            return PrintAndExportOption.List(routes.Select(route => Choices.CreateOption(RecipeQuestion.Format, route.Format, RecipeNames.OfFormat(route.Format),
                () => isDescribed ? RecipeNames.DescribeFormat(route.Format) : null, () => ShowPart(FormatSettings, FormatQuestion.IsShown))));
        }

        // The version of the map files tells their program too, so it takes the place of the format, unless the application asks the version alone.
        private TextReference? DescribeFormat()
        {
            RecipeQuestionViewModel version = FormatSettings.MapFileVersionQuestion;
            return (version.IsConcerned && version.IsAsked == FormatQuestion.IsAsked) ? null : RecipeNames.OfFormat(Template.Format);
        }

        /// <summary>The settings of the selected format.</summary>
        public FormatSettingsTabViewModel FormatSettings { get; }

        /// <summary>The settings when the application asks them without the format, or null.</summary>
        public PrintAndExportTabViewModel? SettingsWithoutFormat => ShowPart(FormatSettings, !FormatQuestion.IsShown);

        /// <inheritdoc/>
        internal override void ShowRoute()
        {
            (PrintContent, PrintDestination) contentAndDestination = (Template.Content, Choices.Route.Destination);
            if (shownContentAndDestination != contentAndDestination) {
                shownContentAndDestination = contentAndDestination;
                Groups = CreateGroups();
            }
            FormatSettings.ShowRoute();
            base.ShowRoute();
        }

        /// <inheritdoc/>
        internal override void ShowQuestions()
        {
            base.ShowQuestions();
            FormatSettings.ShowQuestions();
            foreach (PrintAndExportOption format in Groups.SelectMany(group => group.Options))
                format.Refresh();
            OnPropertyChanged(nameof(SettingsWithoutFormat));
        }
    }
}
