## General description
The branch makes the palette stack one order of the palette colors of all the maps that a drawing draws, the course
map included, which pass 2 writes in. Each map wrote its own palette colors, and `MapDisplay` interleaved the
background map and the course map in four calls of `Map.Draw`, whose color ranges it limited by OCAD ids. Now
`PaletteStack` in `MapModel` holds the order: its entries are palette colors, each with its map of the stack, and in
their places what the maps draw beside the stack: their image layers, their layout layers and their templates that are
images. The palette colors of a template that is an OCAD or Mapper map are a block of the stack below or above those of
its map. `MapDisplay` makes the stack once from the background map, the course map, the lower palette colors that the
course layout gives and the place of the course, a palette color of the background map, and its four layers are slices
of the stack. The drawing does not change. The branch is rooted at `dev` (a84a846d).

## Changes in detail
* 07c089c8 adds to `PaletteStack.cs` the palette stack (`PaletteStack`), its entries (`PaletteStackEntry`), its maps
  with their settings (`PaletteStackMap`, `PaletteStackMapSettings`), its slices (`PaletteStackSlice`) and its maker
  (`PaletteStack.Builder.AddPart`, which adds a part of a map: the palette colors given, with the bottom or the top of
  the map). `PaletteStack.Draw` draws a slice: pass 2 writes the transparency groups of the consecutive palette colors
  of a map in the order of the stack with the encoding of the graphics target, or deferred, or with the old drawing code
  as before; a template that is a map is drawn in its transformation, as `OcadFileTemplate.Draw` drew it, and a target
  that keeps the structure of what it draws gets it as a map of its own; each map gets the intensity, the antialiasing
  and the overprint mode of its settings. `Map.Draw` draws the stack of the map with its templates in the color range
  of its options, which stays for the rendering tests of upstream, so the drawing of a map and its templates makes the
  same calls. `Map.WritePaletteStack` follows the order that it is given. The deferred drawing keeps the palette colors
  of the stack for the playback, as the color range no longer selects them. `PaletteStackOrderTests` (5 tests) checks
  the template blocks, the parts, the order and the settings of pass 2, and the depth of the templates.
* 6550dddb gives the lower palette colors of the course map from `CourseLayout.RenderToMap`: the palette colors of the
  layers that have a lower color (`SetLowerLayerColor`), wherever `LowerColorsBelowWhiteOut` puts them.
* 18b3603a makes `MapDisplay` draw from one palette stack. In upper/lower purple blending, the place of the course
  (`MapDisplay.PlaceOfCourse`) is the first palette color of the background map whose OCAD id
  `CourseAppearance.mapLayerForLowerPurple` names; the lower palette colors of the course are immediately above it,
  and the other palette colors of the course on top. Without a place, all the palette colors of the course are on top.
  The layers (`MapDisplayLayer`) are slices of the stack (`MapDisplay.GetSlice`), and `MapDisplay` no longer limits
  color ranges by OCAD ids or finds the lower purple by the white-out. The stack is kept, and made again when the maps
  or the settings change. `MapDisplayPaletteStackTests` (8 tests, `PurplePen_Tests`) checks the stack in the blendings
  `None`, `Blend` and `UpperLowerPurple`, the lower palette colors, the slices and the settings, and
  `src/Testing/LinuxTestRun` runs it on Linux.

The renderings, the reference images of the SVG comparison and the text baselines of the SVG export do not move.

## Issue ticket number
[037](../tickets/037-one-palette-stack.md).

## Missing functionality
* The support of several background maps. The stack and its maker do not assume one map, and the place of the course
  is a palette color of the background map, but the event has one background map and one place.
* The settings of other orders. The stack can hold any order; the order comes from the present course appearance.
* The OCAD export of the courses writes the course as a file of its own with the background map as its template, so the
  place of the lower purple is not kept there, as before.

## Changes to be logged
Ei käyttäjälle näkyviä muutoksia.
