# The structure of the vector files

Dec 5, 2026. This document tells the structure that the vector files of NotPurplePen share: the records of the content of `Map`, their fields, and the references from the drawn objects and between the records. The SVG export (ticket [035](project-coordination@main:notpurplepen/tickets/035-vector-file-structure.md)) and the PDF export (ticket [044](project-coordination@main:notpurplepen/tickets/044-pdf-encoding.md)) write this structure. The reasons are in [Specification.md](Specification.md), section 02, "The map and the ideal form", and section 04, "The drawn objects and the files".

## The document

A self-supporting vector file carries the content of each `Map` that it draws. The content of a map is an XML tree. `MapContentWriter` in `MapModel` writes it for all channels. `VectorFileDocument` keeps the records of the maps while a graphics target draws, and writes them. The file holds the trees in one document, in the namespace `https://pauliojanpera.github.io/NotPurplePen/svg` with the prefix `npp:`:

```xml
<npp:document version="8">
<npp:map n="1" label="Madrona.11.ocd" views="Course_1" map-scale="2400" print-scale="2700" symbol-key-counter="701">
<npp:real-world-coords real-world-on="1" real-world-offset-x="..." .../>
<npp:colorant position="0" name="Cyan" coloring-technique="laser-printing" appearance="1,0,0,0"/>
<npp:color position="0" name="Black" ocad-id="0" overprint="1">
<npp:ink coloring-technique="laser-printing" name="Black">
<npp:ink-component colorant="0" factor="0"/>
...
<npp:ink-component colorant="3" factor="1"/>
</npp:ink>
<npp:ink coloring-technique="plate-printing" name="Black">
<npp:ink-component colorant="4" factor="1"/>
</npp:ink>
<npp:ink coloring-technique="display" source="laser-printing"/>
<npp:ink coloring-technique="iof-base-colors" name="Black 100%">
<npp:ink-component colorant="11" factor="1"/>
</npp:ink>
</npp:color>
<npp:symdef n="1" kind="point" id="101.0" name="Contour knoll" allow-rotation="0">...</npp:symdef>
<npp:symbol key="1" symdef="1" kind="point" location="12.68,-18.48"/>
<npp:template file-name="Madrona2400.jpg" center-point="9.28,-100.95692" dpi="300.0646" .../>
</npp:map>
<npp:map n="2" label="Course 1" views="Course_1" map-scale="0" ...>
...
</npp:map>
</npp:document>
```

- SVG carries the document in the `<metadata>` element of the root (SVG 1.1, section 21).
- PDF carries the same document as the embedded file `npp-document.xml` (ISO 32000-1, 7.11.4): an XML file in UTF-8, compressed, whose root is `npp:document` with the declaration of the namespace. `PdfWriter` embeds it when it saves a file on whose pages a map began. The files of the PDF export of the courses have it, and so has a PDF file to which the courses are printed (`PdfPrintTarget`). A PDF file of the control descriptions or of the punch cards draws no map, and has no document.
- Each map that the file draws has a record `npp:map`: the map of the event, the course map, and the map of an OCAD template. A bitmap map and a bitmap template have a record without content, as they are not a `Map`.
- The channel writes the number `n`, the `label` and, in SVG, the views of the pages (`views`). It also writes its own records: the georeference (`npp:georeference`), the course (`npp:course`, `npp:control`) and the course objects (`npp:object`). The coordinates of these records are steps of 0.001 mm in both channels, as the document is the same. `VectorFileCourseMaps` in `PurplePenCore` gives them to the graphics target for the SVG export, the PDF export and the printing. `MapContentWriter.WriteAttributes` and `MapContentWriter.WriteRecords` write the rest.
- The setting "Write the content of the maps into the files" (`CourseSvgSettings.WriteMapContent`, `CoursePdfSettings.WriteMapContent`) is on by default. When it is off, the record of a map holds only the tables of the palette colors and the symbol definitions that the file draws: `npp:color` (`position`, `name`, `cmyk`, `overprint`) and `npp:symdef` (`n`, `id`, `name`, `colors`).

## The names and the values

- An element has the name of the class or the struct of `Map` that it records, in lowercase with hyphens: `GpsReferenceInfo` is `gps-reference-info`. Three names are shorter: `SymColor` is `color`, `SymDef` is `symdef` and `TemplateInfo` is `template`.
- The attribute `kind` of a symbol definition or a symbol is the name of its class without `SymDef` or `Symbol`: `AreaComboSymDef` is `area-combo`, and `ImageBitmapSymbol` is `image-bitmap`.
- An attribute has the name of the field or the property, in lowercase with hyphens. The value of an enumeration is its name in the same form: `TopAscent` is `top-ascent`.
- A number has the fewest decimals that give back the same `float` or `double` (`SvgNumbers.FormatShortest` and `SvgNumbers.FormatShortestDouble`), without a zero before the point: `.56`. The paper coordinates are millimetres. The drawing keeps its steps of 0.001 mm (S-1).
- A truth value is `1` or `0`. A point is `x,y`. A CMYK color is `c,m,y,k`, each from 0 to 1. A rectangle is `x y width height`. A list of numbers has spaces between them.
- A path has the attributes `points`, `kinds`, `start-stop-flags` and `last-point-synthesized`. `kinds` has one letter for each point, in the order of `PointKind`: `N` normal, `B` Bézier control, `C` corner, `D` dash and `I` interpolated.
- A text has an element `npp:text-line` for each line, whose attribute `text` holds the line, so that its spaces stay.
- The data of an image and the thresholds of an array of thresholds are base64 text in the element `npp:embedded-data`.
- The writer leaves out some attributes whose value is the default, such as a rotation of 0. The reader then takes the default.
- The order of the records is the order of the lists of `Map`. The same map gives the same text each time.

## The records

`npp:map` has these attributes: `map-scale`, `print-scale`, `print-area`, `use-euclidean-metric`, `templates-hidden`, `layout-hidden`, `file-information` and `symbol-key-counter`, the last value of the counter of the symbol keys. A map that is read must not give an earlier key again. Its records follow in this order:

- `npp:real-world-coords`: the fields of `RealWorldCoords`, with `epsg`, `real-world-grid-and-zone` and `proj4`.
- `npp:gps-reference-info`: `gps-reference-on` and `angle`, with an `npp:gps-reference-point` for each point: `name`, `map-coord`, `longitude`, `latitude` and `active`.
- `npp:colorant`: `position`, `name`, `coloring-technique`, `appearance`, `screen-frequency` and `screen-angle`. The colorants of laser printing and of the display and the base colors of the IOF are the same for all the maps, so a reader takes them by their names. A base color has no `appearance`. The screen of a spot colorant is its depth reduction method. A process colorant has an `npp:depth-reduction-method` of the method that the exported presentation gives to it.
- `npp:color`: `position`, `name`, `ocad-id`, `overprint`, `knockout`, `opacity`, `blend-mode` and `spot-colorant`, with an `npp:ink` for each of its inks: `coloring-technique`, `source` and `name`, with an `npp:ink-component` for each component of the ink: `colorant` and `factor`, and an `npp:depth-reduction-method` for each depth reduction method of the ink. The attribute `source` tells that the ink is derived, and gives the coloring technique of the ink of the palette color from which it is derived. A given ink has no `source`. An ink of the display that is derived has no components: its color is the conversion of its source, and the drawn objects have it. The ink of the CMYK process colorants of laser printing gives the CMYK value of the palette color. It has the method that the exported presentation gives to each use of the ink, or to the use of its IOF color (`IDepthReductionMethodSource`), for the uses that the palette color has in the map. Another ink has the method that it carries. An ink of the base colors of the IOF (`iof-base-colors`) is an IOF ink: it tells which IOF color the palette color is, with the name of the IOF color (`IofColor.Name`) as its `name` and the percentages as the factors, `.5` for 50 %. It is the answer that the user has confirmed in the identification of the map colors (`IIofInkSource`), or the IOF color of a palette color of the courses that the program knows. A palette color that is not identified, and one that is an own color, has none.
- `npp:depth-reduction-method`: `use`, `name` and `kind`, the name of the class of the method without `Method`: `threshold` or `model-based-error-diffusion`. The `use` is `points`, `lines` or `areas` (`InkUse`). A method without a `use` applies to the whole ink, or to the colorant. An AM screen has `is-am-screen`, `frequency`, `angle` and `spot-function`. An array of thresholds has `tile-width` and `tile-height`, with its thresholds, row by row, in `npp:embedded-data`. The model-based error diffusion has no more attributes: it takes the spread of the toner from the device that prints.
- `npp:symdef`: `n`, `kind`, `id`, `name`, `visible`, and the fields and the records of its kind.
- `npp:symbol`: `key`, `symdef`, `kind`, and the fields and the records of its kind.
- `npp:template`: `file-name`, `center-point`, `dpi`, `angle`, `scale-x`, `scale-y`, `shear-angle`, `visible`, `draw-above-map` and `map`.

The kinds of the symbol definitions:

- `point`: `allow-rotation`, and an `npp:glyph`.
- `line`: `line-color`, `thickness`, `line-cap`, `line-join`, `second-line-color`, `second-thickness`, `second-line-join` and `second-line-cap`. Its records are `npp:dash-info`, `npp:double-line-info` with its own `npp:dash-info`, `npp:shorten-info`, and an `npp:glyph-info` with its `npp:glyph` for each kind of place of glyphs.
- `line-combo` and `area-combo`: an `npp:component` for each component.
- `area`: `fill-color` and `border-symdef`. Its records are `npp:border-symdef`, an `npp:hatch-info` for each hatching, and an `npp:pattern-info` with its `npp:glyph` for each area pattern.
- `text`: `preferred-symbol-kind`, `center-point-symdef`, `font-name`, `font-size`, `effects`, `font-color`, `line-spacing`, `para-spacing`, `first-indent`, `rest-indent`, `tabs`, `char-spacing`, `word-spacing`, `default-horiz-align` and `default-vert-align`. Its records are `npp:center-point-symdef`, `npp:framing` and `npp:underlining`.
- `rectangle`: `line-color`, `thickness`, `corner-radius`, `grid-flags`, `cell-width`, `cell-height`, `text-size`, `unnumbered-cells` and `unnumbered-text`.
- `image`: `layer`.
- `graphics`: no fields.

A glyph (`npp:glyph`) has an `npp:glyph-part` for each part, with `kind` (`line`, `area`, `circle` or `filled-circle`), `color` and the fields of its kind. An area part has an `npp:hole` for each hole.

The kinds of the symbols. "The path" is the attributes of a path, and the areas have an `npp:hole` for each hole, with its own symbol key (`key`) and its path.

- `point`: `location`, `rotation` and `gaps`.
- `line`: the path.
- `line-text`: the path, `text`, `horizontal-alignment` and `vertical-alignment`.
- `area`: the path, `angle` and `rotation-center`.
- `text`: `location`, `rotation`, `width`, `horizontal-alignment` and `vertical-alignment`, and an `npp:text-line` for each line.
- `graphics-area`: the path and `fill-color`.
- `graphics-line`: the path, `line-color`, `thickness`, `line-join` and `line-cap`.
- `image-area`: the path, `fill-color` as CMYK, `is-visible` and `sort-order`.
- `image-line`: the path, `line-color` as CMYK, `thickness`, `line-join`, `line-cap`, `is-visible` and `sort-order`.
- `image-text`: `text-color`, `font-name`, `font-size`, `location`, `rotation`, `width`, `is-visible` and `sort-order`, and an `npp:text-line` for each line.
- `image-bitmap`: `file-name`, `location`, `mm-per-pix-x`, `mm-per-pix-y`, `is-visible` and `sort-order`, and the data of the image in `npp:embedded-data`.
- `rectangle`: `location`, `size` and `rotation`.

## The references

A record refers to another record by its number or its position, and does not copy it. The drawn objects refer to the records in the same way:

- `data-m`, on the group of a map in the drawing, names an `npp:map` by `n`.
- `data-c`, on the transparency group of a palette color, names an `npp:color` by `position`.
- `data-s`, on the group of a symbol definition, names an `npp:symdef` by `n`.
- `data-k`, on a drawn object, names an `npp:symbol` or an `npp:hole` by `key`.
- `data-g`, on the coverage of a hatching or an area pattern, names the place of its coverage prototype in the `npp:symdef`.

The references between the records:

- `spot-colorant` of an `npp:color` and `colorant` of an `npp:ink-component` name an `npp:colorant` by `position`.
- `color`, `line-color`, `fill-color` and the other colors of the symbol definitions and the symbols name an `npp:color` by `position`. The image layer has CMYK values of its own.
- `symdef` of an `npp:symbol` or an `npp:component`, `border-symdef` and `center-point-symdef` name an `npp:symdef` by `n`.
- `map` of an `npp:template` names the record of the map of the template, when the file draws the template.

The numbers and the keys:

- `n` of a symbol definition is its place in the list of the symbol definitions of the map (`Map.AllSymdefs`), counting from 1. A symbol definition that is not in the list has no `n`. It is written in the record that uses it: in `npp:component`, `npp:border-symdef` or `npp:center-point-symdef`. A component of a combination can be such a symbol definition, and the border of such a component.
- `position` of a palette color is its place in the palette order of the map (`Map.AllColors`), and `position` of a colorant is its place in the list of the colorants: those of the map (`Map.AllColorants`), and then the colorants of the display and the base colors of the IOF that an ink of the map has. Both count from 0.
- `n` of a map counts from 1, in the order in which the maps begin in the file.
- `key` is the text of the symbol key (`Symbol.Key`). The key of a symbol of a course object is the key of the object, a slash and the index of the symbol: `control.1.0.0/0`.
- `data-g` is `hatching.<index>` or `pattern.<index>`: the place of the `npp:hatch-info` or the `npp:pattern-info` in the area symbol definition, counting from 0. In a combination, the index of the `npp:component` at each level and a period come first: `1.hatching.0`.
- `data-u` and the hit layer (`data-h`) of the union form are the SVG's own. They refer to no record.

In PDF, marked content carries the same references (ISO 32000-1, 14.6). Its tag is `/NPP`, and its property list has the letter of the SVG attribute as the key of each reference: `/m`, `/c` and `/s` are integers, and `/k` and `/g` are text strings. `/k` of an area pattern that fills several areas has the keys of all of them with spaces between them, as `data-k` has. The page refers to the map and the palette color:

```
/NPP <</m 1>> BDC
/NPP <</c 12>> BDC
q 2.8346457 0 0 -2.8346457 -24.8 512.3 cm
/E3 gs /G7 Do Q
EMC
EMC
```

The form XObject of the transparency group refers to the symbol definition and the symbols:

```
/NPP <</s 217>> BDC
/NPP <</k (94 95)/g (hatching.0)>> BDC
...
EMC
EMC
```

- The marked content of `/s` holds the consecutive drawn objects of one symbol definition, and that of `/k` one drawn object.
- Pages with the same group share its form XObject. So the group has no reference to the map or to the palette color, and a reader takes them from the page.
- An object of the image layer or of the layout layer is on the page, with `/s` and `/k` in one property list.
- A graphics target on which no map began, as in a direct `Map.Draw`, writes no references.
- A page that is copied from a PDF map (`IPdfDocumentWriter.BeginCopiedPage`, `BeginCopiedPartialPage`) keeps its own marked content. If NotPurplePen wrote the PDF map, those references are to the document of that file.

## What the content does not hold

- The state of the editing and of the drawing: the `UndoMgr`, the caches and the pens of the highlights.
- The settings of OCAD and the header of its symbols (`OcadSetup`, `OcadSymbolHeader`). `Map` keeps them only to write an OCAD file again, and section 02 of the specification does not list them.
- The folder of a file. A template and an image have the name of their file without the folder, as the folders of a machine mean nothing on another machine.
- The data of an image that `Map` holds without its data. The course map holds the images of the event so: their records have the name of the file, and the drawn image carries the pixels.

## The tests

- `MapContentReader` in `Map_Skia.Tests` reads the record of a map back into a `Map`. The application has no reader.
- `RenderingUtil.VerifyTestFile` writes and reads the map of each rendering check (`RenderingUtil.CheckContentRoundTrip`). The text written from the map that was read must be the same, the parts that do not draw must be the same, and the map that was read must draw the same, pixel for pixel.
- `MapContentRoundTripTests` does the same for a map that holds the records that the maps of the rendering checks do not have.
- `MapContentTests` in `Map_Svg.Tests` checks that the SVG carries the records that the writer gives, and the reference of a drawn template to the record of its map. `CourseSvgStructureTests` checks the target of each reference of the drawn objects. `CourseSvgBaselineTests` compares the text of the exported files with their baselines.
- `PdfEncodingTests` in `Map_PDF.Tests` checks the target of each reference of the marked content in the embedded document. `CoursePdfTests` checks that the document of the PDF export and that of the printing are the document of the SVG export, apart from its views.
