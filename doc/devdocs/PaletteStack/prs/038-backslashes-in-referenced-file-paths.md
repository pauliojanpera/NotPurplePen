## General description
A map file made on Windows names its templates and its image objects with Windows paths, for example
`C:\Users\Peter\Documents\Programs\MapModel\src\TestFiles\rendering\t2.ocd`. When the file is not at that path,
`Skia_FileLoader.SearchForFile` looks for it beside the map by its file name. `Path.GetFileName` separates the folders
only at the separators of the platform, so on Linux and macOS the file name of a Windows path is the whole path, and
the file is not found. The templates and the image objects of such a map are then not drawn on Linux and macOS. The
search now tries such a path again with its backslashes as slashes, as `IOS_FileLoader.SearchForFileAnySlash` does.

## Changes in detail
* `Skia_FileLoader.SearchForFile` searches a path that is not found and that holds backslashes again, with its
  backslashes as slashes. The path as it is comes first. On Windows, both characters separate the folders already, so
  the result does not change there.
* `BitmapTests.SkiaFileLoaderFindsFileNamedWithWindowsPathInBasePath` searches for `t2.ocd` by the Windows path that
  `template.ocd` holds, and by the path that `OcadImport` makes of it.
* `BitmapTests.SkiaFileLoaderFindsTemplatesOfMapMadeOnWindows` lists the files of the templates of `template.ocd`,
  which names `t2.ocd`, `t1.ocd` and `Winter.jpg` in turn with Windows paths.
* No baseline moves. On Linux, the renderings of the template tests, of `LayoutBitmapObjects` and of `Roboto` now
  hold the templates and the image objects that the Windows baselines hold.

## Issue ticket number
[038-backslashes-in-referenced-file-paths](../tickets/038-backslashes-in-referenced-file-paths.md)

## Missing functionality
* None.

## Changes to be logged
Linuxilla ja macOS:llä Purple Pen löytää kartan vierestä pohjakartat ja kuvat, jotka Windowsilla tehty kartta nimeää
Windows-poluilla, ja piirtää ne.
