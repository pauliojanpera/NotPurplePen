SVG loop: 1112 passed, 0 failed, 4 pending, 4 of them on calls the target never honors, 20 set apart for a browser

Commit 25fe36073a825f65a85b47024f32355298db783b, run https://github.com/pauliojanpera/NotPurplePen/actions/runs/51314708712. Results are on svg-results/map-color-conversions.

## Since the previous run

Compared with the results svg-results/map-color-conversions held before: SVG loop run 51308675771 of 676abde46e53e5a1adf9e56cadfbc186a1a38a00. The SVGs come to 200,453,146 bytes, against 200,453,146 before.

423 tests or drawings changed; the first 30 are below, and changes.md lists each.

| Test or drawing | What changed |
| --- | --- |
| dbldashlengths7 | Failed -> Passed; beyond 0 6849 -> 8447, beyond 8 618 -> 2224, beyond 32 31 -> 123 |
| layoutbitmap11_light | Failed -> Passed |
| offsetpatternrot_nopatbm_union | Failed -> Passed |
| simpletext | Failed -> Passed |
| kern_text_outline_union | Failed -> Passed |
| isomlines9_light | Failed -> Passed |
| hakolaoverprinting_overprinted | Failed -> Passed |
| offsetpatternrot2_nopatbm_union | Failed -> Passed |
| mapexchange1 Course 5 in a file | Failed -> Passed; Failed -> Passed |
| punchbox11_union | Failed -> Passed |
| layout_objects12_light | Failed -> Passed |
| lksamm9_1 | Failed -> Passed |
| aiimport_light_union | Failed -> Passed |
| glyphholes_union | Failed -> Passed |
| borderedarea9 | Failed -> Passed |
| max2glyph7 | Failed -> Passed; largest difference 78 -> 91, beyond 0 5138 -> 5802, beyond 8 1690 -> 2749, beyond 32 113 -> 204, beyond 64 5 -> 9 |
| holes | Failed -> Passed |
| punchbox11 | Failed -> Passed |
| secgaponly6_union | Failed -> Passed; beyond 0 8257 -> 8510, beyond 8 2320 -> 2307, beyond 32 378 -> 325 |
| lksamm1 | Failed -> Passed |
| isomlines9_light_union | Failed -> Passed |
| cutdoublesides6 | Failed -> Passed; beyond 0 6156 -> 6453, beyond 8 2994 -> 3145, beyond 32 238 -> 248 |
| offsetpattern_nopatbm | Failed -> Passed |
| dashlengths6_union | Failed -> Passed; beyond 0 5495 -> 5786, beyond 8 2424 -> 2426 |
| Madrona Permanent11 | Failed -> Passed; Failed -> Passed |
| fences_union | Failed -> Passed |
| template_fraction1_union | Failed -> Passed |
| oddfenceends_union | Failed -> Passed |
| punchbox9_union | Failed -> Passed |
| linetextspacing_union | Failed -> Passed |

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
| Firefox | teanwest | 32367 | F-5: Firefox shades a pattern whose tile is a pixel or two across a few levels lighter than Chromium, from the one tile the document gives; each lies within F-1's tolerance of the reference |
| Firefox | teanwest11 | 32367 | F-5: Firefox shades a pattern whose tile is a pixel or two across a few levels lighter than Chromium, from the one tile the document gives; each lies within F-1's tolerance of the reference |
| Firefox | teanwest2018 | 32361 | F-5: Firefox shades a pattern whose tile is a pixel or two across a few levels lighter than Chromium, from the one tile the document gives; each lies within F-1's tolerance of the reference |
| WebKit | Bitmap | 4 | F-5: WebKit draws a bitmap scaled down to a fraction of its size without smoothing it, whatever its image-rendering |
| WebKit | fontfallback | 792 | F-5: WebKit draws nothing of a text whose characters are all Runic, in any face and in SVG alone; and WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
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
| WebKit | teanwest | 137 | F-5: WebKit shades a pattern whose tile is a few pixels across darker than Chromium and with a grain, from the one tile the document gives, and otherwise as the pattern's phase falls on the pixels; and WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
| WebKit | teanwest11 | 137 | F-5: WebKit shades a pattern whose tile is a few pixels across darker than Chromium and with a grain, from the one tile the document gives, and otherwise as the pattern's phase falls on the pixels; and WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
| WebKit | teanwest2018 | 137 | F-5: WebKit shades a pattern whose tile is a few pixels across darker than Chromium and with a grain, from the one tile the document gives, and otherwise as the pattern's phase falls on the pixels; and WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |

## Sizes of the reference exports (export-sizes.tsv)

The 25 files the SVG export writes of the reference events come to 11,974,547 bytes, 5,857,688 gzip-compressed.

| Event | File | Bytes | Gzip bytes | Before |
| --- | --- | ---: | ---: | --- |
| mapexchange1 | All controls.svg | 217,140 | 43,858 | the same |
| mapexchange1 | Course 1.svg | 42,588 | 22,392 | the same |
| mapexchange1 | Course 2-1.svg | 31,501 | 18,820 | the same |
| mapexchange1 | Course 2-2.svg | 34,684 | 19,574 | the same |
| mapexchange1 | Course 3.svg | 46,147 | 23,173 | the same |
| mapexchange1 | Course 4B.svg | 46,691 | 23,243 | the same |
| mapexchange1 | Course 4G.svg | 44,439 | 22,748 | the same |
| mapexchange1 | Course 5-1.svg | 43,232 | 22,435 | the same |
| mapexchange1 | Course 5-2.svg | 36,643 | 20,361 | the same |
| mapexchange1 | Course 5-3.svg | 33,556 | 19,432 | the same |
| mapexchange1 | Course 5-4.svg | 36,556 | 20,211 | the same |
| Overprint test | All controls.svg | 120,414 | 28,578 | the same |
| Overprint test | Course 12.svg | 120,450 | 28,346 | the same |
| Overprint test lower purple | All controls.svg | 120,486 | 28,609 | the same |
| Overprint test lower purple | Course 12.svg | 120,522 | 28,375 | the same |
| Lincoln Park | All controls.svg | 1,730,156 | 1,282,367 | the same |
| Lincoln Park | Short.svg | 1,730,597 | 1,282,394 | the same |
| JPEG data | All controls.svg | 1,249,578 | 820,066 | the same |
| JPEG data | Photos.svg | 1,250,534 | 820,373 | the same |
| printarea2 | Course 1.svg | 1,961,717 | 622,390 | the same |
| Madrona Permanent11 | Course 1.svg | 869,059 | 256,031 | the same |
| testproj2 | All controls.svg | 119,918 | 28,414 | the same |
| Overprint test lower purple in one file | Overprint test.svg | 130,901 | 29,785 | the same |
| mapexchange1 Course 5 in a file | Course 5.svg | 80,562 | 25,313 | the same |
| Madrona Permanent11 with area patterns as separate shapes | Course 1.svg | 1,756,476 | 320,400 | the same |

## Pending cases by the calls they need (4 cases; pending.tsv lists each)

4 of them wait only on calls the target will never honor, and will never be compared.

| Call | Never honored | Cases that need it | Cases that need only it |
| --- | --- | ---: | ---: |
| StrokedShape | D-5, a line of zero width, which the SVG leaves out where Skia draws a hairline | 4 | 4 |

36 tests did not run, 4 of them as pending cases and 20 as documents set apart for a browser.

## Steps

| Step | Outcome | Seconds |
| --- | --- | ---: |
| Set up job | success | 3 |
| Checkout source | success | 57 |
| Name the results | success | 0 |
| Merge what this is built on | skipped | 0 |
| Setup .NET | success | 11 |
| Cache NuGet packages | success | 0 |
| Build | success | 27 |
| Cache the Playwright browsers | success | 0 |
| Install the browsers | success | 56 |
| Test | success | 808 |
