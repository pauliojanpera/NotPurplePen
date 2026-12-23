SVG loop: 1112 passed, 0 failed, 4 pending, 4 of them on calls the target never honors, 20 set apart for a browser

Commit d94c0e296c6178ce5ba83daf7255f2f938a17ea7, run https://github.com/pauliojanpera/NotPurplePen/actions/runs/51262346595. Results are on svg-results/map-color-identification.

## Since the previous run

svg-results/map-color-identification held no results before this run.

## Geometry (geometry/)

The geometry check read 173,696 drawings of 209 cases back from their SVGs. No point or length lies further from where its call puts it than 1.362 steps (simpletext9), and none takes more than 0.995 of the allowance its rounding gives it (template_light).

## Firefox and WebKit (browsers/)

Each document is rendered in the browser and compared with Chromium's image of it, within the tolerance of the rendering comparison.

| Browser | Documents | Match Chromium | Set apart | Failed | Pending |
| --- | ---: | ---: | ---: | ---: | ---: |
| Firefox | 231 | 227 | 4 | 0 | 0 |
| WebKit | 231 | 215 | 16 | 0 | 0 |

Set apart, each still compared, and failing once it matches or differs more:

| Browser | Document | Pixels outside the tolerance | Why |
| --- | --- | ---: | --- |
| Firefox | layoutbitmap_embed11 | 113 | F-5: Firefox smooths a bitmap scaled down to a fraction of its size otherwise than Chromium, which shows along the thin lines of a drawing |
| Firefox | teanwest | 32198 | F-5: Firefox shades a pattern whose tile is a pixel or two across a few levels lighter than Chromium, from the one tile the document gives; each lies within F-1's tolerance of the reference |
| Firefox | teanwest11 | 32198 | F-5: Firefox shades a pattern whose tile is a pixel or two across a few levels lighter than Chromium, from the one tile the document gives; each lies within F-1's tolerance of the reference |
| Firefox | teanwest2018 | 32194 | F-5: Firefox shades a pattern whose tile is a pixel or two across a few levels lighter than Chromium, from the one tile the document gives; each lies within F-1's tolerance of the reference |
| WebKit | Bitmap | 4 | F-5: WebKit draws a bitmap scaled down to a fraction of its size without smoothing it, whatever its image-rendering |
| WebKit | fontfallback | 787 | F-5: WebKit draws nothing of a text whose characters are all Runic, in any face and in SVG alone; and WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
| WebKit | frametext1 | 44 | F-5: WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
| WebKit | frametext3 | 35 | F-5: WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
| WebKit | hiddensymbols | 7 | F-5: WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
| WebKit | hiddensymbols9 | 7 | F-5: WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
| WebKit | layoutbitmap_embed11 | 11 | F-5: WebKit draws a bitmap scaled down to a fraction of its size without smoothing it, whatever its image-rendering |
| WebKit | marymoor11_lowerlayers | 3 | F-5: WebKit shades a pattern whose tile is a few pixels across darker than Chromium and with a grain, from the one tile the document gives, and otherwise as the pattern's phase falls on the pixels |
| WebKit | ocad11templatealign | 95575 | F-5: WebKit shades a pattern whose tile is a few pixels across darker than Chromium and with a grain, from the one tile the document gives, and otherwise as the pattern's phase falls on the pixels |
| WebKit | page-LincolnPark-Short | 6 | F-5: WebKit draws a bitmap scaled down to a fraction of its size without smoothing it, whatever its image-rendering |
| WebKit | page-printarea2-Course1 | 2 | F-5: WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
| WebKit | PenistoneHill | 13 | F-5: WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
| WebKit | RobotoTest | 136 | F-5: WebKit shades a pattern whose tile is a few pixels across darker than Chromium and with a grain, from the one tile the document gives, and otherwise as the pattern's phase falls on the pixels |
| WebKit | teanwest | 133 | F-5: WebKit shades a pattern whose tile is a few pixels across darker than Chromium and with a grain, from the one tile the document gives, and otherwise as the pattern's phase falls on the pixels; and WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
| WebKit | teanwest11 | 133 | F-5: WebKit shades a pattern whose tile is a few pixels across darker than Chromium and with a grain, from the one tile the document gives, and otherwise as the pattern's phase falls on the pixels; and WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
| WebKit | teanwest2018 | 133 | F-5: WebKit shades a pattern whose tile is a few pixels across darker than Chromium and with a grain, from the one tile the document gives, and otherwise as the pattern's phase falls on the pixels; and WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |

## Sizes of the reference exports (export-sizes.tsv)

The 25 files the SVG export writes of the reference events come to 11,495,015 bytes, 5,483,119 gzip-compressed.

| Event | File | Bytes | Gzip bytes | Before |
| --- | --- | ---: | ---: | --- |
| mapexchange1 | All controls.svg | 198,012 | 29,089 |  |
| mapexchange1 | Course 1.svg | 23,460 | 7,494 |  |
| mapexchange1 | Course 2-1.svg | 12,373 | 4,004 |  |
| mapexchange1 | Course 2-2.svg | 15,556 | 4,696 |  |
| mapexchange1 | Course 3.svg | 27,019 | 8,214 |  |
| mapexchange1 | Course 4B.svg | 27,563 | 8,284 |  |
| mapexchange1 | Course 4G.svg | 25,311 | 7,831 |  |
| mapexchange1 | Course 5-1.svg | 24,104 | 7,511 |  |
| mapexchange1 | Course 5-2.svg | 17,515 | 5,459 |  |
| mapexchange1 | Course 5-3.svg | 14,428 | 4,576 |  |
| mapexchange1 | Course 5-4.svg | 17,428 | 5,313 |  |
| Overprint test | All controls.svg | 101,286 | 13,318 |  |
| Overprint test | Course 12.svg | 101,322 | 12,998 |  |
| Overprint test lower purple | All controls.svg | 101,358 | 13,348 |  |
| Overprint test lower purple | Course 12.svg | 101,394 | 13,031 |  |
| Lincoln Park | All controls.svg | 1,711,012 | 1,267,814 |  |
| Lincoln Park | Short.svg | 1,711,453 | 1,267,861 |  |
| JPEG data | All controls.svg | 1,229,818 | 805,212 |  |
| JPEG data | Photos.svg | 1,230,774 | 805,512 |  |
| printarea2 | Course 1.svg | 1,942,553 | 606,253 |  |
| Madrona Permanent11 | Course 1.svg | 849,931 | 240,982 |  |
| testproj2 | All controls.svg | 100,790 | 13,339 |  |
| Overprint test lower purple in one file | Overprint test.svg | 111,773 | 14,523 |  |
| mapexchange1 Course 5 in a file | Course 5.svg | 61,434 | 10,229 |  |
| Madrona Permanent11 with area patterns as separate shapes | Course 1.svg | 1,737,348 | 306,228 |  |

## Pending cases by the calls they need (4 cases; pending.tsv lists each)

4 of them wait only on calls the target will never honor, and will never be compared.

| Call | Never honored | Cases that need it | Cases that need only it |
| --- | --- | ---: | ---: |
| StrokedShape | D-5, a line of zero width, which the SVG leaves out where Skia draws a hairline | 4 | 4 |

36 tests did not run, 4 of them as pending cases and 20 as documents set apart for a browser.

## Steps

| Step | Outcome | Seconds |
| --- | --- | ---: |
| Set up job | success | 2 |
| Checkout source | success | 20 |
| Name the results | success | 0 |
| Merge what this is built on | skipped | 0 |
| Setup .NET | success | 14 |
| Cache NuGet packages | success | 0 |
| Build | success | 30 |
| Cache the Playwright browsers | success | 0 |
| Install the browsers | success | 39 |
| Test | success | 737 |
