# The features of NotPurplePen

NotPurplePen is a fork of Purple Pen ([Introduction.md](Introduction.md)). This document tells the features that the
fork adds to upstream, as the Avalonia application, AvPurplePen, shows them. A feature that only the WinForms
application has does not reach a user, so this document does not tell it.

## The drawing of the map

The fork draws the map and the courses from one palette stack: the palette colors of the maps in palette order, each
with its inks, its opacity and its blend mode. [PaletteStack/Specification.md](PaletteStack/Specification.md) gives
the architecture.

## The SVG export

The command Create SVG Files in the File menu writes each course as an SVG file.
[SvgExportDesign.md](SvgExportDesign.md) gives its design.

## The image export

The dialog of the command Create Image Files in the File menu has two settings that upstream does not have:

- **Image quality.** The compression quality of a JPEG file, from 1 to 100. The default is 80. PNG and GIF have no
  quality, so the setting is disabled for them.
- **Auto rotate.** When it is on, an image that is wider than it is tall turns a quarter turn clockwise, to portrait.
  The drawing turns, not the pixels, and the world file follows the turn. The default is off.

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
