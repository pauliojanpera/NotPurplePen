// PrintAndExportOutput.cs
//
// An output of the print and export dialog: a route, with the choices that its request takes.

using System;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// A route with the choices of its content and with its settings, which the tabs of the print and export dialog change in
    /// place. A destination has one output, and a preset can have several.
    /// </summary>
    public sealed class PrintAndExportOutput
    {
        /// <summary>
        /// Creates an output.
        /// </summary>
        /// <param name="route">The route.</param>
        /// <param name="presentation">The presentation, which a route that does not draw one leaves out.</param>
        /// <param name="contentSettings">The choices of the content.</param>
        /// <param name="settings">The settings of the route.</param>
        /// <param name="nameOfLook">The name of the recipe or of the view whose look the presentation is, or null for a presentation that has its own name.</param>
        public PrintAndExportOutput(PrintRoute route, MapPresentation? presentation, ContentSettings contentSettings, RouteSettings settings, TextReference? nameOfLook = null)
        {
            Route = route;
            Presentation = route.Template.DrawsPresentation ? presentation : null;
            PresentationName = (Presentation != null) ? nameOfLook ?? NamePresentation(Presentation) : null;
            ContentSettings = contentSettings;
            Settings = settings;
        }

        /// <summary>The route.</summary>
        public PrintRoute Route { get; }

        /// <summary>The presentation, or null on a route that does not draw one.</summary>
        public MapPresentation? Presentation { get; }

        /// <summary>The name of the presentation, or null on a route that does not draw one.</summary>
        public TextReference? PresentationName { get; }

        // Names a presentation: with a text of the view for one of the application, and with its own name for one of the user.
        private static TextReference NamePresentation(MapPresentation presentation)
        {
            return (presentation.Id != null) ? new TextReference("Presentation_" + presentation.Id) : TextReference.Literal(presentation.Name);
        }

        /// <summary>The choices of the content. The outputs that no preset has share them.</summary>
        public ContentSettings ContentSettings { get; }

        /// <summary>The settings of the route.</summary>
        public RouteSettings Settings { get; }

        /// <summary>The name among the outputs of a preset: the format of the images, or the destination.</summary>
        public TextReference Name => DescribeName(Route.Destination, Settings.ImageFormat);

        /// <summary>
        /// Names an output.
        /// </summary>
        /// <param name="destination">The destination of the output.</param>
        /// <param name="imageFormat">The format of its images, or null.</param>
        internal static TextReference DescribeName(PrintDestination destination, BitmapCreationSettings.BitmapKind? imageFormat)
        {
            return (imageFormat != null) ? TextReference.Literal(imageFormat.Value.ToString().ToUpperInvariant())
                                         : new TextReference("PrintAndExport_destination_" + ((destination.Kind == PrintDestinationKind.Printer) ? "Printer" : destination.Format));
        }

        /// <summary>
        /// Makes the request of the output.
        /// </summary>
        /// <param name="courses">The courses.</param>
        public PrintAndExportRequest CreateRequest(CourseSelection courses)
        {
            return new PrintAndExportRequest {
                Content = Route.Template.Content,
                ContentSettings = ContentSettings.Clone(),
                Courses = courses,
                Presentation = Presentation,
                Destination = Route.Destination.Id,
                Route = Route.Id,
                RouteSettings = Settings.Clone(),
                ShowsProgress = true,
            };
        }
    }
}
