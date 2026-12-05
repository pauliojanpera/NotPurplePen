# The palette-stack work: record

Nov 24, 2026. This file is the record of the palette-stack work: the history of the work and of its branches, the
full runs with their ids, the measurements, and all the decisions with their dates. Until Nov 24 it was the handover,
`Progress.md`. [Handover.md](Handover.md) is the handover now: a new session reads it, and reads this file only when
a question needs it, and then by search (`AGENTS.NotPurplePen.md`, "The handover of a piece of work"). Add to this
file the state of a branch when it changes, its full runs, and each decision of @Pauli and each choice of a session,
with its date. The branches are not in `basewithfixes` or `dev`, so `../NotPurplePenProgress.md` does not track them
(@Pauli, Nov 18).

- [README.md](README.md) tells how the work is organized: its tickets, branches, pull request descriptions and
  tracking.
- [Specification.md](Specification.md) is the reference of the architecture, and the epic
  [000](tickets/000-palette-stack.md) gives the goal and the scope of the work.

## The history of the work

This section told where the work was until Nov 24. [Handover.md](Handover.md) tells the present state.

[Specification.md](Specification.md) is written again in the terms of [Glossary.md](Glossary.md) and by the
structure of the passes (Nov 21). @Pauli went through the choices of the session on Nov 22, and the decisions of
Nov 22 record them. He approved the specification at 4c11a6ea on Nov 23.

The epic has a new branch, `feature/palette-stack`, rooted at d48f4456 (@Pauli, Nov 22). It merges the parts 001,
003 and 004, whose comments take the terms of the glossary, and the fixes 015 to 021. Its full run passed. The old
pass 1 has no palette color coverages of the symbols, no symbol keys and no derived values, so pass 1 is written
again as new commits by the specification. Four new tickets of pass 1, 023 to 026, replace 005, 007 and 008, and
@Pauli approved them on Nov 23 ("The new tickets of pass 1" and the approvals of each). The done tickets take the
terms of the glossary, apart from 005, 007 and 008.

Ticket [023](tickets/023-palette-separations.md) is done and merged into `feature/palette-stack` (96d96bd0). `Map`
makes from the map alone the palette separations of its palette colors, with the palette color coverages of the
symbols and their palette cutters, as derived values that it keeps until the map changes. The collector makes the
clipping objects of the palette color coverages from the drawing code of the symbols. Ticket
[024](tickets/024-point-symbol-geometry.md) is done and merged (89415236): the point symbol definitions make the
clipping objects of their symbols with the geometry method of their glyph, and the collector is its oracle. Ticket
[025](tickets/025-symbol-keys.md) is done and merged (52656ff3): each symbol of a map has a symbol key, which its
maker gives or the map gives from its counter. Ticket [026](tickets/026-course-object-keys.md) is done and merged
(3e98e556): each course object has a course object key, and the symbols of the course map get their keys from it. So
the four new tickets of pass 1 are done. The drafts 009 and 010 follow the specification when @Pauli asks for it
("Next").

Ticket [011](tickets/011-line-geometry.md), the geometry methods of the line symbols, is done and merged into
`feature/palette-stack` (7a03c8f6). Its first part, the extension of fix 021 to the OCAD metric, is on
`fix/ocad-dashes-on-curves` and merged before it (1265d519), with the baselines that the fixes move together with it
(17c15521). `LineSymDef` and `LineComboSymDef` make the clipping objects of the line symbols with a geometry method,
and pass 1 collects no line symbol with the collector. The full run of the branch passed, and so did the full run of
`feature/palette-stack` with it.

Ticket [012](tickets/012-area-geometry.md), the geometry methods of the area symbols and the graphics objects, is done
and merged into `feature/palette-stack` (903e6bde). `AreaLikeSymDef` and `GraphicsSymDef` make the clipping objects of
the area symbols and the graphics objects with a geometry method, and pass 1 collects no area symbol and no graphics
object with the collector. The full run of the branch passed, and so did the full run of `feature/palette-stack` with
it.

Ticket [013](tickets/013-text-geometry.md), the geometry methods of the texts and the rectangles, is done and merged
into `feature/palette-stack` (86df0a59). `TextSymDef` and `RectangleSymDef` make the clipping objects of the text
symbols, the texts along lines and the rectangle symbols with a geometry method. `SymDef.MakeClippingObjects` is
abstract, so each symbol definition has a geometry method, and pass 1 does not use the collector. The collector stays
the oracle of the tests until ticket 009. The innermost step of the placement of a text is its pose, and the mirror of
the Y axis with which the drawing lays out a text is a part of the text run. The full run of the branch passed, and
so did the full run of `feature/palette-stack` with it.

Ticket [009](tickets/009-pattern-instances.md), the coverage prototypes of the hatchings and the area patterns, is done
and merged into `feature/palette-stack` (e51b81a2). @Pauli decided its three questions ("The selected glyph parts of an
area pattern", "The fill modes select each glyph part" and "The coverage prototype of an area pattern in a palette
color") and approved it on Nov 23 ("The approval of ticket 009"). The hatchings and the clipped area patterns are
coverage prototypes of their own, the palette cutters are the configurations of the normal forms of M, and the glyph
parts that a fill mode selects are clipping objects of the full coverage. The collector is removed, and the coverage
comparison compares each palette color with the drawing. The full run of the branch passed, and so did the full run of
`feature/palette-stack` with it (`wip/linux/palette-stack` at 473cd25a: Tests 45260756131, Build 45260756121).

The draft [010](tickets/010-palette-composition.md) is written as a ticket of pass 2 and the Skia encoding (Nov 24),
after @Pauli's answers to its five questions ("Pass 2 by channel", "The blend mode of the drawing", "The dashes
shorter than a pixel" and "The expansions in the Skia encoding"). Pass 2 takes the palette separations in palette
order, and the Skia encoding writes the transparency group of each palette color with α and the blend mode of the
overprint mode, so the screen, the printing on Windows and the print preview draw the palette colors from the
intermediate layer. @Pauli approved it on Nov 24 ("The approval of ticket 010"). @Pauli found in its trial package
that overlapping hatchings are drawn twice ("The pattern fills of ticket 010 in the union of their areas"), so
[ticket 028](tickets/028-palette-cutter-patterns.md), separated from it, draws the pattern of an area cluster once,
in the union of its areas. Both are done: ticket 028 is merged into `feature/palette-composition` (bc9a4800), and
ticket 010 into `feature/palette-stack` (0d2148b3), whose full run passed (see "Branches").

The step of the Tests workflow that checks the machine and installs the fonts runs its script from
`.github/scripts/check-machine-and-install-fonts.ps1` ("The script of the font step in a file"). The change is merged
into `base` (67836a4f), and the Tests run of `base` with it passed (45269595027). No log of the run holds the text
`::error`. `tools/int-worktree.sh` fetches the feature branch from origin (e55d733c, "The feature branch of an
integration worktree").

The local Linux runs of the rendering tests get the fonts of the workflow's Windows machine from the branch `linux` of
`pauliojanpera/windows-fonts` ("The fonts of the local Linux runs", Nov 23). The texts still render differently from
the baselines, as FreeType rasterizes them on Linux and DirectWrite on Windows. So a local run compares the renderings
of a change with the renderings without it ("Local tests").

The old branch of the epic, `feature/palette-layers`, keeps the pass 1 of 005, 007 and 008, and the branches of the
drafts 011 to 013 are rooted at it. The rest of this section tells its state.

The parts 001 to 005, 007 and 008 are done and merged into `feature/palette-layers`, and its full run passed. Pass 1
makes the instances with full coverage (G = 1) of each palette entry ([005](tickets/005-layer-instances.md)) from the
map alone: it takes no rectangle and no resolution of a drawing, and it holds each visible symbol wherever it lies
([007](tickets/007-map-instances.md)). It goes through the symbols once: the point symbols make their clipping objects
with a geometry method and share the shapes of their glyph ([008](tickets/008-symbol-geometry.md)), and the collector
collects the other symbols. The instances that the collector makes of all the symbols are the oracle of the geometry
methods. The fixes [006](tickets/006-matrix-equals-offsets.md) and [014](tickets/014-basic-tests-private-fonts.md),
which the tests of 005 and the full run of 008 found, are done on branches of their own, and no part needs them. The
next parts make the geometry methods of the lines ([011](tickets/011-line-geometry.md)), of the areas, the
combinations and the graphics objects ([012](tickets/012-area-geometry.md)), and of the texts and the rectangles
([013](tickets/013-text-geometry.md)). The tickets 009 to 013 are drafts (see "Next"). Before ticket 011, the
dashed lines were checked against the OCAD viewer ([oracles/ocad-dashes.md](oracles/ocad-dashes.md)). Three samples
showed the rules of OCAD that the fixes [016](tickets/016-ocad-metric-parameter.md),
[017](tickets/017-ocad-dash-count.md), [018](tickets/018-double-line-dash-gaps.md) and
[019](tickets/019-ocad-minimum-gaps.md) follow. A fourth sample showed that OCAD composes the dashes at corner points
and on the borders of double lines as Purple Pen does, except where a dash starts or ends very near a vertex
([020](tickets/020-dash-boundary-at-vertex.md)). The fixes 015 to 020 are merged into `feature/palette-layers`
(@Pauli, Nov 19), and its full run passed with them. The PDF export of the sixth sample showed that OCAD leaves the
vertex out of a dash whose piece beyond the vertex is short: on a single line shorter than half its width, at a turn
of 90°. The seventh sample gave the rule: shorter than 0.4 times the width of a single line at any angle, and on a
double line about 0.05 mm for the dash of the middle and 0.4 times the width of each border for its own dash.

Ticket 011 is in progress on `feature/line-geometry`. The lines make their clipping objects with a geometry method,
and the collector collects no line. A dashed line is a composed dashed line, and the evenly spaced glyphs of each part
of a line are one repetition of the shared shapes. @Pauli decided the questions 5 to 8 of the ticket on Nov 19, and
the eighth dash sample confirmed the rule of question 9. The tickets 011 to 013 were made while they were drafts,
without decided criteria. From Nov 19, @Pauli reviews the points of their implementation that the drafts left open.
The first point led to the decision on the OCAD metric on curves, an extension of fix 021 that is not made yet. On a
curve, the glyphs of the OCAD spacing repeat by quarters (@Pauli, Nov 20). The criteria are not decided. Ticket 012 is in
progress on `feature/area-geometry`, which is rooted at `feature/line-geometry`: the areas, the combined areas and the
graphics objects make their clipping objects with geometry methods. Ticket 013 is in progress on
`feature/text-geometry`, which is rooted at `feature/area-geometry`: the texts, the texts along lines and the
rectangles have geometry methods too, so every kind of symbol has one, and pass 1 no longer uses the collector. The
line framing of a text run is one line, as OCAD draws it (question 2 of the ticket). The collector makes the oracle of
the tests.

## Branches

`feature/palette-stack` collects the parts that are done. It is rooted where `base` meets upstream (d48f4456), as is
each part that builds on no other part; a part that builds on earlier parts is rooted at `feature/palette-stack`. Each
branch runs in full on `wip/linux/<name>`, on `base` (see "Decisions"). A run before that decision names its base. No
branch is offered upstream yet. Since Dec 4, `feature/palette-stack` is closed, and a branch of the work is rooted at
`dev` (see "Decisions", "The palette-stack branch is closed").

| Branch | Ticket and description | State |
| --- | --- | --- |
| `feature/svg-encoding` | [030](tickets/030-svg-encoding.md), [description](prs/030-svg-encoding.md) | Rooted at `dev` (b0221bdff), not merged. 36c21261d brings the SVG export of `feature/svg-target` (1088d1295) without its history, 943a951d7 writes the palette colors into SVG with the SVG encoding (`SvgEncoding`), e9d66b9e9 names the setting for separate shapes, 013cbb70d, bd0c94c3f, 6e5aaab61 and c04f1fb49 record the comparison references, the export baselines, the numbers of the browser check and the JPEG baselines that move, 1ca7a4ab3 lets the Skia target decide whether its encoding draws with pattern brushes, 969f20236 registers the Roboto faces wherever the rendering tests draw text in them, and 595344c55 adds a structure test. Full run passed at c04f1fb49 (`wip/linux/svg-encoding` at 8a3c46688, with `--base dev`: Tests 45630399861, Build 45630399925), and its SVG loop 45630366944 gave 881 passed, 0 failed, 2 pending and 16 set apart for a browser. The full run of the tip (Tests 45632793075) failed in `ExportXmlTestMapExchangeV3`, on the timestamp pattern that `fix/xml-timestamp-timezone` corrects. On Dec 3, the full run of the tip on the new `dev` passed (`wip/linux/svg-encoding` at 0fb3bf262: Tests 47126087786, Build 47126087846, trial 4.0.431.220), and its SVG loop 47126161957 gave 882 passed, 0 failed, 2 pending and 16 set apart. The criteria are met, except "Toimitettava sovellus", whose try of the trial package waits on @Pauli. "The choices of the session in the implementation of ticket 030" gives the choices. Merged into `dev` on Dec 4 (b6c8001f4), whose tree is that of the full run 47126087786, after @Pauli tried the export from the trial package 4.0.438.220. |
| `feature/svg-union-form` | [032](tickets/032-svg-union-form.md) | Rooted at `feature/svg-encoding` (595344c55), not merged. 876c8937 adds the path geometry (`IPathGeometry`, `Skia_PathGeometry`), the union of a palette cutter (`PaletteCutter.Union`), the stroke shapes and the union form of the SVG export with its setting; 7c03eef4, bfc7a73b, 71acc7cf, 9203ed14 and 43b1c348 remove the causes of the wrong unions of Skia ("The causes of the wrong unions of Skia"), and 1ff6903b leaves the short stroked paths out of what the tests compare. Full run passed at 1ff6903b (`wip/linux/svg-union-form` at 41a44ab5, with `--base dev`: Tests 47200517041, Build 47200517222, trial 4.0.432.220; Skia 828, MapModel 423, PurplePen 1290, PDF 134, WPF 76 tests), and its SVG loop 47200577668 gave 885 passed, 0 failed, 2 pending and 16 set apart. The full run of 43b1c348 passed (a1a9bae5: Tests 47203846045, Build 47203846166, trial 4.0.433.220), and its SVG loop 47203896104 gave 885 passed and 0 failed. ea31cb05, e20c0992 and 0b60d560 check each path operation of the union, and 6e40e467 tests the union of the black of McHugh Creek.omap. The full run of the tip 0b60d560 passed (8d9e879f: Tests 47217220085, whose build first failed on a 503 of web.archive.org and passed when run again; Build 47217220091, trial 4.0.434.220; Skia 830 tests), and its SVG loop 47217260665 gave 885 passed and 0 failed. Ticket 032 failed on Dec 3, so the branch stays unmerged, and the draft 033 roots at it. The ticket gives the criteria that are met, the choices of the session and what is open. Merged into `dev` through `feature/union-duration` on Dec 4 (383374cb7). |
| `feature/union-duration` | [033](tickets/033-union-duration.md), [description](prs/033-union-duration.md) | Rooted at `feature/svg-union-form` (0b60d560), not merged. 27269719c makes the outline index of Graphics2D (`OutlineIndex`, `PathCurves`), which the check of the path operations uses; 108180f09 clusters the outlines of a palette cutter by where they meet (`OutlineIndex.ConnectMeetings`), cuts the stroke shapes of long stroked paths (`StrokeShapeCut`) and assembles the union without path operations (`UnionAssembly`); dbd96d11d keeps the ends of the cut edges off the ends of the curves of the band, makes the two clusters of a cut edge that cannot be joined one cluster, and does a path operation again scaled by powers of two; 450655249 checks the fill of each path operation, and 7e986fa1e refuses a side only where the point at twice the distance disagrees too; f5cf7bbaa names the line or curve of a path `GraphicsPathSegment`, as `PathSegment` clashed with WPF's; df43a9404 keeps an outline that no union takes beside the union of the others less it (`PaletteCutter.AddOrKeep`, `IPathGeometry.Subtract`). The full run of dbd96d11d (`wip/linux/union-duration` at af1c894bd, with `--base dev`: Tests 47364378240) failed on the name `PathSegment` in `WpfGraphicsTarget`, and those of f5cf7bbaa (13a1622b8: Tests 47366509004) and 7e986fa1e (5dca90b99: Tests 47367535721, three attempts) on 503s of web.archive.org in the Windows build. Their Build runs passed (47364378416, 47366508895, 47367535757). The SVG loops of dbd96d11d (47364424223) and f5cf7bbaa (47366558904) were cancelled, and that of 7e986fa1e (47367565617, `svg/union-duration` at 4fa545aaf) gave 885 passed and 0 failed. The full run of the tip df43a9404 passed (61f7da4d3: Tests 47371852615, whose Windows build failed twice on a 503 of web.archive.org and passed the third time; Build 47371852591, trial 4.0.438.220; Skia 836, MapModel 423, PurplePen 1290, PDF 134, WPF 76 tests), and its SVG loop 47371906824 (3ab19571f) gave 885 passed, 0 failed, 2 pending and 16 set apart. All criteria are met. The ticket gives the durations of the union on six maps at the tip and the choices of the session. The durations of the runs of the probe between dbd96d11d and df43a9404 were not recorded, as the quota of the session ran out. Merged into `dev` on Dec 4 (383374cb7), whose tree is that of the full run 47371852615. |
| `feature/svg-union-form-finish` | [034](tickets/034-svg-union-form-finish.md), [description](prs/034-svg-union-form-finish.md) | Rooted at `dev` (e92943d7e). The ticket gives its commits and runs. The full run of the tip 34294411c passed (523c93220: Tests 47452920188, Build 47452919998, trial 4.0.452.220; Skia 837, MapModel 423, PurplePen 1290, PDF 134, WPF 76 tests), and its SVG loop 47452910232 (39b955cef) gave 1061 passed, 0 failed, 4 pending, 16 set apart for a browser and 10 known differences. All criteria are met. Merged into `dev` on Dec 5 on @Pauli's word (a592cc3a7), whose tree is that of the full run 47452920188. |
| `feature/vector-file-structure` | [035](tickets/035-vector-file-structure.md), [description](prs/035-vector-file-structure.md) | Rooted at `dev` (a592cc3a7). The ticket gives its commits and runs. The full run of the tip b63f909e8 passed (67dde48d7: Tests 47508589291, Build 47508589266, trial 4.0.455.220; Skia 838, MapModel 423, PurplePen 1290, PDF 134, WPF 76 tests), and its SVG loop 47508602967 (a6197dfc8) gave 1067 passed, 0 failed, 4 pending, 16 set apart for a browser and 10 known differences. The first full run, of 8c937c2c2 (744c9e153: Tests 47506532788, Build 47506532827, trial 4.0.454.220), failed in the group Skia: the test host of `Map_Svg.Tests` crashed on Windows in the subsetter of HarfBuzz (`hb_subset_or_fail`, 0xC0000005) in the export of `mapexchange1`, which the code of the branch does not change and which did not come again. Its SVG loop 47506554631 failed 32 cases of the maps with objects of the image and layout layers, as the recorder of the tests gave their symbol definitions stand-ins; b63f909e8 fixes it. The baselines of the SVG export move with the content (0271cf55b). All criteria are met except "Toimitettava sovellus", whose try of the trial package waits on @Pauli. Merged into `dev` (a84a846d, Dec 5). |
| `feature/one-palette-stack` | [037](tickets/037-one-palette-stack.md), [description](prs/037-one-palette-stack.md) | Rooted at `dev` (a84a846d). The ticket gives its commits and runs. The full run of the tip 18b3603a passed without a collecting run (595587f5: Tests 47523884837, Build 47523885130, trial 4.0.457.220; Skia 843, MapModel 423, PurplePen 1298, PDF 134, WPF 76 tests), and its SVG loop 47523918520 (df3443d3) gave 1067 passed, 0 failed, 4 pending, 16 set apart for a browser and 10 known differences. All criteria are met. Merged into `dev` on Dec 5 on @Pauli's word (b3ba3c92), whose tree is that of the full run 47523884837. |
| `fix/backslashes-in-referenced-file-paths` | [038](tickets/038-backslashes-in-referenced-file-paths.md), [description](prs/038-backslashes-in-referenced-file-paths.md) | Rooted at d48f4456, as the fault is upstream's. 8224bad0f makes `Skia_FileLoader.SearchForFile` search a path that is not found again with its backslashes as slashes, and two tests of `BitmapTests` check it, which fail on Linux without it. No baseline moves. The local run of `Map_Skia.Tests` on `dev` with the branch passed (820 tests, 8 min 57 s); on `dev` without it, the four tests of the round trip of ticket 035 failed (9 min 1 s). Nine Linux renderings move: eight now match their Windows baselines, and `RobotoTest` draws its template. Full run passed at 8224bad0f (`wip/linux/backslashes-in-referenced-file-paths` at a72e7e51, on `dev`: Tests 47525705039, Build 47525705045, trial 4.0.458.220; Skia 840, MapModel 423, PurplePen 1290, PDF 134, WPF 76 tests), without a collecting run. In `dev` since Dec 5 (06a17865), with the references of the SVG loop that it moves on Linux, from the loop run 47528985526, of nine cases; the merge tree without them passed its full run (5a967a6e: Tests 47528437922, Build 47528437926), and `dev`'s Tests run 47531549561 passed. The other differences of the loop are ticket [040](tickets/040-svg-loop-differences-of-templates-found-on-linux.md). |
| `fix/template-names-without-folders` | [039](tickets/039-template-names-without-folders.md), [description](prs/039-template-names-without-folders.md) | Rooted at `dev` (06a17865). 0afb3aff5 labels a template with `Util.FileNameWithoutFolder` of its path in `Map.LoadVisibleTemplates`, moves `FileNameWithoutFolder` from `MapContentWriter` to `Util`, and checks the labels in `PaletteStackOrderTests`, which fails on Linux without the change. No image moves on Linux, and no baseline moves. The local run passed (826 tests, 5 min 28 s). Full run passed at 0afb3aff5 (`wip/linux/template-names-without-folders` at 78df1fc4, on `dev`: Tests 47532103246, Build 47532103262; Skia 846, MapModel 423, PurplePen 1298, PDF 134, WPF 76 tests), without a collecting run. SVG loop 47532132878: 1064 passed, and the three cases of ticket 040 failed. In `dev` since Dec 5 (239437da), whose tree is that of the full run; `dev`'s Tests run 47536071194 passed. |
| `fix/svg-loop-differences-of-templates-found-on-linux` | [040](tickets/040-svg-loop-differences-of-templates-found-on-linux.md), [description](prs/040-svg-loop-differences-of-templates-found-on-linux.md) | Rooted at `dev` (239437da). 1c2c1ed8f holds `template2` as a known difference of the rendering comparison (@Pauli, Dec 5), 8725c3fdc sets WebKit's image of `RobotoTest` apart for its fine pattern tiles, and d7c809b34 records the reference of `recursivetempl` from the loop run 47536207646. Full run passed at d7c809b34 (`wip/linux/svg-loop-differences-of-templates-found-on-linux` at 71adaa1e, on `dev`: Tests 47537832615, Build 47537832639; Skia 846, MapModel 423, PurplePen 1298, PDF 134, WPF 76 tests), and the SVG loop 47537864687 passed: 1065 passed, 0 failed, 4 pending, 17 set apart for a browser. In `dev` since Dec 5 (cc08dc0a), whose tree is that of the full run and the loop; `dev`'s Tests run 47540045483 passed. |
| `dev-next` | The new dev ("The new basewithfixes and the new dev", "The revert of the overlapping patterns in basewithfixes") | Assembled on Nov 25 from the new `basewithfixes` (78bc360b1). It merges `base` (9a285b04a: `ci/machine-check-script` and `ci/collect-mode-comparisons`, without a conflict) and `feature/palette-stack` (ceee1fef5, at 0d2148b3: 67 conflicts, all baselines, which take the version of the palette stack). It records the three baselines of base's own tests in `prs/000-palette-stack-base` (4f51ead57), and the 71 baselines of the collecting run 45501113183 (a777b4aab: 22 in `skia_render`, and 49 in `courseprinting`, `bitmapcreate` and `routegadget`, one of them the JPEG of Course 1). Full run passed at a777b4aab (`wip/linux/dev-next`: Tests 45503251403, Build 45503251564; Skia 807, MapModel 418, PurplePen 1286, PDF 134, WPF 76 tests). On @Pauli's word (Nov 25) the old `dev` was merged into it with the strategy `ours` (b0221bdff), which keeps its tree, and `dev` moved forward to that merge: `dev` is the new dev. On @Pauli's word (Dec 3), `base` at 501e1ed92 was merged into `dev` without a conflict (68b3fa252): the timestamp fix of the XML tests (`fix/xml-timestamp-timezone`, whose merge into `base` ran in full on `wip/linux/xml-timestamp-timezone`: Tests 47117899768, Build 47117899632) and the rules of the work of Nov 26 and 27. |
| `basewithfixes` | The new `basewithfixes` ("The revert of the overlapping patterns in basewithfixes") | 78bc360b1 reverts the merge of `fix/overlapping-patterns` (ef5cd9cd2). Pushed on Nov 25 after its full run (`wip/linux/basewithfixes-revert` at 78bc360b1: Tests 45500838282, Build 45500838256; Skia 252, MapModel 341, PurplePen 1270, PDF 134, WPF 76 tests). On @Pauli's word (Dec 3), `base` at 501e1ed92 was merged into it without a conflict (55b6b6e3d): the timestamp fix of the XML tests, `ci/machine-check-script`, `ci/collect-mode-comparisons` and the rules of the work of Nov 26 and 27. |
| `feature/palette-cutter-patterns` | [028](tickets/028-palette-cutter-patterns.md), [description](prs/028-palette-cutter-patterns.md) | All criteria met. Full run passed at 1530dabd (`wip/linux/palette-cutter-patterns` at f9ab3e68, on `base`, with `--base-baselines prs/000-palette-stack-base`: Tests 45402806490, Build 45402806370). 8e382fcf draws the pattern of an area cluster of several areas once, in the union of its areas, and 1530dabd records the baselines of the collecting run 45400058882: 9 moved images of the group Skia, 28 of the group PurplePen, and the first baselines of `OverlappingMarshes` and `OverlappingMarshes2`. Separated from ticket 010 ("The pattern fills of ticket 010 in the union of their areas"). Rooted at `feature/palette-composition` (1b282046). In `feature/palette-composition` (bc9a4800). |
| `feature/palette-composition` | [010](tickets/010-palette-composition.md), [description](prs/010-palette-composition.md) | All criteria met. Full run passed at 1b282046 (`wip/linux/palette-composition` at 3a1fb7a1, on `base`, with `--base-baselines prs/000-palette-stack-base`: Tests 45387009626, Build 45387009779). cf5995f5 draws the palette colors of a map with pass 2 and the Skia encoding, 68d39b14 draws the palette colors of the OCAD dash tests with the old drawing code (`RenderOptions.drawColorsDirectly`), fa83bbc9 writes the pattern brushes and the framing rectangles with the Skia calls of the old drawing ("The Skia calls of the pattern fills"), 004a58ee adds the structure tests (`PaletteStackTests`) and the tests of the course file (`EventDBTests`), a49b2872 describes `SymColor.Opacity` and `SymColor.BlendMode`, and 1b282046 records the 28 baselines that the collecting run 45382341430 moved: 9 of the group Skia and 19 of the group PurplePen. The ticket gives the cause of each moved pixel under "Toteutus". "The choices of the session in the implementation of ticket 010" gives the choices. Ticket 028 is merged into it (bc9a4800), whose tree the full run of ticket 028 tested. Rooted at `feature/palette-stack` (e51b81a2). In `feature/palette-stack` (0d2148b3). |
| `feature/pattern-prototypes` | [009](tickets/009-pattern-instances.md), [description](prs/009-pattern-prototypes.md) | All criteria met. The hatchings and the clipped area patterns are coverage prototypes (`HatchingPrototype`, `AreaPatternPrototype`): an area symbol has a palette color coverage of each of them in its palette color, whose clipping object is the area. M comes from the angle and the rotation center of the area symbol and from the angle and the offset of the hatching or the area pattern (`SymbolCoverage.Transformation`), and the palette cutters are the configurations of the normal forms of M (`CoveragePrototype.GetNormalForm`). The expansion (`SymbolCoverage.ExpandPrototype`) gives the hatch lines and the elements as the drawing draws them. The glyph parts that a fill mode selects are clipping objects of the full coverage. The collector, `SymDef.CollectClippingObjects` and the internal render option `omitHatchingsAndPatterns` are removed. The ticket gives the implementation under "Toteutus". The coverage comparison compares each palette color of 46 maps with the drawing, also the palette colors of the hatchings and the area patterns, and no pixel differs. Locally, the 753 tests of `tools/linux-renderings.sh` pass, and `tools/compare-renderings.py` finds no moved image against `feature/palette-stack` (86df0a59). Full run passed at 7daec04d (`wip/linux/pattern-prototypes` at 4925adc1, on `base`, with `--base-baselines prs/000-palette-stack-base`: Tests 45258381924, Build 45258381979), without a collecting run, as the old drawing code changes only by the removal of the checks of `omitHatchingsAndPatterns`, which are always false in the drawing. Its group Skia ran the 773 tests of Map_Skia.Tests. Rooted at `feature/palette-stack` (86df0a59). In `feature/palette-stack` (e51b81a2). |
| `feature/text-symbol-geometry` | [013](tickets/013-text-geometry.md), [description](prs/013-text-symbol-geometry.md) | All criteria met. `TextSymDef` and `RectangleSymDef` make the clipping objects of the text symbols, the texts along lines and the rectangle symbols with a geometry method (`SymDef.MakeClippingObjects`, which is abstract now): the text runs with their framing lines or shadows, the underlines, the center points and the framing rectangles, the graphemes of a text along a line, and the line, the grid lines and the grid texts of a rectangle. The innermost step of the placement of a text is its pose, and the shapes are in the coordinates of the pose, whose Y axis points up. `HoleSymDef` and `ImageSymDef` give no clipping objects, and pass 1 does not use the collector. The ticket gives the implementation under "Toteutus". The comparison with the collector passes on the 162 maps of `skia_render` and on the 10 dash samples, which have 1,671 text symbols, 86 texts along lines and 175 rectangle symbols, with the allowed differences of the ticket. Locally, the 712 tests of `tools/linux-renderings.sh` pass, and `tools/compare-renderings.py` finds no moved image against `feature/palette-stack` (903e6bde). Full run passed at 62757802 (`wip/linux/text-symbol-geometry` at 2032702c, on `base`, with `--base-baselines prs/000-palette-stack-base`: Tests 45214234801, Build 45214234833), without a collecting run, as the old drawing code does not change. Its group Skia ran the 732 tests of Map_Skia.Tests. Rooted at `feature/palette-stack` (903e6bde). In `feature/palette-stack` (86df0a59). |
| `feature/area-symbol-geometry` | [012](tickets/012-area-geometry.md), [description](prs/012-area-symbol-geometry.md) | All criteria met. `AreaLikeSymDef` and `GraphicsSymDef` make the clipping objects of the area symbols and the graphics objects with a geometry method (`SymDef.MakeClippingObjects`): `AreaSymDef` the area fill and the area border along the main path and then along each hole, `AreaComboSymDef` the clipping objects of its component definitions in their order, also of a `LineComboSymDef` and of another `AreaComboSymDef` (`LineLikeSymDef.MakeClippingObjects(SymPath, SymColor)`), and `GraphicsSymDef` the fill of a `GraphicsAreaSymbol` and the line of a `GraphicsLineSymbol`. The ticket gives the implementation under "Toteutus". The comparison with the collector passes on the 162 maps of `skia_render` and on the 10 dash samples, which have 21,532 area symbols and 138 graphics objects. Full run passed at 6c8bdda4 (`wip/linux/area-symbol-geometry` at b8f4ec90, on `base`, with `--base-baselines prs/000-palette-stack-base`: Tests 45179709801, Build 45179709719), without a collecting run, as the old drawing code does not change. Its group Skia ran the 722 tests of Map_Skia.Tests. Rooted at `feature/palette-stack` (7a03c8f6). In `feature/palette-stack` (903e6bde). |
| `feature/line-symbol-geometry` | [011](tickets/011-line-geometry.md), [description](prs/011-line-symbol-geometry.md) | All criteria met. `LineSymDef` and `LineComboSymDef` make the clipping objects of the line symbols with a geometry method (`SymDef.MakeClippingObjects`): composed dashed lines with runs of dashes (`Stroke.DashPattern`), borders as offset paths (`OffsetPathShape`), and glyphs as single and repeated placements (`RepeatedPlacement`, `Placement.Poses`). The ticket gives the implementation under "Toteutus". The comparison with the collector passes on the 162 maps of `skia_render` and on the 10 dash samples of `ocadimport`, with the allowed difference of 0.01 mm for the dashes of an offset path ("The allowed difference of the dashes of a border"). Full run passed at 94b709ed (`wip/linux/line-symbol-geometry` at 31ceea87, on `base`, with `--base-baselines prs/000-palette-stack-base`: Tests 45173018445, Build 45173018533), and at 5646a462 before it (Tests 45168812737, Build 45168812760), without a collecting run, as the old drawing code does not change: the branch changes only the visibility of `SymPath.OffsetPointsRight` in it. Its group Skia ran the 716 tests of Map_Skia.Tests. Rooted at `feature/palette-stack` (1265d519), and it merges its baselines (d9674036). In `feature/palette-stack` (7a03c8f6). |
| `feature/course-object-keys` | [026](tickets/026-course-object-keys.md), [description](prs/026-course-object-keys.md) | All criteria met. The course formatters give each course object a course object key (`CourseObj.Key`, `CourseObjKey`), and `CourseLayout.RenderToMap` gives the symbols of the course map the keys `<course object key>/<index>` (`Map.PrefixSymbolKeys`). `CourseObjKeyTests` checks the keys in the 584 layouts of 11 test events, with 51,098 course objects. Full run passed at bc67cf2e (`wip/linux/course-object-keys`, on `base`, with `--base-baselines prs/000-palette-stack-base`: Tests 45111279178, Build 45111279158), without a collecting run, as the drawing does not use the keys. Its group PurplePen ran the 14 tests of `CourseObjKeyTests`, and its group MapModel the 3 tests of the periods of `SymbolKeyTests`. Rooted at `feature/palette-stack` (52656ff3). In `feature/palette-stack` (3e98e556). |
| `feature/symbol-keys` | [025](tickets/025-symbol-keys.md), [description](prs/025-symbol-keys.md) | All criteria met. Each symbol of a map has a symbol key (`Symbol.Key`, `SymbolKey`), which its maker gives or the map gives from its counter, and `Map.ReplaceSymbol` gives the key of a symbol to the symbol that replaces it. Full run passed at bdf05f6f (`wip/linux/symbol-keys`, on `base`, with `--base-baselines prs/000-palette-stack-base`: Tests 45109967892, Build 45109967861), without a collecting run, as the drawing does not use the keys. Its group MapModel ran the 15 tests of `SymbolKeyTests`. Rooted at `feature/palette-stack` (89415236). In `feature/palette-stack` (52656ff3). |
| `feature/point-symbol-geometry` | [024](tickets/024-point-symbol-geometry.md), [description](prs/024-point-symbol-geometry.md) | All criteria met. The point symbol definitions make the clipping objects of the palette color coverages of their symbols with the geometry method of their glyph (`SymDef.MakeClippingObjects`), and the collector is the oracle (`SymDef.CollectClippingObjects`). The comparison with the collector finds no difference on the 162 maps of `skia_render`, which have 12,311 point symbols and 59,197 palette color coverages, 14,303 of them of point symbols. Full run passed at 7531d5ae (`wip/linux/point-symbol-geometry`, on `base`, with `--base-baselines prs/000-palette-stack-base`: Tests 45107326258, Build 45107326220), without a collecting run, as the old drawing code does not change. Rooted at `feature/palette-stack` (96d96bd0). In `feature/palette-stack` (89415236). |
| `feature/palette-separations` | [023](tickets/023-palette-separations.md), [description](prs/023-palette-separations.md) | All criteria met. Full run passed at 84133fd6 (`wip/linux/palette-separations`, on `base`, with `--base-baselines prs/000-palette-stack-base`: Tests 45106089584, Build 45106089583). No image baseline moves: the collecting run 45106093500 (`experiment/collect-palette-separations`, 3ff63683) wrote no image. Rooted at `feature/palette-stack` (8127117f). In `feature/palette-stack` (96d96bd0). |
| `feature/palette-stack` | [000](tickets/000-palette-stack.md) | The new branch of the epic (@Pauli, Nov 22), rooted at d48f4456. It merges `feature/inks` (7135f259), `fix/ocad11-utf8-strings` (e3008657), `feature/opacity-and-blend-mode` (0bfdd25e) and the fixes `fix/thick-glyph-circles` (f0397935), `fix/ocad-metric-parameter` (416c5067), `fix/ocad-dash-count` (cd6fd0ec), `fix/double-line-dash-gaps` (4b6db9c8), `fix/ocad-minimum-gaps` (bf8ec97b), `fix/dash-boundary-at-vertex` (cc7088a4) and `fix/ocad-dashes-on-curves` (460bce86), in the order of `feature/palette-layers`. Each conflict of the image baselines is resolved as the merge into `feature/palette-layers` resolved it. 3baf74a0, ca8bd218 and 8127117f record the baselines that the fixes move together, from 400d4369, de72040a and d00c5c4e of `feature/palette-layers`, as the pass 1 of 005, 007 and 008 does not change the drawing. The tree differs from d00c5c4e only in that pass 1 and in the comments of 001 and 004. Full run passed at 8127117f (`wip/linux/palette-stack` at 04e63064, on `base`, with `--base-baselines prs/000-palette-stack-base`: Tests 45071101189, Build 45071101232). Then it merges `feature/palette-separations` (96d96bd0), ticket 023, whose tree is the tree of the merge. Its full run passed (`wip/linux/palette-stack` at f79c647d: Tests 45107290653, Build 45107290708). Then it merges `feature/point-symbol-geometry` (89415236), ticket 024, in the same way, and its full run passed (`wip/linux/palette-stack` at 6b5c575e: Tests 45109902910, Build 45109902991). Then it merges `feature/symbol-keys` (52656ff3), ticket 025, in the same way, and its full run passed (`wip/linux/palette-stack` at ef43ca5b: Tests 45111293267, Build 45111293263). Then it merges `feature/course-object-keys` (3e98e556), ticket 026, in the same way, and its full run passed (`wip/linux/palette-stack` at 2c379da4: Tests 45112473978, Build 45112473983). Then it merges `fix/ocad-dashes-on-curves` with the extension to the OCAD metric (1265d519, ticket 011). The 135 image baselines that the earlier fixes and the extension both moved take the extension's version. The collecting run 45162448388 drew 142 images with all the fixes together, which 17c15521 records, among them the seven `*_ocadmetric` baselines of fix 016, which `record-baselines.py` leaves out as `base` does not have them, and which were copied by hand. The route gadget baselines of `base` do not move, so `prs/000-palette-stack-base/` stays. Full run passed at 17c15521 (`wip/linux/palette-stack` at 3c21aa51: Tests 45164468559, Build 45164468466). Then it merges `feature/line-symbol-geometry` (7a03c8f6), ticket 011, whose tree is the tree of the merge. Its full run passed (`wip/linux/palette-stack` at 707a1799: Tests 45174857054, Build 45174857081), without a collecting run, as the old drawing code does not change. Then it merges `feature/area-symbol-geometry` (903e6bde), ticket 012, whose tree is the tree of the merge. Its full run passed (`wip/linux/palette-stack` at 479c28a1: Tests 45182329069, Build 45182328893), without a collecting run. Then it merges `feature/text-symbol-geometry` (86df0a59), ticket 013, whose tree is the tree of the merge. Its full run passed (`wip/linux/palette-stack` at c584d619: Tests 45216549532, Build 45216549723), without a collecting run. Then it merges `feature/pattern-prototypes` (e51b81a2), ticket 009, whose tree is the tree of the merge. Its full run passed (`wip/linux/palette-stack` at 473cd25a: Tests 45260756131, Build 45260756121), without a collecting run. Then it merges `feature/palette-composition` (0d2148b3), ticket 010 with ticket 028, whose tree is the tree of the merge. Its full run passed (`wip/linux/palette-stack` at 78770fb2: Tests 45405076724, Build 45405076683), after the collecting runs of tickets 010 and 028. Closed on Dec 4: it became the new `dev` on Nov 25. |
| `feature/palette-layers` | [000](tickets/000-palette-stack.md) | The old branch of the epic, which the new branch `feature/palette-stack` replaces (Nov 22). It merges `feature/inks` (a0f0ed6f), `fix/ocad11-utf8-strings` (e51e395d), `feature/opacity-and-blend-mode` (10dd7511, e1101c42), `feature/layer-instances` (c98d380e), `feature/map-instances` (dd6f9ee9, eaa9e446) and `feature/symbol-geometry` (3a459fdc), and before ticket 011 the fixes `fix/thick-glyph-circles` (636d5f95), `fix/ocad-metric-parameter` (bdec06f0), `fix/ocad-dash-count` (e00e50ff), `fix/double-line-dash-gaps` (ab0e0982), `fix/ocad-minimum-gaps` (3ea75c6c) and `fix/dash-boundary-at-vertex` (581e7588) (@Pauli, Nov 19), and then `fix/ocad-dashes-on-curves` (c53c9bebf, @Pauli, Nov 19). The 10 image baselines that the merge of `fix/ocad-dashes-on-curves` and the earlier fixes both moved take the fix's version. The collecting run 44538544336 drew 145 baselines of all the fixes together, which d00c5c4e records (23 of Skia, 28 of the GDI+ renderings of `Test_MapModel`, 22 of PDF, 9 of WPF and 63 of `PurplePen_Tests`), and `prs/000-palette-stack-base/` has its three route gadget baselines. Full run passed at d00c5c4e on `base` (`wip/linux/palette-layers` at 5b3123f2: Tests 44543160008, Build 44543159900). 6bc52ba1 makes the geometry method of the point symbols fill the glyph circles as the fixed drawing does, and 47578e98 gives `SymbolGeometryTests` the count of clipping objects that follows. Each merge of a fix recorded the baselines that the fix moves; the collecting run 44426327169 drew them with all the fixes together, and 400d4369 records them. Full run passed at 400d4369 on `base` (`wip/linux/palette-layers`, with `--base-baselines prs/000-palette-stack-base`: Tests 44429290119, Build 44429290123). `prs/000-palette-stack-base/` keeps the three route gadget baselines of `base` that the fixes move together. After the merge of `fix/dash-boundary-at-vertex` (581e7588), the collecting run 44445217631 drew the baselines of all the fixes together, de72040a records them, and the full run passed at de72040a (Tests 44447019786, Build 44447019560); `prs/000-palette-stack-base/` has the route gadget baselines of that run. Full run passed at 3a459fdc on `base` (`wip/linux/palette-layers`: Tests 44326121310, Build 44326121256), without a collecting run (@Pauli, Nov 18): its tree on `base` is the tree that `wip/linux/symbol-geometry` tested (41830ddb, `git merge-tree`), and no image baseline moves (see `feature/symbol-geometry`). The runs at eaa9e446 on `base` (Tests 44297317622, Build 44297317568) and on `basewithfixes` (Tests 44259000556, Build 44259000493) passed before. Its merge into `dev` conflicts in `Map.cs`, `SymDef.cs`, `GraphicsUtil.cs` and `Map_Skia.Tests/RenderingTests.cs`. `GraphicsUtil.cs` conflicts since `feature/symbol-geometry`, and the changes of `feature/layer-instances` conflict with `dev` in `Map.cs` and `SymDef.cs`. |
| `feature/text-geometry` | [013](tickets/013-text-geometry.md), [description](prs/013-text-geometry.md) | In progress, a draft ticket. The texts, the texts along lines and the rectangles have geometry methods, every kind of symbol has one (`Symbol.AddClippingObjects`), and pass 1 no longer uses the collector. The line framing of a text run is one line of the full width, as OCAD draws it (question 2 of the ticket), and the comparison keeps the last of the collector's consecutive strokes of a run. It merges the repetition of `feature/area-geometry` (40da5d78), and fix 021 through it (2ad8c6f39). The old drawing code does not change. Locally, `SymbolGeometryTests`, the `LayerInstance` tests and the tests of the OCAD dashes pass (334 tests). Full run passed at f4c2a23a, with fix 021 (Tests 44547297516, Build 44547297192), at eaa0a45a, with the framing line and the repetition (`wip/linux/text-geometry`, on `base`, with `--base-baselines prs/000-palette-stack-base`: Tests 44522031521, Build 44522031420), and before them at a20a13ac (Tests 44504633617, Build 44504633614). Rooted at `feature/area-geometry` (ca753598). |
| `feature/area-geometry` | [012](tickets/012-area-geometry.md), [description](prs/012-area-geometry.md) | In progress, a draft ticket. The geometry methods of areas (`AreaLikeSymDef.AddClippingObjects`) make the fills and the borders of the areas and the combined areas, without the hatchings and the patterns, and the graphics objects have geometry methods of their own. The old drawing code does not change. It merges the repetition of `feature/line-geometry` (7350f74d), and fix 021 through it (778009948). Locally, `SymbolGeometryTests`, the `LayerInstance` tests and the tests of the OCAD dashes pass (333 tests). Full run passed at b4ba3c9a, with fix 021 (`wip/linux/area-geometry`, on `base`, with `--base-baselines prs/000-palette-stack-base`: Tests 44547247036, Build 44547247229), and at c530643c (Tests 44520933949, Build 44520933988). Rooted at `feature/line-geometry` (159335a0), as the borders use the geometry method of lines. |
| `feature/line-geometry` | [011](tickets/011-line-geometry.md), [description](prs/011-line-geometry.md) | In progress, a draft ticket. The geometry methods of lines (`LineLikeSymDef.AddClippingObjects`) make all the lines: solid lines, composed dashed lines, the glyphs along lines and the combined lines of Mapper maps. The old drawing code does not change. Locally, `SymbolGeometryTests` and the `LayerInstance` tests pass. Full runs passed on `wip/linux/line-geometry`, on `base`, with `--base-baselines prs/000-palette-stack-base`: at 6e1113f1, with the composed dashed lines (Tests 44450938043, Build 44450938048), and at 6fda1e93, with the glyphs (Tests 44453540710, Build 44453540720). Full run passed at 4b0a7b88, with the combined lines (Tests 44454861516, Build 44454861561). The evenly spaced glyphs of each part are one repetition (`RepeatedShapes`, question 6 of the ticket), which does not turn a glyph of one circle at its origin, as the drawing draws that glyph without a transformation. Full run passed at aa3e9311, with the repetition (Tests 44519243388, Build 44519243371). It merges `feature/palette-layers` with fix 021 (465502f2), so the runs on a Bezier curve of a euclidean map are by quarters, and a test checks them (6c764860). Locally, `SymbolGeometryTests`, the `LayerInstance` tests and the tests of the OCAD dashes pass (332 tests). Full run passed at 507a2938, with fix 021 (Tests 44546671610, Build 44546671573). With the OCAD metric, the dashes on curves are mostly single, and a repetition crosses the vertices with its steps in that metric. The decisions of Nov 19 need runs and repetitions by segment and by quarter there, which come with the extension of fix 021. Rooted at `feature/palette-layers` (de72040a). |
| `feature/symbol-geometry` | [008](tickets/008-symbol-geometry.md), [description](prs/008-symbol-geometry.md) | All criteria met. Full run passed at 22069b9d (`wip/linux/symbol-geometry`, on `base`: Tests 44323843784, Build 44323843797), without a collecting run: the drawing code of the symbols does not change, and no image or text baseline moves. The run at 82cbbe57 failed in `RenderingTests.Roboto`, which drew Arial in place of Roboto (Tests 44318693192): the font tests of `BasicTests` clear the private fonts, and NUnit called the source of the test cases of `SymbolGeometryTests` while it made the tests, so the static constructor of `RenderingTests` added the fonts before `BasicTests` ran ([014](tickets/014-basic-tests-private-fonts.md)). 22069b9d adds the fonts when the fixture starts. In `feature/palette-layers` (3a459fdc). |
| `feature/map-instances` | [007](tickets/007-map-instances.md), [description](prs/007-map-instances.md) | All criteria met. Full run passed at bb2ead55 (`wip/linux/map-instances`, on `base`: Tests 44295161752, Build 44295161522). No image or text baseline moves (collecting run 44286210380, of 1a7b8051, wrote no image; bb2ead55 adds a test only). In `feature/palette-layers` (dd6f9ee9, eaa9e446). |
| `feature/layer-instances` | [005](tickets/005-layer-instances.md), [description](prs/005-layer-instances.md) | All criteria met. Full run passed at fb451340 (`wip/linux/layer-instances`, on `basewithfixes`: Tests 44257645995, Build 44257646116). No image or text baseline moves (collecting run 44256257076, of 2e770ad4, wrote no image). In `feature/palette-layers` (c98d380e). |
| `fix/ocad-dashes-on-curves` | [021](tickets/021-ocad-dashes-on-curves.md), [description](prs/021-ocad-dashes-on-curves.md) | With the euclidean metric, the dashes and the glyphs of the OCAD spacing on Bezier curves are placed by the quarters of each curve, as OCAD's PDF exports of the ninth and the third dash samples show (df4e9975, 0c6ec007). Its test `OcadDashesOnCurvesTests` fails without the fix in 10 of the 17 cases of the dashes and in all 7 of the glyphs. The collecting run 44532214497 drew 11 baselines that the fix moves, which the branch records (998cf61f): 5 of Skia, 4 of the GDI+ renderings of `Test_MapModel` and 2 of PDF, all of OCAD 11 maps. No baseline of `base` moves beyond those of fix 017, so its runs take `--base-baselines prs/017-ocad-dash-count-base`. Full run passed at dc76f6c6 (`wip/linux/ocad-dashes-on-curves`, on `base`: Tests 44535962486, Build 44535962339). Rooted at `fix/ocad-dash-count` (b99067b5), as the fix uses its measure of four chords (@Pauli, Nov 19). In `feature/palette-layers` (c53c9bebf, @Pauli, Nov 19) and `feature/palette-stack` (460bce86). The extension to the OCAD metric, with the chords of the quarters in that metric (@Pauli, Nov 19), is done as a part of ticket 011 (e56a67c4): its test fails without it in 25 of 71 cases, and the collecting run 45159058675 drew 137 baselines that it moves, which aa422a6d records. Its three route gadget baselines of `base` are in `prs/021-ocad-dashes-on-curves-base/`. Full run passed at a288eaf8 (`wip/linux/ocad-dashes-on-curves`, on `base`, with `--base-baselines prs/021-ocad-dashes-on-curves-base`: Tests 45161013437, Build 45161013427). In `feature/palette-stack` (1265d519). |
| `fix/dash-boundary-at-vertex` | [020](tickets/020-dash-boundary-at-vertex.md), [description](prs/020-dash-boundary-at-vertex.md) | The rule of OCAD's PDF export (@Pauli, Nov 19), at 4b0b22a7. Its test `OcadDashVertexTests` compares 74 cells of the seventh dash sample with OCAD's PDF export, and fails without the fix in 38 of them. The collecting run 44441352883 wrote 127 images: 124 baselines of upstream, which the branch records (363615c7), and three route gadget baselines that `base` added, which `prs/020-dash-boundary-at-vertex-base/` keeps for the merge into `base`. Full run passed at 363615c7 (`wip/linux/dash-boundary-at-vertex`, on `base`, with `--base-baselines prs/020-dash-boundary-at-vertex-base`: Tests 44443705594, Build 44443705749). Rooted at d48f4456. In `feature/palette-layers` (581e7588) and `feature/palette-stack` (cc7088a4). |
| `fix/ocad-metric-parameter` | [016](tickets/016-ocad-metric-parameter.md), [description](prs/016-ocad-metric-parameter.md) | Full run passed at 99ce8e7c (`wip/linux/ocad-metric-parameter`, on `base`, with `--base-baselines prs/016-ocad-metric-parameter-base`: Tests 44415489933, Build 44415489926). The collecting run 44363913238 wrote 213 images: 210 baselines of upstream, which the branch records, and three route gadget baselines that `base` added, which `prs/016-ocad-metric-parameter-base/` keeps for the merge into `base`. The OCAD 11, 12 and 2018 versions of Lake Sammamish and teanwest have `p1` and get baselines of their own (`*_ocadmetric`). Its test `OcadMetricTests` fails without the fix in 7 of its 15 cases. Rooted where `base` meets upstream (d48f4456), as the other fixes. In `feature/palette-layers` (bdec06f0) and `feature/palette-stack` (416c5067). |
| `fix/ocad-dash-count` | [017](tickets/017-ocad-dash-count.md), [description](prs/017-ocad-dash-count.md) | Full run passed at b99067b5 (`wip/linux/ocad-dash-count`, on `base`, with `--base-baselines prs/017-ocad-dash-count-base`: Tests 44417098812, Build 44417098893). The collecting run 44414319636 wrote 109 images: 107 baselines of upstream, which the branch records, and two route gadget baselines that `base` added, which `prs/017-ocad-dash-count-base/` keeps for the merge into `base`. Its test `OcadDashCountTests` fails without the fix in 21 of its 28 cases. Rooted at d48f4456. In `feature/palette-layers` (e00e50ff) and `feature/palette-stack` (cd6fd0ec). |
| `fix/double-line-dash-gaps` | [018](tickets/018-double-line-dash-gaps.md), [description](prs/018-double-line-dash-gaps.md) | Full run passed at 61406887 (`wip/linux/double-line-dash-gaps`, on `base`: Tests 44415551500, Build 44415551330). No baseline moves (collecting run 44412734699). Its test `DoubleLineDashTests` fails without the fix in 11 of its 16 cases. Rooted at d48f4456. In `feature/palette-layers` (ab0e0982) and `feature/palette-stack` (4b6db9c8). |
| `fix/ocad-minimum-gaps` | [019](tickets/019-ocad-minimum-gaps.md), [description](prs/019-ocad-minimum-gaps.md) | Full run passed at 6805bf5c (`wip/linux/ocad-minimum-gaps`, on `base`: Tests 44415599153, Build 44415599108). No baseline moves (collecting run 44412813635). Its test `OcadMinimumGapsTests` fails without the fix in all its 7 cases. Rooted at d48f4456. In `feature/palette-layers` (3ea75c6c) and `feature/palette-stack` (bf8ec97b). |
| `fix/thick-glyph-circles` | [015](tickets/015-thick-glyph-circles.md), [description](prs/015-thick-glyph-circles.md) | Full run passed at 3376cb04 (`wip/linux/thick-glyph-circles`, on `base`: Tests 44346994914, Build 44346994936). The first attempt of that Tests run stopped in its build, where Chocolatey could not fetch `htmlhelp.exe` (HTTP 503). The collecting run 44344592098 wrote four images, which the branch records: `skia_render/multisymonedash.png`, `rendering/multisymonedash.png`, `skia_render/LordHill.png` and `skia_render/LordHill OCAD11.png`. Its test `GlyphCircleTests` fails without the fix: three glyphs without the change of the drawing, and five circles of an OCAD 8 file without the change of the import. The oracle is [oracles/ocad-thick-circles.md](oracles/ocad-thick-circles.md). Separated from 008. In `feature/palette-layers` (636d5f95) and `feature/palette-stack` (f0397935), where 6bc52ba1 gives the geometry method of the point symbols the same circles. |
| `fix/basic-tests-private-fonts` | [014](tickets/014-basic-tests-private-fonts.md), [description](prs/014-basic-tests-private-fonts.md) | Full run passed at 5638588f (`wip/linux/basic-tests-private-fonts`, on `base`: Tests 44325347234, Build 44325347956). In a run of dbe7de2a, `base` with the fix and `feature/symbol-geometry` at c38217a6, `RenderingTests.Roboto` passed (Tests 44325323415, group Skia), which failed without the fix (Tests 44318693192). Its branch `experiment/basic-tests-private-fonts` is deleted (@Pauli, Nov 18). The group projections of that run could not fetch the build (HTTP 503, egress over the account limit) and ran no test. Separated from 008, whose full run found the fault. No part needs it, and it is in no other branch. |
| `fix/matrix-equals-offsets` | [006](tickets/006-matrix-equals-offsets.md), [description](prs/006-matrix-equals-offsets.md) | Full run passed at 5e827f47 (`wip/linux/matrix-equals-offsets`, on `base`: Tests 44256623574, Build 44256623572). Its test `MatrixTests.EqualsItsCopy` fails without the fix. Separated from 005, whose tests compare matrices element by element. No part needs it, and it is in no other branch. The work of 005 does not fix the fault, so the rule of the separated fixes does not cover the branch, and it is kept as it is (@Pauli, Nov 18). |
| `feature/opacity-and-blend-mode` | [004](tickets/004-opacity-and-blend-mode.md), [description](prs/004-opacity-and-blend-mode.md) | All criteria met. Full run passed at 7882bca8 (`wip/linux/opacity-and-blend-mode`, on `basewithfixes`: Tests 44222985536, Build 44222985519). No image baseline moves (collecting run 44223000991). The 30 text dumps of the OCAD 9 and 11 course files of `ControllerTests` get `t100` in each color (@Pauli, Nov 18). Its Mapper test map `openmapper/LordHill.omap` is `LordHill.ocd` as Mapper saved it (@Pauli, Nov 18). In `feature/palette-layers` (e1101c42) and `feature/palette-stack` (0bfdd25e). Its comments take the terms of the glossary (@Pauli, Nov 22): it merges `feature/inks` with its corrected comments (f958e9b7), and 93318721 corrects its own. Full run passed at 93318721 (`wip/linux/opacity-and-blend-mode` at f91592cd, on `base`: Tests 45070697408, Build 45070697372). |
| `feature/inks` | [001](tickets/001-inks.md), [description](prs/001-inks.md) | All criteria met. Full run passed at a75c49aa (`wip/linux/inks`, on `basewithfixes`: Tests 44171873489, Build 44171873441). No existing baseline moves (collecting run 44155029726); the new Skia test `MapperOverprinting` has the baseline `skia_render/hakolaoverprinting.png`, from Tests run 44158232814. It merges `fix/mapper-export-color-numbers`. In `feature/palette-layers` (a0f0ed6f) and `feature/palette-stack` (7135f259). Its comments take the terms of the glossary (efc73eab, @Pauli, Nov 22). Full run passed at efc73eab (`wip/linux/inks` at 3940a96c, on `base`: Tests 45070663257, Build 45070663255). |
| `fix/mapper-export-color-numbers` | [002](tickets/002-mapper-export-color-numbers.md), [description](prs/002-mapper-export-color-numbers.md) | Full run passed (`wip/linux/mapper-export-color-numbers`, on `base`: Tests 44171502072, Build 44171502166). Its test `ExportNumbersColorsByPlace` fails without the fix. In `feature/inks` (a75c49aa), which had the same fix as 91994366. |
| `fix/ocad11-utf8-strings` | [003](tickets/003-ocad11-utf8-strings.md), [description](prs/003-ocad11-utf8-strings.md) | Full run passed (`wip/linux/ocad11-utf8-strings`, on `base`: Tests 44196794627, Build 44196794547). No baseline moves (collecting run 44176064791, of an earlier form of the fix). Its test file is the ISSprOM 2019 symbol set of the Finnish Orienteering Federation, which the federation gives out with no statement about redistribution (@Pauli, Nov 18: little harm in it). In `feature/palette-layers` (e51e395d) and `feature/palette-stack` (e3008657). |

## The instructions until Nov 24

[Handover.md](Handover.md) replaces these instructions. They stay as the record of their time, and some of them are
out of date: for example the list of the checkouts.

- **Read first**, in this order: [../Introduction.md](../Introduction.md) (what NotPurplePen is, and the rules of all
  work), [README.md](README.md), this file, the preface of [Specification.md](Specification.md) (when it binds, and
  which programs are the oracles), [Glossary.md](Glossary.md) for the names, and the ticket of the part at hand.
- **The rules that this work adds.** The tickets are in Finnish, and the other documents in Simplified Technical
  English. The session resolves a matter itself, as well as it can, when the knock-on effects of its choice are not
  unreasonable, and records the choice under "Decisions" as its own (Nov 23). A question for @Pauli comes when the
  decision is his and the session's own choice would not be easy to correct later: one question at a time, with a
  recommendation. It gives options only where the choice is real: the session does not add options only to involve
  @Pauli (Nov 23). When it prepares a ticket, the session asks its questions early, well structured, and does not
  first test and investigate all of the ticket, which in practice implements it before the decisions. After an
  answer, it can go back to the planning and ask again (Nov 23 and 24, "Questions early"). It does not investigate
  `dev` when nobody gave it the task (Nov 23, "The tasks of a session"). Otherwise the session goes on. No push goes to
  `base`, `basewithfixes`, `dev` or `master`; a merge into them needs @Pauli's word. A session does not wait for a run
  whose result no next step needs.
- **The architecture comes first.** feature/multiply-blending is an oracle of the appearance only. The work does not
  read its code, and does not take its way, a layer around the drawing of the symbols, as the model of pass 2. The
  union of a palette entry can stay implicit in the rendering, but its instances cannot be left out (preface and
  section 04 of [Specification.md](Specification.md), @Pauli, Nov 18).
- **Screenshots and exports of the OCAD viewer.** @Pauli provides screenshots of the viewer of OCAD 2020, and its
  drawings exported as PNG images of 600 dpi, when the work needs to know how OCAD draws a file (@Pauli, Nov 18). The
  session gives him the file and tells what to report, as [oracles/ocad-thick-circles.md](oracles/ocad-thick-circles.md)
  and [oracles/ocad-dashes.md](oracles/ocad-dashes.md) show.
- **Where the work runs.** This is @Pauli's machine; no Windows machine exists here. A build or a test counts only
  when it ran in GitHub Actions, on a `wip/` branch. The .NET SDK is `~/.dotnet/dotnet`, outside `PATH`.
- **A cloud session.** A session can also run in a cloud environment of Claude, as the session of Nov 21 and 22 did.
  There it clones the repository itself, and it runs `tools/push-wip.sh` with the path of its clone. `git push` and
  the reads of `gh` work. The proxy of the environment refuses the writes of the GitHub API: it refused the rename
  of a branch (HTTP 403). `tools/push-wip.sh --collect` makes its collecting run with a push, so it needs no write of
  the API ("The collecting run by a push", Nov 23). The cloud environment has no .NET SDK of its own. The network
  access of the session is set on claude.ai under Settings > Capabilities. With `dot.net`,
  `builds.dotnet.microsoft.com` and `api.nuget.org` allowed, `dotnet-install.sh --channel 10.0 --install-dir
  ~/.dotnet` installs the SDK (10.0.404 on Nov 23). The projects of PDFsharp run GitVersion when they build, and its
  LibGit2Sharp cannot open a repository whose config names `extensions.worktreeConfig`, whatever its value.
  `git sparse-checkout` in a worktree sets it. So a local build of `PurplePenCore`, for example of
  `src/Testing/LinuxTestRun`, removes the setting from the config of the clone for the time of the build and sets it
  again after the build. The container of a cloud session can hold the transcript of the session: the session of
  Nov 23 that finished ticket 011 found it in `~/.claude/projects/-home-user/<session id>.jsonl`, and the record
  grows with each call. The archiving of the session is "The archiving of a cloud session" under "Decisions". That
  session cloned the repository with `git clone --filter=blob:none`, made a worktree for each branch, and built
  `Map_Skia.Tests` with `~/.dotnet/dotnet` (10.0.404). A `git log -S` in a partial clone fetches the blobs of the whole
  history, and takes too long. A cloud session runs the local tests in the integration worktree of the branch, with
  `tools/linux-renderings.sh` for `Map_Skia.Tests`, as "Local tests" tells, and not in the worktree of the feature
  branch. A background command
  ends after two hours at most, so the loop that archives the session stops after two hours, and the session starts
  it again while @Pauli lets it archive.
- **The checkouts.** The clone `~/Documents/Projects/NotPurplePen` stays on `docs/process-coordination`: do not change
  its branch. The worktrees are in `~/Documents/Projects/npp-worktrees/`: `palette-stack` holds the branch of the
  epic, and `text-symbol-geometry` the branch of ticket 013. On Nov 23, the worktrees of the earlier branches were
  removed. Their branches stay, and `git worktree add` makes a worktree again. The worktrees whose
  names end in `-int` hold the local integration branches `local/<name>-int`, which are never pushed:
  `palette-stack-int` and `text-symbol-geometry-int`, on `base`. `tools/int-worktree.sh` makes them again from GitHub,
  on `base`, and `REBUILD=1` makes an old branch `local/<name>-int` again.
- **Local tests.** The local tests run in the integration worktree of the branch: `base` with the branch merged in
  (`tools/int-worktree.sh <clone> <branch> <worktree>`), as the tickets tell. A feature branch is rooted at upstream,
  so it does not have the test tools of `base`: the fix that reads the backslashes in the path of a test file as
  separators (b08ed786, `TestUtil.GetTestFile`), `src/Testing/LinuxTestRun` and `LinuxMapModelTestRun`. In the
  worktree of a feature branch, 173 tests of `Map_Skia.Tests` fail on Linux (Nov 23): 171 do not find their files,
  and 2 ask for fonts that Windows carries.
  `Test_MapModel` targets Windows; `tools/run-map-tests.sh` runs its files on Linux, and skips the renderings, which
  GDI+ draws. `tools/int-worktree.sh` merges into each integration branch the fixes of the tests that a run on Linux
  needs and `base` does not have. `fix/case-of-test-file-names` (1973c604) spells four test file names as the files
  are spelled, so that seven tests find their files on a file system that tells the letter case apart. Windows does
  not, so the workflow does not need the fix ("The fixes of the tests in the local runs").

  The local run of `Map_Skia.Tests` is `tools/linux-renderings.sh` in the integration worktree, with the fonts of the
  workflow's Windows machine (`tools/windows-fonts.sh`), and each of its tests passes: a test that fails is a fault
  of the change. The run does not judge an image comparison by its baseline: each image comparison keeps its
  rendering where it differs from its baseline, and does not fail (`TEST_COLLECT_DIFFERENCES`). The run leaves out the
  20 cases of `FontFallbackTests.FallbackFindsAFontFor`, of which 12 need fonts for scripts that the branch `linux`
  of `windows-fonts` does not have, for example Han, Hangul, Devanagari and Ethiopic. At `feature/palette-stack` with
  ticket 012, its 702 tests pass, the 722 tests of the group Skia without those 20 (Nov 23). With ticket 013, its 712
  tests pass. `tools/compare-renderings.py` then compares the renderings and the
  outcomes of the run with those of a run without the change, on the same machine and fonts, as the flattening work
  does (`../Flattening/README.md`). Two runs of the same commit gave the same 73 renderings and the same outcomes
  (Nov 23). `tools/README.md` gives the steps. Do not run `Map_Skia.Tests` locally in another way: its image
  comparisons fail on Linux, as the next paragraph tells. On @Pauli's machine, the repository
  `pauliojanpera/windows-fonts` is in `~/Documents/Projects/windows-fonts`, beside the clone, with its branch `linux`,
  so `tools/windows-fonts.sh` takes it from there: `FONTS_REMOTE=~/Documents/Projects/windows-fonts
  tools/windows-fonts.sh ~/windows-fonts-linux`. A cloud session still clones it from GitHub, as the script does by
  default.

  The baselines of the image comparisons are renderings of the Windows machine, and on Linux 66 image comparisons
  differ from them also with its fonts (Nov 23, at `feature/palette-stack` with ticket 012):
  - 59 differ only in the pixels of their texts, at the edges of the glyphs. FreeType rasterizes the text blobs on
    Linux, and DirectWrite on Windows (`EnhancedTypeface.DrawText`, `DRAW_TEXT_AS_PATHS` is not defined). The texts
    differ also in the fonts whose file has the hash of the Windows machine, for example Cambria and Arial Narrow.
  - 6 draw their maps without the templates or the image objects: `TemplateRendering`, `TemplateRendering2`,
    `TemplateFraction1`, `TemplateFraction2`, `LayoutBitmapObjects` and `Roboto`. The maps name these files with
    Windows paths, for example `C:\Program Files (x86)\Purple Pen\Samples\SampleMap.ocd`.
    `SkiaFileLoader.SearchForFile` finds such a file beside the map by its file name (`Path.GetFileName`), which on
    Linux does not end at a backslash. No branch changes `SearchForFile` (Nov 23). The fixes b08ed786 and 4be634d8
    read the backslashes in the names of the test files only (`TestUtil.GetTestFile`). Ticket
    [038](tickets/038-backslashes-in-referenced-file-paths.md) fixes `SearchForFile` (Dec 5).
  - `FontFallback` needs the fonts of the other scripts.

  The workflow pins the fonts of its Windows machine (`../NotPurplePenProgress.md`, "The Skia tests' fonts", Nov 5):
  the Windows image carries most of them, `.github/ci/environment.json` records them by hash, and the workflow installs
  the rest from the branch `main` of `pauliojanpera/windows-fonts` and checks them against `.github/ci/fonts.json`.
  The branch `linux` holds the 14 fonts of `main`, and in `system/` the 65 fonts of `environment.json` and the four
  fonts that `IsTextFaceInstalled` asks for. Of the 65, 29 have the hash of the Windows machine, and 36 are older
  versions of Arial, Calibri, Comic Sans MS, Courier New, Segoe UI, Tahoma and Times New Roman (Nov 23). A Skia
  comparison allows no difference, so a local rendering is no baseline: each baseline comes from a run in GitHub
  Actions (`tools/push-wip.sh --collect`). The fontconfig file offers no
  Roboto, as the Windows machine of the workflow has none ([014](tickets/014-basic-tests-private-fonts.md)).
- **A collecting run and the run of the push.** A Tests run of a push waits for an earlier Tests run of the same commit
  and takes its result, and a collecting run does not fail on a moved image. So the collecting run of
  `tools/push-wip.sh --collect` has a commit of its own: on top of the wip commit, a commit whose `tests.yml` makes
  its tests collect goes to `experiment/collect-<name>`, where a push runs the tests and makes no package. Its tree
  is the tree of the wip commit apart from the workflow, so the images that it collects are the images of the wip
  commit. A collecting run alone passes only when it wrote no image: no artifact `rendering-differences-<group>`
  holds a `*_actual.png`.
- **The result of a full run.** A full run has passed when its Tests run and its Build run are complete with the
  conclusion `success`, and the log of each group shows that its tests ran and passed. A group can end without its
  tests, for example when it cannot fetch the build. `gh run view <run> --json jobs` gives the jobs of a run, and
  `gh api repos/pauliojanpera/NotPurplePen/actions/jobs/<job>/logs` the log of a job, also while other jobs of the run
  still go on; the lines `Passed!` and `Failed!` give the counts of each test project. A full run takes about ten
  minutes (Nov 23). A session states a result only after it has read it.
- **The choices of a ticket of geometry methods.** Before ticket 012 went to @Pauli again, the session checked its
  choices against the code and the imports, and made the clipping objects by the choices in a test that it did not
  commit. The test compared them with the collector on the maps of the comparison and counted the cases that the maps
  have and do not have. It found that the Mapper import makes nested combined areas and that no map has an area
  border that is a double line, so the structure tests construct them ("The approval of ticket 012"). The questions
  of a ticket come before such a check ("Questions early").
- **Text baselines.** The `CreateOcadFiles` tests of `ControllerTests` compare an `OcadDump` of each course file that
  they write with an expected dump in `src/TestFiles/controller/ocad_create*`. A collecting run does not collect them,
  and `src/Testing/LinuxTestRun` does not run them. A change of the OCAD export that moves them is found by a full run.
- **Line endings.** The sources have CRLF line endings, and git does not change them. Check a changed file with
  `git ls-files --eol`; `tools/crlf.py` gives a file CRLF again. Some sources mix CRLF with lone LFs, for example
  `src/PurplePenCore/CourseLayout.cs` (9 lone LFs) and `CourseFormatter.cs` (2). For such a file,
  `tools/keep-eol.py <committed copy> <edited file>` gives the edited file back the endings of its committed version
  (`git show HEAD:<path>` gives the copy).

## The steps of the work

This section listed the next steps until Nov 24. [Handover.md](Handover.md) gives the next steps.

1. The approved tickets 023 to 026 of pass 1 are done, each on its branch rooted at `feature/palette-stack` ("The
   new tickets of pass 1"), and merged into it (3e98e556). They took the forms, the geometry methods of the point
   symbols and the tests of the old pass 1 where these fit ("The new branch of the epic").
2. Ticket 011, the geometry methods of the line symbols, is done and merged into `feature/palette-stack` (7a03c8f6),
   with the extension of fix 021 before it (1265d519). Its description is `prs/011-line-symbol-geometry.md`, and the
   old description `prs/011-line-geometry.md` stays the record of the old branch. The full run of
   `feature/palette-stack` with it passed (`wip/linux/palette-stack` at 707a1799: Tests 45174857054, Build
   45174857081).
3. Ticket [012](tickets/012-area-geometry.md), the geometry methods of the area symbols and the graphics objects, is
   done and merged into `feature/palette-stack` (903e6bde). Its description is `prs/012-area-symbol-geometry.md`. The
   full run of `feature/palette-stack` with it passed (`wip/linux/palette-stack` at 479c28a1: Tests 45182329069,
   Build 45182328893).
4. Ticket [013](tickets/013-text-geometry.md), the geometry methods of the texts and the rectangles, is done and
   merged into `feature/palette-stack` (86df0a59). Its description is `prs/013-text-symbol-geometry.md`, and the old
   description `prs/013-text-geometry.md` stays the record of the old branch. The full run of `feature/palette-stack`
   with it passed (`wip/linux/palette-stack` at c584d619: Tests 45216549532, Build 45216549723).
5. Ticket [009](tickets/009-pattern-instances.md), the coverage prototypes of the hatchings and the area patterns, is
   done and merged into `feature/palette-stack` (e51b81a2). Its description is `prs/009-pattern-prototypes.md`. The full
   run of `feature/palette-stack` with it passed (`wip/linux/palette-stack` at 473cd25a: Tests 45260756131, Build
   45260756121). The draft 010 comes next ("The order of the drafts", the session's choice). It is written as a ticket
   in the form of ticket 012: the interface of ticket 024, the terms of the glossary, the code names where the glossary
   has no term, and the old work where it fits. The session of Nov 23 asked its questions first ("Questions
   early"), and wrote the ticket on Nov 24. @Pauli approved it on Nov 24 ("The approval of ticket 010"). Ticket 010
   and [ticket 028](tickets/028-palette-cutter-patterns.md), separated from it, are done. Ticket 028 is merged into
   `feature/palette-composition` (bc9a4800), and ticket 010 into `feature/palette-stack` (0d2148b3). The full run of
   `feature/palette-stack` with them passed (`wip/linux/palette-stack` at 78770fb2: Tests 45405076724, Build
   45405076683). Their descriptions are `prs/010-palette-composition.md` and `prs/028-palette-cutter-patterns.md`.
   Of the tickets that ticket 010 names under "Erotetut alatehtävät", only 027 is written.
6. The fonts of the local Linux runs are done ("The fonts of the local Linux runs", "Local tests"):
   1. `system/fonts.json` of the branch `linux` agrees with its files and with `.github/ci/environment.json` of
      `base`: of the 65 fonts of `environment.json`, 29 files have the hash of the Windows machine, and 36 are older
      versions. The 14 fonts of `main` match `.github/ci/fonts.json`.
   2. `tools/windows-fonts.sh` fetches the branch and writes a fontconfig file that offers only its fonts.
   3. With these fonts, 1 of the 64 image comparisons that failed on Linux matches its baseline. 59 image comparisons
      differ only in the pixels of their texts, as FreeType rasterizes them on Linux and DirectWrite on Windows.
   4. `tools/linux-renderings.sh` and `tools/compare-renderings.py` compare the Linux renderings of a change with the
      Linux renderings without it, on the same machine and fonts.

The plan below is the plan of the old branch, in the words of its time. Its parts 2 to 5 stay as the order of the
later work.

The parts come in the order of the two passes of the specification (section 01), so that each part builds the
structure and not only the appearance. Each part builds on the parts before it, so its branch is rooted at
`feature/palette-stack`.

1. **Pass 1 from the geometry methods of the symbols**, in four tickets: the foundation and the point symbols
   ([008](tickets/008-symbol-geometry.md), done, branch `feature/symbol-geometry`), the lines
   ([011](tickets/011-line-geometry.md)), the areas, the combinations and the graphics objects
   ([012](tickets/012-area-geometry.md)), and the texts and the rectangles ([013](tickets/013-text-geometry.md)). The
   tickets 011 to 013 are drafts. The symbols make their clipping objects with geometry methods of their own
   (`Symbol.TryAddClippingObjects`), in place of the collector, and the instances that the collector makes of all the
   symbols (`Map.CollectLayerInstances`) are the oracle. `SymbolGeometryTests` compares the two as structures
   (`LayerInstanceComparison`) on each map of `skia_render`, and the later parts use the same comparison. The old
   drawing code stays as it is, so the drawing does not change. In ticket 011, the model keeps the structure of a
   line in its ideal form, and an encoding converts it for its channel. For a channel whose dash pattern measures the
   euclidean length, the encoding writes a composed dashed line, whose runs it makes from the measure of the model
   (@Pauli, Nov 20). The glyphs along a line repeat with shared shapes, on straight and curved parts alike (@Pauli, Nov 19). On a
   Bezier curve, the glyphs of the OCAD spacing repeat by quarters (@Pauli, Nov 20). Before that, the dashed lines
   were checked against OCAD: [oracles/ocad-dashes.md](oracles/ocad-dashes.md) records the
   samples and the rules of OCAD that they show. The fixes 015 to 020 are merged into `feature/palette-layers`
   before the work on the ticket starts.
2. **Pass 1, the patterns** (sections 02 and 03): [ticket 009](tickets/009-pattern-instances.md), a draft. The hatchings and the area patterns become prototypes
   with their lattice and element transformations, and the elements that a fill mode selects become clipping objects.
   The pass 1 of [ticket 005](tickets/005-layer-instances.md) leaves them out with the internal option
   `RenderOptions.omitHatchingsAndPatterns`. Ticket 009 removes the option and ends the use of the collector as the
   oracle of the tests, and the coverage comparison then compares the colors with hatchings and patterns too. A regular clipped pattern that the options draw with a pattern brush
   gives its lattice in `CreatePatternBrush`. The other patterns place each glyph with a transformation of its own,
   and a pattern that keeps whole glyphs draws them without a clip, as a point symbol draws its glyph. Their lattices
   and element transformations are in the definition of the area (`HatchInfo` and `PatternInfo` of `AreaSymDef`) and
   in the angle of the area object, and the drawing calls do not show them.
3. **Pass 2, the composition by palette entry** (section 04): [ticket 010](tickets/010-palette-composition.md), a draft. It reads the instances only, groups them by palette
   entry, and applies C, α and B once to each group, in the order of the palette. α and B are in the model
   (`SymColor.Opacity` and `SymColor.BlendMode`, [ticket 004](tickets/004-opacity-and-blend-mode.md)), and the
   drawing does not use them yet. For an OCAD map, B = Darken is the larger share of each ink, and not the RGB minimum
   ([oracles/ocad-darken.md](oracles/ocad-darken.md)). Mapper applies α to each shape, so it is not the oracle of α
   where the shapes of one color overlap ([oracles/mapper-opacity.md](oracles/mapper-opacity.md)). A clipping object
   keeps the steps of the transformations that placed it (`Placement`), so pass 2 can apply them as the drawing of the
   symbols did, with the same rounding.
4. **The rendering modes** (section 04): the normal view, the overprinting that the inks simulate, and the
   separations, as color configurations of pass 2. All modes use the same instances. The section "Rajaus" of
   [ticket 001](tickets/001-inks.md) describes Mapper's overprinting simulation, which is the oracle of the simulated
   overprinting of Mapper maps. OCAD applies B only in its PDF export, and not in its own view (the same oracle).
5. **One palette stack for all maps**: the course and the map composite in one stack.

A ticket of a part of the architecture has structural acceptance criteria, and not only criteria of the appearance.
For example: pass 2 does not call the drawing code of the symbols; the drawing target gets only composited groups; a
rendering mode does not change the instances; tests check the instances, their count and their groups, apart from
the rendering.

## Decisions

The decisions of @Pauli and the choices of the sessions, with their dates. A later decision can change an earlier
one, and the later one says so. [Handover.md](Handover.md) gives the decisions that bind the next steps.

- **The tracking of the branches** (Nov 18). The palette-stack branches are tracked here, apart from
  `../NotPurplePenProgress.md`, as long as they are not in `dev`.
- **Tickets and pull request descriptions** (Nov 18). Every branch goes through a ticket and a pull request
  description, also when no pull request is made. A ticket names the fixes and features separated from it under
  "Erotetut alatehtävät".
- **Pass 2 replaces the direct drawing of the palette entries** (Nov 18). When pass 2 is done, the palette entries of
  a map are drawn from the instances only. The normal view is a rendering mode of pass 2. The drawing code of the
  symbols is the source of pass 1, through the collector, until the geometry methods of the symbols replace the
  collector. The notes of the epic
  ([000](tickets/000-palette-stack.md)) tell what the ticket of pass 2 resolves: the compositing of a group, the
  drawing of the templates and the image and layout layers beside the palette stack, and a new base for the
  comparison of the coverage. Only the highlights stay open, and they do not hold back pass 2.
- **The drawing targets of the work** (Nov 18). The drawing targets that matter to this work are Skia, PDF, printing
  and the coming SVG implementation. GDI+ and WPF are legacy, and Direct2D and iOS are not in use: of the drawing
  targets, the application that ships refers to Skia (`Map_SkiaStd`) and PDF (`Map_PDF`) only. Its printing draws the
  pages with Skia on Windows and as PDF on Linux and macOS.
- **The drawing does not use the symbols** (Nov 18). Pass 2 reads the instances only, so the drawing does not select
  the symbols and does not call their code. Only pass 1 uses the symbols. The structure of the passes (Nov 20) changes
  this: pass 2 reads the palette separations, which refer to the symbols, and it does not call the drawing code of the
  symbols (`Draw`).
- **The instances belong to the map** (Nov 18). Pass 1 depends on the map alone, and not on a rectangle or a
  resolution of a drawing. To keep to a rectangle is pass 2's work. How the instances follow the changes of the map
  is for the ticket of pass 2. The approval of ticket 023 (Nov 23) changes this: ticket 023 makes the keeping and the
  invalidation of the derived values by section 03 of the specification.
- **Pass 1 before the patterns** (Nov 18). Two tickets come before the ticket of the patterns: one makes pass 1
  apart from the drawing, and one replaces the collector with geometry methods of the symbols, with the instances of
  the collector as its oracle.
- **The base of the full runs** (Nov 18). The palette-stack branches, the features and the fixes alike, run in full on
  `base`, which holds upstream and the workflows and test tools of the fork. The fixes of `basewithfixes` stay out of
  the runs: pass 2 would conflict with `fix/overlapping-patterns` in `Map.DrawColor`, and the fixes move baselines that
  the work does not touch. A fix that a part needs is merged into `feature/palette-stack`, as
  `fix/ocad11-utf8-strings` is. `tools/push-wip.sh` and `tools/int-worktree.sh` use `base` by default.
- **A full run without a collecting run** (Nov 18). When a change cannot change the drawing, for example because it
  does not touch the code that the drawing runs, its full run is `tools/push-wip.sh` without `--collect`, since the
  images stay as they are. The drafts 008 to 013 tell when this applies to each of them.
- **The geometry methods in four parts** (Nov 18). The replacement of the collector is four tickets, by the kinds of
  symbols: the foundation and the point symbols (008), the lines (011), the areas, the combinations and the graphics
  objects (012), and the texts and the rectangles (013).
- **The old drawing code during the geometry methods** (Nov 18). The old drawing code stays as it is during the
  four tickets, so that the collector collects its calls and stays an independent oracle. The geometry methods are
  written beside it, and the logic that composes a symbol may be in two places.
- **The fixes before ticket 011** (Nov 19). The fix branches 015 to 020 are merged into `feature/palette-stack`
  before the work on ticket 011 starts, so that the old drawing and the collector follow OCAD's rules and the
  comparison stays exact. This changes the decision above for these fixes. The collector stays an independent
  oracle, as the geometry methods are new code.
- **The limit of fix 020** (Nov 19). OCAD's limit for the piece of a dash beyond a vertex is found first from a PDF
  export of the sixth dash sample, whose dashes have coordinates and no pixels. The rule of the fix is chosen after
  that ([020](tickets/020-dash-boundary-at-vertex.md)).
- **The rule of fix 020** (Nov 19). Purple Pen follows OCAD's rule as its PDF exports show it: the vertex next to the
  start or the end of a dash is left out of the dash when the piece between them is shorter than 0.4 times the width of
  a single line; on a double line, the dash of the middle leaves it out for a piece shorter than 0.05 mm, and each
  border then applies the rule of a single line to its own dash with the width of the border
  ([020](tickets/020-dash-boundary-at-vertex.md), [oracles/ocad-dashes.md](oracles/ocad-dashes.md)).
- **The dashed lines** (Nov 18). A dashed line follows the principle that section 03 of the text of Nov 17 of
  [Specification.md](Specification.md) (commit 9bb31ff6) gives for the pattern fills: the basic model is a standard
  dashed line, and the exotic cases, such as the distance metric of OCAD, are split into parts, for a dashed line into
  single dashes. In that section, a clipped pattern fill stays repetitive geometry, and the fill modes that select
  complete elements and the nonperiodic fills become single clipping objects. The decision on the structure of a line
  (Nov 20) replaces this.
- **The composed dashed lines** (Nov 19). A dashed line is a composed dashed line: each part between corner and dash
  points is one periodic dashed line, and the merged dashes at those points and the end dashes of the line are lines
  of their own. The geometry method makes single dashes only where an object cannot be a composed dashed line. This
  makes the decision above specific for the dashed lines (ticket 011). The decision on the structure of a line (Nov 20)
  moves this to the encodings: a composed dashed line is the way an encoding writes a line for a channel whose dash
  pattern measures the euclidean length, and the encoding makes the runs from the measure of the model. The readings
  of Nov 20 change this: the runs are derivations, which `Map` offers the means to make and to keep
  ([Glossary.md](Glossary.md), *malli*).
- **The glyphs along the lines** (Nov 19). The evenly spaced glyphs of each part between corner and dash points are
  one repetition, on straight and curved parts alike: the shared shapes of the glyph, the first position, the step
  and the count. Each glyph turns with the path at its position. The glyphs at the corners, the dash points, the
  start and the end are single placements of the shared shapes, and stretched and diminishing glyphs get shapes of
  their own (ticket 011).
- **The measure of the benefit** (Nov 19). A structure of the instances is of benefit when it lets the rendering
  channels solve the basic cases with an abstraction that they offer (tickets 011 and 013).
- **The dash pattern** (Nov 19). The dash pattern and the phase of a run of a composed dashed line are properties of
  `Stroke`, as `stroke-dasharray` and `stroke-dashoffset` of SVG, the dash pattern of PDF and the dash effect of
  Skia (question 5 of ticket 011).
- **The repetition of the glyphs in the instances** (Nov 19). The repetition of the evenly spaced glyphs is in the
  instance: the path of the part, the shared shapes of the glyph, the first position, the step and the count. So an
  encoding can give it to an abstraction of its channel: the 1D path effect of Skia for any glyph, the dash pattern of
  SVG and PDF for dots and for ticks that are symmetric across the line, and the markers of SVG. Where no abstraction
  fits, the encoding expands it to placements (question 6 of ticket 011).
- **The runs with the OCAD metric** (Nov 19). With the OCAD metric and on the borders of double lines, the runs are by
  segment: the middle dashes of each segment are a run whose pattern is scaled to euclidean by the direction of the
  segment, and the dashes over a vertex are single. A straight segment is a basic case, which the dash pattern of the
  channels solves (question 7 of ticket 011).
- **The dashes on curves** (Nov 19, after the ninth sample). With the euclidean metric, the dashes on a Bezier curve
  are placed by its quarters, as OCAD places them: each quarter has its chord as its length in the measure, and within
  the quarter the dashes are in proportion to the true arc. It is fix [021](tickets/021-ocad-dashes-on-curves.md). The
  runs on a curve are by quarter, and the pattern of a run is scaled by the arc and the chord of its quarter. The
  curves with the OCAD metric stay as they are (question 8 of ticket 011,
  [oracles/ocad-dashes.md](oracles/ocad-dashes.md)).
- **The root of fix 021** (Nov 19). `fix/ocad-dashes-on-curves` is rooted at `fix/ocad-dash-count` (b99067b5), as the
  fix uses the measure of four chords of fix 017. It is offered upstream after fix 017.
- **The merge of fix 021** (Nov 19). `fix/ocad-dashes-on-curves` is merged into `feature/palette-stack` before the
  tickets 011 to 013, so that the composed dashed lines of ticket 011 get the placement by quarters.
- **What a trial build holds** (Nov 19). The trial builds on the site of NotPurplePen tell what is tried. For
  `feature/palette-stack`, the message of the commit that a push of `wip/linux/palette-stack` builds lists the ten
  work branches merged into it last, and the site shows the message under the commit of the build.
  `tools/push-wip.sh` writes the list.
- **The OCAD metric is best effort** (Nov 19). @Pauli: "vuonna 2026 tuntuu melko irrelevantilta käyttää paljon
  voimia käytännössä OCADin 8-version ja sitä vanhempien tukemiseen. OCADin metriikka voidaan siis toteuttaa 'best
  effort'-tyyliin." (In 2026, it seems quite irrelevant to put much effort into the support of OCAD 8 and older in
  practice, so the OCAD metric can be implemented as best effort.) Measurements of it can be made (@Pauli, Nov 19).
  Current OCAD measures the lines with the euclidean metric unless a map has the view parameter `p1`, and Mapper maps
  always do.
- **The text along lines** (Nov 19). Purple Pen measures the text along a line always with the OCAD metric, and so
  does current OCAD, also in a map with the euclidean metric: the PDF export of a sample shows it
  ([oracles/ocad-line-text.md](oracles/ocad-line-text.md)). Mapper maps have no text along lines in Purple Pen.
  Ticket [022](tickets/022-line-text-metric.md) is closed without a fix.
- **The OCAD metric on curves** (Nov 19). In a map with the OCAD metric, the drawing places the dashes, and the glyphs
  at lengths along the line, on a Bezier curve by the model of fix 021: each quarter of the curve has the length of
  its chord in the OCAD metric, and in a quarter the points are in proportion to the euclidean length of the arc. The
  straight segments do not change. So the drawing changes on the curves of the maps with `p1`, and their baselines
  move. This changes the decision on the curves with the OCAD metric (question 8 of ticket 011). The change is an
  extension of fix 021 (@Pauli, Nov 19), and it is not made yet.
  - The measurement: in the PDF exports with the OCAD metric, the model is within 0.013 to 0.096 mm of OCAD's dashes on
    16 curves of the ninth sample and 0.175 mm on its loop, and within 0.008 to 0.034 mm on the curves of the eighth
    sample. Fix 021 fits the euclidean files as well. Purple Pen's present placement is 0.019 to 0.252 mm from OCAD,
    and 0.794 mm on the loop
    ([oracles/ocad-dashes/measure-pdf-curves-metric.py](oracles/ocad-dashes/measure-pdf-curves-metric.py)).
    So OCAD probably places the dashes on a curve by one rule with each metric, and the metric changes only the chords
    of the quarters. The tenth sample confirms the model on long paths of several curves, with straight segments,
    corner and dash points, on a closed path and on three real paths of a test map, and for the spaced glyphs: with
    the OCAD metric, within 0.059 mm of OCAD, where the present placement is up to 0.269 mm off
    ([oracles/ocad-dashes/measure-pdf-paths.py](oracles/ocad-dashes/measure-pdf-paths.py)).
  - The observation: the OCAD metric is a norm whose unit circle is an octagon. Along a direction, it measures a
    euclidean length of 1 as 1.000 to 1.118. On a straight segment, an even euclidean step gives its points exactly.
    On a curve, no euclidean measure gives them, and no transformation of the path does.
  - The reasons: the model is OCAD's rule as far as the samples show it, and it is nearer to OCAD than the present
    placement. Each straight segment and each quarter has an even euclidean step, so each run and each repetition can
    be euclidean, and a channel can draw it with an abstraction of its own. A dash pattern with a table of lengths
    could keep the present placement, but that placement is farther from OCAD, and the 1D path effect of Skia takes
    no table.
  - In the questions 6 and 7 of ticket 011, a vertex was a point of the flattened path, so the dashes and the glyphs on
    a curve with the OCAD metric were single. @Pauli took a vertex to be a corner point that the user puts on the
    curve.
  - [OcadLines.md](../OcadLines.md) specifies OCAD's lines and gives the details of this decision.
- **The repetition of the glyphs on curves** (Nov 20). On a Bezier curve, the glyphs of the OCAD spacing repeat by
  quarters. Fix [021](tickets/021-ocad-dashes-on-curves.md) places them by quarters, as it places the dashes, so the
  quarters have different steps. This changes the decision on the glyphs along the lines (Nov 19) for the OCAD spacing
  (ticket 011).
- **The placements give positions** (Nov 20). Each clipping object has a shape that is drawn, a fill or a stroke, and
  a placement. A placement gives one or more positions, and each position is a point and an angle. A single placement
  keeps one point and an angle. A repetition keeps its path, its first position, its step and its count, and it
  calculates the angles of the positions from the direction of the path with the method of the drawing. Each reader
  asks a placement for its positions, and only an encoding that gives a repetition to an abstraction of its channel
  reads the path and the step. A placement keeps its sequence of steps, and the position is the innermost step. So the
  repetition of the glyphs is a placement, and its parts are usual filled and stroked shapes (ticket 011). In
  `feature/line-geometry`, the repetition is still a kind of clipping object (`RepeatedShapes`).
- **The ideal forms** (Nov 20). The map model keeps the ideal forms. On a curve, the dashes, the runs of dashes and
  the paths of the repetitions are Bezier pieces of the line, as a solid line is. An encoding adapts to its channel:
  where the implementation of the channel does not agree with the model, the encoding itself makes, for example, a
  polyline (ticket 011). In `feature/line-geometry`, they are still polylines of the flattened path. The readings of
  Nov 20 change this: `Map` keeps the ideal forms, and the derivations are practical adaptations of them. The
  derivations keep the dashes, the runs and the paths of the repetitions as Bezier pieces, as polylines or as both, as
  the implementations that the channels choose need ([Glossary.md](Glossary.md), *malli*).
- **The borders of double lines** (Nov 20). The shape of a border is an offset path in its ideal form: the base path
  and the offset. Its stroke is a usual stroke. The dash pattern of an offset path is measured along its base path. So
  the dashes of a border are the dashes of the base path moved aside, as in OCAD, and the runs of a border are the
  runs of the base path moved aside. The rule of the corners of the offset belongs
  to the shape, and the join of the stroke to the stroke. This changes the decision on the runs with the OCAD metric
  (question 7 of ticket 011) for the borders of double lines. In `feature/line-geometry`, a border is a polyline that
  offsets the flattened path.
- **The model keeps the information of the encodings** (Nov 20). When an encoding needs information, the model keeps
  it, and the encoding reads the structure from the model (ticket 011).
- **The structure of a line** (Nov 20). The model keeps the structure of a line in its ideal form, also what PDF and
  SVG cannot describe: the base path, the parts as its pieces and offsets, the measure of the line, the fitted
  pattern of a part, the end dashes and the exceptions of fix 020. An encoding converts the structure for its channel:
  in a basic case directly into a structure of the channel, and otherwise by splitting it. This replaces the decision
  of Nov 18 that the exotic cases are split into single dashes in the instances (ticket 011).
- **Self-supporting vector files** (Nov 20). The goal is that an SVG or a PDF file carries the model. The drawn
  objects are closely linked to the parts of the model, so that the parts of the model are reachable through the
  drawn objects. What the structure of the model lets an object refer to is not duplicated in the drawn objects: they
  use it through references. Then a file can one day be opened in Purple Pen again, and Purple Pen reads the model
  from the file and does not recognize it from the geometry of the drawing. The opening is not in the scope of the
  epic. The epic includes a model that makes it possible: the model keeps its structure in its ideal form, and its
  parts and its shared structures are objects to which an encoding can refer ([000](tickets/000-palette-stack.md)).
- **The conversions of the model** (Nov 20). The model offers the known conversions of its structure into forms that
  the channels can use, as calculations. It does not keep their results. An encoding chooses a conversion that its
  channel can use. The conversions concern the whole model, not only the lines. Conversions of the lines are, for
  example, the runs and the single dashes in the euclidean measure, a table of dashes, repetitions with a euclidean
  step, the pieces of the base path, offset curves, and the expansion into single dashes and placements
  ([000](tickets/000-palette-stack.md), ticket 011). Conversions of the pattern fills are, for example, the placements
  of the elements of an irregular pattern, whose randomness the model keeps as a definition, and a tile of a pattern,
  which the conversion composes from single elements. The structure of the passes and the readings of Nov 20 change
  this: `Map` offers the known channel conversions as means to make derivations from its ideal forms, and keeps their
  results where the shared use of the channels or a cache makes it sensible. An encoding chooses a channel conversion
  that its channel can use, and makes with channel conversions of its own only what no channel conversion of `Map`
  covers ([Glossary.md](Glossary.md), *malli*).
- **The structure of the passes** (Nov 20). `Map` is the source. Pass 1 makes from the map alone the palette
  separations (`PaletteSeparation`) of the symbol separations (`SymbolSeparation`), and their palette cutters
  (`PaletteCutter`). A symbol separation is the triple (`Symbol`, `SymColor`, G). The symbol separations of a palette
  separation that have the same configuration are one palette cutter, the layer instance of the specification. `Map`
  offers the means to make derivations, and keeps them where the shared use of the channels or a cache makes it
  sensible. Pass 2 writes each palette separation as one group. Section 01 of [Specification.md](Specification.md)
  gives the structure, and [Glossary.md](Glossary.md) gives the names.
- **Earlier decisions are negotiable** (Nov 20). The structure of the passes changes the concepts at the base of the
  work, so each earlier decision is negotiable when it is necessary. The structure touches at least the decisions "The
  source of the clipping objects of pass 1" (Nov 18) and "Pass 2 replaces the direct drawing of the palette entries"
  (Nov 18). [Glossary.md](Glossary.md) gives the readings of the decisions of Nov 20 that say "the model" (*malli*).
- **The names** (Nov 20). [Glossary.md](Glossary.md) gives the rules of the names and the names of the concepts.
- **The future of `Map` and the SVG channel** (Nov 21). `Map` and the SVG channel are ported to TypeScript, into a
  browser, where editing functions of the map may also be wanted. The courses also update in the browser as mutations
  of the SVG DOM.
- **The symbol key** (Nov 21). A `Symbol` has a symbol key (`Symbol.Key`), which is its identity. The maker of the
  `Symbol` gives it. In a `Map` that is read from a file or edited, `Map` gives it from a counter whose values it does
  not use again. When an edit replaces a `Symbol`, the replacing `Symbol` gets the same symbol key. The undo restores
  it, and a self-supporting vector file carries it. In the course map, `CourseLayout.RenderToMap` makes it from
  `EventDB`: from the identity of the `CourseObj` that made the `Symbol`, and from the index of the `Symbol` among the
  symbols of that `CourseObj`. So a course map that is made again gives the same symbol keys to the same `CourseObj`.
  The reference of a drawn object also gives the `Map`. The content of the identity of a `CourseObj` is open. The
  basis is the future of `Map` and the SVG channel: the mutations of the SVG DOM need keys that stay the same over the
  edits and over the course maps that are made again. [Glossary.md](Glossary.md) gives the terms.
- **The same configuration** (Nov 21). Two configurations are the same when they give the same coverage: the same
  palette color and coverage prototype, and M₁⁻¹M₂ is a symmetry of G. A normal form decides it: the translation of M
  is reduced into a fundamental domain of the translations that are symmetries of G, and rounded to a fixed precision.
  The union of the clipping objects of a palette cutter is a true union. This answers question 1 of ticket 009, whose
  proposal, the same parameters, is a sufficient condition only. [Glossary.md](Glossary.md) gives the terms.
- **The hatchings and `ManualOnly`** (Nov 21). A hatching is a coverage prototype of its own: stripes, whose
  symmetries include all the translations along the lines (question 3 of ticket 009). In the specification,
  `ManualOnly` is the same as `Always`: M takes the angle and the rotation center of the `AreaSymbol`, and only `Never`
  leaves them out, as the drawing of upstream does. The difference is in the editing (question 4 of ticket 009).
- **The measure of the dash pattern of a pen** (Nov 21). `Stroke.DashPattern` and `Stroke.DashPhase` are in the
  measure of the channels, euclidean along the own path of the stroked shape, and they belong to the runs of dashes,
  which are derived values. The dash structure in the measure of the line is the fitted pattern of a part of a line,
  and not a part of `Stroke`. This settles the dash pattern of question 5 of ticket 011 after the decisions of Nov 20.
- **The channel conversions of the encodings** (Nov 21). `Map` offers all the geometric conversions, and their results
  are forms of `Map`: shapes, strokes, placements and polylines, also the arcs as Bezier pieces. The own conversions of
  an encoding are only the conversions into the vocabulary of its channel and the adaptations to the deviations of its
  channel that no general conversion covers. [Glossary.md](Glossary.md), *kanavamuunnos*, gives the comparison with the
  legalization of a compiler.
- **The encodings and `IGraphicsTarget`** (Nov 21). An encoding writes its channel directly: the SVG encoding writes
  SVG, the PDF encoding the objects of PdfSharp, and the Skia encoding an `SKCanvas`. `IGraphicsTarget` stays beside
  the palette stack. It draws what does not belong to the palette stack: the templates, the highlights and the control
  descriptions, and the old drawing code until that code goes away. So the highlights stay a direct drawing. The
  encoding and the graphics target of one channel share the surface of the channel. The vocabulary of a channel belongs
  to its encoding, and a shared drawing interface would level it to the subset that all the channels share.
- **The identity of a `CourseObj`** (Nov 21). The identity of a `CourseObj`, from which the symbol key of the course
  map comes, is a key that `CourseFormatter` or `TopologyFormatter` gives to it at the place where it makes it: the
  role of the place in the data of `EventDB`, the identifiers of `EventDB` that the place uses, and the `CourseLayer`.
  Each place has a role of its own. The key is apart from the fields that the selection uses (`controlId`,
  `courseControlId`, `courseControlId2` and `specialId`). These fields are associations and not identities: a control
  circle and its control number, or the two parts of a leg that is flagged in part, have the same associations, and
  the map issue point of a leg has none on purpose. The class of the `CourseObj` is not a part of the key, so a whole
  leg keeps its key when it becomes flagged. Its name is `CourseObj.Key`. [Glossary.md](Glossary.md) gives the terms.
- **The division of the specification** (Nov 21). [Specification.md](Specification.md) is written again in the terms of
  [Glossary.md](Glossary.md) and by the structure of the passes, and it is divided as the glossary is. The unnumbered
  opening sections come first. Section 01 gives the structure of the passes as an overview, with figure 1. Section 02
  gives the map side, section 03 the intermediate layer, section 04 the rendering side, and section 05 the transparency
  flattening. The references [1] to [16] come last and keep their numbers. The work has five parts: the opening sections
  with section 01, section 02, section 03, section 04, and section 05 with the references. The new text grows at the
  start of the file, and the old text stays below it until the last part. Until then, the section and figure numbers
  that the other documents give refer to the old text. The last part changes them to the new sections and figures.
- **The selected elements in the specification** (Nov 22). Section 03 of [Specification.md](Specification.md) gives the
  elements that a fill mode selects as derived values of a palette color coverage of a symbol. It does not say to which
  palette cutter they belong, which question 2 of ticket 009 asks. It leaves the composite representations of the
  selected elements to a later refinement, as the text of Nov 17 did.
- **The line breaks of the specification** (Nov 22). [Specification.md](Specification.md) wraps its lines at 120
  characters, as README.md, Progress.md, the glossary, its handover and [OcadLines.md](../OcadLines.md) do. Inside a
  paragraph, a line break is a soft line break, which the renderer shows as a space. So the line breaks show only in the
  source and in the diffs.
- **General words** (Nov 22). A general word, for example *model*, can have its general meaning in the documents, when
  it does not name a concept that the specification defines. Where a general word means a concept that the specification
  defines by another name, the documents use that name. So the preface keeps "not a model of the implementation", and
  the opening sections of [Specification.md](Specification.md) say "architecture" for the architecture that the
  specification defines.
- **The map model in the preface** (Nov 22). In the preface of [Specification.md](Specification.md) and in
  [README.md](README.md), "upstream's map model" is "upstream's `Map` and its consumers", and "the model" is "`Map` and
  its consumers". The consumers of `Map` are the code that draws it: in upstream `MapDisplay`, and through it the
  printing, the PDF and the bitmap export, and in the specification the rendering side.
- **No dates in the specification** (Nov 22). [Specification.md](Specification.md) gives no dates and no attributions,
  also in its preface, as nobody asked for them there. Progress.md gives the decisions with their dates. The citations
  [1] to [16] stay.
- **The name of the architecture and of the work** (Nov 22). The architecture is named after the palette stack, the
  transparency groups of the palette colors in palette order. The palette stack takes the place of *palette layer* in
  the names. The title of [Specification.md](Specification.md) is "Vector graphics architecture of the palette
  stack", and [Glossary.md](Glossary.md) is the glossary of the palette-stack architecture. The work is the
  palette-stack work, in Finnish *palettipinotyö*, its folder is `doc/devdocs/PaletteStack`, and the title of the
  epic is "Palettipino upstreamin karttamalliin".
- **The names of the branches of the epic** (Nov 22). The new branch of the epic gets the name
  `feature/palette-stack`, and its full runs go on `wip/linux/palette-stack`. The old branch, which holds the pass 1
  of 005, 007 and 008, keeps the name `feature/palette-layers`, with its runs on `wip/linux/palette-layers` and its
  trial build in the tag `trial-palette-layers`. The records of the merges into the old branch, and of the branches
  rooted at it, name it. @Pauli renamed the old branch on GitHub to `feature/palette-stack` and back, as the new
  branch takes the name. The proxy of the cloud session refused the call of the GitHub API that renames a branch
  (HTTP 403). The ticket of the epic is [tickets/000-palette-stack.md](tickets/000-palette-stack.md), and the base
  baselines of its runs are in `prs/000-palette-stack-base/`. The brief of the session of Nov 22 let it push only to
  `docs/process-coordination`, and @Pauli decided that this does not bind.
- **The order of the figures** (Nov 22). Section 01 shows the structure of the passes first, as figure 1, and then
  the coverage and the color, as figure 2, so the overview comes before the details. The other figures keep their
  places and their numbers 3 to 8. The labels and the captions of the figures use the terms of the glossary. @Pauli
  left the choice to the session.
- **The motive in the specification** (Nov 22). [Specification.md](Specification.md) states the motive of the work
  in its opening text: the future of `Map` and the SVG channel (Nov 21). The motive guides the implementation choices
  that the specification does not define. Section 02 gives the need of the keys that comes from it, the mutations of
  the SVG DOM in a browser.
- **The choices of the session that stay** (Nov 22). The opening text of the specification names the channels Skia,
  PDF and SVG. Section 01 gives the units in a table and the rules of the structure as a list. Section 02 gives the
  properties of a palette color in a table, and says that G and M do not belong to the palette color. It refers to
  [OcadLines.md](../OcadLines.md) for OCAD's rules of the lines, and section 03 gives the rules of the structure of a
  line that the decisions of Nov 19 to 21 give. Section 04 keeps the SVG examples of the text of Nov 17 in the terms
  of the glossary, with the clipping paths named after the palette cutters. It says that the templates, the image
  layer and the layout layer are drawn below or above the palette stack, and not how. Section 05 keeps the paragraph
  of Nov 17 on the overlaps in one palette color, and section 04 the rule that the union can stay implicit in the
  rendering. These are choices of the session that @Pauli let stand.
- **The references to the sections of the specification** (Nov 22). A reference to a section of
  [Specification.md](Specification.md) without a version names the section of the present text. The decisions on the
  dashed lines of Nov 18, which the decisions of Nov 20 replace, refer to section 03 of the text of Nov 17 (commit
  9bb31ff6), which was in force on Nov 18, and Progress.md, the epic and ticket 011 name that version. The other
  references of the documents and the tickets to the sections name the same content in the present text.
- **The new branch of the epic** (Nov 22). The epic gets a new branch, rooted at d48f4456, where `base` meets
  upstream. The fixes and the features 001 and 004 are merged into it as they are, after the comments of the code of
  001 and 004 take the terms of the glossary. Pass 1 is written again as new commits by the specification. The new
  commits take the forms, the geometry methods of the point symbols and the tests of the present pass 1 where they
  fit. The tickets 005, 007 and 008 are replaced, and pass 1 gets new tickets by the structure of the passes. The
  present branch of the epic keeps the pass 1 of 005, 007 and 008.
- **The done tickets** (Nov 22). The done tickets are corrected too: they take the terms of the glossary, as the
  comments of the code of 001 and 004 do. The tickets 005, 007 and 008 stay as they are: new tickets replace them, and
  they keep the record of the old pass 1 in the names of its code.
- **The approval of the specification** (Nov 23). @Pauli approved [Specification.md](Specification.md) at 4c11a6ea.
  The decisions of Nov 22 record his review of the choices of the session. Pass 1 gets its new tickets by the
  structure of the passes in section 01 ("Next").
- **The new tickets of pass 1** (Nov 23). Four tickets replace 005, 007 and 008, in this order of the work:
  - 023: the intermediate layer and pass 1 with the collector. It makes the coverage prototype with the full coverage,
    the palette color coverages of the symbols, the palette separations, the palette cutters, the forms of the
    clipping objects of the old pass 1 and the derived values. Its oracle is the drawing.
  - 024: the geometry methods of the point symbols. A symbol definition gives the clipping objects of the palette
    color coverages of its symbols, and the shared shapes of a glyph are a derived value of its definition. Its oracle
    is the collector.
  - 025: the symbol key (`Symbol.Key`) in `Map`.
  - 026: the course object key (`CourseObj.Key`) and the symbol keys of the course map, in `PurplePenCore`.

  The branches are `feature/palette-separations`, `feature/point-symbol-geometry`, `feature/symbol-keys` and
  `feature/course-object-keys`. Each is rooted at `feature/palette-stack`: 024 after 023 is merged into it, and 026
  after 025. Their full runs go on `wip/linux/<name>`, on `base`, with `--base-baselines prs/000-palette-stack-base`.
  A ticket is a draft until @Pauli approves it, and the epic lists each ticket that he approves under "Erotetut
  alatehtävät".
- **The blend mode of the drawing** (Nov 23, question 2 of the draft 010). @Pauli: the overprint choice of the course
  appearance chooses the blend mode that the drawing applies, and the chosen mode applies in all the channels. The
  options are: not in use, by palette color (the blend mode B of each palette color, `SymColor.BlendMode`), darken,
  and multiply. Darken and multiply apply to the palette colors marked overprint (`SymColor.OverPrint`) (@Pauli).
  In `base`, the course appearance has only the overprint effect (`CourseAppearance.useOcadOverprint`, the attribute
  `overprint-colors` of the course file). The choice of four options is made in the epic, in the course appearance
  of upstream, with the Avalonia dialog (`CourseAppearanceDialog`) (@Pauli, question 3 of the draft 010). One mode
  gives a different result in each blending color space: in RGB, Darken takes the minimum of each component, and in
  CMYK the larger share of each ink.
- **The dashes shorter than a pixel** (Nov 23, question 4 of the draft 010). @Pauli: the Skia encoding draws a dashed
  line whose gaps are shorter than a pixel solid, as the old drawing does now. The old drawing draws a dashed line
  solid when its gaps (`gapLength` and the secondary gaps) are shorter than the resolution of the drawing
  (`RenderOptions.minResolution`, `LineSymDef.DrawDashedWithOffset`), and the screen and the Skia rendering tests give
  the size of a pixel as the resolution. Pass 1 takes no resolution, and an encoding recognizes no structure, so `Map`
  offers a channel conversion: the clipping objects of a palette color coverage of a symbol without the dashes that
  are shorter than the resolution. The Skia encoding chooses it, and the images stay as they are.
- **The approval of ticket 027** (Nov 24). @Pauli approved [027](tickets/027-ocad-blend-mode-tests.md), the tests of
  OCAD's blend modes and opacity ("More tests of OCAD's blend modes"). Purple Pen writes the samples, @Pauli gives their
  views in OCAD and their PDF exports, and the session measures the structure of each PDF and writes the oracle
  `oracles/ocad-blend-modes.md`. The ticket changes no code, and it comes before the ticket of the PDF encoding.
- **The approval of ticket 030** (Nov 25). @Pauli approved [030](tickets/030-svg-encoding.md), the SVG export in
  the new dev with the base form of the SVG encoding, with the choices of the session ("Ratkaisut"), the names that
  it proposes (`SvgEncoding`, `data-k`, `data-g`, `TransparencyGroup.PatternsWithEachArea` and
  `DrawAreaPatternsAndDashesAsSeparateShapes`), and the permission to record the baselines that it moves.
- **The union form next** (Nov 25). @Pauli: the union form of the SVG is made next after the base form, as it is
  important that it is taken into account at once. So the ticket of the common structure of the vector files with
  the content of `Map` comes after the ticket of the union form.
- **The change of `dev`** (Nov 25). @Pauli: "ok". The session merged the old `dev` (a4213ffc0) into `dev-next` with
  the strategy `ours` (b0221bdff), which keeps the tree of `dev-next` (a777b4aab), and pushed the merge to `dev-next`
  and to `dev`, which moved forward to it. `dev` is now the new dev on the palette stack. The message of the merge
  lists the first 100 of the 118 commits of the old `dev` that `dev-next` did not hold.
- **The scope of the epic and the offering upstream wait** (Nov 25). @Pauli: "Tähän palataan joskus."
- **The edge pixels where the parts of a symbol meet** (Nov 25, on the draft 030). The Skia encoding and the base
  form of the SVG draw each clipping object apart. So at a pixel where the edges of two parts of one symbol in one
  palette color meet, the coverages compose to 1 - (1 - a)(1 - b), and not to the coverage of their union. The
  transparency group does not change this, as it happens inside the group. @Pauli: "Ei tarvitse korjata. Voit
  kirjata tästä asiasta, että tämän seikan oletetaan olevan täysin merkityksetön." These pixels are not repaired,
  and the matter is assumed to be wholly insignificant.
- **The union of an area cluster in SVG** (Nov 25, a question of the session in the implementation of ticket 030).
  @Pauli chose option 1. The clipping path (`clipPath`) of the pattern fill of an area cluster holds a path for each
  area of the cluster, with the fill rule of the area (`FilledShape.FillRule`), and not one path with the nonzero
  rule. SVG clips to the union of the children of a clipping path (SVG 1.1, 14.3), so the region is that of
  `AreaCluster.Union`, which stays in the intermediate layer, and the Skia encoding still clips to it ("The union of
  an area cluster for all channels"). The criterion "Kuviotäytöt" of ticket 030 changes to say so. The union of a
  palette cutter in the union form follows the same model, unless @Pauli says otherwise. The facts of the question:
  - In the case `hakolaoverprinting_overprinted`, the contours of two overlapping areas of a cluster cross in the
    pixel (274, 40), which the union covers by 23 % (the nonzero winding numbers of 16 by 16 samples, the curves in
    16 lines each). With one path with the nonzero rule, Chromium, Firefox and WebKit drew the pixel almost black
    (red channel 50, 56 and 44), and Inkscape 1.4 and the Skia reference drew it light (209 and 207). With a path for
    each area, the three browsers gave 196, 196 and 195, and Inkscape 211. The measurements fit a rasterizer that
    adds the coverages of the edges and limits the sum to 1, which counts the part with the winding number 2 twice.
    The code of the browsers was not examined.
  - With a path for each area, the 196 comparisons of the rendering comparison were in the tolerance. With one path,
    this pixel was 105 levels outside it. The documents of the cases with clusters grow by 0.5 % to 1 %.
  - The geometry is the same: the clipping path of the cluster of that case has 44 contours, 433 lines and 46 curves
    in both forms, in 43 paths with a path for each area.
  - @Pauli asked whether the choice changes the number or the complexity of the cuts of the flattening. It does not:
    both forms hold the same contours. A reader makes one operand of the paths of the areas by orienting the contours
    of each area by their nesting, as `SymPathWithHoles.AddToUnionPathPartList` does, which finds no crossing of
    edges. @Pauli then asked whether an implicit union comes instead, as slow. It does, and in both forms alike: a
    boolean operation that takes the operand must find the crossings of all its contours, also of the contours of
    different areas, to know which parts of the edges bound its region, and so it unites the areas within itself. It
    finds the same crossings as an explicit union, and again in each operation that takes the operand. In phase 0 of
    the flattening work (`../Flattening/Measurements.md`), the builder (`SKPath.OpBuilder`, one `Resolve`) united
    runs of 712 and 687 marks in 9.7 s and 6.5 s, which the union by pairs united in 0.10 s and 0.16 s (question 2),
    and the time of an operation followed the size of its two paths (question 3). How the flattening treats the
    overlaps of the coverages of one palette color is its own design (section 05 of the specification lets them stay
    implicit). The form with a path for each area keeps each area apart, so a flattening that cuts each area without
    uniting them reads the areas directly; one path does not tell which contours belong to which area where areas
    overlap. The union form writes the coverage of a palette color as a clipping path with a child for each filled
    shape. No flattening was run on either form, and the code of Skia's operations was not examined.
- **The choices of the session in the implementation of ticket 030** (Nov 25). By the rule "The session resolves
  matters", the session that made 36c21261d to 595344c55 chose these, which the ticket gives under "Toteutus":
  - The import is one commit (36c21261d), whose message lists the 86 commits of `feature/svg-target` whose work it
    brings and how each conflict with `dev` was resolved.
  - The place of a coverage prototype (`data-g`) is `hatching.<index>` or `pattern.<index>`, after the index of the
    component definition at each level of a combination, the outermost first, each followed by a period: for example
    `2.0.hatching.0`.
  - The course data describes a course object by the text form of its key (`npp:object key="control.1.0.0"`), which
    the symbol keys of its symbols carry with an index (`control.1.0.0/0`, ticket 026).
  - A clipping object tells whether it is a shared shape of a glyph (`ClippingObject.IsSharedShape`), and
    `WithPlacement` keeps it: the encoding writes a use of the shared shapes, and a new shape, such as an arc of a
    circle with gaps, as an element. An area cluster gives its palette cutter (`AreaCluster.PaletteCutter`), as the
    configuration of its pattern fill is that of the cutter.
  - Pass 2 gives a transparency group the pattern brushes that the options ask for (`RenderOptions.usePatternBitmaps`,
    `TransparencyGroup.UsePatternBrushes`), and the Skia encoding draws a pattern brush where its target supports one
    (`Skia_GraphicsTarget.SupportsPatternBrushes`, on by default). Pass 2 first asked the graphics target too
    (`IGraphicsTarget.SupportsPatternBrushes`), and `PaletteStackTests.Pass2DoesNotCallTheDrawingCodeOfTheSymbols`
    found these calls in the full run of bd0c94c3f (1ca7a4ab3).
  - The configuration of a palette cutter refers to its definition with the transformation M of the first palette
    color coverage of the cutter that the document writes, and for an area pattern with M · T(-offset). The normal form
    of M, rounded, scaled the pattern (`rotate(45)scale(1.00000032)`). The digits of its transform are those that its
    tile and the areas that it paints need (S-2), and not those of 8 m: the reach (`SvgPattern.Reach`) is the tile of
    the definition, extended over the bounds of each area that the configuration paints, in the frame of the
    definition (`SvgPattern.ExtendReachOver`).
  - A filled element carries `stroke:none` and a stroked one `fill:none`, as the transparency group carries C as both
    its fill and its stroke. A style that elements share does not go onto a group around a group whose own style
    declares one of its properties. The group of a repeated placement carries no style and merges with no other
    group.
  - A group that opens outside an object closes the open group of a symbol definition, which the end of a run of a
    color closed before the runs gave way.
  - The definition of a hatching holds its lines y = k · spacing whose stripes reach into the square tile as wide as
    the spacing, each from a spacing before the middle of the tile to a spacing after it, so that the tiles join
    without a seam.
  - The reference image of a comparison case is the Skia encoding's drawing of the case's recording, with its clips
    anti-aliased (`Skia_GraphicsTarget.AntiAliasesClips`, off by default), as Chromium anti-aliases a clip path. The
    Skia target of a map case's reference image supports no pattern brushes, so the Skia encoding draws the patterns
    of a map as vectors there: its raster pattern brushes gave moiré against Chromium's patterns (291 pixels in
    `teanwest`).
  - The geometry check (V-10) describes the palette colors from the intermediate layer, as the ticket asks:
    `CallGeometryRecorder` gives the encoding that describes each transparency group. It compares a dash pattern in
    steps of the frame of its element, where the document rounds it to a thousandth of a step: on the page, the
    rounding of the transforms above it made a length of 1 680 steps differ by up to 0.003 steps.
  - The record of a symbol definition (`npp:symbol`) lists the palette colors in which the encoding writes one of its
    coverages.
  - The structure test of the dashes of an offset path uses `cutdoublesides9.ocd`: of the maps of `skia_render`, only
    `cutdoublesides6.ocd`, `cutdoublesides9.ocd` and `Ormeau Map 5000 OCAD9.ocd` have them.
  - The rendering tests register the Roboto faces in each class that draws text in them
    (`RenderingTests.RegisterRobotoFonts`), and `FixedFontSetTests`, which the import brought, registers them again
    after it clears the private fonts (969f20236). In the full run of bd0c94c3f, `RobotoTest` differed from its
    baseline in 774 pixels of texts.
  - The setting for separate shapes keeps its resource key, which the ticket names
    (`CreateSvgCourses_checkBoxDrawAreaPatternsAsSeparateShapes_Text`), and the name of its control in the dialog. Its
    identifiers get the name that the ticket proposes (`DrawAreaPatternsAndDashesAsSeparateShapes`, e9d66b9e9).
- **The two forms of the SVG** (Nov 25, question 8 of the draft 030). @Pauli asked whether the SVG can have two
  forms: the unions of the cutters directly at hand for the flattening, with the outlines designed and built, and in
  the base case the map encoded with separate cutters, which saves the hit layer when no flattening is needed. To the
  proposal of the session, @Pauli: "Kirjaa se ehdottamallasi tavalla." The base form is the default: the
  transparency group of a palette color carries its color C as a style, and the palette color coverage of each
  symbol is its own elements with their pens, a run of dashes with `stroke-dasharray` and a repeated placement as
  uses (question 7). The drawn elements are the targets of the pointer events, so the base form needs no hit layer.
  The union form is an option of the export for the flattening: each palette cutter is one fill of C under a
  clipping path that is the union of the cutter, with the stroked shapes and the dashes as their stroke shapes ("The
  coverage of a palette color in SVG"). The pattern fills, the references and the metadata are the same in both.
  The stroke shape is a channel conversion of `Map` that only the union form chooses. The union form and the stroke
  shape are a ticket of their own after ticket 030, as the Skia abstractions were separated from ticket 010, so
  that the changes of each form are checked apart. So the clipping path of "The coverage of a palette color in
  SVG" is the union form, and not the default output. The session tested in Chromium that a hidden layer of
  `<use>` elements of the shapes of the clipping path, with `pointer-events="fill"` and the symbol keys, takes the
  hit test of the union form, and that a mask does not: the hit test gives the masked fill over its whole
  rectangle.
- **The coverage of a palette color in SVG** (Nov 25, question 8 of the draft 030). @Pauli: the coverage is the
  union ("peitto on unioni"), and question 8 follows the method of the clipping path ("Korjaa 8
  leikkauspolkumenetelmän mukaiseksi"). The transparency group of a palette color holds one fill of its color C, and
  the clipping path (`clipPath`) of the fill is the coverage of the full coverage of the palette separation: the union
  of its palette color coverages, each a filled shape in the clipping path. A stroked shape is in the clipping path as
  its stroke shape, a filled outline, which `Map` offers as a channel conversion, and a run of dashes as the stroke
  shapes of its dashes. A pattern fill is a fill of its own in the group, which the union of its area cluster clips,
  as section 04 of the specification gives it. As the session said before the decision, the runs of dashes are then
  not in the coverage as a pen with `stroke-dasharray` (question 7), and the references of the shapes in the clipping
  path are attributes of each shape, as a clipping path holds no `<g>`. Facts: a clipping path takes the geometry of
  its children without their pens (SVG 1.1, 14.3.5); in PDF a clipping path is not a part of the transparency model,
  unlike a soft mask; FL-8 of the earlier flattening work requires the outline of a stroked line, and phase 0 of that
  work measured the outline of Skia (`SKPaint.GetFillPath`) on a line of 0.35 mm: 0.158 mm wrong at the default,
  0.0044 mm at 40 for each mm, and 0.0006 mm at 400.
- **The flattening of the blend colors and the form of the SVG** (Nov 25, on question 8 of the draft 030). @Pauli:
  "Tätä valintaa ohjaa toiselta puolen tarve mahdollisimman suoraviivaiseen sekoitusvärien litistämisalgoritmiin."
  The form in which the SVG writes the palette colors serves as straightforward an algorithm as possible for the
  flattening of the blend colors. The flattening itself stays outside the epic (section 05 of the specification).
- **The back-references of the drawn objects** (Nov 25, on the draft 030). @Pauli: "ja edelleen on tarkoitus, että
  piirrosobjekteista on taaksepäinviittaukset karttaan niin kuin on keskusteluissa sovittu." The decisions
  "Self-supporting vector files" (Nov 20) and "The symbol key" (Nov 21) and section 04 of the specification give them:
  each drawn object refers to its palette color coverage, and through it to its symbol, its palette color, its
  coverage prototype and its map. The session added a criterion to the draft 030 that gives each reference in the SVG.
  The map, the palette color and the symbol definition come from the hierarchy (`data-m`, `data-c`, `data-s`), the
  symbol from the symbol key of the coverage (`data-k`), and the coverage prototype of a hatching or an area pattern
  from its place in the symbol definition (`data-g`). The pattern fill of an area cluster, which is written once,
  carries the keys of all its symbols as a list.
- **The runs of dashes and the repeated placements in SVG** (Nov 25, question 7 of the draft 030). @Pauli chose option
  1. The SVG encoding writes a run of dashes as one path with the dash pattern and the phase of its pen
  (`stroke-dasharray`, `stroke-dashoffset`). It writes a repeated placement as a group with a `<use>` of the shared
  shapes of the glyph at each of its poses. The setting of the export for a reader that cannot fill an area with a
  pattern also writes the runs of dashes dash by dash, and its text in the dialog changes to say so, with its
  translations. The facts of the question, from tests on @Pauli's machine (ticket 030, "Nykytila"): Chromium and
  Inkscape 1.4 draw markers at all the vertices of a path, dots of dashes of length 0 and dash patterns correctly.
  Scribus 1.6.3 draws a marker only at the start and at the end of a path. It reads the lengths of a dash pattern as
  points, so in the structure of the export, where the content is in steps of 0.001 mm under a scale, dashed and dotted
  lines come out solid. All three draw a `<use>` correctly.
- **The SVG reflects the structures of `Map`** (Nov 25, in answer to the question whether he approves the draft 030).
  @Pauli: "Tarkoitus olisi, että svg:n rakenne heijastaisi mahdollisimman suoraan Mapin rakenteita, jotka on mietitty
  juurikin SVG-tiedostomuodon edellytysten pohjalta." The structure of the SVG reflects the structures of `Map` as
  directly as possible, and these structures are designed on the basis of the requirements of the SVG file format. The
  draft 030 gave as following from the model of "The expansions in the Skia encoding" that the SVG encoding expands the
  runs of dashes and the repeated placements as the Skia encoding does. The session takes from this decision that the
  choice does not apply. How the SVG encoding writes them is question 7 of the draft.
- **The two tickets of the SVG export** (Nov 25, question 6 of the session). @Pauli asked the session to write ticket
  (a) of option 2: `Map_Svg` brought to the new dev with the SVG encoding. So the SVG export is two tickets. Ticket (a)
  brings the parts of `Map_Svg` that stay, and the SVG encoding writes the palette colors in it. Its tests check the
  SVG in Chromium against the drawing of pass 2 with the Skia encoding, the reference that the tests of `Map_Svg` use
  now. Ticket (b) is the common structure of the vector files with the content of `Map`: a new design with its own
  questions, made first for SVG, and the PDF ticket uses the same structure. As the question said, ticket (b) is
  written after ticket (a), and the branches of both are rooted at `dev-next`. The session wrote ticket (a) as the
  draft [030](tickets/030-svg-encoding.md).
- **The revert of the overlapping patterns in basewithfixes** (Nov 25, the question of the session). @Pauli chose:
  the new `basewithfixes` is the present one with one commit that reverts the merge of `fix/overlapping-patterns`
  (`git revert -m 1 ef5cd9cd2`), and not a branch assembled again from `base`. The other merges stay as they ran, and
  the branch moves forward without a rewrite of its history. The palette stack replaces the fix for good (ticket
  028), so the fix is not merged again. With no objection of @Pauli, the session's choice applies: the new dev is
  assembled on `dev-next` from the new `basewithfixes`, and it replaces `dev` on his word with a merge that takes the
  tree of `dev-next` and keeps the history of `dev` (the old `dev` merged into `dev-next` with the strategy `ours`).
- **The new basewithfixes and the new dev** (Nov 25, the question of the session). @Pauli chose: a new basewithfixes
  without `fix/overlapping-patterns`, and a new dev on it, which merges `feature/palette-stack` into the new
  basewithfixes. `Map_Svg` comes to the new dev in the SVG ticket, without the history of `feature/svg-target`, as
  that branch holds the fix (f800a9eee) and builds the union of overlapping areas on it. `feature/multiply-blending`
  does not come to the new dev, as the overprint mode (`OverprintMode`) replaces it. The measurements of the session:
  nothing later in `basewithfixes` touches the files of the fix, and its merge (ef5cd9cd2) reverts without a
  conflict; then `feature/palette-stack` merges into it with 67 conflicts, all baselines (66 images and one JPEG),
  where the present `basewithfixes` gives 107, with `Map.cs`, `SymDef.cs` and `Symbol.cs`. Until the PDF ticket, the
  graphics targets without an encoding (PDF, GDI+, WPF) draw the pattern of overlapping areas once for each area again,
  and until the SVG ticket the new dev has no SVG export.
- **No users** (Nov 25). @Pauli: NotPurplePen has no users. Only trial releases ("beta") have been built. So a gap of a
  dev during the work, such as the SVG export or the patterns of the PDF above, binds no date of the change of `dev`.
- **The SVG before the PDF** (Nov 25, the question of the session). @Pauli: the SVG export comes first, in a ticket
  of its own, before the PDF. The order is: the new dev on the palette stack, with `Map_Svg`; then the SVG ticket,
  with the encoding and the common structure of the vector files with the content of `Map`; then the PDF ticket,
  with the same structure. Until then, the PDF export draws as now. This replaces the order of the next steps, in
  which the ticket of the PDF encoding came next.
- **The form of the vector files** (Nov 25, the question of the session). @Pauli: the PDF export and the SVG export
  have the same form, and both carry the content of `Map`, as the self-supporting vector file of section 04 does. If
  it is needed, a flag leaves the content of `Map` out. He asked in turn whether the SVG export is made first, in a
  ticket of its own, before the PDF.
- **The causes of the moved references of ticket 030** (Dec 3, the question of the session of Nov 25). @Pauli chose
  option A. The criterion "Kuvat ja baselinet" of ticket 030 gets one more cause: the old drawing of the new dev,
  which changed after 1088d1295. The fixes 015 to 021, upstream's d48f445 and the merges of `dev-next` changed it.
  Each of them moved the Skia baseline of the same map area in its own branch, with a full run. The ticket gives the
  pixels of each image by cause, with the commits of the new dev that moved the Skia baseline of the same map area,
  as its description does. So each moved pixel has one of the causes of the criterion, as the decision "The causes of
  the moved pixels of ticket 010" (Nov 24) asks. The old drawing of the new dev moves 383 343 of the 407 377 pixels.
  The other option was to record the references of the old drawing of the new dev in a commit of their own after
  36c21261d, and to run the SVG loop there. That rewrites the branch.
  - Before the criterion is met, the session finds the cause of the five images that no commit explains. Their Skia
    baselines did not move: `isomlines`, `isomlines9`, `isomlines_light` and `isomlines9_light` (81 pixels each), and
    `marymoor11_lowerlayers` (1 pixel). "The edge pixels of five references of ticket 030" (Dec 3) replaces this.
- **The edge pixels of five references of ticket 030** (Dec 3, the question of the session). @Pauli chose option A:
  the moves of the five references are edge pixels, whose cause is not traced, and the criterion "Kuvat ja baselinet"
  is met when the new full run of the tip has passed. @Pauli asked whether the accounting of each pixel makes sense
  for antialiasing, and the session found that the requirement of the earlier entry was its own extension of the
  decision of Nov 24 on ticket 010. The value of an antialiased edge pixel is the share of the pixel that the shape
  covers, so it moves with a shift of a fraction of a pixel, with the tolerance of the flattening of a curve and with
  the way the rasterizer computes the coverage.
  - The measurements: all 81 moved pixels of `isomlines`, `isomlines9`, `isomlines_light` and `isomlines9_light` lie
    on edges, in one region (x 1003 to 1307, y 862 to 948), with a largest difference of a channel of 60 (24 in the
    light ones) on the scale 0 to 255. The one moved pixel of `marymoor11_lowerlayers` lies on an edge, with a
    difference of 13.
  - The other option was to trace their cause.
- **Findings on the union form** (Dec 3, to handle in the ticket of the union form). The quota of the session ran out,
  so these are tasks, and not results:
  - The union form as recorded ("The two forms of the SVG" and "The coverage of a palette color in SVG", Nov 25)
    leaves the union to the reader: its clipping path holds the palette color coverages as filled shapes, and
    `AreaCluster.Union` is one path of all the contours with the nonzero rule. So a flattening that reads it computes
    the union again each time. On Nov 25, @Pauli asked for "the unions of the cutters directly at hand for the
    flattening, with the outlines designed and built". The first question of the ticket is how `Map` builds the union
    of each palette cutter once and keeps it as a derived value. The failed path operations of phase 0 of the
    flattening work are the reason for this work (@Pauli, Dec 3), and the primary objective of section 05 of the
    specification asks the same. The sources answer the question, and the draft 032 gives the work ("The union of a
    palette cutter through Skia", Dec 3).
  - Curves need no handling for a resolution (@Pauli, Dec 3): they are vector geometry, as the edges of the areas are.
    A hairline is not drawn (D-5), and the dashes shorter than a pixel are a channel conversion at the resolution of a
    drawing ("The dashes shorter than a pixel", Nov 23), which an output that is independent of the resolution does
    not choose.
- **The depth reduction on the four-colour route** (Dec 3, the question of the session on the draft 031). @Pauli chose
  option A4. When the map goes to the process inks, the share of each ink in a process channel is reduced with the
  method of that ink, and the bits of the channel are the union of these reductions. The inks with the same method are
  combined before the reduction, as their patterns would put dot on dot. The inks combine into a channel by
  multiplication, 1 − Π(1 − sᵢkᵢ), as the simulated overprinting of the specification combines them, and the union of
  independent patterns gives the same expected value. So the reduction needs no palette color, no order of the inks
  and no map of the methods.
  - The draft held that the shares cannot be reduced apart and united, as the union of two screens of 50 % is about
    75 % and not 100 %. In the model of the inks, 75 % is the value of the channel. 100 % is the sum of the shares,
    which no model of layers of ink gives.
  - A correlation of the patterns of different methods shows where the inks overlap, as a wrong coverage and an
    interference pattern. @Pauli: the overlap is an extreme edge case.
  - The other options were the method of the ink that alone gives the value of the channel, with the order of
    `Map.AllInks` (A2) or the default method (A1) where several inks give it, and the methods of the spot inks only on
    a device that has a channel for them (B). A2 and A1 need a map of the methods in each channel, and an error
    diffusion bound to its region also where inks of different methods meet side by side. The palette order (A3) is not
    an option, as the reduction sees only the ink separations.
- **The stroke shape through Graphics2D** (Dec 3, the first question of the session on the ticket of the union form).
  @Pauli chose option A. Graphics2D gets an interface that gives the stroke shape of a path for a stroke (`Stroke`)
  and a precision, and Skia implements it with `SKPaint.GetFillPath`. `Map` gets the interface as it gets the text
  metrics (`ITextMetrics`, in the constructor of `Map`), so MapModel still refers to no library of drawing but
  Graphics2D. The decision "The coverage of a palette color in SVG" (Nov 25) has `Map` offer the stroke shape as a
  channel conversion, and the decision of Nov 21 does not let the encoding compute it.
  - The precision is a geometric tolerance of the conversion, as the outline of a stroke is an approximation: the
    offset of a Bezier curve is not a Bezier curve. The resolution of a drawing does not give it. Until its correction
    on Dec 3, this entry said that the precision comes from the resolution of the drawing. Phase 0 of the earlier
    flattening work measured the outline of Skia on a line of 0.35 mm: 0.158 mm wrong at the default precision,
    0.0044 mm at 40 for each mm and 0.0006 mm at 400.
  - GDI+ (`GraphicsPath.Widen`) and WPF (`Geometry.GetWidenedPathGeometry`) have a stroke shape of their own, as all
    three implement `ITextMetrics`. In the port of `Map` to TypeScript, CanvasKit, the build of Skia for the browser,
    or a library of JavaScript can give it.
  - The other option was an outline that MapModel computes itself, with the offset curves, the joins and the caps. The
    offset of a cubic Bezier curve is an algebraic curve of degree 10 (Farouki and Neff 1990), so each implementation
    approximates it, and the hard cases are the joins, the caps, the miter limit and the curves whose radius is less
    than half the width of the line.
- **The union of a palette cutter through Skia** (Dec 3, a question of the session on the ticket of the union form).
  The session asked how `Map` builds the union of a palette cutter. Its options were Skia's path operations through
  Graphics2D (A), and a union of polygons on an integer grid with Clipper2, after the curves are made polylines within
  a geometric tolerance (B). It recommended B, as the predicates on an integer grid are exact. @Pauli: polylines give
  wrong shapes ("murtoviivat antavat vääriä muotoja"), and Skia already has the tools for the union. The sources
  answer the question: the specification makes the union a derived value of the palette cutter, "The stroke shape
  through Graphics2D" gives the model in which `Map` gets the geometry from an interface of Graphics2D that Skia
  implements, and the wish of Nov 25 makes the union explicit. So the union keeps the curves of the clipping objects,
  and Skia makes it with its path operations (`SKPath.Op`, `SKPath.Simplify`, `SKPath.OpBuilder`). The draft
  [032](tickets/032-svg-union-form.md) gives the work, which starts from the cause of the wrong union of phase 0.
  - A piece of a Bezier curve is a Bezier curve of the same degree (de Casteljau). So the edges of the union are
    pieces of the curves of the clipping objects, and only the places of the intersections are computed numerically.
    A polyline changes the shape by up to its tolerance, where no approximation is necessary.
- **The causes of the wrong unions of Skia** (Dec 3, ticket 032, `tools/union-probe/`). The brown palette cutter of
  LordHill.ocd has 849 palette color coverages and 2 271 outlines at the tolerance 0.001 mm. United by pairs as phase 0
  united a run, one operation of 2 270 is wrong, at level 7 (318 thick samples at 20 for each mm). The probe reduced it
  and found three causes; the samples check each operation against its operands, each drawn with its own fill type.
  - Two pieces of a contour line, 0.14 mm wide with round caps, meet at (4.30, -98.56). The conics of their caps lie
    nearly on one circle: their centers and radii differ by 0.00001 to 0.00005 mm. `Op`, `OpBuilder` and `Simplify` of
    the two together leave one out (75 875 thick samples at 400 for each mm). With the conics at the joint made
    quadratic, in either piece, or with one piece moved 0.0001 mm, the union is right. Half discs of nearly one circle
    alone unite right, so the case needs the outlines around the caps. `Skia_PathGeometry.Unite` makes all conics
    quadratic within `PaletteCutter.UnionTolerance` (0.0001 mm).
  - The stroker takes the inner side of each join through the pivot and back (`HandleInnerJoin` of SkStrokerPriv).
    `Simplify` of the outline of one contour line (289 pieces) makes its inner side between such spikes a straight
    line. The smallest case is four cubic curves, 0.14 mm wide with round joins (the test
    `StrokeShapeOfAWavyLineUnitesRight`), wrong at each resolution scale from 1 to 4 000 and with each join.
    `Skia_PathGeometry.GetStrokeShape` leaves out the spikes whose ends lie closer than half the radius: their
    triangles lie within the stroke shape. This changed none of the 12 263 stroke outlines of LordHill.ocd and McHugh
    Creek.omap (samples at 40 for each mm), and the outlines of LordHill.ocd then all simplify right.
  - Degenerate strokes: after the two fixes, 4 of the 8 194 stroke outlines of McHugh Creek.omap still simplify
    wrongly. They are cliffs with flat caps and miter joins; one is a closed loop of 0.15 by 0.08 mm with a pen of
    0.2 mm, which gives no result. @Pauli: a path shorter than a reasonable minimum length can be left out, as OCAD
    does; the limit is to be measured in OCAD (Dec 3).
  - The results of the path operations fill under the even-odd rule, and their holes need not wind against their
    outlines. Without a turn of the holes, the holes and the insides of closed contour lines were filled, which the
    first checks of whole palette cutters took for faults of Skia. `ToWinding` (AsWinding) does not find the nesting
    where two contours touch at a point, as those of a union can: the union of all 2 271 outlines of the brown palette
    cutter of LordHill.ocd was right under the even-odd rule (0 thick samples) and wrong after `ToWinding` under the
    nonzero rule (186 227). `Unite` turns each contour by its depth, the number of the other contours that contain a
    point of it (`OrientForNonzero`).
  - Tight curves: the stroke shape of a closed cliff of McHugh Creek.omap (206.1: 180 cubic curves, a pen of 0.2 mm,
    flat caps and miter joins), which turns tighter than the radius of its pen, simplified wrongly without a failure:
    `Simplify` closed a contour with a straight line 24 mm long and 2.6 mm from the edges, and the union of the black
    palette cutter differed at 7 805 thick samples. Four of its curves are the smallest case (the test
    `StrokeShapeOfATightCurveUnitesRight`): its simplification was wrong as it was, turned by 90 degrees, with each
    join and at each resolution scale from 100 to 4 000, and right turned by 180 or 270 degrees, reflected or
    reversed. 3 of the 12 049 outlines of the black of McHugh Creek.omap, all closed cliffs, simplified wrongly so.
  - Each path operation is checked (`Skia_PathGeometry.Operate`; ea31cb05, e20c0992, 0b60d560): each line of its
    result lies within a hundred tolerances of the edges of its operands (`Boundaries`). The path operations make
    short pieces of curves lines, up to 0.00225 mm from their curves in the black of McHugh Creek.omap, and the lines
    with which they closed contours wrongly lay 0.1 to 2.6 mm from the edges. An operation that gives no result, or
    one that the check refuses, is done again with its operands under each symmetry of the square, the quarter turns
    and the reflections, which take floats to floats exactly, and its result is taken back. Where none holds, the
    operation gives no result: the union of two parts of the yellow of TeanawayValley.ocd closed a contour with a line
    17 mm long under each symmetry, in both orders and with the operands reversed. Then `PaletteCutter.Union` unites
    the group by halves, each half the same way down to single outlines, which stay as they are (`UniteOrKeep`,
    43b1c348), and keeps two halves that no union takes side by side. A half that is a union winds 0 or 1 under the
    nonzero rule, so the union holds the points of both, but is not explicit there. An outline that stays as it is can
    wind negatively, or be under the even-odd rule, and then a half beside it can take its points out.
  - The check of all palette cutters (`UnionProbe.dll all <map> 20`, Dec 3, at 0b60d560): all 32 of LordHill.ocd and
    all 20 of McHugh Creek.omap unite right, and the yellow of TeanawayValley.ocd, which differed at 2 816 thick
    samples. The check of TeanawayValley.ocd was cut at its time limit of 58 minutes in the brown, whose 10 828 of
    11 068 outlines are one group (1.18 million points), and that of teanaway.omap by a restart of the container.
  - The other options were: an operation with its operands turned by quarter turns, kept where the turns agree (the
    outline of the contour line was wrong at all four turns, and two of them gave the same wrong result); leaving out
    all spikes (it changed 32 outlines of short dashes with bevel joins); a check of the lengths of the pieces next to a
    spike (the stroker writes very short lines at the joins, so it kept the spikes that fail); leaving out the pieces
    of length 0 (no effect); the simplification under the even-odd rule (it leaves out where a stroke shape overlaps
    itself); each outline turned so that its area is positive (an outline of the brown of LordHill.ocd gave no result
    turned the other way); a coarser resolution scale of the stroke shapes (scales below 100 simplified the smallest
    case right, with an outline farther from the stroke than the tolerance); the check within ten tolerances, which
    refused right results; and keeping the result of an operation as it was where no symmetry holds, which kept the
    wrong union of the yellow of TeanawayValley.ocd.
- **The approval of ticket 032** (Dec 3). @Pauli approved [032](tickets/032-svg-union-form.md), the union form of the
  SVG with the union of a palette cutter and the stroke shape, with the choices of the session and the names that it
  proposes (`PaletteCutter.Union`, `IPathGeometry`). The choices of the session: the outlines of the glyphs of a text
  run come through the same interface, the conics of Skia are written as elliptical arcs, and the explicit union of
  the areas of an area cluster clips its pattern fill in the union form. Its branch is `feature/svg-union-form`, rooted
  at `feature/svg-encoding` unless ticket 030 is in `dev` already.
- **The failure of ticket 032** (Dec 3). @Pauli: the 58 minutes are too much when no success has been seen ("tuo 58
  minuuttia on liikaa, kun onnistumista ei ole nähty"). So ticket [032](tickets/032-svg-union-form.md) failed: the
  union of the brown of TeanawayValley.ocd did not finish in 58 minutes, and its criterion "Unioni on oikea" is not
  met. The duration goes to the draft [033](tickets/033-union-duration.md): first its trend on smaller and simpler
  maps ("kestoa pitää testeissä selvittää ensin pienemmillä ja yksinkertaisemmilla kartoilla, jotta saadaan
  trenditietoa"), then the methods that may shorten it. A duration of tens of minutes on a real map is acceptable when
  the union finishes ("ei haittaa vaikka kartan työstöön menisi tositilanteessa kymmeniäkin minuutteja aikaa, kunhan
  tulisi tehdyksi"). The other option was to run the check of the maps of Teanaway to the end without a time limit.
  - The methods of the draft come from the session's answers of Dec 3: Adobe's flattener divides only the regions
    where transparency acts and rasterizes the complex ones, and a RIP renders live transparency at the resolution of
    the device; tiles that cut the outlines leave seams on the union that are no pieces of the clipping objects; tiles
    as an index group the outlines by the real crossings of their edges; and a long line cut where no other outline
    comes near joins again without seams, as both pieces hold the same edge of the cut.
- **The choices of the session in the draft 033** (Dec 4). @Pauli asked the session to finish the draft
  [033](tickets/033-union-duration.md) for its implementation. By the rule "The session resolves matters", the session
  chose these, which the draft gives with their reasons under "Istunnon ratkaisut luonnoksen viimeistelyssä":
  - The source of Skia (the branch `chrome/m119`, which SkiaSharp 3.119 builds) gives the cost of its path operations.
    They compare each pair of lines and curves of two contours whose bounds overlap, and they find the windings with
    rays across all the contours ahead of each ray. So the union of a cluster grows as the square of its size, and
    the fix gives the path operations small clusters only.
  - The cut of a stroke shape goes with the outline clusters by meetings. In the clusters by bounds, the pieces of a
    cut are in one cluster, and the union by pairs makes the long contour again.
  - The cut divides the stroke shape across its band, and not the path, so that both pieces have the same cut edge.
  - The assembly of the union leaves out each contour of a cluster that lies inside the union of another cluster. The
    draft joined the unions of the clusters side by side, which is right under the nonzero rule, but not explicit where
    a cluster lies inside another: a mistake of the session of Dec 3, corrected.
  - The clusters, the order, the cut and the assembly are parts of `PaletteCutter.Union` in `Map`, and their geometry
    is in Graphics2D. The path geometry (`IPathGeometry`) still gives only the path operations of a graphics library,
    as the decisions "The stroke shape through Graphics2D" and "The union of a palette cutter through Skia" give it.
  - The terms of the draft are in [Glossary.md](Glossary.md): *ääriviiva*, *silmukka*, *ääriviivaryväs*,
    *ääriviivahakemisto*, *polkuoperaatio*, *polkuoperaatioiden tarkistus*, *unioni pareittain*, *vapaa kohta*,
    *kynänjäljen katkaisu*, *katkaisujana* and *unionin kokoaminen*. The draft said *ryhmä* and *reuna* alone, which
    are not terms.
- **The draft 033 without series of measurements** (Dec 4). @Pauli did not ask for series of measurements, and he does
  not want them. His words of Dec 3 ("kestoa pitää testeissä selvittää ensin pienemmillä ja yksinkertaisemmilla
  kartoilla, jotta saadaan trenditietoa") mean that the fix is tried first on small and simple maps, and then on the
  large ones. He accepted the proposal of the session ("ok"): the draft makes the fix, that is the outline clusters by
  meetings, the cut of a stroke shape and the assembly of the union, records the duration of each run that it makes,
  and is done when the union of the four maps of phase 0 finishes and is right. The trend of the current union, its
  sum Q of the products of the sizes of the contours, the runs with and without the check, and the comparisons of
  the methods are out of the draft. So is the Z-order: @Pauli objected to a method that does not help, and the top
  level of the union by pairs gets all the contours of a cluster in any order.
- **The approval of ticket 033** (Dec 4). @Pauli approved [033](tickets/033-union-duration.md), the outline clusters
  by meetings, the cut of a stroke shape and the assembly of the union, with the choices of the session and the terms
  that it proposes ("hyväksyn"). Its branch is `feature/union-duration`, rooted at `feature/svg-union-form`
  (0b60d560).
- **The choices of the session in the implementation of ticket 033** (Dec 4). By the rule "The session resolves
  matters", the session that made 27269719c to df43a9404 chose these, which the ticket gives under "Istunnon ratkaisut
  toteutuksessa":
  - The distance of the meeting is 0.05 mm (`PaletteCutter.MeetingDistance`). The check of the path operations keeps
    each line of the union of a cluster within 0.01 mm of the outlines of the cluster, so the contours of the unions of
    two clusters lie more than 0.03 mm apart and do not cross.
  - The cut takes an undashed stroked shape of a `PathShape` or an `OffsetPathShape` whose single placement rotates,
    reflects, scales evenly and moves, and whose path is one figure at least 10 mm long. A cut is at the middle of the
    line or the curve of the path at each multiple of 5 mm of its arc length (`StrokeShapeCut.Spacing`), or at the
    middle of a later one within half the spacing, where the position is free.
  - A position is free when no other outline and no other part of the stroke shape comes within 0.15 mm of its cut edge,
    three distances of the meeting, and the band crosses the line of the cut edge there twice only. The meetings of the
    pieces within that distance of a cut edge are not counted.
  - The ends of a cut edge keep 0.001 mm off the ends of the line or the curve that they divide, as the path operations
    of Skia take points a few units in the last place apart as one point.
  - A cut edge that the assembly cannot join makes its two clusters one, united from its outlines, and the assembly
    begins again.
  - A path operation that no symmetry of the square makes right is done again scaled by 2, 1/2, 4, 1/4, 8 and 1/8, which
    take floats to floats exactly.
  - The check of the path operations also checks the fill: a point 0.01 mm on each side of the middle of each line and
    curve of the result lies in the result exactly when it lies in an operand, or in a difference exactly when the
    difference fills it. A side is refused only where the point at 0.02 mm disagrees too. A result of more than 4 096
    lines and curves is checked at 4 096 of them, evenly spread.
  - An outline that no union takes is kept beside the union of the others less it, or the union of the others less the
    outline beside it, so that the two do not overlap. Where neither difference holds, the two are kept side by side.
  - The proposed names: `OutlineIndex`, `PathCurves` and `GraphicsPathSegment` in Graphics2D, `StrokeShapeCut` and
    `UnionAssembly` in MapModel, and `PaletteCutter.MeetingDistance`, `PaletteCutter.AddOrKeep` and
    `IPathGeometry.Subtract`.
- **The palette-stack branch is closed** (Dec 4, the question of the session). @Pauli: `feature/palette-stack`
  (0d2148b3) has become the new dev: it was merged into `dev-next`, which became `dev` on Nov 25. It takes no new parts.
  `Map_Svg` was the predecessor of the palette-stack work, through which the need of the palette stack was found, so it
  comes into `dev` directly (ticket 030), and not first into the palette-stack branch only to be merged into `dev` at
  once. The work on the palette stack and on `Map_Svg` is the fork's own, as both are far from upstream: its branch is
  rooted at `dev`, and its full run is a `wip/linux/<name>` that is `dev` with the branch merged in (`--base dev`).
  Other work follows the rule of Nov 14 (`../NotPurplePenProgress.md`, "Where a feature is developed and run"). On the
  same model, which the session stated with the question, `feature/svg-target` closes when ticket 030 is in `dev`, and
  `SvgTargetProgress.md` then becomes history. Until then, no new work goes to it. This replaces "The base of the full
  runs" (Nov 18) and the root where `base` meets upstream for the branches of the work. The question came up because
  `../NotPurplePenProgress.md` gave a feature a full run on `basewithfixes`, and this folder gave the next ticket a
  branch on `dev`.
- **The merge of tickets 030, 032 and 033 into dev** (Dec 4). @Pauli tried the SVG export from the trial package
  4.0.438.220 ("4.0.438.220 näytti visuaalisesti toimivan hyvin ja unionimuotoinen svg-vienti valmistui kohtuullisessa
  ajassa"), and chose to merge now ("ok yhdistetään nyt, niin saadaan pakettia kasaan"), as the results of ticket 033
  gave him faith in the palette-stack work. The session merged `feature/svg-encoding` (b6c8001f4) and then
  `feature/union-duration` (383374cb7) into `dev`. Their trees are those of the full runs 47126087786 and 47371852615,
  so no new full run was made. @Pauli accepted the choices of the session for three criteria of ticket 032: the curves
  are kept, as they are not made polylines, though the conics come as quadratic Bezier curves within 0.0001 mm ("Eikö
  tämän voi ymmärtää niin, että käyrät on 'säilytetty' kun niitä ei ole kategorisesti muutettu murtoviivoiksi?"); one
  pattern fill under the union of a palette cutter gives the lines of the fills by area clusters; and the hit layer
  takes `pointer-events:painted`. The comparison of the union form in Chromium and the translations of its setting go to
  a ticket of their own, rooted at `dev`. `feature/svg-target` is closed, as ticket 030 brought `Map_Svg` into `dev`
  ("The palette-stack branch is closed").
- **The approval of ticket 034** (Dec 4). @Pauli asked why the session had gone on to other work while the rest of
  ticket 032 had no ticket. The second half of option A, which he chose for the merge of tickets 032 and 033, was a
  ticket of its own for the rest. The session merged, left the ticket unwritten, put it after the ticket of the vector
  files on its own, and offered that ticket instead. @Pauli: "Kirjoita tiketti ja ota se työn alle. Kyllä se on aika
  selvää, mitä siitä puuttuu. Se mitä 032:sta jäi tekemättä." So ticket [034](tickets/034-svg-union-form-finish.md) is
  approved, and it is under way on `feature/svg-union-form-finish`, rooted at `dev`.
- **The stroked paths of every length in the union** (Dec 4, the question of the session in ticket 034). The
  comparison of the union form in Chromium (SVG loop 47437691105) found the cross lines of fences, the shortest dashes
  and the ticks of contour lines missing from the union, which the Skia encoding draws: the union left out each stroked
  path shorter than 0.5 mm (`PaletteCutter.ShortestStrokedPath`), glyph parts and dashes too. @Pauli's decision of
  Dec 3 ("The causes of the wrong unions of Skia") let a path shorter than a reasonable minimum length be left out, as
  OCAD does, with the limit measured in OCAD. The session of ticket 032 chose 0.5 mm without measuring it, applied it
  to every stroked path and to the comparison of the tests (1ff6903b), and its code comment and ticket 032 gave the
  limit as @Pauli's decision. @Pauli chose option A, every stroked path in the union, over a limit measured in OCAD
  (B) and 0.5 mm (C): "A. Pelkään vain että sieltä löytyy sitten muuta korjattavaa. Tuo pituusfiltteri on joka
  tapauksessa ihan väärässä kohdassa - sen pitäisi olla siellä missä symboleja tuodaan kartalle." A filter of short
  paths belongs where the symbols come into the map, not in the union.
- **The known differences of the union form** (Dec 5, ticket 034). Ten cases of the union form stayed outside the
  tolerance of the union form at lines 0.01 mm wide, and 0.03 mm in `frametext2`, a fifth of a pixel wide or less in
  their images, which Chromium covers more faintly than the reference strokes them, or not at all. @Pauli: "joka
  tapauksessa enintään 0,01mm leveiden viivojen erot ovat suunnistuskartalla täysin merkityksettömiä", and "nämä
  tapaukset kirjataan tunnettuna erona". The session took `frametext2` in with the other nine, as the decision named the
  ten cases.
- **The choices of the session in ticket 034** (Dec 5). By the rule "The session resolves matters", the session chose
  these, which the ticket gives:
  - A known difference is set apart as the browser check sets its documents apart (`SetApartDocument`): the case is
    still compared, ends as ignored, with its reason, while its image differs by no more pixels than when it was set
    apart and it passes the other checks, and fails once it matches or differs by more. The reason goes to the results
    of the loop as `known-differences/<name>.txt`. The report of the loop (`.github/scripts/report-svg-loop.ps1` on
    `base`) does not know the known differences, and counts them among the tests that did not run.
  - A case of the union form is compared with the reference image of its case in the base form. The union form has no
    reference images of its own.
  - The tolerance of the union form (`PixelTolerance.UnionForm`) has the edge levels of the tolerance of text, 80.
  - The check of a path operation takes a point on each side of the longest piece of each contour of each operand,
    however short the piece is (`Skia_PathGeometry.ContoursHold`).
  - The translations of the setting use the term of transparency flattening that the graphics software of each
    language uses, as `../Translations/terms.csv` has no word of the text.
- **The merge of ticket 037 into dev** (Dec 5). @Pauli tried the trial package 4.0.457.220: "Kokeilu tehty, toimii.
  Yhdistä haara deviin." The session merged `feature/one-palette-stack` into `dev` without a conflict (b3ba3c92), whose
  tree is that of the full run 47523884837.
- **The choices of the session in the implementation of ticket 037** (Dec 5). By @Pauli's word of the approval and
  the rule "The session resolves matters", the session resolved these questions itself:
  - `Map.Draw` draws the palette stack of its map, with the templates of the map, so that pass 2 has one way: the color
    range of the render options selects a part of the map, and a template that is a map is a block of the stack there
    too. The rendering tests of upstream keep the color range.
  - The settings of a map of the stack are the intensity, the antialiasing and the overprint mode. A setting that is
    null leaves the graphics target or the options of the drawing as they are, as in the stack of `Map.Draw`.
  - `MapDisplay` keeps the stack of its last drawing and makes a new one when the maps, the lower palette colors of the
    course, the OCAD id of the place or the settings of a drawing are other. It writes the background map while it makes
    the stack, as the drawing does, since the stack loads the templates.
  - A template that cannot be loaded, and a map past the depth of the templates, are entries beside the stack that draw
    nothing; a target that keeps the structure of what it draws still gets each as a map, as before.
  - A deferred drawing, as the print preview records it, keeps the palette colors of the stack for the playback, as the
    color range no longer selects them.
  - The drawing differs from the four calls of `MapDisplay` only where the tests do not reach. Without a palette color
    of the OCAD id of the place in the background map, there is no place, and the course is one layer on top: the old
    drawing drew four layers, the third of them empty, so the SVG export now writes the map as one part and not two,
    with the same appearance. With a bitmap or a PDF as the background map in upper/lower purple blending, which
    `Controller.ChangeMapFile` prevents, the old drawing left the other palette colors of the course out, and now the
    whole course is on top. A course map made before its place was set has its lower purple above the white-out, and
    the old drawing drew the whole course twice; now the lower purple is above the place by its role. Without a course,
    the old drawing pushed and popped the antialiasing of the course layers around nothing, and an empty slice makes no
    calls.
- **The approval of ticket 037** (Dec 5). @Pauli approved the draft [037](tickets/037-one-palette-stack.md) as a ticket,
  with the choices of the session and the names that it proposes: "hyväksyn ja tietenkin speksi ja sanasto korjataan
  myös". So section 02 of the specification and the glossary entry of the template (`TemplateInfo`) say that a
  template that is an OCAD or Mapper map is a `Map` of its own, whose palette colors are in the palette stack as one
  block below or above the palette colors of the map whose template it is, and that a template that is an image is
  beside the palette stack; sections 03 and 04 say the same of the templates that are images. The other option was the
  approval with the specification as it was, whose words "They are drawn beside the palette stack" covered all the
  templates.
- **The palette stack as one order of palette colors** (Dec 5). @Pauli asked whether the course has a palette stack of
  its own in `dev`, and whose the technique of the ranges of colors is. The session found that each `Map` writes its
  own stack (`Map.WritePaletteStack`), and that the ranges by OCAD ids (`RenderOptions.colorBeginDrawExclusive`,
  `colorEndDrawInclusive`) and the four calls of `MapDisplay` are upstream's (d48f4456), which NotPurplePen split into
  layers (`MapDisplayLayer`) and made pass 2 follow (`Map.SelectColorsToDraw`). @Pauli found it a weak concept already
  upstream. The session proposed that the unit of the composition is the palette color: the stack is one order of
  palette colors, which the lower colors of the course, given by `CourseLayout`, enter above a palette color of the
  background map, built once from the present settings of the course appearance, and the layers of the display and
  the parts of the SVG are its slices. No new setting comes: the stack can hold any order, and the settings give the
  orders that a user can choose. @Pauli: "Okei, tämä kuulostaa hyväksyttävältä ratkaisulta." He asked the session to
  correct the glossary and to write the draft 037 again. The session also corrected a fact that it had stated wrongly:
  the OCAD export of the courses does not add the colors of the course to the color table of the background map; it
  writes the course as a file of its own with the background map as its template (`OcadCreation`, `AddTemplateToMap`),
  so the place of the lower purple is not kept there. The glossary entry of the template (`TemplateInfo`) now says
  that the templates of a drawing are those of the background map, and that a template that is an OCAD or Mapper map,
  not only an OCAD map, is a `Map` of its own (`Skia_FileLoader.CheckFileKind`). The specification says the same as
  the old entry in section 02 ("An OCAD template is a `Map` of its own"); a change of it is @Pauli's.
- **The background map and the support of several maps** (Dec 5). @Pauli named the confusion of the concepts: "Purple
  Pen sisäisesti piirtää radan erillisenä Mapina, joka liitetään taustakarttaan renderöinnissä. Eli tavallaan
  PurplePenissä on tuki useille kartoille, muttei useille taustakartoille. Ja monikarttatuella minä tarkoitan juuri
  tukea useille taustakartoille - ja sitä ei toteuteta nyt, mutta tiketissä huolehditaan, ettei myöhempi toteutus
  esty." The session added *taustakartta* (background map) to the glossary with his words, and the draft 037 uses it:
  the place of the course is a palette color of the background map, so a later support of several background maps can
  give each its place.
- **Question 1 of the draft 037** (Dec 5). @Pauli chose option 1, the event keeps the place of the course for each
  map, and asked whether it belongs rather to a later ticket that adds the support of several maps: "joo 1, mutta
  olisiko tämä paremminkin mahdollisen myöhemmän monikarttatuen lisäävän tiketin vastuualaa?" The session split it so:
  the draft 037 makes the stack take the place for each map, and the place of the one map of the event comes from
  `CourseAppearance.mapLayerForLowerPurple` as now. The storage of the place for each map in the event, its default
  and its confirmation, and the map whose purple gives the tone of the course (`useDefaultPurple`,
  `FindPurple.GetPurpleColor`) belong to the support of several maps. The other option was the place from the course
  colors of the map itself only. The session also noted that the setting does not name the color of the course: it
  names the palette color of the map above which the lower layer of the course is drawn, and the tone of the purple
  comes from the purple of the map.
- **The plan of the draft 037** (Dec 5). After question 1, @Pauli asked the session to go on ("jatka"). The session
  planned the rest of the draft from the code: `MapDisplay` draws four layers (`MapDisplayLayer`) with ranges of
  colors by OCAD ids, so the order of one map and the course is already the order of one stack, but no structure holds
  it. The draft makes the stack a structure of `MapModel` with the place for each map, and the drawing does not change.
  It found no other question for @Pauli, so the draft waits on his approval. Its choices are in the draft. @Pauli
  asked whether the session understood that the support of several maps is not built now: the draft had a criterion
  that a test builds a stack of two maps. The session took the criterion out, as the stack only must not assume one
  map, and the application gives it the one map of the event. @Pauli then asked the session to go through the draft
  and to take out the assumptions that it implements the support of several maps. The draft now gives the place as a
  palette color of the map, not as a place for each map, it has no choice about maps whose drawing areas do not
  overlap, and the measurement of the four maps is in "The draft 037" below.
- **The draft 037** (Dec 5). After @Pauli chose option A, the session wrote the draft
  [037](tickets/037-one-palette-stack.md) of one palette stack for all the maps. By "Questions early", it asked
  question 1 before it planned the rest: where the place of the course in the palette order of each map comes from. A
  local test measured the place that `FindPurple.FindLowerPurpleHelper` gives in four test maps: `LordHill.ocd`, 43
  colors, OCAD id 18 "Purple transparent" at position 38; `Hakola malli.omap`, 75 colors, 24 "Alempi violetti
  ratapainatukselle" at 49; `Madrona.11.ocd`, 161 colors, 327 "Purple transparent" at 82, each a lower purple of the
  map itself; and `Lake Sammamish.ocd`, 32 colors, 13 "White for green" at 17, by the rule. The id of one map names
  another color or none in the others: 18 of `LordHill.ocd` is "Musta 50% - Aluekohde" in `Hakola malli.omap` and
  "Purple 20%" in `Lake Sammamish.ocd`, and is not in `Madrona.11.ocd`.
- **The one palette stack before the PDF** (Dec 5, the question of the session). @Pauli asked whether one palette
  stack for all the maps is a basic structure to specify. He found the split of a map in two parts at the lower layer
  of the course (L-2 and L-3 of `../SvgTargetRequirements.md`) "aika kestämätön oletus eri karttatiedostojen vapaasti
  määriteltävien symbolistojen rakenteesta", and asked whether the work limits a later support of map files from
  several sources on the canvas of one event, in separate drawing areas whose overlaps need no handling. The session
  found these facts:
  - Ticket 035 does not limit it. Each `Map` that a file draws has its own record with its own inks, palette colors,
    symbol definitions and symbols, their numbers count in the lists of that map, and the references of a drawn object
    name the records of the map whose group (`data-m`) holds it. A file already carries the map of the event, the
    course map and the maps of OCAD templates, each with its own symbol set.
  - The assumptions of one map are elsewhere: the event has one map (`Event.mapFileName`), the place of the lower
    purple is one OCAD id for the event (`CourseAppearance.mapLayerForLowerPurple`, which
    `MapUtil.FindLowerPurpleHelper` chooses from the colors of one map), and the SVG splits each map at that place
    (L-2).
  - Where the coverage of the transparency group of a palette color is zero, the group leaves the backdrop as it is,
    whatever its blend mode. Where the drawing areas of the maps do not overlap, only the palette colors of one map
    cover a point, so the order of the palette colors of two such maps does not change the result. The stack needs an
    order only among the palette colors that can cover the same point: the place of the course in the palette order of
    each map.

  @Pauli chose option A: the draft of one palette stack for all the maps comes before the ticket of the PDF encoding.
  By the choice that the question stated, the draft assumes neither one map nor one split point: the place of the
  course is defined in the palette order of each map, the maps whose drawing areas do not overlap stay unordered among
  themselves in the stack, and information of each map replaces the one id of the event. The other option was the PDF
  encoding first, with a stack for each map and the split, as the SVG has them, which one palette stack would change
  later in the Skia, SVG and PDF encodings.
- **The merge of ticket 040 into dev** (Dec 5). @Pauli: "yhdistä". The session merged
  `fix/svg-loop-differences-of-templates-found-on-linux` into `dev` (cc08dc0a), whose tree is that of its full run
  71adaa1e and its SVG loop 47537864687, which passed.
- **The merge of ticket 039 into dev, and the known difference of template2** (Dec 5). @Pauli, of the difference of
  `template2` in ticket 040: "merkityksetön. tunnettu ero.", and "yhdistä 039 deviin". The session merged
  `fix/template-names-without-folders` into `dev` (239437da), whose tree is that of the full run 78df1fc4. On the
  branch of ticket 040, `RenderingComparisonTests.KnownDifferences` holds `template2`, so the table, which held cases
  of the union form, now holds any case. WebKit's difference of `RobotoTest` is the shading of a fine pattern tile, the
  reason `WebKitFineTiles` for which `ocad11templatealign` is set apart, so the session set the document apart for the
  same reason, by the model of that table.
- **The merge of ticket 038 into dev** (Dec 5). @Pauli: "Tee korjaamatta jääneelle bugitiketti. Korjaat sen
  seuraavaksi, mutta yhdistä tämä työ deviin nyt. feature/one-palette-stack yhdistettiin deviin ensin, joten hae
  muutos." `dev` had moved to b3ba3c92, so the session ran the tree of the merge in full (5a967a6e on
  `wip/linux/backslashes-in-referenced-file-paths`: Tests 47528437922). The SVG loop runs on Linux, and its references
  of the cases whose templates Linux now finds were drawn without them. The loop run 47528985526, without the
  references of nine such cases, drew new ones, which Chromium matches within the tolerance but in `template2`; the
  merge records them (06a17865). The loop showed three more differences: the reference of `recursivetempl` moves too,
  and `template2` and WebKit's `RobotoTest` differ. The session wrote them as ticket
  [040](tickets/040-svg-loop-differences-of-templates-found-on-linux.md), as two need a decision or an investigation.
  The session wrote ticket [039](tickets/039-template-names-without-folders.md), the names of the templates in the
  SVG, and fixes it next.
- **The fix of the files that a map names with Windows paths** (Dec 5). The local run of `Map_Skia.Tests` on `dev`
  (a84a846d) failed in four tests of the round trip of ticket 035: `TemplateRendering`, `TemplateRendering2`,
  `TemplateFraction1` and `Roboto`. Their maps name templates with Windows paths, which `Skia_FileLoader.SearchForFile`
  does not find beside the map on Linux ("Local tests"). The record of the content names each template without its
  folder, so the map that was read finds the templates that the map does not find. @Pauli asked for the fix: "Tee
  korjaus." The session wrote [038](tickets/038-backslashes-in-referenced-file-paths.md) and the branch
  `fix/backslashes-in-referenced-file-paths`, rooted at d48f4456, as the fault is upstream's. Its merge into `dev`
  waits on his word.
- **A bug ticket of the copy of an area symbol definition** (Dec 5). @Pauli asked for a bug ticket of the fault of
  `AreaSymDef.CopyToMap` that the implementation of ticket 035 found: "Kirjoita bugitiketti CopyToMapista niin
  korjataan joskus jos kiinnostaa." The session wrote [036](tickets/036-area-symdef-copy-patterns.md). It has no
  branch, and it is fixed when there is interest. A local test showed the fault: the copy of an area symbol
  definition with a hatching and an area pattern has the hatching and no area pattern. No code of upstream or of the
  fork calls the `CopyToMap` of a symbol definition, so the fault does not show in the application now.
- **The choices of the session in the implementation of ticket 035** (Dec 5). By @Pauli's word of the approval, the
  session resolved these questions itself. None of them has knock-on effects that cannot be repaired:
  - The hiding of the templates and of the layout layer (`Map.HideTemplates`, `Map.HideLayout`) is content. The OCAD
    import reads both from the view parameters, and the round trip of `templatehide` drew the templates of the map
    that was read without them.
  - The writer appends the text of the records itself, as `SvgDocument` writes its metadata, and does not use
    `XmlWriter`, as the draft said. The records are a part of the metadata, whose root declares the namespace, and an
    `XmlWriter` of a fragment declares the namespace again on each record. The text is the same on each platform.
  - The kind of a symbol definition or of a symbol is the attribute `kind`, so that each part of `Map` has one
    element name: `npp:symdef` and `npp:symbol`.
  - A symbol definition that is not in the list of the map is written in the record that uses it, without a number:
    in `npp:component`, `npp:border-symdef` or `npp:center-point-symdef`. A component of a combination can be one.
    `Map.AddSymdef` asserts that the border of an area and the center point of a text are in the map, so only a
    component, or the border of a component, is one in a map.
  - The record of a template that the file draws refers to the record of the map of the template (`map`), by the key
    with which the template begins on the graphics target (`Map.GetLoadedTemplateKey`).
  - The course map holds the images of the event without their data, so their records have the name of the file, and
    the drawn image carries the pixels.
  - The reader sets the three fields of `RealWorldCoords` that name the coordinate system by reflection, as their
    setters make one from another.
  - `MapContentTests` of `Map_Svg.Tests` compares the text of the record of a map in the SVG with the text of the
    writer. `MapContentRoundTripTests` of `Map_Skia.Tests` round-trips a map built with the records that the maps of
    the rendering checks do not have: GPS reference points, the hidden layout layer, the symbol definitions that
    combinations hold, a border of its own, a dashed double line, a rotation center, the alignments of a line text,
    hidden objects of the image layer and the data of an image.
  - The text of the setting is in the 26 translated languages, as the setting of the union form is. The ticket said
    27, with English.
  - `AreaSymDef.CopyToMap` of upstream leaves out the area patterns of the copy: it copies the glyph of each pattern,
    but does not add the pattern. The writer and the reader do not use it, so the ticket does not fix it. Ticket
    [036](tickets/036-area-symdef-copy-patterns.md) gives the fault.
- **The approval of ticket 035** (Dec 5). @Pauli approved the draft [035](tickets/035-vector-file-structure.md) as a
  ticket, with the choices of the session, the names that it proposes and the permission to record the baselines that
  it moves: "1. hyväksyn luonnoksen tiketiksi. toteuta se parhaasi mukaan ja ratkaise kysymykset itse, jos
  ratkaisuilla ei ole kohtuuttomia ja korjaamattomia kerrannaisvaikutuksia." So the session resolves the questions of
  the ticket itself, and asks only when the knock-on effects of a solution are unreasonable and cannot be repaired. The
  ticket is under way on `feature/vector-file-structure`, rooted at `dev`.
- **The plan of the draft 035** (Dec 5). After question 1, @Pauli asked the session to move `docs/process-coordination`
  to the record of the answer (abc4ec34), to plan the rest of the draft and to ask. The session moved the branch and
  planned the rest. It found no other question for @Pauli: the other choices follow from the decisions or are its own,
  which "The choices of the session in the draft 035" gives. So the draft waits on his approval. The facts of the plan:
  - Mapper writes the whole content of the test map `ShorelineCC_Dec2018.omap`, 3,794 objects and 194 symbols, as XML
    in 1.39 MB, and the course page of `printarea2`, Course 1, that the SVG export draws from it is 0.83 MB as a
    baseline. So the content is larger than the drawing, and a file for each course repeats it.
  - The visibility of a symbol definition (`Map.IsSymdefVisible`) comes from the map file (`OcadImport`), and pass 1
    takes the visible symbol definitions only.
  - An object of the layout layer can hold the data of its bitmap (`ImageBitmapSymbol.EmbeddedData`).
- **Question 1 of the draft 035** (Dec 5). @Pauli chose option 1: a reader in the tests and a round trip. The reader
  reads the content of `Map` back into a new `Map`. The map of each rendering case is written, read and drawn with
  the Skia encoding, and the drawing is the same, pixel for pixel, as the drawing of the original map in the same run.
  The parts that do not draw are compared with the originals directly, and the content that is written from the map
  that was read is the same, byte for byte, as the original. The application does not get the reader, so the opening
  of a file stays outside the epic. Option 2 was expected text without a reader. The basis of the question: a writer
  carries the content when it is injective, and a reader that gives the map back shows it; a test without a reader
  sees only the fields that its author lists. @Pauli asked whether the application already has a parser, and whether
  the method pair of the event files repeated in the classes of `Map` copies code only because of a module boundary
  in the wrong place. The session found these facts:
  - The application has no parser of SVG. `MapModel` has an internal `XmlInput` around the `XmlReader` of .NET, with
    which `OpenMapperImport` reads a map of Mapper. `PurplePenCore` has a similar public `XmlInput` for the event
    files (`.ppen`).
  - The event files are XML. Each `StorableObject` writes and reads its own element with a pair of methods
    (`WriteAttributesAndContent`, `ReadAttributesAndContent`), and `EventDBTests` checks the round trip with a
    comparison of the objects that were read with the originals.
  - The classes of `Map` need methods of their own for their own fields, so the model of the event files copies no
    code. The module boundary does not force a copy: `PurplePenCore` refers to `MapModel`, and the store of the event
    files uses the undo manager (`UndoMgr`), which is only in `MapModel`. The two `XmlInput` classes are a copy that
    upstream already has, with 92 lines that differ. The reader uses the one of `MapModel`, so no third copy comes.
    To remove the copy of upstream is a change of its own, which ticket 035 does not need.
- **The draft 035** (Dec 5). @Pauli asked the session to write the ticket of the common structure of the vector files
  with the content of `Map`, the first of the next steps ("kirjoita tiketti"). The session wrote it as the draft
  [035](tickets/035-vector-file-structure.md). By "Questions early", it asked question 1 of the draft before it planned
  the rest: how the tests check that a file carries the content of `Map`.
- **The choices of the session in the draft 035** (Dec 5). By the rule "The session resolves matters", the session
  chose these, which the draft gives:
  - The records of the content have the names of the classes of `Map`: `npp:ink`, `npp:color`, `npp:symdef`,
    `npp:symbol` and `npp:template` (proposed names). The table of the symbol definitions, now `npp:symbol`, becomes
    `npp:symdef`, and `npp:symbol` becomes the record of a `Symbol`. The version of the format becomes 2, as the
    meaning of a name changes (F-3 of `../SvgTargetRequirements.md`). NotPurplePen has no users ("No users"), so no
    reader breaks.
  - The floating-point numbers of the content, the paper coordinates too, are the shortest decimal numbers that read
    back to the same float, as in ticket 029. The numbers of the drawing stay steps of 0.001 mm (S-1).
  - The OCAD setup and the OCAD symbol header (`OcadSetup`, `OcadSymbolHeader`) are not content. The list of section
    02 of the specification does not hold them, and `Map` keeps them only to write an OCAD file back.
  - The record of a template carries the name of its file without the folder. The absolute path of `TemplateInfo`
    tells the folders of the user, and points to nothing on another machine.
  - The description of the common structure is `VectorFiles.md` in this folder, and the branch is
    `feature/vector-file-structure`, rooted at `dev` (proposed names).
  - The numbers of the references: a symbol definition and an ink have their places in the lists of `Map`, and a
    palette color has its position, as now. When the whole content is written, the order of the first writing no
    longer reflects `Map`, so `data-s` gets the place of the symbol definition.
  - The last value of the counter of the symbol keys is content: by "The symbol key", the map does not use the values
    of the counter again, and the largest key that stays does not tell the keys of the symbols that were removed.
  - The data of a bitmap of the layout layer is content, also when the drawing holds the bitmap: `Map` is the source,
    and the drawing can write a lossless bitmap again with other bytes (F-2).
  - The writer is a class of its own in `MapModel`, as the exporters of upstream are (`OcadExport`,
    `OpenMapperExport`), and the reader is in the tests, as the importers are. The classes of `Map` get no methods, so
    the code of upstream stays as it is.
  - The round trip is in `RenderingUtil.VerifyTestFile` of `Map_Skia.Tests`, beside the round trip through OCAD, so it
    covers each check of the rendering cases without new cases. `InternalsVisibleTo` already opens the `XmlInput` of
    `MapModel` to that project.
  - The flag is made, as the content is larger than the drawing (the plan above).
  - The baselines hold the data of the bitmaps of the content as SHA-256 hashes, as they hold the other embedded data.

  The draft also gives the choices that the session reads from the decisions of Nov 20, 21 and 25. They apply unless
  @Pauli proposes otherwise: the whole content of each `Map` that a file draws, apart from its pages; the records as
  XML elements; the same XML tree in the PDF; and the records by the classes of `Map`.
- **The draft 031 stays a draft** (Dec 3, the question of the session). @Pauli chose option B: the draft 031 stays a
  draft until the ticket of the rendering modes is written, as its reduction reduces the ink separations that only
  that ticket makes. Its part of the model alone would not be reachable: the draft has no criterion that sets the
  method in the application, and the spot color separation of OCAD has no field for it. When the draft is completed,
  it gets the setting of the method in the Avalonia application, the mark of the method in each format, and entries
  of the glossary for its words. The other option was to approve it as a ticket now.
  - The wording of the draft now says that the depth reduction method of an ink takes the place of its halftone screen
    (`InkScreen`), whose frequency and angle are parameters of the threshold method (@Pauli, Dec 3: "tässähän on
    tarkoitus juuri korvata rasterikulma eli halftoning kynnysmenetelmä valinnaisella typistysmenetelmällä").
- **The place of the SVG encoding** (Nov 24, the question of the session). @Pauli chose: `Map_Svg` of NotPurplePen
  comes to the new dev, and the encoding replaces its path of the palette colors. `Svg_GraphicsTarget` gives an
  encoding (`IPaletteStackEncodingProvider`), as `Skia_GraphicsTarget` gives `SkiaEncoding`, and the SVG encoding
  writes the transparency groups of pass 2 into the same `SvgDocument`. The structures of `Map_Svg` that come before
  the palette stack give way to the concepts of the palette stack: the runs of a color (`BeginColorRun`, `data-c`)
  and the group of a blend mode around them to the transparency group of a palette color, the numbers of the objects
  (`data-o`) to the symbol keys, the union of overlapping areas (`DescribeUnion`) to the area clusters of a palette
  cutter, and the reuse of the shapes of the symbols (S-5) to the shared shapes of a glyph. The document, the fonts,
  the texts, the images, the georeferencing, the pages, the metadata and the workarounds of the browsers stay, and so
  do the tests of `Map_Svg.Tests` that concern them. So the work uses the code of `Map_Svg` and the findings of
  `../SvgExportDesign.md`. This decides the place of the SVG encoding and the use of `feature/svg-target`, which
  the epic left until pass 2 was done.
- **The new dev** (Nov 24). @Pauli: the starting point is that the new dev will be built strongly on the palette
  stack. He said it in answer to the question where the SVG encoding is made: in the work of the palette stack, or
  in NotPurplePen's `Map_Svg`.
- **Ticket 029 waits** (Nov 24). @Pauli: ticket 029 need not be made now, as the session said that it does not
  affect the work that is under way. This replaces the place in the next steps that the session gave it in "The
  approval of ticket 029".
- **The approval of ticket 029** (Nov 24). @Pauli approved [029](tickets/029-ocad-float-strings.md), the CMYK shares
  and the font sizes of the layout texts that the OCAD export writes with the error of the float computation. The
  session put it in the handover after ticket 027 and before the ticket of the PDF encoding, as it does not depend
  on either (the session's choice).
- **A bug ticket of the shares that the OCAD export writes** (Nov 24). @Pauli asked for a bug ticket of the CMYK shares
  that `OcadExport` writes with the error of the float product, although ticket 027 does not need the fix. The session
  wrote it as the draft [029](tickets/029-ocad-float-strings.md).
- **The font sizes of the layout texts in ticket 029** (Nov 24). @Pauli asked the session to check the font size of a
  layout text (`ImageTextSymbol.FontSize`), which the OCAD export writes in points as
  `(FontSize / 25.4F * 72F).ToString(...)`, and then to record it in the same ticket. The check: in float arithmetic,
  the round trip changes 10 of the whole point sizes from 1 to 100, for example 12 into `12.000002`. A temporary test
  that is not committed read the layout texts of all the OCAD test maps: nine maps of OCAD 11, 12 and 2018 have texts
  of 12 points, and the export writes them as `s12.000002` into OCAD 12 and OCAD 11 files, where the source files have
  `s12`. The size in mm that the import reads back is the same. The choices of the session in the draft: the ticket
  file `tickets/029-ocad-float-strings.md` and the branch `fix/ocad-float-strings` from d48f4456; each number written
  as the shortest decimal number, of 1 to 9 significant digits, that the computation of the import reads back to the
  same float, as rounding to seven significant digits writes 73 points as `72.99999`; the fields of the spot color
  separations of ticket 001 get the same writing when the branch is merged into `feature/palette-stack`; and the test
  maps `wholestructure.ocd`, `LordHill.ocd`, `layout_objects12.ocd` and `layout_objects11.ocd`.
- **The structure of the PDF of NotPurplePen** (Nov 24). @Pauli: the PDF that NotPurplePen exports need not and should
  not be identical in structure with the PDF that OCAD exports. The session had read the structure of OCAD's PDF export
  of the sixth dash sample ([oracles/ocad-blend-modes.md](oracles/ocad-blend-modes.md)), and it was preparing the
  ticket of the PDF encoding.
- **The results of ticket 027** (Nov 24). [oracles/ocad-blend-modes.md](oracles/ocad-blend-modes.md) gives the
  exports that @Pauli gave on Nov 24 (OCAD 2020.5.18 Viewer), their measurements and the answers. The conclusions that
  the ticket asks for:
  - The reading of ticket 004 holds. The Colors dialog of OCAD calls `t` the opacity. The view, the draft mode and
    the PNG export apply it once to each palette color, and the PDF export writes `t` / 100 as `/ca` and `/CA`, and
    `b` as `/BM`, at the `Do` of the transparency group of the palette color.
  - For the PDF encoding: OCAD composites each palette color once with B and α, as the transparency group of a
    palette color of section 04 does. OCAD's PDF gives no blending color space. In a CMYK space its Darken and
    Multiply are by ink, and Ghostscript's plates agree with that within 0.3 percentage points; in RGB they are not.
    PDFsharp gives each page of a CMYK PDF of Purple Pen a group with `/CS /DeviceCMYK`, and of an RGB PDF
    `/DeviceRGB` (`PdfPage.WriteObject`), so a CMYK PDF of Purple Pen blends by ink in each viewer. OCAD writes the
    overprint flag of a color as `/OP true /OPM 1` on its shapes.
  - For the rendering modes: B by ink takes the larger share of each ink for Darken and the product of the
    complements for Multiply. OCAD's simulation of the spot colors combines the spot color separations by ink: a
    missing share leaves a separation, and the share 0 erases it, as section 02 gives the ink separations. B changes
    neither the simulation of the spot colors nor the exports of the spot color separations.
  - The results agree with sections 02 and 04 of the specification and need no change of it.
- **The choices of the session in the samples of ticket 027** (Nov 24). By the rule "The session resolves matters",
  the session chose these, which [oracles/ocad-blend-modes.md](oracles/ocad-blend-modes.md) gives:
  - One OCAD 12 file holds all the cases, also the spot colors of case 4. The PDF export of the process colors ignores
    the spot colors, and the export of the spot color separations shows only the colors with spot shares (the OCAD
    wiki, "Export Files"), so one file serves both exports.
  - Each cell has its own objects. A cell of a palette color over another has four regions: the paper, the color below
    alone, the color on top over the paper, and the color on top over the color below.
  - Cases 1 and 2 also have each color on top in Normal, beside Darken and Multiply.
  - Case 3 has Green Normal 50% and Green Multiply with the opacity 100, each as two objects of one area symbol, as
    objects of two area symbols and as the two area parts of one point object. Multiply is not idempotent, so it
    tells whether OCAD applies B to each shape.
  - Case 4 has two spot colors that erase the other spot color separations (the share 0) and two that leave them, each
    in Normal and Darken, over two spot colors below.
  - Case 5 uses Green Darken of case 1. Blue (5) is next below it and Brown (5) next above it in the palette order,
    and Yellow (5) is below Blue (5).
  - Yellow (5) is C0 M25 Y80, and not C0 M27 Y79 as the Yellow of [oracles/ocad-darken.md](oracles/ocad-darken.md).
    `OcadExport` writes each CMYK share as `(magenta * 100F).ToString(...)`, which writes the share 0.27 as
    `m27.000002`.
  - `measure-colors.py` compares the colors of an image with six ways of compositing that it predicts from the
    colors of the same image, as the colors are compared only within one image.
  - @Pauli gives the screenshots of the Colors and the Blend mode dialogs, of the normal view and of the spot color
    view, the PNG export at 600 dpi without anti-aliasing and without color correction, and the PDF exports of the
    process colors and of the combined spot color separations, with the settings of each export.
  - Purple Pen's drawings of the sample in the overprint modes `ByPaletteColor` and `None` check `measure-colors.py`.
- **The approval of ticket 010** (Nov 24). @Pauli approved [010](tickets/010-palette-composition.md), pass 2 and the
  Skia encoding, with the choices of the session under "Ratkaisut" and its names. Its images move where a palette
  color has α below 1, where the old pattern brush placed an area pattern otherwise than M, and where the expansions
  round the dashes and the glyphs otherwise than the old drawing, and he let their baselines move with the approval.
  He asked what the WinForms build and the GDI+ tests of the Windows CI are for (choice 7 of the ticket). The session
  answered: the application that ships does not need them. They are in the CI because `base` builds and tests
  upstream as it is and the branches of the epic are offered upstream, where the WinForms application and its GDI+
  drawing are, and because `PurplePen_Tests` and `Test_MapModel` test much more code, only on the Windows CI. Their
  removal would be a change of its own to `base` and the CI, which is @Pauli's to decide. The branch is
  `feature/palette-composition`, rooted at `feature/palette-stack` (e51b81a2), and its full runs go on
  `wip/linux/palette-composition`, on `base`, with `--base-baselines prs/000-palette-stack-base`.
- **The choices of the session in ticket 010** (Nov 24). By the rule "The session resolves matters", the session
  chose these, which the ticket gives under "Ratkaisut":
  - The names, which [Glossary.md](Glossary.md) gives.
  - The transparency group of a palette color without `SKCanvas.SaveLayer` when α is 1 and B is Normal or Darken.
    The composite is then the same as the content drawn directly with B, as source over is associative and Darken is
    idempotent for one opaque color, so the images of the screen and of the tests stay.
  - The content of a group by palette color coverage of a symbol, with the Skia calls of `Skia_GraphicsTarget`.
  - The rectangle and the cancellation as in `DrawColor`.
  - The result of the conversion at a resolution, which the coverage keeps for each set of solid line components.
  - The pattern tile as a derived value of the definition, which the Skia encoding rasterizes at the size of
    `CreatePatternBrushes`.
  - The attributes of the course file: `overprint-colors` as now, and `overprint-mode` for the new modes only, so the
    files in the modes `None` and `Darken` do not change.
  - The deferred drawing of a recording, which reads the map at the playback.
  - The old drawing for the PDF and the legacy graphics targets, as abandoning GDI+ and WPF takes the WinForms
    application and the GDI+ renderings of `Test_MapModel`, which the Windows CI builds and runs, with them.
  - An internal render option for the oracle of the coverage comparison.
- **The terms of ticket 010** (Nov 24). By the rule "The names of the concepts without a name", the session added to
  [Glossary.md](Glossary.md) the terms and the proposed code names that ticket 010 uses
  ([GlossaryHandover.md](GlossaryHandover.md), "Decided").
- **The expansions in the Skia encoding** (Nov 24, question 5 of the draft 010). @Pauli: in ticket 010, the Skia
  encoding expands the runs of dashes and the repeated placements into single dashes and single placements, as the old
  drawing draws them (`SymPath.DrawDashedOffset`, `Glyph.Draw`). The abstractions of Skia that section 04 of the
  specification gives for them, the dash effect (`SKPathEffect.CreateDash`) and the 1D path effect
  (`SKPathEffect.Create1DPath`), get a ticket of their own after it. So the images that the change of the drawing to
  pass 2 moves and the images that the abstractions move are checked apart.
- **The rotation center of the pattern brush** (Nov 24). The pattern brush of the old drawing leaves out the rotation
  center of an area symbol when its angle is 0 (ticket 009), and the drawing of the area patterns glyph by glyph
  (`DrawPattern`) does not. Pass 2 places an area pattern by M, as the drawing glyph by glyph does. The OCAD import
  gives the origin of the map as the rotation center, so the case comes only from Mapper maps (`rotationCoord`),
  whose oracle is Mapper. Nobody compared it with Mapper or OCAD. @Pauli: it is a rare special case, and it is
  compared with the oracles afterwards at least.
- **The Skia calls of the pattern fills** (Nov 24). The criterion "Kuviotäytöt" of ticket 010 said that the Skia
  encoding writes the area as a clip, with the pattern brush inside the clip. The old drawing clips the area for a
  hatching, for an area pattern that it draws glyph by glyph, and for a pattern brush when the angle of the area object
  is not 0. When the angle is 0, it fills the area with the brush (`AreaSymDef.DrawPatternWithTexBrush`). A clip of
  Skia (`SKCanvas.ClipPath`) is not antialiased unless its call asks for it. The clip of the old drawing
  (`Skia_GraphicsTarget.PushClip`) does not ask for it, and a clip of GDI+ (`Graphics.IntersectClip`) is never
  antialiased. So in an antialiased drawing, the clip gave a stepped edge to each area with a pattern brush whose angle
  is 0, where the old drawing gives a soft edge. The images `clouds`, `clouds11` and `ocad11templatealign` of
  `CheckTestAntiAlias` moved, and no cause of the criterion "Kuvat" explains them. The implementation (fa83bbc9, on
  `feature/palette-composition`) writes the pattern fills with the Skia calls of the old drawing, as the criterion
  "Ryhmän sisältö" asks, and so it did not agree with the criterion "Kuviotäytöt". Its session did not report this.
  @Pauli approved the recommendation of the session:
  - Ticket 010 keeps the calls of fa83bbc9, and the criterion "Kuviotäytöt" now gives them. When the angle of the area
    object is 0 or the rotate mode of the area pattern is `Never`, the encoding fills the area with the shader of the
    pattern brush. Otherwise it fills the rectangle that bounds the area inside the clip of the area. The expansion of
    a hatching, or of an area pattern that the old drawing draws glyph by glyph, goes inside the clip of the area. The
    evidence that pass 2 is correct is that its images are the same as the images of the old drawing, apart from the
    causes of "Kuvat". A change of the edges in the same ticket would mix with the faults of the encoding in the same
    pixels.
  - The antialiased edges of the pattern fills in the Skia encoding get a ticket of their own after ticket 010. In it,
    the encoding fills the area with the pattern brush also when the angle is not 0, with the transformation of the
    area object in the matrix of the shader. The total matrix of the shader does not change, so only the pixels of the
    edges move. The encoding writes the expansion of a hatching, or of an area pattern drawn glyph by glyph, inside a
    clip that is antialiased when the drawing is antialiased (`antialias: writer.AntiAlias`). So a drawing without
    antialiasing does not change. One cause explains the moved images: the edge of a pattern fill is antialiased. Only
    the encoding changes. `Skia_GraphicsTarget.PushClip` clips all that the old drawing code draws on Skia, so a
    change of it would move many other images. The old drawing gives a soft or a stepped edge to the pattern fills of
    one map by the angle of the area object. The session takes this as a clear fault of the old drawing, which the
    work does not need to repeat (@Pauli, Nov 24: "toki jos vanhassa piirrossa on selvä virhe niin sitä ei tarvitse
    toistaa").
  - The framing rectangle of a text stays a rectangle (`PathShape.Rectangle`), which the encoding draws with `DrawRect`
    as the old drawing does (`FillRectangle`), for the same reason as the calls of the pattern brush. With `DrawPath`,
    the image `frametext2` moved.
- **A clear fault of the old drawing** (Nov 24). @Pauli, in the implementation of ticket 010: "toki jos vanhassa
  piirrossa on selvä virhe niin sitä ei tarvitse toistaa" (of course, a clear fault of the old drawing does not need
  to be repeated).
- **The framing line in the images of ticket 010** (Nov 24). @Pauli: the framing line (`FramingStyle.Line`) is one
  line also in the drawing, and it gets the holes that OCAD's own drawing has ("The framing line of texts"). The
  narrower lines that the old drawing draws first are not drawn. Cause 3 of the criterion "Kuvat" of ticket 010 and
  the description of the ticket include the framing line, so the 52 moved pixels of `frametext1` are allowed.
- **The causes of the moved pixels of ticket 010** (Nov 24). @Pauli: in the criterion "Kuvat" of ticket 010, each
  moved pixel has one of the causes, and the ticket gives the images and the numbers of their pixels by cause. So an
  image can have more than one cause: in `LordHill` and `LordHill OCAD11`, 11,381 moved pixels have cause 1 (α below
  1), and one pixel has cause 3 (the circle of a glyph in a repeated placement).
- **The choices of the session in the implementation of ticket 010** (Nov 24). By the rule "The session resolves
  matters", the session that made cf5995f5, 68d39b14 and fa83bbc9 chose these, which the ticket gives under
  "Toteutus":
  - The transparency group tells the encoding whether it fills a regular clipped area pattern with a pattern brush
    (`TransparencyGroup.UsePatternBrushes`, from `RenderOptions.usePatternBitmaps`), as the old drawing chooses it.
  - A palette color coverage keeps its clipping objects at the resolution of a drawing for each number of the
    resolutions that are below the resolution of the drawing. The symbol definitions give these resolutions, above
    which a dashed line component is solid (`SymDef.AddDashResolutions`).
  - The Skia calls of the pattern brushes and the framing rectangle: see "The Skia calls of the pattern fills".
  - The deferred drawing: `RecordingGraphicsTarget` defers a drawing (`IDeferredDrawingTarget.DrawDeferred`), and the
    playback calls it with the playback target. At the playback, `Map.Draw` reads the map (`Map.Read`), selects the
    palette colors of the color range again, and draws them with the encoding of the playback target, or with the old
    drawing code when the target has none. The playback does not call the cancellation of the drawing.
  - The OCAD dash tests (`OcadSampleDrawing`, `OcadDashVertexTests`) draw the palette colors with the old drawing code
    (`RenderOptions.drawColorsDirectly`). Their recorders derive from `RecordingGraphicsTarget`, which now defers the
    palette colors, so they kept nothing, and they measure the old drawing code, with which the PDF graphics target
    draws.
  - The course file writes the attribute `overprint-mode` with the values `by-palette-color` and `multiply`. A reader
    takes `none`, `by-palette-color`, `darken` and `multiply`, and an attribute that is missing or has another value
    lets `overprint-colors` decide.
  - The check box of the WinForms dialog is checked in the modes `Darken` and `Multiply`, as `overprint-colors` is. When
    the check box does not change, the mode stays as the dialog got it. When it changes, the mode is `Darken` or `None`.
- **The pattern fills of ticket 010 in the union of their areas** (Nov 24). In the trial package of ticket 010, the
  hatching of overlapping marsh areas is darker where they overlap. Ticket 010 wrote each palette color coverage of a
  pattern fill apart, against the specification (section 03, "The clipping objects and the union") and the decisions
  "A colour is a layer" and "Overlapping patterns" of `../NotPurplePenProgress.md`. @Pauli approved that this work
  is separated as [ticket 028](tickets/028-palette-cutter-patterns.md), which is merged into
  `feature/palette-composition` before ticket 010 is merged into `feature/palette-stack`. @Pauli approved ticket
  028 on Nov 24.
- **The union of an area cluster for all channels** (Nov 24, @Pauli). The area clusters and their unions are derived
  values of the intermediate layer, the same for Skia, PDF and SVG. The union is one path with the nonzero rule, as
  `fix/overlapping-patterns` makes it, and an area whose contours meet is a cluster of its own.
- **The graphics targets that wait for their encoding** (Nov 24, @Pauli). They may draw wrong in
  `feature/palette-stack`, which is not used yet. The old drawing is not moved to the area clusters, and
  `fix/overlapping-patterns` is not merged into `feature/palette-stack`.
- **The choices of the session in draft 028** (Nov 24). By the rule "The session resolves matters", the session
  chose these, which the ticket gives under "Ratkaisut":
  - The area clusters by the bounding boxes of the areas, as `fix/overlapping-patterns` groups the areas, with the
    touching areas in one cluster. An area that meets no other draws as in ticket 010.
  - `SymPathWithHoles.AddToUnionPathPartList` and `SymPathWithHoles.ContoursMeet` with the same names and code as
    `fix/overlapping-patterns`.
  - The expansion over the bounding box of the cluster, with the transformation M of its first palette color
    coverage.
- **The tasks of a session** (Nov 23). @Pauli: a session does not investigate `dev` when nobody gave it the task. The
  session that writes the draft 010 read the course appearance of `dev` without such a task, and its reading is
  removed.
- **More tests of OCAD's blend modes** (Nov 23). @Pauli: the present knowledge of OCAD's blend modes rests on the
  images of one page of the OCAD wiki, whose processing nobody knows ([oracles/ocad-darken.md](oracles/ocad-darken.md)),
  so OCAD's blend modes need more tests. The session offered a sample file of the blend modes, whose view in OCAD and
  PDF export @Pauli gives, as for the dashed lines. @Pauli asked whether the tests can be a ticket of their own. They
  can, and they get one before the ticket of the PDF encoding (the session's choice): ticket 010 does not depend on
  them, as the Skia channel composites the transparency groups in RGB with the blend modes of Skia, and the spec
  gives α once to each group (figure 6). Their result decides the blending color space of the PDF encoding, and gives
  the appearance of B by ink for the rendering modes. It changes the OCAD import (ticket 004) only if the tests show
  blend modes or values of `t` that the import does not know.
- **Pass 2 by channel** (Nov 23). @Pauli chose the division of pass 2 by channel (question 1 of the draft 010).
  Ticket 010 makes the shared part of pass 2 and the Skia encoding: the screen, the printing on Windows, and the print
  preview, which plays back its recording on Skia. The PDF encoding, for the PDF export and the printing on Linux and
  macOS, gets a ticket of its own after ticket 010. Until it is done, the PDF graphics target draws the palette colors
  with the old drawing code. GDI+ and WPF are legacy ("The drawing targets of the work", Nov 18): Avalonia does not use
  them, they get no encoding, and the work can abandon them where it is possible (@Pauli).
- **Questions early** (Nov 23). @Pauli: the session asks its questions early, well structured, and does not first
  test and investigate all of a ticket, which in practice implements the ticket before the decisions. After an
  answer, the session can go back to the planning and ask again ("How to continue the work"). The session that
  writes the draft 010 as a ticket stopped its investigation of the code when @Pauli said so. The rule concerns the
  preparation of a ticket, and not its implementation (@Pauli, Nov 24). In the implementation, the rule "The session
  resolves matters" sets the limit of the questions: the session asks when the knock-on effects of its choice are
  unreasonable, or when the matter is @Pauli's (@Pauli, Nov 24).
- **The options of a question** (Nov 23). A question gives options only where the choice is real. It does not add
  options only to involve @Pauli ("How to continue the work").
- **The approval of ticket 023** (Nov 23). @Pauli approved [023](tickets/023-palette-separations.md), the
  intermediate layer and pass 1 with the collector, and the names that it proposes: `Map.PaletteSeparations`,
  `SymDef.GetCoveragePrototypes(Symbol, SymColor)` and `ClippingObjectCollector`. The ticket makes the keeping and
  the invalidation of the derived values by section 03 of the specification, so it changes the decision "The
  instances belong to the map" (Nov 18).
- **The names of the concepts without a name** (Nov 23). The session chooses meaningful names for the concepts
  that have no name yet, on the basis of the glossary work ([GlossaryHandover.md](GlossaryHandover.md), "The rules
  of the work").
- **The approval of ticket 024** (Nov 23). @Pauli approved [024](tickets/024-point-symbol-geometry.md), the
  geometry methods of the point symbols. The geometry methods have the interface
  `SymDef.MakeClippingObjects(Symbol, SymColor, CoveragePrototype)`, whose implementation in the base class gives the
  clipping objects of the collector. The names of the ticket are the session's, by the rule above.
- **The text form of the counter keys** (Nov 23). The text form of a symbol key that `Map` gives from its counter is
  the value of the counter in base 62, with the digits 0–9, A–Z and a–z in this order (ticket
  [025](tickets/025-symbol-keys.md)). For the keys 1 to 300,000, the mean length is 3.19 characters in base 62 and
  5.63 in base 10. gzip compresses the two to within 3 to 5 % of each other. The keys have only the letters and the
  digits of ASCII, so the punctuation stays free for the structure of the keys of the course map (ticket 026).
- **The approval of ticket 025** (Nov 23). @Pauli approved [025](tickets/025-symbol-keys.md), the symbol key in
  `Map`, with the text form of the counter keys above. An edit that replaces a symbol is `Map.ReplaceSymbol`, which
  the ticket adds, as upstream has no such edit.
- **The collecting run by a push** (Nov 23). `tools/push-wip.sh --collect` pushes the collecting run to
  `experiment/collect-<name>`, on a commit that changes only `.github/workflows/tests.yml` of the wip commit so that
  its tests collect. `base` and its workflows stay as they are. The proxy of a cloud session refuses the writes of
  the GitHub API, and `gh workflow run`, which the script used before, is such a write. @Pauli chose this way, and
  not a change of `tests.yml` on `base`, which needs his word.
- **The approval of ticket 026** (Nov 23). @Pauli approved [026](tickets/026-course-object-keys.md), the course
  object key and the symbol keys of the course map. The role of a place tells what the place makes of the data of
  EventDB, so two places of the code that make the same thing give the same role: a control label that the user
  placed and one that the formatter placed are both `Label`. This is the reading of "Each place has a role of its
  own" ("The identity of a `CourseObj`", Nov 21) that he approved with the ticket. The two formatters add course
  objects in 11 places, which give 13 roles. The text form of a course object key is `<role>.<identifier>….<layer>`
  and that of a symbol key of the course map `<course object key>/<index>`, with the numbers in base 62.
  `Map.PrefixSymbolKeys` gives the symbols of a course object their keys, so the implementations of
  `CourseObj.AddToMap` do not change. The term of `CourseLayout` is *ratojen asettelu* · *course layout*
  ([Glossary.md](Glossary.md)).
- **The order of a draft** (Nov 23). @Pauli approves a draft first as a ticket that is no longer a draft, and then it
  is implemented ([README.md](README.md), "Tickets"). So the collector stays the source of the clipping objects of
  the lines, the areas and the texts until the drafts 011 to 013 are approved as tickets and implemented.
- **The choices of the session in ticket 023** (Nov 23). By the rule below, the session chose these, which the ticket
  records under "Toteutus": the names of the properties of the units of the intermediate layer, a counter of the
  changes of `Map` that each change increases (`Map.NoteChange`), and not `FinishWrite` as the ticket proposed, so that
  a read within a write after a change makes the palette separations again, the count of the removal of a palette
  color and of a change of the visibility of a symbol definition, which upstream does not mark as changes, and a check
  of the count when the contents of a unit are read, and not its references.
- **The choices of the session in ticket 024** (Nov 23). By the rule below, the session chose these, which the ticket
  records under "Toteutus": the interface of the geometry methods (`SymDef.MakeClippingObjects`) and the oracle
  (`SymDef.CollectClippingObjects`) are internal, as only the palette color coverages and the tests call them. The
  shared shapes of a glyph, a derived value of the glyph, do not check the count of the changes of the map: a glyph
  does not change after its construction, and a symbol definition does not change after the map gets it.
- **The choices of the session in ticket 025** (Nov 23). By the rule below, the session chose these: the counter of
  the symbol keys starts at 1, so the first key from the counter is `1`. `Map.ReplaceSymbol` is a usage error when the
  replacing symbol has a key that is not the key of the replaced symbol, when the replaced symbol is not in the map,
  and when the replacing symbol is in a map. The holes of a replacing area get keys from the counter, as the holes of
  the replaced area leave the map with it.
- **The choices of the session in ticket 026** (Nov 23). By the rule below, the session chose these: the index of a
  period of `Map.PrefixSymbolKeys` skips an index whose key a symbol of the map has, as the counter skips a value. So
  two course objects of one key give their symbols different keys, and the course map is made without a usage error.
  A period is in a write, and periods do not nest. A course object without a key, which only other code than the
  formatters can make, gives its symbols keys from the counter.
- **The local tests in the integration worktree** (Nov 23). @Pauli: the local tests run as the tickets tell, in the
  integration worktree of the branch on `base` (`tools/int-worktree.sh`), where the test tools of `base` are ("Local
  tests").
- **The fonts of the local Linux runs** (Nov 23). @Pauli asked for a parallel solution for Linux that does not disturb
  the Windows CI. The fonts of `main` of `windows-fonts` are licensed too, so the licence is no obstacle (@Pauli). The
  solution, which @Pauli let the session make: the fonts of the Windows machine on the branch `linux` of
  `windows-fonts`, as `main` stays as the Windows workflow checks it; a fontconfig file that offers only these fonts
  to the local runs; and local comparisons of the Linux renderings with and without a change, in place of the Windows
  baselines, as the platform rasterizes the text ("Local tests").
- **The fixes of the tests in the local runs** (Nov 23). @Pauli: the fixes that exist are taken into use, so that no
  session needs to be told of them, and the Windows CI must not break. `tools/int-worktree.sh` merges
  `fix/case-of-test-file-names` (1973c604, in `dev` through `feature/svg-target`) into each local integration branch,
  as `base` does not have it. The integration branch is never pushed, so `base` and the workflow do not change. The
  way is the session's choice. The other fix of the test files, b08ed786, which reads the backslashes in the names of
  the test files, is in `base`. No fix exists for the templates that the maps name with Windows paths ("Local tests").
  Ticket [038](tickets/038-backslashes-in-referenced-file-paths.md) is that fix (Dec 5).
- **The approval of ticket 013** (Nov 23). @Pauli approved [013](tickets/013-text-geometry.md), the geometry methods
  of the texts and the rectangles, with the choices of the session under "Ratkaisut". Among them is the pose of a
  text: the innermost step of the placement of a text is its pose, the location and the angle of the text, and the
  mirror of the Y axis with which the drawing lays out the text moves into the shapes. In the maps of the comparison,
  the steps of the collector give the pose bit for bit when the mirror moves out. So the top left corner of a text run
  is in the coordinates of its placement, whose Y axis points up, and its glyphs lie below it: section 03 of
  [Specification.md](Specification.md) and the entry *tekstijuoste* of [Glossary.md](Glossary.md) say so. The branch
  is `feature/text-symbol-geometry`, rooted at `feature/palette-stack` after ticket 012 (903e6bde). The old branch
  `feature/text-geometry` stays as it is.
- **The handover and the record** (Nov 24). @Pauli: the handover held notes that the next steps do not need, which
  each new session loaded. Each piece of work keeps a handover and a record (`AGENTS.NotPurplePen.md`, "The handover
  of a piece of work"). `Progress.md` became this record, [Handover.md](Handover.md) holds the present state, and the
  instructions that were out of date or wrong were removed or marked in the same commit (@Pauli, Nov 24).
- **The baselines of Course 5 in base** (Nov 24). The baselines `layer`, `layersprint` and `none` of `Course 5` in
  `src/TestFiles/bitmapcreate/blend` stay upstream's in `base`, although the renderings of `base` differ from them by
  up to 13 levels, below the threshold of the comparison (collecting run 45411669313). `basewithfixes`, `dev`,
  `feature/svg-target` and `feature/palette-stack` have versions of their own, which differ from those renderings, so
  a change of the baselines in `base` would make each merge of `base` into them conflict, the merges of
  `tools/push-wip.sh` and of `tools/int-worktree.sh` too. The renderings of `feature/palette-stack` at 0d2148b3 are the
  same bytes as its own baselines (collecting run 45414396370, `experiment/collect-palette-stack-course5`), so the
  epic has nothing to update (@Pauli, Nov 24).
- **The local run of the Skia tests** (Nov 23). @Pauli: the instructions do not tell a session to run tests that are
  known to fail. The local run of `Map_Skia.Tests` is `tools/linux-renderings.sh`: it does not judge an image
  comparison by its baseline, it leaves out the cases of `FallbackFindsAFontFor`, and each of its tests passes ("Local
  tests"). The tickets 011, 012, 013, 023 and 024 say so (@Pauli, Nov 23).
- **The terms of ticket 013** (Nov 23). By the rule "The names of the concepts without a name", the session added to
  [Glossary.md](Glossary.md) the terms of the texts, the rectangles and the point symbols that ticket 013 uses
  ([GlossaryHandover.md](GlossaryHandover.md), "Decided").
- **The choices of the session in ticket 013** (Nov 23). By the rule "The session resolves matters", the session
  chose these, which the ticket gives under "Toteutus". The pose of a text and of a grapheme of a text along a line is
  `Pose.ToMatrix()`, and the step of a grid and the poses of its texts are the matrices of the drawing without the
  mirror. `Glyph.MakeClippingObjects` takes an outer placement, for the center point of a text.
  `TextSymbol.WrappedLineWidths` (internal) gives the widths of the lines to the geometry method. `PathShape.GetCorners`
  gives the corners of a rectangle to the collector and to the framing rectangle. The collector keeps the steps of the
  drawing, so its text runs keep the corners of the drawing, and only the comparison moves the mirror. The comparison
  holds 0 and -0 the same, as the mirror changes the sign of a zero.
- **The choices of the session in the local Linux runs** (Nov 23). By the rule "The session resolves matters", the
  session chose these. The fontconfig file of `tools/windows-fonts.sh` gives Segoe UI as the family of each pattern.
  Without a family, Skia on Linux gives no typeface for a family that is not installed, and 15 tests stopped on a null
  reference in `SkiaFontManager.CreateTypeface`, as the code expects a typeface, which Skia on Windows always gives.
  `tools/linux-renderings.sh` and `tools/compare-renderings.py` make the comparison of the Linux renderings with and
  without a change, and `tools/compare-images.py` counts a pixel by the largest difference of its channels.
- **The approval of ticket 012** (Nov 23). @Pauli approved [012](tickets/012-area-geometry.md), the geometry
  methods of the area symbols and the graphics objects, with the choices of the session under "Ratkaisut":
  - `AreaLikeSymDef` and `GraphicsSymDef` override `SymDef.MakeClippingObjects`. `AreaLikeSymDef` gives the path with
    holes of an area symbol to the internal abstract `MakeClippingObjects(SymPathWithHoles, SymColor)`, which
    `AreaSymDef` and `AreaComboSymDef` implement.
  - `LineLikeSymDef` has the internal abstract `MakeClippingObjects(SymPath, SymColor)`, which `LineSymDef` and
    `LineComboSymDef` implement.
  - The clipping objects of the area border are those of its line symbol definition, with the main path and then
    each hole as the base path.
  - The pen of a `GraphicsLineSymbol` is a `Stroke` with its width, caps and join and `GraphicsUtil.MITER_LIMIT`.

  At @Pauli's request, the session checked the choices against the code and the Mapper import. The Mapper import
  makes an `AreaComboSymDef` whose component definition is a `LineComboSymDef` or another `AreaComboSymDef`, so both
  internal methods are necessary. The maps of the comparison have no such component definition and no area border
  that is a double line, so the structure tests construct them. A test that the session did not commit made the
  clipping objects by the choices: they are the same as those of the collector in each palette color coverage of the
  area symbols and the graphics objects of the 172 maps of the comparison. @Pauli let the session write the ticket in
  the terms of the glossary, and add the terms of the area symbols and the graphics objects to it (Nov 23). The
  branch is `feature/area-symbol-geometry`, rooted at `feature/palette-stack` after the merge of ticket 011. The old
  branch `feature/area-geometry` stays as it is.
- **The approval of ticket 011** (Nov 23). @Pauli approved [011](tickets/011-line-geometry.md), the geometry
  methods of the line symbols, with the choices of the session in it and the extension of fix 021 to the OCAD metric
  as a part of its work. The extension is made on `fix/ocad-dashes-on-curves`, as ticket 021 decides, and the branch
  of the ticket is `feature/line-symbol-geometry`, rooted at `feature/palette-stack` after the extension is merged
  into it. The old branch `feature/line-geometry` stays as it is.
- **The choices of the session in ticket 011** (Nov 23). By the rule "The session resolves matters", the session
  chose these, which the ticket gives under "Ratkaisut" and @Pauli approved with it: the clipping objects of a line are
  the results of the channel conversions that Skia, PDF and SVG share, the runs of dashes in the euclidean measure and
  the repeated placements with a euclidean step; the structure of a line is calculated in the geometry method and gets
  no public units until an encoding needs them; the dashes, the runs and the paths of the repeated placements on a
  curve are polylines of the flattened path, as in the drawing; the names `SinglePlacement`, `RepeatedPlacement`,
  `Pose` and `OffsetPathShape`; a run has at least two dashes and a repeated placement at least two poses; a repeated
  placement does not turn a glyph of one circle at its origin; and the innermost step of a text placement of the
  collector, which mirrors the Y axis, is left to ticket 013.
- **The choices of the session in the implementation of ticket 011** (Nov 23). By the rule "The session resolves
  matters", the session chose these, which the ticket gives under "Toteutus": the end dashes of a line are single
  dashes, and a run is in one region of the path, which ends at the corner points and the dash points, at the quarters
  of a Bezier curve with the OCAD spacing, and at the straight segments with the OCAD metric (`SymPath.GetEdgeRegions`);
  the period of a run is the one that makes the longest run; the glyphs of `SpacedDecrease` are single placements, as
  they decrease in size and spacing; of two glyphs whose next step differs, the first is single; with the OCAD metric
  and the measure of the quarters, the glyphs of a shortened line are found along the shortened path, in the drawing
  and in the geometry method; and the base baselines of fix 021 with the extension are in
  `prs/021-ocad-dashes-on-curves-base/`.
- **The allowed difference of the dashes of a border** (Nov 23, ticket 011). @Pauli: the differences are vanishingly
  small. The comparison with the collector allows 0.01 mm for the clipping objects that the expansion of an offset
  path makes (`SymbolCoverageComparison.OffsetPathTolerance`), and 0.0001 mm for the other expanded clipping objects.
  An offset path moves a dash aside with the miter at a vertex, whose direction comes from the piece between the end
  of the dash and the vertex. That piece is at least 0.05 mm (fix 020). A run measures the end of the dash from its
  own start, and the drawing from the start of the line, so the end rounds to another float, and the miter turns by
  that rounding divided by the length of the piece. The difference is at most about the offset, times the miter
  factor, times that angle: about 0.006 mm at 500 mm from the origin, with an offset of 1 mm and the miter limit 5.
  The seventh dash sample showed 0.00027 mm. A pixel at 600 dpi is 0.042 mm, and a fault is a missing dash or a dash
  in the wrong place, tenths of a millimeter. The structure of the lines and the decision "The borders of double
  lines" (Nov 20) do not change.
- **The order of the drafts** (Nov 23). The session's choice, which it recommended to @Pauli: 011 is implemented
  first, as the other drafts build on its forms. 012 is written again as a ticket while the runs of 011 go on, as its
  borders use the geometry method of the lines, then 013, and 009 and 010 last.
- **The selected glyph parts of an area pattern** (Nov 23). @Pauli decided question 2 of the draft 009. When the fill
  mode of an area pattern (`PatternFillMode`) is `CompletelyInside`, `CenterInside` or `PartiallyInside`, the glyph
  parts that it selects are clipping objects of the palette color coverage of the area symbol with the full coverage
  (`CoveragePrototype.FullCoverage`). The area pattern has no palette color coverage of its own for them. As a concept,
  @Pauli would take the palette color coverage of the area pattern. But the full coverage is clearly easier to render:
  Skia, PDF and SVG write the selected glyph parts as shapes, as the glyph parts of a point symbol. With the palette
  color coverage of the area pattern, an encoding writes the periodic coverage clipped by the shapes of its own glyph
  parts, and the antialiasing applies twice at their edges. Or the encoding reads the fill mode and draws the glyph
  parts directly, and then pass 2 resolves the difference of the fill modes, which section 03 of the specification
  gives to pass 1. The shapes of the selected glyph parts are the shared shapes of the glyph of the area pattern
  (`PatternInfo.patternGlyph`).
- **The fill modes select each glyph part** (Nov 23). @Pauli: the fill modes `CompletelyInside`, `CenterInside` and
  `PartiallyInside` select each glyph part of the element of an area pattern by its own points and center, as the
  drawing of upstream (`GlyphPartFilter`) and Mapper do, and not the complete element. Sections 02 and 03 of the
  specification say that a fill mode selects the complete elements. Ticket 009 refines them, and the entries
  `AreaSymDef.PatternFillMode` and *valitut elementit* of [Glossary.md](Glossary.md), with this.
- **The coverage prototype of an area pattern in a palette color** (Nov 23). @Pauli: when the glyph parts of the
  element of an area pattern are in several palette colors, the area pattern has a coverage prototype in each of these
  palette colors (`AreaPatternPrototype`: the `AreaSymDef`, the index of the area pattern and the palette color). G is
  a binary selector that tells for each point of the plane if the point is in the coverage, and the area pattern
  covers different points in each palette color. `CoveragePrototype.Covers(PointF)` stays as it is. Section 02 of the
  specification gives an area pattern as an index in `AreaSymDef.patterns`. Ticket 009 refines it, and the entry
  `CoveragePrototype` of [Glossary.md](Glossary.md), with this.
- **The approval of ticket 009** (Nov 23). @Pauli approved [009](tickets/009-pattern-instances.md), the coverage
  prototypes of the hatchings and the area patterns, with the choices of the session under "Ratkaisut": the names
  `HatchingPrototype`, `AreaPatternPrototype`, `SymbolCoverage.Transformation`, `SymbolCoverage.ExpandPrototype` and
  `CoveragePrototype.GetNormalForm`; M with the offset of the coverage prototype, also `hatchOffset`, and an expansion
  with the steps of the drawing; an irregular area pattern, whose normal form keeps the translation of M; the precision
  of the normal form, 10⁻⁶ for the linear part and 0.0001 mm for the translation; the order of the palette color
  coverages of a symbol; the helper of the coverage comparison; and the removal of the collector. The branch is
  `feature/pattern-prototypes`, rooted at `feature/palette-stack` (86df0a59). The ticket refines sections 02 and 03 of
  the specification and the glossary with its three decisions above.
- **The refinements of ticket 009** (Nov 23). @Pauli let the session refine [Specification.md](Specification.md) and
  [Glossary.md](Glossary.md) by ticket 009: the coverage prototype of an area pattern is in one palette color (section
  02, `CoveragePrototype`); a fill mode selects each glyph part (sections 02 and 03, `AreaSymDef.PatternFillMode`); the
  selected glyph parts are clipping objects of the palette color coverage with the full coverage (section 03); and an
  irregular area pattern is not periodic, as of its translations only the identity is certain to be a symmetry
  (sections 02 and 03, *jaksollinen peitto G* and *kokoonpano*). By the session's choice, the entry *valitut
  elementit* is now *valitut glyyfin osat*, as a fill mode selects glyph parts.
- **The choices of the session in the implementation of ticket 009** (Nov 23). By the rule "The session resolves
  matters", the session chose these, which the ticket gives under "Toteutus":
  - The normal form reduces the translation of M as the coefficients of the basis of the lattice, and rounds each
    coefficient to a whole number of steps of about 0.0001 mm along its basis vector. A coefficient that rounds to 1
    is 0, so the rounding does not separate configurations at the edge of the fundamental domain. The translation of
    an irregular area pattern is rounded to 0.0001 mm in the coordinates of G.
  - An area pattern whose fill mode selects glyph parts has no coverage prototype, as no palette color coverage refers
    to it.
  - The internal geometry method of the areas takes the angle and the rotation center of the area symbol
    (`MakeClippingObjects(SymPathWithHoles, SymColor, float, PointF)`), an extension of the method of ticket 012.
  - `SymbolCoverage.ExpandPrototype` is a method, and the map does not keep its result: the expansion is a channel
    conversion, and it can be large. The expansion of the full coverage is a usage error.
  - `CoveragePrototype.Covers` of a line part of a glyph covers the stroke shape of its flattened path, with its caps,
    its joins and the miter limit.
  - The names of the properties of the coverage prototypes: `Definition`, `Index`, `Hatching`, `Pattern` and `Color`.
  - The old drawing code does not change, so the lattice of `DrawPatternRows` and the filter of the fill modes are in
    two places, and the full run of the branch is without a collecting run.
  - The check that each placement gives its poses covers the expansions too. Where a structure test compared a count
    with the collector, it checks the positions of the first and the last glyph along the line.
- **The script of the font step in a file** (Nov 23). @Pauli: the step "Check the machine and install the fonts it
  lacks" of `.github/workflows/tests.yml` runs the script `.github/scripts/check-machine-and-install-fonts.ps1`, and the
  change goes into `base` when its run passes. The runner writes the script of each step into the log before it runs it.
  So the workflow commands of the script (`::error` and `::warning`) were text in the log of each test job, also when no
  error occurred, and a search of the log for errors found them. The script in the file is the script of the step, with
  a header and `$ErrorActionPreference = 'Stop'`, which the runner sets for a step of `pwsh`. The change is on the
  branch `ci/machine-check-script`, rooted at `base` (d256a9e8). Its run passed on `experiment/machine-check-script` at
  07cd5539 (Tests 45266991378): each group ran its tests, no log holds the text `::error`, and the step gives the output
  that it gave before. It is merged into `base` (67836a4f), and the Tests run of `base` with it passed (45269595027) in
  the same way.
- **The feature branch of an integration worktree** (Nov 23). @Pauli: `tools/int-worktree.sh` fetches the feature branch
  from origin. Before, it merged the branch by the name given: without a local branch in the clone it stopped, and it
  merged a local branch that was behind origin without a word. The session chose how it treats a local branch: it merges
  the local branch when the local branch holds all the commits of origin, so that a local run of commits that are not
  pushed stays possible. It merges the branch of origin when the clone has no local branch or the local branch is behind
  origin, and it says so. A local branch that diverged from origin, as after a rewrite of its history that is not pushed
  yet, is merged when the integration branch holds none of the commits that only origin has: on the first call, after
  `REBUILD=1`, and after such a merge. Otherwise the script stops and names `REBUILD=1`, which `README.md` of the tools
  gives for a rewrite.
- **The archiving of a cloud session** (Nov 23). @Pauli let the session of Nov 23 that finished ticket 011 archive its
  transcript, and it runs `archive-if-due.sh claude` of the branch `sessions` of `pauliojanpera/windows-fonts` every
  minute in a background command, from a clone of that branch in `~/session-archive`. The commits of the archive
  carry no co-author line. This changes the rule of Nov 18 that a session of the work does not start the script that
  archives it ([README.md](README.md), "Sessions"), for a session that @Pauli lets archive.
- **The archiving of a local session** (Nov 23). The brief of the session that made ticket 013 asks it to start the
  archiving of the session ("The archiving of a cloud session"). On @Pauli's machine, `archive-if-due.sh` archives
  each transcript of the machine, also those of his other projects: 530 transcripts and 99 of subagents on Nov 23. So
  the session archives its own transcript alone, every ten minutes, with `archive-session.sh local <transcript>`, as the
  local archive of Nov 15 did ("Archive 2 transcripts of local"). The session's choice.
- **The session resolves matters** (Nov 23). The session resolves a matter itself, as well as it can, when the
  knock-on effects of its choice are not unreasonable. It records each such choice in this list as the session's
  choice, so that @Pauli can review it. A matter whose knock-on effects are large stays his: for example a change of
  the specification or of an approved ticket, a push or a merge into `base`, `basewithfixes`, `dev` or `master`, and
  the points under "Waiting on @Pauli".
- **The framing line of texts** (Nov 19). The framing of a text run is one line in the instances, a stroke of the full
  width with the joins of the symbol, as in OCAD's PDF export. OCAD's own drawing leaves the same holes as Skia and
  Cairo with one pen, so the holes that the intermediate pens of Purple Pen fill are no faults against OCAD (question
  2 of ticket 013, [oracles/ocad-framing.md](oracles/ocad-framing.md)).
- **The text runs** (Nov 19). Each word, or each grapheme where the character spacing is more than 0, is a text run
  at its own position, as the drawing and the collector make them. The channels take positioned runs as they are
  (question 1 of ticket 013).
- **The shared shapes of the glyphs** (Nov 18). The point symbols share the shapes of their glyph: each part of the
  glyph is one shape, which each symbol places with its own placement (ticket 008).
- **The collector as the oracle until ticket 009** (Nov 18). The collector is the oracle of the tests during the
  tickets 008 to 013. Ticket 009 removes the internal option `omitHatchingsAndPatterns` and ends the use of the
  collector as the oracle, and the coverage comparison then compares the colors with hatchings and patterns too.
- **The conflicts with dev** (Nov 18). The palette-stack branches may conflict with `dev`. A comparison of their
  implementation with the one in `dev` is a later investigation.
- **The fixes of upstream that a ticket separates** (Nov 18). When the work of a ticket fixes a fault of upstream, the
  fix gets a ticket of its own, from `tickets/bug-template.md`, and a `fix/` branch, and the first ticket names it
  under "Erotetut alatehtävät".
- **The epic and its branch** (Nov 18). Ticket 000 is the epic of the work, from `tickets/epic-template.md`.
  `feature/palette-stack` collects the parts that are done, as `feature/svg-target` collects the SVG work. A merge
  into it names the work that it brings and lists the commits, as a merge into a shared branch does.
- **The screens of the process inks** (Nov 18). Nobody prints from OCAD 6 to 8 files now. So the process inks are the
  same for all maps and have no halftone screen. OCAD 6 to 8 give screens to the process inks in their symbol header,
  and the screens stay in it through an OCAD 6 to 8 round trip.
- **No fallback for files that Purple Pen wrote** (Nov 18). Purple Pen does not read its course files back as maps.
  So `fix/ocad11-utf8-strings` reads an OCAD 11 or later file in UTF-8 only, also where an earlier Purple Pen wrote
  the file in the 8-bit code page.
- **The text dumps of the OCAD course files** (Nov 18). The OCAD export writes the transparency (`t`) in each color of
  OCAD 9 and later, as OCAD does. So the 30 expected text dumps of the OCAD 9 and 11 course files of `ControllerTests`
  get `t100` in each color. The criterion of ticket 004 that no baseline moves meant the image baselines, and the
  change of the dumps is a justified correction.
- **The source of the clipping objects of pass 1** (Nov 18). The data structure of the instances is the interface
  between pass 1 and pass 2: pass 1 makes it, and pass 2 and the tests of the instances read it. Its clipping objects
  are geometry: a filled shape with its fill rule, a stroked shape with the width, caps, joins and miter limit of its
  line, or a text run, each with an affine placement. The collector is the adapter of pass 1 between the drawing code
  of the symbols and this data structure: it implements `IGraphicsTarget` and turns the drawing calls of the symbols
  into instances. Geometry methods of the symbols can later make the same instances directly, in place of the
  adapter. If the collector becomes needlessly complex, the work makes the instances with geometry methods of the
  symbols at once.
