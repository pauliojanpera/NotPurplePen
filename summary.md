SVG loop: 1065 passed, 0 failed, 4 pending, 4 of them on calls the target never honors, 17 set apart for a browser

Commit b9f933cf4e5bf7a8b61be445a83bc5365fbe9122, run https://github.com/pauliojanpera/NotPurplePen/actions/runs/50204602538. Results are on svg-results/svg-loop-course-pages-on-dev.

## Since the previous run

svg-results/svg-loop-course-pages-on-dev held no results before this run.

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
| mapexchange1 | All controls.svg | 196,137 | 28,935 |  |
| mapexchange1 | Course 1.svg | 21,585 | 7,323 |  |
| mapexchange1 | Course 2-1.svg | 10,498 | 3,838 |  |
| mapexchange1 | Course 2-2.svg | 13,681 | 4,529 |  |
| mapexchange1 | Course 3.svg | 25,144 | 8,053 |  |
| mapexchange1 | Course 4B.svg | 25,688 | 8,124 |  |
| mapexchange1 | Course 4G.svg | 23,436 | 7,665 |  |
| mapexchange1 | Course 5-1.svg | 22,229 | 7,346 |  |
| mapexchange1 | Course 5-2.svg | 15,640 | 5,295 |  |
| mapexchange1 | Course 5-3.svg | 12,553 | 4,410 |  |
| mapexchange1 | Course 5-4.svg | 15,553 | 5,146 |  |
| Overprint test | All controls.svg | 96,705 | 13,121 |  |
| Overprint test | Course 12.svg | 96,741 | 12,801 |  |
| Overprint test lower purple | All controls.svg | 96,779 | 13,145 |  |
| Overprint test lower purple | Course 12.svg | 96,815 | 12,829 |  |
| Lincoln Park | All controls.svg | 1,709,137 | 1,267,631 |  |
| Lincoln Park | Short.svg | 1,709,578 | 1,267,679 |  |
| JPEG data | All controls.svg | 1,227,943 | 805,039 |  |
| JPEG data | Photos.svg | 1,228,899 | 805,340 |  |
| printarea2 | Course 1.svg | 1,930,650 | 605,600 |  |
| Madrona Permanent11 | Course 1.svg | 837,414 | 240,719 |  |
| testproj2 | All controls.svg | 96,209 | 13,147 |  |
| Overprint test lower purple in one file | Overprint test.svg | 105,283 | 14,294 |  |
| mapexchange1 Course 5 in a file | Course 5.svg | 53,934 | 9,965 |  |
| Madrona Permanent11 with area patterns as separate shapes | Course 1.svg | 1,724,831 | 305,972 |  |

## Pending cases by the calls they need (4 cases; pending.tsv lists each)

4 of them wait only on calls the target will never honor, and will never be compared.

| Call | Never honored | Cases that need it | Cases that need only it |
| --- | --- | ---: | ---: |
| StrokedShape | D-5, a line of zero width, which the SVG leaves out where Skia draws a hairline | 4 | 4 |

32 tests did not run, 4 of them as pending cases and 17 as documents set apart for a browser.

## Steps

| Step | Outcome | Seconds |
| --- | --- | ---: |
| Set up job | success | 2 |
| Checkout source | success | 48 |
| Name the results | success | 1 |
| Merge what this is built on | skipped | 0 |
| Setup .NET | success | 8 |
| Cache NuGet packages | success | 1 |
| Build | success | 29 |
| Cache the Playwright browsers | success | 1 |
| Install the browsers | success | 53 |
| Test | success | 746 |
