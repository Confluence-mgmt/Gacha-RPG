"""The 23 as black shapes. Each function is one hero: pose, then hair, clothes, weapon. Why each looks like this: briefs.md.

Left and right in the pose are those of the hero. All look to the left of the picture (correction C6), so the right shoulder is the
far one and leads. The ten heroes who have an approved figure keep it: same weapon, same clothes, same bearing (R86).
"""
import numpy as np
from PIL import Image, ImageFilter

from figure import FINE, GROUND, HIGH, MIDDLE, ROOT, WIDE, Figure, curve

M = "macrodetails/"
SLIM = {M + "caucasian-female-young": 1, M + "universal-female-young-averagemuscle-averageweight": .5,
        M + "universal-female-young-averagemuscle-minweight": .5, "hip/hip-scale-horiz-incr": .3, "torso/measure-waist-circ-decr": .35}
CURVY = {M + "caucasian-female-young": 1, M + "universal-female-young-averagemuscle-averageweight": 1,
         "hip/hip-scale-horiz-incr": .9, "torso/measure-waist-circ-decr": .8, "buttocks/buttocks-volume-incr": .5,
         "breast/female-young-averagemuscle-averageweight-maxcup-averagefirmness": .5}
STRONG = {M + "caucasian-female-young": 1, M + "universal-female-young-maxmuscle-averageweight": .6,
          M + "universal-female-young-averagemuscle-averageweight": .4, "hip/hip-scale-horiz-incr": .3}
STOUT = {M + "caucasian-female-old": 1, M + "universal-female-old-averagemuscle-maxweight": 1}
SOLID = {M + "caucasian-female-young": 1, M + "universal-female-young-averagemuscle-maxweight": .75,
         M + "universal-female-young-maxmuscle-averageweight": .4}
GIRL = {M + "caucasian-female-child": 1, M + "universal-female-child-averagemuscle-averageweight": 1}
YOUTH = {M + "caucasian-male-young": 1, M + "universal-male-young-averagemuscle-minweight": 1}
MAN = {M + "caucasian-male-young": 1, M + "universal-male-young-averagemuscle-averageweight": .5,
       M + "universal-male-young-maxmuscle-averageweight": .5}
WIRY = {M + "caucasian-male-young": 1, M + "universal-male-young-maxmuscle-averageweight": .8,
        M + "universal-male-young-averagemuscle-minweight": .2}
HEAVY = {M + "caucasian-male-young": 1, M + "universal-male-young-maxmuscle-maxweight": 1}
ROUND = {M + "caucasian-male-old": .5, M + "caucasian-male-young": .5, M + "universal-male-old-averagemuscle-maxweight": .9,
         M + "universal-male-young-maxmuscle-maxweight": .5}
OLD = {M + "caucasian-male-old": 1, M + "universal-male-old-averagemuscle-minweight": .8,
       M + "universal-male-old-averagemuscle-averageweight": .2}
GNOME = {M + "caucasian-male-old": 1, M + "universal-male-old-averagemuscle-averageweight": 1}

V = np.array


class Drawn:
    """Kaeda is not designed again: her approved figure (R70, R86), only filled black."""

    def __init__(self, unit):
        pic = Image.open(ROOT / f"art-src/units/{unit}/still/pixels/pixels.png").convert("RGBA").getchannel("A")
        big = pic.resize((pic.width * FINE, pic.height * FINE), Image.Resampling.NEAREST).filter(ImageFilter.GaussianBlur(FINE * .8))
        self.paper = Image.new("L", (WIDE * FINE, HIGH * FINE), 0)
        self.paper.paste(big, ((MIDDLE - 128) * FINE, (HIGH - GROUND - 232) * FINE))
        self.misses = {}

    def shape(self):
        return self.paper.point(lambda v: 255 if v > 118 else 0)


def u01():
    return Drawn("u01")


def u02():
    f = Figure(100, SLIM, hips={"turn": -40}, chest={"turn": 4, "lean": -4}, head={"turn": -52, "lean": 4}, high=.95, shift=8,
               feet={"R": {"x": -10, "z": 5, "turn": 12}, "L": {"x": 9, "z": -4, "turn": 14}},
               weapon={"at": [-27, 0, 12], "points": [-.05, 1, 0], "radius": 1.6},
               hands={"R": {"job": "shaft", "along": 1, "elbow": 35},
                      "L": {"job": "open", "at": [30, 18, 14], "fingers": [.95, .25, .2], "palm": [-.2, .75, .7], "elbow": 30}})
    a, w = f.held()
    low = a - w * (a[1] - 1) / w[1]
    top = a + w * 62
    # driftwood: a crooked staff that ends in a hook over the front, and the great water lantern on it
    f.ribbon([low, a - w * 22 + [.8, 0], a, a + w * 25 + [-.8, 0], a + w * 46 + [1.5, 0], top + [-1, 6], top + [-11, 13], top + [-21, 9], top + [-24, 3]],
             [3.6, 3.8, 3.4, 3.6, 4.4, 4.6, 4.2, 3.4, 2.2])
    f.lock(top + [0, 5], [6, 5], [3, 6], wide=3)
    f.lock(top + [-12, 13], [2, 5], [5, 3], wide=2.6)
    lamp = top + [-24, -16]
    f.ribbon([lamp + [0, 20], lamp + [0, 10]], [1.4, 1.4])
    f.blob([lamp + [-4, 14], lamp + [4, 14], lamp + [9.5, 8], lamp + [11, 0], lamp + [8, -9], lamp + [3, -13], lamp + [0, -18], lamp + [-3, -13], lamp + [-8, -9], lamp + [-11, 0], lamp + [-9.5, 8]], sharp=(0, 1, 6))
    f.poly([lamp + [-10.5, 8], lamp + [10.5, 8], lamp + [4, 15], lamp + [-4, 15]])
    for s in (-1, 1):  # the glass, seen against the light
        f.blob([lamp + [s * 1.3, 5.5], lamp + [s * 6.8, 5.5], lamp + [s * 8, 0], lamp + [s * 5.8, -7], lamp + [s * 1.3, -8.5]], fill=0, sharp=(0, 1, 4))
    c, n = f.at["skull"], f.at["neck01"]
    # hood with a soft point to the back
    f.blob([c + [-14, 9], c + [-6, 18.5], c + [6, 19.5], c + [17, 12], c + [24, 3], c + [18, -7], c + [16, -19], c + [2, -24], c + [-9, -19], c + [-13.5, -12], c + [-15.5, 0]], sharp=(4,))
    f.lock(c + [-10, -10], [-4, -8], [0, -9], [-5, -7], wide=5)
    # the cape floats as if under water: three tongues that rise at their ends
    f.blob([n + [-10, 1], n + [12, 2], n + [26, -10], n + [44, -13], n + [62, -4], n + [70, 4], n + [66, -14], n + [52, -27], n + [62, -31], n + [76, -26], n + [68, -41], n + [48, -46], n + [55, -52], n + [64, -51], n + [46, -60], n + [24, -51], n + [6, -40], n + [-8, -28]], sharp=(5, 9, 13))
    f.hem(f.at["root"] + [-10, 14], f.at["root"] + [12, 14], f.at["root"] + [17, -9], f.at["root"] + [7, -6], f.at["root"] + [2, -11], f.at["root"] + [-7, -7], f.at["root"] + [-15, -10])
    f.limb(["shoulder.R", "elbow.R", "hand.R"], [9, 8.5, 9.5])
    f.limb(["shoulder.L", "elbow.L", "hand.L"], [9, 8.5, 10])
    f.boots(.95)
    return f


def u03():
    f = Figure(100, SLIM, hips={"turn": -35, "lean": 4}, chest={"turn": 4, "lean": 6, "side": -4}, head={"turn": -58, "lean": 0}, high=.83, shift=-14,
               feet={"R": {"x": -22, "z": 6, "turn": 25}, "L": {"x": 21, "z": -4, "turn": 22}},
               weapon={"at": [-15, -14, 16], "points": [1, -.10, 0], "radius": 1.5},
               hands={"R": {"job": "shaft", "along": -9, "elbow": 40}, "L": {"job": "shaft", "along": 2, "elbow": 30}})
    a, w = f.held()
    up = V([-w[1], w[0]])
    p = lambda x, y: a + w * x + up * y
    f.shaft(a, w, 17, 20, 3.2)
    f.poly([p(-25, 0), p(-20.5, 4), p(-16, 0), p(-20.5, -4)])
    # a black slab wider than her chest, swung back low; one edge is bitten, as if it had fed
    f.poly([p(14, -11), p(18, -12), p(19, 12), p(15, 11)])
    f.poly([p(17, -9.5), p(108, -9.5), p(128, 3), p(110, 10.5), p(103, 10.2), p(98, 7), p(95, 10), p(79, 10), p(74, 6.5), p(70, 2.5), p(66, 5), p(62, 10), p(50, 10), p(46, 7.4), p(43, 10), p(17, 10)])
    c, n, r = f.at["skull"], f.at["neck01"], f.at["root"]
    f.cap(1.6, .04)
    f.bangs(1.1)
    f.blob([c + [-8, 14], c + [2, 19], c + [22, 17], c + [41, 21], c + [56, 18], c + [44, 13], c + [38, 8], c + [52, 5], c + [61, -3], c + [46, -3], c + [33, -5],
            c + [42, -12], c + [45, -21], c + [32, -16], c + [18, -13], c + [8, -6]], sharp=(4, 8, 12))
    f.blob([n + [-11, 5], n + [-5, -1], n + [9, -1], n + [15, 8], n + [14, -5], n + [-10, -5]], sharp=(0, 3))
    f.blob([r + [-9, 13], r + [10, 13], r + [20, -4], r + [33, -20], r + [24, -19], r + [23, -31], r + [12, -15], r + [0, -7], r + [-10, -14], r + [-17, -28], r + [-20, -17], r + [-31, -20], r + [-20, -2]], sharp=(3, 5, 9, 11))
    for s in "RL":
        f.limb([f"shoulder.{s}", f"elbow.{s}", f"hand.{s}"], [9, 8, 7])
    f.boots(.98, .85, heel=1.6)
    return f


def u04():
    f = Figure(119, HEAVY, {"arm": .74, "hand": 1.3, "head": 1.62}, hips={"turn": -38, "lean": 10}, chest={"turn": -10, "lean": 6, "side": -8}, head={"turn": -62, "lean": -4}, high=.82, shift=8,
               feet={"R": {"x": -34, "z": 6, "turn": 25}, "L": {"x": 28, "z": -4, "turn": 20}},
               hands={"R": {"job": "fist", "at": [-46, 1, 14], "fingers": [-1, .0, .1], "palm": [0, -1, 0], "elbow": 45},
                      "L": {"job": "fist", "at": [42, -3, 6], "fingers": [.1, 1, .2], "palm": [-1, .1, .1], "elbow": 40}})
    c = f.at["skull"]
    # the mane: a thick wheel of tufts round the whole head, a round ear before it, the broad muzzle of a lion before it
    f.disc(c + [4, 0], 23)
    f.crest([(-10, 28, .1), (8, 36, .14), (24, 34, .18), (37, 25, .2), (44, 11, .2), (45, -5, .2), (39, -20, .2), (28, -32, .16), (12, -35, .1)], low=24, start=140, end=-100, middle=c + [3, 0])
    f.blob([c + [-15, 12], c + [-17, 24], c + [-12, 30], c + [-5, 28], c + [0, 18]])
    f.blob([c + [-13, 6], c + [-20, 1], c + [-24, -4], c + [-24, -9], c + [-20, -12], c + [-20, -18], c + [-12, -23], c + [0, -20]])
    f.lock(c + [-12, -16], [-3, -8], [2, -8], wide=9)
    # gauntlets of stone and bronze over real fists, at most .6 of the head
    for s in "RL":
        f.fist_shape(s, 12, .55)
    for s, o in (("R", [-1, 3]), ("L", [1, 3])):
        q = f.at["shoulder." + s] + o
        f.blob([q + [-12, -4], q + [-8, 8], q + [2, 10], q + [11, 5], q + [13, -7], q + [0, -10]], sharp=(4,))
    r = f.at["root"]
    f.blob([r + [-13, 12], r + [14, 12], r + [24, -2], r + [42, -8], r + [30, -13], r + [33, -24], r + [18, -17], r + [4, -9], r + [-10, -13], r + [-22, -24], r + [-23, -8]], sharp=(3, 5, 9))
    t = r + [12, 6]
    f.ribbon([t, t + [20, -5], t + [38, 0], t + [49, 13], t + [47, 28]], [6, 5, 4.4, 4, 3.6])
    f.blob([t + [44, 25], t + [51, 27], t + [57, 37], t + [52, 53], t + [44, 44], t + [41, 34]], sharp=(3,))
    f.boots(1.32, .66, 9)
    return f


def u05():
    f = Figure(100, SLIM, hips={"turn": -45}, chest={"turn": 3, "lean": -2}, head={"turn": -58, "lean": 6}, high=.96, shift=-2,
               feet={"R": {"x": -12, "z": 5, "turn": 10}, "L": {"x": 11, "z": -4, "turn": 12}},
               weapon={"at": [32, 2, 12], "points": [.03, 1, 0], "radius": 1.3},
               hands={"L": {"job": "shaft", "along": 0, "elbow": 40},
                      "R": {"job": "open", "at": [-31, 26, 12], "fingers": [-.95, .3, .2], "palm": [.2, .75, .7], "elbow": 20}})
    a, w = f.held()
    f.shaft(a, w, (a[1] - 1) / w[1], 47, 2.7)
    t = a + w * 47
    for s in (-1, 1):  # two spread wings with their feathers, and free between them the crystal
        for deg, long, wide in ((47, 42, 7), (34, 42, 7.4), (20, 37, 7.2), (5, 30, 6.8), (-12, 22, 6)):
            d = V([s * np.cos(np.radians(deg)), np.sin(np.radians(deg))])
            f.ribbon([t + [s * 2, -4], t + [s * 7, -3] + d * long * .3, t + [s * 7, -1] + d * long * .65 + [s * 1.5, -1], t + [s * 6, 1] + d * long], [5, wide * .8, wide, wide * .85, 1.2])
    f.poly([t + [0, 3], t + [8.4, 14], t + [7.4, 27], t + [0, 40], t + [-7.4, 27], t + [-8.4, 14]])
    f.ribbon([t + [0, -8], t + [0, 6]], [6, 3.4], soft=False)
    c, n, r = f.at["skull"], f.at["neck01"], f.at["root"]
    f.cap(2.0, .06)
    f.bangs(1.1)
    # one thick braid down the back
    f.ribbon([c + [10, 2], c + [19, -8], c + [23, -22], c + [21, -36], c + [24, -48]], [12, 12, 11, 9, 6])
    f.ribbon([c + [19, -47], c + [28, -47]], [3, 3])
    f.lock(c + [24, -48], [2, -6], [-1, -6], wide=7)
    # mantle on the shoulders, long robe slit at the front so that both legs show
    f.blob([n + [-9, 2], n + [9, 2], n + [16, -9], n + [18, -22], n + [8, -25], n + [-9, -24], n + [-15, -12]])
    f.hem(r + [-9, 14], r + [10, 14], r + [23, -31], r + [14, -29], r + [8, -32], r + [3, -16], r + [-3, -30], r + [-9, -27], r + [-17, -30])
    f.blob([f.at["elbow.R"] + [2, 5], f.at["hand.R"] + [-1, 4], f.at["hand.R"] + [2, -11], f.at["elbow.R"] + [4, -9]], sharp=(2,))
    f.limb(["shoulder.L", "elbow.L", "hand.L"], [9, 9, 10])
    f.boots(.95)
    return f


def u07():
    f = Figure(137, HEAVY, {"head": 1.42, "arm": .76, "arm_thick": 1.08, "hand": 1.22, "leg_thick": 1.05}, hips={"turn": -34}, chest={"turn": -4, "lean": 4}, head={"turn": -56}, high=.93, shift=28,
               feet={"R": {"x": -20, "z": 6, "turn": 15}, "L": {"x": 26, "z": -5, "turn": 18}},
               hands={"R": {"job": "handle", "at": [-55, -10, 4], "way": [0, 1, 0], "radius": 1.6, "elbow": 40},
                      "L": {"job": "handle", "at": [55, 9, 4], "way": [.25, .1, 1], "radius": 1.0, "elbow": 35}})
    h = f.at["fist.R"]
    x0, x1, top = h[0] - 38, h[0] + 5, 108
    f.poly([(x0, 26), ((x0 + x1) / 2, 0), (x1, 26), (x1, top), (x1 - 8, top), (x1 - 8, top - 7), (x1 - 14, top - 7), (x1 - 14, top), (x1 - 25.5, top),
            (x1 - 25.5, top - 7), (x1 - 31.5, top - 7), (x1 - 31.5, top), (x0, top)])
    for y in (34, 88):
        f.poly([(x0 - 2.5, y), (x1 + 2.5, y), (x1 + 2.5, y + 7), (x0 - 2.5, y + 7)])
    c, n, r = f.at["skull"], f.at["neck01"], f.at["root"]
    f.cap(2.4, .05)
    f.blob([c + [-13, 13], c + [-2, 21], c + [14, 20], c + [26, 13], c + [38, 12], c + [29, 5], c + [38, -4], c + [27, -6], c + [28, -16], c + [16, -14], c + [6, -4]], sharp=(4, 6, 8))
    # full beard, two braids
    f.blob([c + [-16, -5], c + [-19, -14], c + [-15, -25], c + [-5, -30], c + [6, -24], c + [10, -8]])
    f.lock(c + [-13, -20], [-3, -9], [1, -9], [-1, -4], wide=6)
    # a collar of fur over both shoulders
    f.blob([n + [-31, -12], n + [-33, -4], n + [-27, 2], n + [-24, 9], n + [-14, 8], n + [0, 11], n + [15, 9], n + [25, 10], n + [29, 3], n + [39, 1], n + [38, -7], n + [44, -14], n + [35, -17], n + [31, -24], n + [20, -18], n + [0, -16], n + [-20, -16], n + [-26, -20]],
           sharp=(1, 3, 7, 9, 11, 13, 17))
    f.hem(r + [-19, 16], r + [18, 14], r + [36, -24], r + [25, -17], r + [18, -27], r + [6, -14], r + [-5, -25], r + [-14, -16], r + [-25, -22])
    f.limb(["shoulder.L", "elbow.L", "hand.L"], [20, 17, 13])
    f.limb(["shoulder.R", "elbow.R", "hand.R"], [19, 16, 13])
    f.fist_shape("L", 11.5)
    f.boots(1.5, .62, 10)
    return f


def u08():
    f = Figure(100, MAN, hips={"turn": -38, "side": 3}, chest={"turn": 10, "lean": -6, "side": 6}, head={"turn": -60, "lean": 8}, high=.93, shift=14,
               feet={"R": {"x": -15, "z": 6, "turn": 20}, "L": {"x": 12, "z": -5, "turn": 15}},
               hands={"R": {"job": "handle", "at": [-34, 1, 10], "way": [-.3, 1, 0], "radius": 1.2, "elbow": 25},
                      "L": {"job": "handle", "at": [30, 26, 12], "way": [.25, 1, 0], "radius": 1.5, "elbow": 60}})
    a, b = f.at["fist.L"], f.at["fist.R"]
    f.ribbon([a + [-2, -8], a + [3, 13]], [3.8, 3.8], soft=False)
    f.disc(a + [3, 13], 2.8)
    def chain(points):
        path = curve(points, False)
        far = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))])
        n = int(far[-1] / 4.6)
        for i in range(n):
            p, q = (V([np.interp(d, far, path[:, j]) for j in (0, 1)]) for d in (far[-1] * i / n, far[-1] * (i + 1) / n))
            if i % 2:  # a link from the side, then one from the front with its hole
                f.ribbon([p - (q - p) * .15, q + (q - p) * .15], [2, 2], soft=False)
            else:
                turn = np.degrees(np.arctan2(*(q - p)[::-1]))
                f.disc((p + q) / 2, 4.4, 3.3, tilt=turn)
                f.disc((p + q) / 2, 2.3, 1.3, tilt=turn, fill=0)
    chain([a + [-2, -8], a + [2, -24], a + [-3, -42], a + [-16, -52]])
    f.smallest = 5
    ball = b + [-27, -26]
    chain([b, b + [-12, 4], b + [-22, -1], ball + [2, 12]])
    f.disc(ball, 13)
    f.spikes([(i * 40 + 10, 7.5, 7, 0) for i in range(9)], middle=ball, radius=12.5)
    f.cap(1)
    f.crest([(-23, 5, .15), (-21, 19, .15), (-3, 29, .2), (17, 28, .24), (29, 16, .24), (31, 0, .24), (24, -14, .2)], low=17.5, start=172, end=-60)
    n, r = f.at["neck01"], f.at["root"]
    f.poly([n + [-12, -4], n + [-9, 7], n + [-4, -1], n + [7, -1], n + [15, 8], n + [14, -5]])
    f.blob([r + [-9, 14], r + [11, 14], r + [20, -4], r + [36, -20], r + [27, -20], r + [22, -31], r + [12, -13], r + [2, -4], r + [-8, -8], r + [-16, -25], r + [-20, -10]], sharp=(3, 5, 9))
    f.limb(["shoulder.R", "elbow.R"], [10, 9.5])
    f.limb(["shoulder.L", "elbow.L"], [10.5, 9.5])
    f.boots(1.0, .7)
    return f


def u10():
    f = Figure(106, WIRY, {"arm": .72}, hips={"turn": -35, "lean": 16}, chest={"turn": -6, "lean": 16}, head={"turn": -55, "lean": 8}, high=.74, shift=22,
               feet={"R": {"x": -21, "z": 8, "turn": 28}, "L": {"x": 26, "z": -6, "turn": 30}},
               weapon={"at": [2, -8, 24], "points": [-1, -.42, 0], "radius": 1.5},
               hands={"R": {"job": "shaft", "along": 31, "elbow": 45}, "L": {"job": "shaft", "along": -24, "elbow": 80}})
    a, w = f.held()
    up = V([-w[1], w[0]]) * -1  # up in the picture, across the shaft
    p = lambda x, y: a + w * x + up * y
    f.shaft(a, w, 62, 54, 3.4)
    f.disc(p(-62, 0), 2.8)
    # blade of the glaive, with one hook back like a harpoon
    f.blob([p(48, -3), p(56, -7), p(74, -8), p(92, -3), p(106, 9), p(90, 6), p(76, 5), p(66, 4), p(58, 13), p(47, 18), p(53, 9), p(51, 3)], sharp=(4, 9))
    f.blob([p(46, -2), p(50, -14), p(58, -20), p(56, -11), p(62, -4)], sharp=(2,))  # a barb on the other side too
    f.ribbon([p(44, 0), p(50, 0)], [8, 8], soft=False)
    c, n, r = f.at["skull"], f.at["neck01"], f.at["root"]
    f.cap(1)
    f.crest([(-13, 28, .14), (8, 35, .2), (29, 33, .24), (42, 19, .24), (42, 1, .22), (31, -13, .2)], low=18.5, start=165, end=-60)
    f.blob([n + [-20, -10], n + [-21, -3], n + [-15, 1], n + [-10, 6], n + [2, 3], n + [14, 8], n + [18, 3], n + [27, 3], n + [27, -5], n + [33, -10], n + [26, -14], n + [24, -20], n + [8, -14], n + [-12, -14]], sharp=(1, 3, 5, 7, 9, 11))
    f.blob([n + [8, 0], n + [24, -4], n + [36, -18], n + [54, -28], n + [44, -30], n + [52, -42], n + [38, -37], n + [38, -50], n + [26, -38], n + [12, -30]], sharp=(3, 5, 7))
    f.boots(1.12, .66, 7.5)
    return f


def u14():
    f = Figure(105, MAN, hips={"turn": -36}, chest={"turn": 2, "lean": -3}, head={"turn": -55, "lean": -4}, high=.97, shift=0,
               feet={"R": {"x": -11, "z": 5, "turn": 15}, "L": {"x": 11, "z": -4, "turn": 18}},
               weapon={"at": [44, 0, 7], "points": [0, 1, 0], "radius": 1.4},
               hands={"L": {"job": "shaft", "along": 0, "elbow": 35},
                      "R": {"job": "open", "at": [-39, 36, 8], "fingers": [-1, .16, .1], "palm": [0, -.35, 1], "elbow": 10, "together": .9}})
    a, w = f.held()
    f.shaft(a, w, a[1] - 1, 62, 3)
    t = a + w * 62
    f.poly([t + [-3.4, 0], t + [-9, 9], t + [0, 38], t + [9, 9], t + [3.4, 0]])
    f.ribbon([t + [-5, -3], t + [5, -3]], [4, 4])
    c, n, r = f.at["skull"], f.at["neck01"], f.at["root"]
    f.fist_shape("L", 4.8)
    # the ring of the sundial: open, only its band is dark, with hour marks on its inner edge
    m, big, thin = c + [5, 4], 39, 33.5
    ring = np.linspace(0, 2 * np.pi, 160)
    f.ribbon([m + V([np.cos(t_), np.sin(t_)]) * (big + thin) / 2 for t_ in ring], [big - thin] * 2, soft=False)
    for i in range(12):
        d = V([np.cos(i * np.pi / 6), np.sin(i * np.pi / 6)])
        f.ribbon([m + d * thin, m + d * (thin - 4.5)], [2.6, 2.6], soft=False)
        if i % 3 == 0:
            f.ribbon([m + d * big, m + d * (big + 5)], [6, .2], soft=False)
    f.cap(1.6, .05)
    f.blob([c + [-4, 12], c + [10, 14], c + [20, 4], c + [22, -8], c + [22, -20], c + [30, -36], c + [21, -31], c + [20, -44], c + [12, -34], c + [8, -20]], sharp=(5, 7))
    f.bangs(.7)
    for s, o in (("R", [-1, 3]), ("L", [2, 3])):
        q = f.at["shoulder." + s] + o
        f.blob([q + [-9, 0], q + [0, 4.5], q + [9, 0], q + [8, -5], q + [-8, -5]])
    f.blob([r + [-11, 18], r + [12, 18], r + [18, -6], r + [27, -35], r + [18, -31], r + [12, -36], r + [6, -10], r + [0, -3], r + [-7, -10], r + [-13, -34], r + [-20, -30], r + [-17, -4]], sharp=(3, 5, 9))
    f.limb(["shoulder.R", "elbow.R", "hand.R"], [10, 9, 8.5])
    f.limb(["shoulder.L", "elbow.L", "hand.L"], [10, 9, 8.5])
    f.boots(1.0, .75)
    return f


def u15():
    f = Figure(98, CURVY, hips={"turn": -38, "side": -7}, chest={"turn": -4, "side": 10}, head={"turn": -52, "side": 8, "lean": 5}, high=.95, shift=14,
               feet={"R": {"x": -9, "z": 6, "turn": 12}, "L": {"x": 8, "z": -4, "turn": 16}},
               weapon={"at": [-30, -2, 12], "points": [-.10, 1, 0], "radius": 1.5},
               hands={"R": {"job": "shaft", "along": 2, "elbow": 30}, "L": {"job": "hip", "elbow": 118, "shift": [.5, .2, 0]}})
    a, w = f.held()
    end = a + w * 66
    f.ribbon([a - w * (a[1] - 1) / w[1], a - w * 20 + [1, 0], a + w * 10 + [-.6, 0], a + w * 40 + [.8, 0], end], [3.6, 3.4, 3.8, 3.6, 4.2])
    f.ribbon([end - w * 7, end + w * 7], [8, 8], soft=False)
    # a blade wider than she is tall
    e = end
    f.blob([e + [6, 6], e + [-10, 9], e + [-38, 2], e + [-62, -18], e + [-76, -46], e + [-56, -25], e + [-36, -13], e + [-14, -6], e + [4, -5]], sharp=(4,))
    f.ribbon([e + [3, 3], e + [12, 2], e + [13, -5]], [2.4, 2, 1.4])
    q = e + [13, -13]
    f.poly([q + [-4, 5], q + [0, 9], q + [4, 5], q + [5, -5], q + [2.5, -8], q + [-2.5, -8], q + [-5, -5]])
    c, n, r = f.at["skull"], f.at["neck01"], f.at["root"]
    f.cap(1.8, .05)
    # hat: wide brim that sags, a tall point with two kinks
    f.blob([c + [-35, 1], c + [-20, 9], c + [0, 13], c + [20, 9], c + [37, -3], c + [22, 2], c + [2, 4], c + [-18, 2]], sharp=(0, 4))
    f.blob([c + [-15, 9], c + [-10, 22], c + [-3, 34], c + [6, 42], c + [19, 41], c + [31, 33], c + [19, 34], c + [13, 29], c + [16, 20], c + [17, 8]], sharp=(0, 5, 9))
    f.lock(c + [9, -2], [5, -11], [-3, -11], [3, -9], wide=10)
    f.lock(c + [-10, -2], [-3, -9], [2, -9], [-3, -7], wide=5)
    f.hem(r + [-7, 14], r + [8, 14], r + [29, -26], r + [20, -21], r + [15, -31], r + [7, -19], r + [0, -27], r + [-8, -20], r + [-15, -30], r + [-18, -20], r + [-25, -24])
    f.blob([f.at["elbow.R"] + [0, 5], f.at["hand.R"] + [0, 4], f.at["hand.R"] + [5, -13], f.at["elbow.R"] + [3, -7]], sharp=(2,))
    f.limb(["shoulder.L", "elbow.L", "hand.L"], [8, 7.5, 8])
    f.boots(.92, .8, heel=2.4, point=2.5)
    return f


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
    h = f.at["fist.R"]
    f.ribbon([h + [7, -7], h + [-15, 15]], [2.4, 2.4], soft=False)
    f.disc(h + [-17, 17], 6.2)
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
               weapon={"at": [-26, 6, 12], "points": [-1, -.52, 0], "radius": 2.0},
               hands={"R": {"job": "shaft", "along": 10, "elbow": 40}, "L": {"job": "shaft", "along": -4, "elbow": 60}})
    a, w = f.held()
    w = w / np.linalg.norm(w)
    c, n, r = f.at["skull"], f.at["neck01"], f.at["root"]
    # the great horn: from his lips down to the ground and up again into a wide mouth
    end = a + w * 40
    f.ribbon([a - w * 17, a, a + w * 22, end, end + [-19, -4], end + [-32, 9], end + [-37, 27]], [3, 4.2, 5.6, 8, 12, 18, 27])
    f.ribbon([end + [-52, 26], end + [-23, 30]], [4.4, 4.4])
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
    f.lock(t + [0, -4], [9, -8], [1, -8], [5, -4], wide=5)
    f.lock(t + [6, 4], [9, -6], [4, -7], [7, -1], wide=4.5)
    # brows and a beard down to the knees
    f.cap(1)
    f.lock(c + [-12, 3], [-8, 3], [-6, -3], wide=5)
    f.blob([c + [-15, -6], c + [-20, -15], c + [-17, -28], c + [-14, -43], c + [-6, -32], c + [-2, -20], c + [3, -10]], sharp=(3,))
    f.hem(r + [-13, 14], r + [14, 14], r + [20, -14], r + [11, -9], r + [6, -15], r + [-2, -9], r + [-8, -15], r + [-13, -8], r + [-18, -12])
    f.limb(["shoulder.L", "elbow.L", "hand.L"], [9, 9, 9.5])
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
    f = Figure(118, ROUND, {"head": 1.62, "arm": .74, "hand": 1.55, "leg": .50, "leg_thick": 1.12, "trunk": .66, "trunk_thick": .92}, hips={"turn": -34}, chest={"turn": 2, "lean": 2}, head={"turn": -50, "lean": 16}, high=.93, shift=10,
               feet={"R": {"x": -21, "z": 6, "turn": 20}, "L": {"x": 21, "z": -5, "turn": 20}},
               hands={"R": {"job": "open", "at": [-52, 38, 14], "fingers": [-.55, .8, .1], "palm": [.75, .6, .3], "elbow": 25, "curl": [35, 40, 25]},
                      "L": {"job": "hip", "elbow": 105}})
    c, n, r = f.at["skull"], f.at["neck01"], f.at["root"]
    f.disc(c + [2, 1], 20.5, 19)
    # iron shod horns, wider than his shoulders: they are his shield
    for s in (-1, 1):
        f.ribbon([c + [s * 9 + 1, 10], c + [s * 27, 14], c + [s * 44, 21], c + [s * 53, 36], c + [s * 50, 53]], [15, 14, 11, 7.5, .3])
        f.ribbon([c + [s * 29, 6.5], c + [s * 27, 21]], [5, 5], soft=False)
    f.blob([c + [16, 2], c + [27, 0], c + [35, -7], c + [24, -9], c + [15, -6]], sharp=(2,))
    f.lock(c + [-4, 15], [-7, 7], [-7, 0], wide=9)
    f.blob([c + [-12, 3], c + [-22, -3], c + [-30, -8], c + [-31, -16], c + [-24, -21], c + [-8, -23]])  # muzzle
    f.lock(c + [-8, -18], [-3, -8], [-2, -7], wide=9)
    f.blob([r + [-24, 14], r + [-29, 24], r + [-24, 38], r + [-8, 45], r + [14, 40], r + [20, 14]])  # belly
    f.ribbon([r + [-24, 9], r + [0, 6], r + [21, 9]], [9, 10, 9])
    f.poly([r + [-14, 8], r + [8, 8], r + [6, -16], r + [-3, -21], r + [-12, -16]])
    f.limb([f.at["elbow.R"] + (f.at["hand.R"] - f.at["elbow.R"]) * .3, f.at["hand.R"]], [13, 12])
    f.ribbon([r + [18, 4], r + [30, -6], r + [36, -20], r + [44, -28]], [4.6, 3.6, 3, 2.8])
    f.lock(r + [43, -26], [6, -5], [4, -9], wide=8)
    f.boots(1.35, .45, 8)
    return f


def u19():
    f = Figure(110, OLD, {"leg": .66, "head": 1.62, "arm": .72, "trunk_thick": .76}, hips={"turn": -44}, chest={"turn": 2, "lean": 12}, head={"turn": -54, "lean": 0}, high=.95, shift=2,
               feet={"R": {"x": -12, "z": 5, "turn": 12}, "L": {"x": 11, "z": -4, "turn": 18}},
               hands={"R": {"job": "handle", "at": [-32, -4, 10], "way": [-1, .35, 0], "radius": 1.1, "elbow": 30},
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
    h = f.at["fist.R"]
    way = V([-1, .35]) / np.linalg.norm([1, .35])
    f.ribbon([h - way * 9, h + way * 36], [2.3, 2.3], soft=False)
    q = h + way * 36
    f.ribbon([q + [2, -5], q + [-2, 0], q + [-8, 5], q + [-7, 12]], [2.4, 3.6, 3, .3])
    # bald crown, tufts over the ears, long moustache, goggles
    f.lock(c + [12, 1], [9, 4], [7, 2], wide=8)
    f.lock(c + [12, -3], [8, -2], [6, -5], wide=7)
    f.lock(c + [-14, -1], [-6, 1], [-5, -3], wide=5)  # nose
    f.blob([c + [-14, -8], c + [-19, -17], c + [-26, -24], c + [-34, -26], c + [-26, -31], c + [-15, -29], c + [-5, -21], c + [2, -12]], sharp=(3,))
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
    # wings of a moth: two broad ones up, two small ones down, scalloped edge, an eye in each upper wing
    q = lambda x, y: b + V([x, y])
    f.blob([q(0, 0), q(14, 24), q(34, 45), q(58, 54), q(56, 43), q(59, 33), q(52, 25), q(49, 15), q(38, 9), q(24, 1)], sharp=(3, 5, 7))
    f.blob([q(2, 2), q(26, 1), q(41, -6), q(38, -14), q(38, -22), q(30, -25), q(24, -32), q(14, -20)], sharp=(2, 4, 6))
    f.disc(q(40, 30), 5.4, fill=0)
    q = lambda x, y: b + V([x, y])  # the far wing, seen past her head
    f.blob([q(-4, 10), q(-14, 34), q(-31, 55), q(-53, 66), q(-51, 55), q(-55, 47), q(-46, 41), q(-42, 32), q(-28, 27)], sharp=(3, 5, 7))
    f.disc(q(-39, 50), 4.8, fill=0)
    f._draw_skin()
    f.cap(2.4, .05)
    f.bangs(1.0)
    f.blob([c + [4, 16], c + [17, 12], c + [21, -3], c + [26, -14], c + [15, -16], c + [4, -12]], sharp=(3,))
    for x, bend in ((-2, -.7), (5, 1)):  # feathered feelers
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
    f = Figure(102, SOLID, {"arm": .72}, hips={"turn": -34, "lean": -4}, chest={"turn": 6, "lean": -12, "side": 8}, head={"turn": -60, "lean": 6}, high=.90, shift=-8,
               feet={"R": {"x": -21, "z": 6, "turn": 22}, "L": {"x": 18, "z": -5, "turn": 20}},
               weapon={"at": [27, 20, 8], "points": [.30, 1, 0], "radius": 1.6},
               hands={"R": {"job": "shaft", "along": -13, "elbow": 70, "near": .1}, "L": {"job": "shaft", "along": 3, "elbow": 70, "near": .1}})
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
    f.boots(1.2, .6, 6)
    return f


def u22():
    f = Figure(97, YOUTH, hips={"turn": -58}, chest={"turn": -4, "lean": 0, "side": 5}, head={"turn": -72}, high=.90, shift=14,
               feet={"R": {"x": -11, "z": 4, "turn": 12}, "L": {"x": 18, "z": -4, "turn": 25}},
               hands={"R": {"job": "handle", "at": [-41, 4, 3], "way": [0, 1, 0], "radius": 1.6, "elbow": 40},
                      "L": {"job": "string", "at": [8, 5, 15], "way": [0, 1, 0], "elbow": 85}})
    h, s = f.at["fist.R"], f.at["fist.L"]
    # a bow taller than he is, drawn to the cheek, with a spear for an arrow
    mid = h + [-1, 0]
    f.ribbon([mid + [32, 82], mid + [23, 78], mid + [14, 56], mid + [2, 24], mid, mid + [2, -16], mid + [9, -27], mid + [15, -36], mid + [22, -39]], [2.4, 4, 5.4, 5.8, 5.4, 5.8, 5.4, 4, 2.4])
    f.ribbon([mid + [26, 79], s, mid + [17, -37]], [1.1, 1.1, 1.1], soft=False)
    way = (mid + [0, 3] - s) / np.linalg.norm(mid + [0, 3] - s)
    side = V([-way[1], way[0]])
    tip = mid + [0, 3] + way * 20
    f.ribbon([s, tip], [2, 2], soft=False)
    f.poly([tip - way * 3 - side * 6, tip + way * 17, tip - way * 3 + side * 6, tip])
    c, n, r = f.at["skull"], f.at["neck01"], f.at["root"]
    f.cap(1.8)
    # fur cap with ear flaps, short jacket, three more of those spears on his back
    f.blob([c + [-18, 7], c + [-15, 18], c + [0, 23], c + [15, 18], c + [19, 6], c + [0, 9]], sharp=(0, 4))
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
