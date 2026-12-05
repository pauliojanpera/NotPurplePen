## General description
The branch gives the vector files of NotPurplePen a common structure that carries the content of each `Map` that a
file draws, and writes it in the SVG export. `MapContentWriter` in `MapModel` writes the content as records that
reflect the classes of `Map`: the inks, the palette colors, the symbol definitions, the symbols with their symbol
keys and their ideal forms, the templates, the scales, the print area, the georeferencing and the metric. The drawn
objects of the SVG refer to these records (`data-m`, `data-c`, `data-s`, `data-k`, `data-g`). A setting of the export
leaves the content out. The PDF ticket writes the same records. The tests read the content back into a `Map` and
check that it draws the same, pixel for pixel. [VectorFiles.md](../VectorFiles.md) describes the structure. The
branch is rooted at `dev` (a592cc3a7).

## Changes in detail
* 20e3f907d adds `MapContentWriter`, which writes the content of a `Map` as XML records in the namespace of the
  metadata of the SVG (`npp:`). An element has the name of its class and an attribute the name of its field, in
  lowercase with hyphens. A part that other parts use is one record, to which they refer by its position or its
  number. The numbers have the fewest decimals that give back the same value. `SvgNumbers` moves from `Map_Svg` into
  `MapModel`, and `Map` gives the writer the counter of the symbol keys and the key of a loaded template.
* c9cb3971e adds `MapContentReader` to `Map_Skia.Tests`, which reads the record of a map back into a `Map` with the
  `XmlInput` of `MapModel`. `RenderingUtil.VerifyTestFile` round-trips the map of each rendering check beside the
  round trip through OCAD: the text written from the map that was read is the same, the parts that do not draw are
  the same, and the map that was read draws the same, pixel for pixel. The round trip found that the hiding of the
  templates and of the layout layer is content.
* 306faa410 writes the content in the record of each map of the SVG (`SvgDocument.WritesMapContent`), as the setting
  "Write the content of the maps into the files" of the Avalonia dialog asks (`CourseSvgSettings.WriteMapContent`, on
  by default), with its text in 26 languages. A symbol definition is numbered by its place in the list of its map. The
  table of the drawn symbol definitions is `npp:symdef`, as `npp:symbol` is now the record of a symbol, and the format
  is version 2. `MapContentTests` checks that the SVG carries the records that the writer gives, and the structure
  tests check the target of each reference.
* 0271cf55b records the moved baselines of the SVG export. The data of an image in the content is hashed in a
  baseline, as the other embedded data is.
* 8c937c2c2 round-trips a map built with the records that the maps of the rendering checks do not have
  (`MapContentRoundTripTests`).
* b63f909e8 lets the structured recorder of the SVG tests record a symbol definition as its own key, as the
  application gives it to the SVG target. The recorder gave the objects of the image and layout layers stand-ins for
  their symbol definitions, which the target cannot number by their places in the lists of their maps.

The exported files grow by 30.8 % in all, and by 13.7 % with gzip. A page of a large map grows most: the page of
`printarea2` grows from 0.85 MB to 1.91 MB. The text of the 25 baselines grows from 2.57 MB to 5.20 MB.

## Issue ticket number
[035](../tickets/035-vector-file-structure.md).

## Missing functionality
* The PDF export does not carry the content yet. The PDF ticket writes the same records.
* NotPurplePen does not open a vector file. The reader is in the tests only, as the opening of a file is outside the
  epic.
* `AreaSymDef.CopyToMap` of upstream leaves out the area patterns of the copy, as it does not add them. The writer and
  the reader do not use it. Ticket [036](../tickets/036-area-symdef-copy-patterns.md) gives the fault.

## Changes to be logged
SVG-vienti kirjoittaa tiedostoon kunkin piirtämänsä kartan koko sisällön: musteet, palettivärit, symbolit ja
niiden kohteet sekä pohjakartat. Viennin asetus "Kirjoita karttojen sisältö tiedostoihin" jättää sisällön pois,
jolloin tiedostot ovat pienempiä.
