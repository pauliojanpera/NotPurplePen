# The tools of the palette-stack work

Scripts for the steps that each ticket of [the specification](../Specification.md) repeats. They need bash,
Python 3 with Pillow, git, the GitHub CLI signed in to the repository, and the .NET 10 SDK in `~/.dotnet/dotnet`
(or the `DOTNET` variable). The comment at the top of each script tells its options and its output.
`../../SvgDevLoop/` has the scripts that this folder uses as they are: `wait-run.sh`, `fetch-artifact.sh` and
`record-baselines.py`.

- `map-inks.py` prints the inks of an OCAD or Mapper file and the ink components of each of its colors, in one form
  for all formats.
- `ocad-string-encodings.py` tells whether the parameter strings of OCAD files encode their non-ASCII characters as
  UTF-8 or as an 8-bit code page, and whether OCAD, Mapper or Purple Pen wrote each file.
- `compare-images.py` counts the pixels in which two renderings differ and can mark them in red on a copy.
- `windows-fonts.sh` fetches the fonts of the workflow's Windows machine from the branch `linux` of
  `pauliojanpera/data-archives`, and writes a fontconfig file that offers only these fonts. The local runs of the Skia
  tests set `FONTCONFIG_FILE` to it.
- `linux-renderings.sh` is the local run of the tests that draw with Skia: it runs `Map_Skia.Tests`, or the test project
  that `--project` names, `MapModel/Test_MapModel` or `PurplePen_Tests`, with these fonts, without judging an image
  comparison by its baseline. Each test of the three projects passes in it. It keeps each rendering that differs from its
  baseline, and the trx of the run.
- `compare-renderings.py` compares two runs of `linux-renderings.sh`: it lists the images whose renderings differ
  and the tests whose outcome differs.
- `crlf.py` gives files CRLF line endings again after a tool wrote them with LF.
- `keep-eol.py` gives an edited file back the line endings of its committed version, and gives the new lines CRLF.
  It is for the sources that mix CRLF with lone LFs, whose lone LFs `crlf.py` would change.
- `int-worktree.sh` makes or updates the local integration worktree of a branch rooted at upstream: `base` with the branch
  and the fixes of the tests that a run on Linux needs merged in. `--base` names another base branch. The
  integration branch is never pushed. The script fetches the branch from origin. It merges the local branch of the clone
  instead when the local branch holds all of it, so that commits that are not pushed can run. A local branch that is
  behind origin gives way to origin. A local branch that diverged from origin is merged only when the integration branch
  holds no commit that only origin has: after a rewrite that is not pushed, `REBUILD=1` makes it so.
- `push-wip.sh` rebuilds and pushes the `wip/linux/` branch of a branch for a full run on `base`, or on another base
  branch that `--base` names, and can collect the moved images. It pushes
  the collecting run to `experiment/collect-<name>`, on a commit whose `tests.yml` makes its tests collect, so it
  needs no write of the GitHub API. Its commits list the ten branches merged into the branch last, which the site
  shows with a trial build.
- `map-color-suggestions/` prints which IOF colors the program suggests for the palette colors of map files, and counts
  the suggestions from the symbols and from the names and those in which the two disagree (ticket 076). The resolution of
  the ticket has the counts of the test maps.
- `union-probe/` is the probe of tickets 032 to 034: it unites the outlines of the clipping objects of the palette
  cutters of a map with the geometric conversions of Skia, and checks each union with samples without antialiasing,
  and whether the even-odd rule fills the same samples as the nonzero rule (`all`, `unite`). It finds and reduces the
  cases that Skia unites wrongly (`minimize`, `variants`, `centerline`, `spikes`), traces the steps of the union of
  the largest group of a palette cutter (`halves`, `steps`, `outline`), tries the variants of the simplification of an
  outline (`strokevariants`, `orientcheck`) or of a union (`opvariants`), and judges the check of the path operations
  against the samples (`verdicts`) and times the union (`timing`, `timingz`). It shows where a union differs from the
  outlines (`where`), which stroked shapes have a pen of no width (`strokes`) or a middle outside the union
  (`dropped`), and which pens lie near the pixels where an image of the SVG loop differs (`near`). Its commands are in
  `Program.cs`.
  Record.md, "The causes of the wrong unions of Skia", gives what it found.
- `recipe-pictures/` draws the pictures of `../../Recipes/` that show the recipe panel and the menu of the recipes, in
  English or in Finnish, from the real main window without a display. A ticket that changes the panel draws them again.
  The names of the pictures and their recipes, steps and choices are in `RecipePictures.cs`. The event is that of Lord
  Hill in `src/TestFiles/courseprinting/`, whose two files are first copied to the folder that the pictures show, for
  example `/home/user/Events/Lord Hill/`, with the name `LordHill.ppen` for the event.
- `ticket-009/` holds the check of the choices of ticket 009, a test file for `Map_Skia.Tests` that compares their
  coverage with the drawing (`PatternPrototypeCheck.cs`), and the count of the hatchings and the area patterns of the
  test maps (`CountPatterns.cs`, with its output).

## A ticket's loop

`../README.md` tells the workflow of the tickets and the branches. These are its steps with the scripts.

1. The feature branch is rooted where `base` meets upstream (`git merge-base origin/base upstream/master`). Work in
   its worktree. Commit often and push the feature branch: its push runs nothing.
2. `int-worktree.sh` after each commit that the local tests need, then `linux-renderings.sh` in the integration worktree
   with a filter for the ticket's own tests and a few existing tests that go through the changed code. A branch rooted
   at `dev` needs no integration worktree: its own worktree runs the tests. On `base`, `Test_MapModel` and
   `PurplePen_Tests` build only for Windows, so their local run needs a worktree that holds `dev`. Do not run the tests
   that draw in another way: their image comparisons fail on Linux
   (`project-coordination@main:notpurplepen/archive/PaletteStack/Handover.md`, "Local tests").
   After a rewrite of the feature branch's history (an amend or a rebase), `REBUILD=1 int-worktree.sh`.
   A change of the drawing code is compared on Linux with the drawing without it: `windows-fonts.sh
   ~/windows-fonts-linux` once, then `linux-renderings.sh` in the integration worktree of the base of the change, for
   example `feature/palette-stack`, and in the integration worktree of the change, each with a new results folder.
   Then `compare-renderings.py <results without> <results with>` lists the images that the change moves on Linux. A
   change that does not change the drawing moves none.
3. `push-wip.sh --collect` when the change is complete and can change the drawing. The script prints the id of the
   collecting run, on `experiment/collect-<name>`. Wait for it with `wait-run.sh`, then fetch each group's images:
   `fetch-artifact.sh <run id> rendering-differences-<group> <folder>`.
   A change that cannot change the drawing, for example because it does not touch the code that the drawing runs,
   keeps the images as they are. Its full run is `push-wip.sh` without `--collect`, and the ticket is done when that
   push's Tests run passes (@Pauli, Nov 18).
4. `record-baselines.py --dry-run --base origin/base <folder> <feature worktree> <wip worktree>` tells which
   images the change moves. Record on the feature branch only the baselines that the change itself moves. An image
   that it writes to the wip side is a baseline that `base` moved too: it needs a decision of its own. When `base`
   added or changed the baseline for a test of its own, and the change moves it, the image belongs to the merge of the
   branch into `base`: keep it in `../prs/<ticket>-base/`, at its path in the repository below that folder, and
   give `push-wip.sh` the option `--base-baselines` with that folder at each push.
   A new comparison has no baseline: the collecting run leaves its rendering as `<baseline>_actual.png`, which
   `record-baselines.py` writes on the feature branch as `<baseline>.png`. Skia's comparisons allow no difference,
   so a rendering made on this machine is no baseline.
5. Commit the baselines on the feature branch, push it, and `push-wip.sh` again. The ticket is done when that push's
   Tests run passes.

The renderings of a local run are not the suite's. With the fonts of the Windows machine, the texts still render
differently, since FreeType rasterizes them on Linux and DirectWrite on Windows. So a local run tells which images a
change moves, and not what the images must hold.
