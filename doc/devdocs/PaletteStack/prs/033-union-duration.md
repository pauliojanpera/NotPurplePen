## General description
The branch shortens the union of a palette cutter (`PaletteCutter.Union`) of ticket 032, so that it finishes on the
large maps of phase 0. The path operations of Skia get only small outline clusters: the outlines of a palette cutter are
clustered by where they meet, the stroke shapes of long stroked paths are cut at free positions, and the union of the
palette cutter is assembled from the unions of its clusters without path operations. The union stays right and explicit,
and its edges stay pieces of the curves of the clipping objects. The branch is rooted at `feature/svg-union-form`
(0b60d560), whose check of the path operations and tests of the union it uses.

## Changes in detail
* 27269719c makes the outline index of Graphics2D (`OutlineIndex`): the lines and the curves of outlines in the cells of
  a grid, with the geometry of the lines and the curves of a path (`PathCurves`). The check of the path operations of
  `Skia_PathGeometry` uses it on the outlines of its operands.
* 108180f09 clusters the outlines of a palette cutter by where they meet, within 0.05 mm
  (`PaletteCutter.MeetingDistance`, `OutlineIndex.ConnectMeetings`). It cuts the stroke shape of each stroked path at
  least 10 mm long at free positions about 5 mm apart (`StrokeShapeCut`): each cut is a straight line across the band,
  whose ends divide the curves of the band (de Casteljau), so both pieces have the same cut edge. It assembles the
  unions of the clusters without path operations (`UnionAssembly`): the cut edges between them are removed and their
  contours joined, and a contour that lies inside the union of another cluster is left out.
* dbd96d11d keeps the ends of a cut edge 0.001 mm off the ends of the curves that it divides, makes the two clusters of
  a cut edge that the assembly cannot join one cluster, united from its outlines, and does a path operation that no
  symmetry of the square makes right again scaled by 2, 1/2, 4, 1/4, 8 and 1/8. FireMountain.ocd showed the three
  faults.
* 450655249 checks the fill of each path operation: a point 0.01 mm on each side of the middle of each line and curve of
  the result lies in the result exactly when it lies in an operand. A result of more than 4 096 lines and curves is
  checked at 4 096 of them, evenly spread. The check refuses a wrong union of the brown of teanwest.ocd, whose lines lie
  on the edges of its operands, and which filled 0.6 mm² too much.
* 7e986fa1e refuses a side only where the point at twice the distance disagrees too, so that a right union of three
  nearly overlapping lines of the yellow of TeanawayValley.ocd holds.
* f5cf7bbaa names the line or curve of a path `GraphicsPathSegment`, as `PathSegment` clashed with WPF's in `Map_WPF`.
* df43a9404 adds a group of outlines to a path by halves (`PaletteCutter.AddOrKeep`). An outline that no union takes is
  kept beside the union of the others less it (`IPathGeometry.Subtract`), or the union of the others less the outline
  beside it, so that the two do not overlap.
* `PaletteCutterUnionTests` gets six tests: three of nested clusters, two of the joining of a cut stroke shape, of an
  open wavy line and of a closed path, and one of the explicit union of the yellow 50% of TeanawayValley.ocd.

## The measurements
* `UnionProbe.dll all <map> 20` (`tools/union-probe` of `docs/process-coordination`) at df43a9404, one run of each map
  in a cloud container (Dec 4): the union of each palette cutter of the six maps is right, with no thick differing
  sample, and explicit, as the even-odd rule fills the same samples as the nonzero rule. "Unions" is the sum of the
  durations of the unions of the palette cutters, and the whole run includes the comparison of the samples.

| Map | Palette cutters | Unions | Whole run | Slowest union (palette color coverages) |
| --- | ---: | ---: | ---: | --- |
| `FireMountain.ocd` | 26 | 7.9 s | 11.0 s | 1.6 s |
| `LordHill.ocd` | 32 | 10.8 s | 13.5 s | 3.2 s, Brown (849) |
| `McHugh Creek.omap` | 20 | 74.2 s | 77.8 s | 20.0 s, Yellow 50% (988) |
| `teanwest.ocd` | 23 | 11.4 s | 15.4 s | 3.2 s, Brown (1 755) |
| `TeanawayValley.ocd` | 57 | 38.9 s | 47.9 s | 12.2 s, Brown (3 927) |
| `teanaway.omap` | 64 | 39.2 s | 49.0 s | 13.4 s, Brown (3 927) |

* At the tip of ticket 032 (0b60d560), the union of the brown of TeanawayValley.ocd did not finish in 58 minutes, and
  the probe took 82 s on the 32 palette cutters of LordHill.ocd and 174 s on the 20 of McHugh Creek.omap.
* The full run of the tip passed (`wip/linux/union-duration` at 61f7da4d3, with `--base dev`: Tests 47371852615, whose
  Windows build failed twice on a 503 of web.archive.org and passed the third time; Build 47371852591, trial
  4.0.438.220). The log of each group shows that its tests ran and passed: Skia (`Map_Skia.Tests` 836, the
  `CourseSvgBaselineTests` of `Map_Svg.Tests` 12, Graphics2D 23, the view models 135, TestUtil 2), MapModel 423,
  PurplePen 1 290, PDF 134, WPF 76 and PdfConverter 7, and the projections 3 241 (189 skipped).
* The SVG loop of the tip (run 47371906824, `svg/union-duration` at 3ab19571f): 885 passed, 0 failed, 2 pending, 16 set
  apart for a browser.

## Issue ticket number
[033-union-duration](../tickets/033-union-duration.md)

## Missing functionality
* Where no union and no difference of an outline and the others holds, the two are kept side by side, and their contours
  may overlap: the union is then right under the nonzero rule only. The probe found no palette cutter of the six maps
  where the two fill rules differ.
* The union form of ticket 032 is not finished: its comparison in Chromium, the translations of its setting other than
  English and Finnish, and the try of the trial package are open ([032](../tickets/032-svg-union-form.md), "Auki").

## Changes to be logged
Unionimuotoisen SVG-viennin unionit valmistuvat nyt myös suurissa kartoissa.
