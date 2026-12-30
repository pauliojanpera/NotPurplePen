namespace PurplePen
{
    // The steps of a recipe, which are the groups of its questions (RecipeQuestion). A step limits the ones after it, so their order here is
    // the order in which the user sees them.
    public enum RecipeStep { Content, Medium, MapColors, Colorants, Rasterizing, DepthReduction, Page, Destination, Format, JobAndFiles }
}
