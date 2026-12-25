// IOutputChoices.cs
//
// The choices of an output, which the tabs of the print and export dialog and the steps of the recipe panel show.

using System.Collections.Generic;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// What the tabs show and change in place: the choices of the print and export dialog (PrintAndExportDialogViewModel), or those of the
    /// selected recipe (RecipePanelViewModel).
    /// </summary>
    public interface IOutputChoices
    {
        /// <summary>The controller, or null in the designer.</summary>
        Controller? Controller { get; }

        /// <summary>The printing of the platform, or null when it has none.</summary>
        IDocumentPrinting? DocumentPrinting { get; }

        /// <summary>The route.</summary>
        PrintRoute Route { get; }

        /// <summary>The settings of the route for the open event, which a tab changes in place before it calls Update.</summary>
        RouteSettings Settings { get; }

        /// <summary>The name of the folder named after the event file.</summary>
        string EventSubfolderName { get; }

        /// <summary>
        /// Finds the routes of the content to each destination.
        /// </summary>
        IReadOnlyList<PrintRoute> FindRoutes();

        /// <summary>
        /// Tells why the user cannot select a route. When the user can, null.
        /// </summary>
        /// <param name="route">The route.</param>
        TextReference? DescribeObstacle(PrintRoute route);

        /// <summary>
        /// Tells whether a destination is selected.
        /// </summary>
        /// <param name="destination">The destination.</param>
        bool IsSelected(PrintDestination destination);

        /// <summary>
        /// Tells whether a route is selected.
        /// </summary>
        /// <param name="route">The route.</param>
        bool IsSelected(PrintRoute route);

        /// <summary>
        /// Selects a destination of the content.
        /// </summary>
        /// <param name="destination">The destination, which the user can select.</param>
        void SelectDestination(PrintDestination destination);

        /// <summary>
        /// Selects a route.
        /// </summary>
        /// <param name="route">The route.</param>
        void SelectRoute(PrintRoute route);

        /// <summary>
        /// Takes the choices that a tab has changed.
        /// </summary>
        /// <param name="tab">The tab.</param>
        void Update(PrintAndExportTabViewModel tab);

        /// <summary>
        /// Tells whether the user sees a tab.
        /// </summary>
        /// <param name="tab">The tab.</param>
        bool IsOpen(PrintAndExportTabViewModel tab);

        /// <summary>
        /// Creates the default settings of the route for the open event.
        /// </summary>
        RouteSettings CreateDefaultSettings();

        /// <summary>
        /// Finds the folder in which the output writes its files.
        /// </summary>
        string FindOutputFolder();

        /// <summary>
        /// Finds the files that the output would overwrite.
        /// </summary>
        IReadOnlyList<string> FindExistingFiles();
    }
}
