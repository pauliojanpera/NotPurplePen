# Vector graphics architecture of the palette stack

> This is a working document converted from `Palette_Layer_Vector_Graphics_Specification_Revised.docx`. This specification was never the basis of NotPurplePen. Rather this is the reference for an architecture change of upstream's `Map` and its consumers, to be later on integrated into NotPurplePen. Where NotPurplePen already knows how to take `Map` and its consumers further, this specification does not bind as such, and the knowledge can be used to develop this specification further. By default, the branch feature/multiply-blending is the oracle of this work. That branch is an oracle of the appearance only, not a model of the implementation. The goal of this work is the architecture that this specification separates: pass 1 makes the palette separations and their palette cutters, and pass 2 composites them. feature/multiply-blending gets its appearance in another way: it blends a colorant as a layer around the drawing of the symbols. Where this specification leaves room to do the same, the room is not meant. The work does not read the code of that branch. OCAD and OpenOrienteering Mapper are the authorities on the appearance of the files that they export from their own maps: the normal export and the colorant separations. An export is an authority only on the functions that it implements, and not where the work finds a bug in it. A view of the programs is not an authority, and neither is a simulation that a view or an export applies, for example the overprinting simulation of Mapper and the spot color view of OCAD. A screenshot of a view can stand in for an export where the program draws both with the same code. The rendering modes of this work are its own design.

Design specification / Cartographic rendering

**A generalized vector architecture of palette separations, with symbol-driven layer instantiation of affine-transformed periodic coverages and compositing in palette order.**

This architecture is intended for application within a surrounding system design. It captures the essential rendering architecture of OCAD and OpenOrienteering Mapper (OOM) in terms that the channels Skia, PDF and SVG can express. It is independent of the color space. The transparency flattening is a separate optimization task.

The motive of the work is the future of `Map` and the SVG channel. They are ported to TypeScript, into a browser, where editing functions of the map may also be wanted, and the courses update in the browser as mutations of the SVG DOM. The motive guides the implementation choices that this specification does not define.

[Glossary.md](Glossary.md) gives the names of the concepts: the name in the code, which is the primary name, and the Finnish and the English term. [Record.md](project-coordination@main:notpurplepen/archive/PaletteStack/Record.md) gives the decisions of the work with their dates. The oracles of the appearance, with their sources and measurements, are in [oracles/](oracles/).

## Relationship to OCAD and OOM

Both applications draw by a table of colors in priority order, and not only by the drawing order of complete objects. Each element of a symbol adds geometry to its own color. In its PDF export, OCAD applies a blend mode to each color. OOM simulates the overprinting of the spot colors. Both applications can turn and move the patterns of each object. [1–5]

| Cartographic concept | In this architecture |
|---|---|
| Color table and color priority | The palette colors (`SymColor`) in palette order: the palette stack |
| Symbol elements | The clipping objects of the palette color coverages of the symbols (`SymbolCoverage`) |
| Solid area fills | The full coverage G = 1 |
| Hatched and structured area fills | The coverage prototype G of a hatching or of an area pattern, or the glyph parts that a fill mode selects |
| Pattern offset and orientation | The affine transformation M of a configuration, from the lattice transformation L and the element transformation E |
| Opacity / alpha and blend mode | The opacity α and the blend mode B of the palette color, which pass 2 applies once to its transparency group |
| Overprint (OCAD) / knockout (OOM) | Inverse terms for the printing behavior, apart from α |

## Scope of equivalence

The architecture keeps the palette color apart from its inks and from the colorants. It supports the direct compositing of the colors and the colorant separations. RGB and CMYK are representations of a color, and not properties of a coverage. [1, 2, 4]

## 01 / The structure of the passes

The architecture has three parts: the map side, the intermediate layer that pass 1 makes from the map, and the rendering side. Sections 02, 03 and 04 give the three parts. This section gives the whole.

### The units

| Unit | Part | Role |
|---|---|---|
| `Map` | Map side | The source. It keeps the ideal forms. |
| `SymColor`, palette color | Map side | The color C, the opacity α, the blend mode B, the knockout, the inks and the priority. |
| `CoveragePrototype`, coverage prototype | Map side | The coverage G in its origin-bound form: the full coverage, a hatching, or an area pattern of a `SymDef` in a palette color. |
| `Symbol`, symbol | Map side | One object of a map, with its symbol key (`Symbol.Key`). |
| `SymbolCoverage`, palette color coverage of a symbol | Intermediate layer | The coverage of one `Symbol` in one palette color with one G: the triple (`Symbol`, `SymColor`, G). |
| `PaletteSeparation`, palette separation | Intermediate layer | The palette color coverages of the symbols in one palette color. |
| `PaletteCutter`, palette cutter | Intermediate layer | The palette color coverages of the symbols in one palette separation that have the same configuration. |
| `ClippingObject`, clipping object | Intermediate layer | A derived value that limits the extent over which G applies. |
| Transparency group of a palette color | Rendering side | The group that pass 2 composites for one palette color. |
| Encoding | Rendering side | It writes the drawing for one channel. |

### The two passes

**Pass 1, layer instantiation.** `Map` makes the palette separations of the palette color coverages of the symbols, and their palette cutters, from the map alone. Pass 1 takes no rectangle and no resolution of a drawing. The symbol definitions give the derived values of the palette color coverages of their symbols.

**Pass 2, layer composition.** Pass 2 takes the palette separations in palette order. For each palette separation, an encoding writes the transparency group of its palette color. C, α and B apply once to the group. Pass 2 does not call the drawing code of the symbols (`Draw`).

![Figure 1](figures/figure-1.png)

Figure 1. Pass 1 makes a palette separation for each palette color, and in it a palette cutter for each configuration: here, the green hatching has three configurations. Pass 2 composites the transparency groups of the palette colors in palette order.

### The coverage and the color

A palette color takes part in the drawing only where its coverage is. A coverage is binary: a point of the plane is in the coverage, or it is not. The coverage of a palette cutter is G under M inside the union of its clipping objects. The clipping objects give no color and no alpha. The color C, the opacity α and the blend mode B belong to the palette color alone.

![Figure 2](figures/figure-2.png)

Figure 2. A clipping object limits the extent of the periodic coverage G. The coverage of the palette cutter stays binary.

In compositing, the alpha has two parts: the coverage and the opacity. This architecture keeps them apart. G and the clipping objects give the binary coverage, and the opacity α is a property of the palette color.

### The rules of the structure

- `Map` is the source. It keeps in its ideal form the information that an encoding needs: the palette colors in palette order, the symbol definitions with their parts, the symbols with their geometry in paper coordinates, and the metric that the source means to be used.
- The intermediate layer is not source data. `Map` makes it from the map, and `Map` stays the source.
- When an encoding needs information, `Map` keeps it, and the intermediate layer gives access to it in forms that are more usable for the needs of the channels. The encoding recognizes no structure.
- `Map` offers the known channel conversions as the means to make derived values from its ideal forms. `Map` keeps a derived value where the shared use of the channels or a cache of the results makes it sensible.
- The palette colors of a map are drawn by pass 2 only. The palette color order and the inks are the rendering modes of pass 2 (section 04).
- An encoding writes its channel directly. `IGraphicsTarget` stays beside the palette stack, and it draws what does not belong to the palette stack.
- One palette stack is for all the maps, the courses included.
- The coverages and the compositing of the colors are at different levels of the architecture. The number of palette cutters can grow apart from the number of palette colors. The inks and the colorants are independent of both.

## 02 / The map side

`Map` is the source, and it keeps the structure in its ideal form. This section gives what `Map` keeps: the palette colors, their inks and the colorants, the symbol definitions and the symbols with their keys, the coverage prototypes and the ideal forms of the lines. It also gives what is beside the palette stack.

### The map and the ideal form

- `Map` holds the palette colors (`SymColor`), the symbol definitions (`SymDef`), the symbols (`Symbol`), the templates (`TemplateInfo`), the scales, the print area, the georeferencing and the metric.
- The geometry of a symbol is in paper coordinates: millimeters on the printed map. The points are `PointF` values. The real-world coordinates (`RealWorldCoords`) are the georeferencing of the map, and not the coordinates of the geometry.
- The ideal form is the form in which `Map` keeps a structure, apart from the form of a channel: the information that an encoding needs. For example, `Map` keeps the curves of the paths as Bezier curves.
- The derived values are not ideal forms. Section 03 gives them.
- The map of the courses, the course map, is a `Map` of its own. `CourseLayout.RenderToMap` makes it from the courses, so the same pass 1 applies to it. Upstream makes the course map again when its `CourseLayout` changes (`MapDisplay.SetCourse`).

### The palette colors and the palette stack

A palette color (`SymColor`) is a color of the normal layer (`SymLayer.Normal`). It has these properties:

| Property | Meaning |
|---|---|
| C, color | A spatially constant color, independent of the color space. Upstream keeps a CMYK color (`CmykColor`), which is the shares of the ink of the CMYK process colorants of laser printing of the palette color. The color C is this CMYK value, with the ink that a display shows (`SymColor.ColorValue`). |
| α, opacity (`SymColor.Opacity`) | A spatially constant opacity. |
| B, blend mode (`SymColor.BlendMode`) | The compositing operation (`ColorBlendMode`). |
| Inks (`SymColor.GetInk`) | The inks of the palette color, one of each coloring technique (`ColoringTechnique`), each given or derived from another one (`SymColor.GetInkSource`). |
| Knockout (`SymColor.Knockout`) | The printing intent: keep the colorants below, or remove them. |
| Priority | The place of the palette color in the palette order. |

- C, α and B belong to the palette color alone. The coverage prototype G and the affine transformation M give where the palette color takes part, and they do not belong to the palette color. Section 03 gives M.
- The opacity of OCAD corresponds to α.
- For an OCAD map, B = Darken is the larger share of each colorant, and not the RGB minimum.
- The palette order is the order of `Map.AllColors`. Upstream draws the colors from the lowest to the highest.
- The palette stack is the transparency groups of the palette colors in palette order. Pass 2 composites them in this order (section 04). One palette stack is for all the maps, the courses included.

### The inks

- A colorant (`Colorant`) is a concrete colorant with which a coloring technique produces the colors: the process colorants C, M, Y and K of the ideal laser printer, the spot inks of the plates of plate printing, the colorants R, G and B of the display, or the base colors of the IOF. Each colorant belongs to one coloring technique (`Colorant.ColoringTechnique`). A colorant has a name (`Name`) and the CMYK value that shows it at full tone (`Appearance`). A base color has no such value, because it tells which color it is, and not with which values it is printed. A colorant of plate printing keeps its screen frequency and angle where they are defined (`Screen`, `ColorantScreen`).
- The process colorants C, M, Y and K always exist (`Colorant.ProcessColorants`), and so do the colorants of the display (`Colorant.DisplayColorants`) and the nine base colors of the IOF (`Colorant.IofBaseColors`): black, brown, yellow, blue, green, grey, the green for Ski-O, purple and orange. They are the same for all the maps, and they have no screen. A map adds its spot colorants to the process colorants (`Map.AllColorants`).
- An ink (`Ink`) is a mixture of colorants, apart from the palette color. An ink approximates a printing ink with the colorants of its coloring technique (`ColoringTechnique`), each with its share from 0 to 1 (`InkComponent`), and with its depth reduction method (`DepthReductionMethod`), which applies to the whole mixture. An ink has a name (`Name`). A missing component and the share 0 are different. Two inks can have the same shares.
- The coloring technique of an ink is the way to produce the colors that gives the colorants of the ink: laser printing (`ColoringTechnique.LaserPrinting`), plate printing (`ColoringTechnique.PlatePrinting`), the display (`ColoringTechnique.Display`) or the base colors of the IOF (`ColoringTechnique.IofBaseColors`). An ink of the CMYK process colorants of laser printing has a share of each of the four process colorants, and the shares are its CMYK appearance. An ink of the spot colorants of plate printing has shares of spot colorants. An ink of the display has a share of each of R, G and B, which mix additively: the shares are its RGB value, and white has all three at full tone. An ink of the base colors of the IOF is an IOF ink: for example, brown 50 % is the base color brown with the share 0.5. The opacity of a palette color is not a colorant.
- An IOF color (`IofColor`) is a base color with its percentage, or a mixture of base colors with their percentages: olive green is yellow 100 % with green 50 %. White is the paper, a mixture of no base colors. Each IOF color has one IOF ink (`IofColor.Ink`), whose shares are the percentages. The IOF ink of white has each base color with the share 0, as the paper covers the others. The 25 IOF colors of the symbols of the present map specifications of the IOF are `IofColor.StandardColors`, in the color order of the IOF.
- The identification of the map colors (`MapColorIdentification`) tells which IOF color each palette color of the maps is, or that it is an own color, by the names and OCAD ids of the palette colors. The user confirms each answer (`MapColorAnswer`), and the event keeps the answers. The files of OCAD and Mapper have no IOF inks, and the identification does not change the palette colors: a user of the IOF inks takes them from the event (`IIofInkSource`, `MapDisplay.GetMapColorAnswers`). The palette colors of the course map have their IOF inks from the program (`CourseLayout.SetCourseColors`, `CourseLayout.CreateCourseColor`): the purple of the courses and the lower purple are purple 100 %, also when their CMYK value comes from the map, the 50 % purple is purple 50 %, the black of the descriptions is black 100 %, and the white of the white-outs is white. The palette color of a CMYK value that the user gives has none. The content of the maps in an SVG file has the IOF inks ([VectorFiles.md](VectorFiles.md)). A presentation whose map colors are IOF colors draws the shades of the IOF colors (`InksOfShades`), and one with depth reduction methods of single IOF colors finds them by the IOF inks (`DepthReductionMethods.ForInks`). The others do not use the IOF inks.
- The program suggests the answers (`MapColorSuggester`), and does not use the CMYK values for it. The table of the symbol colors (`SymbolColorTable`) has the IOF colors that each map specification gives to the number of a symbol, for each use: points, lines or areas (`InkUse`). `SymDef.GetInkUses` tells what a palette color draws in a symbol definition, and `SymDef.IsFillOfLine` whether it fills a line between its edges, as the brown of a road.
- A palette color keeps its inks by their coloring technique, one ink of each coloring technique (`SymColor.GetInk`). A user of the colorants of a palette color takes the ink of the coloring technique of its target. Each palette color has an ink of the CMYK process colorants of laser printing, and its CMYK value (`SymColor.CmykColor`) is the shares of this ink. A palette color with a spot definition has an ink of the spot colorants of plate printing. A spot colorant can be a palette color by itself, at full tint (`SymColor.SpotColorant`): the ink of the spot colorants of plate printing of the palette color is the colorant alone, at the share 1.
- A depth reduction method (`DepthReductionMethod`) reduces the colorant separation of a colorant to 1 bit in each sample, and it has a name. A threshold method (`ThresholdMethod`) has an array of thresholds as such, or an AM screen of a frequency, an angle and a spot function, which makes its array on the grid of the device. The model-based error diffusion (`ModelBasedErrorDiffusion`) has no parameters, and makes the dots for the spread of the target device. The screen of a colorant of plate printing is its threshold method (`Colorant.DepthReductionMethod`). An ink can carry a method (`Ink.DepthReductionMethod`), which applies to all its colorants. An ink without a method uses the methods of its colorants, and a colorant without a method the default of the export, which fails and names the colorant and the ink when it has none (`DepthReductionMethod.SelectMethods`). The presentation gives methods to the uses of the inks of the CMYK process colorants of laser printing, and to the process colorants as the defaults of the export (`DepthReductionMethods`). The use of an ink is points, lines or areas (`InkUse`), and its method applies to all the palette colors of all the maps, the courses included. The use of the inks of one IOF color can have a method of its own, as an exception (`IofColorUse`): a palette color that is the IOF color has it, by the answer of the event or by its own IOF ink (`IIofInkSource`). So the method of a colorant is that of the use of the IOF color, without it that of the use of the ink, then that of the process colorant, and last the default screen (`DepthReductionMethods.ForInks`). The TIFF of the image export and the screened view reduce each sample once with the methods of its topmost use of an ink, on the four-color route (`FourColorRoute`, `CompositeDepthReduction`, section 04).
- The CMYK value of a color in an OCAD or Mapper file is where the palette color keeps the shares of its ink of the CMYK process colorants of laser printing. The imports make this ink from the CMYK value, the ink of the spot colorants of plate printing from the spot definition, and the ink of the display from an RGB value that a Mapper file gives. A value outside the range from 0 to 1 is bounded to it. The exports write the shares of the ink of the CMYK process colorants of laser printing as the CMYK value of the color, and the ink of the spot colorants of plate printing as its spot definition.
- An ink of a palette color is given, as the shares of its colorants, or derived from the ink of the palette color of another coloring technique, and the palette color keeps which (`SymColor.GetInkSource`, `SymColor.DeriveInk`). A derived ink of laser printing has the shares that its file gives. The palette color keeps only the source of a derived ink of the display, and gives its shares as Mapper derives them (`SymColor.GetDisplayInk`), whatever the color conversion of the drawing is. From an ink of laser printing, they are the RGB value of the CMYK value: R = (1 − C)(1 − K), and G from M and B from Y in the same way (`ColorConverter.CmykToRgb`). From an ink of plate printing, they are the product of the tints of its spot colorants: a colorant with the share f multiplies R by 1 − f(1 − r), where r is the R of the ink of the display of the palette color of the map that is the colorant as such (`SymColor.SpotColorant`), or without such a palette color the R of its CMYK appearance. No ink is derived from an IOF ink. [4]
- In a Mapper file, the CMYK value and the RGB value of a color are each given, or derived from the spot colors or from each other (the attribute `method` of the elements `cmyk` and `rgb`). The import keeps this as the sources of the inks, and the export writes it back, with a given RGB value. The CMYK values and the spot definitions of an OCAD file are given. A palette color whose file gives no RGB value, and each palette color of the course map, has an ink of the display that is derived from its ink of laser printing.
- The palette color order draws a palette color of a presentation on a display with its ink of the display, and SVG and a PDF write the RGB value of that ink. It draws a palette color of a presentation in RGB on paper with its ink of laser printing, and SVG and a PDF write the color of its CMYK value on paper. Of a presentation in CMYK, SVG and a PDF write the CMYK value, and SVG has the color of the paper beside it (section 04, _The color representation_). The rendering mode Colorants draws the palette color with its ink of the coloring technique of the drawing, or with its ink of the CMYK process colorants of laser printing when it has no ink of that technique (section 04).
- The CMYK process colors are the case of the four process colorants, and the spot colorants extend it. RGB is an ink of the display: a direct color when it is given, and a simulated appearance when it is derived. [1, 4]
- The overprint flag of an OCAD process color (`SymColor.OverPrint`) keeps the colorants below. The knockout flag of OOM removes them. The two flags give inverse printing intents. The knockout is apart from α and from B. The Mapper import sets `SymColor.OverPrint` only for a color that has a spot definition and whose knockout is off, and `SymColor.Knockout` only for a color that has a spot definition and whose knockout is on. The other imports set no knockout. The course map gives the knockout to its palette colors that do not overprint. The overprint flag does not tell whether a palette color erases the colorants that its ink has no component for: OCAD does not erase a spot colorant that a color has no share of.
- A colorant separation is the coverage of one colorant. A palette color whose ink has no share of a colorant leaves the colorant separation as it is. The share 0 % erases it, and a positive share sets the coverage. [1, 4, 12–13]

### The symbol definitions and the symbols

- A symbol definition (`SymDef`) defines a kind of object of a map: for example a `PointSymDef`, a `LineSymDef`, an `AreaSymDef` or a `TextSymDef`.
- A symbol (`Symbol`) is one object of a map: for example a `PointSymbol`, a `LineSymbol`, an `AreaSymbol` or a `TextSymbol`. A `PointSymbol` and a `RectLikeSymbol` have a location. A `LineLikeSymbol` has a path (`SymPath`). An `AreaLikeSymbol` has a path with holes (`SymPathWithHoles`).
- A glyph (`Glyph`) defines a point symbol definition, or a part of a line or an area symbol definition. Its parts (`Glyph.GlyphPart`) are lines, areas, circles and filled circles.
- The extra transformation of a glyph (`extraTransform`) transforms the points of the glyph, but not its line widths: for example for the scale at the corners and for the glyphs that decrease. So it is not an affine placement of a stroked shape.

### The symbol keys and the course object keys

- The identity of a `Symbol` is its symbol key (`Symbol.Key`). The maker of the `Symbol` gives it.
- In a `Map` that is read from a file or edited, `Map` gives the symbol key from a counter whose values it does not use again. When an edit replaces a `Symbol`, the replacing `Symbol` gets the same symbol key. The undo restores the symbol key, and a self-supporting vector file carries it.
- In the course map, `CourseLayout.RenderToMap` makes the symbol key from `EventDB`: from the course object key (`CourseObj.Key`) of the course object that made the `Symbol`, and from the index of the `Symbol` among the symbols of that course object. So a course map that is made again gives the same symbol keys to the same course object.
- The symbol key is unique in its `Map`, so the reference of a drawn object also gives the `Map`. All the drawn objects of a `Symbol` share its symbol key, so the symbol key is not the `id` of an SVG element. It is not `SymDef.SymbolId`, which is the number of a symbol definition.
- A course object (`CourseObj`) is one object of the courses on the course map: for example a control circle, a leg or a description. `CourseFormatter` and `TopologyFormatter` make the course objects of a `CourseLayout` from the data of `EventDB`, and `CourseObj.AddToMap` makes their symbols in the course map. One course object can make many symbols.
- The course object key (`CourseObj.Key`) is the identity of a course object. `CourseFormatter` or `TopologyFormatter` gives it at the place where it makes the course object. The key has three parts: the role of the place in the data of `EventDB`, the identifiers of `EventDB` that the place uses, and the `CourseLayer`.
- Each place has a role of its own, so two places do not give the same key. The class of the `CourseObj` is not a part of the key: when a whole leg becomes flagged, its key stays the same. The fields `controlId`, `courseControlId`, `courseControlId2` and `specialId` are associations that the selection uses, and not the identity.
- The symbol keys and the course object keys stay the same over the edits and over the course maps that are made again, as the mutations of the SVG DOM in a browser need them.

### The coverage prototypes

- A coverage prototype (`CoveragePrototype`) is the coverage G in its origin-bound form, before M places it. On the map side, G is a part of a `SymDef`: the full coverage (`CoveragePrototype.FullCoverage`), one hatching (an index in `AreaSymDef.hatchings`) or one area pattern in one palette color (an index in `AreaSymDef.patterns` and a `SymColor`). In an `AreaComboSymDef`, the component definition is a part of G. The glyph parts of the element of an area pattern can be in several palette colors, and the area pattern covers different points in each of them. So it has a coverage prototype in each of these palette colors.
- A periodic coverage G is a binary, spatially repetitive and origin-bound selector: for each point of the plane, G tells if the point is in the coverage. In mathematics, G is the indicator function of a set of the plane that the translations of a lattice do not change. The hatchings and the regular area patterns are periodic coverages. An irregular area pattern is a coverage prototype that is not periodic: of its translations, only the identity is certain to be a symmetry (section 03).
- For a point p of the drawing, the selector is G(M⁻¹p), where M is the affine transformation of a configuration (section 03). The prototype is origin-bound, and M is relative to the coordinates of the map. M keeps G binary and periodic.
- The full coverage is the whole plane: G(x, y) = 1 at each point. A constant function does not change in a translation, so it is periodic with each lattice. The full coverage is the trivial case of a periodic coverage, and not a kind of its own. No M changes it.
- The G of the points, the lines, the texts and the area fills is the full coverage. An opaque palette color with the full coverage is an ordinary case of the architecture, and not a special component.
- The dash patterns and the glyphs along a line are strokes and placements, and not lattices. The shared shapes of a glyph are not coverage prototypes. A glyph belongs to G only as the element of an area pattern (`PatternInfo.patternGlyph`).
- The pattern fills are coverages, and not paint functions or other properties of the rendering.
- Two periodic coverages that their M transform independently need not share a repeating unit.

### The hatchings and the area patterns

- The area fill (`AreaSymDef.FillColor`) is the solid fill of an area in one color. Its G is the full coverage.
- The area border (`AreaSymDef.BorderSymdef`) is the line symbol definition with which an area is bordered. `AreaSymDef.Draw` draws it along the main path and along each hole.
- The pattern fills are the hatchings (`HatchInfo`) and the area patterns (`PatternInfo`).
- A hatching (`HatchInfo`) has a color, a width, a spacing, an offset, an angle and a rotate mode. A hatching is a coverage prototype of its own: stripes, whose symmetries include all the translations along the lines. A cross hatching is two hatchings, so it has two coverage prototypes.
- An area pattern (`PatternInfo`) has an element (`patternGlyph`), the size of the element (`patternWidth`, `patternHeight`), an offset of the alternate rows by 1/2 (`offsetRows`), an angle, an offset, a rotate mode, a fill mode and the irregularity.
- The fill mode (`AreaSymDef.PatternFillMode`) clips the elements (`Clip`), or selects each glyph part of the elements by its own points and center: the glyph parts that are entirely inside (`CompletelyInside`), centered inside (`CenterInside`) or partially inside (`PartiallyInside`) the area. The area does not clip a selected glyph part. Upstream (`GlyphPartFilter`) and Mapper select each glyph part separately, and not the complete element. [3, 5]

![Figure 3](figures/figure-3.png)

Figure 3. The fill modes: clip the elements, or select the glyph parts that are entirely inside, centered inside or partially inside the area. In the figure, each element has one glyph part.

- The lattice is the arrangement in which an area pattern repeats its element. The size of the element and the offset of the rows give the lattice. The center of an element is its origin, the point that the lattice places at a lattice vector.
- The lattice and the element can turn independently. The point e of the element at the lattice vector v is at L(v) + E(e), where L is the affine lattice transformation and E is the affine element transformation. E applies in the frame of the drawing, to each element about its own lattice point. [3]
- In OCAD, the structure angle of the symbol (`PatternInfo.patternAngle`, `HatchInfo.hatchAngle`) turns the lattice alone. The angle of an area object (`AreaSymbol.Angle`) turns the lattice and its elements together. [3]

![Figure 4](figures/figure-4.png)

Figure 4. The lattice can turn apart from its elements, and both can also turn together.

- The rotation center (`AreaSymbol.RotationCenter`) is the point about which the angle of an area object turns its hatchings and its area patterns. It is also their origin: the transformation of a hatching is T(rotation center) · R(angle of the area object) · R(structure angle). The OCAD import sets the rotation center to the origin of the map. The Mapper import takes it from the pattern origin of the object (`rotationCoord`).
- The rotate mode (`AreaSymDef.RotateMode`) is `Always`, `ManualOnly` or `Never`. In this specification, `ManualOnly` is the same as `Always`: M takes the angle and the rotation center of the `AreaSymbol`. Only `Never` leaves them out, as the drawing of upstream does. The difference is in the editing: when the object or the map turns, `Always` turns the angle with it, and `ManualOnly` keeps the angle.
- The elements of an irregular pattern (`PatternInfo.irregular`, with `irregularVarX`, `irregularVarY` and `irregularMinDist`) move a random but deterministic distance. The seed comes from the rounded position of the element. `Map` keeps the randomness as a definition.

### The lines

- A line symbol definition (`LineSymDef`) has the dashes (`DashInfo`), the double line (`DoubleLineInfo`), the shortening and the pointy ends (`ShortenInfo`), and the glyphs along the line (`GlyphInfo`). A `LineComboSymDef` gathers other line symbol definitions, its component definitions.
- The base path is the `SymPath` along which a `LineSymDef` is drawn. For a line object, it is `LineLikeSymbol.Path`. For the border of an area, it is the main path or a hole of the `AreaLikeSymbol`.
- The ideal form of a line is the base path with the flags of its points, the `LineSymDef` with its `DashInfo`, `DoubleLineInfo`, `ShortenInfo` and `GlyphInfo`, and the metric. `Map` keeps it. Section 03 gives the derived values of a line.
- The corner points and the dash points of a path (`PointKind.Corner`, `PointKind.Dash`) divide a line into segments. The start and stop flags of the points delimit the subpaths of a path (`SymPath.GetSubpaths`), for example for a border of a double line.
- A double line (`DoubleLineInfo`) has a fill and two borders, the left and the right border. `doubleThick` is the distance between the borders and the thickness of the fill.
- The measure of the line is the metric that the source means to be used. `Map` keeps it in its ideal form (`Map.UseEuclideanMetric`). The metric of a map is `Map.MapDistanceMetric`.
- The OCAD metric is the larger coordinate difference plus half the smaller one (`SymPath.BizzarroDistance`): a norm whose unit circle is an octagon. A map uses the OCAD metric when its view parameter `p` is 1. The Mapper maps use the euclidean metric. The OCAD metric is best effort.
- The shortening of a line is measured with the metric of the map. The text along a line is measured with the OCAD metric in all the maps, as current OCAD does.
- [OcadLines.md](../OcadLines.md) gives how OCAD draws the lines: the metric, the dashes, the double lines, the glyphs along a line and the text along a line.

### Beside the palette stack

- The templates (`TemplateInfo`) are not palette colors. The templates of a drawing are those of the background map, and upstream draws them under and over its palette colors (`Map.Draw`). A template that is an OCAD or Mapper map is a `Map` of its own. Its palette colors are in the palette stack as one block, below or above the palette colors of the map whose template it is. A template that is an image is beside the palette stack.
- The layers of `SymLayer` are layers in the sense of image editing. The image layer (`SymLayer.Image`) is below all the normal layers, and the layout layer (`SymLayer.Layout`) is above them. Their objects have a special symbol definition (`ImageSymDef`), and they are not palette colors.
- The normal layer (`SymLayer.Normal`) is between the image layer and the layout layer. It holds the transparency groups of the palette colors in palette order, as a group of layers holds layers in image editing.
- Upstream draws the image layer and the layout layer with the same loop as the colors (`DrawColor`), through two pseudo-colors without a color value (`Map.ImageColor`, `Map.LayoutColor`). They are not palette colors.
- The templates that are images, the image layer and the layout layer have no palette color coverages. They are drawn beside the palette stack (section 04).

## 03 / The intermediate layer

`Map` makes the intermediate layer from the map alone, in pass 1. The intermediate layer is not source data, and `Map` stays the source. This section gives the units of the intermediate layer, their configurations, and the derived values with their forms.

### Pass 1

- Pass 1, layer instantiation, makes the palette separations and their palette cutters from the map alone. It takes no rectangle and no resolution of a drawing. To keep to the rectangle of a drawing is the work of pass 2.
- Pass 1 takes the visible symbol definitions that have a palette color, and their visible symbols, wherever the symbols lie.
- The templates that are images, the image layer and the layout layer are not in the intermediate layer. A template that is a map has the intermediate layer of its own `Map`.
- The symbol definitions give the derived values of the palette color coverages of their symbols.

### The palette color coverages, the palette separations and the palette cutters

- A palette color coverage of a symbol (`SymbolCoverage`) is the coverage of one `Symbol` in one palette color with one coverage prototype G: the triple (`Symbol`, `SymColor`, G). Its coverage is G under M inside the union of its clipping objects.
- A symbol has one palette color coverage for each G in a palette color. Usually it has one. A cross hatching gives two, as upstream imports it as two hatchings of one color (`OcadImport`).
- A palette color coverage of a symbol refers to its `Symbol`, its `SymColor` and its G, and it copies nothing. It keeps its own derived values.
- A palette color coverage of a symbol is a coverage, and not a separation. A separation is named by what it separates by, as the colorant separation and the palette separation are.
- A palette separation (`PaletteSeparation`) is the palette color coverages of the symbols in one palette color. It keeps its palette cutters as a derived value.
- A palette cutter (`PaletteCutter`) is the palette color coverages of the symbols in one palette separation that have the same configuration. It cuts the uniform color of the palette color to the coverage that G under M gives inside the union of its clipping objects.
- Each palette color coverage of a symbol is in one palette cutter, and each palette cutter is in one palette separation.

### The configurations

- The configuration of a palette color coverage of a symbol is its palette color, its G and its effective affine transformation M. M comes from the `Symbol` and from G.
- M is an invertible 2D affine transformation of G, and its default is the identity. M can translate, rotate, scale, shear or reflect G. The translation and the rotation are necessary now, and the architecture admits all the invertible 2D affine transformations.
- For a hatching or an area pattern, M comes from the angle and the rotation center of the `AreaSymbol` (`Angle`, `RotationCenter`) and from the angle and the offset of G. The rotate mode `Never` leaves out the part of the `AreaSymbol`.
- Two configurations are the same when they give the same coverage: the palette color and the coverage prototype are the same, and M₁⁻¹M₂ is a symmetry of G. A symmetry of G is an affine map S for which G∘S = G.
- The symmetries of a regular area pattern include the translations of its lattice. Of the translations, only the identity is certain to be a symmetry of an irregular area pattern, so the normal form keeps the translation of its M. The symmetries of a hatching include all the translations along its lines, and the translations across them by multiples of the spacing. All the maps are symmetries of the full coverage. So the palette color coverages with the full coverage in one palette separation are one palette cutter.
- A normal form decides the sameness. The translation of M is reduced into a fundamental domain of the translations that are symmetries of G, and it is rounded to a fixed precision. The configurations with the same normal form are the same, and the relation is an equivalence.
- The effective transformations can vary by symbol, by object and by element. Pass 1 makes a palette cutter for each configuration that no palette cutter has yet, and not only one for each symbol. The configurations that are the same share one palette cutter. The composition by palette color does not change.

![Figure 5](figures/figure-5.png)

Figure 5. One coverage prototype in four configurations: the prototype, two rotations and a translation. The palette cutters of the configurations refer to the same prototype, and the M of each gives its phase and its direction.

### The clipping objects and the union

- A clipping object (`ClippingObject`) limits the extent over which G of its palette cutter applies. It gives no color and no alpha. The clipping objects of a palette color coverage of a symbol are its derived values.
- The union of the clipping objects of a palette cutter is a true union, also where each area fills with the even-odd rule.
- The coverage of a palette separation is the union of the coverages of its palette cutters. The union can stay implicit in the rendering, but the palette color coverages of the symbols cannot be left out.
- The clipping objects of a clipped pattern fill are the areas of the palette color coverages of the symbols in a palette cutter. So the overlapping areas of one configuration get the pattern once, in their union.

### The selected elements

- OCAD and OOM keep the clipped pattern fills apart from the fill modes that select glyph parts by their relation to the area. Pass 1 resolves this difference, and not the composition by palette color. [3, 5]
- A clipped pattern fill keeps its coverage prototype G, and its clipping objects are the areas (section "The clipping objects and the union").
- A fill mode selects each glyph part of the elements by its own points and center, and not the complete element, as upstream (`GlyphPartFilter`) and Mapper do.
- The glyph parts that a fill mode selects are clipping objects of the palette color coverage of the symbol with the full coverage, and the area pattern has no palette color coverage of its own for them. Each selected glyph part is a shared shape of the glyph of the area pattern, at a single placement within M. Pass 2 composites the selected glyph parts as it composites the glyph parts of a point symbol.
- The placements of the elements of an irregular pattern are derived values of the palette color coverage of the symbol with the irregular area pattern. The composite representations of the selected glyph parts are left to a later refinement.

### The derived values

- A derived value is a result that `Map` gives from the ideal form for the needs of the channels. It is not an ideal form, but a practical adaptation of the ideal form. Its form depends on what the implementations that the channels choose need: for example, the dashes on a curve can be Bezier pieces, polylines or both.
- `Map` offers the known channel conversions as the means to make the derived values. `Map` offers all the geometric conversions, and their results are forms of `Map`: shapes, strokes, placements and polylines. For example, the conversion of the arcs into Bezier pieces is a channel conversion of `Map`.
- `Map` keeps a derived value where the shared use of the channels or a cache of the results makes it sensible. A derived value is calculated when it is necessary the first time, and it becomes invalid when the map changes. A derived value that `Map` keeps acts as a computed value of reactive programming. Upstream keeps derived values in the same way, for example `SymPath.flatpoints`, `TextSymbol.wrappedText` and `Symbol.boundingBox`.
- A palette color coverage of a symbol keeps its own derived values: for example the clipping objects, the parts of a line, the fitted dash patterns, the runs of dashes in the euclidean measure, the offset curves, the placements and the glyph parts that a fill mode selects.
- A derived value that depends on a definition alone belongs to the definition: for example the shared shapes of a glyph and a pattern tile.
- A palette separation keeps its palette cutters as a derived value.
- The channel conversions of the lines are, for example, the runs and the single dashes in the euclidean measure, a dash table, the repeated placements with a euclidean step, the pieces of the base path, the offset curves, and the expansion into single dashes and single placements. The channel conversions of the pattern fills are, for example, the placements of the elements of an irregular pattern, and a pattern tile that the conversion composes from single elements.

### The forms of the derived values

- A clipping object has a shape that is drawn (`ClippingObject.Shape`), a fill or a stroke, and a placement (`Placement`). For a filled shape, the shape is the outline of the area. For a stroked shape, the shape is the path at the middle of its stroke shape.
- A shape (`Shape`) is a path (`PathShape`), an ellipse (`EllipseShape`), an arc (`ArcShape`) or a text run (`TextShape`). The shapes keep the ellipses and the arcs as ellipses and arcs, as the channels make polylines of them each in its own way. The border of a double line is an offset path.
- In the painting models of PostScript, PDF and SVG, a path is painted with a fill or with a stroke. A fill paints the inside of the path by a fill rule (the operator `f` of PDF). A stroke paints the band that a pen draws along the path (the operator `S`).
- A filled shape (`FilledShape`) is the one kind: it paints the inside of its shape by its fill rule (`FilledShape.FillRule`). A stroked shape (`StrokedShape`) is the other kind: a shape that a pen draws along its path.
- The stroke shape is the band that the pen of a stroked shape covers along its path: its coverage. SVG 2 calls it the stroke shape. With round caps and joins, it is the Minkowski sum of the path and a disk as wide as the pen, that is the area that the disk sweeps.
- A stroke (`Stroke`) has the width (`Width`), the caps (`Caps`), the join (`Join`), the miter limit (`MiterLimit`), and the dash pattern and its phase (`DashPattern`, `DashPhase`). A stroke has no color, as the palette color gives the color. The symbol definitions give the caps and the joins together as a line style (`LineStyle`).
- The dash pattern and the dash phase of a stroke are in the measure of the channels: euclidean, along the own path of the stroked shape, as `stroke-dasharray` and `stroke-dashoffset` of SVG, the dash pattern of PDF and the dash effect of Skia measure. They belong to the runs of dashes. The dash structure in the measure of the line is the fitted pattern of a part of a line, and not a part of `Stroke`.
- A text run (`TextShape`) is a word, or a grapheme where the character spacing is more than 0, at its own position. It has the text, the font family, the size, the effects and the top left corner. The channels take the positioned runs as they are, and the positions stay as Purple Pen measures them.
- The top left corner of a text run is a point in the coordinates of its placement, whose Y axis points up as the axis of the map does, and the glyphs of the run lie below the corner, along the X axis. The drawing lays out a text with its Y axis down. That mirror of the Y axis is a part of the text run, and not of its placement, so the innermost step of the placement of a text is the pose of the text.
- The framing of a text run in the style `FramingStyle.Line` is one line: a stroke of the full width with the joins of the symbol, as the PDF export of OCAD draws it.
- The shared shapes of a glyph are one shape for each part of the glyph, and each placement of the glyph refers to them. Stretched and diminishing glyphs get shapes of their own.
- A pattern tile is one cell of an area pattern, which a channel conversion composes from single elements.

### The placements

- A placement (`Placement`) gives one or more poses. Each reader asks a placement for its poses.
- A pose is a point and an angle (x, y, θ). In the plane, it is a rotation and a translation, that is a rigid motion.
- A placement keeps its sequence of steps (`Placement.Steps`): the affine transformations in the order in which the symbols set them. The pose is the innermost step. The placement composes its steps into one matrix (`Matrix`). Skia composes nested transformations with its own rounding, so with the same steps in the same order, the coverage is the same to the pixel.
- A single placement keeps one pose.
- A repeated placement keeps its path, its first position along the path, its step and its count. It calculates its poses from the path: the point of the path at each position along the path, and the direction of the path there, with the method of the drawing. Only an encoding that gives a repeated placement to an abstraction of its channel reads the path and the step.
- A position along the path is a distance from the start of a path, in the measure of the line: the arc-length parameter s of the path. The step is the distance between two adjacent positions of a repeated placement, and the count is the number of its poses.
- The evenly spaced glyphs of each part of a line are one repeated placement of the shared shapes, on straight and curved parts alike. On a Bezier curve, the glyphs of the OCAD spacing repeat by quarters, so the quarters have different steps.
- The glyphs at the corners, at the dash points, at the start and at the end of a line are single placements of the shared shapes.

### The structure of a line

- `Map` keeps the ideal form of a line (section 02). The structure of a line also has what PDF and SVG cannot describe: the parts as pieces and offsets of the base path, the measure of the line, the fitted pattern of a part, the end dashes and the exceptions of fix 020. These are derived values, and they are the same for all the channels.
- A line component is one of the components that a `LineSymDef` draws from the base path: the main line, the secondary line, the double line fill, a double line border, the pointy ends or the glyphs along the line.
- A piece is an interval of the base path: its start and its end, as positions along the path in the measure of the line. The start and stop flags of the points and the shortening give the pieces of a line component.
- An offset is the distance of a line component from the base path, to the side.
- A part of a line is one line component on one piece of the base path, with its offset: the triple (line component, piece, offset).
- A segment is the section of a piece of the base path between corner and dash points. The fitting gives a dash pattern to each segment, but it calculates the segments of a part of a line together: the minimum gaps apply to the longest segment only, and the decreasing glyphs to the first and the last segment. A segment is not a part of a line.
- The fitted dash pattern (`ComputeDashDistances`) is the dash and the gap that the fitting gives to each segment of a part of a line.
- The end dashes of adjacent segments merge into one dash at a corner point or a dash point.
- An exception of fix 020 is a dash from which the rule of fix 020 leaves out the vertex.
- The offset path is the shape of a border of a double line in its ideal form: the base path and the offset. Its dash pattern is measured along the base path, so the dashes and the runs of a border are the dashes and the runs of the base path moved aside, as in OCAD. The rule of the corners of the offset belongs to the shape, and the join belongs to the stroke. The offset curve is a derived value.
- With the OCAD spacing (`SpacingMethod.OCAD`), each quarter of a Bezier curve has its chord in the metric of the map as its length in the measure. Within the quarter, the dashes and the glyphs are in proportion to the euclidean length of the arc.
- The flattened path (`SymPath.GetFlattenedPoints`) is the polyline that approximates the curves of a path. A vertex is a point of the flattened path, and an edge is the straight piece between two adjacent vertices. The ideal form keeps the curves. A derived value can keep a polyline, and an encoding can choose one.
- A run of dashes is the middle dashes of a segment as one periodic dashed line. The runs in the euclidean measure are the same for Skia, PDF and SVG, as their dash patterns measure the path euclidean.
- With the OCAD spacing, the runs on a Bezier curve are by quarter, and the pattern of a run is scaled by the arc and the chord of its quarter. With the OCAD metric, the runs are also by straight edge: the OCAD metric measures a straight edge as a constant times its euclidean length, so the pattern of the run is scaled to euclidean by the direction of the edge. The dashes over a vertex are then single.
- The composed dashed line is the form of a line for a channel whose dash pattern measures the euclidean length: the runs and the single dashes. An encoding writes it (section 04).

## 04 / The rendering side

The rendering side reads the intermediate layer. It keeps none of the results of the channel conversions that the encodings make themselves. This section gives pass 2, the rendering modes, the encodings and the channels, what is drawn beside the palette stack, the SVG channel, and the drawn objects and the files.

### Pass 2 and the transparency groups

- Pass 2, layer composition, takes the palette separations in palette order. For each palette separation, an encoding writes the transparency group of its palette color. Each palette color has one transparency group.
- The content of the transparency group of a palette color is the color C on the coverage of its palette separation. The group is composited once onto the backdrop, with the opacity α and the blend mode B of the palette color. So the overlaps of one palette color do not get α twice.
- The palette color coverages of the symbols in one palette color give its binary coverage together, by union. In the direct compositing of the colors, C, α and B apply once to that coverage, and not to each palette color coverage separately. The operations by colorant are a separate concern of the rendering modes.
- In the group, the encoding writes each palette cutter with one fill and one clip, or each palette color coverage of a symbol separately.
- Pass 2 does not call the drawing code of the symbols (`Draw`). The palette colors of a map are drawn from the intermediate layer only.
- The union can stay implicit in the rendering, but the palette color coverages cannot be left out. To draw the shapes of a palette color into one layer while the symbols are drawn, and to apply α and B to that layer, gives the same appearance, but not this architecture.
- Pass 2 keeps to the rectangle of a drawing, as pass 1 makes the intermediate layer of the whole map.
- The complete palette stack can be isolated, for example with `isolation: isolate` in SVG, to constrain its blending to the drawing. The antialiasing of the boundaries is a concern of the rendering, and not a property of the binary coverage.

![Figure 6](figures/figure-6.png)

Figure 6. The overlap of two palette color coverages of one palette color must not get the opacity α of the palette color twice. The full coverage isolates the principle of the compositing.

- In the transparency model of PDF (ISO 32000), this unit is a transparency group. The objects of the group are composited into one result, and the result is composited onto the backdrop with the opacity and the blend mode of the group. The model of W3C (Compositing and Blending) calls it a group, and image editing and `saveLayer` of Skia call it a layer. [10]
- A group is composited in a blending color space, which can be RGB, or CMYK with spot colorants. The separable blend modes, for example Darken and Multiply, apply to each color component. So the group is the same in all the rendering modes, and only the blending space changes. In a CMYK group, Darken takes the larger share of each colorant, as the PDF export of OCAD does.
- OCAD applies B only in its PDF export, and not in its own view. Mapper applies α to each shape, so Mapper is not the oracle of α where the shapes of one color overlap.

### The rendering modes

- A rendering mode (`RenderingMode`) is a color configuration of pass 2. The work has two rendering modes:
  - The palette color order (`PaletteColorOrder`). Each palette color composites as one color, in palette order: its ink of the display, or its ink of laser printing (`TransparencyGroup.ColorValue`). An ink of the display is an RGB value, and the Skia encoding takes it as it is. An ink of laser printing is a CMYK value, to which the color conversion of the drawing gives a color. It blends in RGB, as upstream draws. Normal, Darken and Multiply blend each of R, G and B apart from the others, so this mode composites by the colorants of the display.
  - The colorants (`Colorants`). The palette colors split into the colorants of their inks (`TransparencyGroup.InkComponents`), and the coverage of each colorant is its colorant separation. The shares of the visible process colorants in a pixel convert together, as one CMYK color, with the color conversion of the drawing, which is that of the paper in the map display (_The color representation_). The colorant separation of each visible spot colorant is tinted with the CMYK appearance of the colorant and multiplied into the image.
- All the rendering modes use the same intermediate layer, and a rendering mode does not change it. The transparency group of a palette color is the same in each mode, and only the blending color space changes.
- The intermediate layer is independent of the color configuration. The same coverages serve the views of the editing, the simulated overprinting, the physical colorant separations and the output of the transparency flattening. This is a capability of the architecture, and not a prescription of the implementations of the rendering modes. OCAD keeps its view apart from the behavior of the colors in print, and OOM simulates the overprinting. [2, 4, 11]
- The render options give the rendering mode (`RenderOptions.renderingMode`), the colorants that the drawing shows (`RenderOptions.visibleColorants`) and the inks of the drawing (`RenderOptions.inkSource`). The drawing asks for the ink of each palette color (`IInkSource.GetInk`), and does not select it. The inks are now those that the maps give (`InksOfMaps`): of the display, of laser printing, which are the CMYK values, or of plate printing, where the ink of laser printing stands in for a palette color without an ink of plate printing. In a presentation whose map colors are IOF colors, a palette color that is an IOF color, or an own color with a shade, has the RGB value or the CMYK value of its shade as its ink (`InksOfShades`): the IOF color of a palette color of the map comes from the answers of the event (`MapDisplay.MapColorIdentification`), and that of a palette color of a course from its IOF ink. The default of the rendering mode is the palette color order with the inks of the display, so the tests of upstream draw as upstream does, except for the RGB values that Mapper maps give. The default inks of the rendering mode Colorants are those of plate printing.
- The rendering mode and the inks follow from the presentation (`MapPresentation`). One class prepares them for the map view and for each print and export (`PresentationDrawing`, `MapDisplay.Drawing`), with the color conversion and with what the target is: the raster of a view or of an image, the raster of a printer, a PDF, an SVG, or the colorant separations of the four-color route.

| Presentation | Rendering mode | Inks | Conversion |
| --- | --- | --- | --- |
| display, RGB | palette color order | of the display | of the display |
| paper, RGB | palette color order | of laser printing | of the paper |
| paper, CMYK | colorants, and in a PDF or an SVG the palette color order | of laser printing | of the paper |
| paper, spot colors | colorants | of plate printing | of the paper |
| paper, CMYK, whose dots NotPurplePen makes | colorants, on the four-color route | of laser printing | of the paper |

- The Skia encoding composes the colorants (`IColorantCompositionEncoding`), and the PDF encoding writes them into a file in CMYK, whose reader or printer composites them. The SVG encoding, a PDF in RGB, and a graphics target without an encoding draw each mode as the palette color order.
- In the palette color order, the map display takes the hidden colorants of the display (`MapDisplay.HiddenColorants`) out of the finished drawing, the paper and the images included. R, G and B mix apart from each other, so the others stay as they are in each pixel. White paper without R is cyan.
- In the rendering mode Colorants, the color of the group of a palette color in the colorant separation of a colorant is the share of the colorant in the ink of the palette color in the drawing (`TransparencyGroup.InkComponents`). The color matrix of a map (`Map.ColorMatrix`) applies in the palette color order only. The group composites in the blending color space of the colorant, with α and B: Normal sets the share, Darken takes the larger share, and Multiply takes the complement of the product of the complements. A colorant that the ink has no component for stays as it is, or is erased when the palette color has the knockout (`SymColor.Knockout`).
- The palette colors of the course map that do not overprint have the knockout (`CourseLayout.CreateCourseColor`). So they erase the colorants of the maps below them, as they cover them in the palette color order. An overprint color of the course, such as the purple that the course appearance blends (`PurpleColorBlend.Blend`), leaves them. Purple Pen prints and exports the courses together with the map, and in the imaging model of PDF a color that does not overprint erases the colorants that it does not name (ISO 32000-1, 8.6.7).
- In PDF, the rendering mode Colorants gives the group of a palette color a color of the color space of the colorants of its ink: `Separation` for one colorant, and `DeviceN` for several (ISO 32000-1, 8.6.6). The components of the color are the shares, also a share of 0, which erases the colorant. The process colorants have the names `Cyan`, `Magenta`, `Yellow` and `Black`, which a device takes as its own colorants. The alternate color space is DeviceCMYK, and the tint transformation multiplies the tints of the colorants, so a device without a spot colorant shows its CMYK appearance. A spot colorant whose name is that of a process colorant, or of another spot colorant of the file, gets a number after its name, as two colorants are two plates.
- In PDF, a palette color without the knockout overprints, so a colorant that its ink has no component for stays. With B = Normal, its group is not isolated and sets the overprint (`/OP`, `/op`). With Darken and Multiply, its group is isolated and does not overprint: the share of a colorant that an isolated group does not paint is 0, which these blend modes leave. The group of a palette color with the knockout is isolated and does not overprint, so it erases the colorants that its ink has no component for (ISO 32000-1, 11.7.4). With a blend mode other than Normal, the PDF encoding leaves them, unlike the Skia encoding. No map that Purple Pen reads has such a palette color.
- In the palette color order, a PDF in CMYK has each palette color as a DeviceCMYK color, and its page blends in CMYK. So its colorant separations are those of laser printing by colorants. In the overprint mode `ByPaletteColor`, a palette color with the overprint flag leaves the process colorants of which it has the share 0 (`TransparencyGroup.KeepsColorantsWithoutShare`, `/OPM 1`), as the PDF export of OCAD writes it. The Skia encoding does not apply this.
- A drawing with the inks of laser printing has only the process colorants: it draws each palette color with its CMYK value, or with that of its shade. The four-color route draws the colorant separations of the TIFF of the image export and of the screened view of the map display in this way (`FourColorRoute`, `PresentationDrawing.ScreenedView`).
- The four-color route takes the colorant separations with a context layer (`IColorantSeparationReceiver`, `ColorantSeparations.Context`), which gives for each subsample the topmost palette color and the topmost use of its ink (`PaletteColorUse`). For it, the coverage mask of the group of a palette color has the use of the ink in each subsample (`SkiaEncoding.WriteUses`): the group writes its points first, then its lines and last its areas, and a later use takes the place of an earlier one. So an area covers the lines and the points of its own palette color, which have the same shares, and no line with a screen of its own stays in the area. The route draws without antialiasing, so each value of the mask except 0 is a full coverage, and the colorant separations are the same as with a mask without the uses. Each palette color and use has a number in the order in which they are written, so the largest number in a result pixel is that of its topmost use.
- What is drawn beside the palette stack covers the colorants below it in its place in the stack, as it covers the palette colors below it in the palette color order. For a receiver of the colorant separations (`RenderOptions.colorantSeparationReceiver`), as in the four-color route, it gives the shares of C, M and Y as the complements of its red, green and blue, and no K.
- Upstream gives the rendering with the render options (`RenderOptions`). For example, `blendOverprintedColors` blends the colors that have the overprint flag with Darken, and `colorBeginDrawExclusive` and `colorEndDrawInclusive` draw only some of the colors.
- The reuse of the coverage prototypes avoids copies of the geometry. The composition by palette color prevents the repeated application of a palette color. Neither of them resolves the colorants that different palette colors share. For example, the cyan in a green ink of cyan and yellow and the cyan in a blue palette color are resolved in the same colorant separation before they mix with the other colorants.

![Figure 7](figures/figure-7.png)

Figure 7. An illustrative comparison: a green of cyan and yellow overlaps a blue of cyan. The example in the rendering mode Colorants assumes that the overprinting keeps the yellow. The colors are not color-managed simulations.

- For the Mapper maps, the separations that Mapper exports are the oracle of the colorant separations. Mapper draws the separation of each spot colorant in priority order: the mixtures draw with their factors, the knockout erases the colorants that the palette color has no component for, and a later palette color replaces an earlier one. A palette color without a spot definition is not in the separations. The rendering mode Colorants draws the colorant separations by the same rules. The overprinting simulation of Mapper tints each separation with the CMYK appearance of its colorant, multiplies it into the image, and blends the normal drawing over the result with an alpha of 0.25. It is a simulation, and not an oracle (the preface).

### The color representation

- The colors of the architecture are independent of the color space. The architecture supports RGB, CMYK and compositions of spot colorants without a change of the coverages.
- An encoding keeps the explicit CMYK components where its channel can keep them, with an RGB representation for the display. OOM distinguishes the RGB of the desktop, the process CMYK and the settings of the spot colorants. [4]
- The color of a pen or of a brush is an RGB value or a CMYK value (`PaintColor`: `RgbColor`, `CmykColor`). An RGB value has its color, and shows as it is in each drawing: the ink of the display of a palette color, and the colors of the user interface, for example those of a highlight. An SVG and a PDF in RGB write it as it is, and a PDF in CMYK writes the CMYK value that PDFsharp derives from it.
- A color conversion (`IColorConverter`) gives a color to a CMYK value, which has none of its own. The application has two: that of the paper and that of the display.
- The conversion of the paper (`PaperColorConverter`) gives the color of offset printing on coated paper, as the characterization data FOGRA51 has it. An ICC profile keeps the data as a table of CIELAB values with seven steps of each process colorant, and the values between the steps are interpolated linearly (`CmykProfile`). The table differs from the 1,617 measured patches by 0.45 ΔE2000 at most. The colors are relative to the white of the paper, without black point compensation. The conversion gives them in CIELAB (`PaperColorConverter.ToCielab`), and in sRGB for a display. White is 255, 255, 255, and a value with 100 % of black is 0, 0, 0.
- The conversion of the display (`DisplayColorConverter`) is the formula of OCAD and OOM: R = (1 − C)(1 − K), and G from M and B from Y in the same way (`DisplayColorConverter.ToRgb`).
- The map display tells which conversion its drawing has (`MapDisplay.ColorConverter`), by its presentation: that of the display when the medium is a display and the map colors are the own numbers of the map, and otherwise that of the paper.
- A shade (`Shade`) is the color that an IOF color or an own color must have, as a CIELAB value relative to the white of the paper. It has the RGB value that shows it, or the nearest one in each of R, G and B where sRGB does not have the color, and the CMYK value that prints it. A shade table (`ShadeTable`) gives each IOF color its shade.
- The shade table PMS (`ShadeTable.Pms`) has the PMS colors that the IOF gave for spot color printing (ISOM 2017, section 2.12.1): brown 471, yellow 136, blue 299, green 361, grey 428 and Purple, and 354 for the green for Ski-O (ISOM 2000). Their CIELAB values are those of the color book PANTONE+ Solid Coated-V3 of Adobe. Black is the black of FOGRA51, and orange has its CMYK value in IOF 2024, as the IOF gave no PMS color for it. A percentage s is a screen on the paper: X(s) = (1 − t)·X of the paper + t·X of the full tone, and Y and Z in the same way, where t = s + 0.64·s·(1 − s) has the dot gain of offset printing, 16 % at the share 50 % (ISO 12647-2). A mixture is an overprint: the reflectances of its parts relative to the paper multiply.
- The shade table IOF 2024 (`ShadeTable.Iof2024`) has the CMYK values of the guide of the IOF (IOF Printing and Colour Definitions, revision 4, chapter 6), read with the conversion of the paper. Another percentage has the values between the nearest percentages of the guide, with 0 % as the paper. Another mixture is an overprint of its parts in each process colorant: 1 − (1 − a)(1 − b). The guide has no grey, which is black 23 %, as in ISOM 2000.
- The CMYK value of a shade of PMS and of an RGB value is the nearest one of the paper by ΔE2000, in whole percents (`CmykProfile.FindNearest`). Grey and black have black alone. Another color has only so much black that the difference is at most 2 ΔE2000, or as small as it can be where the paper does not have the color.
- A file tells which colors it has. The output intent of a PDF in CMYK is FOGRA51, by its name in the registry of the ICC, and that of a PDF in RGB is sRGB with its profile (ISO 32000-1, 14.11.5). An SVG in CMYK has the profile of the conversion of the paper, to which its `icc-color()` values refer. PNG and JPEG data declares its colors sRGB.

### The encodings and the channels

- An encoding writes the drawing for one channel. A channel is an output for which an encoding writes. The rendering channels of the work are Skia, PDF and SVG. The printing draws the pages with Skia.
- An encoding writes its channel directly, and not through `IGraphicsTarget`. The SVG encoding writes SVG, the PDF encoding writes the objects of PdfSharp, and the Skia encoding writes an `SKCanvas`. The vocabulary of a channel belongs to its encoding. A shared drawing interface would level it to the subset that all the channels share.
- An encoding chooses the channel conversions of `Map` that its channel can use, and it writes their results in the vocabulary of its channel. Its own conversions are only the conversions into that vocabulary, for example into SVG elements and attributes, PDF operators and resources, or Skia objects, and the adaptations to the deviations of its channel that no general conversion covers. An encoding does not keep the results of its own conversions.
- When an encoding needs information, `Map` keeps it, and the encoding recognizes no structure. Where the implementation of a channel does not agree with the ideal form, the encoding chooses a channel conversion of `Map`, for example a polyline.
- A channel offers abstractions: for example the dash pattern of PDF and SVG, the 1D path effect of Skia and the markers of SVG.
- A base case is a case that a channel solves with an abstraction of its own. In a base case, the encoding converts the structure directly into a structure of the channel. In the other cases, it splits the structure. The splitting ends in single dashes and single placements, which each channel draws directly. This splitting is the expansion.
- A structure of the derived values is of benefit when it lets the channels solve the base cases with an abstraction that they offer.
- This division follows the legalization of a compiler. An operation that the target supports directly is legal, and the other operations are expanded (LLVM: Legal, Expand, Custom). The channel conversions of `Map` are the general expansions, the choice of an encoding is the table of what is legal, and the own conversions of an encoding are the custom lowering and the emission.
- An encoding writes a line as a composed dashed line for a channel whose dash pattern measures the euclidean length. A straight edge with the OCAD metric is a base case, which the dash pattern of the channels solves.
- An encoding gives the repeated placement of the glyphs along a line to an abstraction of its channel: the 1D path effect of Skia for any glyph, the dash pattern of SVG and PDF for dots and for ticks that are symmetric across the line, and the markers of SVG. Where no abstraction fits, the encoding expands the repeated placement into single placements.

### The graphics target beside the palette stack

- `IGraphicsTarget` is the interface on which the symbols draw now. Its implementations are classes such as `Skia_GraphicsTarget` and `Pdf_GraphicsTarget`. Its vocabulary is a subset of the imaging model of PostScript, with flags for the differences of the channels (`SupportsPatternBrushes`).
- The graphics targets are Skia (`Map_SkiaStd`), PDF (`Map_PDF`) and SVG (`Map_Svg`), and the recording graphics target, which records the calls of a drawing for one of them (`RecordingGraphicsTarget`). The printing draws each page with Skia into a raster (`PageRasterizer`), and has no graphics target of its own.
- `IGraphicsTarget` stays beside the palette stack. It draws what does not belong to the palette stack: the templates that are images, the highlights and the control descriptions (`DescriptionRenderer`), and the old drawing code until that code goes away. Its pens and brushes take RGB values and CMYK values (`PaintColor`), so the colors of the user interface are RGB values in the drawing (_The color representation_).
- The templates that are images, the image layer and the layout layer are drawn beside the palette stack, below it or above it as their places in the map are (section 02).
- The encoding and the graphics target of one channel share the surface of the channel, for example the same `SKCanvas` or the same PDF page.
- The highlights (`Symbol.DrawHighlight`, `CourseObj.DrawHighlight`) are drawn directly on the graphics target. They stay a direct drawing beside the palette stack in the channels that have a graphics target. A direct drawing keeps nothing over the renderings: the selection keeps the state, and each rendering draws the highlights again.

### The SVG channel

The structure can be expressed with the primitives of SVG. These primitives are mechanisms of the SVG encoding for the same structure, and not distinctions in the architecture.

| Structure | SVG representation |
|---|---|
| The uniform color of a palette color | Filled rectangles |
| The union of the clipping objects of a palette cutter | A clipping path |
| A periodic coverage G | An origin-bound pattern fill in one color, with unpainted gaps |
| The affine transformation M | `patternTransform` |
| The opacity α of the transparency group | `opacity` |
| The blend mode B of the transparency group | A blend mode (`mix-blend-mode`) |

A pattern reference of SVG can inherit a reusable definition and override selected attributes. So the pattern of a palette cutter with a transformed coverage prototype needs only a reference and its transformation, and not a copy of the prototype. Figure 5 shows such configurations. [6–7]

```xml
<defs>
  <!-- Coverage prototype: one definition of G -->
  <pattern id="hatch" patternUnits="userSpaceOnUse"
           width="8" height="8">
    <rect width="2" height="8" fill="#008000"/>
  </pattern>

  <!-- Configurations refer to the coverage prototype -->
  <pattern id="hatch-30" href="#hatch"
           patternTransform="rotate(30)"/>
  <pattern id="hatch-60" href="#hatch"
           patternTransform="rotate(60)"/>
  <pattern id="hatch-offset" href="#hatch"
           patternTransform="translate(2 4)"/>
</defs>
```

A pattern is a paint server in SVG, but it represents a binary periodic coverage. The gaps of a pattern are unpainted. A pattern fill inside a `clipPath` does not define a repeated clipping coverage, so the encoding clips the painted element instead. [8]

For the direct compositing in RGB, the SVG groups the palette cutters of a palette color, which are painted with the opaque color of the palette color, and applies the opacity and the blend mode to the group. Each rectangle of the example is one palette cutter, with one fill and one clip. The example assumes that the clipping paths are defined. [9–10]

```xml
<g id="palette-green" opacity="0.6"
   style="mix-blend-mode:multiply">
  <rect width="100%" height="100%"
        fill="url(#hatch)"
        clip-path="url(#cutter-1)"/>
  <rect width="100%" height="100%"
        fill="url(#hatch-30)"
        clip-path="url(#cutter-2)"/>
  <rect width="100%" height="100%"
        fill="url(#hatch-60)"
        clip-path="url(#cutter-3)"/>
</g>
```

SVG 1.1 supports color definitions that are based on ICC, beside a fallback in sRGB. Inkscape documents this representation. Scribus documents that it imports the ICC colors of four components as CMYK, without the application of the referenced profile. The compatibility depends on the renderer and on its version. [14–16]

```xml
<defs>
  <color-profile name="print-cmyk"
                 xlink:href="print-profile.icc"/>
</defs>
<rect width="100%" height="100%"
      fill="#009933 icc-color(print-cmyk, 1, 0, 1, 0)"
      clip-path="url(#green-cutter)"/>
```

This fragment is illustrative. The surrounding SVG must declare the namespace of xlink, and it must supply the actual ICC profile and the clipping path. The RGB fallback is illustrative, and not a conversion by the profile. Some browsers reject the ICC paint declarations, and they do not show the fallback. A CMYK serialization alone does not implement the overprinting by colorant.

The SVG fragments of this specification are illustrative. Their behavior in Inkscape, in Scribus and in the rendering engines of the browsers is not tested.

### The drawn objects and the files

- A drawn object is an object that an encoding writes. Each drawn object refers to its palette color coverage of a symbol, and through it to its `Symbol`, its `SymColor` and its G. The reference gives the `Map` and the symbol key (`Symbol.Key`).
- The drawn objects do not copy what the structure of `Map` lets them refer to. They use it through references.
- A drawn object links directly to the parts of the content of `Map`. It can take the geometry that it draws by reference from the shared parts of the intermediate layer. The link and the reuse are different references, and they do not limit each other.
- In SVG, `<use href>` and `fill="url(#…)"` reuse, and the hierarchy of the groups or an identifier of the drawn object links. In PDF, a form XObject reuses, and marked content links.
- A self-supporting vector file is an SVG or a PDF file that carries the content of `Map`, so that Purple Pen can one day read it from the file. Purple Pen then reads the content of `Map` from the file, and it does not recognize the content from the geometry of the drawing.
- In a file, the drawn objects keep a link back to the ideal forms that is as direct as possible, also through the hierarchy of the file, so that the SVG graphics can be a part of a web user interface.
- The opening of a file is not in the scope of the epic. The epic includes `Map` with the parts to which an encoding can refer, and these parts make it possible to open a file as a map.

## 05 / Transparency flattening

The transparency flattening is a separate optimization task. It is not in the scope of the epic. The architecture is a given constraint of its design.

### The task

- The task is to find an optimal strategy to flatten the transparency groups of the palette stack into opaque vector objects, and to keep the composited appearance.
- At any point of the plane, the clipping objects and the periodic coverages under their M give the palette colors that take part. Their uniform colors and their compositing properties are evaluated in palette order, with the selected rendering mode. The opaque colors that result must be associated with the corresponding vector geometry.
- The overlaps among the palette color coverages of one palette color do not introduce new compositing operations or new colors of overlap. Their geometric relationships can stay implicit until they are necessary. No explicit vector union is necessary only to render the group.

![Figure 8](figures/figure-8.png)

Figure 8. Two overlapping palette separations can give three different opaque color regions in addition to the default color. This shows the task, and not a prescribed organization of the output.

### Primary objective: the cost of the geometric computation

Minimize the computational cost of the geometric intersection calculations during the transparency flattening. Consider the number and the complexity of the geometric operations, the redundant calculations, the intermediate geometry and the geometry that is calculated from it, and the unnecessary expansion of the periodic coverages. To count the intersections alone is not sufficient, as the cost of single operations can vary much.

### Secondary objective: the size of the output

Minimize the total encoded size of the flattened vector drawing, with the palette colors, the geometry, the references and the definitions of the periodic coverages. A compact output is desirable, but it is subordinate to the minimum cost of the geometric computation.

### Mandatory constraints and scope

- The flattening must take place entirely in the vector domain. Rasterization, raster sampling, geometry processing that depends on a resolution, and reconstruction from raster data are excluded. The output must stay independent of the resolution, and it must keep the original composited appearance and the spatial alignment.
- No particular method of partition, algorithm of intersection or organization of the output is prescribed. An exhaustive enumeration of all the possible combinations of the palette colors is not a viable general strategy, because of its exponential growth. The choice of the algorithm stays open.
- In a colorant-aware flattened output, keep the calculated CMYK or colorant values where they are relevant. Do not convert an RGB simulation back into ink components when the colorant values are available.
- OOM advertises an overprinting simulation for raster output. The objective here is to give the flattened appearance as vector objects. [11]

## References

- [1] [OCAD: Colors](https://www.ocad.com/wiki/ocad/en/index.php?title=Colors)
- [2] [OCAD: Blend Mode](https://www.ocad.com/wiki/ocad/en/index.php?title=Blend_Mode)
- [3] [OCAD: Area Symbols](https://www.ocad.com/wiki/ocad/en/index.php?title=Create_a_New_Area_Symbol)
- [4] [OOM: Color Window](https://www.openorienteering.org/mapper-manual/pages/color_dock_widget.html)
- [5] [OOM: Pattern Rotation](https://github.com/OpenOrienteering/mapper/wiki/Notes-on-.ocd-format-and-Mapper-compatibility)
- [6] [MDN: pattern](https://developer.mozilla.org/en-US/docs/Web/SVG/Reference/Element/pattern)
- [7] [MDN: patternTransform](https://developer.mozilla.org/en-US/docs/Web/SVG/Reference/Attribute/patternTransform)
- [8] [MDN: clipPath](https://developer.mozilla.org/en-US/docs/Web/SVG/Reference/Element/clipPath)
- [9] [MDN: SVG opacity](https://developer.mozilla.org/en-US/docs/Web/SVG/Reference/Attribute/opacity)
- [10] [W3C: Compositing and Blending](https://www.w3.org/TR/compositing-1/)
- [11] [OpenOrienteering Mapper: features](https://www.openorienteering.org/apps/mapper/)
- [12] [OCAD: Export Files](https://www.ocad.com/wiki/ocad/en/index.php?title=Export_Files)
- [13] [OOM: Overprint export discussion](https://github.com/OpenOrienteering/mapper/issues/2228)
- [14] [W3C: SVG 1.1 Painting](https://www.w3.org/TR/SVG11/painting.html#SpecifyingPaint)
- [15] [Inkscape: ICC color support](https://wiki.inkscape.org/wiki/Release_notes/0.46)
- [16] [Scribus: SVG import](https://sources.debian.org/data/non-free/s/scribus-doc/1.4.8%2Bdfsg-1/doc/de/scribus-svg.html)
