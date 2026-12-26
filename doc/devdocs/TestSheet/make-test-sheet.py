"""Write the test sheet of the depth reduction methods: a map, test-sheet.omap, and its event, test-sheet.ppen, beside this script.

The sheet is an A4 page at 1:1 with tones from the lightest to the darkest, lines of five widths in all directions, and contours, a
stream, a path and a course on the fields of a map. ForkFeatures.md tells how it is used. Python 3 is enough:

    python3 -I make-test-sheet.py
"""
import math
from pathlib import Path
from xml.sax.saxutils import quoteattr

FOLDER = Path(__file__).resolve().parent
WIDTH, HEIGHT = 209, 290                    # The sheet in mm. The places are in mm from its top left corner.
LEFT, RIGHT = 19, 201                       # Of the tones, the lines and the fields.
SCALE = 10000

BLACK, BLUE, GREEN, PURPLE = (0, 0, 0, 100), (100, 0, 0, 0), (80, 0, 100, 0), (35, 85, 0, 0)
BROWN, YELLOW = (25, 75, 100, 0), (0, 27, 79, 0)
BROWN_WITH_BLACK = (0, 56, 100, 18)         # The brown of the guide of 2022.
INKS = {"C": (100, 0, 0, 0), "M": (0, 100, 0, 0), "Y": (0, 0, 100, 0), "K": BLACK}

TONES = {**INKS, "Brown": BROWN, "Green": GREEN, "Purple": PURPLE, "Yellow": YELLOW}
STEPS = (3, 5, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100)
WIDTHS = (0.10, 0.14, 0.18, 0.25, 0.35)
LINES = {"Brown": BROWN, "Brown K": BROWN_WITH_BLACK, "Black": BLACK, "K 50 %": (0, 0, 0, 50), "Blue": BLUE, "Green": GREEN, "Purple": PURPLE}
FIELDS = {"White": (0, 0, 0, 0), "Yellow 50 %": (0, 14, 40, 0), "Yellow": YELLOW, "Green 30 %": (24, 0, 30, 0), "Green 60 %": (48, 0, 60, 0),
          "Green": GREEN, "Black 35 %": (0, 0, 0, 35)}


class Map:
    """A map of OpenOrienteering Mapper: colors, symbols of areas and lines, and their objects."""

    def __init__(self):
        self.colors, self.symbols, self.objects = {}, {}, []

    def find_symbol(self, kind, color, form):
        key = (kind, color, form)
        if key not in self.symbols:
            self.colors.setdefault((kind, color), None)
            self.symbols[key] = len(self.symbols)
        return self.symbols[key]

    def fill(self, color, points):
        self.objects.append((self.find_symbol("area", color, ""), [*((x, y, 0) for x, y in points), (*points[0], 2)]))

    def fill_box(self, color, left, top, width, height):
        self.fill(color, [(left, top), (left + width, top), (left + width, top + height), (left, top + height)])

    def draw(self, color, width, coords, dashes=None):
        """Draw a line through coords, each a place and the flags of Mapper: 1 where a curve begins, and 2 where the line closes."""
        dashed = 'dashed="true" dash_length="%d" break_length="%d"' % (dashes[0] * 1000, dashes[1] * 1000) if dashes else 'dash_length="4000" break_length="1000"'
        form = f'line_width="{round(width * 1000)}" join_style="2" cap_style="0" {dashed} dashes_in_group="1"'
        self.objects.append((self.find_symbol("line", color, form), coords))

    def write(self, path):
        # The colors of the lines are above those of the areas.
        colors = sorted(self.colors, key=lambda key: key[0] != "line")
        lines = ['<?xml version="1.0" encoding="UTF-8"?>', '<map xmlns="http://openorienteering.org/apps/mapper/xml/v2" version="9">', "<notes></notes>",
                 f'<georeferencing scale="{SCALE}"><projected_crs id="Local"/></georeferencing>', f'<colors count="{len(colors)}">']
        for priority, (kind, color) in enumerate(colors):
            c, m, y, k = (part / 100 for part in color)
            red, green, blue = ((1 - ink) * (1 - k) for ink in (c, m, y))
            lines.append(f'<color priority="{priority}" name="{kind.capitalize()} {"/".join(f"{part:g}" for part in color)}" c="{c:g}" m="{m:g}" y="{y:g}" k="{k:g}" opacity="1">'
                         f'<cmyk method="custom"/><rgb method="cmyk" r="{red:.3g}" g="{green:.3g}" b="{blue:.3g}"/></color>')
        lines += ["</colors>", '<barrier version="6" required="0.6.0">', f'<symbols count="{len(self.symbols)}" id="">']
        for (kind, color, form), number in self.symbols.items():
            priority = colors.index((kind, color))
            name = f'{kind.capitalize()} {number + 1}'
            if kind == "area":
                lines.append(f'<symbol type="4" id="{number}" code="{number + 1}" name="{name}"><area_symbol inner_color="{priority}" min_area="0" patterns="0"/></symbol>')
            else:
                lines.append(f'<symbol type="2" id="{number}" code="{number + 1}" name="{name}"><line_symbol color="{priority}" {form}/></symbol>')
        lines += ["</symbols>", '<parts count="1" current="0">', f'<part name="default part"><objects count="{len(self.objects)}">']
        for symbol, coords in self.objects:
            text = "".join(f'{round(x * 1000)} {round(y * 1000)}{f" {flags}" if flags else ""};' for x, y, flags in coords)
            lines.append(f'<object type="1" symbol="{symbol}"><coords count="{len(coords)}">{text}</coords><pattern rotation="0"><coord x="0" y="0"/></pattern></object>')
        lines += ["</objects></part>", "</parts>", '<templates count="0" first_front_template="0"/>', "</barrier>", "</map>", ""]
        path.write_text("\n".join(lines), encoding="utf-8", newline="\n")


class Event:
    """An event of the map with one course, and texts in a font of the application."""

    def __init__(self):
        self.texts, self.controls = [], []

    def write_text(self, text, left, top, height=2.6, bold=False):
        self.texts.append((text, left, top, height, bold))

    def write(self, path, map_name):
        page = f'left="0" top="0" right="{WIDTH}" bottom="-{HEIGHT}" page-width="827" page-height="1169" page-margins="0" page-landscape="false"'
        area = f'<print-area automatic="false" restrict-to-page-size="false" {page} />'
        cmyk = " ".join(f'purple-{name}="{part / 100:g}"' for name, part in zip(("cyan", "magenta", "yellow", "black"), PURPLE))
        lines = ["<course-scribe-event>", '  <event id="1">', "    <title>Test sheet of the depth reduction methods</title>",
                 f'    <map kind="OCAD" scale="{SCALE}" ignore-missing-fonts="false">{map_name}</map>', '    <standards map="2017" description="2018" />',
                 f'    <all-controls print-scale="{SCALE}" description-kind="symbols" />', f"    {area}", '    <numbering start="31" disallow-invertible="false" />',
                 f'    <course-appearance scale-sizes="None" scale-sizes-circle-gaps="true" number-font="Roboto" auto-leg-gap-size="3.5" {cmyk} blend-purple="false" />',
                 '    <descriptions lang="en" color="black" />', '    <ocad overprint-colors="false" />', "  </event>"]
        last = len(self.controls)
        for number, (x, y) in enumerate(self.controls, 1):
            kind = {1: "start", last: "finish"}.get(number, "normal")
            code = f"<code>{29 + number}</code>" if kind == "normal" else ""
            to_finish = '<description box="all" iof-2004-ref="14.3" />' if kind == "finish" else ""
            lines.append(f'  <control id="{number}" kind="{kind}">{code}<location x="{x:g}" y="{-y:g}" />{to_finish}</control>')
        lines += ['  <course id="1" kind="normal" order="1">', "    <name>Test sheet</name>", '    <labels label-kind="sequence" />', '    <first course-control="1" />',
                  f"    {area}", f'    <options print-scale="{SCALE}" hide-from-reports="false" description-kind="symbols" />', "  </course>"]
        for number in range(1, last + 1):
            following = f'<next course-control="{number + 1}" />' if number < last else ""
            lines.append(f'  <course-control id="{number}" control="{number}">{following}</course-control>')
        for number, (text, left, top, height, bold) in enumerate(self.texts, 1):
            # The text begins at the top left corner of its box, whose height sets the size of the font.
            box = f'<location x="{left:g}" y="{-top:g}" /><location x="{left + height * len(text):g}" y="{-top - height * 1.2:g}" />'
            lines.append(f'  <special-object id="{number}" kind="text"><text>{text}</text><font name="Roboto" bold="{str(bold).lower()}" italic="false" height="{height:g}" />'
                         f'<appearance color="0.00,0.00,0.00,1.00" />{box}<courses><course course="0" /><course course="1" /></courses></special-object>')
        lines += ["</course-scribe-event>", ""]
        path.write_text("\n".join(lines), encoding="utf-8", newline="\n")


def dim(color, percent):
    return tuple(round(part * percent / 100, 2) for part in color)


def make_circle(x, y, radius):
    handle = radius * 4 / 3 * math.tan(math.pi / 8)
    return [(x + radius, y, 1), (x + radius, y + handle, 0), (x + handle, y + radius, 0), (x, y + radius, 1), (x - handle, y + radius, 0), (x - radius, y + handle, 0),
            (x - radius, y, 1), (x - radius, y - handle, 0), (x - handle, y - radius, 0), (x, y - radius, 1), (x + handle, y - radius, 0), (x + radius, y - handle, 0), (x + radius, y, 2)]


def make_hill(x, y, size):
    """A contour around a place, with bends."""
    points = []
    for step in range(120):
        turn = 2 * math.pi * step / 120
        radius = size * (1 + 0.16 * math.sin(3 * turn + size / 6) + 0.07 * math.sin(7 * turn - size / 3))
        points.append((x + 1.15 * radius * math.cos(turn), y + radius * math.sin(turn), 0))
    return [*points, (*points[0][:2], 2)]


def main():
    sheet, event = Map(), Event()
    event.write_text("NotPurplePen test sheet", 8, 5, 4.2, bold=True)
    event.write_text("Tones in percent, lines in millimetres. A4 at 1:1.", 92, 6.4)

    # The tones in steps, and in ramps of 2 %.
    top, step_width, height = 16, (RIGHT - LEFT) / len(STEPS), 8.5
    for column, percent in enumerate(STEPS):
        event.write_text(f"{percent}", LEFT + column * step_width + 0.5, top - 3.4)
    for name, color in TONES.items():
        event.write_text(name, 8, top + 2.6)
        for column, percent in enumerate(STEPS):
            sheet.fill_box(dim(color, percent), LEFT + column * step_width, top, step_width, height)
        top += height
    top += 2
    for name, color in INKS.items():
        event.write_text(name, 8, top + 0.8)
        for column in range(50):
            sheet.fill_box(dim(color, 2 * column + 2), LEFT + column * (RIGHT - LEFT) / 50, top, (RIGHT - LEFT) / 50, 4.5)
        top += 4.5

    # The lines of each width as circles, and as a star with a line at each 10 degrees.
    top, pitch, height = top + 6, (RIGHT - LEFT) / len(WIDTHS), 16.6
    for column, width in enumerate(WIDTHS):
        event.write_text(f"{width:.2f}", LEFT + column * pitch + pitch / 2 - 2.5, top - 4)
    for name, color in LINES.items():
        event.write_text(name, 8, top + height / 2 - 2, 2.2)
        for column, width in enumerate(WIDTHS):
            x, y = LEFT + (column + 0.25) * pitch, top + height / 2
            for ring in range(1, 9):
                sheet.draw(color, width, make_circle(x, y, ring))
            x += pitch / 2 - 0.6
            for spoke in range(36):
                turn = math.radians(10 * spoke)
                sheet.draw(color, width, [(x + 2.5 * math.cos(turn), y + 2.5 * math.sin(turn), 0), (x + 8 * math.cos(turn), y + 8 * math.sin(turn), 0)])
        top += height

    # The fields of a map with contours, a stream, a path and a course.
    top, pitch, height = top + 5, (RIGHT - LEFT) / len(FIELDS), 44
    for column, (name, color) in enumerate(FIELDS.items()):
        left = LEFT + column * pitch
        event.write_text(name, left + 0.5, top - 3.4, 2.2)
        if any(color):
            sheet.fill_box(color, left, top, pitch, height)
        x, y = left + pitch / 2, top + height / 2
        for ring in range(1, 10):
            sheet.draw(BROWN, 0.25 if ring % 5 == 0 else 0.14, make_hill(x, y, 1.1 * ring))
        event.controls.append((x, y + (9 if column % 2 else -9)))
    sheet.draw(BLUE, 0.18, [(LEFT + step / 2, top + 39 + 1.8 * math.sin(step / 9), 0) for step in range(2 * (RIGHT - LEFT) + 1)])
    sheet.draw(BLACK, 0.25, [(LEFT + step / 2, top + 4.5 + 1.8 * math.sin(step / 11), 0) for step in range(2 * (RIGHT - LEFT) + 1)], dashes=(1.25, 0.25))
    print(f"the last row is at {top + height:.1f} mm")

    sheet.write(FOLDER / "test-sheet.omap")
    event.write(FOLDER / "test-sheet.ppen", "test-sheet.omap")


if __name__ == "__main__":
    main()
