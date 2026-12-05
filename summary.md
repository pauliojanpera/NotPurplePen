SVG loop: 1047 passed, 20 failed, 4 pending, 4 of them on calls the target never honors, 16 set apart for a browser

Commit 48f81a43dc0f563d8293c4d1396a96bc1aa38de0, run https://github.com/pauliojanpera/NotPurplePen/actions/runs/47528985526. Results are on svg-results/backslashes-in-referenced-file-paths.

## Failures (20; failures.md has each in full)

- **UnionForm(layoutbitmap11_union)**: No reference image of layoutbitmap11_union is recorded in svg_reference; the loop's results hold one under references/. Compared with it: Chromium's image matches within the tolerance.
- **MapArea(layoutbitmap11_light)**: No reference image of layoutbitmap11_light is recorded in svg_reference; the loop's results hold one under references/. Compared with it: Chromium's image matches within the tolerance.
- **MapArea(RobotoTest)**: No reference image of RobotoTest is recorded in svg_reference; the loop's results hold one under references/. Compared with it: Chromium's image matches within the tolerance.
- **MapArea(template2)**: No reference image of template2 is recorded in svg_reference; the loop's results hold one under references/. Compared with it: Chromium's image of template2 has 6 pixels outside the tolerance (each color channel within the range the other image takes within 1 pixel, give or take 4 levels, or at an edge within 40 levels of it, and within 0.4 of the contrast around it, once both are blurred by 1 pixel), by up to 120 levels; see differences/template2.png.
- **MapArea(recursivetempl)**: Chromium's image of recursivetempl has 2 pixels outside the tolerance (each color channel within the range the other image takes within 1 pixel, give or take 4 levels, or at an edge within 40 levels of it, and within 0.4 of the contrast around it, once both are blurred by 1 pixel), by up to 68 levels; see differences/recursivetempl.png.
- **UnionForm(template2_union)**: No reference image of template2_union is recorded in svg_reference; the loop's results hold one under references/. Compared with it: Chromium's image matches within the tolerance.
- **UnionForm(template_union)**: No reference image of template_union is recorded in svg_reference; the loop's results hold one under references/. Compared with it: Chromium's image matches within the tolerance.
- **UnionForm(template_fraction2_union)**: No reference image of template_fraction2_union is recorded in svg_reference; the loop's results hold one under references/. Compared with it: Chromium's image matches within the tolerance.
- **UnionForm(RobotoTest_union)**: No reference image of RobotoTest_union is recorded in svg_reference; the loop's results hold one under references/. Compared with it: Chromium's image matches within the tolerance.
- **MapArea(template2_light)**: No reference image of template2_light is recorded in svg_reference; the loop's results hold one under references/. Compared with it: Chromium's image matches within the tolerance.
- **UnionForm(template_fraction1_union)**: No reference image of template_fraction1_union is recorded in svg_reference; the loop's results hold one under references/. Compared with it: Chromium's image matches within the tolerance.
- **MapArea(layoutbitmap11)**: No reference image of layoutbitmap11 is recorded in svg_reference; the loop's results hold one under references/. Compared with it: Chromium's image matches within the tolerance.
- **UnionForm(layoutbitmap11_light_union)**: No reference image of layoutbitmap11_light_union is recorded in svg_reference; the loop's results hold one under references/. Compared with it: Chromium's image matches within the tolerance.
- **UnionForm(template2_light_union)**: No reference image of template2_light_union is recorded in svg_reference; the loop's results hold one under references/. Compared with it: Chromium's image matches within the tolerance.
- **MapArea(template)**: No reference image of template is recorded in svg_reference; the loop's results hold one under references/. Compared with it: Chromium's image matches within the tolerance.
- **InWebKit(RobotoTest)**: WebKit's image of RobotoTest has 136 pixels outside the tolerance of Chromium's (each color channel within the range the other image takes within 1 pixel, give or take 4 levels, or at an edge within 80 levels of it, and within 0.4 of the contrast around it, once both are blurred by 1 pixel), by up to 7 levels; see browsers/webkit/differences/RobotoTest.png.
- **MapArea(template_fraction1)**: No reference image of template_fraction1 is recorded in svg_reference; the loop's results hold one under references/. Compared with it: Chromium's image matches within the tolerance.
- **MapArea(template_fraction2)**: No reference image of template_fraction2 is recorded in svg_reference; the loop's results hold one under references/. Compared with it: Chromium's image matches within the tolerance.
- **UnionForm(template_light_union)**: No reference image of template_light_union is recorded in svg_reference; the loop's results hold one under references/. Compared with it: Chromium's image matches within the tolerance.
- **MapArea(template_light)**: No reference image of template_light is recorded in svg_reference; the loop's results hold one under references/. Compared with it: Chromium's image matches within the tolerance.

## Since the previous run

svg-results/backslashes-in-referenced-file-paths held no results before this run.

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
| WebKit | page-LincolnPark-Short | 6 | F-5: WebKit draws a bitmap scaled down to a fraction of its size without smoothing it, whatever its image-rendering |
| WebKit | page-printarea2-Course1 | 2 | F-5: WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
| WebKit | PenistoneHill | 13 | F-5: WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
| WebKit | teanwest | 133 | F-5: WebKit shades a pattern whose tile is a few pixels across darker than Chromium and with a grain, from the one tile the document gives, and otherwise as the pattern's phase falls on the pixels; and WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |
| WebKit | teanwest11 | 133 | F-5: WebKit shades a pattern whose tile is a few pixels across darker than Chromium and with a grain, from the one tile the document gives, and otherwise as the pattern's phase falls on the pixels; and WebKit hints the glyphs of the faces the document embeds, as its Linux build does whatever fontconfig, text-rendering or its own settings say, while Chromium draws them unhinted |

## Sizes of the reference exports (export-sizes.tsv)

The 25 files the SVG export writes of the reference events come to 11,162,135 bytes, 5,469,051 gzip-compressed.

| Event | File | Bytes | Gzip bytes | Before |
| --- | --- | ---: | ---: | --- |
| mapexchange1 | All controls.svg | 195,049 | 28,835 |  |
| mapexchange1 | Course 1.svg | 20,497 | 7,220 |  |
| mapexchange1 | Course 2-1.svg | 9,410 | 3,730 |  |
| mapexchange1 | Course 2-2.svg | 12,593 | 4,424 |  |
| mapexchange1 | Course 3.svg | 24,056 | 7,949 |  |
| mapexchange1 | Course 4B.svg | 24,600 | 8,017 |  |
| mapexchange1 | Course 4G.svg | 22,348 | 7,561 |  |
| mapexchange1 | Course 5-1.svg | 21,141 | 7,241 |  |
| mapexchange1 | Course 5-2.svg | 14,552 | 5,189 |  |
| mapexchange1 | Course 5-3.svg | 11,465 | 4,305 |  |
| mapexchange1 | Course 5-4.svg | 14,465 | 5,044 |  |
| Overprint test | All controls.svg | 83,100 | 12,580 |  |
| Overprint test | Course 12.svg | 83,136 | 12,260 |  |
| Overprint test lower purple | All controls.svg | 83,148 | 12,593 |  |
| Overprint test lower purple | Course 12.svg | 83,184 | 12,278 |  |
| Lincoln Park | All controls.svg | 1,708,049 | 1,267,526 |  |
| Lincoln Park | Short.svg | 1,708,490 | 1,267,576 |  |
| JPEG data | All controls.svg | 1,226,855 | 804,931 |  |
| JPEG data | Photos.svg | 1,227,811 | 805,241 |  |
| printarea2 | Course 1.svg | 1,908,991 | 604,848 |  |
| Madrona Permanent11 | Course 1.svg | 784,690 | 239,170 |  |
| testproj2 | All controls.svg | 82,595 | 12,574 |  |
| Overprint test lower purple in one file | Overprint test.svg | 90,221 | 13,716 |  |
| mapexchange1 Course 5 in a file | Course 5.svg | 49,582 | 9,780 |  |
| Madrona Permanent11 with area patterns as separate shapes | Course 1.svg | 1,672,107 | 304,463 |  |

## Pending cases by the calls they need (4 cases; pending.tsv lists each)

4 of them wait only on calls the target will never honor, and will never be compared.

| Call | Never honored | Cases that need it | Cases that need only it |
| --- | --- | ---: | ---: |
| StrokedShape | D-5, a line of zero width, which the SVG leaves out where Skia draws a hairline | 4 | 4 |

30 tests did not run, 4 of them as pending cases and 16 as documents set apart for a browser.

## Steps

| Step | Outcome | Seconds |
| --- | --- | ---: |
| Set up job | success | 1 |
| Checkout source | success | 38 |
| Name the results | success | 0 |
| Merge what this is built on | skipped | 0 |
| Setup .NET | success | 1 |
| Cache NuGet packages | success | 0 |
| Build | success | 41 |
| Cache the Playwright browsers | success | 0 |
| Install the browsers | success | 38 |
| Test | success | 1209 |
