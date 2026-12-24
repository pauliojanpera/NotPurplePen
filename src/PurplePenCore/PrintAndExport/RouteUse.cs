namespace PurplePen
{
    // A use of a route that the user settings keep: a request without what belongs to an event, the courses and the name of the file.
    // It names its destination and its route by their identifiers, as a request does.
    public sealed class RouteUse
    {
        public PrintContent Content { get; set; }

        // The choices of the content, or null for the last use of a route, as the routes share the last choices of a content.
        public ContentSettings ContentSettings { get; set; }

        // The key of the presentation (MapPresentation.Key), or null for the last use of a route, which makes the presentation that the map
        // view shows, and on a route that does not draw one.
        public string Presentation { get; set; }

        public string Destination { get; set; }
        public string Route { get; set; }
        public RouteSettings Settings { get; set; }

        // The use of a route by a request.
        // request: the request.
        public static RouteUse Of(PrintAndExportRequest request)
        {
            RouteUse use = new RouteUse {
                Content = request.Content, ContentSettings = request.ContentSettings.Clone(), Presentation = request.Presentation?.Key,
                Destination = request.Destination, Route = request.Route, Settings = request.RouteSettings.Clone(),
            };
            use.Settings.FileName = null;
            return use;
        }

        // Is this a use of a route?
        // route: the route.
        public bool IsOf(PrintRoute route)
        {
            return route.IsNamed(Content, Destination, Route);
        }

        // Creates a request that uses the route in the same way.
        // courses: the courses of the request.
        // presentations: the presentations.
        public PrintAndExportRequest CreateRequest(CourseSelection courses, MapPresentations presentations)
        {
            return new PrintAndExportRequest {
                Content = Content, ContentSettings = ContentSettings?.Clone() ?? new ContentSettings(), Courses = courses, Presentation = presentations.Find(Presentation),
                Destination = Destination, Route = Route, RouteSettings = Settings.Clone(),
            };
        }
    }
}
