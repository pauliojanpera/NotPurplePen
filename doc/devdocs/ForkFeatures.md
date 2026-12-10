# The features of NotPurplePen

NotPurplePen is a fork of Purple Pen ([Introduction.md](Introduction.md)). This document tells the features that the
fork adds to upstream, as the Avalonia application, AvPurplePen, shows them. A feature that only the WinForms
application has does not reach a user, so this document does not tell it.

## The drawing of the map

The fork draws the map and the courses from one palette stack: the palette colors of the maps in palette order, each
with its inks, its opacity and its blend mode. [PaletteStack/Specification.md](PaletteStack/Specification.md) gives
the architecture.

The View menu has two rendering modes, which draw from the same palette stack:

- **Inks.** The default. The palette colors split into their inks, and each ink composites in its own ink separation,
  as the inks overprint in print. The process inks of a pixel are converted together, as one CMYK color, so a palette
  color of the process inks looks the same in the two modes. Each spot ink is tinted with its CMYK appearance and
  multiplied into the image. Below Inks, the menu has a check box for each ink: the process inks and the spot inks of
  the palette stack. An ink that is not checked is not shown. A palette color with the knockout of a Mapper map erases
  the inks below it that it has no share of.
- **Palette Color Order.** Each palette color composites as one color, in palette order, as upstream draws.

A background map that is an image, the templates that are images, and the image and layout layers of a map cover the
inks below them. The colors of the courses that do not overprint erase the inks below them, as they cover the map in the
palette color order: the white of the descriptions and of the white-outs, the black of the descriptions, and the purple
when the course appearance does not blend it. When the purple of the courses comes from the map, the purple of the
courses and the lower purple have the inks of the map purple, so they are the same ink as the map purple. The printing,
its print preview and the image export draw by inks, with all the inks. The PDF export and its preview, and the SVG
export, draw in the palette color order. On Linux and macOS, the printing prints a PDF, so it draws in the palette color
order.

## The SVG export

The command Create SVG Files in the File menu writes each course as an SVG file.
[SvgExportDesign.md](SvgExportDesign.md) gives its design.

## The image export

The image export draws by inks, with all the inks ([The drawing of the map](#the-drawing-of-the-map)). The dialog of
the command Create Image Files in the File menu has a format and three settings that upstream does not have:

- **TIFF.** A TIFF of the ink separations of the process inks C, M, Y and K, 1 bit to a sample at 1200 × 600 samples to
  an inch, for the print queue of orienteering-tools, whose printer host prints it as it is. Each ink has a plane of
  its own (PlanarConfiguration 2), in strips of 64 rows compressed with Deflate. The resolution and the color model are
  disabled for it. The export draws the ink separations in the rendering mode Inks with only the process inks: each
  palette color is the process inks of its CMYK value, so a spot ink takes part with the CMYK value of its palette
  color. The export draws the page twice: the separations of C, M and Y go into the red, green and blue of a drawing as
  their complements, and the separation of K into another drawing. A bitmap of the map gives C, M and Y as the
  complements of its red, green and blue, and no K. Each ink is then reduced to 1
  bit with a clustered-dot screen of round dots: C at 18.4°, M at 71.6°, Y at 0° and K at 45°, with 95 to 106 lines to
  an inch. The print queue takes at most 9984 × 9472 samples, so the export refuses a larger page, and names Auto
  rotate where the turn would make the page fit.
- **Image quality.** The compression quality of a JPEG file, from 1 to 100. The default is 80. PNG, GIF and TIFF have no
  quality, so the setting is disabled for them.
- **Auto rotate.** When it is on, an image that is wider than it is tall turns a quarter turn clockwise, to portrait.
  The drawing turns, not the pixels, and the world file follows the turn. The default is off.
- **The name of the NotPurplePen file.** A check box beside the file name prefix. When it is on, the prefix is the name
  of the event file without its extension, and " - " comes between it and the name of the course, as in
  `2026-12-05 Iltarasti - A-rata.tif`. The print queue groups its files by the words of their names, split at spaces,
  and " - " keeps the name of the course apart from the last word of the prefix.

## Publish courses

The command Publish courses, in the File menu and on the toolbar, writes the courses that the user selects:

- a JPEG file of each course, at 600 dpi and in RGB, in the target folder;
- a PDF file of each course, in CMYK, in a subfolder of the target folder. The name of the subfolder is the name of
  the event file, without its extension and without a suffix " (...)".

The target folder is `../Print/System` at first, and `../Tulostus/Järjestelmä` in Finnish. A relative target folder
is relative to the folder of the event file, to the folder of the map file, or to the working folder, as the user
selects. The application keeps the target folder that the user selected. The button Advanced also gives the image
quality, 95 at first, and auto rotate, on at first. Before the dialog writes the files, it shows the files that it
would overwrite.

## The control descriptions

- **Text macros.** A title line, a secondary title line and a text line expand the text macros, as the other texts of
  a course do. The secondary title expands before it splits at its vertical bars, so a macro that expands to a
  vertical bar starts a new line.
- **Split descriptions.** The command Split in the Item menu cuts a description above the selected control or leg.
  Each piece has its own place and its own number of columns, and the user moves each piece apart from the others.
  When the user sizes a piece, all the pieces get the same cell size. To delete a cutting line joins the piece below
  it to the piece above it. The event file keeps the pieces, and it keeps a description in one piece and one column
  as upstream keeps it.

## The course appearance

- **Overprinted custom color.** The color chooser of a custom color has the check box Overprint. The palette color
  that the course map gets for an overprinted custom color is overprinted. The event file keeps the flag only when it
  is set.

## The settings

The command Settings opens the settings window. On Windows and Linux, the command is in the File menu, above Program
Language, and its shortcut is Ctrl+,. On macOS, the command is in the application menu, below About, and its shortcut
is Cmd+,. There it also opens the window when the welcome screen shows. The window shows its sections one below the
other. The first section is New Events:

- **The language of the textual control descriptions** that a new event gets, from the languages of the description
  symbols. When the user settings have no language, the window shows the language of the user interface, or English
  if the symbols do not have that language. Then the window writes the language only if the user selects another one.
- **The map standard** and **the description standard** that the New Event wizard selects first.

OK writes the values into the user settings file, `NotPurplePen/NotPurplePenSettings.json` in the application data
folder of the user. Cancel does not change the file. The New Event wizard keeps the standards that the user selects in
it, and the dialog Customize Description Text and the change of the program language can set the language of the
descriptions for new events, so they change the same settings as the window.
