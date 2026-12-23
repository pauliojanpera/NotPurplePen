using PurplePen.Graphics2D;

namespace PurplePen.MapModel
{
    // A graphics target that writes a vector file whose drawn objects refer to the records of the maps that they are of, in
    // the document of the file (VectorFileDocument).
    public interface IVectorFileTarget : IStructuredGraphicsTarget
    {
        // Record the depth reduction methods that the export gives to the inks of the palette colors of a map and to the
        // process colorants, which the content of the map then keeps; a later call for the same map replaces them.
        // mapKey: the key of a map that has begun.
        // methods: the methods, or null for none.
        void SetDepthReductionMethods(object mapKey, IDepthReductionMethodSource methods);

        // The IOF inks that the export gives to the palette colors of the maps, also of the templates, which the content of the
        // maps keeps, or null.
        IIofInkSource IofInks { get; set; }
    }
}
