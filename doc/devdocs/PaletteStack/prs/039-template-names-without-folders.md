## General description
`Map.LoadVisibleTemplates` labeled each template with `System.IO.Path.GetFileName` of its path, which separates the
folders only at the separators of the platform. On Linux and macOS, a template that a map made on Windows names with
a Windows path got the whole path as its label, folders and all. The palette stack gives the label to a target that
keeps the structure of what it draws, and the SVG export writes it into the `npp:map` record of the template, while
the `npp:template` record of the same template holds the name without the folders. The label is now the name of the
file without its folders on all platforms, as the records give it.

## Changes in detail
* `Map.LoadVisibleTemplates` labels a template with `Util.FileNameWithoutFolder` of its path.
* `FileNameWithoutFolder` moves from `MapContentWriter` to `Util`, and gives null for null, as
  `MapContentWriter.WriteTemplate` allows a template without a path. `MapContentWriter` and the comparison of the
  round trip of the content (`MapContentComparison`) use it there.
* `PaletteStackOrderTests.TemplatesAreLabeledWithTheNamesOfTheirFilesWithoutTheirFolders` labels templates that are
  named with Windows and Unix paths. On Linux, it fails without the change.
* The drawing does not change, and no baseline moves. On Windows, the labels do not change, as `Path.GetFileName`
  separates the folders at both characters there.

## Issue ticket number
[039-template-names-without-folders](../tickets/039-template-names-without-folders.md)

## Missing functionality
* None.

## Changes to be logged
Linuxilla ja macOS:llä viety SVG nimeää Windows-polulla nimetyn pohjakartan tiedoston nimellä ilman kansioita, kuten
Windowsilla.
