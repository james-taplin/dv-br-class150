"""Draws the Class 150's signs, desk plates and seat cloth.

Everything here is our own drawing and wording. No photograph, scan or railway
artwork is used.

    Class150_Prints.png     signs and labels, 1024 square (Class150DoorShapes.Print)
    Class150_CabPrints.png  driver's desk plates, 2048 square (Class150CabShapes.Plates)
    CabFinish/Check.png     checked seat cloth, one metre square, 2048 square

    python model/prints.py [output folder]
"""
import math
import sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

N = 1024
SS = 4  # drawn at four times the size, then reduced
WHITE, BLACK = (236, 236, 230), (20, 21, 22)
GREEN, RED, BLUE, YELLOW = (0, 104, 71), (178, 24, 22), (18, 66, 128), (244, 190, 20)
PAPER, GREY = (228, 228, 220), (150, 152, 150)


def font(size, bold=True):
    for name in (("arialbd.ttf",) if bold else ("arial.ttf",)) + ("DejaVuSans-Bold.ttf" if bold else "DejaVuSans.ttf",):
        try:
            return ImageFont.truetype(name, size * SS)
        except OSError:
            continue
    raise SystemExit("No usable font found")


class Panel:
    """A region of the atlas addressed in its own pixels."""

    def __init__(self, atlas, x, y, w, h, fill):
        self.atlas, self.x, self.y, self.w, self.h = atlas, x, y, w, h
        # The fill runs past the region so mip levels never pick up a neighbour.
        self.image = Image.new("RGB", (w * SS, h * SS), fill)
        self.d = ImageDraw.Draw(self.image)
        self.fill = fill

    def rect(self, a, b, c, d, fill=None, outline=None, width=2, r=0):
        box = [a * SS, b * SS, c * SS, d * SS]
        self.d.rounded_rectangle(box, r * SS, fill, outline, width * SS)

    def text(self, x, y, value, size, fill, bold=True, anchor="mm", spacing=4, align="center"):
        self.d.multiline_text((x * SS, y * SS), value, fill, font(size, bold), anchor, spacing * SS, align)

    def poly(self, points, fill):
        self.d.polygon([(a * SS, b * SS) for a, b in points], fill)

    def line(self, points, fill, width):
        self.d.line([(a * SS, b * SS) for a, b in points], fill, round(width * SS), "curve")
        for a, b in (points[0], points[-1]):
            self.dot(a, b, width / 2, fill)

    def dot(self, x, y, r, fill, outline=None, width=0):
        self.d.ellipse([(x - r) * SS, (y - r) * SS, (x + r) * SS, (y + r) * SS], fill, outline, width * SS)

    def done(self, margin=4):
        small = self.image.resize((self.w, self.h), Image.LANCZOS)
        self.atlas.paste(self.fill, (self.x - margin, self.y - margin, self.x + self.w + margin, self.y + self.h + margin))
        self.atlas.paste(small, (self.x, self.y))


def hazard(atlas):
    w, h, period = 56, 960, 128
    p = Panel(atlas, 4, 32, w, h, YELLOW)
    for k in range(-2, h // period + 3):
        y = k * period
        p.poly([(0, y + 64), (w, y), (w, y + 64), (0, y + 128)], BLACK)
    small = p.image.resize((w, h), Image.LANCZOS)
    atlas.paste(small.crop((0, 0, 1, h)).resize((4, h)), (0, 32))
    atlas.paste(small.crop((w - 1, 0, w, h)).resize((4, h)), (60, 32))
    atlas.paste(small, (4, 32))


def door_release(atlas):
    p = Panel(atlas, 80, 16, 312, 152, GREEN)
    p.rect(8, 8, 304, 144, None, WHITE, 3, 8)
    p.text(156, 40, "Emergency", 34, WHITE)
    p.text(156, 74, "door release", 34, WHITE)
    p.text(156, 118, "Lift cover   ·   Turn handle\nPush door open", 15, WHITE, False)
    p.done()


def running_figure(p, x, y, s, colour):
    def q(a, b):
        return (x + a * s, y + b * s)

    p.dot(*q(3, -21), 4.2 * s, colour)
    p.line([q(1, -14), q(-3, 0)], colour, 7.5 * s)
    p.line([q(1, -14), q(-9, -9), q(-13, -2)], colour, 3.2 * s)
    p.line([q(1, -13), q(8, -5), q(14, -8)], colour, 3.2 * s)
    p.line([q(-3, 0), q(6, 6), q(4, 18)], colour, 4.0 * s)
    p.line([q(-3, 0), q(-7, 10), q(-17, 13)], colour, 4.0 * s)


def exit_sign(atlas):
    p = Panel(atlas, 80, 184, 312, 104, GREEN)
    p.rect(26, 14, 86, 92, WHITE)
    running_figure(p, 57, 55, 1.45, GREEN)
    p.text(196, 53, "Exit", 66, WHITE)
    p.done()


def warning(atlas):
    p = Panel(atlas, 80, 304, 120, 112, WHITE)
    p.poly([(60, 4), (112, 88), (8, 88)], BLACK)
    p.poly([(60, 17), (100, 81), (20, 81)], YELLOW)
    p.poly([(65, 28), (47, 57), (58, 57), (51, 77), (73, 49), (62, 49), (71, 28)], BLACK)
    p.text(60, 100, "750 V", 14, BLACK)
    p.done()


def keep_clear(atlas):
    p = Panel(atlas, 216, 304, 176, 176, WHITE)
    p.dot(88, 70, 60, WHITE, RED, 11)
    # A leaning figure behind the bar.
    p.dot(82, 38, 9, BLACK)
    p.line([(84, 54), (92, 84)], BLACK, 15)
    p.line([(86, 56), (108, 66)], BLACK, 6)
    p.line([(92, 84), (88, 112)], BLACK, 8)
    p.rect(108, 28, 114, 112, BLACK)
    p.line([(46, 28), (130, 112)], RED, 11)
    p.text(88, 153, "Stand clear of\nthe doors", 16, BLACK, True, spacing=2)
    p.done()


def no_entry(atlas):
    p = Panel(atlas, 80, 496, 312, 104, WHITE)
    p.dot(52, 52, 36, RED)
    p.rect(28, 45, 76, 59, WHITE)
    p.text(200, 36, "Private", 36, BLACK)
    p.text(200, 74, "Train crew only", 23, BLACK)
    p.done()


def alarm(atlas):
    p = Panel(atlas, 80, 616, 312, 120, RED)
    p.rect(7, 7, 305, 113, None, WHITE, 3, 6)
    p.text(156, 38, "Passenger alarm", 32, WHITE)
    p.text(156, 82, "Pull the handle in an emergency only.\nMisuse can lead to a fine.", 15, WHITE, False)
    p.done()


def toilet(atlas):
    p = Panel(atlas, 80, 752, 200, 252, BLUE)
    p.rect(6, 6, 194, 246, None, WHITE, 3, 8)
    p.dot(56, 44, 13, WHITE)
    p.rect(40, 62, 72, 122, WHITE, r=7)
    p.rect(42, 110, 54, 178, WHITE, r=4)
    p.rect(58, 110, 70, 178, WHITE, r=4)
    p.rect(98, 34, 102, 180, WHITE)
    p.dot(144, 44, 13, WHITE)
    p.poly([(135, 62), (153, 62), (170, 136), (118, 136)], WHITE)
    p.rect(131, 130, 141, 178, WHITE, r=4)
    p.rect(147, 130, 157, 178, WHITE, r=4)
    p.text(100, 212, "Toilet", 40, WHITE)
    p.done()


def vacant(atlas):
    p = Panel(atlas, 296, 752, 96, 47, GREEN)
    p.text(48, 24, "Vacant", 23, WHITE)
    p.done()


def label_row(p, y, entries, x0, step, size=15):
    for i, value in enumerate(entries):
        p.text(x0 + i * step, y, value, size, BLACK, True, spacing=1)


def breakers(atlas):
    p = Panel(atlas, 408, 16, 600, 300, PAPER)
    p.rect(3, 3, 597, 297, None, GREY, 2, 5)
    p.text(300, 24, "CONTROL CIRCUIT BREAKERS", 20, BLACK)
    rows = [["Head\nlights", "Marker\nlights", "Cab\nlight", "Saloon\nlights", "Door\ncontrol", "Wiper", "Horn"],
            ["Battery\ncharge", "Engine\nstart", "Engine\ncontrol", "Trans-\nmission", "Brake\ncontrol", "AWS", "Radio"],
            ["Heater\nfan", "Demist", "Sand", "Speed\nset", "Bell", "Spare", "Spare"]]
    for r, row in enumerate(rows):
        label_row(p, 58 + r * 84, row, 52, 83)
        for i in range(len(row)):
            x = 52 + i * 83
            p.rect(x - 20, 76 + r * 84, x + 20, 116 + r * 84, (205, 206, 200), GREY, 1, 2)
    p.done()


def isolation(atlas):
    p = Panel(atlas, 408, 332, 600, 300, PAPER)
    p.rect(3, 3, 597, 297, None, GREY, 2, 5)
    p.text(300, 26, "ISOLATING SWITCHES", 20, BLACK)
    for r, row in enumerate([["AWS", "Vigilance", "Brake\nhold-off", "Door\ninterlock"], ["Low air\ngovernor", "Fire\nalarm", "Main\nbattery", "Coupler"]]):
        label_row(p, 70 + r * 124, row, 90, 140, 18)
        for i in range(4):
            x = 90 + i * 140
            p.dot(x, 128 + r * 124, 26, (205, 206, 200), GREY, 1)
            p.text(x - 42, 142 + r * 124, "N", 13, BLACK)
            p.text(x + 42, 142 + r * 124, "I", 13, RED)
    p.done()


def notice(atlas):
    p = Panel(atlas, 408, 648, 280, 360, (240, 240, 233))
    p.rect(0, 0, 280, 46, BLUE)
    p.text(140, 24, "Before leaving the cab", 19, WHITE)
    lines = ["Direction lever in Off", "Power lever in Off", "Apply the handbrake", "Stop both engines", "Marker lights to red", "Cab light off", "Secure all cab doors"]
    for i, value in enumerate(lines):
        y = 78 + i * 36
        p.dot(26, y, 10, BLUE)
        p.text(26, y, str(i + 1), 13, WHITE)
        p.text(46, y, value, 17, BLACK, False, "lm")
    p.d.line([(20 * SS, 326 * SS), (260 * SS, 326 * SS)], GREY, 2 * SS)
    p.text(140, 343, "Class 150/2   ·   Car 57 / 52", 13, BLACK, False)
    p.done()


def chart(atlas):
    p = Panel(atlas, 704, 648, 304, 360, (240, 240, 233))
    p.rect(0, 0, 304, 46, BLACK)
    p.text(152, 24, "Power lever and speed", 19, WHITE)
    x0, y0, x1, y1 = 44, 300, 284, 74
    for i in range(6):
        x = x0 + (x1 - x0) * i / 5
        p.d.line([(x * SS, y0 * SS), (x * SS, y1 * SS)], (200, 200, 194), SS)
        p.text(x, y0 + 14, str(i * 15), 13, BLACK, False)
    for i in range(6):
        y = y0 + (y1 - y0) * i / 5
        p.d.line([(x0 * SS, y * SS), (x1 * SS, y * SS)], (200, 200, 194), SS)
    for notch, colour in ((7, RED), (5, BLUE), (3, GREEN)):
        points = []
        for i in range(61):
            v = i / 60
            effort = min(notch / 7, 0.16 + 0.30 * notch / 7 / max(v, 0.05) * 0.55)
            points.append((x0 + (x1 - x0) * v, y0 + (y1 - y0) * min(1, effort)))
        p.line(points, colour, 3)
        p.text(points[6][0] + 12, points[2][1] - 10, "Notch %d" % notch, 13, colour)
    p.text(164, 336, "Speed, mph", 14, BLACK)
    p.done()


# ---- driver's desk --------------------------------------------------------
# Plates are drawn in metres from their lower left corner, as the driver sees
# them, at DENSITY pixels a metre. Marks round a control show its real stops.
CAB = 2048
DENSITY = 3200
PLATE, INK = (222, 222, 212), (24, 26, 28)
PLATE_BLUE = (32, 62, 104)


class Plate(Panel):
    def __init__(self, atlas, x, y, w, h, fill=PLATE, density=DENSITY):
        self.k = density
        super().__init__(atlas, x, y, w, h, fill)

    def at(self, u, v):
        return u * self.k, self.h - v * self.k

    def note(self, u, v, value, mm, fill=INK, bold=True, anchor="mm", spacing=1):
        x, y = self.at(u, v)
        self.text(x, y, value, max(6, round(mm * self.k / 1000 * 1.38)), fill, bold, anchor, spacing)

    def stroke(self, points, mm, fill=INK):
        self.line([self.at(u, v) for u, v in points], fill, mm * self.k / 1000)

    def spot(self, u, v, mm, fill=INK):
        x, y = self.at(u, v)
        self.dot(x, y, mm * self.k / 1000, fill)

    def border(self, mm=1.2, inset=3.0, fill=INK, r=6):
        i, s = inset * self.k / 1000, max(1, round(mm * self.k / 1000 * .5))
        self.rect(i, i, self.w - i, self.h - i, None, fill, s, r)

    def ticks(self, u, v, angles, r0, r1, mm=.9, fill=INK):
        # Angles in degrees, anticlockwise from the driver's right.
        for a in angles:
            c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
            self.stroke([(u + c * r0, v + s * r0), (u + c * r1, v + s * r1)], mm, fill)


def lights_strip(atlas):
    p = Plate(atlas, 16, 16, 1600, 237)
    p.border(.8, 2.6)
    for i, stops in enumerate(((270, 225, 180), (0, 315, 270, 225, 180, 135), (0, 315, 270, 225, 180, 135))):
        u, v = .080 + i * .170, .0345
        for a in stops:
            c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
            if a == 270:
                continue  # Off: the pointer hangs straight down to the plate's edge.
            colour = (170, 32, 28) if a in (0, 315) else (196, 142, 16)
            p.spot(u + c * .0415, v + s * .0415 * .78, 1.5, colour)
    for u in (.165, .335):
        p.stroke([(u, .010), (u, .064)], .5, GREY)
    p.done(8)


def toggles_plate(atlas):
    p = Plate(atlas, 16, 269, 301, 742)
    p.border(.8, 2.6)
    p.note(.047, .2225, "INDICATORS", 3.4)
    for u, value in ((.027, "DOORS"), (.067, "BRAKES")):
        p.note(u, .1805, value, 3.0)
    p.note(.047, .1655, "FAULT", 3.0)
    for u, value in ((.027, "TRANS"), (.067, "ENGINE")):
        p.note(u, .1285, value, 3.0)
    p.stroke([(.008, .1180), (.086, .1180)], .5, GREY)
    for v, names in ((.0880, ("MARKER", "TAIL")), (.0360, ("DESTN", "DASH"))):
        for u, value in zip((.027, .067), names):
            p.note(u, v + .0195, "ON", 2.3)
            p.note(u, v - .0195, value, 2.9)
    p.done(8)


def status_plate(atlas):
    p = Plate(atlas, 333, 269, 352, 742)
    p.border(.8, 2.6)
    for u, value in ((.031, "HEATER"), (.079, "DEMIST")):
        p.ticks(u, .1960, (225, 180, 135, 90, 45, 0, 315), .0150, .0178, .7)
        p.note(u, .1715, value, 3.0)
    for u, value in ((.031, "SIGNAL"), (.079, "AWS")):
        p.note(u, .1235, value, 3.0)
    for u, value in ((.031, "DOORS"), (.079, "VENT")):
        p.note(u, .0755, value, 3.0)
    for u, value in ((.031, "COUPLE"), (.079, "KEY")):
        p.note(u, .0170, value, 3.0)
    p.ticks(.079, .0420, (90, 45), .0140, .0168, .7)
    p.done(8)


def power_plate(atlas):
    # Under the throttle and dynamic brake levers: one mark for each notch.
    p = Plate(atlas, 701, 269, 659, 512)
    p.border(1.0, 3.0)
    for u0, u1 in ((.0085, .0145), (.0905, .0965)):
        for i in range(8):
            v = .046 + i * .0125
            p.stroke([(u0, v), (u1, v)], 1.0 if i in (0, 7) else .7)
    for i in range(8):
        v = .046 + i * .0125
        p.stroke([(.1885, v), (.1955, v)], 1.0 if i in (0, 7) else .7)
    p.stroke([(.0935, .1480), (.0935, .1520)], .5, GREY)
    p.done(8)


def scale(atlas, x, y, w, h, u, v, angles, r0, r1):
    # Curved scale: the plate itself is cut to the arc in the model.
    p = Plate(atlas, x, y, w, h)
    n = 120
    a, b = min(angles), max(angles)
    for r in (r0 + .0035, r1 - .0035):
        p.stroke([(u + math.cos(math.radians(a + (b - a) * i / n)) * r, v + math.sin(math.radians(a + (b - a) * i / n)) * r) for i in range(n + 1)], .6)
    p.ticks(u, v, angles, r0 + .0035, r1 - .0035, .9)
    p.done(8)


def spread(a, b, count):
    return [a + (b - a) * i / (count - 1) for i in range(count)]


def wiper_plate(atlas):
    p = Plate(atlas, 701, 797, 358, 237)
    p.border(.8, 2.4)
    u, v = .056, .046
    p.ticks(u, v, (270, 225, 180), .0365, .0400, 1.0)
    p.note(u + .0065, v - .0385, "0", 4.0)
    p.note(u - .0350, v - .0300, "1", 4.0)
    p.note(u - .0455, v + .0005, "2", 4.0)
    p.note(u - .0375, v + .0190, "3", 4.0)
    p.done(8)


def bell_plate(atlas):
    p = Plate(atlas, 1075, 797, 198, 237, PLATE_BLUE)
    p.border(.9, 2.6, PLATE)
    p.done(8)


def sander_plate(atlas):
    p = Plate(atlas, 16, 1050, 307, 237)
    p.border(.8, 2.4)
    u, v = .054, .046
    p.ticks(u, v, (270, 225, 180), .0365, .0390, 1.0)
    p.note(u + .0065, v - .0385, "0", 4.0)
    p.note(u - .0350, v - .0300, "1", 4.0)
    p.note(u - .0445, v + .0005, "2", 4.0)
    p.done(8)


def horn_plate(atlas):
    p = Plate(atlas, 339, 1050, 230, 230)
    for r, mm in ((.0330, .8), (.0255, .5)):
        p.stroke([(.036 + math.cos(2 * math.pi * i / 96) * r, .036 + math.sin(2 * math.pi * i / 96) * r) for i in range(97)], mm)
    p.done(8)


def radio_face(atlas):
    p = Plate(atlas, 585, 1050, 568, 224, (26, 27, 29), 4000)
    p.rect(120, 36, 330, 140, (14, 34, 92), (70, 72, 76), 3, 4)
    p.text(225, 62, "DVRT 150", 26, (196, 214, 255))
    p.text(225, 94, "Radio ready", 17, (150, 178, 236), False)
    p.text(225, 120, "Channel 1", 15, (150, 178, 236), False)
    for i in range(6):
        p.rect(120 + i * 35, 156, 120 + i * 35 + 28, 186, (66, 69, 74), (12, 12, 13), 2, 4)
    for r in range(4):
        for c in range(4):
            x, y = 356 + c * 48, 32 + r * 43
            p.rect(x, y, x + 36, y + 30, (66, 69, 74), (12, 12, 13), 2, 5)
            value = "123A456B789C*0#D"[r * 4 + c]
            p.text(x + 18, y + 15, value, 17, (214, 216, 214))
    p.done(8)


def reminder_face(atlas):
    p = Plate(atlas, 1169, 1050, 269, 368, (206, 207, 200))
    p.border(.8, 2.6)
    p.note(.042, .1050, "DRIVER'S\nREMINDER", 3.6)
    p.note(.042, .0190, "PRESS TO SET", 3.0)
    p.done(8)


def sunflower(atlas):
    p = Panel(atlas, 1632, 16, 200, 200, (16, 17, 18))
    for i in range(8):
        a = i * 45 + 22.5
        points = []
        for d, r in ((-9, 26), (-13.5, 88), (-7, 92), (0, 93), (7, 92), (13.5, 88), (9, 26)):
            t = math.radians(a + d)
            points.append((100 + math.cos(t) * r, 100 + math.sin(t) * r))
        p.poly(points, YELLOW)
    p.dot(100, 100, 20, (16, 17, 18))
    p.done(8)


def number_plate(atlas):
    p = Plate(atlas, 1454, 1050, 300, 110, (176, 178, 176))
    p.border(.6, 1.6)
    p.note(.0469, .0225, "DVRT 150", 5.4)
    p.note(.0469, .0105, "TWO CAR UNIT  57 + 52", 2.9)
    p.done(8)


def check_cloth(target):
    # Dark brown and cream check: threads every 1.4 mm, squares of 12.5 mm.
    import numpy as np

    n = 2048
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    squares = 80
    a = ((x * squares // n).astype(int) % 2) == 0
    b = ((y * squares // n).astype(int) % 2) == 0
    threads = 720
    over = (np.floor(x * threads / n) + np.floor(y * threads / n)) % 2 == 0
    warp = np.where(a[..., None], np.float32([.70, .64, .56]), np.float32([.150, .118, .108]))
    weft = np.where(b[..., None], np.float32([.70, .64, .56]), np.float32([.125, .110, .112]))
    colour = np.where(over[..., None], warp, weft)
    # Each thread is rounded, so it is darker where it dives under the next.
    fu, fv = x * threads / n % 1, y * threads / n % 1
    shade = .74 + .26 * np.where(over, np.sin(np.pi * fu), np.sin(np.pi * fv))
    rng = np.random.default_rng(150)
    noise = rng.normal(0, 1, (n, n)).astype(np.float32)
    for axis in (0, 1):
        noise = (noise + np.roll(noise, 1, axis) + np.roll(noise, -1, axis)) / 3
    broad = np.zeros((n, n), np.float32)
    for k, (i, j) in enumerate(((1, 0), (0, 1), (1, 1), (2, -1), (3, 2), (2, 3), (4, -3))):
        broad += np.sin(2 * np.pi * (i * x + j * y) / n + k * 1.7).astype(np.float32) / (1 + k * .5)
    colour = colour * (shade * (1 + noise * .16) * (1 + broad * .022))[..., None]
    Image.fromarray((np.clip(colour, 0, 1) * 255 + .5).astype(np.uint8), "RGB").save(target)


def main():
    art = Path(__file__).resolve().parents[1] / "UnityProject/Assets/Class150/Art"
    folder = Path(sys.argv[1]) if len(sys.argv) > 1 else None
    signs = folder / "Class150_Prints.png" if folder else art / "Textures/Class150_Prints.png"
    desk = folder / "Class150_CabPrints.png" if folder else art / "Textures/Class150_CabPrints.png"
    cloth = folder / "Check.png" if folder else art / "CabFinish/Check.png"
    signs.parent.mkdir(parents=True, exist_ok=True)
    atlas = Image.new("RGB", (N, N), (128, 128, 126))
    for draw in (hazard, door_release, exit_sign, warning, keep_clear, no_entry, alarm, toilet, vacant, breakers, isolation, notice, chart):
        draw(atlas)
    atlas.save(signs)
    atlas = Image.new("RGB", (CAB, CAB), (150, 150, 146))
    for draw in (lights_strip, toggles_plate, status_plate, power_plate, wiper_plate, bell_plate, sander_plate, horn_plate, radio_face, reminder_face, sunflower, number_plate):
        draw(atlas)
    # Train brake, independent brake and reverser: 12, 8 and 3 stops.
    scale(atlas, 1376, 269, 307, 633, .1500, .1182, spread(225, 155, 12), .0880, .1500)
    scale(atlas, 1699, 269, 247, 400, .1040, .0390, spread(200, 130, 8), .0480, .1040)
    scale(atlas, 1699, 685, 178, 323, -.0144, .0658, spread(-65, 25, 3), .0420, .0700)
    atlas.save(desk)
    check_cloth(cloth)
    print(signs, desk, cloth, sep="\n")


if __name__ == "__main__":
    main()
