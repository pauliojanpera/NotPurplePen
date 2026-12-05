## General description
The branch finishes the union form of the SVG export of ticket 032. It compares the union form in Chromium with the
reference images of the base form, as the Skia encoding draws the two alike, and translates the text of the setting of
the union form into the translated languages. The comparison showed the union leaving out short stroked paths, which
the union now takes, and a path operation of Skia leaving out a whole contour of an operand, which the check of the
path operations now refuses. The branch is rooted at `dev` (e92943d7e).

## Changes in detail
* 23b5cdce2 writes each case of a map area and of the pattern fills also in the union form (`<name>_union`,
  `ComparisonCase.UnionForm`), from a map that makes its unions with the geometric conversions of Skia, and compares
  Chromium's image of it with the reference image of its case in the base form (`ComparisonCase.ReferenceName`). The
  geometry check and the browser check stay with the base form.
* 68b51039c translates `CreateSvgCourses_checkBoxUnionForm_Text` into the other 24 translated languages and en-GB, with
  the term of transparency flattening that the graphics software of each language uses.
* 027b29a13 checks that the result of a path operation fills beside each contour of each operand: a point on each side
  of the middle of the longest line or curve of the contour, however short (`Skia_PathGeometry.ContoursHold`). The union
  of three dots and a short cliff of LordHill.ocd left out a dot without it.
* c651a9484 takes every stroked path into the union: the limit of 0.5 mm (`PaletteCutter.ShortestStrokedPath`) left out
  the cross lines of fences, the shortest dashes and the ticks of contour lines. `UnionOfTheBlackOfLordHillIsRight`
  checks the black of LordHill.ocd.
* 0db286475 compares the cases in the union form within `PixelTolerance.UnionForm`, with the edge levels of text, as
  Chromium anti-aliases the edges of the clip path of a union where Skia anti-aliases each shape on its own.
* 34294411c sets apart ten cases of the union form as known differences (`RenderingComparisonTests.KnownDifferences`),
  as the browser check sets its documents apart: lines 0.01 mm wide, 0.03 mm in frametext2, a fifth of a pixel wide or
  less in the images, which Chromium covers more faintly in the clip path than Skia strokes them, or not at all. Each
  is still compared, and fails once it matches or differs by more pixels.

## Issue ticket number
[034](../tickets/034-svg-union-form-finish.md), which finishes the criteria "Kuvat" and "Toimitettava sovellus" of
[032](../tickets/032-svg-union-form.md).

## Missing functionality
* The report of the SVG loop (`.github/scripts/report-svg-loop.ps1` on `base`) does not know the known differences,
  and counts them among the tests that did not run.

## Changes to be logged
Unionimuodon asetuksen teksti on käännetty kaikille käännetyille kielille. Unionimuotoinen SVG-vienti ottaa mukaan myös
lyhyet viivat, kuten aitojen poikkiviivat, lyhyimmät katkot ja viettoviivat.
