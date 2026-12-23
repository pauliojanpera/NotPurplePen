SVG loop: 1114 passed, 0 failed, 4 pending, 4 of them on calls the target never honors, 21 set apart for a browser

Commit f5d45436795621b737f39358fcf8a240610eb553, run https://github.com/pauliojanpera/NotPurplePen/actions/runs/51384344093. Results are on svg-results/export-of-an-end-product.

## Since the previous run

Compared with the results svg-results/export-of-an-end-product held before: SVG loop run 51377543652 of cabb14523ad16659dff0ded9f27510c0d3ba6265. The SVGs come to 194,032,437 bytes, against 194,032,437 before.

2 tests or drawings changed.

| Test or drawing | What changed |
| --- | --- |
| webkit/clouds | Failed -> Passed; new measurements |
| firefox/page-printarea2-Course1-turned | Failed -> NotExecuted |

## Geometry (geometry/)

The geometry check read 173,696 drawings of 209 cases back from their SVGs. No point or length lies further from where its call puts it than 1.362 steps (simpletext9), and none takes more than 0.995 of the allowance its rounding gives it (template_light).

## Firefox and WebKit (browsers/)

Each document is rendered in the browser and compared with Chromium's image of it, within the tolerance of the rendering comparison.

| Browser | Documents | Match Chromium | Set apart | Failed | Pending |
| --- | ---: | ---: | ---: | ---: | ---: |
| Firefox | 232 | 227 | 5 | 0 | 0 |
| WebKit | 232 | 216 | 16 | 0 | 0 |

Set apart, each still compared, and failing once it matches or differs more:

| Browser | Document | Pixels outside the tolerance | Why |
| --- | --- | ---: | --- |
| Firefox | layoutbitmap_embed11 | 113 | F-5: Firefox smooths a bitmap scaled down to a fraction of its size otherwise than Chromium, which shows along the thin lines of a drawing |
| Firefox | page-printarea2-Course1-turned | 23 | F-5: Firefox draws a text that is turned a quarter turn one pixel aside, across its baseline, while Chromium puts the baseline on the nearest pixel |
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

The 25 files the SVG export writes of the reference events come to 11,974,547 bytes, 5,857,707 gzip-compressed.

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
| mapexchange1 | Course 5-2.svg | 36,643 | 20,363 | the same |
| mapexchange1 | Course 5-3.svg | 33,556 | 19,432 | the same |
| mapexchange1 | Course 5-4.svg | 36,556 | 20,211 | the same |
| Overprint test | All controls.svg | 120,414 | 28,578 | the same |
| Overprint test | Course 12.svg | 120,450 | 28,346 | the same |
| Overprint test lower purple | All controls.svg | 120,486 | 28,609 | the same |
| Overprint test lower purple | Course 12.svg | 120,522 | 28,375 | the same |
| Lincoln Park | All controls.svg | 1,730,156 | 1,282,367 | the same |
| Lincoln Park | Short.svg | 1,730,597 | 1,282,395 | the same |
| JPEG data | All controls.svg | 1,249,578 | 820,066 | the same |
| JPEG data | Photos.svg | 1,250,534 | 820,373 | the same |
| printarea2 | Course 1.svg | 1,961,717 | 622,403 | the same |
| Madrona Permanent11 | Course 1.svg | 869,059 | 256,031 | the same |
| testproj2 | All controls.svg | 119,918 | 28,417 | the same |
| Overprint test lower purple in one file | Overprint test.svg | 130,901 | 29,785 | the same |
| mapexchange1 Course 5 in a file | Course 5.svg | 80,562 | 25,313 | the same |
| Madrona Permanent11 with area patterns as separate shapes | Course 1.svg | 1,756,476 | 320,400 | the same |

## Pending cases by the calls they need (4 cases; pending.tsv lists each)

4 of them wait only on calls the target will never honor, and will never be compared.

| Call | Never honored | Cases that need it | Cases that need only it |
| --- | --- | ---: | ---: |
| StrokedShape | D-5, a line of zero width, which the SVG leaves out where Skia draws a hairline | 4 | 4 |

37 tests did not run, 4 of them as pending cases and 21 as documents set apart for a browser.

## Steps

| Step | Outcome | Seconds |
| --- | --- | ---: |
| Set up job | success | 2 |
| Checkout source | success | 22 |
| Name the results | success | 0 |
| Merge what this is built on | skipped | 0 |
| Setup .NET | success | 10 |
| Cache NuGet packages | success | 0 |
| Build | success | 29 |
| Cache the Playwright browsers | success | 0 |
| Install the browsers | success | 47 |
| Test | success | 1321 |
