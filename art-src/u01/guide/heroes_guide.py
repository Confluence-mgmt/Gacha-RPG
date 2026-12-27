"""Size guides for the battle stills of the first ten: blocks of color drawn by script, as tank_guide.py does for u07.

They say only how tall and broad each hero is, how large the head is, and where hands and weapon are: 256 x 256, soles on row 232,
rows by figure.json (ruling R77), all facing left. Rough on purpose. The plans with a b are the
second round, after the blind judge, c, d and u04b came later.

python3 art-src/u01/guide/heroes_guide.py <new folder>      writes u02.png, u03.png and so on, 2048 x 2048
"""
import sys
from pathlib import Path

import cv2
import numpy as np

K, GROUND, LINE = 8, 232, (34, 30, 34)
SCREENS = {"blue": (0, 71, 255), "green": (0, 177, 64), "yellow": (255, 224, 0), "magenta": (255, 0, 255)}
SKIN, GOLD, STEEL, BLACK, WOOD = (240, 196, 160), (222, 170, 74), (150, 150, 162), (54, 50, 58), (104, 78, 62)


class Plan:
    def __init__(self, screen):
        self.img = np.zeros((256 * K, 256 * K, 3), np.uint8)
        self.img[:] = SCREENS[screen]

    def shape(self, points, color, rim=1.5):
        p = np.int32([[(x * K, y * K) for x, y in points]])
        cv2.fillPoly(self.img, p, color)
        cv2.polylines(self.img, p, True, LINE, int(rim * K))

    def ball(self, x, y, a, b, color):
        for c, t in ((color, -1), (LINE, int(1.5 * K))): cv2.ellipse(self.img, (int(x * K), int(y * K)), (int(a * K), int(b * K)), 0, 0, 360, c, t)

    def bar(self, a, b, wide, color):
        p = [tuple(int(v * K) for v in q) for q in (a, b)]
        cv2.line(self.img, *p, LINE, int((wide + 3) * K))
        cv2.line(self.img, *p, color, int(wide * K))

    def body(self, top, head, half, legs, boots, coat, front, wide=9, spread=11):
        """Legs, trunk and neck. half: half the width of the shoulders."""
        chin = top + head
        belt = chin + int((GROUND - chin) * .42)
        for x in (128 - spread, 128 + spread):
            self.bar((128 + (x - 128) * .6, belt + 6), (x, GROUND - 10), wide, legs)
            self.shape([(x - wide * .7, GROUND - 16), (x + wide * .7, GROUND - 16), (x + wide * .7, GROUND), (x - wide * 1.2, GROUND)], boots)
        self.shape([(128 - half, chin + 1), (128 + half, chin + 1), (128 + half * .7, belt + 4), (128 - half * .7, belt + 4)], coat)
        self.shape([(128 - half * .45, chin), (128 + half * .3, chin), (128 + half * .25, belt + 3), (128 - half * .4, belt + 3)], front)

    def head(self, top, head, hair, skin=SKIN, x=124):
        self.ball(x, top + head / 2, head * .53, head / 2, hair)
        self.shape([(x - head * .42, top + head * .4), (x + head * .16, top + head * .3), (x + head * .2, top + head * .82), (x - head * .12, top + head * .99), (x - head * .36, top + head * .84)], skin)

    def arm(self, shoulder, elbow, hand, wide, sleeve, glove=SKIN):
        self.bar(shoulder, elbow, wide, sleeve)
        self.bar(elbow, hand, wide - 1, sleeve)
        self.ball(*hand, 4.5, 4.5, glove)

    def picture(self): return cv2.resize(self.img[K // 2::K, K // 2::K], (2048, 2048), interpolation=cv2.INTER_NEAREST)[..., ::-1]


def u02():
    p = Plan("green")
    violet, pale, inner = (96, 64, 150), (164, 132, 222), (128, 146, 204)
    p.shape([(108, 164), (150, 164), (186, 214), (166, 208), (158, 226), (134, 214), (106, 224), (98, 200)], inner)
    p.shape([(140, 166), (152, 166), (188, 214), (170, 212)], violet)
    p.body(128, 38, 17, (52, 46, 80), (44, 40, 66), violet, (74, 50, 118))
    p.shape([(114, 190), (142, 190), (148, 210), (110, 210)], violet)
    p.ball(128, 147, 22, 19, violet)
    p.head(131, 35, pale)
    p.bar((78, 92), (78, 230), 4, WOOD); p.bar((78, 92), (66, 82), 4, WOOD); p.bar((66, 82), (52, 88), 4, WOOD)
    p.shape([(42, 96), (62, 96), (66, 112), (60, 126), (44, 126), (38, 112)], (150, 214, 244))
    p.shape([(42, 90), (62, 90), (62, 97), (42, 97)], GOLD); p.shape([(44, 124), (60, 124), (58, 131), (46, 131)], GOLD)
    p.arm((114, 172), (98, 182), (80, 172), 9, violet); p.arm((144, 172), (152, 188), (156, 202), 8, violet)
    return p


def u03():
    p = Plan("blue")
    red = (176, 28, 40)
    p.shape([(110, 186), (146, 186), (182, 212), (166, 212), (158, 226), (140, 212), (120, 222), (104, 212)], red)
    p.shape([(112, 176), (146, 176), (176, 206), (150, 204)], BLACK)
    p.body(128, 38, 18, (66, 62, 70), (44, 42, 48), BLACK, (92, 30, 38), spread=16)
    p.bar((112, 200), (150, 186), 4, (120, 40, 44))
    p.shape([(150, 180), (234, 192), (248, 210), (224, 224), (152, 206)], (48, 44, 54)); p.shape([(152, 198), (226, 216), (224, 224), (152, 206)], red)
    p.shape([(144, 172), (150, 172), (156, 214), (150, 214)], STEEL)
    p.shape([(126, 134), (150, 140), (170, 160), (150, 158), (146, 172), (132, 164)], BLACK)
    p.head(128, 38, BLACK)
    p.shape([(106, 166), (124, 164), (122, 182), (104, 182)], STEEL)
    p.arm((114, 176), (106, 190), (122, 196), 9, BLACK, BLACK); p.arm((144, 174), (148, 182), (138, 190), 9, BLACK, BLACK)
    return p


def u04():
    p = Plan("blue")
    tan, red, orange, bronze = (214, 146, 96), (188, 52, 36), (206, 76, 36), (184, 130, 62)
    p.bar((146, 200), (180, 206), 5, orange); p.bar((180, 206), (196, 184), 5, orange); p.ball(197, 180, 6, 8, red)
    p.shape([(100, 186), (156, 186), (172, 214), (150, 206), (138, 218), (118, 206), (92, 214)], red)
    p.body(107, 42, 30, (70, 64, 66), bronze, tan, red, wide=14, spread=20)
    p.shape([(100, 186), (156, 186), (156, 194), (100, 194)], GOLD)
    p.bar((66, 180), (196, 98), 6, BLACK)
    p.shape([(172, 84), (206, 62), (236, 108), (202, 130)], (92, 80, 78)); p.shape([(172, 84), (206, 62), (212, 71), (178, 93)], bronze); p.shape([(196, 121), (230, 99), (236, 108), (202, 130)], bronze)
    p.ball(100, 160, 13, 11, bronze); p.ball(128, 131, 28, 24, red)
    p.head(107, 42, red, tan, 122)
    p.shape([(108, 114), (110, 106), (119, 109)], orange); p.shape([(136, 109), (146, 106), (147, 115)], orange)
    p.arm((100, 164), (84, 186), (78, 172), 14, tan, tan); p.arm((156, 160), (174, 146), (166, 118), 14, tan, tan)
    return p


def u05():
    p = Plan("green")
    navy, white, blond = (52, 74, 146), (238, 230, 220), (232, 192, 108)
    p.shape([(112, 164), (148, 164), (178, 220), (104, 226)], navy)
    p.shape([(134, 138), (148, 144), (156, 190), (146, 200), (138, 180)], blond)
    p.body(128, 38, 16, white, (120, 96, 78), navy, white)
    p.shape([(114, 188), (140, 188), (148, 222), (104, 222)], white); p.shape([(112, 186), (142, 186), (142, 191), (112, 191)], GOLD)
    p.head(128, 38, blond)
    p.bar((170, 108), (170, 230), 4, WOOD)
    p.shape([(170, 66), (180, 82), (170, 102), (160, 82)], (255, 244, 190))
    p.shape([(166, 106), (138, 74), (140, 96), (152, 110)], GOLD); p.shape([(174, 106), (202, 74), (200, 96), (188, 110)], GOLD)
    p.arm((144, 172), (156, 186), (168, 174), 9, navy); p.arm((114, 172), (102, 184), (86, 180), 9, navy)
    return p


def u08():
    p = Plan("blue")
    red, disc = (178, 36, 38), (92, 52, 48)
    p.shape([(114, 188), (144, 188), (172, 222), (156, 218), (142, 224), (124, 212), (104, 222)], red)
    p.body(128, 38, 19, BLACK, (44, 42, 48), red, SKIN, spread=13)
    p.shape([(114, 192), (142, 192), (142, 198), (114, 198)], BLACK)
    chain = [(74, 174), (52, 184), (50, 206), (78, 216), (130, 206), (174, 214), (200, 196), (202, 164), (186, 138), (166, 128)]
    for a, b in zip(chain, chain[1:]): p.bar(a, b, 2, STEEL)
    for x, y in ((50, 194), (80, 215), (174, 212), (202, 180), (190, 142)): p.ball(x, y, 11, 11, disc); p.bar((x, y - 5), (x, y + 5), 1, (244, 120, 40))
    p.head(128, 38, BLACK)
    p.arm((112, 172), (96, 184), (76, 172), 9, red, BLACK); p.arm((146, 172), (162, 160), (164, 132), 9, red, BLACK)
    return p


def u10():
    p = Plan("magenta")
    teal, fur, coat, ice = (40, 142, 142), (226, 216, 204), (66, 76, 104), (150, 200, 226)
    p.shape([(112, 172), (154, 172), (184, 214), (166, 212), (150, 222), (136, 206)], coat)
    p.body(122, 38, 24, (72, 66, 72), (52, 50, 56), SKIN, (62, 58, 66), wide=12, spread=20)
    p.shape([(100, 170), (112, 158), (150, 158), (158, 172), (140, 178), (112, 178)], fur)
    p.head(122, 38, teal); p.shape([(134, 126), (152, 124), (146, 134), (156, 138), (142, 144)], teal)
    p.bar((206, 134), (62, 204), 5, STEEL)
    p.shape([(76, 188), (66, 208), (44, 226), (14, 224), (30, 210), (42, 194), (60, 184)], ice)
    p.arm((148, 172), (170, 178), (166, 154), 12, SKIN); p.arm((106, 174), (92, 178), (104, 184), 12, SKIN)
    return p


def u14():
    p = Plan("green")
    white, navy, pale = (236, 232, 226), (46, 62, 126), (222, 212, 190)
    cv2.circle(p.img, (134 * K, 150 * K), 46 * K, LINE, 11 * K); cv2.circle(p.img, (134 * K, 150 * K), 46 * K, GOLD, 8 * K)
    p.shape([(112, 176), (148, 176), (168, 224), (142, 216), (106, 224)], white)
    p.shape([(138, 134), (152, 146), (160, 180), (146, 172)], pale)
    p.body(122, 38, 22, navy, (40, 44, 70), white, navy, wide=10, spread=12)
    p.head(122, 38, pale)
    p.bar((196, 80), (196, 230), 4, GOLD); p.shape([(196, 34), (205, 64), (212, 76), (198, 86), (194, 86), (180, 76), (187, 64)], GOLD)
    for x in (100, 144): p.shape([(x, 163), (x + 14, 161), (x + 14, 173), (x, 174)], GOLD)
    p.arm((150, 170), (174, 186), (194, 172), 10, white, white); p.arm((106, 170), (88, 168), (66, 158), 10, white, white)
    return p


def u15():
    p = Plan("yellow")
    violet, light, black, hair = (132, 66, 176), (176, 116, 216), (72, 60, 92), (58, 62, 84)
    p.shape([(114, 186), (142, 186), (170, 222), (150, 216), (134, 228), (116, 214), (98, 224)], violet)
    p.shape([(132, 140), (150, 148), (156, 194), (140, 190)], hair)
    p.body(128, 38, 16, SKIN, (62, 54, 76), black, violet)
    p.shape([(114, 186), (142, 186), (152, 208), (112, 204)], black)
    p.head(128, 38, hair)
    p.shape([(92, 146), (110, 134), (114, 122), (128, 104), (150, 108), (142, 116), (144, 132), (166, 142), (140, 142), (116, 142)], black); p.shape([(110, 134), (144, 131), (144, 137), (110, 141)], light)
    p.bar((80, 90), (80, 230), 4, WOOD)
    p.shape([(80, 80), (112, 74), (58, 72), (28, 96), (18, 132), (38, 108), (58, 94), (80, 94)], (190, 186, 208))
    p.bar((82, 96), (92, 98), 2, BLACK); p.shape([(86, 100), (98, 100), (99, 120), (85, 120)], (236, 92, 210))
    p.arm((114, 172), (98, 184), (82, 176), 8, black); p.arm((142, 172), (152, 186), (160, 176), 8, black)
    return p


def sag(p, a, b, low, wide=4):
    """A heavy chain between two points, its middle low rows under the straight line. Gives its points."""
    pts = [(a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t + 4 * low * t * (1 - t)) for t in np.linspace(0, 1, 13)]
    for one, two in zip(pts, pts[1:]): p.bar(one, two, wide - 2, STEEL)
    for q in pts: p.ball(*q, wide * .75, wide * .6, STEEL)
    return pts


def seal(p, x, y):
    p.ball(x, y, 10, 10, (92, 52, 48))
    for dx, h in ((-4, 2), (0, 4), (4, 2)): p.bar((x + dx, y - h), (x + dx, y + h), 1, (244, 120, 40))


def grown(p, legs, boots):
    """Legs, boots, neck of a grown woman: the head is a third of her, not more, long legs, block boots."""
    for x in (114, 141):
        p.bar((120 if x < 128 else 135, 190), (x, 214), 11, legs)
        p.shape([(x - 7, 208), (x + 7, 208), (x + 8, 232), (x - 13, 232), (x - 12, 225), (x - 6, 221)], boots)


def u05b():
    p = Plan("green")
    navy, white, blond = (52, 74, 146), (238, 230, 220), (232, 192, 108)
    p.shape([(108, 170), (150, 170), (172, 226), (150, 224), (98, 226)], navy)
    p.shape([(134, 140), (150, 148), (160, 190), (150, 206), (140, 180)], blond)
    grown(p, white, (120, 96, 78))
    p.shape([(116, 192), (141, 192), (152, 222), (104, 222)], white)
    p.shape([(112, 168), (146, 168), (140, 180), (138, 188), (142, 196), (115, 196), (119, 188), (117, 180)], white)
    p.shape([(108, 166), (150, 166), (152, 182), (141, 179), (117, 179), (106, 182)], navy)
    p.shape([(117, 186), (140, 186), (141, 191), (116, 191)], GOLD)
    p.bar((128, 160), (128, 166), 8, SKIN)
    p.head(128, 33, blond)
    p.bar((162, 108), (162, 230), 4, WOOD)
    p.shape([(158, 106), (132, 72), (134, 94), (145, 108)], GOLD); p.shape([(166, 106), (192, 72), (190, 94), (179, 108)], GOLD)
    p.shape([(152, 98), (172, 98), (168, 112), (156, 112)], GOLD); p.shape([(162, 70), (171, 86), (166, 102), (158, 102), (153, 86)], (255, 244, 190))
    p.arm((145, 172), (154, 188), (162, 178), 9, navy); p.arm((112, 172), (102, 188), (88, 184), 9, navy)
    p.ball(162, 178, 6, 6, SKIN)
    return p


def u15b():
    p = Plan("yellow")
    violet, light, black, hair = (132, 66, 176), (176, 116, 216), (72, 60, 92), (58, 62, 84)
    p.shape([(112, 186), (144, 186), (176, 222), (154, 218), (136, 228), (116, 216), (94, 224)], violet)
    p.shape([(132, 140), (150, 148), (160, 200), (142, 194)], hair)
    grown(p, black, (62, 54, 76))
    p.shape([(116, 188), (141, 188), (156, 218), (134, 212), (106, 220)], black)
    p.shape([(110, 167), (147, 167), (141, 180), (138, 187), (144, 196), (114, 196), (119, 187), (116, 180)], black)
    p.shape([(120, 180), (137, 180), (138, 190), (118, 190)], violet)
    p.bar((128, 160), (128, 167), 8, black)
    p.head(128, 33, hair)
    p.shape([(88, 143), (108, 133), (113, 120), (126, 98), (152, 102), (142, 112), (144, 131), (168, 139), (140, 142), (114, 143)], black); p.shape([(108, 133), (144, 130), (144, 136), (108, 139)], light)
    p.bar((84, 74), (84, 230), 5, WOOD)
    p.shape([(92, 76), (92, 90), (72, 90), (50, 98), (32, 116), (18, 142), (22, 110), (38, 84), (62, 74)], (190, 186, 208)); p.shape([(72, 90), (50, 98), (32, 116), (18, 142), (26, 112), (44, 92), (66, 84)], (232, 230, 244))
    p.shape([(77, 72), (92, 72), (92, 94), (77, 94)], STEEL)
    p.bar((92, 96), (100, 96), 2, BLACK); p.shape([(95, 98), (107, 98), (108, 118), (94, 118)], (236, 92, 210))
    p.arm((112, 172), (100, 188), (85, 180), 9, black); p.arm((146, 172), (163, 184), (148, 196), 9, black)
    p.ball(85, 180, 6, 6, SKIN); p.ball(148, 196, 6, 6, SKIN)
    return p


def u01b():
    p = Plan("blue")
    red, coat, clay, steel = (214, 62, 32), (240, 230, 212), (196, 168, 130), (206, 212, 228)
    p.shape([(110, 176), (148, 176), (180, 222), (162, 226), (150, 212), (108, 212), (98, 222), (90, 214)], (160, 28, 36))
    p.shape([(140, 176), (150, 174), (184, 222), (166, 226)], coat); p.shape([(108, 176), (116, 176), (108, 222), (90, 216)], coat)
    p.body(129, 38, 20, (66, 58, 60), (52, 46, 50), coat, (176, 34, 40), wide=12, spread=14)
    for x in (112, 140): p.shape([(x - 12, 226), (x + 1, 226), (x + 1, 232), (x - 15, 232)], GOLD)
    p.shape([(140, 164), (156, 168), (156, 180), (142, 178)], GOLD)
    p.head(129, 38, red); p.ball(146, 154, 8, 11, red)
    # One great sword, upright in the front hand: pommel, grip, guard, clay shell, bare steel.
    p.bar((96, 204), (89, 178), 5, BLACK); p.ball(97, 207, 5, 5, GOLD)
    p.shape([(56, 88), (68, 72), (82, 84), (86, 110), (64, 114)], steel)
    p.shape([(63, 108), (72, 116), (76, 106), (86, 104), (101, 168), (78, 174)], clay)
    p.shape([(67, 124), (90, 118), (92, 125), (69, 131)], GOLD); p.shape([(74, 154), (97, 148), (99, 155), (76, 161)], GOLD)
    p.shape([(68, 176), (106, 166), (108, 173), (70, 183)], GOLD)
    p.arm((112, 174), (108, 194), (93, 191), 11, coat); p.arm((148, 176), (164, 188), (152, 200), 11, coat)
    p.ball(93, 191, 6.5, 6.5, SKIN); p.ball(152, 200, 6, 6, SKIN)
    return p


def u08b():
    p = Plan("blue")
    red = (178, 36, 38)
    p.shape([(112, 188), (146, 188), (176, 220), (158, 218), (142, 226), (124, 212), (102, 222)], red)
    p.body(128, 38, 21, BLACK, (44, 42, 48), red, SKIN, wide=11, spread=14)
    p.shape([(114, 192), (143, 192), (143, 199), (114, 199)], BLACK)
    p.head(128, 38, BLACK)
    one = sag(p, (82, 184), (170, 160), 42)
    for i in (3, 6, 9): seal(p, one[i][0], one[i][1] + 5)
    for x, y, to in ((78, 186, 216), (174, 160, 200)): sag(p, (x, y), (x + (-6 if x < 128 else 6), to), 0); seal(p, x + (-6 if x < 128 else 6), to + 4)
    p.arm((110, 172), (98, 190), (82, 180), 12, red, BLACK); p.arm((148, 172), (166, 178), (168, 156), 12, red, BLACK)
    for x, y in ((82, 180), (168, 156)):
        p.ball(x, y, 7, 7, SKIN)
        p.bar((x - 6, y + 5), (x + 6, y + 5), 2, STEEL); p.bar((x - 6, y + 9), (x + 6, y + 9), 2, STEEL)
    return p


def u08c():
    """The model drew u08b 8 rows higher than planned, so this one is 8 rows lower. The chain is thicker."""
    p = Plan("blue")
    red = (178, 36, 38)
    p.shape([(112, 188), (146, 188), (176, 220), (158, 218), (142, 226), (124, 212), (102, 222)], red)
    p.body(136, 36, 21, BLACK, (44, 42, 48), red, SKIN, wide=11, spread=14)
    p.shape([(114, 192), (143, 192), (143, 199), (114, 199)], BLACK)
    p.head(136, 36, BLACK)
    one = sag(p, (82, 188), (170, 166), 38, 6)
    for i in (3, 6, 9): seal(p, one[i][0], one[i][1] + 5)
    for x, y, to in ((78, 190, 216), (174, 166, 202)): sag(p, (x, y), (x + (-6 if x < 128 else 6), to), 0, 6); seal(p, x + (-6 if x < 128 else 6), to + 4)
    p.arm((110, 178), (98, 193), (82, 184), 12, red, BLACK); p.arm((148, 178), (166, 184), (168, 162), 12, red, BLACK)
    for x, y in ((82, 184), (168, 162)):
        p.ball(x, y, 7, 7, SKIN)
        p.bar((x - 6, y + 5), (x + 6, y + 5), 2, STEEL); p.bar((x - 6, y + 9), (x + 6, y + 9), 2, STEEL)
    return p


def gauntlet(p, x, y, w, h):
    """A huge fist to the left: stone block with bronze bands, four fingers, lava cracks."""
    stone, bronze, lava = (92, 82, 82), (184, 130, 62), (244, 120, 40)
    p.shape([(x - w / 2, y - h / 2 + 3), (x - w / 2 + 5, y - h / 2), (x + w / 2, y - h / 2 + 2), (x + w / 2, y + h / 2 - 2), (x - w / 2 + 5, y + h / 2), (x - w / 2, y + h / 2 - 3)], stone)
    for i in range(1, 4): p.bar((x - w / 2, y - h / 2 + i * h / 4), (x - w / 2 + w * .28, y - h / 2 + i * h / 4), 1, LINE)
    for f in (.08, .36): p.shape([(x + w * f, y - h / 2 - 2), (x + w * f + 5, y - h / 2 - 2), (x + w * f + 5, y + h / 2 + 2), (x + w * f, y + h / 2 + 2)], bronze)
    for one, two in (((-.18, -.3), (-.05, 0)), ((-.05, 0), (-.16, .3)), ((.24, -.25), (.3, .2))): p.bar((x + w * one[0], y + h * one[1]), (x + w * two[0], y + h * two[1]), 1, lava)


def u04b():
    p = Plan("blue")
    tan, red, orange, bronze = (214, 146, 96), (188, 52, 36), (206, 76, 36), (184, 130, 62)
    p.bar((150, 200), (186, 210), 5, orange); p.bar((186, 210), (206, 190), 5, orange); p.ball(207, 186, 6, 8, red)
    p.shape([(100, 186), (158, 186), (180, 214), (154, 206), (138, 218), (118, 206), (88, 212)], red)
    p.body(107, 42, 30, (70, 64, 66), bronze, tan, red, wide=14, spread=27)
    p.shape([(100, 186), (156, 186), (156, 194), (100, 194)], GOLD)
    p.arm((154, 164), (188, 172), (186, 152), 15, tan, tan)
    p.ball(154, 160, 13, 11, bronze); p.ball(128, 131, 28, 24, red)
    p.head(107, 42, red, tan, 122)
    p.shape([(108, 114), (110, 106), (119, 109)], orange); p.shape([(136, 109), (146, 106), (147, 115)], orange)
    gauntlet(p, 186, 139, 46, 42)
    p.arm((104, 168), (90, 172), (80, 172), 15, tan, tan); p.ball(102, 163, 13, 11, bronze)
    gauntlet(p, 54, 172, 50, 42)
    return p


def u08d():
    """The morning star: handle in the rear fist, chain through the front fist, the ball on the ground at the left."""
    p = Plan("blue")
    red = (178, 36, 38)
    p.shape([(112, 192), (146, 192), (176, 220), (158, 218), (142, 226), (124, 214), (102, 222)], red)
    p.body(136, 36, 21, BLACK, (44, 42, 48), red, SKIN, wide=11, spread=14)
    p.shape([(114, 196), (143, 196), (143, 202), (114, 202)], BLACK)
    p.head(136, 36, BLACK)
    x, y, r = 48, 210, 17
    for a in range(0, 360, 45):
        t = np.radians(a + 22); p.shape([(x + np.cos(t - .22) * r, y + np.sin(t - .22) * r), (x + np.cos(t) * (r + 8), min(232, y + np.sin(t) * (r + 8))), (x + np.cos(t + .22) * r, y + np.sin(t + .22) * r)], STEEL)
    p.ball(x, y, r, r, (66, 62, 74))
    for dx, h in ((-7, 4), (0, 8), (7, 4)): p.bar((x + dx, y - h), (x + dx, y + h), 2, (255, 140, 40))
    sag(p, (86, 182), (54, 190), 5, 6)
    sag(p, (86, 184), (178, 172), 32, 6)
    p.bar((178, 170), (172, 138), 5, BLACK); p.ball(171, 135, 4, 4, GOLD); p.ball(178, 171, 4, 4, GOLD)
    p.arm((110, 178), (100, 193), (86, 183), 12, red, BLACK); p.arm((148, 178), (168, 184), (175, 158), 12, red, BLACK)
    for hx, hy in ((86, 183), (175, 156)): p.ball(hx, hy, 7, 7, SKIN)
    return p


if __name__ == "__main__":
    out = Path(sys.argv[1])
    out.mkdir(parents=True)
    for make in (u02, u03, u04, u05, u08, u10, u14, u15, u05b, u15b, u01b, u08b, u08c, u04b, u08d): cv2.imwrite(str(out / f"{make.__name__}.png"), make().picture())
