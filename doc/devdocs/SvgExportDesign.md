# SVG export in the application: design

How the target and the export are built: a section for each, written before its work began and brought up to date as
built. The first section, "The SVG target's core design", tells how the target writes a document. The sections after it
are phase 3's first stage: where the export lives, how it shares PDF export's code (A-3), and how `MapDisplay` draws a
map's parts and a course part's layers apart (A-4, L-2 to L-4), written on Oct 25 from `feature/svg-target` at b091333.

## The SVG target's core design

The SVG target is `SvgGraphicsTarget` in `Map_Svg`. Phases 1, 2 and 4 built it. This section tells how it writes a
document. The sections after it tell about later work.

### The structured interface

- `IStructuredGraphicsTarget` is in `Graphics2D`. It extends `IGraphicsTarget`. @Pauli approved its calls.
- `BeginPart(partKey)` and `EndPart()` go around a part of a drawing. The document defines each part one time.
- `BeginMap(mapKey, label)` and `EndMap()` go around a map that has a label. A template is a map inside a map.
- `AddPage(paperSize, mapArea, mapToPage, partKeys, name)` adds a page. Call it outside parts. The page's name is the
  last parameter (@Pauli, Nov 4).
- `BeginColorRun(colorKey, position, name, color, overprint)` and `EndColorRun()` go around the objects that are drawn
  in one colour.
- `BeginObject(objectKey, symbolKey, symbolId, symbolName)` and `EndObject()` go around one map object.
- `DrawOutline(pathKey)` draws the outline of a grouped area in the place of its object, as a ghost that paints nothing
  (M-6, S-12; see "Overlapping patterns, and a colour's layer").
- `DescribeUnion(unionPathKey, pathKeys)` tells the target that a path is the union of the outlines of areas that
  `DrawOutline` drew before it (D-2, S-12).
- `SetGeoreference(mapKey, georeference)` sets the georeference of a map. A later call for the same map replaces it.
- `DescribeCourse` and `DescribeObjects` give the course data (CD-1, CD-2).
- `PatternBrushesAreVectors` tells the map code that the target's pattern brushes are vectors (S-7).
- `IdentityComparer` is in `Graphics2D`. All graphics targets, the SVG target too, use it to key their resources by
  identity (C-4, C-6).

### The document

- Each part is a group with an id in `<defs>`.
- A page is a group. It has the page's transform and a clip to the page's map area. It has one `<use>` for each part
  that it shows.
- The second and later pages are to the right of the first page, with 10 mm between pages. The root element has the size
  of the first page, in millimetres.
- The root element of the metadata is `npp:document version="1"`. It holds one `npp:map` for each map, with the map's
  number and label. The groups of a map have `data-m`.

### Numbers

- A coordinate is a whole number of steps of 0.001 mm. It is rounded half up, as `floor(x + 0.5)`. All runtimes
  calculate this the same (P-6).
- A transform has the digits that the extent of its content needs. Its translation is within half a step. Its linear
  part is within 0.45 of a step: angle 0.2, scale 0.2, shear 0.05.

### The text of the document

- Each path command has its shortest form.
- Arc flags keep their separators, because SVG 1.1 readers need them. Transform functions have no separator between
  them.
- Ids are given in the order of first use. The shortest names come first.
- Before the document is written, its groups are tidied:
  - An empty group is removed. A group that has no attributes is dissolved.
  - A group with one child is folded into its parent, where the order of transform and clip permits it.
  - A group that has only a translation and one ellipse is replaced by the ellipse, moved into position. The centre is
    rounded to whole steps. @Pauli approved this. It makes irregular1's document 220,661 bytes instead of 298,736 bytes.
  - Adjacent groups with equal attributes are merged. Groups that blend are not merged.

### Colours

- The sRGB value comes from the colour converter that the caller gives (COL-2). The export gives that of the colour
  model: under RGB `DisplayColorConverter`, the formula of OCAD and Mapper, and under CMYK `PaperColorConverter`, the
  colour of the CMYK value on coated paper, also for a palette colour whose map gives an RGB value. The comparison gives
  `DisplayColorConverter`, which converts as the Skia references do.
- `icc-color()` names the profile `cmyk` (COL-3). The document declares it as `<color-profile id="cmyk" name="cmyk"
  xlink:href="data:application/vnd.iccprofile;base64,..."/>`. The caller gives the profile. The export gives that of
  `PaperColorConverter`, `PurplePenCore/Resources/FOGRA51.icc`: an ICC 2.1 output profile of 14,860 bytes, whose one
  table, A2B0, has the CIELAB values of the characterization data FOGRA51 at seven steps of each of C, M, Y and K. So a
  reader that converts the CMYK value with the profile shows the sRGB value beside it. The CMYK values are the map's own.

### Anti-aliasing

- Browsers anti-alias by default. So a group has `shape-rendering` only where the mode changes.
- The export draws with `MapDisplay.AntiAliasWhenPrinting` (25d137c). With it, printing keeps the anti-aliasing of the
  screen and draws no pattern bitmaps. Without it, printing calls `PushAntiAliasing(false)`, the target obeys the call
  (D-9), and the pages are jagged in browsers and viewers.

### Errors

- A call that the target does not implement yet throws `Svg_UnsupportedCallException`. The comparison case becomes
  pending.
- A call that the target will never honour as made gives the reason. The reason starts with the requirement that
  applies. The case stays pending (DL-6).
- A call out of order throws an `InvalidOperationException` that names the call.

### Pens

- A pen is a style: `fill:none`, its paint, its width in steps, and then its cap and join if they are not SVG's
  defaults. SVG's defaults are butt cap, miter join and miter limit 4 (D-5, S-9).
- Skia bevels all corners when the miter limit is 1 or less. SVG takes such a limit as an error. So the target writes
  such a pen with a bevel join.
- A pen of zero width is Skia's hairline: one device pixel wide at all scales. A document cannot show this width. So the
  target leaves out each line that is drawn with such a pen, and names the calls that it left out (D-5, D-12).
- The target writes `MiterClipped` as a miter, as PDF export draws it (D-5).
- A pen made from a brush strokes with the brush's paint (D-6).

### Shapes

- Lines, polylines, polygons, rectangles and paths are written as paths (`SvgPath`). Ellipses are written as circles or
  ellipses (`SvgEllipse`).
- The angles of an arc are in degrees, from the x axis towards the y axis, as in Skia. An arc is written as an arc
  command. An arc of one full turn or more is written as a circle, because Skia draws it as a closed oval (D-4).
- The parts of a path become its commands. A line or curve without a start point starts at the origin, as in Skia. An
  empty path draws nothing (D-3).

### Clips

- A clip is a group with `clip-path`.
- The document defines one clip path for all equal clips, the page's clip too. A clip path applies in the user space of
  the element that refers to it.
- A union of rectangles is one subpath for each rectangle. Each subpath turns clockwise. The fill rule is nonzero (D-2).
- A clip to a path that `DescribeUnion` describes is a clip path of `<use>`s of the ghosts, each with the even-odd rule
  (see "Overlapping patterns, and a colour's layer").

### The map's structure

- For a target that implements `IStructuredGraphicsTarget`, `Map.DrawColor` opens a run for a colour of the colour table
  before the colour's first object, and closes the run after the last object. It puts each object between `BeginObject`
  and `EndObject`, with the object's symbol.
- The image layer and the layout layer are not colours of the table. They open no run. Their objects are in their map,
  outside all runs.
- `Map.DrawTemplates` gives each template its file name as its label (M-3 to M-5).
- A run is a group with `data-c`: the position of the colour in the colour table of its map.
- Consecutive objects of one symbol share a group with `data-s`: the number of the symbol in the symbol table of its
  map. The numbers start at 1, in the order in which the map's symbols first start an object. A call that closes or
  starts something around the group closes the group after its last object.
- Each element has `data-o`: the number of its object. The numbers start at 1 for the document, in the order in which
  the objects are first drawn. An object that is drawn in several runs has one number (M-6, S-11).
- Each `npp:map` holds, in table order, one `npp:color` for each colour that its runs drew: `position`, `name`, `cmyk`
  with the digits of `icc-color()`, and `overprint="1"` if the colour overprints. After them, it holds one `npp:symbol`
  for each symbol that its objects drew: `n`, `id`, `name`, and `colors`, the positions of the colours in which its
  objects were drawn (M-7).
- The structure adds approximately 21 % to the SVG of the 101 drawn cases. Most of this is object numbers.

### Georeferencing

- `MapGeoreference` is a plain value in `Graphics2D`. It holds the affine transform from map millimetres to real-world
  coordinates, and the map's EPSG code, Proj4 string, and OCAD grid and zone id (G-1, G-2).
- The record of a map in the metadata starts with `npp:georeference`, before the tables. So a map with a georeference
  and no tables has a record.
- `transform` converts steps of map to real-world coordinates. It is written as all transforms are (S-8). It is left out
  if it moves nothing (S-9). It keeps the digits that hold a point within one step of map over the 8 m that the map's
  coordinates reach (S-2).
- `epsg`, `proj4` and `ocad-grid-zone` follow, if the map has them.
- `CoordinateMapper.GetMapGeoreference` calculates the georeference. The transform puts the map's origin and unit
  vectors where `GetRealWorld` puts them. World files are written with `GetRealWorld`. It returns null for a map without
  real-world coordinates. OCAD's grid 1000 means that a map has no coordinate system, so it identifies no system.
- `RealWorldCoords.CoordinateSystemEpsg` gives the EPSG code in all the ways that a map names its system: a code that
  the map was given, or the code of its OCAD grid. `Epsg` holds only a given code. `OpenMapperExport` writes that code.

### The EPSG codes of OCAD's grids (G-3)

- A row of the table `OcadToProj4Projection` has an EPSG code if two conditions are true: PROJ's definition of the code
  has the same unit as the row's Proj4 string, and the two put all points of the code's area of use within 1 mm of each
  other. A deprecated code is replaced by the code that EPSG names as its replacement, if that code passes. 624 of the
  642 rows have a code from this check.
- Four more grids follow EPSG definitions that EPSG withdrew as wrong. These put points 29 m to 170 km from EPSG's
  corrected systems. The four grids name the withdrawn codes (@Pauli, Nov 4). So 628 rows name a code.
- `SvgGeoreference/README.md` lists the other rows and the reasons. `check_with_pyproj.py` in the same folder does the
  check again.

### Glyph positions in the Skia target

- Upstream's Skia target shapes text with HarfBuzz to fractional positions. But it draws with `SKFont.Subpixel` off.
  This rounds the origin of each glyph to a whole device pixel. In rotated text, the glyphs move by up to half a pixel
  along and across the line.
- @Pauli asked that the SVG does not copy upstream's typesetting bugs (Oct 24). The SVG keeps the shaped positions.
  `fix/skia-subpixel-glyph-positions` turns on subpixel positioning in the Skia target, with the baselines that it
  moves. So the text references show the glyphs where the shaping puts them.
- With the fix, fewer pixels are outside the tolerance: frametext2 490 to 37, kern_text_outline 379 to 85, RobotoTest 81
  to 21, differentnewlinetypes 73 to 48. PenistoneHill increased from 60 to 85. The cause is not known.

### Character positions

- The target writes the start of each cluster as `x`.
- Chromium places a character that has its own position by itself, so it places a mark apart from its letter. So a list
  of positions stops at the first cluster of several characters. The clusters after it get their own `tspan`. A list
  also stops at a character outside the Basic Multilingual Plane, because Firefox counts it as two characters (see
  "Firefox and WebKit").
- Absolute positions make the document independent of the rounding of each viewer. In the 78 text cases, each character
  is within 0.063 pixels of the shaping. This is the rounding to 0.001 mm and of the single-precision widths that the
  target receives. The check fails a case above 0.1 pixels.

### Chromium's hinting

- `BrowserRenderer` and `SvgGallery/render-cases.mjs` start Chromium with `--font-render-hinting=none`,
  `--disable-lcd-text` and `--force-color-profile=srgb`. Without these flags, Chromium on GitHub's runners hints the
  glyphs and moves them by up to three pixels.
- With the flags, the loop and a local run agree on each case whose fonts are the tests' own fonts.

### Fonts in the repository

- The case fontfallback draws characters that its fonts do not have. The platform's font fallback
  (`FontFallbackResolver`, which does not use registered fonts) found faces for them among the machine's fonts. So the
  reference changed with the machine.
- @Pauli chose fonts in the repository, for determinism (Oct 24). The tests have fifteen Noto faces in
  `Map_Svg.Tests/fonts/fallback`, under the SIL Open Font License. They contain only the 275 characters that the test
  maps draw and that no registered face has: approximately 190 KB. `make-fallback-fonts.py` in the same folder gets them
  at pinned commits and makes them again.
- The document of fontfallback decreased from 57 MB to 803 KB.
- Without machine fonts, `SKTypeface.FromFamilyName` returns null for a family that the tests do not register.
  `fix/skia-null-system-typeface` takes null as no match. The family then falls back to Arial.

### Embedded fonts and the viewer's system

- @Pauli required this (Oct 24): a document whose fonts are embedded never uses a font of the viewer's system. The
  reader must get what the map's maker intended.
- Each embedded face has its own family: the font's own face under the map's family (T-6), and each fallback face under
  its own name. A name gets a number when a family, weight and style repeat. Each run of text that a fallback face draws
  is a `tspan` that names that face.
- A browser draws an emoji presentation sequence from its own colour emoji font, whatever face the text names. So the
  target writes the emoji presentation selector U+FE0F as the text presentation selector U+FE0E. The application draws
  that.
- The tests' Chromium sees no system font except a sentinel font. Each glyph of the sentinel is a filled box
  (`Map_Svg.Tests/fonts/Sentinel.ttf`). So a glyph that a viewer would take from the system fails as a box.
- `ShapedTypeface.GetFontData` read a shared stream without a lock. Faces that two threads read at the same time came
  back as zeros: an empty font, in SVG and in PDF. `fix/skia-font-data-race` reads under a lock.
- A character that no font of the machine has is drawn as the face's own box, in the application and in the document.
  The subset has a copy of the box under that character, except in faces with CFF outlines (see "The subsetter").

### Line text (T-5)

- The map draws line text one character at a time. Each character is under a `PushTransform` that turns and moves it. So
  each character became a group with a text of one character: 279 texts in linetext_mid.
- `SvgGroup.TidyChildren` merges each run of two or more such groups into one text under `scale(1000)`. The groups must
  have one face, paint, object and mirroring, and a transform that only turns, mirrors and moves. The text has an `x`, a
  `y` and a `rotate` value for each character. It is mirrored if the groups were mirrored.
- A browser shapes the characters of one text together, wherever each character is placed. The application shaped each
  character alone. So only characters that shaping sets the same in the two ways are merged
  (`SvgLineText.IsShapedAlone`): the letters, punctuation, symbols and spaces of the scripts that never join, reorder or
  compose characters.
- These characters keep their own texts: marks, format characters, the joining and complex scripts, the fraction slash
  and the division slash (fonts make fractions around them), tone letters (fonts join them), and characters outside the
  Basic Multilingual Plane.
- linetext_mid decreased from 279 texts to 21, and from 590,679 bytes to 559,251 bytes. Chromium shades the edges of the
  merged characters a little differently, within the tolerance: in linetext_6, the pixels beyond 64 levels increased
  from 580 to 793.
- The check of where Chromium puts each character does not include the merged texts, because each of their characters
  has its own position.

### The subsetter (T-7)

- @Pauli chose HarfBuzz's own subsetter (Oct 24). The native HarfBuzz library that HarfBuzzSharp ships for shaping
  contains it on all platforms. A browser application can use it too: harfbuzzjs ships it as `harfbuzz-subset.wasm`,
  beside `harfbuzz.wasm`, and the WebAssembly build of HarfBuzzSharp has it.
- `HarfBuzzSubsetter` in `Map_SkiaStd` calls it. `SkiaFontSubsetProvider` uses it, unless it gets a different subsetter.
- A subset keeps these:
  - The glyphs of the characters, and all glyphs that the face's substitutions reach from them under the features that
    the application shapes with. It does not keep liga, clig, dlig, hlig, calt and kern, which the documents turn off.
  - The characters that HarfBuzz looks up when it draws a character that the face does not have: those of its
    decomposition, U+0020 for a space, U+2010 for U+2011, and the jamo of a Hangul syllable. Also the decompositions
    that the shapers of the complex scripts look up for characters that the face has.
  - No hinting, because the application does not draw with it, and no gasp table.
  - The licence and its URL (name IDs 13 and 14), with the names 0 to 6 that the subsetter keeps.
- Under each character that a face does not have and draws as .notdef, `MissingCharacterBox` maps a copy of .notdef. So
  a browser draws the face's box, not a glyph from the viewer's fonts. Faces with CFF outlines, and variable faces that
  the subsetter cannot make static, do not get the copy.
- The subsetter writes no subtable for the Windows symbol encoding. A symbol font maps its characters only there, so its
  subset had no character map, and browsers replaced it with the viewer's fonts. HarfBuzz prefers that subtable to all
  others. For a character up to U+00FF that the font does not have, it looks up the character plus U+F000. So
  `SymbolFont` first gives such a font a Unicode character map that maps each character to the glyph that HarfBuzz maps
  it to.
- A font that HarfBuzz maps through the Arabic tables of an OS/2 table of version 0 is embedded whole.
- `FontSubsetTests` makes a symbol font from Liberation Sans. It checks that Chromium draws text from the subset pixel
  for pixel as from the whole font. It also checks that HarfBuzz shapes 15 texts (Indic, Khmer, Myanmar, Thai and CJK
  among them) from the subset into the same glyphs, positions and outlines as from the whole face.
- The 147 faces in the comparison's documents decreased from 52 MB to 582 KB. The OpenType Sanitizer, which browsers run
  on all web fonts, accepts each of them (`SvgDevLoop/check-embedded-fonts.py`).
- The Skia target draws a face that is loaded from a file, and on Linux each variable face, at the default location,
  whatever weight the text asks for. A browser sets the axes of a variable subset from the text's style. So the
  subsetter pins all axes: at the location of the named instance whose PostScript name the typeface has, or else at the
  default location. It finds the instance by the instance's own name in the fvar table, or by the name that Adobe's
  technical note 5902 makes for it (`VariableFont`).
- The tests register a variable Roboto that has only ASCII as Roboto Variable (`fonts/variable`, made by
  `make-variable-font.py`). `FontSubsetTests` checks that its subset is static, that the subset shapes as the face does,
  and that Chromium draws its regular and bold text as the Skia target does.
- Open: a face that forbids subsetting is embedded whole and keeps its axes. A face that the subsetter cannot make
  static also keeps its axes. It is not checked on Windows whether DirectWrite names its typefaces after named
  instances. If it does, the application draws an instance's outlines at positions that HarfBuzz shapes from the
  advances of the default location. The document writes the position of each cluster, so it draws them the same.

### The language of the text (T-11)

- The shaping of the application does not depend on the machine's locale. The shaping of a browser does.
- The native HarfBuzz that HarfBuzzSharp ships is built without the C library's `setlocale`. So `GuessSegmentProperties`
  gives a buffer the language `c` (no language), whatever the locale. Under a Romanian `LC_CTYPE`, which the X11 backend
  of Avalonia sets from the environment, the application shapes Caladea's ş with its cedilla.
- Chromium shapes text that names no language in the language of its own locale, with the forms that a font has for that
  language (`locl`). In a Romanian locale, it draws Caladea's ş with a comma below. In a Chinese locale, it draws the
  ideographs of Noto Sans CJK JP in simplified Chinese forms. On Linux, it takes the locale from `LANGUAGE`, `LC_ALL`,
  `LC_MESSAGES` or `LANG`. Each of these is sufficient alone. It does not take the locale from `--lang` or from a page's
  emulated locale. An empty language names no language.
- So the root of a document that draws text has `xml:lang="und"` (undetermined). This keeps a font's default forms in
  Chromium: inline, through `<img>`, and as a document by itself. `xml:lang` is in SVG 1.1 and SVG 2. An HTML parser
  maps it for an inline SVG too.
- `TextLanguageTests` draws Caladea's ş in a Chromium that starts in a Romanian locale. Without the attribute, 376
  pixels are outside the tolerance.
- Purple Pen needs no fix: its shaping is the same in all locales.

### Pattern brushes (D-6, D-7)

- `CreatePatternBrush` returns a target that draws the tile as the SVG target draws. It has its own keys and its
  creator's intensity. It refuses structure calls. `FinishBrush` makes the tile a brush of its creator. A pen made from
  the brush strokes with the pattern.
- The document defines the pattern in the user space of what it paints, as the Skia target repeats its tile. `x`, `y`
  and a `viewBox` put the middle of the tile on the origin, in the tile's own coordinates. `patternTransform` turns the
  pattern by the brush's angle.
- The bitmap size is a hint for raster targets. The SVG target does not use it.
- A style refers to its pattern as `url(#)` until the document is written. Then the pattern gets its id, in the order of
  first use. Only patterns that a style paints with are written.
- Each pattern of an area symbol is defined one time for each colour that it draws in. Each hatching is defined one time
  (S-12; see "Area patterns as pattern fills"). Equal patterns of different symbols stay separate definitions. The
  course's patterns in each course part do too, because each course part has its own symbols (@Pauli, Nov 12).

### Bitmaps

- How the target writes the data of a bitmap: see "JPEG data (B-3, F-2, P-6)".
- The document defines each distinct data one time, as an `<image>` with an id, after the parts. So the drawing comes
  before the long data (B-5).
- Each draw is a `<use>` of the image, with the number of its object. Its transform takes the image's pixels to the
  rectangle, with the digits that the image's diagonal needs. A part is the bitmap cropped (B-1).
- A use with nearest-neighbour scaling has `image-rendering:optimizeSpeed;image-rendering:pixelated` in its style. The
  other modes keep Chromium's smoothing (B-2). Through `<use>`, Chromium samples pixelated images as Skia does:
  BitmapPart matches its reference exactly.
- `SvgBitmapOptions` embeds the data as a base64 data URI (the default), or links it through `storeLinkedBitmap` (which
  stores the data and gives the href), or leaves bitmaps out (B-4).
- A bitmap drawn at an intensity below 1 is drawn through an `feComponentTransfer` filter in sRGB. The document defines
  one filter for each intensity (B-6; see "Bitmaps drawn lighter").
- A smoothed upright bitmap differs from Skia's along a few rows and columns of pixels: by up to 10 levels in Bitmap,
  and 22 in testlogo's logo. A template that its map turns differs everywhere, by up to 87 levels in single pixels. All
  are within the tolerance.
- The target writes the bitmap again for each draw. The document keeps the first of equal data. To write each bitmap one
  time would save time where one bitmap is drawn many times. This is not done.

### Blending

- Darken is the only blend mode. It is a group with `mix-blend-mode:darken`. This group never merges with its
  neighbours. The map opens it around the run of one overprinted colour, so the group blends the run as a whole (D-8).
  Any other mode is a call that the target never honours.

### The comparison

- Each case is one map in one part on one page. The page's millimetres are the image's pixels. Chromium shows the SVG
  through an HTML page that gives it the size of the image.
- The census records each case with `StructuredRecordingGraphicsTarget`. This is a `RecordingGraphicsTarget` that also
  records the structure calls of the map code (through `RecordStructure`) and plays them back onto a target that keeps
  structure (DL-4). The census does not count the structure calls, because they are not drawing calls.
- The Skia target renders each reference image from the case's own drawing, anti-aliased on white (V-9). Its clips are
  anti-aliased too, because Chromium draws all clip paths so, whatever their `shape-rendering`.
- A missing reference goes to `references/` in the results. Commit it from there into
  `src/MapModel/TestFiles/svg_reference`.
- The exported pages are compared at 150 pixels to the inch (`CourseSvgPageTests`). At 100 pixels to the inch, the
  legend text of printarea2 (2.3 mm) made bands of one shade, four pixels wide. Chromium and Skia shade these bands 30
  levels apart, and the tolerance takes such a band for the inside of a shape.

### The pixel tolerance (F-1)

- `PixelTolerance` holds the rule, so that a case can have its own tolerance, as V-3 expects for fine lines with equal
  spacing. The check of Chromium's rendering on whole pixels keeps an exact tolerance. Outside the image, both images
  count as white paper. This keeps shapes that the image's edge cuts fair.
- A pixel of Chromium's image passes if each colour channel is within the range that the channel has in the reference
  within one pixel, plus or minus 4 levels, and if the same is true the other way round.
- Inside a shape, this asks for a match within 4 levels. Along an edge, it lets each shade between the colours that meet
  there pass.
- Where the edges of two shapes meet in one pixel, each rasterizer mixes their colours with the colour below in its own
  way. The result can be outside the range of all neighbours. Such a pixel, with an edge within reach, passes if the two
  images, each blurred by a Gaussian of one pixel with white paper outside them, differ there by at most 40 levels in
  each channel and by at most 0.4 of the contrast around the pixel. The contrast is the widest range that a channel has
  in either image within 4 pixels, the reach of the blur.
- The rule was chosen over 106 drawn cases. In them, pixels differ by up to 191 levels along edges. In 57 of the cases,
  pixels where edges meet are up to 102 levels outside the range. There, the blurred images differ by at most 34.6
  levels, and by at most 0.36 of the contrast.
- With errors put into Chromium's images, the rule fails: all 106 cases shifted by two pixels, the faintest too; all 106
  cases with features two pixels wider; 96 of the 97 cases with a solid feature when their smallest feature is removed;
  and 93 of the 105 cases with ink to change when their ink is six levels redder. The other 12 cases have their ink in
  strokes and dots that are too thin to have an inside. The bitmap cases fail with all the errors.
- A drawing that draws text uses `PixelTolerance.Text`: the same rule with 80 edge levels instead of 40 (T-10). Chromium
  shades the edges of glyphs, and of frames around them, differently from Skia. In the 81 text cases (with the
  references' glyphs at their shaped subpixel positions, and no system font except the sentinel), no pixel away from an
  edge is outside the range. At edges, the blurred images differ by up to 75 levels (frametext3): darker at plain
  glyphs, and also lighter at framed glyphs. They differ by at most 0.37 of the contrast.
- With the errors put in, the text rule fails all 81 cases shifted, all 81 wider, 63 of the 80 with a feature removed,
  and 62 of the 81 redder. Each rule of this form that passes the 81 cases passes 15 of those removals, because their
  blurred differences are not larger than real differences. A rule that allows darker more than lighter fails nine real
  renderings. `SvgTolerance/README.md` has the figures.

### The fixed font set

- @Pauli chose fixed fonts for the tests, and no preference in the application (Oct 29): in typical use, users do not
  care.
- `SkiaFontManager.RegisteredFontsOnly` makes the private fonts the only fonts:
  - A family that the set does not have is drawn in the default family, or else in the first font of the set.
  - For a character that a face does not have, it searches the files of the set in the order of registration. A file
    that declares the tables of a complex script comes first. From the family that it finds, it takes the face nearest
    to the requested style.
  - It never looks up a system font.
- A face is identified by the content of its file, not by its name, because Windows releases ship different versions of
  Arial.
- The SVG tests turn it on from a module initializer, before any face is resolved. So their documents are the same on
  Windows and Linux.

## Where the export lives

- `CourseSvg`, in `PurplePenCore` beside `CoursePdf`, writes the files. `CourseSvgSettings` (A-2) holds PDF export's
  course, variation, presentation, page, directory and prefix fields, with Process Tones, whose colorants are CMYK, as
  the default presentation, plus the bitmap handling, JPEG quality, compression and whether area patterns are drawn as
  separate shapes. The presentation (`MapPresentation`) has the color model, the base map and the descriptions, and the
  choices of the pages (`CoursePageChoices`) the map exchanges, the crop and the turn of a wide page.
- `PurplePenCore` references `Map_Svg`, which depends on `Graphics2D` alone, so no platform code comes with it.
- Skia reaches the export only through `Services` (A-5): `Services.TextMetricsProvider`, registered in AvPurplePen's
  `Program.cs` as `Skia_TextMetrics`, lays the text out, and a new `Services.FontSubsetProvider`, registered there as
  `SkiaFontSubsetProvider`, gives the embedded faces. The tests register the same pair.
- Each map's georeference comes from `coordinateMapper.GetMapGeoreference()` through `SetGeoreference` once its first
  part has begun (G-1, G-2).

## What is shared with PDF export (A-3)

`CoursePdf` holds four things that are not about PDF. They move to shared code, and `CoursePdf` calls them, so its
output stays the same; its baseline tests check that.

1. **The files and what goes in each:** `GetFilesToCreate` and `CreateOutputFileName`, given the file choice, the
   courses, the variations, the map exchange choice, the prefix, the directory and the extension. Phase 3 writes one
   page per file, so a course part that takes several pages gets the page number as a suffix; the other choices of
   L-7 come in phase 5.
2. **The pages:** `CoursePageLayout.LayoutPages`, already shared, with the crop setting.
3. **The course drawn on a page:** the course view, the purple that `FindPurple.GetPurpleColor` finds, the
   `CourseLayout` with its layer colors, and `CourseFormatter.FormatCourseToLayout` with the description option, from
   `DrawPage` into one method that both exports call.
4. **The page's transform:** `Geometry.CreateInvertedRectangleTransform(mapRectangle, printRectangle)`, in
   hundredths of an inch. The SVG page is in millimetres, so its transform is that one scaled by 0.254, and its paper
   size is the page's in inches, turned for landscape, times 25.4.

## Drawing a map's parts and a course part's layers apart (A-4)

`MapDisplay.DrawHelper` draws one page in up to four steps. When the event has a lower purple layer
(`LowerPurpleMapLayer`), they are: the map up to that color, the course below the white-out color (its lower layer),
the map above that color, and the rest of the course; otherwise the whole map and then the whole course. Then the
print area's outline.

The four steps become one public method, `Draw(IGraphicsTarget, MapDisplayLayer, RectangleF visRect, float
minResolution)`, with `MapDisplayLayer` naming `MapBelowCourse`, `CourseLower`, `MapAboveCourse` and `CourseUpper`, and
`DrawHelper` calls it four times, so the screen, bitmap, PDF and print output stay as they are. Without a lower purple
layer, `MapBelowCourse` is the whole map and `CourseLower` the whole course, and the other two draw nothing, which makes
the map one part (L-2).

`CourseSvg` then writes, for each map (one per event today, L-1 allowing more):

- the part `MapBelowCourse` over the union of the map rectangles of every page that shows the map (L-4), and the part
  `MapAboveCourse` likewise, each as `BeginPart`, `BeginMap` and the drawing, at a minimum resolution of 0.001 mm, the
  step of S-1;
- for each page, the parts `CourseLower` and `CourseUpper` of its course part, over its map rectangle;
- `AddPage(paper size, map rectangle, transform, [MapBelowCourse, CourseLower, MapAboveCourse, CourseUpper])` (L-3).

`MapDisplay` is set up as `CoursePdf` sets it (`MapDisplay.CloneForOutput`): map intensity 1, the drawing of the
presentation (`PresentationDrawing`), and no print area, so no outline. For the SVG target, whose pattern brushes are
vectors, it still draws regular area patterns and hatchings with pattern brushes, unless the settings ask for area
patterns as separate shapes (S-7; see "Area patterns as pattern fills" below). A PDF map, which PDF export copies as
vectors, is drawn as the bitmap `MapDisplay` makes of it (B-1 to B-6).

## Course data (stage 2, CD-1 to CD-3)

- **Which symbols each course object adds (CD-3).** `CourseLayout.RenderToMap` gets an overload that also fills a
  dictionary from each map `Symbol` to the `CourseObj` that added it, by the map's symbols before and after each
  `CourseObj.AddToMap`. The map code already opens each symbol as an object, with the `Symbol` as its key
  (`Map.Draw`'s `BeginObject(curSym, ...)`), so the key reaches the target unchanged.
- **What the target is told.** Two calls join `IStructuredGraphicsTarget`, with plain data only, as `Graphics2D`
  carries no course types (`Graphics2D/CourseRecords.cs`):
  - `DescribeCourse(object mapKey, CourseRecord course)`, with the course's map: the course's id in the event's .ppen
    file, its name, part, variation and print scale, and the controls in order, each with its id in the file, its code,
    its kind as the file names it and its position in map coordinates (CD-1);
  - `DescribeObjects(object mapKey, IReadOnlyDictionary<object, CourseObjectRecord> objects)`: for each object key of
    the course's map, its kind and its controls, by their places in the course's list: one for a control circle,
    start, finish or control number, two for a leg, none for a description or a special object (CD-2).
- **What the document writes.** Elements keep only their object number (S-11). The course is written in the terms and
  ids of the event's .ppen file, as @Pauli chose on Nov 4, in the structure of the course map's record. That
  `<npp:map>` record gains `<npp:course id="..." name="..." part="..." variation="..." print-scale="...">`: `id` is the
  course's id in the .ppen file, left out for a page of all controls, which is no course of the file, and
  `print-scale` is the name the file gives the print scale. The course holds an `<npp:control n="..." id="..."
  code="..." kind="..." x="..." y="..."/>` for each control in the order the course visits it: its place, its id in the
  .ppen file, its code, its kind as the file names it, and its position in steps of map, as the drawing writes
  coordinates. After the course comes an `<npp:object n="..." kind="..." controls="..."/>` for each described object
  that drew an element, keyed by the number its elements carry and naming its controls by their places; the .ppen file
  records nothing of what is drawn, so the object has no counterpart there. Nesting the file's own course data would
  have carried every part and relay fork of a course into each runner's file.
- **The pages that show a course (CD-1).** Every `<npp:map>` record names in `views` the views of the pages that show
  it, in the order of the pages, as the target finds them from the parts each page shows and the maps each part
  holds: a course part's record names the pages of its course, and the base map's every page that shows it. A reader of
  the metadata alone follows the attribute to the pages, and CD-1 is answered where it asks, in the course part's own
  record (@Pauli, Nov 6).
- **Kinds.** Of a control, the kind as the .ppen file names it, by `ControlPoint.KindText`, which the file's writing
  uses too: normal, start, finish, crossing-point, map-exchange or map-issue. Of an object, from the `CourseObj`
  class: `ControlCourseObj` control, `StartCourseObj` start, `FinishCourseObj` finish, `ControlNumberCourseObj`
  control-number, `LegCourseObj`, `FlaggedLegCourseObj` and `TopologyLegCourseObj` leg, `DescriptionCourseObj`
  description, and each special its own kind; controls from `courseControlId`, and for a leg from both ends.
- **The format's version stays 1.** The course data's names stood under version 1 as a proposal until @Pauli settled
  them, and no release has written them: the export has reached `dev` and its trial packages alone. From the first
  release on, a reader of version 1 meets the settled names only.

**Settled by @Pauli on Nov 6: the pages that show a course.** Each map's record names in `views` the views of the
pages that show it, as built. A course opens in a browser as `file.svg#<view>`, through the view of its page (L-6):
Chromium shows `file.svg#Course_12`, opened by itself, as that course's page, and one file holds every course when the
export's file choice is all pages in one file.

## Baseline tests (V-2, V-4, V-5)

`CourseSvgBaselineTests` in `Map_Svg.Tests`, beside `CourseSvgExportTests`, so that the SVG loop runs them on Linux
(V-4): each exports a reference event's courses, compares each file's text with a baseline committed in
`src/TestFiles/svg_export`, and writes a missing or changed file to the loop's results, from where it is committed, as
the comparison does with its references. Each file is also exported a second time and compared byte for byte, and the
results record each file's size, plain and gzip-compressed, which the loop's summary reports (V-5). The renderings of
the comparison decide whether the drawing is right; the baselines show in review what changed in the text.

The set, from events whose maps load on a case-sensitive file system:

- `controller/mapexchange1.ppen`: courses with map exchanges, and no map, so its files are small; also its Course 5 in
  a file of its own, plain and compressed (S-10);
- `courseprinting/Overprint test.ppen`: an OCAD map with overprinted colors and the course's purple blended; also drawn
  in upper and lower purple, its map in two parts around the course's lower layer (L-2), a file per course and all
  pages in one file (L-7);
- `controller/Lincoln Park.ppen`: a bitmap map, which the files embed;
- `modes/printarea2.ppen`: a georeferenced OpenMapper map, `ShorelineCC_Dec2018.omap`;
- `controller/Madrona Permanent11.ppen`: an OCAD map with area patterns, multi-colored point symbols and text along
  lines; also with its area patterns drawn as separate shapes (S-7);
- `gpx/testproj2.ppen`: a georeferenced OCAD map, `testproj2.ocd`.

Several events name their maps with another case than the files have, such as `Marymoor.ocd` for `marymoor.ocd`,
and so load only on Windows; spelling them as the files are spelled belongs on `fix/case-of-test-file-names`.

## Phase 3's stages

All four were built on `feature/svg-export` and have been on `feature/svg-target` since d3561c1 (Oct 29).

1. **The refactor:** `MapDisplay.Draw` by layer and the code shared with `CoursePdf`, on `feature/svg-export` rooted at
   `feature/svg-target`; the PDF and bitmap baseline tests must not move.
2. **Course data (CD-1 to CD-3):** `CourseLayout` records the map symbols each course object adds (CD-3); the export
   passes the target a lookup from those objects to their course, kind and controls as plain strings, and the course
   metadata of CD-1 through one new `IStructuredGraphicsTarget` call per course.
3. **The core:** `CourseSvgSettings`, `CourseSvg` and the baseline tests: a set of reference events exported to SVG and
   compared with committed baselines (V-2), each exported twice for identical bytes and run on Linux too (V-4), with
   the sizes in the job summary (V-5), and the structure walk of V-7. They need a test project that runs on Linux,
   unlike `PurplePen_Tests`.
4. **The dialog and command (A-1, A-6, A-7):** `CreateSvgFilesDialog` and its view model, on the pattern of
   `CreatePdfCoursesDialog`; the command in `MainWindowViewModel_Commands.cs`, keeping the settings until another map
   loads; the overwrite confirmation through `OverwritingFilesDialog`; the strings in `UIText.resx`, after checking
   which exist.

## Phase 5: several pages per file (L-6, L-7, V-8)

Written on Nov 4 from `feature/svg-target` at 3c40d20, and built on `feature/svg-pages`. The dialog shows the three
file choices, all of them working.

### What goes in a file (L-7)

- `CourseSvgSettings` gains PDF export's `FileCreation`, of PDF export's type `CoursePdfSettings.PdfFileCreation`:
  all pages in one file, a file per course, or a file per course part. Its default is PDF export's, a file per course,
  as @Pauli settled on Nov 4, though a browser shows only a file's first page.
- `CourseSvg` takes the files and their course designators from `CourseOutputPages.GetFilesToCreate` with that choice,
  as `CoursePdf` does, and every page that `CoursePageLayout` lays out for a file goes in that file. A course part that
  takes several pages, with the crop setting off, is one file of several pages, as in PDF export, so phase 3's
  numbered files (A-3) no longer arise.
- The dialog shows PDF export's "Files:" choice where it said that each page is a file, with the PDF dialog's strings,
  which are already translated: `CreatePdfCourses_filesLabel_Text` and `CreatePdfCourses_comboBoxFileFormat_Items` to
  `_Items2`. `CreateSvgCourses_filesInfoLabel_Text` goes. The view model's `FileFormatIndex` numbers the choices as
  `PdfFileCreation` does, as the PDF dialog's view model does.

### How a file is drawn (L-2 to L-4)

For each file, `CourseSvg` lays out its pages and then draws each map once: the base map's parts over the union of the
map rectangles of all the file's pages, and each course part's two layers, a course drawing being a labeled map of its
own (M-5), over the union of its own pages' rectangles. The parts are drawn in the order the pages first use them,
from the bottom up within a page: for the first page the map below the course, its course part's lower layer, the map
above it and the part's upper layer, as in phase 3; after them, the two layers of each further course part. A file of
one page is then written as before, apart from what L-6 adds. Each course part is described (CD-1 to CD-3) once, under
its own map key, while its layout is in the map display. Then the file gets one `AddPage` for each page, in the order
of the layout, each with the base map's parts and its own course part's (L-3).

### What a page carries (L-6)

- `AddPage` gains a last parameter, `name`, what the page is called; `CourseSvg` passes `CoursePage.description`, its
  course part's full name, such as "Course 5-2" or "All controls". This changes the interface @Pauli approved, and
  @Pauli accepted it on Nov 4.
- Each page's group follows a `<view>` whose box is the page's paper on the canvas, which holds the print area where
  the paper prints it: `viewBox="left 0 width height"`. The first page's is the root's view box (F-4), so `file.svg`
  and `file.svg#<first page>` show the same.
- The view's id is the page's name as an XML name: each run of characters that a name cannot hold becomes an
  underscore, and one goes before a name that does not begin with a letter or an underscore ("Course 5-2" becomes
  `Course_5-2`, "1" `_1`). A name an earlier page has takes the first free of `_2`, `_3` and so on, so the pages of a
  course part that takes several are `X`, `X_2`, `X_3`. A page without a name is called `page`. The ids the document
  names itself skip the views' ids, so every id stays unique (L-5).
- After the metadata, a `<sodipodi:namedview>` holds an `<inkscape:page x="..." y="..." width="..." height="..."
  inkscape:label="name"/>` for each page, in order, with the page's name as given. Inkscape reads its pages only as
  children of that element, of Inkscape's other namespace. Inkscape keeps its first page at the root's view box, as
  the document does.
- Nothing joins the metadata: a page's maps are found through its uses (part, `data-m`, `npp:map`), and its course
  through its course map's `npp:course`.

### The layout test (V-8)

`CourseSvgLayoutTests`, in `Map_Svg.Tests` beside the export's other tests, exports reference events with a file
choice and checks each file:

- it holds as many views, Inkscape pages and page groups as the layout gives the file pages, in the same order; each
  view's box and each Inkscape page's are the page's paper, the pages laid left to right 10 mm apart; and the root's
  view box, width and height are the first page's;
- each map is defined once: one record each, at most one part for each of its layers whatever the number of pages,
  and every part shown by some page;
- each page uses the base map's parts and its own course part's, in the order of L-3, and its view is named after
  that course part, the label of the course map it uses;
- the structure walk of V-7 holds;
- through its view, `<img src="file.svg#id">` sized to the page, Chromium draws each page as the application draws it
  with the Skia target, within the tolerance of `CourseSvgPageTests`, so the view shows the page's own print area and
  nothing of the pages beside it.

The events: `courseprinting/Lincoln Park PrintAreas 2.ppen`, an OCAD map whose courses print on five paper sizes and
orientations, all in one file; `Overprint test` in upper and lower purple, all in one file, its map in two parts
shared by its pages, with Course 12's print area made twice as wide and high, so that its nine pages share one course
drawing; and `mapexchange1` with a file per course, so that Course 2 and Course 5 hold their parts' pages. The baseline
tests (V-2) gain `Overprint test` in upper and lower purple in one file and `mapexchange1`'s Course 5 in a file of
its own, so that the text of a file of several pages shows in review.

A page's paper size is taken from whole hundredths of an inch in double precision, since the inches are held in
single precision and wrote a 9 inch side as 228.59999 mm, and pages lie at whole micrometres.

## Colours for Scribus and Inkscape (S-4, S-8, COL-1, COL-3, F-6)

Written on Nov 4 from `feature/svg-target` at 756543f; the work was on `feature/svg-colours`, and is 9fe17bd on
`feature/svg-target`. @Pauli chose the form that day from task 5's findings (`SvgColourReaders/README.md`, option 2
with the device CMYK profile), and on Nov 5 the outermost group for a shared style rather than the innermost
(`feature/svg-style-groups`). The change is the target's alone, in `Map_Svg`: the export and its settings stay as they
are.

- **Styles.** The target keeps each element's style as now, as declarations and the pattern they paint with. The
  writer no longer names classes; after `TidyChildren` has tidied a part's groups or a pattern's tile (S-8), a pass
  puts styles on groups: a group takes the style that every element within it, at any depth, has, unless an
  enclosing group carries one already, and those elements then carry none. A style thus sits on the outermost group
  whose elements share it: on a symbol's group rather than on each of its objects' groups, and on the group around a
  description's cells rather than on each cell. 9fe17bd put it instead on each group that holds elements of its own,
  the innermost. Every other element writes its style itself. A group's own declarations, anti-aliasing or blending, come first in
  its `style` attribute, before its elements' style. A part's group and a pattern's tile are written without
  attributes, so the elements directly within them carry their own styles.
- **Everything the classes styled.** A clip path under the even-odd rule carries `style="clip-rule:evenodd"`, the use
  of a pixelated image its `image-rendering`, and a run of a fallback face its `tspan`'s `font-family`. A family is
  quoted in single quotes, in the attributes and in the `@font-face` rules alike, so that no attribute needs
  `&quot;`, and every attribute's value is escaped for XML.
- **The style sheet** keeps the `@font-face` rules and the rule that all text follows, and is written only when the
  document draws text. Scribus reads neither: it draws text in installed fonts by their family, as Inkscape does, and
  knows none of the rule's four properties.
- **The profile.** The document embeds the CMYK profile that `SvgPaints` gets as
  `data:application/vnd.iccprofile;base64,` in its `<color-profile id="cmyk" name="cmyk">` whenever a color refers to
  it. In a document in CMYK, the id `cmyk` is kept from every other id and from the pages' views (L-5). The first
  profile was a device CMYK profile of 516 bytes (`SvgColourReaders/device-cmyk.icc`, which `make_profile.py naive 2`
  writes), and the sizes below are with it. Now it is that of FOGRA51 ("Colours" above).
- **Tests.** `SvgDocumentTests` expect the styles where the pass puts them; the renderings of the comparison and of
  the course pages must not move, since Chromium draws as before; the export baselines (V-2) move in the styles' form
  alone; and F-6 is read again with `SvgColourReaders/` on documents the new code writes.

The findings predicted the size, and SVG loop run 41895993797 of the change measured it: the 22 files of the baseline
tests come to 6,972,977 bytes, 3.2 % less than 7,204,808, and to 3,154,577 gzip-compressed, 0.1 % more. Small course
pages grow by about a kilobyte, 751 bytes of it the profile (Overprint test's Course 12, 13.9 %); maps shrink, as most
of their elements lose their class (printarea2 3.7 %, Madrona Permanent11 11.8 %, Lincoln Park PrintAreas 2 13.7 %, as
predicted); and a description sheet grows, as each of its cells holds its texts in a group of its own, which then
carries the whole text style (mapexchange1's all-controls page, 16.6 %).

On the outermost group, a style is written once for a symbol's objects rather than once for each object or description
cell, and SVG loop run 42064035635 measured it against 9fe17bd's run: the 22 files come to 6,863,687 bytes, 1.6 % less
than on the innermost group and 4.7 % less than with classes, and to 3,153,798 gzip-compressed, as before. Over the
classes' form, mapexchange1's all-controls page grows 5.9 % rather than 16.9 %, and printarea2's map shrinks 7.7 %
rather than 3.7 %, as a sketch on the baselines estimated; testproj2's all-controls page grows 9.8 % rather than
23.3 %, and Madrona Permanent11 shrinks 12.7 % rather than 11.8 %. Small course pages keep most of their growth, more
than half of it the profile (Overprint test's Course 12, 18.3 %). The SVGs of the comparison come to 102,291,992 bytes,
against 114,374,247; no measurement moved, and Chromium draws each export as before, pixel for pixel. Inkscape shows a
colour on the group that carries it, a symbol's or a whole run's, rather than nearer each object.

## Area patterns as pattern fills (S-7, S-12, S-13)

Written on Nov 6 from `feature/svg-target` at 010704a; the work is on `feature/svg-area-patterns`, with the map code's
fix on `fix/pattern-brush-origin`. The export writes the regular patterns of area symbols as pattern fills, as Purple
Pen draws them on screen (@Pauli, Nov 4), and the hatchings as pattern fills too, each of one of its lines: a conscious
deviation from PDF export, which draws every pattern element by element and every hatching line by line (@Pauli,
Nov 6). The export's setting "Draw area patterns as separate shapes" draws them all as PDF export does (@Pauli, Nov 6).

- **Which patterns become fills (S-7).** `IStructuredGraphicsTarget.PatternBrushesAreVectors` says whether a target
  keeps what is drawn into a pattern brush's tile as drawing, rather than as a bitmap of the size `CreatePatternBrush`
  suggests. The SVG target says so, and so does `StructuredRecordingGraphicsTarget`, which records the comparison's
  cases for it; `GraphicsUtil.PatternBrushesAreVectors` asks it of any target. For such a target
  `MapDisplay.CreateRenderOptions` turns pattern brushes on, for printing too; `AreaSymDef.DrawPatterns` skips
  `PatternBrushTooPixelated`, which at the export's step of 0.001 mm refuses a brush for any tile wider or taller than
  0.08 mm; and `AreaSymDef.DrawHatchings` fills each hatching with a brush of one of its lines
  (`HatchingIsFilledWithBrush`). Every other target draws as before, so the screen, print, PDF and bitmap output do not
  change. A pattern becomes a fill only when it is regular and in clip mode. An irregular pattern, such as an OCAD
  structure whose elements vary in place, and a pattern that draws only the elements lying wholly, partly or by their
  middles within the area, are drawn element by element, as on screen: a fill repeats one tile everywhere and cuts it at
  the area's edge, so it cannot draw them the same. A hatching whose spacing is not above zero draws no line, and is
  left to the line-by-line drawing, which draws none either.
- **Area patterns as separate shapes (S-7, A-2).** `CourseSvgSettings.DrawAreaPatternsAsSeparateShapes`, off by default,
  and its check box "Draw area patterns as separate shapes" in the dialog's Appearance group draw every area pattern
  element by element and every hatching line by line, each element and each line a shape of its own, as PDF export
  draws them. `CourseSvg` sets `MapDisplay.AreaPatternsElementByElement` from it, which turns pattern brushes off for
  every target. With it on, the export draws as PDF export does: Madrona Permanent11 exported so is byte for byte what
  010704a exported. The setting serves readers that cannot fill an area with a pattern. Scribus 1.6.1 is one: it makes
  each `<pattern>` a pattern of its document but fills no area with it, so it shows the map without its patterns and
  hatchings (F-6 below).
- **Where a fill puts the pattern (S-13).** Element by element, `DrawPattern` lays the pattern's grid out in a frame
  that moves to the area's rotation center, turns by the area's angle and then the pattern's, and moves by the pattern's
  offset, with every second row half a tile along when the rows are offset. The brush's tile holds the glyph at the
  pattern's offset, unturned within the turned tile, and two rows of it in a tile twice as high when the rows are
  offset; the target repeats the tile from the origin of the coordinates the fill is made in, turned by the pattern's
  angle (D-7). A fill made in the frame that moves to the rotation center and turns by the area's angle therefore puts
  every element where `DrawPattern` puts it. Line by line, `DrawOneHatching` draws a hatching's lines in a frame that
  moves to the area's rotation center and turns by the area's angle and then the hatching's, or for a hatching that
  never turns by the hatching's angle alone, at the hatching's offset and at every spacing from it. Its brush, which
  `CreateHatchBrush` makes, has a square tile as wide as the spacing, turned by the hatching's angle, holding the line
  through the offset nearest the middle of the tile and the lines a spacing from it whose width reaches into the tile;
  each line runs on past both sides of the tile, so that the tiles join without a seam. A fill in the area's frame
  therefore puts every line where `DrawOneHatching` draws it. `DrawOneHatching` draws every line whose middle lies
  within half a spacing of the area's bounds, and a line further out reaches into the area only when it is wider than
  its spacing, when the lines drawn cover the area already; so the fill draws what the lines draw, and no hatching was
  found that a fill cannot draw the same. `FillInPatternFrame` makes the fill of a pattern or a hatching in the area's
  frame, clipped to the area, whenever the angle is not zero or the rotation center is not the map's origin, and
  otherwise fills the area's outline in map coordinates. An OCAD object turns its pattern about the map's origin. An
  OpenMapper object carries a pattern origin of its own, which import makes its rotation center; until
  `fix/pattern-brush-origin` (b217b9d) the brush took the frame only for a turned area, so an unturned one with a moved
  origin had its pattern laid out from the map's origin, on screen as in the SVG, where printing lays it out from the
  area's origin. The fix is Purple Pen's own, rooted at `upstream/master` and offered with the other `fix/` branches;
  `PatternBrushTests` in `Map_Skia.Tests` draws areas both ways with Skia, turned and not, about the map's origin and
  about a moved one, and requires them to agree. No baseline moves with it, as no test map has an unturned OpenMapper
  area with a moved origin.
- **One definition for each pattern and color, and for each hatching (S-12).** The map code makes one brush for each
  pattern of an area symbol in each color it draws in, and one for each hatching, which has one color, keyed in the
  symbol definition, and asks the target whether it has it before drawing the tile; so a document defines each once,
  as a `<pattern>` in the user space of what it paints, which within a part is steps of map. An unturned area whose
  pattern origin is the map's fills its outline with it, so the grid or the lines run on across neighbouring areas from
  the map's origin, as OCAD draws them. A turned area, or one with an origin of its own, fills a rectangle around its
  outline, clipped to the outline, within a group that moves to its origin and turns by its angle: the transform is on
  the area's fill, and every area shares the definition. Equal patterns of different symbols stay separate definitions,
  which S-12 does not ask to share. So do a course's: each course part draws its course with symbols of its own, so a
  file of several parts defines the hatchings of a dangerous area once a part, as mapexchange1's Course 5 in one file
  defines its two four times, 1,780 bytes more than once. S-12 is met, so phase 6 keeps symbol reuse and compression.
- **What the document holds.** A `<pattern>` with its tile for each brush, as D-7 writes it; in the part, each area's
  path with `fill:url(#…)`, or its rectangle within the group of its frame. A pattern's tile holds each copy of the
  glyph that the map draws across the tile's edges, and the pattern's own bounds cut them off; a copy that lies wholly
  outside the tile draws nothing and is still written: the map draws such copies to cover a glyph that its offset moves
  beyond the tile, and they cost a few hundred bytes in the reference exports. A hatching's tile holds one or two
  stroked paths in the hatching's color and width.
- **How the comparisons check it.** The references stay element-by-element and line-by-line drawings (V-9, F-1): the
  Skia target's pattern brushes are bitmaps, so neither a comparison case's reference nor `ExportedPage`'s drawing of a
  page uses them. The rendering comparison draws each map area for the SVG target as the export draws it, with pattern
  brushes where the target's are vectors (`ComparisonCase`), so every case with a regular pattern in clip mode or a
  hatching compares Chromium's drawing of the fills with Skia's drawing of each element and each line, and so do the
  comparisons of exported pages. Three cases join the comparison: `patternorigins` and `hatchingorigins`, four squares
  of a pattern and four squares of two hatchings built for them (`PatternedAreaMap`), unturned and turned, about the
  map's origin and about origins of their own, one hatching wider than half its spacing and never turning; and
  `rotarea_omap`, OpenMapper's `rotarea.omap` over the area its import tests draw, whose turned areas carry their own
  origins and hatchings among their patterns. `AreaPatternTests` check what the map writes into the target: one
  definition, the transforms of turned and moved fills, the tiles of hatchings, a hatching that never turns filling
  each outline as it lies, an irregular pattern and one outside clip mode element by element, and every pattern and
  hatching drawn as separate shapes. The baseline tests export Madrona Permanent11 a second time, its area patterns as
  separate shapes.

The drawings of 50 cases changed, and the pages of 12 files of the page comparisons, 20 pages in all, Lincoln Park
PrintAreas 2's five pages of the layout test among them; all lie within the tolerance, as do the three new cases.
Chromium puts the patterns and the lines where Skia's elements and lines are: by phase correlation, its images of
hatchingorigins, rotarea_omap, marymoor, lksamm4, isomarea and four more hatched cases lie within 0.04 pixels of their
references, and of five pattern cases within 0.03. They are blurrier: Chromium draws a pattern's tile into a bitmap of
whole pixels and scales that, so in hatchingorigins 83,615 of the 640,000 pixels differ from the reference by more than
32 levels, and in offsetpattern the mean difference rose from 0.21 to 0.72 levels. Where a screen's dots are about a
pixel apart, as in teanwest, Chromium's tile averages them into a tint where Skia draws each dot, and 66,093 pixels
differ by more than 64 levels, against 306 at 010704a; each lies within the range its neighbours take in the reference,
which the tolerance allows, as it does for any edge.

Measured with `SvgTolerance/`'s scripts from local renderings, each case under the tolerance it is compared with (the
text tolerance for the 22 of them that draw text), every real rendering of the 53 cases changed or new passes, and the
rule fails all 53 shifted by two pixels, all 53 with features two pixels wider, 42 of the 50 with a solid feature
removed and all 53 with their ink six levels redder. The removals it passes are irregular3's, which every rule passes,
and seven of the cases that draw text, whose rule passes them as it did before: PenistoneHill, four of lksamm's and
teanwest's two.

The 22 files of the baseline tests come to 5,017,909 bytes, against 6,863,687 at 010704a, and to 3,032,188
gzip-compressed, against 3,153,798. Madrona Permanent11's Course 1 falls from 1,464,679 to 338,607 bytes (76.9 %, and
38.8 % gzip-compressed), printarea2's from 1,597,686 to 953,989 (40.3 %, and 13.6 %), mapexchange1's course pages,
which show its dangerous area, by 26 % to 46 % (8 % to 22 % gzip-compressed), and its page of all controls by 4.5 %;
the other events have neither area patterns nor hatchings. Of the two maps, the hatchings' share is small: 3.1 % of
Madrona Permanent11 and 2.3 % of printarea2. The SVGs of the comparison come to 30,070,181 bytes, against
102,291,992, most of it teanwest's 22.6 MB falling to 4.2 MB.

**Inkscape and Scribus (F-6).** Read with `SvgColourReaders/`:

- Inkscape 1.2.2 draws the fills, and shows on an area's group "Pattern fill" and the pattern's id. An element of a
  tile, selected, shows the profile `cmyk` and the C, M, Y and K written, for a fill and a stroke alike: 0, 0.27, 0.79,
  0 for rotarea's yellow dots, 0.76, 0, 0.91, 0 for a green line.
- Scribus 1.6.1 makes each `<pattern>` a pattern of its document, its elements in their CMYK colors, but fills no area
  with it, so the areas lose their patterns and hatchings. A fill that names a pattern without an `xlink:href` gets an
  empty pattern name, as `SVGPlug::parseStyle` takes the name from the pattern's reference rather than its id, and the
  item is drawn with no fill; a pattern reached through another's `xlink:href`, as Inkscape writes them, is linked, but
  its tile takes the numbers of its `width` and `height` as points, without the transform of the user space it is used
  in, so the export's tiles, in steps under the pages' scale of 0.001, would come out hundreds of times too large. Of
  Madrona Permanent11's page Scribus made 1,970 items, 11 of them its open sandy ground with no fill; of printarea2's
  8,539, 26 of them with no fill; of a square hatched as `hatchingorigins`'s are, both hatched areas with no fill.
  Drawn as separate shapes, the page of printarea2 gave it 20,442 items.

**Settled by @Pauli on Nov 6.**

1. Hatchings are pattern fills, as the regular patterns are: a conscious deviation from PDF export, which draws them
   line by line.
2. Pattern fills are the export's default for every reader, and the setting "Draw area patterns as separate shapes"
   draws every pattern element by element and every hatching line by line, for a reader that cannot fill an area with
   a pattern. A setting serves such a reader by what it does, and neither its name, its identifiers nor its text in
   the dialog name any reader.

## Symbol reuse (S-5)

Written on Nov 6 from `feature/svg-target` at f8b60f9, and built on `feature/svg-symbol-reuse` (353887b). The change
is the target's alone, in `Map_Svg`.

- **What repeats.** A glyph draws its parts of one color under one `PushTransform`, which moves to the glyph's point and
  turns by its angle (`Glyph.DrawCore`): a point symbol's object, and the glyphs that a line draws along itself and an
  area drawn as separate shapes draws in its pattern. Each such draw is a group of the target carrying the transform
  and holding the parts' shapes, and the same shapes come again in every object of the symbol, or every glyph of a
  line, under transforms of their own. After the parts' groups are tidied (S-8), a group that carries a transform and
  no clip, style or blending, and holds nothing but shapes (paths, circles and ellipses) of one object, holds such a
  fragment. A group that also carries a symbol's identity, having taken on the transform of its only child, holds one
  too. A glyph of one circle at its point is drawn without a transform, as a circle in place, and stays as it is.
- **What is compared (S-5).** The fragment's text as written: each shape without its object number. When the shapes
  share one style, the text leaves the style out; otherwise each shape keeps its own, and such a fragment that paints
  with a pattern stays as drawn, since its text would name the pattern before the pattern's id is known.
- **Defined once.** A text found in two or more groups of the document's parts is defined once in `<defs>`, after the
  patterns and before the parts that use it: a single shape carries the id itself, as `<path id="c" d="..."/>`, and
  several are held in `<g id="c">`. A text found once stays where it is drawn, since its definition and reference would
  be longer than the group. Pattern tiles are not searched: they hold no objects, and are written as they are first
  used.
- **Placed by reference.** Each group of a repeated fragment gives way to `<use data-o="..." xlink:href="#c"
  transform="..."/>`: each object keeps an element of its own, which carries its number, and the transform is written
  as the group's was, with the digits the fragment's reach needs (S-2, S-8). A group that carries a symbol's identity
  keeps it and holds the use. The use carries the style its shapes share, as an element carries its style: written on
  the use unless a group around it carries it (S-4). The shapes inherit it through the use, so one definition serves
  every style its geometry is drawn in, and a symbol's or a run's shared style stays on its group.
- **Ids.** A definition's id is named when it is first used, as every id is (F-2, L-5).
- **Tests.** `SvgDocumentTests` define a glyph that three objects of two symbols draw once, the symbols' groups carrying
  the colours their uses share, and the group of a symbol of one object keeping its identity; keep the styles of shapes
  that differ in style in their definition; and leave glyphs drawn once as they are. The structure walk (V-7) takes the
  shapes of a definition's group as resources, as it takes a definition of one shape, and the layout test (V-8) tells
  the parts, which pages use, from the definitions that the parts use. `AreaPatternTests` count each dot of a pattern
  drawn element by element, a circle or a use. Seven export baselines (V-2) move by the references, and no rendering of
  the comparison or of the course pages moves: the 227 measurements of a local run are byte for byte those of loop run
  42223178438 on f8b60f9.

The 23 files of the baseline tests come to 6,426,906 bytes, against 6,485,149 at f8b60f9, and to 3,207,077
gzip-compressed, against 3,208,769. mapexchange1's page of all controls falls 12.6 %, Madrona Permanent11's Course 1
2.7 %, mapexchange1's Course 5 in a file 2.6 %, printarea2's Course 1 2.5 % and testproj2's page of all controls 2.3 %.
Madrona Permanent11 drawn as separate shapes falls only 0.6 %: its 20,732 dots are circles in place, which a use would
lengthen. Overprint test lower purple in one file grows by 12 bytes: each of its two course parts draws the start and
the finish once, and a definition of a small fragment with two uses is a few bytes longer than the two groups. The
212 SVGs of the comparison come to 29,499,213 bytes, against 30,091,506, and to 11,589,732 gzip-compressed, against
11,597,812: wholestructure2 and 4 fall 70 %, max2glyph7 and 9 53 %, decreasesymbols 29 %, and five small ones grow by 2
to 12 bytes. Compression finds the repeats by itself, so S-5 matters for the plain document.

**Inkscape and Scribus (F-6).** Read with `SvgColourReaders/` on the exports of the new code:

- Scribus 1.6.1 turns a `<use>` into a group holding a copy of what it refers to, with the use's style and transform.
  Of Overprint test lower purple in one file, mapexchange1's Course 5 in a file and its page of all controls, Madrona
  Permanent11's Course 1 and printarea2's Course 1, which hold 4, 6, 77, 256 and 701 uses, it made 32, 92, 869, 1,745
  and 8,095 items, each use's copy among them, with the fills and strokes that `expected_paints.py` counts, within Qt's
  steps of 1/255, and printarea2's 18 elements of its patterns' tiles besides. The copies take the stroke widths of
  the groups around their uses: every item of Course 5 is stroked 0.992 pt, the 0.35 mm of its groups.
- Inkscape 1.2.2 shows a use as a clone. It showed the profile `cmyk` and C, M, Y and K, the values written, on a
  symbol's group that carries its uses' style and on a use that carries its own (0, 0.56, 1 and 0.18 for printarea2's
  brown), and as unset a use whose group carries its style and a definition's shape, as it shows any element whose
  style a group carries.

**Settled by @Pauli on Nov 12: a pattern for each symbol and colour.** Each course part draws its course with symbols
of its own, so a file of several parts defines the patterns and hatchings of its course once a part: mapexchange1's
Course 5 in one file defines its two hatchings four times, 1,780 bytes more than once. The proposal was to define equal
patterns once a file, found as S-5 finds repeated glyphs, so that equal patterns of different symbols would share a
definition too. @Pauli kept a definition for each symbol and colour, as S-12 asks, and the repeats with it.

## Compressed files (S-10)

Written on Nov 6 from `feature/svg-target` with S-5 (353887b); the work is on `feature/svg-svgz`.

- **What is there.** Since phase 3, `CourseSvgSettings.Compress` (A-2), off by default, and the dialog's check box
  "Compress the files (.svgz)" in its Appearance group have the export write each file gzip-compressed, named `.svgz`,
  through `GZipStream` at `CompressionLevel.Optimal`.
- **What differs between platforms.** A gzip member's header (RFC 1952) holds a modification time and the operating
  system that wrote it. .NET writes the time as 0 and no file name, but takes the system from the zlib it is built
  with: 3, Unix, on Linux, and in zlib's own codes 10 on Windows and 7 or 19 on macOS. So the same document came out a
  byte apart on each platform, against F-2.
- **The file.** The header names the operating system 255, unknown, wherever the file is written, and nothing else
  changes: deflate, no flags and so no name, comment or extra field, the time 0, no extra flags at this level, then the
  document's UTF-8 bytes deflated, their CRC-32 and their length. Any reader of `.svgz` takes it as before.
- **Tests (V-4).** `CourseSvgBaselineTests` export mapexchange1's Course 5 into a file of its own, plain and twice
  compressed. Each compressed file is named as the plain one with `.svgz`, begins with the header `1f 8b 08 00 00 00 00
  00 00 ff`, decompresses to the plain file's bytes, comes out the same both times, and its SHA-256 is its baseline's.
  The Windows job runs the baseline tests too, so the deflated bytes, which .NET's own zlib-ng makes on every platform,
  are checked to be the same there as on Linux. The view model's tests take the choice through the settings both ways.

## Bitmaps drawn lighter (B-6)

The target draws a bitmap at an intensity below 1 as it draws any bitmap, through a `<use>` of the image that holds
its data once (B-5), and the use's style draws it through a filter: `filter:url(#…)`, after its `image-rendering`
where it is pixelated (B-2). The document defines one filter for each intensity, among the definitions after the
clips, named when it is first used, as patterns are (F-2):

```xml
<filter id="b" style="color-interpolation-filters:sRGB">
<feComponentTransfer>
<feFuncR type="linear" slope=".4" intercept=".6"/>
<feFuncG type="linear" slope=".4" intercept=".6"/>
<feFuncB type="linear" slope=".4" intercept=".6"/>
</feComponentTransfer>
</filter>
```

- **The transfer.** The Skia target lightens a bitmap with a lighting color filter that multiplies each channel by the
  intensity and adds 1 less it, on the encoded sRGB values; alpha stays. `feComponentTransfer` does the same on
  unpremultiplied values, once `color-interpolation-filters` is sRGB, since a filter works in linear RGB by default.
  The slope and intercept are written with the fewest decimals that give the single-precision values back, the
  intercept computed in single precision, as the map's own values are written (COL-4), so the TypeScript port writes
  the same bytes (P-6).
- **Shared by groups.** The filter is part of the use's style, so the uses of images drawn at one intensity share it
  through their group as any style is shared (S-4). Lightening is the same per-pixel affine map of every color
  channel with alpha kept, which commutes with drawing one image over another, so a group drawn through the filter
  looks as its images drawn through it one by one.
- **Readers.** Chromium and Inkscape draw the image lighter. Scribus may show it at full strength (@Pauli, Nov 7).
- **The loop.** template_light and template2_light, which draw their templates at 0.4, are compared like any case.

## JPEG data (B-3, F-2, P-6)

Written on Nov 14 from `feature/svg-target` at d1ceee4c, for task 5 of the handover, after @Pauli's choice of Nov 13
(the handover's "JPEG data"); the work is on `feature/svg-jpeg-data`. F-2 holds lossy image data byte for byte, and the
target wrote every bitmap through its `WriteToStream`, which for the Skia bitmaps encoded a JPEG anew with ImageSharp's
encoder, whose bytes task 1 found to change with .NET's hardware intrinsics off. The export now writes an image's
original JPEG data where it has that data and draws the image whole, and encodes the rest with Skia's encoder, whose
bytes came out the same on every machine compared. On Nov 14 @Pauli approved B-3's wording of this rule, which leaves to
this section the conditions under which browsers draw the data as the application does, and ruled that Skia's encoder
writes every JPEG the application encodes.

- **What the target writes (B-3).**
  - A bitmap drawn whole whose original data is JPEG that the browsers draw as the application draws the bitmap: that
    data, byte for byte. A `DrawBitmapPart` of all of a bitmap draws it whole.
  - Any other bitmap whose own format is JPEG, and any part of one: its pixels encoded as JPEG through `WriteToStream`,
    at the export settings' quality, now by Skia's encoder. A part used to lose its format with the crop, and was
    written as PNG.
  - Every other bitmap: PNG, as before, which F-2 holds to its pixels.
- **How the data reaches the target.** `IGraphicsBitmap` gains `GetOriginalData()` beside `GetOriginalFormat()`: the
  data the bitmap was decoded from, or null. A default interface method gives null, so the other backends are
  untouched. `BitmapIO.ReadBitmapFromStream`, which both Skia loaders read through, the application's
  `SkiaBitmapGraphicsLoader` and the maps' `Skia_FileLoader`, keeps the data of a JPEG that Skia decoded whole, and
  `Skia_Bitmap` holds it until a graphics target is made of the bitmap, as that may draw on its pixels. So every JPEG in
  sRGB that the application draws carries its data, without any code of the application's knowing: an image special, decoded from
  its `imageData` (upstream's d48f445), a bitmap base map, a map's template and a map's image object; the target still
  references `Graphics2D` alone (C-2). The data and the pixels come from one decode, so they cannot disagree, which
  reading the special's `imageData` or the map's file anew would not promise; a template or a base map has no
  `imageData` anyway. The data is a small share of the pixels beside it: 0.87 MB beside 30 MB for the map of the loop's
  case below. Only JPEG data is kept: the other formats are written from their pixels, and a PNG's own chunks, its gamma
  or its profile, could make a browser draw it otherwise.
- **Why Skia encodes in `WriteToStream`.** The target cannot call Skia (C-2), and `WriteToStream` is where the
  application encodes a bitmap, so `BitmapIO` writes JPEG with SkiaSharp's encoder: from the pixels with straight alpha,
  as ImageSharp took them; with the colour subsampled 2:1 both ways up to quality 90 and at full resolution above, as
  ImageSharp's encoder chose; with Huffman tables optimized for the image, as Skia always writes them; and with the
  bitmap's resolution in the JFIF header, where Skia's encoder writes only that the pixels are square: as whole dots per
  inch, rounded half up, or left as it is when it rounds to none. Every other JPEG the Avalonia application writes from
  a Skia bitmap comes from this encoder too, as @Pauli ruled: the image export's JPEG files, the OCAD export's images
  that have no data of their own and its bitmap map, and the event file's images that have none. Skia's files came out
  smaller than ImageSharp's at the qualities 90 and 100, at 100 a half to three fifths of their size. ImageSharp still
  writes PNG, GIF, TIFF, BMP and WebP. The image export's JPEGs, at quality 80, moved three baselines of
  `CreateBitmapTests` past their tolerance of 30 levels, each only within the last row of 16-pixel blocks, which the
  image fills in part; 1088d129 records them, the JPEG one as the rendering encoded at quality 100, as before. The files
  the export wrote on Windows carry their 200 and 300 dots per inch, and decoded to the same pixels in two runs.
- **What the browsers draw.** A probe drew JPEG variants of one photograph of 800 × 600 pixels, and the images of the
  test events, as an SVG's `<image>` in Playwright 1.63's Chromium, Firefox and WebKit, and compared each with the
  application's decoding through `BitmapIO`, within F-1's tolerance:

| Data | Chromium | Firefox | WebKit |
| --- | --- | --- | --- |
| Baseline, subsampled 4:2:0, 4:2:2 or not at all; progressive; with optimized tables; grey; RGB, as an Adobe segment says; with Exif data that leaves it upright; with a resolution; with an sRGB profile; the events' images, with Adobe segments and restart markers | the same pixels | the same | the same |
| CMYK, inverted, with and without an Adobe segment, and YCCK | within a level, in 72 to 78 % of the pixels | as Chromium | as Chromium |
| Exif orientation 2, 3, 6 or 8 | mirrored or turned: 195,392 to 388,083 of the 480,000 pixels outside the tolerance | likewise | likewise |
| An RGB profile of Adobe RGB's primaries | converted to sRGB: 13,649 pixels outside, by up to 66 levels | the same as the application's | converted: 13,605 outside |
| CMYK with a profile, ISO Coated v2 | converted: 258,690 outside | the same as the application's | the same as the application's |

  In the probe, the application drew the pixels the data codes and nothing else. It still applies no orientation, but
  `BitmapIO` now converts the colours of a profile to sRGB, and keeps the data of a JPEG only when its colours are sRGB
  (NPP-079). So `SvgJpegData.IsDrawnAsDecoded` passes data through only when
  its headers, read up to its scan, show a Huffman-coded frame (SOF0, SOF1 or SOF2) of 8 bits, of one, three or four
  channels and of the bitmap's size, no colour profile, no Exif orientation but upright, and nothing before the scan but
  tables, comments and application segments; data cut short keeps no data in the bitmap at all. Arithmetic, lossless and
  hierarchical coding and samples of 12 bits, which the probe could not make, are encoded rather than trusted. The
  orientation and the profile could instead be taken out of the data, which would keep its pixels without coding them
  again; the export encodes, as the task asked. Safari's own build, which decodes images through ImageIO rather than
  libjpeg-turbo, was not among the browsers, as in "Firefox and WebKit": whether it draws CMYK data as the others do is
  not known.
- **The comparison of x64 and ARM64.** SkiaSharp 3.119.4's libjpeg-turbo 2.1.5.1 runs its C code on x64, where all 27 of
  its `jsimd_can_*` functions answer no, and its NEON code on ARM64. A throwaway workflow on `experiment/svg-jpeg-bytes`
  (run 43531515982) decoded 12 images as the application decodes them, the nine variants of `Map_Svg.Tests/jpeg/`,
  `SampleEvent.jpg` (upstream's JPEG of a sample map, 2375 × 3179 pixels), `Waterfall.jpg` and `Waterfall.png`, and
  encoded each through `WriteToStream` at the qualities 50, 75, 90, 91 and 100, and a part of it of 101 × 67 pixels at
  90, on GitHub's runners: Linux x64, Linux x64 with .NET's hardware intrinsics off, Linux ARM64, Linux ARM64 with
  libjpeg-turbo's NEON code off (`JSIMD_FORCENONE`), Windows x64, Windows ARM64 and macOS ARM64. All 84 hashes of the
  decoded pixels and of Skia's JPEG data were the same on all seven, and on this machine. ImageSharp's encoder, run
  beside it, wrote 11 of the 12 images one way on x64 with its intrinsics and another on every ARM64 machine and on x64
  without them; only the grey image came out the same everywhere. Pillow 12.3, whose libjpeg-turbo is 3.1.4.1, decodes
  the 11 JPEGs to the same pixels as Skia and, told to optimize its tables and to subsample as above, encodes them to
  Skia's bytes but for the resolution in the header: Skia's JPEG data is libjpeg-turbo's integer arithmetic at its
  standard settings, which neither its SIMD code nor two major versions changed.
- **What it means for P-6.** Where the port passes data through, it writes the same bytes, as its loader keeps the data
  alike and `SvgJpegData` is a reading of bytes that translates as it is. Where it encodes, its bytes equal the .NET
  export's if it decodes the original and encodes the pixels with libjpeg-turbo at these settings, such as libjpeg-turbo
  built for WebAssembly, as Pillow's libjpeg-turbo 3.1 matched Skia's 2.1. A browser's own encoder, behind
  `canvas.toBlob`, is held to no such settings, and Safari's is not libjpeg-turbo at all; MozJPEG, which JPEG packages
  on npm often carry, changes the defaults on purpose, with progressive scans and trellis quantization. Failing that,
  the comparison can replay the .NET export's encoded images as it replays metrics and subsets (P-5). Either way P-6 can
  hold for JPEG data byte for byte. The scan's document of "A PDF base map as vectors", whose image ImageSharp encoded
  to other bytes with the intrinsics off, would now carry the image's own data or Skia's bytes, neither of which depends
  on them.
- **The tests and the loop.** `JpegDataTests` loads each variant as the application does, checks which are written as
  their data and which encoded, checks that Chromium, Firefox and WebKit draw each variant's document within F-1's
  tolerance of the application's drawing, and that a JPEG template drawn whole is written as its file's data;
  `SvgJpegDataTests` reads every kind of header; `BitmapTests` in `Map_Skia.Tests` checks the data kept and dropped, the
  JFIF resolution and the subsampling. The event `svg_jpeg/JPEG data.ppen` draws `SampleEvent.jpg` as its map at 150
  dots per inch, so that its page at the loop's 150 pixels to the inch shows the map's pixels one to one, with four
  image specials: Mr. Sneeze, a JPEG of upstream's tests, and the CMYK card, written as their data; and the turned card
  and the profiled card, encoded, into one image, as their pixels are the same (B-5). Its page `JpegData-Photos` draws
  in Chromium, Firefox and WebKit within F-1's tolerance of the application's page: outside the specials only the
  course's purple differs, and the specials, which the application draws with its high-quality scaling, differ along
  their edges as every smoothed bitmap does, by up to 51 levels in the card's checkerboard. Its baseline export holds
  the hash of each image's data, so the Windows job, which runs the baselines too, checks that x64 there encodes as
  Linux x64 does. SVG loop 43563468407, of `svg/svg-jpeg-data` at 9b80d6d6, gave 868 passed, 0 failed, 2 pending and 16
  set apart: these 84 tests more than loop 43496141803, and the rest as before. In it the page differed from the
  application's in 82,332 of its 2,103,750 pixels, by up to 125 levels, and Firefox's and WebKit's drawings from
  Chromium's in 3,824 and 89,737, by up to 45 and 44, none of them outside the tolerance. The full run of the branch
  merged into `basewithfixes`, Tests run 43565924717 on `wip/linux/svg-jpeg-data`, passed with the Windows job's
  baseline of the event: x64 there encoded the cards to Linux's bytes.

## The geometry check (V-10)

Written on Nov 7 from `feature/svg-target` at 4764b57, with the loop's later improvements (b67748d); the work is on
`feature/svg-loop-improvements`. Chromium's pixels show no error smaller than a pixel, and a case's image holds a few
pixels to a millimetre, while the document writes its coordinates to a thousandth of one (S-1). The rendering
comparison therefore also reads each document back into page coordinates and compares its geometry with the case's
drawing calls. The check is the tests' alone, in `Map_Svg.Tests`.

- **What the calls draw.** `CallGeometryRecorder` is a graphics target into which the case's recording is played back,
  as it is into the SVG target, and keeps for each call that draws a description in page coordinates: a path by its
  parts as Skia takes them, a line or curve with no start before it beginning at the origin; a line, polygon or
  rectangle as such a path; an arc by its ends, its radius, and whether it is the larger arc and turns towards positive
  angles on the page, a full turn or more as a circle; an ellipse by its center and the ends of its axes; a text by its
  characters as a document holds them, the start of its baseline below its upper left corner by the face's ascent, and
  the point an em along it; a bitmap by the corners of its rectangle; a stroke by its width; and a pattern brush's
  paint by its lattice, with its tile described likewise in steps of the tile, whose middle is its origin (D-7). Each
  carries the clips around it. A call that draws nothing, a path with no point or a text with no character a document
  can hold, is left out, as the target leaves it out.
- **What the document draws.** `SvgGeometryReader` reads the first page of the document as SVG has it: each group's
  transform, clip and style, the uses of parts, of repeated shapes (S-5) and of images, a line text (T-5) character by
  character, and the fill, stroke, stroke width, fill rule and font size that a drawing inherits from its groups (S-4),
  into descriptions of the same form.
- **Matching.** The target writes an element for each call that draws, in the order of the calls (M-1), so the n-th
  drawing of the page is compared with the n-th call: their kinds, the rule they fill by, whether they paint with a
  pattern, the commands of their paths with an arc's flags and their characters must agree, and then each point and
  length must lie within its allowance of the call's, each clip around them must agree in the same way, and so must
  the tile of a pattern they paint with. Each clip and each tile is compared once. After the first drawing whose kind
  or commands differ, those after it are not compared, since one drawing left out or added sets every one after it
  apart.
- **Allowances.** The document writes the numbers of a frame in whole units of it, the steps of the calls' own
  coordinates there, and a text the positions of its characters, in its own millimetres, to a step of the frame it lies
  in. A point lies within half a unit on each axis of where the call puts it, √½ of a unit; a point rounded twice, a
  character of a line text or an ellipse moved into place (S-8), within √2; and a point a rounded radius or em from
  another, half a unit more. Each transform the document writes moves a point within its reach less than a unit of the
  frame it writes into (S-2), and that unit, on the page, adds to the allowance of every point below it; the page's
  transform adds a step of the map. A stroke's width may lie half a unit from the call's, and an arc's radius a unit,
  as SVG enlarges a radius too short for its arc's ends. Each allowance is measured on the page.
- **Results.** Each case's measurements go to `geometry/<case>.tsv` in the loop's results: the drawings compared, the
  largest distance of a point or length from the call's, in steps of the map, and the largest share of its allowance
  any takes. The loop's summary gives the largest of each across the cases, and its changes since the previous run
  take them in with a drawing's other measurements. A case whose geometry differs fails, with the first differences in
  its message.
- **Tests.** `GeometryCheckTests` draws a line, an arc, an ellipse and a curve under a turn, a polygon within a clip, a
  rectangle filled with a pattern, a text and a bitmap, and requires the document of the drawing to agree with its
  calls, and the calls to be told apart from it when a point of any of them lies five steps away, the pen is a step
  wider, the arc turns the other way, the polygon is left out or the text's characters differ.

Over the 190 cases that SVG loop run 42321275386 compares, the check reads 140,067 drawings back. No point or length
lies further from the call's than 1.362 steps (simpletext, a text's em, whose size is written to a thousandth of a
millimetre), and none takes more than 0.662 of its allowance (lksamm4 and its kin). No SVG changed. Where a template's frame shrinks the map, its allowances
shrink with its units: ocad11templatealign takes 0.193 of them and template2 0.262.

The check covers the rendering comparison's cases. Where Chromium puts each character of a text is checked apart,
against Skia's shaping, and the pages the export writes are compared by their images alone (`CourseSvgPageTests`,
`CourseSvgLayoutTests`).

## Firefox and WebKit (F-5, V-6)

Written on Nov 11 from `feature/svg-target` at cc462aa; the work is on `feature/svg-browsers`. The browser check
renders documents in Firefox and WebKit and compares each image with Chromium's image of the same document. It is the
tests' alone, in `Map_Svg.Tests` (`BrowserComparisonTests`).

- **The documents.** Every document the rendering comparison writes, at its case's size: the drawing, map-area and
  area-pattern cases of V-3, clouds and clouds11 among them, whose documents leave out the lines of zero width their
  references draw (D-5) but are drawn like any other. Then the six exported pages that `CourseSvgPageTests` draws, at
  150 pixels to the inch, which carry what only the application's export writes: course layers, descriptions, the
  metadata and its tables. And the four pages of one file, mapexchange1's Course 5 as the baseline tests export it,
  each shown through its view (L-6). The rendering comparison runs first, and hands the check each document it wrote
  and Chromium's image of it; a document the check does not get so, as when it runs alone, it writes and renders as
  its own test does, so that it needs no other test to have run.
- **The browsers.** Those the tests' Playwright package pins, as V-3 pins Chromium: with Microsoft.Playwright 1.63.0,
  Chromium 153.0.8010.12 (the headless shell), Firefox 155.0 and WebKit 26.6, Playwright's builds for Ubuntu 24.04.
  Its WebKit on Linux is the WPE port, drawing with Skia, not Safari's build.
- **How they are started.** As Chromium is: a page that shows the SVG as an image of the case's size, at one device
  pixel to each CSS pixel, and a fontconfig file that offers the sentinel font alone. The file also turns hinting off:
  Firefox takes its hinting from fontconfig, where Chromium takes it from `--font-render-hinting=none`, and hinted
  glyphs move by up to a pixel. Chromium draws every case byte for byte the same with it. WebKit takes its hinting from
  neither, nor from `text-rendering`, nor from MiniBrowser's settings file, which it does not read under Playwright: it
  hints the faces a document embeds. Firefox and WebKit draw the page for two frames before its screenshot is taken:
  WebKit draws a pattern of a few pixels a tile otherwise when the screenshot comes before its first frames, and not
  alike from one rendering to the next, which after two frames it does. Chromium is shot as soon as it has loaded the
  page, as the rendering comparison has always shot it, and draws alike either way. A screenshot that a browser says it
  is unable to capture, as Firefox and Chromium now and then do while many pages are open, is taken again on a page of
  its own, up to three times.
- **The comparison.** Each browser's image is held to Chromium's by F-1's rule, `PixelTolerance.Default`, or
  `PixelTolerance.Text` for a document that draws text: F-5 asks of two rasterizers drawing one document what F-1 asks
  of Chromium and Skia drawing one case. With `SvgTolerance/`'s planted errors, the text cases now held to 80 levels as
  the tests hold them, the rule fails no real rendering of the 205 documents but those set apart, and fails all 205
  shifted by two pixels or with features two pixels wider, 178 of the 194 with a solid feature removed in Firefox and
  180 in WebKit, and 165 of the 204 with their ink six levels redder in each: about as many in proportion as it
  catches in Chromium's images against the references, 164 of 182 removals and 161 of 192 recolorings. It is not
  loosened for any document.
- **Set apart.** A document that a browser draws otherwise because of the browser itself, where no form within the
  requirements draws alike in all three without costing the file data or Chromium's drawing (@Pauli, Nov 11), is set
  apart for that browser, with its reason and the number of pixels outside the tolerance it had, in a table of
  `BrowserComparisonTests`. It is still rendered and compared: while it differs by no more pixels, its test ends as
  ignored, with the reason, which goes to `browsers/apart/<browser>/<document>.txt`; once it matches, or differs by
  more, its test fails, so that the table holds only what still differs and nothing new hides behind it.
- **Where it runs.** In the SVG loop, on Linux, which installs Firefox and WebKit beside Chromium, with their system
  libraries. The Windows suite runs only `CourseSvgBaselineTests` of the assembly and installs no browser, so it
  neither changes nor slows.
- **The report.** The loop's results get `browsers/<browser>/`: each comparison's measurements as `measurements/` has
  them, and for a document outside the tolerance, set apart or not, the browser's image and the difference image, its
  pixels outside the tolerance in red over Chromium's image ghosted; and `browsers/apart/`. The summary's section
  "Firefox and WebKit" gives, for each browser, the documents compared, those that match Chromium's image, those set
  apart and those that fail, and each document set apart with its pixels outside the tolerance and why; the title counts
  the documents set apart, and "Since the previous run" names a change of a browser's measurements as
  `<browser>/<document>`. The artifact of renderings keeps every browser's image under `browsers/<browser>/`, and
  Chromium's of a document only the check rendered under `browsers/chromium/`.

What the browsers drew otherwise than Chromium, in the 205 documents, and what became of each:

| Browser | Documents | Why | What became of it |
| --- | --- | --- | --- |
| Firefox | 56 cases with text | Firefox hinted the glyphs, by fontconfig's defaults | Hinting turned off in the fontconfig file, as Chromium's flag turns it off |
| Firefox | fontfallback | A list of positions counts a character outside the Basic Multilingual Plane as two characters in Firefox, as SVG 2's addressable characters are UTF-16 code units, and as one in Chromium and WebKit, so every character after one stood a place further on | The target ends a list of positions at such a character, as at a cluster of several characters, and keeps such a character along a line out of a line text (T-5); Chromium draws every case as before |
| Firefox | fontfallback | Firefox draws the lower part of a Bengali cluster a pixel lower: one pixel outside the tolerance | Set apart, until the case drew with the RGB values that its map derives from its spot colors, in which no pixel is outside the tolerance |
| Firefox | teanwest, teanwest11 | Patterns whose tiles are a pixel or two across: Chromium shades them evenly and Firefox a few levels lighter, each within F-1 of the reference | Set apart |
| WebKit | teanwest, teanwest11, ocad11templatealign | Patterns whose tiles are a few pixels across: WebKit shades them darker and with a grain, and before its first frames otherwise again | Two frames drawn before the screenshot, which makes WebKit draw alike every time; set apart |
| WebKit | fontfallback | WebKit draws nothing of a text whose characters are all Runic, in any face, in SVG alone | Set apart |
| WebKit | Bitmap, page-LincolnPark-Short | WebKit scales a bitmap down without smoothing it, whatever `image-rendering` says | Set apart |
| WebKit | frametext1, frametext3, hiddensymbols, hiddensymbols9, PenistoneHill, page-printarea2-Course1, and fontfallback, teanwest and teanwest11 | WebKit hints the embedded faces, which nothing reachable turns off | Set apart |

Firefox matches Chromium in 202 of the 205 documents and WebKit in 193, SVG loop run 43064709418 among them; every
page shown through its view matches in both. The check takes the loop's test step from about 5 minutes to about 14, and
the browsers' install from 16 seconds to about 2 minutes.

The page page-printarea2-Course1-turned came later. The export turns it a quarter turn to portrait, and with it its
texts. Both browsers put the baseline of a turned text on a whole pixel, Chromium on the nearest one and Firefox one
pixel aside. So 23 pixels at the edges of the large letters are outside the tolerance in Firefox, and the page is set
apart for it. WebKit draws the page within the tolerance.

What those fine tiles are, what every engine makes of them and what it would take to draw them alike is the section below.

## A fine pattern tile in the browsers (S-7, F-1, F-5)

Written on Nov 16 from the document an SVG loop run wrote of teanwest and the reference image of the same case, with
the checkout at de6bc68c, from @Pauli's question of Nov 15: why Skia's drawing of teanwest's yellow screen is grainy,
with white pixels in it, where all three browsers draw an even yellow. Every measurement below is repeated by
[`SvgPatternSampling/run-all.sh`](project-coordination@main:notpurplepen/archive/SvgPatternSampling/README.md), which also says how a rendering is judged.

- **The screen.** teanwest fills with two screens: "White for yellow", white dots over its yellow, 249 fills covering
  202,914 pixels of the image's 1,853,908, and the yellow screen itself, yellow dots on the paper, 154 fills covering
  52,187. Each is a dot of 200 map units in a lattice of 450 turned 45 degrees, which covers 62 % of the area. At the
  size the rendering comparison draws the map, the document's unit is 0.004442991 pixels, so the lattice is 2.000
  pixels across and the dot 1.78.
- **What a pixel should hold.** The same document rendered ten times larger, where every engine resolves the dots,
  each pixel of the rendering the mean of its hundred. Chromium, Firefox and WebKit agree on it within four levels.

In each screen's patch, over the pixels that hold the screen and nothing else, the paper raises the blue channel and
the ink lowers it:

| Screen | Image | Blue | Off the truth | Grain | Pure white | Full ink |
| --- | --- | --- | --- | --- | --- | --- |
| White dots over yellow, 1075 pixels | resolved | 164.6 | — | 64.9 | 15.9 % | 0.5 % |
| | Skia | 161.1 | −3.4 | 66.6 | 16.7 % | 0.7 % |
| | Chromium | 190.0 | **+25.4** | **20.5** | 8.2 % | 0.0 % |
| | Firefox | 181.8 | **+17.3** | 23.1 | 8.3 % | 0.0 % |
| | WebKit | 190.3 | **+25.7** | 20.5 | 8.2 % | 0.0 % |
| Yellow dots on paper, 727 pixels | resolved | 104.9 | — | 65.4 | 3.0 % | 8.8 % |
| | Skia | 107.7 | +2.7 | 66.8 | 4.1 % | 9.5 % |
| | Chromium | 76.1 | **−28.8** | **29.6** | 2.5 % | 0.0 % |
| | Firefox | 85.1 | **−19.8** | 28.1 | 2.5 % | 0.0 % |
| | WebKit | 76.1 | **−28.8** | 29.6 | 2.5 % | 0.0 % |

The two screens are off in opposite directions, each away from the colour of its own dots: a browser draws whatever
the tile's dot is painted with over too much of the area, so the white screen comes out pale and the yellow one
saturated. Of the pixels of a screen no browser keeps one of full ink, and of the paper-white ones it keeps about
half: those are where the drawing is white in any case, 95 of the 95 or 96 a browser has in the white screen's patch,
where Skia's 196 include dots it resolved. Over every pixel the screens are drawn on, 202,914 and 52,187 of the
image's 1,853,908, the means are Skia 132.0 against 149.0 to 156.1 in the white screen and Skia 102.4 against 81.2 to
87.3 in the yellow one, with 5.3 % and 1.2 % of Skia's pixels paper white against 0.2 % at most in any browser.

- **It is not antialiasing.** With the tile's dot drawn `shape-rendering="crispEdges"`, every engine fills the area
  white: in a tile of 2 pixels the dot's radius is 0.889 pixels and the four pixel centres lie 0.707 from the middle,
  so a tile sampled at its pixel centres is painted whole. A bitmap of the dot at ten times the tile's size, drawn
  with `image-rendering:pixelated`, goes the same way. (Both are the whole-pixel lattice's doing: at a lattice of
  2.169 pixels the phases vary, and the same two forms give Chromium +15.2 and +2.7 levels and Firefox −13.3 and
  +2.7, while WebKit still fills white.) And the same dots written as elements of their own come out right: against a
  resolved 154.7 with a spread of 61.8 and 8.0 % white, Chromium gives 149.4, 63.5 and 7.9 %, Firefox 147.1, 65.5 and
  9.1 %, WebKit 149.4, 63.5 and 7.9 %. The engines rasterize these sub-pixel dots well; it is the tile that loses
  them.
- **What the tile does.** A `<pattern>` is rasterized once at the device resolution, here into 2 by 2 pixels, and that
  bitmap is repeated. The dot's shape is quantized into those four pixels: it gains about a tenth of its area, the
  paper covering 66.5 % of a screen where the resolved drawing gives 60.9 %, the grain is gone, a spread of 1.4
  against the resolved 61.6, and no pixel keeps the paper. A tile of ten by ten dots does not move a number, because
  the lattice is a whole number of pixels and every dot in it falls on the same sub-pixel phase; where the lattice is
  no whole number the larger tile moves each engine, and not the same way: Chromium −4.7, Firefox +7.1 and WebKit
  +10.7 at a lattice of 2.169, against −2.3, −5.0 and +36.5 with one dot in the tile.
- **Skia's grain is aliasing, and unbiased.** The map code renders a brush tile into a bitmap of at least ten pixels a
  side (`MIN_PATTERN_SIZE`, `SymDef.cs`), and `Skia_BrushTarget.FinishBrush` wraps it in an `SKShader` that repeats it
  through a Mitchell cubic resampler without mip-maps (`SkiaGraphicsTarget.cs`). Minified five to one, each pixel of
  the drawing takes what amounts to one sample of the tile: it lands in a dot or between dots, and since the phases
  are spread evenly the mean comes out within four levels of the truth in both screens. The reference is right by
  unbiased sampling; the browsers are even and biased.
- **F-1 and the browser check are blind to it.** Chromium's image of teanwest differs from the reference in 606,696
  pixels, 168,289 of them by more than 32 levels and the largest by 235, and not one lies outside F-1's rule: where
  Skia's neighbouring pixels take every value from the paper to the full ink, any even tone between them lies within
  the range they give. Blurred by a pixel, which is how F-1 judges a pixel at an edge, Chromium still lies 21.8 levels
  from the reference across the white screen's patch and 40 at the most, Firefox 15.6, WebKit 22.0. The browser check
  cannot see it either, since it holds Firefox and WebKit to Chromium, which is as even and as biased as they are.
- **The error is the scale's, not the map's.** The lattice is 2.000 pixels only at the size the rendering comparison
  draws teanwest; an export at any other resolution lands on a lattice that is no whole number of pixels, and there
  the engines part:

| Lattice | Chromium | Firefox | WebKit | The engines apart |
| --- | --- | --- | --- | --- |
| 2.000 pixels | +14.4, spread 1.4 | +7.3, spread 1.4 | +18.8, spread 0.0 | 11.5 levels |
| 2.169 pixels | −2.3, spread 46.1 | −5.0, spread 47.2 | **+36.5**, spread 12.3 | 41.4 levels |

  At a lattice that is no whole number of pixels the phases vary, so Chromium and Firefox recover most of the grain
  and nearly all of the tone, while WebKit stays even and goes further off than before. The documents set apart for
  their fine tiles (F-5) are therefore set apart at one scale, not at their worst.
- **Coordinates move the error; they do not remove it.** A tile ten times larger in the document's units, scaled back
  by its `patternTransform`, moves WebKit alone: it rasterizes the tile before that transform and minifies the
  texture, which aliases far more coarsely than the drawing asks, a spread of 112.8 and 48.4 % white against the
  resolved 61.6 and 7.7 %. Chromium and Firefox take the tile's size from the whole chain and do not move at all. No
  form within the requirements makes all three engines sample a fine screen pixel by pixel; only drawing its dots as
  elements does.
- **What drawing them as elements would cost.** teanwest's two screens cover 255,101 pixels, a dot to every four, so
  about 64,000 dots. A `<circle cx cy r>` of one is 40 bytes and a `<use>` of a defined dot 45, so about 2.6 MB on top
  of the document's 4.0, three fifths more. Hatchings are cheap either way, since one line crosses a whole area. The
  export's "Draw area patterns as separate shapes" (A-2) already writes every pattern so.

What this leaves open: whether S-7's pattern fills should give way to elements below some width of tile, and what that
width is; whether the browser check should hold a document whose tiles are a pixel or two to the resolved drawing
rather than to Chromium's image; and a sweep of the lattice from about 1.5 to 4 pixels, since 2.169 is one sample and
nothing yet says whether any range holds all three engines.

## A PDF base map as vectors

Written on Nov 12 from `feature/svg-target` at 267efc8, for the task of the handover's plan (`SvgTargetProgress.md`,
Tasks, Nov 12). The requirements leave copying a PDF base map as vectors out of scope; this section finds out whether
the SVG could carry the page's vectors instead of the bitmap it carries now, and at what cost, and ends with the
choice put to @Pauli. Nothing of it is built. The probes are in [`SvgPdfVectors/`](project-coordination@main:notpurplepen/archive/SvgPdfVectors/README.md), whose
`run-all.sh` repeats every figure below on Linux; they reference the application's projects unchanged, and drew each
map whole, as the part of a page that a course is drawn over alike in every way.

### How the application handles a PDF map today

- **Loading.** `MapDisplay.SetMapFile(MapType.PDF, …)` has `CoreMapUtil.ValidatePdf` convert the PDF into a bitmap
  through `PdfMapFile`, which keeps the result as a PNG in `PurplePen` under the temporary folder, named after a SHA-1
  of the PDF's bytes, for 180 days. The conversion is `Services.PdfConverter`, in AvPurplePen `PdfConverterService`,
  which calls `PdfConversion.Convert` of the `PdfConverter` project: PDFium, through PDFiumCore 157.0.8100, renders
  page 0 alone at 600 dots per inch, at the size `FPDF_GetPageSizeByIndex` gives, the crop box's, onto white, with no
  render flags, so without annotations, into an 8-bit RGB PNG that records 600 dots per inch.
- **Drawing.** From then on the map is a bitmap map. `MapBounds` is the bitmap's pixels at 600 dots per inch, its
  origin at the page's lower left corner, and `DrawBitmapMap` draws the whole bitmap under `BitmapTransform`, smoothed
  (`MediumQuality`) when anti-aliased, and by nearest neighbour when not, or when the bitmap has more than 50 million
  pixels, as an A2 page has at 600 dots per inch (139 million). `HasLayersAboveCourse` holds only for an OCAD map, so
  the course is drawn above the whole of a PDF map.
- **PDF export.** `CoursePdf` does not draw the bitmap. When PdfSharp can import the page (`CanReadPdfPage`), each page
  of the output starts as the PDF's page 0: copied whole by `BeginCopiedPage` when the course is at the map's scale
  and its print area is the whole page, and otherwise drawn by `BeginCopiedPartialPage` as a form XObject (`XPdfForm`)
  under a clip to the print rectangle and a transform from the map rectangle, measured from the crop box's corner at
  72 points to the inch, onto it. The map display's map is then set to none, and the course is drawn over the copy.
  The page's content is never interpreted: its colour spaces, spot colours, overprinting, transparency, fonts and
  images reach the output byte for byte. A page PdfSharp cannot import falls back to the bitmap.
- **SVG export.** `CourseSvg` draws the map's part through `MapDisplay.Draw(MapBelowCourse)`, which for a PDF map is
  `DrawBitmapMap`: one `DrawBitmap` of the whole page's bitmap, whatever area the pages show, under the map's label
  and outside any colour run (M-5). The target writes it once a file (B-5), through the bitmap's `WriteToStream`, as
  PNG, the bitmap's own format (B-3), which ImageSharp's encoder writes with an alpha channel that the converter's PNG
  did not have, and embeds it as base64 (B-4). Above 50 million pixels the use is pixelated (B-2), as the application
  draws it.

### The test maps

The maps of the test events that name a PDF, and the PrimoPDF map of the map tests (`inventory.py`). None has spot
colours, shadings, soft masks, blend modes other than normal, dashes or annotations. Purple Pen's own export draws a
course's purple with darken blending, but its exports here hold the map alone.

| PDF | Events | Made by | Page | What it holds |
| --- | --- | --- | --- | --- |
| `pdfcourse/ST_Pauls_school_bald_hills_4000 Gordon v10.5.pdf` | St Pauls Week 4 | OCAD 10.5 | A4 | 5,544 paths in DeviceCMYK; overprinting (`OP`, `OPM` 1) in 71 of its graphics states; 56 fills with tiling patterns, OCAD's screens, 8 mm cells of 361 dots turned 45°, 35 of them listed under 3 names that repeat; 82 transparency groups, one for each colour of OCAD's table, each named in marked content (`/Layer` with its `/Title`); no fonts |
| `bitmapcreate/St. Edward.pdf` | StEd, Bad PDF Test | OCAD 9.0 | 258 × 188 mm | 7,929 paths in DeviceCMYK; overprinting; 62 tiling-pattern fills; 83 layers as above; no fonts |
| `pdfcourse/UWLetter.pdf` | UWLetter | OpenOrienteering Mapper, through Qt 5.12 | letter | 15,878 paths in DeviceRGB; no fonts |
| `pdfcourse/tengesdalslia.pdf` | Tengle | a scanner, through macOS Quartz | 384 × 243 mm, a crop box within an A3 media box | one JPEG of 4953 × 3497 pixels, 3.6 MB |
| `pdfcourse/Lincoln-CMYK.pdf` | Lincoln Park PDF, in four folders | Purple Pen's PDF export | letter | 75,094 paths in DeviceCMYK; 177 texts in four embedded TrueType subsets of Arial |
| `pdfcourse/Lincoln-RGB.pdf` | Lincoln Park PDF RGB | Purple Pen's PDF export | letter | the same in DeviceRGB |
| `pdfcourse/CleElumRidge.pdf` | PDF rescale test | Purple Pen's PDF export | A2 | 194,135 paths in DeviceCMYK; 340 texts in two Arial subsets |
| `pdfmaps/Potholes.pdf` | the map tests | PrimoPDF | letter | 12,056 paths in DeviceCMYK; overprinting; 50 strokes of zero width |

OCAD and OpenOrienteering Mapper write a map's text as outlines: only Purple Pen's own PDFs carry fonts. The OCAD 10.5
map is also malformed: the dictionary of its patterns repeats its keys, which qpdf drops and PdfPig and PDFium read, and
MuPDF finds 56 of its streams cut short, as pdf.js finds them empty. A reader of map PDFs has to be lenient.

### Two ways, and where the reading can live (C-2, C-3)

- **A converter writes the page as SVG**, and the export takes its document into the map's part. The target then
  holds content that none of its calls made: a new call of `IStructuredGraphicsTarget`, one that places an SVG
  fragment under a transform, would have to rename the fragment's ids to keep them unique (L-5), and could neither
  write its numbers in the target's steps (S-1 to S-3), nor give its colours their CMYK values (COL-1), nor be read
  back by the geometry check (V-10). C-2 and C-3 allow such a call, as the fragment is a plain string; the converter,
  a program of its own, runs in the application.
- **The application reads the page into drawing calls**, and the target draws them as it draws a map: paths filled and
  stroked with CMYK brushes and pens, clips, pattern brushes and bitmaps, all of them calls that the target fully
  implements today (DL-5). The target references `Graphics2D` alone (C-2) and takes data only through its interfaces
  and plain values (C-3), so the reader cannot live in it: it lives in the application, in `PurplePenCore` beside
  `MapDisplay` or in a project of its own that references `Graphics2D` and the reading library, as the map code lives
  beside the targets. `MapDisplay` would call it for a PDF map in place of `DrawBitmapMap`, for a target that asks for
  vectors, as `PatternBrushesAreVectors` asks for pattern fills (S-7); every other target could draw a PDF map so too.
  A pen and a brush take an RGB value as well as a CMYK value (`PaintColor`), and the target writes an RGB value without
  a CMYK value beside it (COL-1). What C-3 does not carry today: a font program of the PDF's own (`IFontSubsetProvider`
  gives the faces of a family the application can open), and an image's original JPEG data (`WriteToStream` encodes it
  anew).

### The candidates

| Candidate | Way | Licence | Purple Pen and the fork could ship it | Windows, Linux, macOS | Browser |
| --- | --- | --- | --- | --- | --- |
| Poppler 24.02 with Cairo 1.18, `pdftocairo -svg` | Converter | Poppler GPL-2 or GPL-3, Cairo LGPL-2.1 or MPL-1.1 | Not linked into the BSD application; only as a program beside it, under the GPL's terms for that program, with its source | Built for each by package managers, none of them NuGet | No official build |
| MuPDF 1.23 (`mutool convert -F svg`), or its device interface | Converter, or reader | AGPL-3.0-or-later, or Artifex's commercial licence | Not linked without the commercial licence; as a program beside it under the AGPL's terms | Yes | MuPDF.js, npm `mupdf` 1.28, AGPL |
| PDFium's page objects, through PDFiumCore 157.0.8100 | Reader | BSD-3-Clause; the bindings and the binaries' packages Apache-2.0 | Yes: the application ships them already, for PdfConverter | Yes | `bblanchon.PDFium.WebAssembly` on NuGet |
| PdfPig 0.1.16 | Reader | Apache-2.0 | Yes, with its notice | Yes: managed code alone, .NET Standard 2.0 and .NET 8 | Only within a .NET application compiled to WebAssembly; the TypeScript port would translate it |
| pdf.js 6.5 (`pdfjs-dist`) | Reader, for the TypeScript port | Apache-2.0 | The .NET application has no use for it | Node | Yes: it is Firefox's PDF viewer |

Purple Pen is under a BSD licence, and the fork offers its changes under the same terms, given up in favour of Peter
Golde, so what the fork can ship is what Purple Pen can. Each was run on the test maps: the two converters as programs
(`converters.sh`), PDFium's page-object API through PDFiumCore (`probe pdfium-objects`), PdfPig through a reader written
for the probe, which draws into the SVG target (`probe vector-svg`, described in the README), and pdf.js through its
operator list (`pdfjs-ops.mjs`).

- **The converters** write every colour as sRGB, each converted its own way: MuPDF's DeviceCMYK by PDF's own formula,
  red 1 − min(1, C + K) and so on (ISO 32000-1, 10.3.5), which turns the green of (70 %, 0, 100 %, 10 %) into (51,
  230, 0), and Poppler's otherwise again, into (70, 172, 50). Neither writes overprinting. Both write text as the
  outlines of its glyphs, each glyph defined once and placed by `<use>`, keep a JPEG's data as it is, and draw a
  tiling pattern as an SVG pattern, Cairo one for each fill. Cairo writes numbers in points with six decimals, and a
  clip path of its own around each drawing.
- **PDFium's page objects** give each object's fill and stroke as 8-bit RGBA after PDFium's own conversion, the one
  the application's bitmap shows; no colour space, spot colour, overprinting, blend mode (it has a setter and no
  getter) or soft mask; and a tiling pattern only as a bitmap of it (`FPDFPageObj_GetRenderedFillPattern`,
  experimental). It does give paths, clip paths, glyph outlines, font programs, images with their filters, and marked
  content, OCAD's layer names among it.
- **PdfPig** gives the content stream's operators with their graphics state: DeviceCMYK, gray and RGB colours as
  given, a separation's name and alternate, overprinting and its mode, blend mode, constant opacity and soft mask,
  the CTM and the clipping operators, glyph outlines of TrueType, Type 1 and CFF fonts, and images, a JPEG's data as it
  is. It reads; drawing is the reader's. Its 0.1.16 sets non-stroking overprinting only from `op`, where an absent `op`
  takes `OP`'s value (ISO 32000-1, table 58): the OCAD maps' fills would lose theirs, which the probe's reader
  corrects. Its reading part is about 89,000 lines of C#.
- **pdf.js** gives an operator list whose colours are already sRGB, `#rrggbb` strings that its evaluator converted
  from DeviceCMYK. Its graphics states keep opacity and blend mode, as the canvas names them (`darken`,
  `source-over`), and drop overprinting. It turns each embedded font into an OpenType font that a browser takes, 11 to
  71 KB for the Arial subsets of Lincoln-CMYK, and reads tiling patterns as patterns.

### What each keeps of what the SVG has to keep

| What | The bitmap, today | A converter | A reader on PDFium's page objects | A reader on PdfPig, as probed | A reader on pdf.js, for the port |
| --- | --- | --- | --- | --- | --- |
| CMYK values in `icc-color()` (COL-1) | No: pixels | No: sRGB alone | No: 8-bit RGB | Yes, for DeviceCMYK, which OCAD's, PrimoPDF's and Purple Pen's own PDFs use | No: sRGB alone |
| RGB colours, as OpenOrienteering Mapper and Purple Pen's RGB export write them | As pixels | Yes, as sRGB | Yes, in 8 bits | Yes, as sRGB (`RgbColor`) | Yes, as sRGB |
| Spot colours | No | No | No | The name and alternate are read; the target has nowhere to write the name (none of the test maps has one) | No |
| Overprinting (COL-7) | No: PDFium's bitmap does not show it | No | No | Yes: read, and drawn with darken blending (D-8) if chosen | No: dropped |
| Opacity and blend modes | As pixels | Not measured: none of the test maps has them | Opacity alone | A constant opacity as the colour's alpha (COL-5); darken alone among the blend modes (D-8); soft masks and a group's own opacity not drawn (none in the test maps) | Yes |
| Clipping | As pixels | Yes | Yes | Yes, as clip paths (D-2) | Yes |
| Tiling patterns | As pixels | Yes | As bitmaps alone | Yes, as pattern brushes (D-7), one for each distinct cell: 6 for St Pauls's 56 fills | Yes |
| Text (T-6, T-7) | As pixels | Outlines | Outlines, or the font programs | Outlines, as filled paths; the font programs are readable, but embedding them needs a converter to web fonts and a way past C-3 | Fonts converted to OpenType, which a browser takes |
| Images (B-3) | The page is one image | Kept, a JPEG as its data | Raw data and filters | Kept, but `WriteToStream` encodes a JPEG anew at the export's quality: the scan's 3.6 MB became 4.9 MB of JPEG | Decoded |
| A place in the map's structure (M-5) | Under the map's label, outside any run | A fragment under the map's label | Under the map's label, outside any run | Under the map's label, outside any run; OCAD's layers, which name the colours of its table, could become colour runs (M-3) | As the port draws it |

### What it costs

**Size.** Each way's map part, the whole page, plain and gzip -9 compressed; the bitmap's is what the export writes
today:

| Map | Bitmap, today | Vectors, PdfPig | Cairo | MuPDF |
| --- | --- | --- | --- | --- |
| St Pauls, OCAD 10.5 | 9.09 MB, 6.81 MB | 1.46 MB, 0.27 MB | 6.97 MB, 1.12 MB | 6.91 MB, 1.33 MB |
| St. Edward, OCAD 9 | 8.66 MB, 6.48 MB | 1.79 MB, 0.35 MB | 11.3 MB, 1.80 MB | 9.20 MB, 1.65 MB |
| UWLetter, Mapper, RGB | 16.4 MB, 12.3 MB | 3.25 MB, 0.57 MB | 14.8 MB, 1.96 MB | 7.29 MB, 1.78 MB |
| tengesdalslia, a scan | 95.5 MB, 72.2 MB | 6.49 MB, 4.78 MB | 4.84 MB, 3.62 MB | 4.92 MB, 3.70 MB |
| Lincoln-CMYK, Purple Pen | 9.24 MB, 6.88 MB | 8.32 MB, 0.59 MB | 56.6 MB, 3.33 MB | 20.5 MB, 2.89 MB |
| Lincoln-RGB, Purple Pen, RGB | 9.05 MB, 6.74 MB | 8.33 MB, 0.59 MB | 55.9 MB, 3.31 MB | 20.5 MB, 2.89 MB |
| CleElumRidge, Purple Pen, A2 | 31.0 MB, 22.8 MB | 25.8 MB, 1.93 MB | 1855.6 MB, 342.2 MB | 59.6 MB, 8.03 MB |
| Potholes, PrimoPDF | 13.1 MB, 9.83 MB | 2.65 MB, 0.53 MB | 13.0 MB, 1.35 MB | 3.85 MB, 0.93 MB |

For the maps OCAD, OpenOrienteering Mapper and PrimoPDF wrote, the vectors are 5 to 6 times smaller than the bitmap
plain and 18 to 25 times compressed; for Purple Pen's own dense exports about as large plain and 12 times smaller
compressed; for the scan 15 times smaller, as the bitmap holds the page at 600 dots per inch where the vectors hold its
JPEG. The converters write 1.5 to 7 times the vectors' bytes for the vector maps, and Cairo 1.86 GB for the A2 map,
with a clip path of its own, 184,589 in all, around each drawing. The application's own export writes the bitmap into
each file, as each file draws the map once: Lincoln Park PDF's 5 files are 9.25 MB each, 46.2 MB in all, that of a
course whose print area is 75 × 46 mm of the letter page as large as the others; UWLetter's 6 are 16.4 MB each, PDF
rescale test's 3 are 31.0 MB each, and Tengle's 3 are 95.5 MB each, 287 MB in all.

**Time.** Seconds to write the map's part, on this machine of two cores:

| Map | Bitmap, today | Vectors, PdfPig | Cairo | MuPDF |
| --- | --- | --- | --- | --- |
| St Pauls, OCAD 10.5 | 2.5 s, and 1.7 s converting when the map is loaded | 0.9 s | 0.3 s | 0.15 s |
| St. Edward, OCAD 9 | 2.1 s, and 1.6 s converting when the map is loaded | 1.0 s | 0.6 s | 0.20 s |
| UWLetter, Mapper, RGB | 2.9 s, and 2.6 s converting when the map is loaded | 1.5 s | 0.6 s | 0.17 s |
| tengesdalslia, a scan | 23.0 s, and 14.8 s converting when the map is loaded | 1.5 s | 2.3 s | 0.04 s |
| Lincoln-CMYK, Purple Pen | 2.5 s, and 2.0 s converting when the map is loaded | 2.6 s | 1.9 s | 0.42 s |
| Lincoln-RGB, Purple Pen, RGB | 2.6 s, and 2.4 s converting when the map is loaded | 2.6 s | 1.8 s | 0.37 s |
| CleElumRidge, Purple Pen, A2 | 9.6 s, and 7.2 s converting when the map is loaded | 5.2 s | 51.3 s | 1.18 s |
| Potholes, PrimoPDF | 2.7 s, and 2.0 s converting when the map is loaded | 1.1 s | 0.4 s | 0.08 s |

The bitmap's conversion happens when the map is loaded, and its result is cached; the export then writes the bitmap anew
into each file: Lincoln Park PDF's 5 files take 12.7 s, UWLetter's 6 take 19.4 s, PDF rescale test's 3 take 29.2 s
and Tengle's 3 take 69 s. The vector way reads and draws the page for each file, 1 to 5 s, as the export now draws an
OCAD map for each.

**Determinism (F-2, P-6).** Every way wrote the same bytes twice, and the converters the same bytes in another locale,
time zone and folder. The vector way kept its bytes in another locale and time zone, and its paths with the JIT without
tiering and without hardware intrinsics (`determinism.sh`); the scan's document did not without hardware intrinsics, as
ImageSharp's JPEG encoder, which re-encodes its image (B-3), wrote other bytes, while everything outside the image's
data stayed the same. Whether x64 and ARM64 encode a JPEG alike is therefore not settled: the export's baseline events
draw a GIF map, and V-4 does not encode a JPEG. Passing a JPEG through as its own data would take the encoder out of the
bytes. Task 5 settled the one and did the other on Nov 14 (see "JPEG data (B-3, F-2, P-6)"). For the TypeScript port
(P-6) the reader has to be the same, which pdf.js is not: the porter translates PdfPig with the map model, about 89,000
lines, or the comparison replays the .NET reader's drawing calls as P-5 replays metrics, which `RecordingGraphicsTarget`
records already; the port's own reader for its users would then be pdf.js, without CMYK and overprinting. A converter
can be in the port only as MuPDF.js, under the AGPL.

**Against the application's drawing (F-1, F-5).** Each SVG rendered at 150 pixels to the inch in Chromium, Firefox
and WebKit, as the tests render, and held to the application's own drawing of the page by F-1's rule
(`PixelTolerance.Default`): `MapDisplay` drawing PDFium's bitmap with the Skia target. The share of pixels outside the
tolerance, in Chromium, Firefox and WebKit:

| Map | Bitmap, today | Vectors | Vectors, overprinting darker | Vectors, PDFium's colours | Vectors, RGB model | Cairo | MuPDF |
| --- | --- | --- | --- | --- | --- | --- | --- |
| St Pauls, OCAD 10.5 | 0 / 0 / 0.15 | 0.25 / 0.25 / 0.27 | 0.26 / 0.26 / 0.75 | 0.15 / 0.15 / 0.16 | 40 / 40 / 40 | 34 / 34 / 34 | 40 / 40 / 40 |
| St. Edward, OCAD 9 | 0 / <0.01 / 0.15 | 0.93 / 0.99 / 0.84 | 0.95 / 0.99 / 1.2 | 0.09 / 0.15 / 0.07 | 22 / 22 / 22 | 15 / 15 / 15 | 22 / 22 / 21 |
| UWLetter, Mapper, RGB | 0 / 0 / <0.01 | 40 / 40 / 40 | 40 / 40 / 40 | 41 / 41 / 41 | 0 / 0 / 0 | 0 / <0.01 / 0 | 0 / 0 / 0 |
| tengesdalslia, a scan | 0 / 0 / 48 | <0.01 / 0 / 0 | <0.01 / 0 / 0 | <0.01 / 0 / 0 | <0.01 / 0 / 0 | 4.5 / 6.2 / 3.5 | <0.01 / 0 / 0 |
| Lincoln-CMYK, Purple Pen | 0 / 0 / <0.01 | 1.9 / 1.9 / 1.9 | 1.9 / 1.9 / 1.9 | 0 / 0 / 0 | 15 / 15 / 15 | 14 / 14 / 14 | 15 / 15 / 15 |
| Lincoln-RGB, Purple Pen, RGB | 0 / 0 / <0.01 | 19 / 19 / 19 | 19 / 19 / 19 | 20 / 20 / 20 | <0.01 / <0.01 / 0 | 0 / <0.01 / 0 | <0.01 / <0.01 / <0.01 |
| CleElumRidge, Purple Pen, A2 | 0.14 / 0.07 / 0.13 | 0.37 / 0.38 / 0.38 | 0.37 / 0.38 / 0.38 | 0.09 / 0.09 / 0.09 | 3.9 / 3.9 / 3.9 | – / – / – | 3.9 / 3.9 / 3.9 |
| Potholes, PrimoPDF | 0 / 0 / <0.01 | 0.07 / 0.07 / 0.07 | 0.07 / 0.07 / 0.75 | 0.01 / 0.01 / 0.01 | 38 / 38 / 38 | 34 / 34 / 34 | 38 / 38 / 38 |

Percent of the pixels, in Chromium / Firefox / WebKit; Cairo's 1.86 GB document was left out.

- **The bitmap** matches in Chromium and Firefox, as it is the application's own drawing. WebKit scales a bitmap down
  without smoothing, as for every bitmap (see "Firefox and WebKit"), which fails half the scan's photograph. Chromium's
  headless shell crashed on the A2 map's bitmap of 139 million pixels in two of the three runs that rendered it.
- **The vectors** differ for two reasons, which the variants tell apart. With each CMYK colour converted as PDFium
  converts it, `--pdfium-colors`, they lie within the tolerance but for at most 0.16 % of the pixels, along fine
  hatching that two rasterizers draw, and Lincoln-CMYK matches entirely in all three browsers: the drawing is the
  same. The rest is the conversion: COL-2 converted CMYK through a SWOP table then, as for an OCAD map and the
  course, where PDFium converts it its own way, black (0, 0, 0, 100 %) as `#000` against (35, 31, 32), the green of
  (70 %, 0, 100 %, 10 %) as (72, 168, 66) against (67, 168, 66). An RGB map drawn through invented CMYK values and the
  CMYK model fails across a fifth to two fifths of the page; in the RGB model, which gives its colours back as they
  were, as a paint for RGB colours would, UWLetter and Lincoln-RGB match but for 1 and 5 pixels.
- **Overprinting drawn darker** changes Chromium's and Firefox's images by at most a few hundred pixels, as darkening a
  dark colour over a lighter one changes little on these maps; WebKit, which draws the thousands of blended groups
  otherwise, departs up to 0.75 % of the pixels.
- **The converters** fail across 4 to 40 % of the CMYK maps' pixels, by their colours, and match the RGB maps.

### Proposal

The choice is @Pauli's; nothing is built before it.

- **(a) Keep the bitmap.** The export stays as it is, and copying a PDF map as vectors stays out of scope. The SVG
  shows the page as the application draws it, as pixels without CMYK, written whole into every file at 600 dots per
  inch, 9 to 31 MB for the vector maps and 95.5 MB for the scan.
- **(b) Keep the bitmap, written smaller.** As (a), but each file writes only the part of the bitmap that its pages
  show (`DrawBitmapPart`), as RGB without the alpha channel ImageSharp adds. No requirement changes; a file of a small
  print area shrinks with it, and the rest by about a tenth; every other cost of (a) stays.
- **(c) A converter writes the page as SVG.** Not recommended: both lose the CMYK values (COL-1) and overprinting, put
  4 to 40 % of a CMYK map's pixels outside F-1 by their colours, run as programs under the GPL or the AGPL beside the
  BSD application, and bring into the document content that none of the target's rules governs; Cairo wrote 1.86 GB
  for the A2 map.
- **(d) The application reads the page with PDFium's page objects**, which it ships already. Not recommended: 8-bit
  RGB alone, no overprinting or blend mode, and tiling patterns as bitmaps, so OCAD's screens would be pixels again.
- **(e) The application reads the page with PdfPig** into drawing calls, which the target draws as it draws a map,
  and which every target could draw. It keeps a CMYK map's values, its overprinting, clips and patterns, writes far
  smaller files, and draws the page as the application does but for the conversion of its colours. It takes, beside
  the reader: a requirement of its own in
  place of the line that leaves it out of scope; a JPEG passed through as its data; loop cases of PDF maps; and the
  bitmap as the fallback for a page the reader cannot draw or read, as PDF export falls back to it for a page PdfSharp
  cannot import.

Within (e), @Pauli would also settle:

1. **Overprinting:** drawn darker as the map display's overprint effect says, as an OCAD map's overprinted colours are
   (`OcadOverprintEffect`); or never, as the application's own drawing of a PDF map shows it.
2. **The colours' sRGB:** COL-2's, as for an OCAD map and the course; or PDFium's, as the application shows the PDF on
   screen. The loop then holds the SVG to the reader's calls drawn by the Skia target, as every map case is held, and
   the comparison with PDFium's bitmap above checks the reader.
3. **OCAD's layers:** the page under the map's label outside any run (M-5), as a bitmap map is now; or each layer as a
   colour run (M-3) named as OCAD names the colour, its CMYK taken from what the layer paints.
4. **The default:** vectors for every PDF map, the bitmap where the reader cannot draw a page; or vectors as a setting
   named for what it does, "Draw a PDF map as vectors" (A-2), the bitmap the default.

**Recommendation: (e)**, with overprinting as the overprint effect says, COL-2's colours, OCAD's layers outside any run
for now, and vectors as the default. The reasons:

- It is the only way that keeps what the SVG exists for (Purpose and scope): a map in its own right, whose colours
  carry their CMYK values for Inkscape and Scribus (COL-1, F-6) and whose overprinting travels with them (COL-7), in
  files 5 to 25 times smaller than the bitmap's for the maps OCAD, OpenOrienteering Mapper and PrimoPDF make.
- It draws the page as the application does: with PDFium's colours, within F-1 but for at most 0.16 % of the pixels.
  Its own colours are COL-2's, the conversion of every OCAD map's colours and of the course drawn over it.
- Its library fits: PdfPig is Apache-2.0 and managed code alone, which runs wherever the application runs; the target
  needs no new call; and the bitmap remains for what the reader cannot draw.
- Colour runs from OCAD's layers would serve structure but rest on OCAD's private marked content, and can come later
  without changing anything else.
- Its main cost falls on phase 8: the port has no PdfPig, so P-6 for a PDF map needs the reader's calls replayed or
  PdfPig translated.

**Settled by @Pauli on Nov 12: (e)**, with overprinting as the overprint effect says, COL-2's colours, OCAD's layers
outside any run for now, and vectors by default. @Pauli also ruled that the TypeScript port need not support PDF
base maps, so the cost to phase 8 falls away.

## Overlapping patterns, and a colour's layer

Written on Nov 12 and 13 for task 2 of the handover. Where areas of one symbol overlap, each area drew its pattern. Each
renderer that smooths edges blends the partial pixels of each copy separately, so the overlap looked thicker and darker.
@Pauli judged that not acceptable in any context (see the handover's Decisions, "Overlapping patterns" and "A colour is
a layer"). This section tells why the thickening occurs, how the map code draws such a pattern one time for all outputs,
how the SVG carries it, and what the transparency of a colour would need. @Pauli's case, and the scripts that make the
figures of the problem again, are in [`SvgHatchingOverlap/`](project-coordination@main:notpurplepen/archive/SvgHatchingOverlap/README.md). Its harness builds against
`proto/overlapping-patterns` (dbaa918).

### What draws the thickening

- **Each area hatches itself.** `Map.DrawColor` draws a colour's run symbol by symbol, in the order the map holds its
  symbols, and each symbol's objects in their order, so all the objects of a symbol drawn in a colour follow one
  another: a run never draws another symbol's object between two of them. `AreaSymDef.Draw` fills the area, then clips
  to the area and draws each hatching line by line (`DrawOneHatching`), then each pattern, with a pattern brush
  (`DrawPatternWithTexBrush`) or element by element (`DrawPattern`), then the border. Two areas that overlap therefore
  draw the same lines, or the same elements, twice where they overlap: an unturned area lays its pattern out from the
  map's origin, so the copies coincide.
- **The renderers.** A line narrower than a pixel, or the edge of a wider one, covers its pixels partly, and a renderer
  that smooths edges blends each copy's coverage on its own: a pixel a line covers by 57 % ends up 81 % covered by two.
  Where every pixel is either covered or not, as when a printer rasterizes without smoothing, the second copy changes
  nothing.
- **Measured.** In Chromium, Firefox and WebKit, two overlapping areas hatched under a clip each, as the export draws
  them, draw 8,868, 8,552 and 8,869 pixels of their overlap darker than the same hatching drawn once, by up to 64 levels
  (`browser-union.mjs`, below); Inkscape 1.2.2, 6,676. The application's own drawing (Skia, anti-aliased, as the PNG
  export and the screen draw) of `suo2.ocd`'s overlaps puts more ink into them than one hatching does, by an amount that
  falls as the resolution rises, since the doubled pixels are the lines' edges (`harness render`, `overlap-ink.py`):

| Resolution at the print scale | 100 dpi | 150 dpi | 200 dpi | 300 dpi | 600 dpi | 720 dpi | 1200 dpi |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Ink in the overlaps, against one hatching | +60 % | +39 % | +27 % | +18 % | +9.4 % | +7.7 % | +5.0 % |

Printing rasterizes each page with the Skia target, anti-aliased, at up to 720 dots per inch
(`PageRasterizer.MaxDpi`), where the overlaps carry 7.7 % more ink.
- **Area 1 of `suo.ocd`** turns its hatching by 179.9° about the map's origin, so its lines are not the others' and do
  not double with them: an area laid out in another frame keeps its own grid, as the map defines it.
- **Where two areas only touch.** The Skia target clips without smoothing (`SKCanvas.ClipPath` without anti-aliasing),
  and so does GDI+, so each pixel along the edge two areas share lies in one of them, and nothing doubles or fades
  there. A PDF viewer or a browser smooths each clip's edge, and two clips whose edges coincide leave a pixel along them
  covered by both partly: a faint lighter seam where lines cross the shared edge.

### Drawing a pattern once in the map code

The fix is `fix/overlapping-patterns` (c544ed87 to 7d2699b0). It changes only upstream's map code. `IGraphicsTarget`
does not change. So all targets, upstream's Direct2D and iOS targets too, draw the fix as they are.

- **Which areas.** `Map.DrawColor` groups the areas of one symbol that it draws in the colour of the run
  (`OverlappingAreas`):
  - The areas lay their patterns out in the same frame: the same angle and rotation centre. If the patterns never turn
    with their areas, all areas of the symbol share one frame.
  - Their bounding boxes overlap or touch. A group is a connected set of two or more such areas.
  - An area whose contours meet each other or themselves stays out of the groups (`SymPathWithHoles.ContoursMeet`, a
    sweep across the segments of the flattened contours). The other areas are grouped again without it. Such an area
    draws its own patterns (@Pauli, Nov 13: an invalid shape is for the map maker to resolve).
  - An area in no group draws as before, call for call. So a map without such overlaps draws as before.
- **How a group draws.** Each area of a group draws its fill, its border and its patterns that are not in clip mode.
  After the last area of the group, `AreaLikeSymDef.DrawPatternsOnce` draws the hatchings and the clipped patterns,
  regular and irregular, one time, within the union of the outlines of the areas. Each line and glyph that the bounding
  box of an area reaches is drawn one time. A pattern brush fills the path of the union, so its edge stays as smooth as
  the edge of one area. In the run of the colour, the patterns of a group thus come after the fills and borders of its
  later areas. This changes nothing that shows, because a colour is a layer (M-1).
- **The path of the union.** It is one path, made with `CreatePath` and filled by the nonzero rule
  (`OverlappingAreas.Group.GetUnionPathKey`). It holds all contours of all areas of the group. A contour winds
  positively if an even number of the other contours of its area enclose it, and negatively if an odd number enclose it
  (`SymPathWithHoles.AddToUnionPathPartList`). So each area adds its own even-odd fill to the union, and no area cancels
  another. All targets clip to this path and fill it as they clip to and fill any path.
- **What stays as it is.** Patterns not in clip mode choose their elements by the area that the elements are in, so a
  union would choose differently along the edges between areas. They draw with each area. Shapes of one colour other
  than patterns, and the patterns of different symbols, draw as before.
- **The setting "Draw area patterns as separate shapes".** It sets `RenderOptions.patternsWithEachArea` (in
  `MapDisplay`). Then no areas are grouped, and each area draws its own pattern (S-7; @Pauli, Nov 13). This setting is
  for readers such as Scribus, which takes only the first child of a clip path (see "The SVG: ghosts").
- **Tests.** `Map_Skia.Tests` and `Map_PDF.Tests` draw two areas of one symbol that overlap or touch, and compare them
  with one area whose outline is their union: hatchings, turned and never turning, glyphs drawn one by one, irregular
  patterns, pattern brushes, and an area with a hole. The same areas of two symbols, which draw their overlap two times,
  must differ from the union. A target that records the calls shows that areas that meet no other area draw call for
  call as each area drawn alone.

### Which baselines move

Tests run 43491376463 compared each drawing of the fix with upstream's baselines, and continued past each failed
comparison. 79 drawings are outside their tolerance. Their baselines are recorded from that run (7d2699b0):

| Group | Images |
| --- | --- |
| Skia | 8 |
| PDF | 11 |
| GDI+ (MapModel) | 7 |
| WPF | 2 |
| PurplePen | 51 |

- The moved pixels are where areas of a symbol overlap or touch. Example: in the PDF rendering of teanwest, a darker
  blob of a dotted pattern is gone.
- The two images of WPF, lksamm3 and marymoor_underline, also move their text one pixel to the side, where no area
  touches it. The cause is not known. Only tests draw with WPF. @Pauli accepts it (Nov 13).
- 35 baselines that the fix and `fix/skia-subpixel-glyph-positions` move together are recorded again: in
  `feature/svg-target` from Tests run 43496131406 (6ae45334), and in `basewithfixes` (ef5cd9cd).

### How fast the screen draws

The drawing time of the screen with the fix is not measured. `harness time` in `SvgHatchingOverlap/` measures the
drawing of `teanaway.omap`, the largest test map, but the harness builds only against `proto/overlapping-patterns`.

### A colour's transparency

- **Purple Pen draws every colour of a map opaque.** OCAD's colour string carries a colour's opacity in percent as `t`
  (OCAD 12 writes `t100` for an opaque colour; `ocad-colour-opacity.py` lists them), and OpenOrienteering Mapper's file
  an `opacity`; `OcadImport.CreateColors` reads neither ("we don't preserve the spot color information, or the
  transparency"), `OpenMapperImport` reads its colours' CMYK alone, and `SymColor` makes every colour with
  `CmykColor.FromCmyk`, whose alpha is 1. Alpha below 1 reaches a target only for the white that dims a bitmap map
  (`MapDisplay.DrawBitmapMap`, one rectangle), the highlights of the editor, and the bounds it shows; the course's
  purple blends by darken (D-8), not by alpha. Overlaps within a map's colour cannot darken by transparency today.
- **The test maps.** Of 700 OCAD and 112 OpenMapper test maps, three colours lie below full opacity: LordHill's Purple
  (`t80`, in six copies of LordHill.ocd and LordHill OCAD11.ocd, which the Skia, PDF, GDI+ and WPF rendering tests
  draw), McHugh Creek.omap's Purple 40% (0.5), which `PdfCourseTests` draws through `McHugh 2021.ppen`, and
  LordHill_ver16_2024Jan_scaled.omap's Red (0.75), which `CreateBitmapTests` draws through `Lord Hill Feb 2024 -
  Final.ppen`.
- **OpenOrienteering Mapper** (edd22fc, its `master` of Nov 2, which this step read) takes `t` as the opacity, 0.01 × t,
  writes it back so, and paints each renderable with the colour's alpha (`MapRenderables::draw`): its objects of one
  transparent colour darken each other where they overlap, per element, as COL-5 has the SVG do. How OCAD composites a
  transparent colour could not be checked: OCAD runs on Windows alone, and its documentation was out of reach.
- **What each target would need** for a colour's opacity applied to its run as a whole, the run drawn opaque within it:
  a call around the run, such as `PushOpacity(float)` with `PopOpacity()`, beside `PushBlending`. Skia: `SaveLayer` with
  the alpha, one offscreen layer the size of the clip, with the darken blend on the same layer's paint for an
  overprinted colour. PDF: the run drawn into a form XObject that is a transparency group, whose `/Group` dictionary
  names `/Transparency`, painted with the alpha as `ca`; PdfSharp makes form XObjects (`XForm`) and has the group's
  dictionary (`PdfTransparencyGroupAttributes`), but no public way to attach it or to paint a form at an alpha, so its
  internals or its content stream would be reached into. GDI+: an offscreen bitmap composited through a colour matrix.
  WPF: `DrawingContext.PushOpacity`. Browser canvas: an offscreen canvas drawn with `globalAlpha`. SVG: `opacity` on the
  run's group, an isolated group, as `mix-blend-mode` already makes the run of an overprinted colour (D-8). Reading the
  opacity in both imports, and writing it in OCAD export, comes first.
- Nothing of this is built. With all colours opaque, it would change nothing that a test draws until the imports read
  opacity. It waits under the handover's "Future directions" (@Pauli, Nov 13).

### The SVG: ghosts

The SVG side is `feature/svg-patterns-once` (a6bb633a to 6ae45334). The SVG keeps each area as an object of its own
(M-6). It clips the pattern to the areas themselves, not to a path of their union that no object owns.

- **The calls.** `IStructuredGraphicsTarget` has two calls for this (S-12):
  - `DrawOutline(pathKey)`. `Map.DrawColor` calls it in the object of each grouped area, with the path of the area. The
    SVG target writes the outline as a ghost: a path that paints nothing, with an id and the number of its object, in
    the place of the object.
  - `DescribeUnion(unionPathKey, pathKeys)`. A group calls it when it makes the path of its union, with the paths of its
    areas.
  - `Group.PathOf` keeps the path object with which each area was grouped, because `AreaLikeSymbol.Path` makes a new
    path each time. So the ghost and the part of the union have the same key.
- **The form.** A clip to a union whose areas all have ghosts is a clip path of `<use>`s of the ghosts, each with the
  even-odd rule, as an area fills by itself. A fill of such a union fills the rectangle of its bounds under that clip.
  The pattern that is drawn one time follows the last object of the group, in the group of the symbol. Simplified:

```
<g data-s="7">
<path id="a3" data-o="12" style="fill:none" d="..."/>
<path id="a4" data-o="13" style="fill:none" d="..."/>
<g clip-path="url(#c5)"><path style="fill:url(#p2)" d="..."/></g>
</g>
<clipPath id="c5"><use xlink:href="#a3"/><use xlink:href="#a4"/></clipPath>
```

- Each outline is written one time. The renderer makes the union. The binding goes both ways: from each object to its
  outline, and from the pattern to its objects through the clip.
- A ghost costs its id and a `<use>`: approximately 30 bytes. A group costs its clip path and the element of its
  pattern: approximately 110 bytes more. printarea2 has 9 groups of 31 areas: approximately 1.9 KB of the 953,989 bytes
  of its Course 1. Madrona Permanent11 has 2 groups of 4 areas: 340 bytes of 338,607.
- A browser tells which ghost a pointer is over only with `pointer-events:visible` on the ghosts, because a ghost paints
  nothing.
- **The browsers** (`browser-union.mjs`, `compare-union.py`; Chromium 153, Firefox 155 and WebKit 26.6 of Playwright
  1.63.0, started as the tests start them). Each document fills or hatches areas one time under a clip of their union:
  as one merged path for reference, as a clip path with a child for each area, or as a clip path of `<use>`s of the
  ghosts. For comparison, each area is also drawn under its own clip. The table gives the pixels inside the union, more
  than 2.5 pixels from its outline, that differ from the drawing of the merged path by more than 4 levels:

| Areas | Way | Chromium | Firefox | WebKit |
| --- | --- | --- | --- | --- |
| 2 that overlap, hatched | union, or the ghosts' clip | 0 | 0 | 0 |
| | each under its own clip | 8,868 darker, up to 64 levels | 8,552 darker | 8,869 darker |
| 2 that touch along a diagonal, filled | union, or the ghosts' clip | 0 | 369 lighter, up to 56 | 419 lighter, up to 52 |
| | each under its own clip | 324 lighter, up to 55 | 332 lighter | 364 lighter |
| 42 slices that touch, filled | union, or the ghosts' clip | 0 | 8,208 lighter, up to 64 | 8,209 lighter |
| 43 slices that touch, filled | union, or the ghosts' clip | 8,408 lighter, up to 63 | 8,409 lighter | 8,406 lighter |
| | each under its own clip | 8,409 lighter, up to 91 | 8,410 lighter, up to 95 | 8,408 lighter |

- All three browsers draw an overlap one time under a clip of the union. Chromium makes the union exactly, with no seam
  where areas only touch, up to 42 children. With 43 or more children, it leaves the seams that separate clips leave.
  Firefox and WebKit leave them at any count: they paint the children into a mask, and blend their smoothed edges. So no
  browser draws worse than with a clip for each area, and Chromium draws better where up to 42 areas touch.
- A clip of ghosts draws exactly as the same clip with its paths inline, in all three browsers. The invisibility of the
  ghosts (`fill:none`, `visibility:hidden` or `opacity:0` on their group) does not remove them from the clip, because a
  `<use>` in the clip path clones a ghost under itself, where nothing of the ghost's group reaches it.
- Firefox and WebKit shade a fine pattern that fills the rectangle of the union under its clip differently from
  Chromium, as they shade a fine pattern that an area fills itself. Firefox's images of teanwest and teanwest11 have
  32,165 and 32,167 pixels outside the tolerance. 3 pixels of WebKit's image of marymoor11_lowerlayers, where a dot of
  the pattern of rough open land meets the edge of the clip, are outside it by up to 59 levels. That image is set apart
  for this (V-6).
- **Inkscape 1.2.2** draws the union and the ghosts' clip as the merged path: overlaps one time, with the seam where
  areas only touch that separate clips also leave. It lists each ghost as an object with its id and bounds
  (`--query-all`). It writes the document back with the ghosts, their numbers and the `<use>`s of the clip unchanged.
- **Scribus 1.6.1** takes only the first child of a clip path, a path or a `<use>`: of two touching areas filled under
  their union, it drew only the first, and 21,945 pixels were missing. It makes each ghost an item with no fill and no
  line. It draws no pattern fill (see "Area patterns as pattern fills"). With "Draw area patterns as separate shapes",
  no areas are grouped, so Scribus loses nothing.
- **The structure walk (V-7)** takes a ghost as the element of its object: a path in the group of its symbol, with its
  number, numbered in the order of drawing. The `<use>`s of the clip path are definitions, whose references it resolves.
  The pattern that is drawn one time has no object number. The walk accepts an element without an object number only in
  a clip to the ghosts of the group of its symbol.
- **The geometry check (V-10).** The recording targets of the tests keep `DrawOutline` and `DescribeUnion`. The geometry
  reader reads a clip of `<use>`s.
- **The references of the comparison.** The reference images draw the patterns one time too. The references of the 15
  maps whose areas of one symbol overlap were rendered again (f993716a). The other references differ from these
  renderings by one level at most, and are kept. The export baseline of printarea2 has the ghosts and the clips to them.

### The decision

@Pauli chose on Nov 13 (see the handover's Decisions, "Overlapping patterns" and "Invalid shapes"):

- The fix is in the map code, for all outputs: the screen, the PNG export, printing, PDF export and the SVG draw an
  overlap one time. The SVG carries it with ghosts.
- "Draw area patterns as separate shapes" draws the own pattern of each area, so Scribus loses nothing.
- Irregular patterns in clip mode are drawn one time too.
- A group is the areas whose bounding boxes overlap or touch. So areas that only touch lose their seam too.
- An area whose contours cross or touch draws its own pattern.
- The transparency of a colour waits under the handover's "Future directions".

The requirements M-1, D-2, M-6, S-7 and S-12 have the wording that @Pauli approved on Nov 13
([SvgTargetRequirements.md](project-coordination@main:posts/0135-svg-target-requirements.md)).

### As built

- `fix/overlapping-patterns` (c544ed87, 6957756f, 2a40f48b, 4228e324, 7d2699b0), rooted where `base` meets upstream.
  Full run: Tests 43494132427 on `wip/linux/overlapping-patterns`. In `basewithfixes` (ef5cd9cd, Tests 43498069194).
- `feature/svg-patterns-once` (f800a9ee, a6bb633a, f993716a, 6ae45334). SVG loop 43496141803: 784 passed, 0 failed, 2
  pending, 16 set apart.
- In `feature/svg-target` (d1ceee4c) and `dev` (6e16e2f4).

## Open questions

- A PDF map is drawn as the bitmap `MapDisplay` makes of it, where PDF export copies the page as vectors. "A PDF base
  map as vectors" above weighs carrying the page's vectors instead; @Pauli chose its option (e) on Nov 12, and
  building it waits among the handover's future directions.
- Whether overlapping areas of a symbol draw their pattern once in the map code, for every output, or in the SVG alone,
  and whether a colour's opacity is read and drawn as its layer's, is "Overlapping patterns, and a colour's layer"
  above, which ends with the choice put to @Pauli.
- Whether a screen whose tile is a pixel or two across is written as a pattern fill at all (S-7), and whether the
  browser check should hold such a document to the resolved drawing rather than to Chromium's image, which is as
  even and as biased as Firefox's and WebKit's, is "A fine pattern tile in the browsers" above, which ends with
  what it leaves open.
