SVG loop: 1048 passed, 18 failed, 4 pending, 4 of them on calls the target never honors, 16 set apart for a browser

Commit 6173c6c7dcf38f60d8e951af3a20343065c278d7, run https://github.com/pauliojanpera/NotPurplePen/actions/runs/50176016615. Results are on svg-results/pattern-fill-antialiasing-dev.

## Failures (18; failures.md has each in full)

- **Overprint test lower purple**:   All controls.svg differs from its baseline, first at line 1: "<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" xmlns:npp="https://pauliojanpera.gith..." where the baseline has "<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" xmlns:npp="https://pauliojanpera.gith..."; the loop's results hold the new text as svg_export/Overprint test lower purple/All controls.svg.txt
- **Overprint test**:   All controls.svg differs from its baseline, first at line 1: "<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" xmlns:npp="https://pauliojanpera.gith..." where the baseline has "<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" xmlns:npp="https://pauliojanpera.gith..."; the loop's results hold the new text as svg_export/Overprint test/All controls.svg.txt
- **Lincoln Park**:   All controls.svg differs from its baseline, first at line 1: "<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" xmlns:npp="https://pauliojanpera.gith..." where the baseline has "<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" xmlns:npp="https://pauliojanpera.gith..."; the loop's results hold the new text as svg_export/Lincoln Park/All controls.svg.txt
- **testproj2**:   All controls.svg differs from its baseline, first at line 1: "<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" xmlns:npp="https://pauliojanpera.gith..." where the baseline has "<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" xmlns:npp="https://pauliojanpera.gith..."; the loop's results hold the new text as svg_export/testproj2/All controls.svg.txt
- **Madrona Permanent11 with area patterns as separate shapes**:   Course 1.svg differs from its baseline, first at line 1: "<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" xmlns:npp="https://pauliojanpera.gith..." where the baseline has "<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" xmlns:npp="https://pauliojanpera.gith..."; the loop's results hold the new text as svg_export/Madrona Permanent11 with area patterns as separate shapes/Course 1.svg.txt
- **JpegData-Photos**: Chromium's image of page-JpegData-Photos has 32 pixels outside the tolerance (each color channel within the range the other image takes within 1 pixel, give or take 4 levels, or at an edge within 80 levels of it, and within 0.4 of the contrast around it, once both are blurred by 1 pixel), by up to 157 levels; see differences/page-JpegData-Photos.png. The page as the application draws it is course-pages/page-JpegData-Photos.png.
- **mapexchange1 Course 5 in a file**:   Course 5.svg differs from its baseline, first at line 1: "<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" xmlns:npp="https://pauliojanpera.gith..." where the baseline has "<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" xmlns:npp="https://pauliojanpera.gith..."; the loop's results hold the new text as svg_export/mapexchange1 Course 5 in a file/Course 5.svg.txt
- **LincolnParkPrintAreas2-OneFile**:   Chromium's image of layout-LincolnParkPrintAreas2-OneFile-LincolnPark-1 has 253276 pixels outside the tolerance (each color channel within the range the other image takes within 1 pixel, give or take 4 levels, or at an edge within 80 levels of it, and within 0.4 of the contrast around it, once both are blurred by 1 pixel), by up to 222 levels; see differences/layout-LincolnParkPrintAreas2-OneFile-LincolnPark-1.png. The page as the application draws it is course-pages/layout-LincolnParkPrintAreas2-OneFile-LincolnPark-1.png.
- **OverprintTestLowerPurple-OneFile**:   Chromium's image of layout-OverprintTestLowerPurple-OneFile-Overprinttest-1 has 4789 pixels outside the tolerance (each color channel within the range the other image takes within 1 pixel, give or take 4 levels, or at an edge within 80 levels of it, and within 0.4 of the contrast around it, once both are blurred by 1 pixel), by up to 203 levels; see differences/layout-OverprintTestLowerPurple-OneFile-Overprinttest-1.png. The page as the application draws it is course-pages/layout-OverprintTestLowerPurple-OneFile-Overprinttest-1.png.
- **mapexchange1**:   All controls.svg differs from its baseline, first at line 1: "<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" xmlns:npp="https://pauliojanpera.gith..." where the baseline has "<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" xmlns:npp="https://pauliojanpera.gith..."; the loop's results hold the new text as svg_export/mapexchange1/All controls.svg.txt
- **printarea2-Course1**: Chromium's image of page-printarea2-Course1 has 83817 pixels outside the tolerance (each color channel within the range the other image takes within 1 pixel, give or take 4 levels, or at an edge within 80 levels of it, and within 0.4 of the contrast around it, once both are blurred by 1 pixel), by up to 175 levels; see differences/page-printarea2-Course1.png. The page as the application draws it is course-pages/page-printarea2-Course1.png.
- **MadronaPermanent11-Course1**: Chromium's image of page-MadronaPermanent11-Course1 has 202390 pixels outside the tolerance (each color channel within the range the other image takes within 1 pixel, give or take 4 levels, or at an edge within 80 levels of it, and within 0.4 of the contrast around it, once both are blurred by 1 pixel), by up to 232 levels; see differences/page-MadronaPermanent11-Course1.png. The page as the application draws it is course-pages/page-MadronaPermanent11-Course1.png.
- **Madrona Permanent11**:   Course 1.svg differs from its baseline, first at line 1: "<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" xmlns:npp="https://pauliojanpera.gith..." where the baseline has "<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" xmlns:npp="https://pauliojanpera.gith..."; the loop's results hold the new text as svg_export/Madrona Permanent11/Course 1.svg.txt
- **LincolnPark-Short**: Chromium's image of page-LincolnPark-Short has 784 pixels outside the tolerance (each color channel within the range the other image takes within 1 pixel, give or take 4 levels, or at an edge within 80 levels of it, and within 0.4 of the contrast around it, once both are blurred by 1 pixel), by up to 167 levels; see differences/page-LincolnPark-Short.png. The page as the application draws it is course-pages/page-LincolnPark-Short.png.
- **OverprintTestLowerPurple-Course12**: Chromium's image of page-OverprintTestLowerPurple-Course12 has 4704 pixels outside the tolerance (each color channel within the range the other image takes within 1 pixel, give or take 4 levels, or at an edge within 80 levels of it, and within 0.4 of the contrast around it, once both are blurred by 1 pixel), by up to 203 levels; see differences/page-OverprintTestLowerPurple-Course12.png. The page as the application draws it is course-pages/page-OverprintTestLowerPurple-Course12.png.
- **Overprint test lower purple in one file**:   Overprint test.svg differs from its baseline, first at line 1: "<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" xmlns:npp="https://pauliojanpera.gith..." where the baseline has "<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" xmlns:npp="https://pauliojanpera.gith..."; the loop's results hold the new text as svg_export/Overprint test lower purple in one file/Overprint test.svg.txt
- **InWebKit(page-LincolnPark-Short)**: WebKit draws page-LincolnPark-Short as Chromium draws it now: take it off the documents set apart for WebKit, which say "F-5: WebKit draws a bitmap scaled down to a fraction of its size without smoothing it, whatever its image-rendering".
- **ACompressedFileIsThePlainOneInAGzipMemberTheSameOnEveryPlatform**:   Course 5.svgz's SHA-256 is c09c5c9dd8078f3a30b13145ae0caae3e1c084b20ca1d4c09b09872025aea458, not its baseline's; the loop's results hold it as svg_export/mapexchange1 Course 5 compressed/Course 5.svgz.sha256

## Since the previous run

svg-results/pattern-fill-antialiasing-dev held no results before this run.

## Geometry (geometry/)

The geometry check read 139,708 drawings of 196 cases back from their SVGs. No point or length lies further from where its call puts it than 1.362 steps (simpletext9), and none takes more than 0.995 of the allowance its rounding gives it (template_light).

## Firefox and WebKit (browsers/)

Each document is rendered in the browser and compared with Chromium's image of it, within the tolerance of the rendering comparison.

| Browser | Documents | Match Chromium | Set apart | Failed | Pending |
| --- | ---: | ---: | ---: | ---: | ---: |
| Firefox | 218 | 215 | 3 | 0 | 0 |
| WebKit | 218 | 204 | 13 | 1 | 0 |

Set apart, each still compared, and failing once it matches or differs more:

| Browser | Document | Pixels outside the tolerance | Why |
| --- | --- | ---: | --- |
| Firefox | fontfallback | 1 | F-5: Firefox draws the lower part of a cluster of Bengali, below the headline, a pixel lower than Chromium |
| Firefox | teanwest | 32198 | F-5: Firefox shades a pattern whose tile is a pixel or two across a few levels lighter than Chromium, from the one tile the document gives; each lies within F-1's tolerance of the reference |
| Firefox | teanwest11 | 32198 | F-5: Firefox shades a pattern whose tile is a pixel or two across a few levels lighter than Chromium, from the one tile the document gives; each lies within F-1's tolerance of the reference |
| WebKit | Bitmap | 4 | F-5: WebKit draws a bitmap scaled down to a fraction of its size without smoothing it, whatever its image-rendering |
| WebKit | fontfallback | 829 | F-5: WebKit draws nothing of a text whose characters are all Runic, in any face and in SVG alone; and WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
| WebKit | frametext1 | 44 | F-5: WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
| WebKit | frametext3 | 35 | F-5: WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
| WebKit | hiddensymbols | 7 | F-5: WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
| WebKit | hiddensymbols9 | 7 | F-5: WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
| WebKit | marymoor11_lowerlayers | 3 | F-5: WebKit shades a pattern whose tile is a few pixels across darker than Chromium and with a grain, from the one tile the document gives, and otherwise as the pattern's phase falls on the pixels |
| WebKit | ocad11templatealign | 95575 | F-5: WebKit shades a pattern whose tile is a few pixels across darker than Chromium and with a grain, from the one tile the document gives, and otherwise as the pattern's phase falls on the pixels |
| WebKit | page-printarea2-Course1 | 2 | F-5: WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
| WebKit | PenistoneHill | 13 | F-5: WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
| WebKit | RobotoTest | 136 | F-5: WebKit shades a pattern whose tile is a few pixels across darker than Chromium and with a grain, from the one tile the document gives, and otherwise as the pattern's phase falls on the pixels |
| WebKit | teanwest | 133 | F-5: WebKit shades a pattern whose tile is a few pixels across darker than Chromium and with a grain, from the one tile the document gives, and otherwise as the pattern's phase falls on the pixels; and WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
| WebKit | teanwest11 | 133 | F-5: WebKit shades a pattern whose tile is a few pixels across darker than Chromium and with a grain, from the one tile the document gives, and otherwise as the pattern's phase falls on the pixels; and WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |

## Sizes of the reference exports (export-sizes.tsv)

The 25 files the SVG export writes of the reference events come to 11,390,573 bytes, 5,477,839 gzip-compressed.

| Event | File | Bytes | Gzip bytes | Before |
| --- | --- | ---: | ---: | --- |
| mapexchange1 | All controls.svg | 193,275 | 28,740 |  |
| mapexchange1 | Course 1.svg | 21,599 | 7,328 |  |
| mapexchange1 | Course 2-1.svg | 10,516 | 3,841 |  |
| mapexchange1 | Course 2-2.svg | 13,700 | 4,534 |  |
| mapexchange1 | Course 3.svg | 25,159 | 8,056 |  |
| mapexchange1 | Course 4B.svg | 25,706 | 8,128 |  |
| mapexchange1 | Course 4G.svg | 23,454 | 7,668 |  |
| mapexchange1 | Course 5-1.svg | 22,244 | 7,350 |  |
| mapexchange1 | Course 5-2.svg | 15,656 | 5,299 |  |
| mapexchange1 | Course 5-3.svg | 12,570 | 4,413 |  |
| mapexchange1 | Course 5-4.svg | 15,569 | 5,151 |  |
| Overprint test | All controls.svg | 96,719 | 13,124 |  |
| Overprint test | Course 12.svg | 96,755 | 12,805 |  |
| Overprint test lower purple | All controls.svg | 96,793 | 13,146 |  |
| Overprint test lower purple | Course 12.svg | 96,829 | 12,832 |  |
| Lincoln Park | All controls.svg | 1,709,153 | 1,267,635 |  |
| Lincoln Park | Short.svg | 1,709,594 | 1,267,684 |  |
| JPEG data | All controls.svg | 1,227,943 | 805,039 |  |
| JPEG data | Photos.svg | 1,228,899 | 805,340 |  |
| printarea2 | Course 1.svg | 1,930,650 | 605,600 |  |
| Madrona Permanent11 | Course 1.svg | 837,431 | 240,724 |  |
| testproj2 | All controls.svg | 96,217 | 13,151 |  |
| Overprint test lower purple in one file | Overprint test.svg | 105,308 | 14,301 |  |
| mapexchange1 Course 5 in a file | Course 5.svg | 53,986 | 9,969 |  |
| Madrona Permanent11 with area patterns as separate shapes | Course 1.svg | 1,724,848 | 305,981 |  |

## Pending cases by the calls they need (4 cases; pending.tsv lists each)

4 of them wait only on calls the target will never honor, and will never be compared.

| Call | Never honored | Cases that need it | Cases that need only it |
| --- | --- | ---: | ---: |
| StrokedShape | D-5, a line of zero width, which the SVG leaves out where Skia draws a hairline | 4 | 4 |

31 tests did not run, 4 of them as pending cases and 16 as documents set apart for a browser.

## Steps

| Step | Outcome | Seconds |
| --- | --- | ---: |
| Set up job | success | 3 |
| Checkout source | success | 35 |
| Name the results | success | 0 |
| Merge what this is built on | skipped | 0 |
| Setup .NET | success | 8 |
| Cache NuGet packages | success | 0 |
| Build | success | 29 |
| Cache the Playwright browsers | success | 0 |
| Install the browsers | success | 68 |
| Test | success | 741 |
