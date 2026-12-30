# NotPurplePen

This fork's own instructions. `AGENTS.md` beside this one came from upstream and describes the code; where the two disagree about how work is built, tested or delivered, this file is the one that applies.

## The work and its tracking

`doc/devdocs/Introduction.md` tells what NotPurplePen is, what it consists of and where its parts are: read it first. The descriptions and the tools of the work are in `doc/devdocs/`. The tickets, their resolutions and the handovers are in the private repository `project-coordination`, in `notpurplepen/`, whose clone is beside this one (`../project-coordination`). Its `CLAUDE.md` holds the rules of the tracking. `CLAUDE.prototype.md`, a copy from that repository, holds the common rules of all projects, among them what to do when the developer writes and how to make a question.

## No subagents

The work uses no subagents.

## Where the work is built, tested and tried

Every build and every test run happens in GitHub Actions. A change that has not run there has not been checked, and saying it "should work" is not a result. `AGENTS.md` opens with Visual Studio 2022, `msbuild` and a local `dotnet test`: the work does not use them, and its "Build and Test Commands" section describes a machine that this project does not use.

The developer has a Windows machine for a trial by hand that GitHub Actions cannot do, for example to open an exported file in OCAD. It is not in daily use for development, and nothing is built or tested on it as a routine. There is no Mac: the package that GitHub Actions builds from `dev` is the only check of the macOS version, and a ticket does not plan a trial on a Mac. When GitHub has no Mac free, `dev` gets no macOS package, and its job is not started again.

## Branches

| branch | holds |
|---|---|
| `base` | upstream, what it takes to build and test upstream here, and this fork's identity -- upstream may not be built under Purple Pen's name |
| `basewithfixes` | `base`, plus the bug fixes offered upstream |
| `dev` | `basewithfixes`, plus the fork's features and the changes of behaviour that come with them, without upstream's WinForms application and the graphics targets that only it and its tests used |
| `master` | the same as `dev`, as a release |

A change is made on a branch of its own, rooted at the branch it is meant for:

- something that could be offered upstream is rooted at `upstream/master`, so that it carries nothing else and can be offered as it stands;
- something that is this fork's alone is rooted at `dev`.

A change to a test baseline belongs in the same branch as the change that moved the output, and nowhere else. `basewithfixes` therefore carries baselines moved by fixes offered upstream, and never ones moved by a feature.

A merge into `dev` that brings a change of a file that `dev` does not have, for example a file of `src/PurplePen/`, keeps the file out. It also keeps out the code under `#if !PORTING`.

## A branch is verified from a wip branch

```
git checkout -b feature/<name> upstream/master     # or: dev
...
git checkout -b wip/win+linux/<name> base          # or: dev
git merge feature/<name>
git push origin wip/win+linux/<name>
```

The work stays on the feature branch, rooted at what it is meant for, carrying nothing else. The `wip/**` branch is where it is run: rooted at `base` for what could go upstream, at `dev` for what could not, with the feature merged into it. The push runs the tests and publishes an installable package for each platform that the branch names to <https://pauliojanpera.github.io/NotPurplePen/> under `trial/`. The package does not wait for the tests: it says the branch builds, and the test run says the rest.

A wip branch names its platforms: `wip/win/<name>`, `wip/linux/<name>` or `wip/win+linux/<name>`. The macOS packages come only from `dev`, so a wip branch does not name `mac`, and it does not leave the platforms out, because `wip/<name>` is packaged for macOS too. The name picks the packages and nothing else; the tests run the same for every wip branch.

The trial is named after `<name>` alone and keeps the newest build of each platform; each file's name says which platform it is for. Pushing a commit that is up as `wip/linux/<name>` to `wip/win/<name>` as well adds Windows packages beside the Linux ones without running the tests again, since a commit is tested once whichever branches it reaches.

It has to be that way round. A push runs only the workflows that are in the branch pushed, and a branch rooted at `upstream/master` has none, so pushing the feature branch itself runs nothing.

A push to `experiment/**` runs the tests and produces nothing to install.

A branch is finished when that package can be downloaded, not when it is pushed.

Work on the SVG target, and nothing else, is checked as it goes by its own loop: a push to `svg/<name>`, rooted at `base` with `feature/svg-target` merged in, runs `.github/workflows/svg.yml`, whose verdict comes back as the check run "SVG loop report" and the branch `svg-results/<name>`; the work is finished, as all other work is, only after a full run on a `wip/` branch. Its requirements are the task post /id/135 in the repository `project-coordination`, and its progress, which says where the work stood, is `project-coordination@main:notpurplepen/archive/SvgTargetProgress.md`.

## A feature has to be reachable in the application that ships

The installer carries `AvPurplePen`, the Avalonia application, and `PdfConverter`, and nothing else. A feature branch carries the core change and the Avalonia dialog together, so that the feature can be tried.

`dev` does not have upstream's WinForms application, `src/PurplePen/`. These parts of `AGENTS.md` do not hold in `dev`:

- **The graphics targets.** `dev` has `Map_SkiaStd`, `Map_PDF` and the fork's `Map_Svg`. It does not have `Map_GDIPlus`, `Map_WPF`, `Map_D2D` and the iOS projects.
- **The WinForms application.** The classes that `AGENTS.md` places in `PurplePen/`, for example `Controller` and `EventDB`, are in `src/PurplePenCore/`. A dialog that is ported to Avalonia is read from upstream: `git show upstream/master:src/PurplePen/<file>`.
- **The constant `PORTING`.** No project of `dev` defines it, and no code of `dev` tests it. A command method has only the code of AvPurplePen.
- **The prints and the exports.** The recipe panel (`RecipePanelViewModel`) prints and exports, also for the commands of the File menu, over the core in `src/PurplePenCore/PrintAndExport/`. `dev` does not have the dialogs of upstream that did it, for example `CreateOcadFilesDialog` and `PrintDescriptionsDialog`, their view models, their commands and the methods of `Controller` that the commands called, for example `Controller.PrintDescriptions`. `PrintAndExportRunner.CreatePreview` gives the pages of a preview, and the page view of the main window (`PageView`) shows them in place of upstream's `PrintPreviewDialog`. The class `RecordedPageDrawing` of `AGENTS.md` is `PreviewPageDrawing`.
- **The owner of a dialog.** `DialogService` gives a new dialog the active window as its owner, and not the topmost dialog (`DialogService.GetActiveOwner`), because some dialogs stay open beside the main window and do not block it.
- **The tests.** `PurplePen_Tests`, `Test_MapModel` and `PdfConverter.Tests` target `net10.0`, and `TestUtil.Skia` compares the images of all the tests.

## Commit messages

What the change does, and what in the code made it necessary. Not why someone would want the feature.

## How the work is done

- **Language.** The documents are in Simplified Technical English, with each paragraph, list item and quote on one line, and with LF line endings. A word that the glossary (`doc/devdocs/PaletteStack/Glossary.md`) does not have gets an entry before a ticket that uses it goes for approval.
- **A cloud session.**
  - Clone the repository with `git clone --filter=blob:none`, and make a worktree for each branch. Push with `git -c push.negotiate=true push origin <branch>`. A `git log -S` in a partial clone fetches the blobs of the whole history, and takes too long.
  - With `dot.net`, `builds.dotnet.microsoft.com` and `api.nuget.org` allowed, `dotnet-install.sh --channel 10.0.1xx --install-dir ~/.dotnet` installs the SDK, from the feature band that `global.json` takes. The SDK is `~/.dotnet/dotnet`, outside `PATH`.
  - The projects of PDFsharp run GitVersion, which runs `dotnet` from `PATH`, so a build has `~/.dotnet` in `PATH`. GitVersion needs the whole history: in a shallow clone, `git fetch --unshallow --filter=blob:none origin` gets it. Its LibGit2Sharp cannot open a repository whose config names `extensions.worktreeConfig`. `git sparse-checkout` sets it, so do not use it in the clone.
  - The proxy refuses the writes of the GitHub API. `git push` and the reads of `gh` work.
- **On the workstation.** The clone `~/Documents/Projects/pauliojanpera/NotPurplePen` stays on `dev`. The worktrees are in `~/Documents/Projects/pauliojanpera/npp-worktrees/`, and `data-archives` is in `~/Documents/Projects/pauliojanpera/data-archives`.
- **Local tests.** A branch rooted at `dev` runs its tests in its own worktree. A branch rooted at upstream lacks the test tools of `base`, so its tests run in the integration worktree of the branch (`doc/devdocs/PaletteStack/tools/int-worktree.sh <clone> <branch> <worktree>`): `base` with the branch and the fixes of the tests that Linux needs (`fix/case-of-test-file-names`) merged in. The tools below are in `doc/devdocs/PaletteStack/tools/`.
  - The local run of `Map_Skia.Tests` is `linux-renderings.sh <worktree> <results folder>`, with the fonts of the workflow's Windows machine (`windows-fonts.sh ~/windows-fonts-linux`; on the workstation with `FONTS_REMOTE=~/Documents/Projects/pauliojanpera/data-archives`). Each of its tests passes, and a test that fails is a fault of the change. It does not judge an image comparison by its baseline, and it leaves out the cases of `FallbackFindsAFontFor`. `compare-renderings.py` compares its renderings and outcomes with those of a run without the change. Do not run `Map_Skia.Tests` locally in another way: on Linux, the texts render differently from the baselines of the Windows machine, and some tests need fonts that the branch `linux` lacks.
  - `linux-renderings.sh --project PurplePen_Tests` runs the tests of the core in the same way, and `--project MapModel/Test_MapModel` those of the map model, in a worktree that holds `dev`. Each of these tests passes, and a test that fails is a fault of the change. A test names its files in their letter case, compares a text of several lines with `TestUtil.AssertEqualText`, gets an absolute path from `TestUtil.GetPlatformPath`, and calls `UseLetterPaper` when its expected values are of Letter paper. A source with characters outside ASCII is in UTF-8, because the compiler reads other encodings only on Windows.
  - `PurplePenViewModels.Tests`, `AvPurplePen.Tests` and `PdfConverter.Tests` run on Linux with `dotnet test`.
  - A local rendering is no baseline: each baseline comes from a run in GitHub Actions.
- **Full runs.** `tools/push-wip.sh [--collect] --base dev <clone> <branch>`, from `doc/devdocs/PaletteStack`, pushes `wip/linux/<name>`. With `--collect`, it also pushes a collecting run to `experiment/collect-<name>`, whose tests write the image of each comparison that differs beyond its threshold, in the artifacts `rendering-differences-<group>`. `doc/devdocs/SvgDevLoop/record-baselines.py` records them. A rendering that differs from its baseline below the threshold of its comparison passes, and a collecting run leaves no image of it. To record it, the commit of the collecting run removes the baseline: a comparison without a baseline leaves its rendering. A full run takes about ten minutes.
- **The result of a full run.** It has passed when its Tests run and its Build run are complete with the conclusion `success`, and the log of each group shows that its tests ran and passed (`gh run view <run> --json jobs`, `gh api repos/pauliojanpera/NotPurplePen/actions/jobs/<job>/logs`, the lines `Passed!` and `Failed!`). A group can end without its tests. A session states a result only after it has read it, and does not wait for a run whose result no next step needs.
- **Text baselines.** The `CreateOcadFiles` tests of `ControllerTests` compare an `OcadDump` of each course file with an expected dump in `src/TestFiles/controller/ocad_create*`. A collecting run does not collect them, so a full run finds a change of the OCAD export that moves them.
- **Line endings.** The sources have CRLF line endings. Check a changed file with `git ls-files --eol`; `doc/devdocs/PaletteStack/tools/crlf.py` gives a file CRLF again. For a source that mixes CRLF with lone LFs, for example `src/PurplePenCore/CourseLayout.cs`, `doc/devdocs/PaletteStack/tools/keep-eol.py <committed copy> <edited file>` keeps its line endings.
