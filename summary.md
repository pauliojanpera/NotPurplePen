SVG loop: 1057 passed, 8 failed, 4 pending, 4 of them on calls the target never honors, 17 set apart for a browser

Commit 239618b2df7d91b6f4adc3e6342c3485851e2065, run https://github.com/pauliojanpera/NotPurplePen/actions/runs/50182428952. Results are on svg-results/pattern-fill-antialiasing.

## Failures (8; failures.md has each in full)

- **testproj2-AllControls**: Chromium's image of page-testproj2-AllControls has 10 pixels outside the tolerance (each color channel within the range the other image takes within 1 pixel, give or take 4 levels, or at an edge within 80 levels of it, and within 0.4 of the contrast around it, once both are blurred by 1 pixel), by up to 96 levels; see differences/page-testproj2-AllControls.png. The page as the application draws it is course-pages/page-testproj2-AllControls.png.
- **JpegData-Photos**: Chromium's image of page-JpegData-Photos has 32 pixels outside the tolerance (each color channel within the range the other image takes within 1 pixel, give or take 4 levels, or at an edge within 80 levels of it, and within 0.4 of the contrast around it, once both are blurred by 1 pixel), by up to 157 levels; see differences/page-JpegData-Photos.png. The page as the application draws it is course-pages/page-JpegData-Photos.png.
- **LincolnParkPrintAreas2-OneFile**:   Chromium's image of layout-LincolnParkPrintAreas2-OneFile-LincolnPark-1 has 253276 pixels outside the tolerance (each color channel within the range the other image takes within 1 pixel, give or take 4 levels, or at an edge within 80 levels of it, and within 0.4 of the contrast around it, once both are blurred by 1 pixel), by up to 222 levels; see differences/layout-LincolnParkPrintAreas2-OneFile-LincolnPark-1.png. The page as the application draws it is course-pages/layout-LincolnParkPrintAreas2-OneFile-LincolnPark-1.png.
- **LincolnPark-Short**: Chromium's image of page-LincolnPark-Short has 799 pixels outside the tolerance (each color channel within the range the other image takes within 1 pixel, give or take 4 levels, or at an edge within 80 levels of it, and within 0.4 of the contrast around it, once both are blurred by 1 pixel), by up to 167 levels; see differences/page-LincolnPark-Short.png. The page as the application draws it is course-pages/page-LincolnPark-Short.png.
- **OverprintTestLowerPurple-OneFile**:   Chromium's image of layout-OverprintTestLowerPurple-OneFile-Overprinttest-1 has 4800 pixels outside the tolerance (each color channel within the range the other image takes within 1 pixel, give or take 4 levels, or at an edge within 80 levels of it, and within 0.4 of the contrast around it, once both are blurred by 1 pixel), by up to 203 levels; see differences/layout-OverprintTestLowerPurple-OneFile-Overprinttest-1.png. The page as the application draws it is course-pages/layout-OverprintTestLowerPurple-OneFile-Overprinttest-1.png.
- **printarea2-Course1**: Chromium's image of page-printarea2-Course1 has 83817 pixels outside the tolerance (each color channel within the range the other image takes within 1 pixel, give or take 4 levels, or at an edge within 80 levels of it, and within 0.4 of the contrast around it, once both are blurred by 1 pixel), by up to 175 levels; see differences/page-printarea2-Course1.png. The page as the application draws it is course-pages/page-printarea2-Course1.png.
- **OverprintTestLowerPurple-Course12**: Chromium's image of page-OverprintTestLowerPurple-Course12 has 4731 pixels outside the tolerance (each color channel within the range the other image takes within 1 pixel, give or take 4 levels, or at an edge within 80 levels of it, and within 0.4 of the contrast around it, once both are blurred by 1 pixel), by up to 203 levels; see differences/page-OverprintTestLowerPurple-Course12.png. The page as the application draws it is course-pages/page-OverprintTestLowerPurple-Course12.png.
- **MadronaPermanent11-Course1**: Chromium's image of page-MadronaPermanent11-Course1 has 203070 pixels outside the tolerance (each color channel within the range the other image takes within 1 pixel, give or take 4 levels, or at an edge within 80 levels of it, and within 0.4 of the contrast around it, once both are blurred by 1 pixel), by up to 232 levels; see differences/page-MadronaPermanent11-Course1.png. The page as the application draws it is course-pages/page-MadronaPermanent11-Course1.png.

## Since the previous run

Compared with the results svg-results/pattern-fill-antialiasing held before: SVG loop run 50179684331 of edd4c3a9a25cf4685f912dcc143bc9ac9e148c02. The SVGs come to 159,163,451 bytes, against 159,160,916 before.

58 tests or drawings changed; the first 30 are below, and changes.md lists each.

| Test or drawing | What changed |
| --- | --- |
| webkit/page-LincolnPark-Short | Failed -> NotExecuted; largest difference 137 -> 165, pixels 2175473 -> 2103750, beyond 0 446924 -> 451169, beyond 8 316456 -> 360941, beyond 32 81785 -> 147066, beyond 64 8546 -> 23645, outside tolerance 0 -> 6, largest excess 0 -> 46 |
| testproj2-AllControls | Passed -> Failed |
| Lincoln Park | Failed -> Passed; Failed -> Passed |
| Overprint test lower purple | Failed -> Passed; Failed -> Passed |
| mapexchange1 Course 5 in a file | Failed -> Passed; Failed -> Passed |
| mapexchange1 | Failed -> Passed; Failed -> Passed |
| ACompressedFileIsThePlainOneInAGzipMemberTheSameOnEveryPlatform | Failed -> Passed |
| firefox/page-LincolnPark-Short | largest difference 129 -> 131, pixels 2175473 -> 2103750, beyond 0 659836 -> 664856, beyond 8 378444 -> 398182, beyond 32 103464 -> 146565, beyond 64 13367 -> 29416 |
| firefox/page-MadronaPermanent11-Course1 | largest difference 93 -> 89, pixels 4349193 -> 4207500, beyond 0 144881 -> 140396, beyond 8 30934 -> 28808, beyond 32 8788 -> 4515, beyond 64 118 -> 84 |
| firefox/page-mapexchange1-Course5-2 | pixels 2175473 -> 2103750, beyond 0 17871 -> 18188, beyond 8 530 -> 681, beyond 32 14 -> 43 |
| firefox/page-OverprintTestLowerPurple-Course12 | largest difference 66 -> 60, pixels 541880 -> 2103750, beyond 0 1641 -> 1239, beyond 8 413 -> 173, beyond 32 89 -> 28, beyond 64 4 -> 0 |
| firefox/page-testproj2-AllControls | largest difference 73 -> 60, pixels 541880 -> 2103750, beyond 0 1454 -> 1611, beyond 8 499 -> 509, beyond 32 86 -> 70, beyond 64 1 -> 0 |
| firefox/view-mapexchange1-Course5-1 | largest difference 47 -> 60, pixels 2175473 -> 2103750, beyond 0 18826 -> 20209, beyond 8 739 -> 1058, beyond 32 47 -> 35 |
| firefox/view-mapexchange1-Course5-2 | pixels 2175473 -> 2103750, beyond 0 17871 -> 18177, beyond 8 530 -> 681, beyond 32 14 -> 44 |
| firefox/view-mapexchange1-Course5-3 | largest difference 39 -> 42, pixels 2175473 -> 2103750, beyond 0 16980 -> 17040, beyond 8 242 -> 197 |
| firefox/view-mapexchange1-Course5-4 | largest difference 50 -> 57, pixels 2175473 -> 2103750, beyond 0 17641 -> 17837, beyond 8 296 -> 442, beyond 32 11 -> 44 |
| layout-mapexchange1-FilePerCourse-Allcontrols | SVG 193,275 -> 196,137 bytes |
| layout-mapexchange1-FilePerCourse-Allcontrols-1 | pixels 2175473 -> 2103750, beyond 0 84685 -> 88640, beyond 8 62033 -> 63527, beyond 32 18230 -> 17192, beyond 64 2029 -> 2779 |
| layout-mapexchange1-FilePerCourse-Course1 | SVG 21,599 -> 21,585 bytes |
| layout-mapexchange1-FilePerCourse-Course1-1 | largest difference 149 -> 127, pixels 2175473 -> 2103750, beyond 0 23948 -> 23842, beyond 8 11757 -> 11328, beyond 32 726 -> 664, beyond 64 258 -> 249 |
| layout-mapexchange1-FilePerCourse-Course2 | SVG 21,213 -> 21,180 bytes |
| layout-mapexchange1-FilePerCourse-Course2-1 | largest difference 128 -> 123, pixels 541880 -> 2103750, beyond 0 491 -> 485, beyond 8 215 -> 241, beyond 32 67 -> 68, beyond 64 32 -> 30 |
| layout-mapexchange1-FilePerCourse-Course2-2 | largest difference 130 -> 113, pixels 541880 -> 2103750, beyond 0 18961 -> 18356, beyond 8 10011 -> 8557, beyond 32 171 -> 123, beyond 64 62 -> 28 |
| layout-mapexchange1-FilePerCourse-Course3 | SVG 25,159 -> 25,144 bytes |
| layout-mapexchange1-FilePerCourse-Course3-1 | largest difference 147 -> 144, pixels 2175473 -> 2103750, beyond 0 27085 -> 26936, beyond 8 12817 -> 13153, beyond 32 994 -> 1027, beyond 64 365 -> 278 |
| layout-mapexchange1-FilePerCourse-Course4B | SVG 25,706 -> 25,688 bytes |
| layout-mapexchange1-FilePerCourse-Course4B-1 | largest difference 150 -> 153, pixels 2175473 -> 2103750, beyond 0 28036 -> 27728, beyond 8 14148 -> 13109, beyond 32 1067 -> 1110, beyond 64 345 -> 348 |
| layout-mapexchange1-FilePerCourse-Course4G | SVG 23,454 -> 23,436 bytes |
| layout-mapexchange1-FilePerCourse-Course4G-1 | largest difference 137 -> 133, pixels 2175473 -> 2103750, beyond 0 27597 -> 27489, beyond 8 13389 -> 12891, beyond 32 921 -> 926, beyond 64 315 -> 248 |
| layout-mapexchange1-FilePerCourse-Course5 | SVG 53,986 -> 53,934 bytes |

## Geometry (geometry/)

The geometry check read 139,708 drawings of 196 cases back from their SVGs. No point or length lies further from where its call puts it than 1.362 steps (simpletext9), and none takes more than 0.995 of the allowance its rounding gives it (template_light).

## Firefox and WebKit (browsers/)

Each document is rendered in the browser and compared with Chromium's image of it, within the tolerance of the rendering comparison.

| Browser | Documents | Match Chromium | Set apart | Failed | Pending |
| --- | ---: | ---: | ---: | ---: | ---: |
| Firefox | 218 | 215 | 3 | 0 | 0 |
| WebKit | 218 | 204 | 14 | 0 | 0 |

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
| WebKit | page-LincolnPark-Short | 6 | F-5: WebKit draws a bitmap scaled down to a fraction of its size without smoothing it, whatever its image-rendering |
| WebKit | page-printarea2-Course1 | 2 | F-5: WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
| WebKit | PenistoneHill | 13 | F-5: WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
| WebKit | RobotoTest | 136 | F-5: WebKit shades a pattern whose tile is a few pixels across darker than Chromium and with a grain, from the one tile the document gives, and otherwise as the pattern's phase falls on the pixels |
| WebKit | teanwest | 133 | F-5: WebKit shades a pattern whose tile is a few pixels across darker than Chromium and with a grain, from the one tile the document gives, and otherwise as the pattern's phase falls on the pixels; and WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
| WebKit | teanwest11 | 133 | F-5: WebKit shades a pattern whose tile is a few pixels across darker than Chromium and with a grain, from the one tile the document gives, and otherwise as the pattern's phase falls on the pixels; and WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |

## Sizes of the reference exports (export-sizes.tsv)

The 25 files the SVG export writes of the reference events come to 11,393,062 bytes, 5,477,946 gzip-compressed.

| Event | File | Bytes | Gzip bytes | Before |
| --- | --- | ---: | ---: | --- |
| mapexchange1 | All controls.svg | 196,137 | 28,935 | 193,275 / 28,740 |
| mapexchange1 | Course 1.svg | 21,585 | 7,323 | 21,599 / 7,328 |
| mapexchange1 | Course 2-1.svg | 10,498 | 3,838 | 10,516 / 3,841 |
| mapexchange1 | Course 2-2.svg | 13,681 | 4,529 | 13,700 / 4,534 |
| mapexchange1 | Course 3.svg | 25,144 | 8,053 | 25,159 / 8,056 |
| mapexchange1 | Course 4B.svg | 25,688 | 8,124 | 25,706 / 8,128 |
| mapexchange1 | Course 4G.svg | 23,436 | 7,665 | 23,454 / 7,668 |
| mapexchange1 | Course 5-1.svg | 22,229 | 7,346 | 22,244 / 7,350 |
| mapexchange1 | Course 5-2.svg | 15,640 | 5,295 | 15,656 / 5,299 |
| mapexchange1 | Course 5-3.svg | 12,553 | 4,410 | 12,570 / 4,413 |
| mapexchange1 | Course 5-4.svg | 15,553 | 5,146 | 15,569 / 5,151 |
| Overprint test | All controls.svg | 96,705 | 13,121 | 96,719 / 13,124 |
| Overprint test | Course 12.svg | 96,741 | 12,801 | 96,755 / 12,805 |
| Overprint test lower purple | All controls.svg | 96,779 | 13,145 | 96,793 / 13,146 |
| Overprint test lower purple | Course 12.svg | 96,815 | 12,829 | 96,829 / 12,832 |
| Lincoln Park | All controls.svg | 1,709,137 | 1,267,631 | 1,709,153 / 1,267,635 |
| Lincoln Park | Short.svg | 1,709,578 | 1,267,679 | 1,709,594 / 1,267,684 |
| JPEG data | All controls.svg | 1,227,943 | 805,039 | the same |
| JPEG data | Photos.svg | 1,228,899 | 805,340 | the same |
| printarea2 | Course 1.svg | 1,930,650 | 605,600 | the same |
| Madrona Permanent11 | Course 1.svg | 837,414 | 240,719 | 837,431 / 240,724 |
| testproj2 | All controls.svg | 96,209 | 13,147 | 96,217 / 13,151 |
| Overprint test lower purple in one file | Overprint test.svg | 105,283 | 14,294 | 105,308 / 14,301 |
| mapexchange1 Course 5 in a file | Course 5.svg | 53,934 | 9,965 | 53,986 / 9,969 |
| Madrona Permanent11 with area patterns as separate shapes | Course 1.svg | 1,724,831 | 305,972 | 1,724,848 / 305,981 |

## Pending cases by the calls they need (4 cases; pending.tsv lists each)

4 of them wait only on calls the target will never honor, and will never be compared.

| Call | Never honored | Cases that need it | Cases that need only it |
| --- | --- | ---: | ---: |
| StrokedShape | D-5, a line of zero width, which the SVG leaves out where Skia draws a hairline | 4 | 4 |

32 tests did not run, 4 of them as pending cases and 17 as documents set apart for a browser.

## Steps

| Step | Outcome | Seconds |
| --- | --- | ---: |
| Set up job | success | 1 |
| Checkout source | success | 42 |
| Name the results | success | 0 |
| Merge what this is built on | skipped | 0 |
| Setup .NET | success | 13 |
| Cache NuGet packages | success | 0 |
| Build | success | 35 |
| Cache the Playwright browsers | success | 1 |
| Install the browsers | success | 59 |
| Test | success | 991 |
