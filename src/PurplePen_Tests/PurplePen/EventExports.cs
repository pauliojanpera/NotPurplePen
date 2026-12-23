namespace PurplePen.Tests
{
    // Makes the classes that write the files of the open event of a test, as the routes of the prints and the exports make them (RequestExecutor), but
    // with any settings. An error of a class ends the test.
    internal static class EventExports
    {
        public static BitmapCreation MakeBitmapCreation(this TestUI ui, BitmapCreationSettings settings)
        {
            return new BitmapCreation(ui.controller.GetEventDB(), ui.symbolDB, ui.controller, ui.controller.MapDisplay, settings, ui.controller.GetCourseAppearance());
        }

        public static CoursePdf MakeCoursePdf(this TestUI ui, CoursePdfSettings settings)
        {
            return new CoursePdf(ui.controller.GetEventDB(), ui.symbolDB, ui.controller, ui.controller.MapDisplay, settings, ui.controller.GetCourseAppearance());
        }

        public static OcadCreation MakeOcadCreation(this TestUI ui, OcadCreationSettings settings)
        {
            return new OcadCreation(ui.symbolDB, ui.controller.GetEventDB(), ui.controller, ui.controller.GetCourseAppearance(), settings);
        }
    }
}
