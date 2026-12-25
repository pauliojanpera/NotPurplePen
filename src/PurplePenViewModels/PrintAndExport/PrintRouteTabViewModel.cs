// PrintRouteTabViewModel.cs
//
// The choices of the step Route of the recipe panel: the routes to the destination, each with what it does.

using System;
using System.Collections.Generic;
using System.Linq;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The routes of the content to the destination.
    /// </summary>
    public partial class PrintRouteTabViewModel : PrintAndExportTabViewModel
    {
        /// <summary>
        /// Creates the choices of an empty panel, for the designer.
        /// </summary>
        public PrintRouteTabViewModel() : this(new RecipePanelViewModel())
        {
        }

        /// <summary>
        /// Creates the choices.
        /// </summary>
        /// <param name="choices">The panel.</param>
        internal PrintRouteTabViewModel(RecipePanelViewModel choices) : base(choices)
        {
        }

        /// <summary>The routes, the default first.</summary>
        public IReadOnlyList<PrintAndExportOption> Routes { get; private set; } = Array.Empty<PrintAndExportOption>();

        /// <inheritdoc/>
        internal override void ShowRoute()
        {
            Routes = Choices.FindRoutes().Where(route => route.Destination == Choices.Route.Destination).Select(route =>
                new PrintAndExportOption(ReferToRoute(route, "Name"), ReferToRoute(route, "Description"), () => Choices.IsSelected(route), () => Choices.SelectRoute(route),
                                         () => Choices.DescribeObstacle(route))).ToArray();
            base.ShowRoute();
        }

        // Refers to a text of a route by the identifier of the route: "PrintAndExport_route_SystemRaster_Name" is the name of the
        // route "system-raster".
        // route: the route.
        // text: the text.
        private static TextReference ReferToRoute(PrintRoute route, string text)
        {
            return ReferToText("route_" + string.Concat(route.Id.Split('-').Select(word => char.ToUpperInvariant(word[0]) + word.Substring(1))) + "_" + text);
        }

        /// <inheritdoc/>
        protected override IEnumerable<TextReference> DescribeChoices()
        {
            yield return ReferToRoute(Choices.Route, "Name");
        }
    }
}
