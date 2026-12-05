SVG loop: 1067 passed, 0 failed, 4 pending, 4 of them on calls the target never honors, 16 set apart for a browser

Commit a6197dfc85dc8004921f008ac7cd76ca234b906d, run https://github.com/pauliojanpera/NotPurplePen/actions/runs/47508602967. Results are on svg-results/vector-file-structure.

## Since the previous run

Compared with the results svg-results/vector-file-structure held before: SVG loop run 47506554631 of 1bed38bc46187939a1f959680b5216767e3bc003. The SVGs come to 136,520,236 bytes, against 136,292,440 before.

32 tests or drawings changed; the first 30 are below, and changes.md lists each.

| Test or drawing | What changed |
| --- | --- |
| aiimport | Failed -> Passed; new SVG, 16,908 bytes; new measurements |
| firefox/aiimport | Failed -> Passed; new measurements |
| firefox/layout_objects11 | Failed -> Passed; new measurements |
| layout_objects11_light | Failed -> Passed; new SVG, 13,810 bytes; new measurements |
| layout_objects12_light_union | Failed -> Passed; new SVG, 18,933 bytes; new measurements |
| layoutbitmap11_light | Failed -> Passed; new SVG, 2,611 bytes; new measurements |
| layout_objects11_union | Failed -> Passed; new SVG, 18,913 bytes; new measurements |
| layout_objects12 | Failed -> Passed; new SVG, 13,790 bytes; new measurements |
| firefox/layoutbitmap11_light | Failed -> Passed; new measurements |
| webkit/layoutbitmap11_light | Failed -> Passed; new measurements |
| layout_objects12_union | Failed -> Passed; new SVG, 18,913 bytes; new measurements |
| layoutbitmap11 | Failed -> Passed; new SVG, 2,586 bytes; new measurements |
| webkit/layout_objects11_light | Failed -> Passed; new measurements |
| webkit/layout_objects11 | Failed -> Passed; new measurements |
| firefox/layout_objects12_light | Failed -> Passed; new measurements |
| webkit/layout_objects12_light | Failed -> Passed; new measurements |
| firefox/layoutbitmap11 | Failed -> Passed; new measurements |
| aiimport_light | Failed -> Passed; new SVG, 16,909 bytes; new measurements |
| webkit/layout_objects12 | Failed -> Passed; new measurements |
| layoutbitmap11_union | Failed -> Passed; new SVG, 5,463 bytes; new measurements |
| aiimport_light_union | Failed -> Passed; new SVG, 23,470 bytes; new measurements |
| layout_objects11 | Failed -> Passed; new SVG, 13,790 bytes; new measurements |
| aiimport_union | Failed -> Passed; new SVG, 23,469 bytes; new measurements |
| webkit/layoutbitmap11 | Failed -> Passed; new measurements |
| layoutbitmap11_light_union | Failed -> Passed; new SVG, 5,488 bytes; new measurements |
| firefox/aiimport_light | Failed -> Passed; new measurements |
| layout_objects11_light_union | Failed -> Passed; new SVG, 18,933 bytes; new measurements |
| webkit/aiimport | Failed -> Passed; new measurements |
| firefox/layout_objects11_light | Failed -> Passed; new measurements |
| firefox/layout_objects12 | Failed -> Passed; new measurements |

## Geometry (geometry/)

The geometry check read 137,911 drawings of 196 cases back from their SVGs. No point or length lies further from where its call puts it than 1.362 steps (simpletext9), and none takes more than 0.993 of the allowance its rounding gives it (LordHill).

## Firefox and WebKit (browsers/)

Each document is rendered in the browser and compared with Chromium's image of it, within the tolerance of the rendering comparison.

| Browser | Documents | Match Chromium | Set apart | Failed | Pending |
| --- | ---: | ---: | ---: | ---: | ---: |
| Firefox | 218 | 215 | 3 | 0 | 0 |
| WebKit | 218 | 205 | 13 | 0 | 0 |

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
| WebKit | teanwest | 133 | F-5: WebKit shades a pattern whose tile is a few pixels across darker than Chromium and with a grain, from the one tile the document gives, and otherwise as the pattern's phase falls on the pixels; and WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
| WebKit | teanwest11 | 133 | F-5: WebKit shades a pattern whose tile is a few pixels across darker than Chromium and with a grain, from the one tile the document gives, and otherwise as the pattern's phase falls on the pixels; and WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |

## Sizes of the reference exports (export-sizes.tsv)

The 25 files the SVG export writes of the reference events come to 11,162,135 bytes, 5,469,051 gzip-compressed.

| Event | File | Bytes | Gzip bytes | Before |
| --- | --- | ---: | ---: | --- |
| mapexchange1 | All controls.svg | 195,049 | 28,835 | the same |
| mapexchange1 | Course 1.svg | 20,497 | 7,220 | the same |
| mapexchange1 | Course 2-1.svg | 9,410 | 3,730 | the same |
| mapexchange1 | Course 2-2.svg | 12,593 | 4,424 | the same |
| mapexchange1 | Course 3.svg | 24,056 | 7,949 | the same |
| mapexchange1 | Course 4B.svg | 24,600 | 8,017 | the same |
| mapexchange1 | Course 4G.svg | 22,348 | 7,561 | the same |
| mapexchange1 | Course 5-1.svg | 21,141 | 7,241 | the same |
| mapexchange1 | Course 5-2.svg | 14,552 | 5,189 | the same |
| mapexchange1 | Course 5-3.svg | 11,465 | 4,305 | the same |
| mapexchange1 | Course 5-4.svg | 14,465 | 5,044 | the same |
| Overprint test | All controls.svg | 83,100 | 12,580 | the same |
| Overprint test | Course 12.svg | 83,136 | 12,260 | the same |
| Overprint test lower purple | All controls.svg | 83,148 | 12,593 | the same |
| Overprint test lower purple | Course 12.svg | 83,184 | 12,278 | the same |
| Lincoln Park | All controls.svg | 1,708,049 | 1,267,526 | the same |
| Lincoln Park | Short.svg | 1,708,490 | 1,267,576 | the same |
| JPEG data | All controls.svg | 1,226,855 | 804,931 | the same |
| JPEG data | Photos.svg | 1,227,811 | 805,241 | the same |
| printarea2 | Course 1.svg | 1,908,991 | 604,848 | the same |
| Madrona Permanent11 | Course 1.svg | 784,690 | 239,170 | the same |
| testproj2 | All controls.svg | 82,595 | 12,574 | the same |
| Overprint test lower purple in one file | Overprint test.svg | 90,221 | 13,716 | the same |
| mapexchange1 Course 5 in a file | Course 5.svg | 49,582 | 9,780 | the same |
| Madrona Permanent11 with area patterns as separate shapes | Course 1.svg | 1,672,107 | 304,463 | the same |

## Pending cases by the calls they need (4 cases; pending.tsv lists each)

4 of them wait only on calls the target will never honor, and will never be compared.

| Call | Never honored | Cases that need it | Cases that need only it |
| --- | --- | ---: | ---: |
| StrokedShape | D-5, a line of zero width, which the SVG leaves out where Skia draws a hairline | 4 | 4 |

30 tests did not run, 4 of them as pending cases and 16 as documents set apart for a browser.

## Steps

| Step | Outcome | Seconds |
| --- | --- | ---: |
| Set up job | success | 3 |
| Checkout source | success | 48 |
| Name the results | success | 0 |
| Merge what this is built on | skipped | 0 |
| Setup .NET | success | 1 |
| Cache NuGet packages | success | 1 |
| Build | success | 38 |
| Cache the Playwright browsers | success | 0 |
| Install the browsers | success | 82 |
| Test | success | 752 |
