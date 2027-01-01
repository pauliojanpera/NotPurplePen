# The features of NotPurplePen

NotPurplePen is a fork of Purple Pen ([Introduction.md](Introduction.md)). This document tells the features that the fork adds to upstream, as the Avalonia application, AvPurplePen, shows them.

## The drawing of the map

The fork draws the map and the courses from one palette stack: the palette colors of the maps in palette order, each with its inks, its opacity and its blend mode. [PaletteStack/Specification.md](PaletteStack/Specification.md) gives the architecture.

The map view shows a presentation, which is a way to present the map (`MapPresentation`). It is the look of the selected recipe ([The recipes](#the-recipes)), and the prints and the files have the same look. A presentation has all that shows in the map:

- **Medium.** Paper or a display. The medium selects the conversion of the CMYK values ([The colors of the paper and of the display](#the-colors-of-the-paper-and-of-the-display)).
- **Map colors.** The own numbers of the map, or IOF colors in the shades of a shade table ([The shades of the IOF colors](#the-shades-of-the-iof-colors)).
- **Colorants.** RGB, CMYK, or the spot colors of the map. A display has only RGB, and IOF colors have no spot colors.
- **Rasterizing.** Who makes the screen dots of the tones: the device, or NotPurplePen for the device ([The screened view](#the-screened-view)), with the depth reduction methods of the presentation ([The depth reduction methods](#the-depth-reduction-methods)). NotPurplePen rasterizes CMYK only. The map view shows only the dots that NotPurplePen makes, and [the proof](#the-page-view) shows also those of the device.
- **Content.** The base map, and the control descriptions that the courses have on the map.

When no recipe is selected, the map view shows the default view: the map as OCAD shows it on a display. The application starts in it. The default view is no recipe. It has nothing to print or to export, nothing to change and no page.

The submenu Presentation of the View menu selects the default view, or a preset recipe for its look. These looks have the own numbers of the map, the base map and the control descriptions:

| Item of the menu | Preset recipe | Medium | Colorants | Rasterizing |
| --- | --- | --- | --- | --- |
| Default View | – | display | RGB | device |
| Plate Printing | Export for Plate Printing | paper | spot colors | device |
| Process Tones | Export in Process Tones | paper | CMYK | device |
| Screened Laser Printing | Export Screened | paper | CMYK | NotPurplePen |

Process Tones and Screened Laser Printing have the same process colorants. The first shows their tones, and the second the dots that NotPurplePen makes of them.

![The default view.](Recipes/default-view.png)

The status bar tells what the map view shows, for example Paper · IOF colors · PMS · CMYK, and how many map colors are not identified when the look needs their answers.

The medium and the colorants tell how the palette colors show with the own numbers of the map:

- **Display, RGB.** The map shows as OCAD and OpenOrienteering Mapper show it on a display. Each palette color composites as one color, in palette order, as upstream draws. The color is the ink of the display of the palette color, its RGB value. A Mapper map can give this value itself, and it shows as it is. Otherwise the value is derived, as the map tells, and it is the value that Mapper derives: from the CMYK value of the palette color, or from its spot colors as the product of their tints. An OCAD map gives no RGB values.
- **Paper, RGB.** The map shows as a device that takes only RGB prints it. Each palette color composites as one color, that of its CMYK value on paper.
- **Paper, CMYK.** The map shows as laser printing prints it. Each palette color is the process colorants of its CMYK value, and each colorant composites in its own colorant separation. The process colorants of a pixel are converted together, as one CMYK color.
- **Paper, spot colors.** The map shows as plate printing prints it on coated paper. The palette colors split into the colorants of their inks of plate printing, and each colorant composites in its own colorant separation, as the colorants overprint in print. A palette color without an ink of plate printing uses its CMYK value, an ink of the process colorants. Each spot colorant is tinted with its CMYK appearance and multiplied into the image. A palette color with the knockout of a Mapper map erases the colorants below it that it has no share of.

![The looks of the default view and of the preset recipes on the same part of the map of Lord Hill. The lower row is magnified, so the dots of Screened Laser Printing show.](Presentations/presentations.png)

The submenu Colorants of the View menu has a check box for each colorant of the look. A colorant that is not checked is not shown. In RGB, the submenu has red, green and blue. They mix additively, so white paper without red is cyan, and a colorant that is not checked is out of the whole view, also out of the paper and of a background map that is an image. In CMYK, it has the process colorants, and in spot colors also the spot colorants of the palette stack. When NotPurplePen makes the dots, it has the process colorants of the target device. The choices stay when another recipe is selected. The hidden colorants, the map intensity and the map quality are aids of the view: they do not belong to a recipe, and the prints and the files do not have them.

One class prepares the drawing of a presentation, for the map view, for each print and export, and for the proof of its pages, which [the page view](#the-page-view) shows in place of the map (`PresentationDrawing`). The courses are printed and exported in the look that the map view shows ([The recipes](#the-recipes)), so the prints and the files show what the map view shows. The printing draws each page into a raster ([The raster of the printing](#the-raster-of-the-printing)). The PDF export writes the palette stack into the file ([The PDF export](#the-pdf-export)), and its preview draws the pages with Skia. The readers of a PDF in CMYK blend the colors by C, M, Y and K, and so does the preview. The image for RouteGadget always shows the map as Plate Printing.

A background map that is an image, the templates that are images, and the image and layout layers of a map cover the colorants below them. The colors of the courses that do not overprint erase the colorants below them: the white of the descriptions and of the white-outs, the black of the descriptions, and the purple when the course appearance does not blend it. When the purple of the courses comes from the map, the inks of plate printing of the purple of the courses and of the lower purple have the spot colorants of the map purple, so they print as the map purple. The courses have the same purple in a presentation without the base map. The export to a Mapper file keeps the RGB values of a Mapper map, and which of its values are given and which are derived.

A look without the base map or without the control descriptions shows without them in the map view. While the control descriptions do not show, the user cannot add them to a course. All the other tools work with each look.

### The shades of the IOF colors

A presentation whose map colors are IOF colors shows each palette color that is an IOF color in the shade that the IOF gives the color, whatever the numbers of the map are. The answers of [the identification of the map colors](#the-map-color-identification) tell which IOF color a palette color is. So two maps that give the same IOF color other CMYK values have the same colors in the map view, the prints and the files. The presentation selects one of two shade tables:

- **PMS** has the old published colors of the IOF, which are PMS colors: brown 471, yellow 136, blue 299, green 361, grey 428, Purple, and 354 for the green for Ski-O. A percentage is a screen on the paper with the dot gain of offset printing, and a mixture is an overprint.
- **IOF 2024** has the CMYK values of the present guide of the IOF, in the colors of the paper.

![The same part of the map of Lord Hill with a course: with the own numbers of the map on a display and on paper, and in IOF colors with each shade table.](Presentations/iof-colors.png)

[PaletteStack/Specification.md](PaletteStack/Specification.md) has the values, their sources and the formulas (The color representation). The colorants give the shade its values:

- **RGB** has the shade in sRGB. The shades on a display are those on paper.
- **CMYK** has the CMYK value of the guide with IOF 2024, and with PMS the CMYK value whose color on the paper is the nearest one. Black and grey have black alone, and the other colors only the black that they need. The recipe panel names the colors whose nearest CMYK value differs by more than 5 ΔE2000 from the shade. With PMS, purple is one of them.

The other colors:

- **The courses.** Their purple, black and white are IOF colors without an answer of the user. The purple has the shade also when the course appearance or the map gives it another CMYK value.
- **An own color** has the shade that the user gave it as an RGB value, and in CMYK the nearest CMYK value. An own color without a shade has its own numbers.
- **A palette color that is not identified,** or that has only a suggestion, has its own numbers in the map view. The status bar of the main window tells how many there are, and opens the identification. A print or an export needs the answer of each ([The contents and the destinations](#the-contents-and-the-destinations)).
- **The own numbers** have the colors of the paper in this presentation, on a display too, so that they fit the shades. The RGB value that a Mapper map gives shows on a display as it is.

An export to an OCAD or a Mapper file has the own numbers of the map, also when the map view shows IOF colors.

### The depth reduction methods

The button Depth Reduction Methods in the step Depth Reduction of the recipe panel opens a dialog with the methods by which NotPurplePen makes the dots of the recipe, in the screened view ([The screened view](#the-screened-view)) and in the TIFF ([The image export](#the-image-export)). The button can be used when NotPurplePen makes the dots. The dialog gives a method to each use of the inks, to the uses of single IOF colors, and to each of the process colorants C, M, Y and K.

![The dialog Depth Reduction Methods with an AM screen for the lines, the model-based error diffusion for the lines in brown 100 %, and another AM screen for the areas.](Presentations/depth-reduction-methods.png)

The uses are:

- **Points.** The point symbols, and the elements of area patterns and of lines.
- **Lines.** The line symbols of any width, the borders of areas, the hatchings and the texts.
- **Areas.** The fills of area symbols.

The drawn shape tells the use, and not the kind of the symbol: a marsh is an area symbol that draws lines. The methods are the same for all the maps and for the courses.

A single IOF color can have a method of its own for a use, as an exception to the method of the use: for example brown 100 % for the lines, so that the contours have a finer screen than the other lines. Add IOF Color adds a row below the use of the selected row, and the user selects its color: one of the IOF colors of the present standards, or percentages of the base colors. Brown 100 % and brown 50 % are different inks. The answers of [the identification of the map colors](#the-map-color-identification) tell which palette colors of a map are the IOF color, whatever their numbers are, and also when the presentation has the own numbers of the map. The colors of the courses are IOF colors without an answer. An own color, and a palette color that is not identified, have the method of the use. The step Map Colors of the recipe panel tells how many palette colors of the map are not identified, and so does the status bar of the main window while the recipe has methods of IOF colors. A print or an export does not need the answers for the methods.

![The same part of the map of Lord Hill, magnified: the contours with the screen of the lines, 100 lines to an inch, and with a screen of their own, 200 lines to an inch. The areas have a screen of 75 lines to an inch.](Presentations/screens-of-iof-colors.png)

Each use, each IOF color and each process colorant has one of these:

- **No method of its own.** A use without a method uses the methods of the process colorants, and a process colorant without a method the default screen of the export. An IOF color always has a method, and Remove takes its row away.
- **AM screen.** A frequency in lines to an inch and an angle in degrees, with the Euclidean spot function. The screen takes the lattice of the grid of the target device ([The screened view](#the-screened-view)) that is nearest to them.
- **Array of thresholds.** An array that the dialog reads from a gray image of at most 1024 × 1024 pixels. The gray value g of a pixel, from 0 for black to 255 for white, is the threshold 1 + g × 254 / 255, so a black pixel inks its sample at the lowest share.
- **Model-based error diffusion.** Dots that are made for the spread of the toner on the paper, so that thin lines and tones are right in the print ([The model-based error diffusion](#the-model-based-error-diffusion)). The method has no settings and no name of its own.

A sample has the method of the topmost use in it. In a palette color, the areas are above the lines, and the lines are above the points, so no line with a screen of its own shows in an area of the same palette color.

![The maps of Lord Hill and of Marymoor, magnified, in the same presentation: the areas have a screen of 75 lines to an inch, and the lines one of 200.](Presentations/screens-of-uses.png)

The method of a use applies to all the process colorants of an ink. With a threshold method, their dots are nested. The model-based error diffusion makes the dots of each colorant apart from the others. An SVG file and a PDF file have the methods of their presentation in the content of the maps ([PaletteStack/VectorFiles.md](PaletteStack/VectorFiles.md)).

#### The model-based error diffusion

The toner covers more of the paper than the samples that it inks ([The spread on the paper](#the-spread-on-the-paper)). A screen keeps the tones in order in spite of it, because its dots are large and have little edge. But such dots are coarse, and a thin line gets only some of them. The model-based error diffusion (`ModelBasedErrorDiffusion`) calculates how much of the paper each dot covers when it has spread, and places the next dots accordingly. So its dots can be small.

![The same part of the map of Lord Hill on the page of the Brother MFC-L9550CDW, magnified: on the left with the default screens, and on the right with the model-based error diffusion.](Presentations/error-diffusion.png)

- **The tone.** The CMYK value of the map is the name of a color, and FOGRA51 tells which part of the paper a flat area of this color covers: for example 28 % for K 18, and 71 % for M 56. The method covers this part of the paper, with the spread counted in.
- **The dots.** The method goes through the samples of a colorant row by row, and compares what the map asks for with what the dots cover. Where colorant is missing, it makes a dot. The difference, the error, goes on to the next samples. The smallest dot is one device pixel, or wider on a printer that hardly prints such a dot alone. The limit at which a dot comes varies a little from sample to sample, so that the dots of a tone do not settle into columns.
- **The full tone** is solid, as with the other methods, so a black symbol has straight edges. The toner goes over them by the spread.
- **The thin lines.** The error stays in the samples of the method, and half of it goes on along the row at each device pixel. So a contour has all of its colorants all along it, in each direction and in the middle of the line.
- **The use.** The method suits points, lines and areas, and above all thin lines and small symbols. It is for a printer that prints the dots as they are. The device must not reduce the depth again, and nothing must change the edges of the dots after NotPurplePen has made them.
- **The spread** is that of the target device of the recipe and its paper, from its device profile. The method has no values of a printer of its own. The dialog shows the printer and the paper, and tells whether the spread is measured or a default. With a default, the tones and the widths of the lines are only as right as the default is for the printer.
- **The map view** shows the dots alone. They leave room for the spread, so the map is lighter than with the default screens. The proof shows the paper, with the right tones.
- **The same dots everywhere.** The method reduces the page in blocks, which are the tiles in which the page is drawn, for example 1024 × 128 samples at 1200 × 600 samples to an inch. A block depends on nothing outside it, so the map view, the page view and the TIFF have the same dots, whatever part of the page is drawn. The dots of two blocks meet in a tone without a visible border.

The printer host of the print queue fits a TIFF of 1 bit to the spread before it prints it ([The image export](#the-image-export)). This would narrow the dots of the method, and the print would be too light. The host prints a TIFF of 4 bits as it is, but NotPurplePen does not write one yet.

**The test sheet.** `TestSheet/test-sheet.ppen` is an event with a map for the comparison of the methods and of the printers: an A4 page with tones in steps and in ramps, lines of 0.10 to 0.35 mm in all directions, and contours and a course on the colors of a map. `TestSheet/make-test-sheet.py` writes the map and the event.

![The page of the test sheet with the model-based error diffusion.](TestSheet/test-sheet.png)

#### The color definitions

The event file has no depth reduction methods. An event file of an earlier version can have those that the dialog Color Definitions gave to the palette colors of its map, in the element `depth-reduction-methods`. The application skips the element, as upstream does.

### The colors of the paper and of the display

A CMYK value has one color on paper and another on a display. The fork has a conversion for each, and a view, a print or a file has one of the two:

- **The paper** (`PaperColorConverter`). The value has the color that offset printing on coated paper gives it, as the characterization data FOGRA51 of Fogra has it, relative to the white of the paper. So the paper is 255, 255, 255. A value with 100 % of black is 0, 0, 0, although the black of FOGRA51 is 43, 43, 41. These have the colors of the paper: the presentations on paper and those in IOF colors, in the map view and in the prints and the files, the printing of the control descriptions and of the punch cards, and the image for RouteGadget. They use the CMYK values also when a Mapper map gives RGB values. Only a presentation in IOF colors on a display shows such an RGB value as it is.
- **The display** (`DisplayColorConverter`). The value has the RGB value that OCAD and OpenOrienteering Mapper show for it: R = (1 − C)(1 − K), G = (1 − M)(1 − K) and B = (1 − Y)(1 − K). These have the colors of the display: the presentations on a display with the own numbers of the map, in the map view and in the prints and the files, and the PDF files of the control descriptions and of the punch cards. The colors of the user interface, for example those of a selection, are RGB values, and show as they are in each view.

For example, the green C 76 %, Y 91 % is 42, 169, 75 on the paper and 61, 255, 23 on the display. The brown M 56 %, Y 100 %, K 18 % is 208, 118, 26 on the paper and 209, 92, 0 on the display.

The files tell which colors they have:

- A PDF names the condition of its colors in its output intent: FOGRA51 for CMYK and for spot colors, by its name in the registry of the ICC, and sRGB for RGB, with its profile. The PDF that carries the rasters of a print has no output intent, because it only goes to the printing system.
- An SVG in CMYK has the CMYK value of each color, the color of the paper in sRGB beside it, and the ICC profile of FOGRA51.
- PNG and JPEG images declare their colors sRGB.

An image that a map or a course has can have an ICC profile. Its colors are converted to sRGB as the image is read, and an image without a profile is in sRGB.

The dialogs show their samples of the colors in the conversion of the map view. The profile of FOGRA51 is `src/PurplePenCore/Resources/FOGRA51.icc`, and the tool `src/Tools/PrintingConditionProfile` makes it from the measurement file of Fogra.

### The screened view

The map view of a presentation whose dots NotPurplePen makes, for example Screened Laser Printing, shows the samples of 1 bit that the target device gets when it prints the page of the course, which is the print area at the print scale. The view draws on the four-color route of the TIFF export ([The image export](#the-image-export)), as laser printing prints and with the depth reduction methods of the presentation, at the resolution of the target device.

- **Magnified.** Each sample has the color of its colorants, so the dots of the screens show. While a sample is as large as a pixel of the view or larger, the view shows exactly the samples that the device gets, which are those of the TIFF.
- **Zoomed out.** A pixel of the view shows the mean light of the samples that it covers, as the eye joins the dots of a print into a tone. The route then reduces a coarser drawing, with 16 subsamples to a pixel of the view, so the edges can differ from the print.

The target device is the printer that prints a presentation on paper. Its device profile (`DeviceProfile`) has the name, the resolution and the process colorants of the device, its paper with the spread of the colorants on it ([The spread on the paper](#the-spread-on-the-paper)), and the screens with which it makes dots itself ([The own dots of a device](#the-own-dots-of-a-device)). The profile belongs to the device and not to the map or the event. Each recipe has its own target device (`RouteSettings.TargetDevice`), which is the model of its printer ([The contents and the destinations](#the-contents-and-the-destinations)). So the map view, the proof and the TIFF of a recipe always have the same device. The device changes the output only when NotPurplePen makes the dots.

The application has two devices. The default device is the generic laser printer, with 600 × 600 samples to an inch. The other one is the Brother MFC-L9550CDW, with 1200 × 600, whose TIFFs the print queue of orienteering-tools takes. The user adds other devices in the settings window ([The settings](#the-settings)).

![The dots of the map for a printer with 600 × 600 samples to an inch, which the step Destination of the recipe selects.](Recipes/target-device.png)

The map view shows what NotPurplePen makes, which is the samples alone. The dots do not grow as they do on paper, so a tint is lighter than in print. [The proof](#the-page-view) shows what the device makes of the samples on its paper. The map view always shows the page as it is on the map. When the export turns a wide page to portrait, the samples and the screens of the target device do not turn with the map, so the TIFF then has other samples of the map than the map view. The proof shows the page as the device gets it: it draws the turned page with the screened view (`ScreenedView.IsTurned`). The submenu Colorants can hide process colorants, for example to show the dots of black alone, and the samples of the other colorants stay the same. The map intensity and the map quality do not apply to the screened view.

### The spread on the paper

The toner of a laser printer covers more of the paper than the samples that it inks. [The proof](#the-page-view) shows the paper on which the target device has printed the dots: those of NotPurplePen, with any depth reduction method, or its own.

![The same part of the map of Lord Hill, magnified: on the left the samples, as the map view shows them, and on the right the paper of the Brother MFC-L9550CDW, as the proof shows it.](Recipes/spread.png)

- **The edges.** Each straight edge of the ink moves outward by the spread of its colorant. The vertical edges have one value and the horizontal edges another one. The values are distances on the paper, in micrometers, so they do not depend on the resolution of the device.
- **The small dots.** The light of the laser is blurred, so a small dot gets less of it than a wide area. A dot of one device pixel covers less than the spread of its edges tells, and its corners are round. Dots near each other make each other larger. A device that blurs much makes a line of one device pixel narrower than its samples, or does not print it at all. The blur is a Gaussian, and its value is the standard deviation.
- **The narrow gaps.** On some printers, a narrow gap across the page closes by more than the spread of its edges: between wide ink, the more the narrower it is. Beside ink that is narrower than a given width, the gap closes by less, and beside a line of one device pixel by the spread only.
- **The colors.** Each place of the paper has the color of the colorants that cover it, at full tone, as a sample has it in the map view. A pixel of the view shows the mean light of the paper that it covers.
- **The values** belong to a printer and its paper, and its device profile has them. The generic laser printer is a profile as the others.

| | Generic laser printer, plain paper | Brother MFC-L9550CDW, MultiCopy 100 g/m² |
| --- | --- | --- |
| Vertical edges (µm) | 10 | C 10, M 11, Y 3, K 6 |
| Horizontal edges (µm) | 10 | C 12, M 14, Y 7, K 10 |
| Blur (µm) | 17, which is 0.4 device pixels | 17 |
| Closing of a gap of the width w (µm) | none | 54 × (1 − w / 254)², beside ink of at least 423 |
| What a dot of one device pixel covers (device pixels) | 1.4 | C 1.5, M 1.7, Y 0.8, K 1.2 |

The values of the Brother come from its prints: the edges are the means of lines and gaps of 1/200 in to 1/75 in, and the blur agrees with its lines and dots.

The values of the generic laser printer are for a printer that is not measured, so they come from several printers:

- **The blur** is the usual one for the resolution of the device. At the half of its peak, the spot of the laser of a printer with 600 samples to an inch is about 40 µm wide, which is a device pixel ([Melnyk 2002](https://www.jstage.jst.go.jp/article/isj/41/4/41_4_408/_pdf/-char/en)). Another printer has a spot of 60 × 80 µm where the light is 1/e² of its peak ([Suhara and others 2014](https://library.imaging.org/admin/apis/public/api/ist/website/downloadArticle/print4fab/30/1/art00064_1)), so its blur is 15 µm across the page and 20 µm down it.
- **The edges** of wide lines move by up to 14 µm on two other printers with 600 samples to an inch (US patents [7,773,898](https://image-ppubs.uspto.gov/dirsearch-public/print/downloadPdf/7773898) and [8,773,718](https://image-ppubs.uspto.gov/dirsearch-public/print/downloadPdf/8773718)), as on the Brother. The tones of an HP LaserJet 4M agree with edges of about 20 µm, in which the light that spreads in the paper has its part ([Baqai and Allebach 2003](https://doi.org/10.1109/tip.2002.806244)). The value of 10 µm is about the middle, and a printer can have 10 µm more or less.
- **The closing of the gaps** is known of the Brother only, so the generic printer has none.

The spread model (`SpreadModel`) calculates from the ink of the samples in a window around a sample which part of the sample a colorant covers. It has the laws of a laser printer and no values of a printer: `ColorantSpread` has the values of a colorant on the paper of a device. With a blur of 42 µm and edges of 13 µm, the model gives also the lines of the printer of US patent 8,773,718 their widths, among them a line of one device pixel that is about half as wide as its samples. The model divides a device pixel into 16 cells across the page and 8 strips down it. The same ink is at many places of a page, so the model keeps what it has calculated for a window. `CoveredPaper` gives the covered cells of a page row by row, and `LightOfPaper` makes the light of the paper from them for the screened view (`ScreenedView.ShowsPaper`). `DevicePaper` has the spread of a device on its paper. The model knows only the printer and the paper. The model-based error diffusion makes its dots with the same model ([The model-based error diffusion](#the-model-based-error-diffusion)). The spread fitting, by which the printer host of the print queue moves the edges in before it prints a TIFF, is not in the proof.

### The own dots of a device

When the printer, or the program that prints a file, makes the dots, NotPurplePen does not get them. [The proof](#the-page-view) then shows dots that NotPurplePen makes with the own screens of the target device, one for each process colorant (`DeviceScreens`). They tell the character of the print, for example how ragged a thin line of a light color is, and not the places of single dots.

| Lines to an inch, and the angle | Generic laser printer | Brother MFC-L9550CDW |
| --- | --- | --- |
| Cyan | 145.5, 76° | 145.5, 76° |
| Magenta | 145.5, 14° | 145.5, 14° |
| Yellow | 150, 0° | 189.7, 71.6° |
| Black | 141.4, 45° | 106.1, 45° |
| How well they are known | guessed | inferred |

- **The Brother.** The screens are those of its PostScript interpreter. The repository `brother-revisited` read them from the firmware and found them in the prints (ticket BR-0024). A page that comes to the printer in another language, for example from a driver, can have others. So the proof tells that they are inferred.
- **The other devices.** The generic laser printer has the usual screens of a color laser printer with 600 samples to an inch, and a device that the user adds has them too.
- **The tones.** The maker of a printer adjusts it to its own screens, so a tone has its color on the paper although the toner spreads. The proof does the same: a tone asks for the part of the paper that gives its color in FOGRA51 (`PaperColorConverter.GetCoverages`), and the dots have the size with which they cover this part after the spread. With each colorant, from the lightest tone to the darkest one, they cover it within 3 % of the paper. The dots of NotPurplePen have no such adjustment, and the proof shows them as they print.
- **The grid.** A laser printer moves the edges of its own dots by less than a device pixel. The proof makes them on a grid of four samples to a device pixel across the page (`DeviceProfile.OwnRasterizer`).
- **The images.** The device makes the dots of an image from its pixels. So the proof of a PNG, JPEG or GIF file changes with the resolution of the image: the edges of a coarse image are steps, and its thin lines break up.
- **The colors in RGB.** A device separates the colors that it gets in RGB into its colorants (`RgbSeparation`). Grey has black alone, and another color has the CMYK value whose color on the paper is the nearest one. The proof separates in this way the images that a map or a course has, and the colors of a presentation in RGB. In the latter, a palette color has its own CMYK value.

The TIFF for a target device, whose dots NotPurplePen makes, does not change with these.

## The recipes

A recipe (`Recipe`) is a named set of choices that makes one output of the event: the course maps, the course data, the control descriptions or the punch cards, for a printer or in files. Its name is a command, for example Export for Plate Printing. The recipes belong to the user, and the courses belong to the event. Each of these prints and exports is a run of a recipe, also when [a command of the File menu](#the-commands-of-the-file-menu) starts it.

### The tools of the toolbar

The tools of the selected recipe are at the right end of the toolbar. In the default view ([The drawing of the map](#the-drawing-of-the-map)), there is only the menu that selects a recipe, and the button Proof is disabled.

- **The button that runs the recipe** has the name of the recipe. Three dots after the name tell that the application asks something before the run. When the recipe has changes that are not saved, or no name yet, the button tells what the recipe does by its connection: Export, Print, or Print or Export while the application asks the connection and the other choices leave both of them. The tip of the button has the name. A press runs the recipe when it has decided everything and nothing prevents the run. If not, the button opens [the questions](#the-run-of-a-recipe) and stays pressed, and the next press hides them. A double click is one press.
- **The menu** opens with the arrow beside the button, and only selects. It has the default view, the preset recipes and the recipes of the user, each with its decisions in short. A recipe with changes has the mark "changed", and a new one "not saved". At the end are Edit and New, and Rename and Delete for a recipe of the user, or Restore Defaults for a preset recipe.
- **Proof** shows what the end product of the recipe will look like for the open course ([The page view](#the-page-view)), in place of the map, and stays pressed while the proof shows. It is disabled for a recipe of course data, which has no pages.

In a narrow window, the other tools of the toolbar lose their texts before these ones, and their tips tell what they are.

![The menu of the recipes.](Recipes/menu.png)

### The recipe panel

Edit and New in the menu open a panel beside the map (`RecipePanel`). The map, or the proof when it shows, keeps its place on the display when the panel opens. It shows each choice at once. The changes are not changes of the event, so they do not come to its file, and Undo does not take them back.

![The recipe panel beside the map, with IOF colors.](Recipes/panel.png)

The choices are the answers to questions. The questions are in nine steps, which are tabs at the left of the panel:

| Step | Main questions | Questions that refine the answers |
| --- | --- | --- |
| Content | the course maps, the course data, the control descriptions or the punch cards | all the courses or the selected ones, and all the controls; what the content has of its own ([The contents and the destinations](#the-contents-and-the-destinations)) |
| Destination | the presentation device: a printer, a printing press, a display or none; the connection: direct, or in a file | the model of the printer; the copies and the pauses of a print job, or the folder, the number and the names of the files |
| Format | the format in which the content goes out, for example PDF, PNG or IOF XML | each setting of the format |
| Medium | paper or a display | – |
| Map Colors | the own numbers of the map, or IOF colors | the shade table of the IOF colors |
| Colorants | RGB, CMYK or spot colors | – |
| Rasterizing | whether the device or NotPurplePen rasterizes | – |
| Depth Reduction | the methods by which NotPurplePen rasterizes | – |
| Page | whether a large print area is cropped to one page or divided into pages; or the paper of the control descriptions and of the punch cards | whether a wide page is turned to portrait, which is the main question of an image |

- **The questions.** A step has one main question or more. Each has a heading, which is a name, for example File Format. The other questions refine the answer to a main question. They are below it, or below the option that they refine: the quality of JPEG is below JPEG, and the folder below File. Choices that belong together are one question, for example what the map has beside the courses. The answers to the main questions limit other steps, and so does the choice between all the courses and the selected ones.
- **The flags.** A button beside each question shows the flag of the question. A lock tells that the recipe has decided the answer, and a question mark tells that the application asks the question at each run. A press changes the flag, and the tip tells what the symbol means. Tab goes to the flags too, Space and Enter change them, and a screen reader tells the question and whether the application asks it. The answer to a question is no change of the recipe, which keeps it as the suggestion of the next run. A change of a flag is a change of the recipe.
- **The flags that follow.** The flag of a question that refines the answer to a main question follows the flag of the main question until the user presses its own button. The symbol of a flag that follows is pale, so a flag of its own stands out. The next press of the main question takes the flags of all the questions that refine its answer along. The flag of another main question stays as it is: the flag of the connection takes those of the files along, and not that of the presentation device.
- **The answers of the event.** A recipe can decide to take all the courses. Single courses belong to the event, so the application always asks them, and it keeps the last selection of each recipe while the event is open. The same applies to a name that the user writes for the file. The user cannot change the flag of such a question, and the tip tells why. The other questions of the step can be decided. The flag that the recipe has is there again when the user takes all the courses, or removes the name.
- **The list of the steps.** The icon of a step has the same symbols: a question mark when the application asks a question of the step, and a lock when the recipe has decided them all. An arrow tells that the other choices leave one answer, so the application does not ask the step. A line tells that the step does not apply, for example the look of course data. Below the name of the step is first what the application asks, for example "Asked: courses", and then the decided answers.
- **The limits.** An answer limits the steps after it, and a decided answer limits also the asked questions before it. A value that the recipe cannot have is in the list, and the user cannot select it. Below it is what it needs. One sentence tells the answers before it, for example "Available when the presentation device is a printer or a printing press and the medium is paper." Each decided answer after it has a sentence of its own, for example "The format is decided: PNG." When there are several ways to the value, the reason tells the nearest one, in which the user changes the fewest answers. Values one below the other with the same reason tell it once. The number of the files is an exception: the format, which is after it, limits it, and it limits no format ([The contents and the destinations](#the-contents-and-the-destinations)).
- **The answers that a choice changes.** When a choice does not go with the answers after it, as few of them as possible change. The content changes only when there is no other way, or when a choice of the presentation device tells whether the courses go out as maps or as data. An answer that refines another one changes before the answer to a main question, and the last steps change before the first ones. When several values are as near, the answer becomes the first of them in the list. A dot marks each step whose answer changed, until the user opens it.
- **The confirmation.** Always Ask for Confirmation below the steps makes the application ask before each run.
- **The map colors.** With IOF colors, or with depth reduction methods of IOF colors, the step tells how many of the palette colors that the symbols of the map use are identified as IOF colors, are own colors, and are not identified, and a button opens [the identification](#the-map-color-identification).
- **The model of the printer.** It is one of the target devices, and it is below the option Printer. Devices opens the settings window, in which the user adds, changes and removes the devices of the user. When the recipe has decided the model, the list of the steps names one that is not the default one. When the user removes the device of a recipe, the recipe gets the default device, and asks the model at the run.
- **The name and the saving.** The field at the top has the name of the recipe. The button below it tells what it does with the name: Save saves the recipe, Save as New makes a new recipe, and Replace gives the choices to the other recipe that has the name. Two recipes cannot have the same name, and no recipe has the name of the default view. Rename gives a recipe of the user without changes the name in the field. Revert Changes takes the changes back, and Restore Defaults makes a preset recipe again as the application has it. The application asks before it deletes a recipe, and before a restoration that removes saved changes.
- **The changes** that are not saved stay until the application closes, also when the user selects another recipe meanwhile.

![The flags of a recipe that has decided its content and asks the courses, and the tip of the flag of single courses.](Recipes/flags.png)

![The questions of all the nine steps, each with its flag.](Recipes/steps.png)

![What CMYK and the spot colors need in a recipe for a display, why a recipe that has decided IOF XML cannot have selected courses, and what IOF XML needs when the user has selected courses.](Recipes/limits.png)

A new recipe asks all its questions. The first answer to a main question decides it and the questions that refine the answer, and the first answer to another question decides that question. A flag that the user has pressed stays. The steps Content, Map Colors, Destination and Format begin with their main questions alone, and the questions that refine an answer come with it. The recipe suggests the settings of the last run of the same content by the same connection in the same format, until the user has answered their question.

The bottom row is the same for all the steps. It tells what the route does: who draws the pages or the images, who rasterizes them, in which colors, and with how many samples to an inch. It also tells what prevents the run, and what is worth knowing before it, for example that a page is too large for the print queue, or that the page crops the print area. Next opens the next step.

### The contents and the destinations

The step Content selects what goes out, and has its choices:

- **Course Maps.** The map with the courses drawn on it, with their variations, in the look of the recipe. The step asks whether the base map and the control descriptions are on the map, and whether the parts of a course with map exchanges are on one map when the event has such a course.
- **Course Data.** The controls and the courses for another program, so there is no presentation device. The steps of the look and the page leave the recipe as soon as the user selects this content, and the map view stays as it was. IOF XML and RouteGadget always have all the courses and all the controls of the event, so they and the selected courses exclude each other, and each tells why.
- **Control Descriptions.** The number of the copies, the kind of the descriptions, and the height of a line.
- **Punch Cards.** The number of the copies and the size of a box. A button opens the dialog of the layout of the cards, which belongs to the event.

![The step Content with the course maps and with the course data, which has no look and no page.](Recipes/content.png)

The step Page asks the paper of the control descriptions and of the punch cards. They have no map, so the steps of the look do not apply to them, and the map view stays as it was.

![The steps Content and Page of a recipe that prints the control descriptions.](Recipes/control-descriptions.png)

The step Destination has two main questions. The first one is the presentation device, on which a person sees the output (`PresentationDevice`):

- **Printer.** Below it is its model, which is one of the target devices ([The settings](#the-settings)). NotPurplePen does not know the model of a printer yet, so it is a question of each recipe that makes maps for a printer. The generic laser printer stands for a model that is not known. The step tells what the model changes: when the printer makes the dots, the model changes only [the proof](#the-page-view), and the print and the files are the same with each model. When NotPurplePen makes the dots, it makes them for the model.
- **Printing Press.** A print shop gets the files.
- **Display.** A web page, a phone or a watch shows the files.
- **No Presentation Device.** Another program, such as OCAD, gets the data of the courses, and NotPurplePen draws nothing. So the steps of the look and the step Page do not apply, and tell it. The control descriptions and the punch cards need a device.

The courses go to a presentation device as maps, and to another program as data. So the choice of the device changes the content between Course Maps and Course Data, unless the recipe asks the device of a content that it has decided.

The second main question is the connection, by which the output goes to the device (`DeviceConnection`):

- **Direct.** Only a printer has a direct connection. On Windows, NotPurplePen selects the printer, and a button changes it. On Linux and macOS, the operating system asks for the printer when the user prints. The printer gets the pixels of the pages ([The raster of the printing](#the-raster-of-the-printing)), and its driver rasterizes them. Below the connection are also the number of the copies of the course maps, and the pauses after each course.
- **File.** Below it are the folder, the number and the names of the files, and at the bottom the whole path of the first file.

![The step Destination with a direct connection to a printer, with files for a printing press, and without a presentation device.](Recipes/destination.png)

The look follows the device: the files for a display have the medium Display, and the others the medium Paper. A direct print can have both. Only a printer gets the dots that NotPurplePen makes, and so the TIFF.

The files go to a path from a base folder (`OutputFolder`). So a recipe can write the files of each event beside that event, or the files of all the events into the same folder.

- **The base folder** is the folder of the event file, that of the map file or another one. An event without a map has the folder of the event in place of that of the map.
- **The path** can begin with `..`, and an empty path is the base folder itself. It goes with the event: with the path `../Print Shop`, the files of each event go to a folder beside its own. The path of another folder is absolute, so it is the same for all the events.
- **The folder picker.** The button beside the path opens the folder picker of the operating system in the base folder, or in the present path of another folder. An absolute path that the user selects or writes becomes one from the base folder (`EventFolders.ChangePath`). When it is on another drive, there is no such path, and the base folder becomes another folder.
- **A change of the base folder.** Between the folders of the event and of the map, the path stays the same. To another folder and from it, the path changes so that the files go where they went. When there is no such path, it becomes empty.
- **Where the files go.** Below the fields is the absolute path of the first file, when nothing prevents the run. The export makes a folder that does not exist, and the panel tells it before the run. A missing path, a path of another folder that is not absolute, and a drive that is not available prevent the run.
- **The flag.** The base folder and the path are one question, so they have one flag. A recipe can ask the folder at each run without the connection.

![The folder of the files: a path from the folder of the event, an absolute path, and the question of the folder at a run.](Recipes/folder.png)

![The folder picker of Linux, in the folder of the event.](Recipes/folder-picker.png)

The courses go into one file for each of them, all into one file, or into one file for each part and variation. The step asks the number of the files whenever courses go into files, and the format tells which of the numbers there are (`PrintRoute.FileDivisions`):

| Format | One for each course | All courses in one | One for each part and variation |
| --- | --- | --- | --- |
| PDF, SVG | yes | yes | yes |
| KML | yes | yes | no |
| PNG, JPEG, GIF, TIFF, OCAD or OpenOrienteering Mapper | yes | no | no |
| IOF XML, GPX, RouteGadget | no | yes | no |

- **What is not available.** A number that the format does not allow is gray in the list, and tells with which formats it is available. When another format changes the number, the step Destination gets a dot. The recipe keeps the number that the user has selected, and has it again when the format allows it.
- **Images and map files** have one drawing of the course. So a course with map exchanges or variations has a file for each part and each variation, unless the parts are on one map.
- **The names.** The step asks the name of one file, or the prefix of the names of several, and shows the files that the export overwrites. The names are the same on each operating system. An underscore replaces each character that Windows does not allow in the name of a file: `\ / : * ? " < > |` and the control characters (`Util.FilterInvalidPathChars`). So a file that NotPurplePen makes on Linux or macOS keeps its name on Windows. The file of a new event follows the same rule.

![The numbers of the files for PNG, which has one course in each file.](Recipes/file-numbers.png)

The step Format selects the form in which the content goes out:

| Content | By a direct connection | Into a file |
| --- | --- | --- |
| Course Maps | the pixels of the pages, which go to the driver | as pages: PDF, SVG; as images: PNG, JPEG, GIF, TIFF |
| Course Data | – | OCAD or OpenOrienteering Mapper, IOF XML, GPX, KML, RouteGadget |
| Control Descriptions, Punch Cards | the pixels of the pages, which go to the driver | PDF |

- **Pages and images.** A page is the paper with the print area on it, and a file has one or more of them. An image is the print area alone, and a file has one.
- **The settings.** The settings of the selected format are below it, for example the resolution of the images, the quality of JPEG and the content of the maps in a PDF file. Each has its flag. When the application asks a setting without the format, as after the command that creates SVG files, the step has only the settings.
- **A direct connection** has a job and not a file, so the heading of its format is Job Format.
- **The course data.** The map files are of the program of the map of the event. IOF XML and RouteGadget take the whole event.

![The step Format while the device rasterizes, and while NotPurplePen does.](Recipes/format.png)

![A recipe that exports course data, with all its steps.](Recipes/course-data.png)

The course maps can have these looks in each format (`PrintRoute.Takes`):

| Format | RGB | CMYK | Spot colors | Rasterized by NotPurplePen |
| --- | --- | --- | --- | --- |
| Pixels to the driver, PNG, JPEG, GIF | yes | yes, as in print, in RGB | yes, as in print, in RGB | no |
| PDF | yes | yes | yes | no |
| SVG | yes | yes, with RGB beside it | not yet | no |
| TIFF | no | no | no | yes |

NotPurplePen can rasterize only what it draws itself. So a map that it rasterizes goes into a file only as a TIFF.

The route is the way of the content out: who draws the pages or the images, and which class prints or writes them. It follows from the content, the connection and the format, so the panel does not ask it.

- **The pages.** Each route follows the look, the choice of the map exchanges and the choices of the page (`CoursePageChoices`). The print area of each course has its paper. An image is the print area itself, so only a direct print, the PDF files and the SVG files crop or divide a large print area. A wide page or image turns a quarter turn clockwise to portrait, and the drawing turns, not the pixels. The pages of a background map that is a PDF file have the size of the map, so they are not divided.
- **The map colors.** A look in IOF colors needs an answer of the user for each palette color that the symbols of the map use ([The map color identification](#the-map-color-identification)). While answers are missing, nothing goes out, and the panel and the page view tell how many are missing. A look without the base map needs no answers (`MapPresentation.NeedsMapColorAnswers`).

### The run of a recipe

When a recipe asks something, or when something prevents its run, the button of the toolbar opens the recipe panel with the questions. The panel then has the button Export or Print, which runs the recipe with the present answers at any time.

![The questions of a recipe with the column of the steps, without the column, and the confirmation.](Recipes/questions.png)

- **The questions.** The panel has only the questions that the application asks, each in its step. The user opens the steps in any order, or one after another with Next. Each question has the last answer, or a suggestion. An answer is no change of the recipe. A question that the user decides with its flag stays in the panel during the run. The questions that the user hides go on in the same step, with the answers, when the user opens them again.
- **All the choices.** Show All Choices opens all the steps, and Show Only Open Choices goes back to the questions. The dots above the link are the steps in small: a full dot is a decided step, and an open one is asked. A step that follows from the others is pale, and one that does not apply is grey. When the user changes a decided answer or a flag, the recipe has changes, and the name with the commands that save it shows above the steps.
- **The column of the steps.** The button at the left of the heading hides the column, so that more of the map shows. The name of the step is then above its choices, with an arrow to the step before it. The user settings remember it (`UserSettings.ShowsRecipeSteps`). When the application asks one step, the panel has no column.
- **The confirmation.** When the recipe asks for a confirmation, it is the last page, and has all the choices. Export and Print open it before they run the recipe.
- **What prevents the run.** Map colors that are not identified, a missing path of the folder, a drive that is not available, and an empty selection of the courses prevent the run. The bottom row tells the reason, and the step of the question that is the cause has a warning sign. That question is in the panel also when the recipe has decided it, and stays there after the user has corrected it.
- **The run.** The application asks before it exports a map with objects that it does not draw, and before it overwrites files. It shows the progress. After the run, the panel closes, and a notice on the map tells for a short time which file the run made, or how many files and into which folder. After an error, the panel tells the reason and stays open. When the recipe asked nothing, the panel opens for the reason, with the question of the connection or of the folder. When the user cancels the run, the panel stays as it was.
- **The memory.** The recipe keeps the answers. The courses and the name of the file stay with the event, until it closes. The user settings keep the settings of the last run on each route, except the number of the copies, for the next new recipe and for the next command of the File menu (`UserSettings.PrintAndExportMemory`).

### The commands of the File menu

A command of the File menu that prints, or that creates files, opens the recipe panel with a recipe of its own for one run (`Recipe.IsForOneRun`). The recipe has the content, the connection and the format of the command, and the look that the map view shows. Its presentation device and the model of its printer are those of the recipe whose look that is. When the connection or the format takes the look only for other devices, the device is the first of these. The panel asks only what the command does not tell: the courses, what the content has of its own, the print job or the files, the settings of the format, and the page. It asks the format for the command Create Image Files, which has several. It suggests the choices of the last run on the route. After the run, and when the user hides the panel, the main window has again the recipe or the default view that was selected before the command.

- **The look.** When the connection or the format of the command cannot have the look of the map view, the recipe has another one, and the panel opens with that question and tells which part of the look prevents the others. The command Create Image Files makes the TIFF when NotPurplePen rasterizes the look, and otherwise the images in the format that the user used last. When the platform has no printing, the commands that print make a PDF file.
- **To keep the choices.** Show All Choices also shows the name and the button that saves, so the user can save the choices of the command as a recipe.
- **Print and Export** does the same as the button of the toolbar: it runs the selected recipe, or opens its questions. In the default view, it begins a new recipe.

![The command that creates SVG files of the courses. It asks the settings of the format, and not the format.](Recipes/command.png)

### The page view

The button Proof shows the proof of the open course in place of the map: a simulation of the end product that the selected recipe makes. The end product is what a person looks at after the run, for example the printed paper. The map view shows what NotPurplePen makes, and the proof shows what comes of it. In the graphic arts, such a view is a soft proof. The proof changes nothing in the prints and the files.

![The proof of a course beside the recipe panel, turned to portrait, with the dots of NotPurplePen.](Recipes/page.png)

- **What it shows.** The proof shows the pages as they go out: cropped or divided, turned when a wide page is turned to portrait, and in the colors of the print or of the file. The presentation device tells what else shows:

| Presentation device | Proof |
| --- | --- |
| Printer, NotPurplePen makes the dots (TIFF) | exactly these dots, with their spread on the paper of the printer |
| Printer, which makes the dots itself (a direct print, PDF, SVG, PNG, JPEG, GIF) | [the own dots of the printer](#the-own-dots-of-a-device), with their spread. The dots of an image come from its pixels, and those of a look in spot colors from the CMYK values of the palette colors. |
| Printing press | flat tones, or the spot colors. The lines of the spot colors print at full tone, and the proof does not show the screens of the areas yet. |
| Display | the image itself |

The sheets of the control descriptions and of the punch cards show as they are.

![The same part of the proofs of one recipe for a printer, for a printing press and for a display.](Recipes/proof-devices.png)

![The same place on the map, on the proof with the own dots of the Brother MFC-L9550CDW, and on the proof with the dots of NotPurplePen.](Recipes/proof-dots.png)

- **The legend** in the corner of the proof names the device and its paper. It tells how well the three parts of the simulation are known: the screen, the spread and the colors. A part is known when NotPurplePen makes it, measured when it was measured from the prints of the device, inferred when it follows from what is known of the device, or guessed when it is usual for a laser printer (`Certainty`). The circle of a part is the fuller, the better the part is known, and that of a guess is empty with a dashed line. The colors are always guessed: they are those of offset paper. The status bar tells the same in short. For an end product that no printer prints, the legend tells why it has no dots. Beside a narrow page, the legend leaves out what the parts are.

![The legend for the own dots of the Brother MFC-L9550CDW, for the dots of NotPurplePen, and for the generic laser printer.](Recipes/proof-legend.png)

- **The same place.** The button changes between the map and the proof so that the same place of the map shows in the middle at the same size, also when the page is turned, when its scale is not that of the map, and after the recipe panel has opened or closed. When a course has several pages, the page that has the place shows. The zoom of the status bar is that of the paper on the proof and that of the map on the map, so its percentage changes with the scale. When the user moves or zooms the proof, the map comes back to the place that the proof showed. If not, the map comes back as it was.
- **The pages** are those of the course or of the variation that is open in the main window. A course has several pages, for example, when it has map exchanges, when all its variations are open, or when its large print area is divided. A bar above the page then has the buttons that go to the other pages, and tells the variation and the part of the course that the page shows. Page Up and Page Down go to the other pages too. When the user opens a part of the course in the main window, the view goes to its page.
- **The kinds of the pages.** A page of a direct print, and that of a PDF or an SVG file, is the paper with the print area on it. The page of an image is the print area without paper around it. The page of an image for a display or for a printing press shows the pixels of the image when the user magnifies it until such a pixel is larger than a pixel of the display. The page of the TIFF is the print area too. When it is magnified until a sample is as large as a pixel of the display, it shows exactly what the spread model calculates from the bits of the TIFF, also when the page is turned.
- **The changes.** The page follows each choice of the recipe, the open course and each change of the event. The application draws the new page in the background, and the old one shows until the new one is ready. So the user can make the next choice at once, and only the last page is drawn to the end. The page keeps its place and its zoom.
- **The zoom.** Fit Page shows the whole page. The user magnifies the page with the wheel of the mouse, and moves it with the left mouse button or with the arrow keys. The middle of the view stays on the page. The zoom of the status bar and that of the View menu are those of the view that shows, the map or the page.
- **The tools.** The user does not edit on the page. When the user selects a tool that works on the map, for example the one that adds a control, the map comes back. The commands Entire Course and Entire Map of the View menu show the map too.
- **What prevents the pages.** When the pages cannot be drawn, for example because palette colors of the map are not identified as IOF colors, the view tells the reason in their place. What prevents only the files, as a missing path of their folder, does not prevent the pages.

![The same part of the proofs of three images, magnified: an image of 100 pixels to an inch for a display, one of 100 pixels to an inch on the paper of the Brother MFC-L9550CDW, which makes the dots itself, and one of 600 pixels to an inch on the same paper.](Previews/magnified.png)

The page view (`PageView`, `PageViewModel`) shows the preview of the request that the recipe makes. `ProofDescription` tells what the legend and the status bar have. The main window makes the preview again when the recipe, the open course, the event or the map has changed (`MainWindowViewModel_Page.cs`). While the page shows, the map is not drawn (`CachedDrawing.IsShown`).

`PrintAndExportRunner.CreatePreview` gives the preview of a request (`RequestPreview`), or the error that prevents it. A page of a preview (`PreviewPage`) has the size of the page and names its course and the part of the course, and a view gives it the area to draw, the size of the pixels of the view and a cancellation. A page of a course draws the map display that has the course (`MapPreviewPage`, `ImagePreviewPage`), with the drawing of its proof (`PresentationDrawing.OfProof`), and tells where the map is on the page (`PlaceOfMap`). A page of the control descriptions or of the punch cards plays back its recording (`RecordedPrintPage`).

### The preset recipes

There are three preset recipes: Export for Plate Printing, Export in Process Tones, and Export Screened. They have decided the look, which [the drawing of the map](#the-drawing-of-the-map) lists, and ask the questions of the other steps. The first one has also decided that its device is a printing press, and the two others suggest a printer. They suggest the course maps into a file, the first two as PDF and the third as TIFF. The user can change a preset recipe and restore it, but not rename or delete it.

### The recipes in the code

The classes of the core are in `src/PurplePenCore/PrintAndExport/`:

- **`Recipe`** has the look (`MapPresentation`), the content, the presentation device, the connection, the format, the settings of the routes, and which questions the application asks (`AskedQuestions`). It has nothing of an event, so `Recipe.CreateRequest` makes its request for the courses that it gets. While the recipe is selected, it also tells which of its questions have an answer of the open event (`QuestionsOfEvent`), and with that whether the user has selected its courses (`CourseRange`).
- **`RecipeQuestion`** lists the questions in the order in which the user sees them. Each setting of a content and of a route belongs to one question, by the name of the setting, and the code that copies or compares the answer to a question finds its settings with that.
- **`Recipes`** keeps the recipes of the user in the user settings file (`UserSettings.Recipes`). The application reads each by itself, and one that it cannot read stays in the file as it is. A recipe that does not tell its questions, its device or its connection, from an earlier version, is one of these.
- **`RecipeSteps`** has the questions of each step (`RecipeStep`), which of them concern a recipe, and what the application does with each (`RecipeQuestionState`). The questions of a step are in one group or in several (`RecipeSteps.GroupOf`), and the first one of a group that concerns the recipe is a main question. The class also has the limits: it holds the combinations of the answers that the presentations and the routes allow (`MapPresentation.IsPossible`, `PrintRoute.Takes`, `PrintRoute.TakesSelectedCourses`). After a choice, it moves the recipe to the nearest combination that has the choice (`RecipeSteps.Choose`). For a value that a recipe cannot have, it tells how the nearest combination that has the value differs from the recipe (`RecipeQuestionValue.Conditions`), and `RecipeNames.OfObstacle` of the view models puts these conditions into sentences.
- **`PrintRoute`** is the way of a content out by a connection in a format (`PrintContent`, `DeviceConnection`, `PrintFormat`): the class that prints or exports, the settings that it takes, the presentation devices and the looks that go with it (`Takes`), and the numbers of the files (`FileDivisions`). There is one for each content in each of its formats, and `PrintAndExportRunner.FindRoutes` gives those of a content.
- **`RecipeSelection`** is the selected recipe with its changes, the recipe of a command of the File menu, or the default view. The map view, the page view, the toolbar and the panel read it.
- **`PrintAndExportRequest`** is what a run makes. It has the content, the presentation device, the connection, the format, the courses, the presentation and the settings.
- **`PrintAndExportRunner`** checks a request, tells the question of each obstacle (`PrintAndExportFinding.Question`), and runs the request with the classes that print and export. It shows nothing to the user, and an error comes back in the result, so it also works without the panel.

`RecipePanelViewModel` has the selection and the steps of the panel, the questions and the run. Each question has a view model with its flag (`RecipeQuestionViewModel`), and a view that puts the heading and the flag around the choices (`RecipeQuestionView`). The steps Destination, Format and Page have parts (`PrintAndExportTabViewModel`), which show the choices that the route takes. Each value that the user can select is an option (`PrintAndExportOption`), with what it does or why the recipe cannot have it. A part that refines an option is below it while the option is selected (`PrintAndExportOption.ShownPart`): the model of the printer (`TargetDeviceTabViewModel`), the print job (`PrintJobTabViewModel`), the files (`ExportFilesTabViewModel`) and the settings of the formats (`FormatSettingsTabViewModel`). `PrintAndExportEventChoices` has the courses and the names of the files, which belong to the open event, and tells the questions that they answer.

## The print and export dialog

The recipes replaced the dialog that printed and exported. Its choices are the steps of [the recipe panel](#the-recipe-panel), and [the commands of the File menu](#the-commands-of-the-file-menu) open the panel. [The page view](#the-page-view) replaced its preview window.

### The presets

The recipes replaced the presets too. A recipe makes one output, so several recipes do the work of a preset that had several outputs, each with its own look. The application does not read the presets and the presentations that the user saved with an earlier version, and leaves them out when it writes the user settings file.

## The raster of the printing

NotPurplePen draws each page that goes to the printer into a raster, with Skia and as the map view draws the presentation (`PageRasterizer`). The route is the same on each platform, and the platform only carries the rasters to its printing system.

- **The resolution** is that of the printer, divided by the smallest whole number that brings it to at most 720 dpi, so each pixel covers a whole number of printer dots. When the resolution of the printer is not known, it is 600 dpi.
- **The colors** are those of the presentation, in RGB, because the driver of a printer takes only RGB: a presentation on paper has the colors of the paper, and one on a display those of the display. The control descriptions and the punch cards have the colors of the paper ([The colors of the paper and of the display](#the-colors-of-the-paper-and-of-the-display)).
- **The transport.** On Windows, GDI takes the rasters. On Linux and macOS, a PDF carries them: the only content of each page is its raster, as one image (`RasterPdfPrintTarget`). The print portal of the desktop (XDG) takes the PDF on Linux, and PDFKit takes it on macOS. Both ask for the printer after they get the PDF, so its rasters have 600 dpi.
- **The paper.** On Linux and macOS, the print dialog of the operating system starts with the paper and the orientation of the first page, so the map prints at its scale. On Linux, this is so when the page has a standard paper size, and on macOS, when the printer has the paper. In the other cases, the dialog starts with its default paper. When the user selects another paper on Linux, the printing system can scale the page to it.
- **The progress.** While NotPurplePen makes the PDF, a window shows the page that it draws, and the user can cancel the printing. On Windows, the window of the operating system does this.

## The PDF export

A recipe of the course maps in the format PDF writes the courses into PDF files, and the command Courses in the submenu Create PDFs of [the File menu](#the-commands-of-the-file-menu) does the same. The export writes the palette stack of the map and the courses, as the presentation that the map view shows:

- **The palette colors.** Each palette color is one transparency group in the order of the palette stack. The page paints it once, with its opacity and with the blend mode that the overprint effect of the event gives it. So the overlaps of the objects of one color do not get darker, and each choice of the overprint effect works. With the choice "By the blend mode of each color", a color that is marked "overprint" leaves the process colors that it does not have, as in the PDF files of OCAD.
- **The colors.** A file of a presentation in CMYK has the CMYK values as they are. One in spot colors has the spot colors of the map as spot colors of the file, and the CMYK value of a palette color that has none. One in RGB has the colors of its medium, the paper or the display. The output intent names the condition of the colors ([The colors of the paper and of the display](#the-colors-of-the-paper-and-of-the-display)).
- **The patterns.** The hatchings and the regular area patterns are pattern fills, which stay sharp at each magnification. The parts of a point symbol are in the file once, and so is a map that several pages show.
- **The content of the maps.** The file carries the content of the maps that it draws, as the SVG files do, and what is drawn refers to it ([PaletteStack/VectorFiles.md](PaletteStack/VectorFiles.md)). A check box in the step Format leaves the content out.

A background map that is a PDF file is copied into the file, below the courses, and turns with a page that is turned.

The printing of the courses to a PDF file (`PdfPrintTarget`) has the presentation of its settings too. No route uses it yet.

## The SVG export

A recipe of the course maps in the format SVG writes the courses as SVG files, and the command Create SVG Files of [the File menu](#the-commands-of-the-file-menu) does the same. The files have the presentation that the map view shows. A file of a presentation in CMYK has the CMYK values with the profile of FOGRA51, and beside each value the color of the paper in sRGB, which the browsers show. One in RGB has the colors of its medium, the paper or the display ([The colors of the paper and of the display](#the-colors-of-the-paper-and-of-the-display)). The export does not take a presentation in spot colors yet. [SvgExportDesign.md](SvgExportDesign.md) gives its design.

## The image export

The image export draws the presentation that the map view shows into an image in RGB, as the map view draws it ([The drawing of the map](#the-drawing-of-the-map)). The command Create Image Files of [the File menu](#the-commands-of-the-file-menu) makes images in the format PNG, JPEG or GIF, or the TIFF when NotPurplePen rasterizes the presentation. The export has a format and two settings that upstream does not have:

- **TIFF.** The format TIFF, 1 bit: a TIFF of the colorant separations of the process colorants C, M, Y and K, 1 bit to a sample, with the samples that the target device gets ([The screened view](#the-screened-view)). The target device gives the resolution, so the recipe has no other resolution for the TIFF. Each colorant has a plane of its own (PlanarConfiguration 2), in strips of 64 rows compressed with Deflate, and the plane of a colorant that the device does not have is empty. The print queue of orienteering-tools, whose printer host fits the edges of the TIFF to the spread of the toner and prints it, takes 1200 × 600 samples to an inch and at most 9984 × 9472 samples. The recipe panel tells when the print queue does not take the TIFF, and tells to turn the page where the turn would make it fit. The user can export the TIFF also then. The export draws the colorant separations as laser printing prints, with only the process colorants: each palette color is its ink of laser printing, the process colorants of its CMYK value, so a palette color of spot colorants takes part with its CMYK value. The export draws the page on the four-color route: supersampled and without antialiasing, with subsamples that are squares of 1/2400 in, for example 2 × 4 to a sample of 1200 × 600 to an inch. It draws the page in tiles, which are at the same places of the page also when the screened view draws a part of it, so the two have the same samples. The drawing gives the colorant separations of the subsamples and a context layer, the topmost palette color of each subsample and its topmost use, to the composite depth reduction function, which reduces each sample once with the method of the topmost use in its subsamples ([The depth reduction methods](#the-depth-reduction-methods)). The methods are those of the presentation. A threshold method compares the mean share of each colorant in the subsamples with its threshold, and the model-based error diffusion takes the shares of the samples of a tile together. A use has the method of the IOF color that the palette color is, and without one the method of the use. A use without a method uses the methods of the process colorants, and a process colorant without a method the default: a clustered-dot screen of round dots, C at 18.4°, M at 71.6°, Y at 0° and K at 45°, with 95 to 106 lines to an inch. A bitmap of the map gives C, M and Y as the complements of its red, green and blue, and no K, and its samples have the methods of the process colorants.
- **Image quality.** The compression quality of a JPEG file, from 1 to 100. The default is 80. PNG, GIF and TIFF have no quality, so the step Format does not show the setting for them.
- **The name of the NotPurplePen file.** A check box below the file name prefix, in the step Destination. When it is on, the prefix is the name of the event file without its extension, and " - " comes between it and the name of the course, as in `2026-12-05 Iltarasti - A-rata.tif`. The print queue groups its files by the words of their names, split at spaces, and " - " keeps the name of the course apart from the last word of the prefix.

When the export turns a wide page to portrait, the world file follows the turn.

[The page view](#the-page-view) shows the page of an image and that of a TIFF with the geometry of the file (`ExportBitmap.CreateMapToBitmap`), so its pixels are at the places of the pixels of the file. The proof of a TIFF, and that of an image that a printer prints, shows the paper, and not the pixels of the file.

## Publish courses

There is no command that publishes the courses, because the print queue of orienteering-tools makes it unnecessary. Two recipes of the user make the files that the command made: an image of each course in the look of Plate Printing, and a PDF file of each course in that of Process Tones. Their folder can be one beside that of the event file, for example with the path `../Print/System` ([The contents and the destinations](#the-contents-and-the-destinations)).

## The control descriptions

- **Text macros.** A title line, a secondary title line and a text line expand the text macros, as the other texts of a course do. The secondary title expands before it splits at its vertical bars, so a macro that expands to a vertical bar starts a new line.
- **Split descriptions.** The command Split in the Item menu cuts a description above the selected control or leg. Each piece has its own place and its own number of columns, and the user moves each piece apart from the others. When the user sizes a piece, all the pieces get the same cell size. To delete a cutting line joins the piece below it to the piece above it. The event file keeps the pieces, and it keeps a description in one piece and one column as upstream keeps it.

## The map color identification

The command Map Color Identification in the Event menu asks which color of the IOF each palette color of the map is. An answer tells which color it is, and not how it is printed. A presentation whose map colors are IOF colors shows it in the shade of its shade table ([The shades of the IOF colors](#the-shades-of-the-iof-colors)), and one that gives a depth reduction method to the IOF color makes its dots with the method ([The depth reduction methods](#the-depth-reduction-methods)). The other presentations do not change with it. The content of the maps in an SVG file or a PDF file has the answers too. The command is not available when the background map is an image or a PDF file, because they have no palette colors.

The dialog has a row for each palette color that a symbol definition of the map draws, from the top of the palette to the bottom. The palette colors of the templates that are maps have rows too, and palette colors with the same name and OCAD id have one row. A row shows the palette color, its name, the numbers of the symbols that it draws, the answer, and whether the answer is confirmed or only suggested.

![The dialog on a sprint map. The user has confirmed some of the suggestions, made a blue an own color, and given the percentages of a black. An orange has no suggestion.](MapColorIdentification/dialog.png)

- **The answer** is an IOF color, or an own color, which is no IOF color, for example a color of a logo. The user can give an own color its shade as an RGB value, for example from the guide of the logo. The list has the 25 IOF colors that the symbols of the present map specifications of the IOF use. For another percentage or mixture, the user gives the percentages of the nine base colors of the IOF. Several palette colors can be the same IOF color.
- **The suggestion** comes from the first of these that gives one:
  - the last answer that the user confirmed for a palette color with the same name and OCAD id in another palette;
  - the symbols: the IOF color that most of the symbols of the palette color have, in the map specification of the IOF, for what the palette color draws in them: points, lines or areas. The specification is the one that fits the symbols of the map best, and the map standard of the event decides between those that fit equally. When the symbols give several colors equally, the name of the palette color decides. When the name tells a color that an earlier edition of the specification gave to a symbol, for example black 30 % for bare rock, this color counts too;
  - the name of the palette color, which can be in English or in Finnish and can have a PMS number.
- **To confirm.** Confirm Suggestions confirms all the suggestions, and the check box of a row confirms the suggestion of that row. An answer that the user selects is confirmed. OK saves the confirmed answers as one change that can be undone. It does not save a suggestion that is not confirmed.
- **The event file** keeps the answers in the element `map-color-identification`, by the names and OCAD ids of the palette colors. So they go with the event to another computer, and upstream skips the element.
- **The memory.** The answers are also in the file `MapColorIdentifications.json` beside the user settings file. When a map of an event has the same palette as a map that the user identified before, which is the same names, OCAD ids and color values, the event gets its answers confirmed as the map is opened, and the next save of the event writes them into the event file. The answers that the event has already stay. When the palette is not the same, the answers of the memory are suggestions.
- **The colors of NotPurplePen** are not in the dialog. The purple of the courses is purple 100 %, also when it comes from the map, the black of the control descriptions is black 100 %, and the white of the white-outs is white. A color that the user gives to an object as a CMYK value is an own color.

## The course appearance

- **Overprinted custom color.** The color chooser of a custom color has the check box Overprint. The palette color that the course map gets for an overprinted custom color is overprinted. The event file keeps the flag only when it is set.

## The settings

The command Settings opens the settings window. On Windows and Linux, the command is in the File menu, above Program Language, and its shortcut is Ctrl+,. On macOS, the command is in the application menu, below About, and its shortcut is Cmd+,. There it also opens the window when the welcome screen shows. The window shows its sections one below the other.

The first section is New Events:

- **The language of the textual control descriptions** that a new event gets, from the languages of the description symbols. When the user settings have no language, the window shows the language of the user interface, or English if the symbols do not have that language. Then the window writes the language only if the user selects another one.
- **The map standard** and **the description standard** that the New Event wizard selects first.

The second section is Target Device. It has the devices that print the maps, for which NotPurplePen can also rasterize ([The screened view](#the-screened-view)). It does not select the model of the printer of a recipe, which the recipe has in its step Destination ([The recipe panel](#the-recipe-panel)).

![The section Target Device with a device that the user has added.](Recipes/devices.png)

- **The devices.** The first two are those of the application, the generic laser printer and the Brother MFC-L9550CDW, which the user cannot change. New adds a device with the resolution and the colorants of the one that shows, and Remove removes the one that shows. A device that the user adds has the own screens of the generic laser printer ([The own dots of a device](#the-own-dots-of-a-device)).
- **The name** and **the resolution** of a device that the user added. The resolution is in samples to an inch, across and down.
- **The spread** of the device on its paper ([The spread on the paper](#the-spread-on-the-paper)). A check box tells that the spread of the printer is measured. The user then gives the name of the paper, and for each colorant how far its vertical and its horizontal edges move, from 0 to 100 µm. Without the check, the device has the values of the generic laser printer on plain paper. The blur is the usual one for the resolution. The file of a device can have another blur, and the closing of the narrow gaps, for each colorant (`blur` and `gapClosing` in its `spread`), and the settings window keeps them.

OK writes the values into the user settings file, `NotPurplePen/NotPurplePenSettings.json` in the application data folder of the user. It writes the device profile of each device that the user added or changed into a JSON file of its own, in the folder `DeviceProfiles` beside the user settings file, and deletes the file of a device that the user removed. The file also names the process colorants of the device, which the window does not change, and has the paper only when the spread is measured. The window leaves out a file that holds no device profile. Cancel does not change the files. After OK, the recipes and the map view follow the changes of the devices. The New Event wizard keeps the standards that the user selects in it, and the dialog Customize Description Text and the change of the program language can set the language of the descriptions for new events, so they change the same settings as the window.

## The starts and the errors

NotPurplePen sends nothing about its starts or its errors. Upstream sends both to its own server.

When an error occurs, the crash dialog opens. View Error Details shows the version of the application, the operating system, the runtime and the text of the error, and Copy to Clipboard copies them. Continue Working undoes the command that did not complete and goes on. Restart starts the application again and restores the unsaved work. When the application cannot go on after the error, the dialog does not have Continue Working.

An error that gets no dialog goes to the standard error output, for example an error before the first window opens, an error that a background task leaves unread, and each error after ten dialogs.

## The copyrights

The About window shows the copyright of Purple Pen and the copyright of NotPurplePen. The changes and the additions of NotPurplePen have no license, so the window has no button for one.

The license of Purple Pen asks that its copyright notice, its conditions and its disclaimer go with the source code and with each copy of the program. They are in the file `PurplePen-NOTICE.txt`, which is in the root of the repository and in each package: on Windows in the installation folder, on Linux in `/opt/notpurplepen`, and on macOS in `Contents/MonoBundle` of the application. A package without the file does not build. On Linux, the copyright file of the package has the same text.
