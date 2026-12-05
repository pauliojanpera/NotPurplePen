## General description
The SVG loop runs on Linux. Since ticket 038, Linux finds the templates and the image objects that a map made on
Windows names with Windows paths, and the loop draws them. The merge of ticket 038 recorded the references of nine
cases. Three differences stayed, and this branch resolves them: a reference that moves too, a known difference that
@Pauli judged insignificant, and a document that WebKit draws otherwise for a reason that the browser check knows.

## Changes in detail
* `RenderingComparisonTests.KnownDifferences` holds `template2` with the reason `ShearedPhotoResampling` and 6 pixels:
  Chromium resamples the photo `Water lilies.jpg`, which `template2.ocd` draws sheared and scaled unevenly, otherwise
  than the reference at a few pixels of its fine detail. The comments of the table now say that it holds any case,
  not only cases of the union form.
* `BrowserComparisonTests.SetApart` sets WebKit's image of `RobotoTest` apart with the reason `WebKitFineTiles` and
  136 pixels: the template `SampleMap.ocd` draws three ponds with the pattern of the palette color Blue, lines 0.1 mm
  wide in a tile 0.3 mm across, which WebKit shades darker than Chromium.
* The reference of `recursivetempl` moves: `recursivetempl2.ocd` names `recursivetempl.ocd` with a Windows path, so
  the recursion of the templates now goes to the depth limit on Linux, as on Windows. The new reference comes from the
  loop run 47536207646.

## Issue ticket number
[040-svg-loop-differences-of-templates-found-on-linux](../tickets/040-svg-loop-differences-of-templates-found-on-linux.md)

## Missing functionality
* None.

## Changes to be logged
Ei käyttäjälle näkyviä muutoksia.
