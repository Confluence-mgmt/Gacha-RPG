"""The 23 as black shapes. Each function is one hero: pose, then hair, clothes, weapon. Why each looks like this: briefs.md.

Left and right in the pose are those of the hero. All look to the left of the picture (correction C6), so the right shoulder is the
far one and leads. The ten heroes who have an approved figure keep it: same weapon, same clothes, same bearing (R86).
"""
import json

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

from figure import FINE, GROUND, HIGH, MIDDLE, ROOT, WIDE, Figure, closed

M = "macrodetails/"
SLIM = {M + "caucasian-female-young": 1, M + "universal-female-young-averagemuscle-averageweight": .5,
        M + "universal-female-young-averagemuscle-minweight": .5, "hip/hip-scale-horiz-incr": .3, "torso/measure-waist-circ-decr": .35}
STRONG = {M + "caucasian-female-young": 1, M + "universal-female-young-maxmuscle-averageweight": .6,
          M + "universal-female-young-averagemuscle-averageweight": .4, "hip/hip-scale-horiz-incr": .3}
STOUT = {M + "caucasian-female-old": 1, M + "universal-female-old-averagemuscle-maxweight": 1}
SOLID = {M + "caucasian-female-young": 1, M + "universal-female-young-averagemuscle-maxweight": .75,
         M + "universal-female-young-maxmuscle-averageweight": .4}
GIRL = {M + "caucasian-female-child": 1, M + "universal-female-child-averagemuscle-averageweight": 1}
YOUTH = {M + "caucasian-male-young": 1, M + "universal-male-young-averagemuscle-minweight": 1}
WIRY = {M + "caucasian-male-young": 1, M + "universal-male-young-maxmuscle-averageweight": .8,
        M + "universal-male-young-averagemuscle-minweight": .2}
ROUND = {M + "caucasian-male-old": .5, M + "caucasian-male-young": .5, M + "universal-male-old-averagemuscle-maxweight": .9,
         M + "universal-male-young-maxmuscle-maxweight": .5}
OLD = {M + "caucasian-male-old": 1, M + "universal-male-old-averagemuscle-minweight": .8,
       M + "universal-male-old-averagemuscle-averageweight": .2}
GNOME = {M + "caucasian-male-old": 1, M + "universal-male-old-averagemuscle-averageweight": 1}

V = np.array


APPROVED = ("u01", "u02", "u03", "u04", "u05", "u07", "u08", "u10", "u14", "u15")


class Drawn:
    """The first ten are not designed again: each is the approved figure of the fight (R70, R86), filled black. Its steps of whole
    pixels become a clean edge: three times the rule of Scale2x (a corner is filled when its two neighbours agree), then a hair of blur."""

    def __init__(self, unit):
        about = json.loads((ROOT / f"art-src/units/{unit}/figure.json").read_text(encoding="utf-8"))
        self.unit, (self.x, self.y) = unit, about["feet"]
        ink = np.asarray(Image.open(ROOT / f"art-src/units/{unit}/still/pixels/pixels.png").convert("RGBA").getchannel("A")) > 127
        self.pixels = ink
        for _ in range(3):
            ink = scale2x(ink)
        big = Image.fromarray(ink.astype(np.uint8) * 255).resize((self.pixels.shape[1] * FINE, self.pixels.shape[0] * FINE), Image.Resampling.BILINEAR)
        big = big.filter(ImageFilter.GaussianBlur(FINE * .8))
        self.paper = Image.new("L", (WIDE * FINE, HIGH * FINE), 0)
        self.paper.paste(big, ((MIDDLE - self.x) * FINE, (HIGH - GROUND - self.y) * FINE))
        self.misses = {}

    def light(self, points, wide):
        """A thin line of light between two parts that lie on each other. In pixels of the figure."""
        put = [((x - self.x + MIDDLE) * FINE, (y - self.y + HIGH - GROUND) * FINE) for x, y in points]
        ImageDraw.Draw(self.paper).line(put, fill=0, width=round(wide * FINE), joint="curve")

    def shape(self):
        return closed(self.paper.point(lambda v: 255 if v > 127 else 0), 5)


def scale2x(ink):
    a = np.pad(ink, 1)
    up, down, left, right, me = a[:-2, 1:-1], a[2:, 1:-1], a[1:-1, :-2], a[1:-1, 2:], a[1:-1, 1:-1]
    out = np.zeros((ink.shape[0] * 2, ink.shape[1] * 2), bool)
    free = (up != down) & (left != right)
    out[::2, ::2] = np.where(free & (left == up), left, me)
    out[::2, 1::2] = np.where(free & (up == right), right, me)
    out[1::2, ::2] = np.where(free & (left == down), left, me)
    out[1::2, 1::2] = np.where(free & (down == right), right, me)
    return out


def u01():
    f = Drawn("u01")
    # her blade lies on hair and shoulder in one tone of black: a thin light along the hair parts them, the shoulder still carries it
    f.light([(142, 139), (145, 144), (147, 150), (150, 155), (150, 160)], 1.25)
    return f


def u02():
    return Drawn("u02")


def u03():
    return Drawn("u03")


def u04():
    return Drawn("u04")


def u05():
    return Drawn("u05")


def u07():
    return Drawn("u07")


def u08():
    return Drawn("u08")


def u10():
    return Drawn("u10")


def u14():
    return Drawn("u14")


def u15():
    return Drawn("u15")


def u06():
    f = Figure(100, SLIM, {"leg": .61}, hips={"turn": -36, "lean": 2}, chest={"turn": 8, "lean": -5, "side": 5}, head={"turn": -60, "lean": 0}, high=.80, shift=-8,
               feet={"R": {"x": -27, "z": 6, "turn": 25}, "L": {"x": 23, "z": -5, "turn": 25}},
               hands={"R": {"job": "handle", "at": [-33, 8, 12], "way": [-.8, .8, 0], "radius": 1.1, "elbow": 40},
                      "L": {"job": "handle", "at": [35, 14, 10], "way": [1, .1, 0], "radius": 1.3, "elbow": 40}})
    k = f.at["fist.L"]
    g = k + [17, -27]
    # the gong: round, sharp rim, five notches; it hangs from its handle in her fist
    f.disc(g, 26)
    for a in (8, 98, 188, 278):  # the ring that is hammered into it, seen as light
        t = np.radians(np.linspace(a, a + 74, 24))
        f.ribbon(np.stack([np.cos(t), np.sin(t)], 1) * 19 + g, [1.9, 1.9], fill=0, soft=False)
    f.ribbon([g + [-13, 20], k + [-7, 1], k + [9, 1], g + [4, 24]], [2.6, 2.8, 2.8, 2.6])
    # striker in the other hand
    h, way = f.grip("R")
    f.ribbon([h - way * 9, h + way * 24], [2.6, 2.6], soft=False)
    f.disc(h + way * 26, 6.4)
    f.fist_shape("R", 4.6)
    c, n, r = f.at["skull"], f.at["neck01"], f.at["root"]
    f.cap(1.2)
    # ears of a desert cat with a tuft, plaits in a high tail
    for x in (-8, 3):
        f.blob([c + [x - 5, 9], c + [x - 7, 20], c + [x - 7, 32], c + [x - 1, 25], c + [x + 5, 13]], sharp=(2,))
        f.lock(c + [x - 6.6, 29], [-1, 4], [-3, 3], wide=2.4)
    f.bangs(.6)
    f.disc(c + [13, 13], 7.5)
    for s in ([[8, 12], [14, 5], [14, -4], [10, -8]], [[10, 7], [15, 0], [13, -9], [11, -7]], [[9, 2], [13, -5], [9, -11], [10, -7]]):
        f.ribbon(np.cumsum([c + [10, 14], *s], 0), [6.5, 6.8, 6.4, 5.4, 3.4])
    for q in "RL":
        f.shoe(q, .92, point=3)
    # trousers like sails, tight at the ankle, and the sash
    for s, o in (("R", -1), ("L", 1)):
        a, b, d = f.at["hip." + s], f.at["knee." + s], f.at["ankle." + s]
        f.ribbon([a + [0, 3], (a + b) / 2 + [o * 2, 0], b + [o * 2, -1], b + (d - b) * .55 + [o * .8, 0], d + [0, 5]], [15, 19, 20, 18, 8])
        f.poly([r + [-9, 8], r + [9, 8], a + [0, -5], r + [0, -8]])
    f.ribbon([r + [-8, 10], r + [9, 10]], [6, 6])
    f.lock(r + [-8, 10], [-16, -6], [-14, -4], [-9, 5], [-8, -1], wide=8)
    f.lock(r + [8, 9], [15, -9], [15, -7], [11, 2], [9, -3], wide=8)
    f.limb(["shoulder.L", "elbow.L"], [9, 8])
    f.limb(["shoulder.R", "elbow.R"], [9, 8])
    return f


def u09():
    f = Figure(96, STOUT, hips={"turn": -40}, chest={"turn": 0, "lean": 5}, head={"turn": -56, "lean": 4}, high=.92, shift=22,
               feet={"R": {"x": -16, "z": 5, "turn": 12}, "L": {"x": 14, "z": -4, "turn": 18}},
               weapon={"at": [-27, -13, 14], "points": [-.80, .60, 0], "radius": 1.8},
               hands={"R": {"job": "shaft", "along": 3, "elbow": 40}, "L": {"job": "shaft", "along": -8, "elbow": 45}})
    a, w = f.held()
    w = w / np.linalg.norm(w)
    # half a giant scallop, held by its hinge: the barrier. Eight ribs, notched at the rim
    m = a + w * 7
    ribs = np.radians(np.linspace(79, 214, 9))
    edge = []
    for lo, hi in zip(ribs[:-1], ribs[1:]):
        for t in np.linspace(lo, hi, 9)[:-1]:
            edge.append(m + V([np.cos(t), np.sin(t)]) * (54 + 5.5 * np.sin((t - lo) / (hi - lo) * np.pi)))
    last = V([np.cos(ribs[-1]), np.sin(ribs[-1])])
    f.poly([m + [5, -1], m + V([np.cos(ribs[0]), np.sin(ribs[0])]) * 30 + [3, 0], *edge, m + last * 54, m + last * 30 + [0, -3], m + [-1, -6]])
    for t in ribs[1:-1]:
        d = V([np.cos(t), np.sin(t)])
        f.ribbon([m + d * 53, m + d * 58], [.2, 1.4], fill=0, soft=False)
    for t in ribs[1:-1]:
        d = V([np.cos(t), np.sin(t)])
        f.ribbon([m + d * 24, m + d * 45], [.7, 1.3], fill=0, soft=False)
    mid = V([np.cos(np.radians(145)), np.sin(np.radians(145))])
    side = V([-mid[1], mid[0]])
    f.poly([m - side * 23 + mid * 2, m - side * 23 + mid * 13, m + side * 23 + mid * 13, m + side * 23 + mid * 2])  # the two ears of its hinge
    f.shaft(a, w, 13, 9, 4.4)
    c, n, r = f.at["skull"], f.at["neck01"], f.at["root"]
    f.cap(1.6)
    f.bangs(.6)
    f.blob([c + [8, 4], c + [17, 5], c + [24, -4], c + [22, -14], c + [13, -17], c + [6, -10]])  # hair knotted low in the neck
    # an oilskin coat to the knee with a short cape, sea boots
    f.blob([n + [-10, 3], n + [9, 3], n + [20, -9], n + [26, -25], n + [16, -22], n + [6, -27], n + [-6, -22], n + [-16, -23], n + [-15, -8]], sharp=(3, 5, 7))
    f.blob([r + [-15, 14], r + [16, 14], r + [23, -8], r + [28, -25], r + [6, -22], r + [2, -14], r + [-2, -22], r + [-22, -24], r + [-19, -6]], sharp=(3, 4, 6, 7))
    f.limb(["shoulder.L", "elbow.L", "hand.L"], [11, 10.5, 9])
    f.limb(["shoulder.R", "elbow.R", "hand.R"], [11, 10.5, 9])
    f.boots(1.3, .5, 7)
    return f


def u11():
    f = Figure(94, YOUTH, {"head": 2.0}, hips={"turn": -42, "lean": -5}, chest={"turn": 4, "lean": -10}, head={"turn": -60, "lean": -6}, high=.94, shift=34,
               feet={"R": {"x": -13, "z": 5, "turn": 15}, "L": {"x": 13, "z": -5, "turn": 18}},
               weapon={"at": [-27, 13, 12], "points": [-1, -.24, 0], "radius": 2.0},
               hands={"R": {"job": "shaft", "along": 5, "elbow": 0}, "L": {"job": "shaft", "along": -7, "elbow": 0}})
    a, w = f.held()
    w = w / np.linalg.norm(w)
    c, n, r = f.at["skull"], f.at["neck01"], f.at["root"]
    # the great horn: from his lips down to the ground and up again into a wide mouth
    end = a + w * 40
    f.ribbon([a - w * 17, a, a + w * 22, end + [2, -2], end + [-15, -10], end + [-29, -2], end + [-36, 16]], [3, 4.2, 5.6, 8, 12, 18, 27])
    m = end + [-37, 18]  # the open mouth: a rim, and light inside it
    f.disc(m, 17.5, 7.4, tilt=8)
    f.disc(m + [0, .6], 13.6, 4.2, tilt=8, fill=0)
    for x in (14, 30):
        f.ribbon([a + w * x + V([-w[1], w[0]]) * 5, a + w * x - V([-w[1], w[0]]) * 5], [3, 3])
    f.cap(1.6)
    f.bangs(.7)
    # hair bound up like the tail of a wren
    f.blob([c + [4, 14], c + [14, 21], c + [31, 34], c + [27, 24], c + [36, 24], c + [28, 16], c + [34, 11], c + [22, 7], c + [12, 1]], sharp=(2, 4, 6))
    f.blob([r + [-9, 12], r + [10, 12], r + [18, -9], r + [7, -7], r + [2, -11], r + [-8, -8], r + [-14, -10]], sharp=(2, 4, 6))
    f.limb(["shoulder.L", "elbow.L"], [8.5, 7.5])
    f.limb(["shoulder.R", "elbow.R"], [8.5, 7.5])
    f.boots(1.0, .5)
    return f


def u12():
    f = Figure(80, GNOME, {"head": 2.1, "leg": .46, "arm": .78}, hips={"turn": -42, "lean": 14}, chest={"turn": 0, "lean": 26}, head={"turn": -55, "lean": -4}, high=.88, shift=-14,
               feet={"R": {"x": -10, "z": 5, "turn": 15}, "L": {"x": 11, "z": -4, "turn": 18}},
               weapon={"at": [-29, -12, 10], "points": [-.12, 1, 0], "radius": 1.6},
               hands={"R": {"job": "shaft", "along": 0, "elbow": 30}, "L": {"job": "hip", "elbow": 100}})
    a, w = f.held()
    f.ribbon([a - w * (a[1] - 1) / w[1] + [-1, 0], a - w * 14 + [1.4, 0], a, a + w * 9 + [-.5, 0]], [3.4, 4.4, 4, 6])
    c, n, r = f.at["skull"], f.at["neck01"], f.at["root"]
    # an old small tree grows out of his back: bent trunk, three flat clouds of leaves
    t = n + [14, -9]
    f.ribbon([t + [-6, -8], t + [6, 4], t + [17, 13], t + [16, 27], t + [6, 40], t + [8, 54]], [17, 13, 10, 8.5, 7, 4])
    f.ribbon([t + [16, 18], t + [28, 24], t + [38, 30]], [7, 5, 3.4])
    f.ribbon([t + [8, 38], t + [-4, 45], t + [-16, 48]], [6, 4.4, 3])
    def leaves(m, wide, high):
        for x, y, k in ((-.62, -.05, .62), (-.25, .38, .72), (.22, .42, .72), (.62, 0, .62), (0, -.05, .8)):
            f.disc(m + [x * wide, y * high], k * high * 1.05, k * high)
        f.poly([m + [-wide * .8, -high * .1], m + [wide * .8, -high * .1], m + [wide * .55, -high * .52], m + [-wide * .55, -high * .52]])
    leaves(t + [9, 60], 26, 15)
    leaves(t + [43, 36], 20, 12)
    leaves(t + [-20, 50], 17, 10)
    # roots hang from the shoulders like a shawl
    # brows and a beard down to the knees
    f.cap(1)
    f.lock(c + [-9, 7], [-7, 1], [-5, -3], wide=4.5)  # brow
    f.blob([c + [-12, 2], c + [-17.5, -1], c + [-21.5, -4.5], c + [-20.5, -8], c + [-16, -8], c + [-12, -8]])  # a nose like a root
    f.blob([c + [-9, -11], c + [-17, -14], c + [-22, -21], c + [-27, -30], c + [-17, -27], c + [-6, -24], c + [2, -14]], sharp=(3,))
    f.blob([r + [-14, 14], r + [15, 14], r + [19, 2], r + [18, -7], r + [2, -10], r + [-14, -7], r + [-17, 2]])
    f.limb(["shoulder.L", "elbow.L", "hand.L"], [9, 9, 9.5])
    f.fist_shape("R", 5)
    return f


def u13():
    f = Figure(100, STRONG, hips={"turn": -50, "lean": 14}, chest={"turn": -8, "lean": 12}, head={"turn": -68, "lean": -6}, high=.78, shift=20,
               feet={"R": {"x": -26, "z": 5, "turn": 12}, "L": {"x": 26, "z": -4, "turn": 14}},
               weapon={"at": [-8, -15, 18], "points": [-1, .06, 0], "radius": 1.8},
               hands={"R": {"job": "shaft", "along": 14, "elbow": 40}, "L": {"job": "shaft", "along": -7, "elbow": 45}})
    a, w = f.held()
    up = V([w[1], -w[0]])
    p = lambda x, y: a + w * x + up * y
    # one line from heel to tip: a jousting lance with a wide guard
    f.shaft(a, w, 34, 24, 3.8)
    f.poly([p(-34, 3), p(-44, 4.6), p(-44, -4.6), p(-34, -3)])
    f.blob([p(20, 3), p(27, 14), p(30, 14), p(31, 0), p(30, -14), p(27, -14), p(20, -3)], sharp=(1, 2, 4, 5))
    f.poly([p(29, 7), p(34, 7.5), p(118, .4), p(118, -.4), p(34, -7.5), p(29, -7)])
    c, n, r = f.at["skull"], f.at["neck01"], f.at["root"]
    f.cap(1.8)
    # visor pushed up, a long straight tail of hair in the wind of the charge
    f.blob([c + [-23, 9], c + [-15, 18], c + [-4, 22], c + [8, 20], c + [14, 10], c + [-4, 10]], sharp=(0, 4))
    f.lock(c + [8, 12], [18, 5], [20, -3], [22, 3], wide=11)
    f.lock(c + [10, 8], [16, 1], [16, -5], [15, 0], wide=8)
    for s, o in (("L", [2, 2]), ("R", [-2, 2])):
        q = f.at["shoulder." + s] + o
        f.blob([q + [-9, -5], q + [-7, 5], q + [2, 8], q + [11, 3], q + [13, -7], q + [2, -8]], sharp=(4,))
    for x0, x1, x2 in ((-11, -1, -14), (-2, 8, 2)):  # tassets
        f.poly([r + [x0, 10], r + [x1, 10], r + [x2 + 7, -7], r + [x2, -11], r + [x2 - 6, -6]])
    for s in "RL":
        k, d = f.at["knee." + s], f.at["ankle." + s]
        f.disc(k, 6)
        f.poly([k + [-7, 1], k + [0, 8], k + [4, 0]])
    f.boots(1.08, .85)
    return f


def u16():
    f = Figure(104, WIRY, hips={"turn": -34}, chest={"turn": 6, "lean": 4, "side": -4}, head={"turn": -58, "lean": 6}, high=.86, shift=8,
               feet={"R": {"x": -22, "z": 6, "turn": 22}, "L": {"x": 17, "z": -5, "turn": 20}},
               hands={"R": {"job": "handle", "at": [-36, -12, 10], "way": [-.95, .3, 0], "radius": 1.3, "elbow": 40},
                      "L": {"job": "handle", "at": [27, 23, 12], "way": [.8, .8, 0], "radius": 1.3, "elbow": 70}})
    def sabre(hand, way, bow, long=62):
        way = V(way, float) / np.linalg.norm(way)
        side = V([-way[1], way[0]]) * bow
        q = lambda x, y: hand + way * x + side * y
        f.ribbon([q(-7, 1.5), q(0, 0), q(6, 0)], [3, 3, 3.4])
        f.disc(q(-8, 2), 2.5)
        f.ribbon([q(6, -5.5), q(6, 5.5)], [2.8, 2.8], soft=False)
        f.blob([q(6, 3), q(22, 2.5), q(40, 8), q(54, 20), q(long, 38), q(60, 17), q(47, -1), q(26, -6), q(6, -3)], sharp=(0, 4, 8))
    sabre(f.at["fist.R"], [-.95, .22], -1)
    sabre(f.at["fist.L"], [.72, .8], 1, 64)
    c, n, r = f.at["skull"], f.at["neck01"], f.at["root"]
    f.cap(1.4)
    # steppe helmet: spike, fur band, neck cloth
    f.blob([c + [-15, 8], c + [-11, 18], c + [-1, 26], c + [2, 39], c + [5, 26], c + [14, 17], c + [17, 6]], sharp=(3,))
    f.ribbon([c + [-19, 7], c + [-4, 9.5], c + [18, 5]], [8.5, 9, 8.5])
    f.blob([c + [8, 6], c + [18, 5], c + [22, -8], c + [24, -22], c + [12, -20], c + [7, -10]], sharp=(3, 4))
    # long scarf
    f.lock(n + [8, 0], [18, 1], [16, -8], [16, 2], [10, -5], wide=9)
    f.blob([r + [-10, 13], r + [11, 13], r + [19, -10], r + [27, -30], r + [15, -26], r + [6, -8], r + [-4, -9], r + [-16, -28], r + [-27, -25], r + [-18, -6]], sharp=(3, 4, 7, 8))
    f.limb(["shoulder.R", "elbow.R", "hand.R"], [10, 9, 7])
    f.limb(["shoulder.L", "elbow.L", "hand.L"], [10, 9, 7])
    f.boots(1.12, .7)
    return f


def u17():
    f = Figure(84, SLIM, {"head": 2.25, "leg": .55}, hips={"turn": -30, "side": 3}, chest={"turn": 4, "side": -3}, head={"turn": -48, "lean": 2}, high=.95, shift=0,
               feet={"R": {"x": -10, "z": 5, "turn": 15}, "L": {"x": 10, "z": -5, "turn": 16}},
               weapon={"at": [0, 4, -9], "points": [-1, .0, .12], "radius": 1.5},
               hands={"R": {"job": "shaft", "along": 24, "elbow": 40, "thumb": "tip"}, "L": {"job": "shaft", "along": -24, "elbow": 40, "thumb": "pommel"}})
    a, w = f.held()
    # the yoke of a water carrier, two brimming tubs
    f.ribbon([a + [-50, 0], a + [-28, 3.5], a + [0, 4], a + [28, 3.5], a + [50, 0]], [3.4, 4.6, 5.4, 4.6, 3.4])
    for s in (-1, 1):
        e = a + [s * 47, 0]
        q = e + [0, -34]
        for x in (-10, 10):
            f.ribbon([e, q + [x, 4]], [1.5, 1.5], soft=False)
        f.poly([q + [-14, 4], q + [14, 4], q + [10.5, -18], q + [-10.5, -18]])
        for y in (0, -13):
            f.ribbon([q + [-14.4 - y * .12 * -1, y], q + [14.4 + y * .12, y]], [2.6, 2.6], soft=False)
        f.blob([q + [-12, 3], q + [-7, 9], q + [-1, 6], q + [4, 7], q + [9, 13], q + [16, 12], q + [13, 9], q + [12, 3]], sharp=(5,)) if s > 0 else \
            f.blob([q + [12, 3], q + [7, 7], q + [1, 5], q + [-5, 9], q + [-10, 14], q + [-17, 14], q + [-14, 9], q + [-12, 3]], sharp=(5,))
    c, n, r = f.at["skull"], f.at["neck01"], f.at["root"]
    f.cap(1.8)
    # kerchief with a knot, two short plaits that stand off
    f.blob([c + [-16, 5], c + [-10, 17], c + [4, 21], c + [16, 13], c + [19, 0], c + [0, 7]], sharp=(0, 4))
    f.lock(c + [16, 3], [9, 4], [5, -2], wide=6)
    f.lock(c + [16, 1], [8, -3], [5, -5], wide=5)
    f.hem(r + [-8, 13], r + [9, 13], r + [19, -12], r + [9, -9], r + [3, -14], r + [-6, -10], r + [-17, -13])
    f.limb(["shoulder.R", "elbow.R"], [7.5, 7])
    f.limb(["shoulder.L", "elbow.L"], [7.5, 7])
    f.boots(1.05, .45, 4.5)
    return f


def u18():
    f = Figure(118, ROUND, {"head": 1.62, "arm": .90, "hand": 1.45, "leg": .50, "leg_thick": 1.12, "trunk": .66, "trunk_thick": .92}, hips={"turn": -34}, chest={"turn": 2, "lean": 2}, head={"turn": -50, "lean": 16}, high=.93, shift=10,
               feet={"R": {"x": -21, "z": 6, "turn": 20}, "L": {"x": 21, "z": -5, "turn": 20}},
               hands={"R": {"job": "open", "at": [-55, 7, 9], "fingers": [-.1, 1, .1], "palm": [1, .1, .2], "elbow": 0, "curl": [30, 50, 30]},
                      "L": {"job": "hip", "elbow": 105}})
    c, n, r = f.at["skull"], f.at["neck01"], f.at["root"]
    f.disc(c + [2, 1], 20.5, 19)
    # iron shod horns, wider than his shoulders: they are his shield
    for s in (-1, 1):
        f.ribbon([c + [s * 9 + 1, 10], c + [s * 27, 14], c + [s * 44, 21], c + [s * 53, 36], c + [s * 50, 53]], [15, 14, 11, 7.5, .3])
        f.ribbon([c + [s * 29, 6.5], c + [s * 27, 21]], [5, 5], soft=False)
    f.blob([c + [16, 2], c + [27, 0], c + [35, -7], c + [24, -9], c + [15, -6]], sharp=(2,))
    f.lock(c + [-4, 15], [-7, 7], [-7, 0], wide=9)
    f.blob([c + [-13, 7], c + [-23, 1], c + [-33, -2], c + [-39, -6], c + [-39.5, -12], c + [-36, -15], c + [-37, -19], c + [-30, -23], c + [-15, -23], c + [-4, -18]])  # the long square muzzle of an ox
    f.lock(c + [-8, -18], [-3, -8], [-2, -7], wide=9)
    f.blob([r + [-24, 14], r + [-29, 24], r + [-24, 38], r + [-8, 45], r + [14, 40], r + [20, 14]])  # belly
    f.ribbon([r + [-24, 9], r + [0, 6], r + [21, 9]], [9, 10, 9])
    f.poly([r + [-14, 8], r + [8, 8], r + [6, -16], r + [-3, -21], r + [-12, -16]])
    f.limb([f.at["elbow.R"] + (f.at["hand.R"] - f.at["elbow.R"]) * .3, f.at["hand.R"]], [13, 12])
    f.limb(["elbow.R", "hand.R"], [15, 13])
    # a thick simple hand, palm up, that says "come here"
    h = f.at["hand.R"]
    f.blob([h + [6, -7], h + [-3, -8], h + [-10, -3], h + [-13, 6], h + [-13, 15], h + [-9, 21], h + [-2, 22], h + [0, 18], h + [-4, 14], h + [-3, 9], h + [2, 7], h + [7, 7]])
    f.lock(h + [2, 2], [4, 7], [1, 7], wide=7.5, end=5)
    f.ribbon([r + [18, 4], r + [30, -6], r + [36, -20], r + [44, -28]], [4.6, 3.6, 3, 2.8])
    f.lock(r + [43, -26], [6, -5], [4, -9], wide=8)
    f.boots(1.35, .45, 8)
    return f


def u19():
    f = Figure(110, OLD, {"leg": .66, "head": 1.62, "arm": .72, "trunk_thick": .76}, hips={"turn": -44}, chest={"turn": 2, "lean": 12}, head={"turn": -54, "lean": 0}, high=.95, shift=2,
               feet={"R": {"x": -12, "z": 5, "turn": 12}, "L": {"x": 11, "z": -4, "turn": 18}},
               hands={"R": {"job": "handle", "at": [-33, -17, 8], "way": [-1, .42, 0], "radius": 1.1, "elbow": 5},
                      "L": {"job": "handle", "at": [17, -9, 17], "way": [.3, 1, 0], "radius": 1.0, "elbow": 45}})
    c, n, r = f.at["skull"], f.at["neck01"], f.at["root"]
    # a fan of rockets on his back: the wide area
    m = n + [19, -20]
    for a in (94, 74, 54, 34, 14):
        d = V([np.cos(np.radians(a)), np.sin(np.radians(a))])
        s = V([-d[1], d[0]])
        q = lambda x, y: m + d * x + s * y
        f.ribbon([m, m + d * 60], [2.0, 2.0], soft=False)
        f.poly([q(45, -6), q(67, -6), q(67, -7.6), q(80, 0), q(67, 7.6), q(67, 6), q(45, 6)])
    f.blob([m + [-9, 13], m + [9, 13], m + [12, -4], m + [9, -17], m + [-9, -17]], sharp=(0, 1, 3, 4))
    # the slow match on a long rod
    h, way = f.grip("R")
    f.fist_shape("R", 5.2)
    f.ribbon([h - way * 9, h + way * 36], [2.3, 2.3], soft=False)
    q = h + way * 36
    f.ribbon([q + [2, -5], q + [-2, 0], q + [-8, 5], q + [-7, 12]], [2.4, 3.6, 3, .3])
    # bald crown, tufts over the ears, long moustache, goggles
    f.lock(c + [12, 1], [9, 4], [7, 2], wide=8)
    f.lock(c + [12, -3], [8, -2], [6, -5], wide=7)
    f.lock(c + [-14, -1], [-6, 1], [-5, -3], wide=5)  # nose
    f.blob([c + [-13, -9], c + [-17, -15], c + [-23, -19], c + [-30, -20], c + [-22, -23], c + [-13, -21], c + [-5, -16], c + [2, -12]], sharp=(3,))
    f.blob([r + [-9, 14], r + [10, 14], r + [14, -8], r + [27, -36], r + [14, -30], r + [6, -8], r + [-2, -6], r + [-9, -14], r + [-14, -10]], sharp=(3, 4))
    f.limb(["shoulder.R", "elbow.R", "hand.R"], [7.5, 7, 7.5])
    f.limb(["shoulder.L", "elbow.L", "hand.L"], [7.5, 7, 7.5])
    f.boots(.92, .6, point=4)
    return f


def u20():
    f = Figure(74, GIRL, {"head": 1.85, "leg": .60}, hips={"turn": -40}, chest={"turn": 0, "lean": -2}, head={"turn": -50, "lean": 8}, high=.96, shift=2,
               feet={"R": {"x": -9, "z": 4, "turn": 10}, "L": {"x": 9, "z": -4, "turn": 12}},
               hands={"R": {"job": "open", "at": [-26, 9, 6], "fingers": [-.8, .35, .5], "palm": [.1, 1, .1], "elbow": 15, "curl": [20, 20, 10]},
                      "L": {"job": "open", "at": [-14, 9, 13], "fingers": [-1, .35, -.2], "palm": [0, 1, -.1], "elbow": 15, "curl": [20, 20, 10]}})
    c, n, r = f.at["skull"], f.at["neck01"], f.at["root"]
    b = n + [5, -10]
    # wings of a moth: two broad ones up, a small one down, scalloped edge, an eye in each upper wing
    q = lambda x, y: b + V([x, y])
    f.blob([q(0, 0), q(14, 24), q(34, 45), q(58, 54), q(56, 43), q(59, 33), q(52, 25), q(49, 15), q(38, 9), q(24, 1)], sharp=(3, 5, 7))
    f.blob([q(2, 2), q(26, 1), q(41, -6), q(38, -14), q(38, -22), q(30, -25), q(24, -32), q(14, -20)], sharp=(2, 4, 6))
    f.disc(q(40, 30), 5.4, fill=0)
    turn = np.radians(31)  # the far wing stands steeper behind the near one, so that her face is free
    q = lambda x, y: b + V([x * np.cos(turn) - y * np.sin(turn), x * np.sin(turn) + y * np.cos(turn)]) * .96
    f.blob([q(0, 0), q(14, 24), q(34, 45), q(58, 54), q(56, 43), q(59, 33), q(52, 25), q(49, 15), q(38, 9), q(24, 1)], sharp=(3, 5, 7))
    f.disc(q(42, 36), 4.8, fill=0)
    f._draw_skin()
    f.cap(2.4, .05)
    f.bangs(.55)
    f.blob([c + [4, 16], c + [17, 12], c + [21, -3], c + [26, -14], c + [15, -16], c + [4, -12]], sharp=(3,))
    for x, bend in ((-7, -1), (0, .5)):  # feathered feelers
        path = [c + [x, 12], c + [x + bend * 3 - 3, 25], c + [x + bend * 10 - 4, 33]]
        f.ribbon(path, [1.8, 2, 5, .6])
    # a bowl of light in both hands
    h = (f.at["fist.R"] + f.at["fist.L"]) / 2 + [-3, 3]
    f.blob([h + [-11, 4], h + [11, 4], h + [6, -4], h + [-6, -4]], sharp=(0, 1))
    f.blob([h + [-4, 4], h + [-6, 9], h + [-3, 14], h + [-4, 20], h + [3, 14], h + [4, 8], h + [3, 4]], sharp=(3,))
    f.blob([r + [-6, 13], r + [7, 13], r + [16, 0], r + [17, -13], r + [8, -11], r + [0, -14], r + [-8, -11], r + [-16, -13], r + [-14, 1]], sharp=(3, 5, 7))
    f.limb(["shoulder.L", "elbow.L"], [7.5, 6.5])
    f.boots(1.0, .4)
    return f


def u21():
    f = Figure(102, SOLID, {"arm": .72}, hips={"turn": -34, "lean": -4}, chest={"turn": 6, "lean": -5, "side": 2}, head={"turn": -60, "lean": 6}, high=.90, shift=-8,
               feet={"R": {"x": -21, "z": 6, "turn": 22}, "L": {"x": 18, "z": -5, "turn": 20}},
               weapon={"at": [43, 12, 8], "points": [.10, 1, 0], "radius": 1.6},
               hands={"R": {"job": "handle", "at": [-27, -13, 14], "way": [.2, .1, 1], "radius": 1.0, "elbow": 15}, "L": {"job": "shaft", "along": 0, "elbow": 20}})
    a, w = f.held()
    up = V([-w[1], w[0]])
    p = lambda x, y: a + w * x + up * y
    f.shaft(a, w, 26, 40, 3.8)
    # an anvil for a hammer head: horn to one side, square heel to the other
    q = lambda x, y: p(46 + y, x)
    f.blob([q(22, -14), q(22, -8), q(9, -4), q(8, 5), q(16, 9), q(27, 12), q(42, 20), q(27, 24), q(-24, 24), q(-24, 11), q(-12, 8), q(-8, -4), q(-22, -8), q(-22, -14)],
           sharp=(0, 1, 6, 8, 9, 12, 13))
    c, n, r = f.at["skull"], f.at["neck01"], f.at["root"]
    f.cap(1.8)
    # cropped hair, a mantle of crow feathers, a smith's apron
    f.crest([(-23, 6, .15), (-19, 18, .15), (-3, 24, .2), (13, 23, .2), (24, 13, .2), (26, 0, .2), (20, -13, .2)], low=17.5, start=172, end=-60)
    f.blob([n + [-14, -1], n + [0, 3], n + [14, 2], n + [23, -6], n + [20, -16], n + [-14, -14]])
    for x, y, dx, dy in ((14, -2, 9, -7), (16, -7, 9, -12), (12, -11, 7, -15), (6, -13, 3, -17), (-14, -5, -6, -11)):
        f.lock(n + [x, y], [dx, dy], [dx * .7, dy * .7], wide=9)
    f.blob([r + [-13, 14], r + [13, 14], r + [15, -6], r + [13, -19], r + [0, -24], r + [-13, -21], r + [-17, -8]], sharp=(3, 5))
    f.limb(["elbow.R", "hand.R"], [9, 8.5])
    f.limb(["elbow.L", "hand.L"], [9, 8.5])
    f.fist_shape("R", 5.8)
    f.boots(1.2, .6, 6)
    return f


def u22():
    f = Figure(97, YOUTH, hips={"turn": -58}, chest={"turn": -4, "lean": -9, "side": 5}, head={"turn": -72}, high=.90, shift=20,
               feet={"R": {"x": -11, "z": 4, "turn": 12}, "L": {"x": 18, "z": -4, "turn": 25}},
               hands={"R": {"job": "handle", "at": [-43, 1, 3], "way": [0, 1, 0], "radius": 1.6, "elbow": 40},
                      "L": {"job": "string", "at": [-20, 0, 15], "way": [0, 1, 0], "elbow": 80}})
    h, s = f.at["fist.R"], f.at["fist.L"]
    # a bow taller than he is, drawn to the cheek, with a spear for an arrow
    mid = h + [-1, 0]
    f.ribbon([mid + [12, 84], mid + [6, 79], mid + [2, 56], mid + [-1, 24], mid, mid + [0, -14], mid + [5, -28], mid + [10, -40], mid + [16, -43]], [2.4, 4, 5.4, 5.8, 5.4, 5.8, 5.4, 4, 2.4])
    f.ribbon([mid + [8, 80], s, mid + [12, -40]], [1.1, 1.1, 1.1], soft=False)
    way = (mid + [0, 3] - s) / np.linalg.norm(mid + [0, 3] - s)
    side = V([-way[1], way[0]])
    tip = mid + [0, 3] + way * 20
    f.ribbon([s, tip], [2, 2], soft=False)
    f.poly([tip - way * 3 - side * 6, tip + way * 17, tip - way * 3 + side * 6, tip])
    c, n, r = f.at["skull"], f.at["neck01"], f.at["root"]
    f.cap(1.8)
    # fur cap with ear flaps, short jacket, three more of those spears on his back
    f.blob([c + [-16.5, 7], c + [-14, 18], c + [0, 23], c + [15, 18], c + [19, 6], c + [0, 9]], sharp=(0, 4))
    f.blob([c + [6, 8], c + [19, 9], c + [25, 0], c + [26, -13], c + [19, -20], c + [11, -14]])
    b = n + [16, -14]
    for g in (22, 44):
        d = V([np.sin(np.radians(g)), np.cos(np.radians(g))])
        o = V([-d[1], d[0]])
        e = b + d * 45
        f.ribbon([b, e], [2.4, 2.4], soft=False)
        f.poly([e - d * 17, e - d * 13 + o * 5, e + d * 4 + o * 5, e, e + d * 4 - o * 5, e - d * 13 - o * 5])
    f.poly([b + [-9, 6], b + [10, 9], b + [5, -22], b + [-7, -24]])
    f.blob([r + [-10, 13], r + [10, 13], r + [14, -6], r + [5, -5], r + [0, -8], r + [-7, -5], r + [-13, -7]], sharp=(2, 4, 6))
    f.limb(["shoulder.L", "elbow.L"], [8.5, 7.5])
    f.limb(["shoulder.R", "elbow.R"], [8.5, 7.5])
    f.boots(1.08, .6, 5.5)
    return f


def e01():
    f = Figure(101, STRONG, {}, hips={"turn": -38, "side": -4}, chest={"turn": -2, "lean": -4, "side": 4}, head={"turn": -52, "lean": -8}, high=.95, shift=-10,
               feet={"R": {"x": -13, "z": 6, "turn": 18}, "L": {"x": 11, "z": -5, "turn": 16}},
               weapon={"at": [-33, 6, 10], "points": [.04, 1, 0], "radius": 1.5},
               hands={"R": {"job": "shaft", "along": 0, "elbow": 30}, "L": {"job": "hip", "elbow": 105}})
    a, w = f.held()
    f.shaft(a, w, (a[1] - 1) / w[1], 106, 3.4)
    t = a + w * 106
    f.poly([t + [-3.5, 0], t + [0, 15], t + [3.5, 0]])
    f.disc(t, 3.4)
    # the banner streams back over the head, one star cut out of it
    g = a + w * 101
    f.blob([g, g + [22, 5], g + [46, -3], g + [70, 3], g + [98, 0], g + [86, -14], g + [99, -28], g + [84, -36], g + [92, -50], g + [68, -44], g + [44, -51], g + [22, -43], g + [-2, -48]], sharp=(0, 4, 5, 6, 7, 8, 12))
    m = g + [40, -23]
    f.poly([m + V([np.sin(i * np.pi / 5), np.cos(i * np.pi / 5)]) * (16 if i % 2 == 0 else 6.6) for i in range(10)], fill=0)
    c, n, r = f.at["skull"], f.at["neck01"], f.at["root"]
    f.cap(1.8, .04)
    f.bangs(.8)
    # hair to the shoulder, all blown to one side like the banner
    f.blob([c + [-6, 13], c + [6, 17], c + [18, 13], c + [27, 4], c + [39, 1], c + [30, -5], c + [34, -14], c + [23, -14], c + [20, -22], c + [12, -17], c + [2, -8]], sharp=(4, 6, 8))
    f.poly([n + [-10, -3], n + [-9, 6], n + [8, 6], n + [11, -3]])
    # half a cape on the back shoulder
    f.blob([n + [2, 1], n + [16, -2], n + [26, -20], n + [38, -48], n + [26, -44], n + [18, -50], n + [10, -30]], sharp=(3, 5))
    f.hem(r + [-9, 13], r + [10, 13], r + [15, -13], r + [6, -8], r + [0, -13], r + [-7, -9], r + [-14, -14])
    f.limb(["shoulder.R", "elbow.R", "hand.R"], [9, 8.5, 8])
    f.limb(["shoulder.L", "elbow.L", "hand.L"], [9, 8.5, 8])
    f.boots(1.05, .7, 5.5)
    return f


ORDER = ["u01", "u02", "u03", "u04", "u05", "u06", "u07", "u08", "u09", "u10", "u11", "u12", "u13", "u14", "u15", "u16", "u17", "u18", "u19", "u20", "u21", "u22", "e01"]
DRAW = {name: globals()[name] for name in ORDER}
