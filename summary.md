SVG loop: 1067 passed, 0 failed, 4 pending, 4 of them on calls the target never honors, 16 set apart for a browser

Commit 71a21960e3242147c97c233c124e75f129d3504d, run https://github.com/pauliojanpera/NotPurplePen/actions/runs/51117329516. Results are on svg-results/display-ink.

## Since the previous run

Compared with the results svg-results/display-ink held before: SVG loop run 51113410720 of 6fa592535401e1912ee47f03332481a9f1a18e8d. The SVGs come to 159,220,555 bytes, against 159,220,555 before.

3 tests or drawings changed.

| Test or drawing | What changed |
| --- | --- |
| firefox/fontfallback | Failed -> Passed |
| fontfallback_union | Failed -> Passed |
| fontfallback | Failed -> Passed |

## Geometry (geometry/)

The geometry check read 139,708 drawings of 196 cases back from their SVGs. No point or length lies further from where its call puts it than 1.362 steps (simpletext9), and none takes more than 0.995 of the allowance its rounding gives it (template_light).

## Firefox and WebKit (browsers/)

Each document is rendered in the browser and compared with Chromium's image of it, within the tolerance of the rendering comparison.

| Browser | Documents | Match Chromium | Set apart | Failed | Pending |
| --- | ---: | ---: | ---: | ---: | ---: |
| Firefox | 218 | 216 | 2 | 0 | 0 |
| WebKit | 218 | 204 | 14 | 0 | 0 |

Set apart, each still compared, and failing once it matches or differs more:

| Browser | Document | Pixels outside the tolerance | Why |
| --- | --- | ---: | --- |
| Firefox | teanwest | 32198 | F-5: Firefox shades a pattern whose tile is a pixel or two across a few levels lighter than Chromium, from the one tile the document gives; each lies within F-1's tolerance of the reference |
| Firefox | teanwest11 | 32198 | F-5: Firefox shades a pattern whose tile is a pixel or two across a few levels lighter than Chromium, from the one tile the document gives; each lies within F-1's tolerance of the reference |
| WebKit | Bitmap | 4 | F-5: WebKit draws a bitmap scaled down to a fraction of its size without smoothing it, whatever its image-rendering |
| WebKit | fontfallback | 787 | F-5: WebKit draws nothing of a text whose characters are all Runic, in any face and in SVG alone; and WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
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

The 25 files the SVG export writes of the reference events come to 11,449,446 bytes, 5,479,135 gzip-compressed.

| Event | File | Bytes | Gzip bytes | Before |
| --- | --- | ---: | ---: | --- |
| mapexchange1 | All controls.svg | 196,441 | 28,943 | the same |
| mapexchange1 | Course 1.svg | 21,889 | 7,337 | the same |
| mapexchange1 | Course 2-1.svg | 10,802 | 3,848 | the same |
| mapexchange1 | Course 2-2.svg | 13,985 | 4,540 | the same |
| mapexchange1 | Course 3.svg | 25,448 | 8,063 | the same |
| mapexchange1 | Course 4B.svg | 25,992 | 8,134 | the same |
| mapexchange1 | Course 4G.svg | 23,740 | 7,676 | the same |
| mapexchange1 | Course 5-1.svg | 22,533 | 7,356 | the same |
| mapexchange1 | Course 5-2.svg | 15,944 | 5,303 | the same |
| mapexchange1 | Course 5-3.svg | 12,857 | 4,423 | the same |
| mapexchange1 | Course 5-4.svg | 15,857 | 5,158 | the same |
| Overprint test | All controls.svg | 99,713 | 13,172 | the same |
| Overprint test | Course 12.svg | 99,749 | 12,848 | the same |
| Overprint test lower purple | All controls.svg | 99,787 | 13,195 | the same |
| Overprint test lower purple | Course 12.svg | 99,823 | 12,876 | the same |
| Lincoln Park | All controls.svg | 1,709,441 | 1,267,644 | the same |
| Lincoln Park | Short.svg | 1,709,882 | 1,267,691 | the same |
| JPEG data | All controls.svg | 1,228,247 | 805,044 | the same |
| JPEG data | Photos.svg | 1,229,203 | 805,350 | the same |
| printarea2 | Course 1.svg | 1,940,982 | 606,088 | the same |
| Madrona Permanent11 | Course 1.svg | 848,358 | 240,836 | the same |
| testproj2 | All controls.svg | 99,217 | 13,187 | the same |
| Overprint test lower purple in one file | Overprint test.svg | 108,631 | 14,346 | the same |
| mapexchange1 Course 5 in a file | Course 5.svg | 55,150 | 9,999 | the same |
| Madrona Permanent11 with area patterns as separate shapes | Course 1.svg | 1,735,775 | 306,078 | the same |

## Pending cases by the calls they need (4 cases; pending.tsv lists each)

4 of them wait only on calls the target will never honor, and will never be compared.

| Call | Never honored | Cases that need it | Cases that need only it |
| --- | --- | ---: | ---: |
| StrokedShape | D-5, a line of zero width, which the SVG leaves out where Skia draws a hairline | 4 | 4 |

31 tests did not run, 4 of them as pending cases and 16 as documents set apart for a browser.

## Steps

| Step | Outcome | Seconds |
| --- | --- | ---: |
| Set up job | success | 1 |
| Checkout source | success | 37 |
| Name the results | success | 0 |
| Merge what this is built on | skipped | 0 |
| Setup .NET | success | 13 |
| Cache NuGet packages | success | 0 |
| Build | success | 41 |
| Cache the Playwright browsers | success | 1 |
| Install the browsers | success | 53 |
| Test | success | 979 |
