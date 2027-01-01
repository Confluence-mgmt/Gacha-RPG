"""Size guides for the four bodies of world 1: blocks of color drawn by script, as art-src/u01/guide/heroes_guide.py does for the heroes.

They say only how tall and broad each one is, how large the head is, and where hands and weapon are: 256 x 256, soles on row 232 (R75).
Rough on purpose. All face RIGHT, to the heroes.

python3 art-src/worlds/guide.py <new folder>      writes hound.png, shield.png, mage.png, knight.png, 2048 x 2048
"""
import sys
from pathlib import Path

import cv2
import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "u01/guide"))
from heroes_guide import BLACK, GOLD, GROUND, STEEL, K, Plan  # noqa: E402

RED, DARK, SOOT, EMBER, CLOTH, FAR = (168, 30, 40), (104, 22, 34), (70, 60, 72), (255, 150, 40), (92, 70, 96), (50, 44, 54)
GLOVE = (112, 100, 118)  # lighter than the grip in it
# From the highest pixel of the body to the lowest, weapon and crest not counted. A usual hero has 104.
ROWS = {"hound": 78, "shield": 108, "mage": 104, "knight": 122}
HOVERS = {"mage": 12}  # so many rows of air under the lowest rag of the robe


class Foe(Plan):
    """Drawn facing left, as the tools beside it do, then turned to the right."""

    def picture(self): return super().picture()[:, ::-1]


class Right(Foe):
    """The same in coordinates that face right already, with parts that a seller can copy: he copies the form of every block (README.md), so a hand is a fist and a limb has one outline."""

    down = 0  # so many rows lower than on the ground line: for a sheet with one pose above another

    def shape(self, points, color, rim=1.5): super().shape([(255 - x, y + self.down) for x, y in points], color, rim)

    def ball(self, x, y, a, b, color): super().ball(255 - x, y + self.down, a, b, color)

    def put(self, points, at, turn, color, rim=1.5):
        """A form around (0, 0), turned clockwise and carried to its place."""
        c, s = np.cos(np.radians(turn)), np.sin(np.radians(turn))
        self.shape([(at[0] + x * c - y * s, at[1] + x * s + y * c) for x, y in points], color, rim)

    def limb(self, joints, wide, color):
        """One outline along the joints, as wide as said at each of them."""
        at = np.array(joints, float)
        way = np.gradient(at, axis=0)
        side = np.stack([-way[:, 1], way[:, 0]], 1) / np.linalg.norm(way, axis=1)[:, None] * np.array(wide)[:, None] / 2
        self.shape([*map(tuple, at + side), *map(tuple, (at - side)[::-1])], color)

    def arm(self, shoulder, elbow, wrist, color, wide=15, plate=None, edge=False):
        """Thick above, round at the elbow, narrow at the wrist, with a cuff."""
        mid = lambda a, b, t: (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)
        self.limb([shoulder, mid(shoulder, elbow, .6), elbow, mid(elbow, wrist, .45), wrist], [wide, wide * 1.05, wide * .95, wide * .9, wide * .55], color)
        turn = np.degrees(np.arctan2(wrist[1] - elbow[1], wrist[0] - elbow[0]))
        self.put([(-6, -4), (2, -7), (2, 7), (-6, 4)], wrist, turn, color)
        if plate:
            self.put([(-13, 9), (-14, -4), (-7, -13), (7, -13), (14, -3), (13, 10), (0, 6)], shoulder, plate[0], plate[1])
            if edge: self.put([(-12, 7.5), (0, 4.5), (12, 8.5), (12, 5.5), (0, 1.5), (-12, 4.5)], shoulder, plate[0], EMBER, 0)

    def leg(self, hip, knee, ankle, color, wide=21, turn=0):
        """Thigh, knee, a curved calf, a narrow ankle, a boot with heel and toe."""
        mid = lambda a, b, t: (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)
        self.limb([hip, mid(hip, knee, .5), knee, mid(knee, ankle, .4), ankle], [wide, wide * .95, wide * .72, wide * .76, wide * .5], color)
        self.put([(-7, -5), (6, -5), (9, 1), (20, 4), (21, 9), (-9, 9), (-10, 3)], ankle, turn, color)

    def fist(self, at, turn, color=GLOVE, size=1):
        """Closed around a grip that runs along `turn`: four fingers lie across it, the thumb on top."""
        put = lambda points, color, rim=1.5: self.put([(x * size, y * size) for x, y in points], at, turn, color, rim)
        put([(-10, -4), (-7, -9), (6, -10), (10, -6), (10, 5), (6, 9), (-7, 9), (-10, 5)], color)
        for x in (-5, 0, 5): put([(x, -4), (x + 1, -4), (x + 1, 7), (x, 7)], BLACK, 0)
        put([(-7, -8), (5, -9), (8, -6), (4, -4), (-6, -4)], color)

    def sword(self, at, turn, fists=(-1, 1)):
        """`at` is the middle of the grip, the blade points along `turn`. The blade is that of knight(), which the accepted still has: as long and wide in cells (README.md says how it is measured). No pose makes it shorter."""
        self.put([(15, -8.5), (92, -8.5), (106, 0), (92, 8.5), (15, 8.5)], at, turn, STEEL, 2)
        self.put([(-22, -3), (14, -3), (14, 3), (-22, 3)], at, turn, BLACK)
        self.put([(12, -13), (17, -13), (17, 13), (12, 13)], at, turn, GOLD)
        self.put([(-28, -3), (-25, -5), (-21, -3), (-21, 3), (-25, 5), (-28, 3)], at, turn, GOLD)
        for one in fists: self.fist(self.on(at, turn, one * 10 - 5), turn)

    def on(self, at, turn, far): return at[0] + far * np.cos(np.radians(turn)), at[1] + far * np.sin(np.radians(turn))

    def helmet(self, at, turn, slit=EMBER):
        """The knight's: `at` is the middle of the neck. Shell, visor plate with its hinge, slit, crest swept back."""
        self.put([(-9, -5), (9, -5), (12, 8), (-11, 8)], at, turn, SOOT)
        self.put([(-21, -8), (-21, -24), (-14, -33), (-2, -37), (9, -34), (15, -26), (18, -20), (21, -19), (22, -9), (15, 1), (3, 2), (-9, -1), (-17, -4)], at, turn, RED)
        self.put([(-12, -23), (-7, -25), (-3, -21), (21, -15), (22, -9), (15, 1), (-4, 1), (-6, -10), (-12, -16)], at, turn, RED)
        self.put([(-2, -22), (21, -19), (21, -14), (-2, -17)], at, turn, slit)
        self.put([(-36, -16), (-17, -38), (1, -41), (12, -34), (9, -32), (-3, -34), (-13, -31), (-22, -22)], at, turn, BLACK)

    def cuirass(self, neck, hips):
        """Chest, belt and a skirt of plates between neck and hips, turned with them."""
        turn = np.degrees(np.arctan2(hips[1] - neck[1], hips[0] - neck[0])) - 90
        far = float(np.hypot(hips[0] - neck[0], hips[1] - neck[1]))
        self.put([(-28, 4), (-10, 0), (12, 0), (28, 5), (27, 20), (19, far - 12), (-18, far - 12), (-26, 20)], neck, turn, RED)
        self.put([(-19, far - 12), (20, far - 12), (27, far + 10), (12, far + 14), (0, far + 11), (-12, far + 14), (-26, far + 9)], neck, turn, RED)
        self.put([(-20, far - 14), (21, far - 14), (21, far - 8), (-20, far - 8)], neck, turn, SOOT)


def hound():
    p = Foe("green")
    top = GROUND - ROWS["hound"]
    p.shape([(172, 172), (190, 170), (206, 158), (210, 163), (196, 178), (176, 182)], SOOT)         # tail
    # Each leg is ONE outline, for the seller copies what he sees: tubes with joints gave a dog of tubes (stand, first try). Heavy above, narrow below, a paw with toes.
    front = [(94, 176), (124, 174), (129, 188), (127, 199), (121, 205), (115, 212), (111, 219), (111, 224), (113, 227), (112, 231), (97, 231), (95, 228), (98, 225), (104, 221), (104, 213), (101, 203), (95, 191)]
    hind = [(150, 174), (186, 172), (191, 184), (189, 194), (184, 201), (186, 205), (190, 208), (188, 213), (182, 218), (178, 223), (179, 227), (178, 231), (161, 231), (159, 228), (162, 225), (170, 221), (174, 214), (175, 208), (170, 204), (158, 200), (149, 193), (146, 184)]
    for leg, aside, color in ((front, -13, FAR), (hind, -19, FAR), (front, 5, SOOT), (hind, 0, SOOT)):
        p.shape([(x + aside, y) for x, y in leg], color)
        paw = min(x for x, y in leg) + aside + (2 if leg is front else 13)
        for toe in (5, 9): p.shape([(paw + toe, 227), (paw + toe + 1, 227), (paw + toe + 1, 230), (paw + toe, 230)], BLACK)
    p.shape([(88, 172), (110, 162), (174, 168), (186, 180), (170, 192), (146, 192), (118, 206), (94, 202)], SOOT)  # deep chest, drawn in belly
    p.shape([(94, 168), (112, 158), (178, 166), (186, 180), (150, 184), (120, 192), (98, 188)], RED)   # plate on the back
    p.shape([(104, 158), (92, 156), (74, 178), (88, 194), (104, 186)], SOOT)                        # neck
    p.shape([(94, 160), (106, 163), (100, 190), (86, 189)], EMBER)                                  # burning collar
    p.shape([(92, top), (97, 168), (86, 184), (58, 187), (48, 178), (66, 166), (76, 160), (82, 162)], RED)  # head in a plate, one pointed ear up
    p.shape([(54, 182), (80, 180), (76, 191), (58, 193)], SOOT)                                     # jaw
    p.ball(73, 170, 2.5, 2, EMBER)
    return p


def hound_moves_a():
    """The plan of a sheet: above the crouch before the leap, below the bite in the leap. Limbs in one outline each, as in hound()."""
    p = Foe("green")
    # The crouch: rump high over folded hind legs, chest nearly on the ground, front legs stretched flat ahead, head low, ears laid back.
    p.shape([(180, 60), (188, 54), (200, 38), (206, 40), (200, 56), (188, 68)], SOOT)
    far = [(150, 66), (178, 62), (182, 80), (178, 92), (186, 97), (184, 104), (174, 108), (174, 112), (152, 112), (151, 108), (160, 103), (166, 97), (152, 92), (144, 82)]
    p.shape([(x - 10, y) for x, y in far], FAR)
    p.shape([(108, 84), (124, 88), (122, 101), (110, 106), (88, 107), (50, 107), (46, 103), (50, 99), (84, 98), (100, 93)], FAR)
    p.shape([(102, 72), (134, 58), (178, 52), (190, 62), (188, 78), (166, 90), (140, 98), (118, 106), (100, 102), (94, 88)], SOOT)
    p.shape([(158, 62), (186, 58), (194, 74), (190, 88), (184, 93), (192, 98), (190, 104), (180, 108), (180, 112), (158, 112), (157, 108), (166, 103), (172, 97), (160, 93), (152, 84), (152, 72)], SOOT)
    p.shape([(104, 80), (126, 82), (134, 94), (128, 104), (112, 110), (96, 112), (62, 112), (58, 108), (62, 103), (92, 102), (104, 96)], SOOT)
    p.shape([(106, 66), (136, 54), (176, 47), (188, 55), (186, 66), (158, 74), (132, 86), (110, 86)], RED)
    p.shape([(96, 66), (108, 68), (110, 88), (98, 92)], EMBER)
    p.shape([(88, 72), (96, 74), (112, 62), (94, 66)], SOOT)                                         # ear laid back
    p.shape([(78, 70), (94, 72), (98, 86), (86, 92), (54, 92), (44, 87), (46, 82), (64, 76)], RED)
    p.shape([(50, 91), (86, 91), (82, 100), (58, 100)], SOOT)
    p.ball(70, 81, 2.5, 2, EMBER)
    for paw in (62, 157):
        for toe in (4, 8): p.shape([(paw + toe, 108), (paw + toe + 1, 108), (paw + toe + 1, 111), (paw + toe, 111)], BLACK)
    # The leap: one long line from the hind paw that pushes off to the open jaws.
    p.shape([(180, 170), (200, 172), (222, 162), (226, 166), (206, 182), (182, 182)], SOOT)
    p.shape([(150, 180), (178, 178), (184, 192), (186, 203), (196, 211), (195, 219), (197, 226), (196, 232), (177, 232), (176, 228), (186, 222), (185, 214), (172, 208), (158, 198)], FAR)
    p.shape([(80, 178), (106, 176), (106, 190), (94, 198), (78, 201), (64, 206), (52, 212), (40, 212), (38, 206), (46, 201), (62, 196), (76, 189)], FAR)
    p.shape([(160, 178), (190, 174), (196, 186), (204, 195), (215, 202), (219, 210), (229, 218), (231, 226), (223, 230), (214, 226), (209, 212), (196, 205), (182, 201), (168, 199), (156, 190)], SOOT)
    p.shape([(92, 182), (122, 180), (124, 196), (110, 206), (92, 210), (80, 215), (69, 222), (57, 222), (55, 216), (63, 211), (78, 204), (90, 197)], SOOT)
    p.shape([(88, 172), (110, 162), (174, 168), (186, 180), (168, 190), (146, 192), (120, 204), (96, 198)], SOOT)
    p.shape([(94, 168), (112, 158), (178, 166), (186, 180), (150, 184), (120, 192), (98, 188)], RED)
    p.shape([(94, 158), (106, 163), (100, 190), (86, 187)], EMBER)
    p.shape([(88, 152), (94, 154), (110, 144), (92, 144)], SOOT)
    p.shape([(76, 169), (90, 168), (89, 180), (68, 194), (56, 193), (56, 188), (69, 181)], SOOT)     # lower jaw, wide open
    p.shape([(76, 144), (92, 146), (96, 162), (88, 172), (64, 171), (44, 166), (44, 160), (64, 153)], RED)
    p.ball(72, 158, 2.5, 2, EMBER)
    return p


def hound_moves_b():
    """The plan of a sheet: above struck from the front, head and shoulders thrown up; below beaten, flat on the ground."""
    p = Foe("green")
    p.shape([(182, 84), (196, 88), (210, 100), (206, 105), (192, 99), (180, 95)], SOOT)
    p.shape([(138, 82), (168, 78), (176, 92), (170, 99), (178, 103), (176, 108), (168, 110), (166, 112), (144, 112), (143, 108), (154, 104), (158, 99), (144, 96), (134, 90)], FAR)
    p.shape([(100, 66), (120, 74), (112, 90), (100, 95), (88, 91), (76, 94), (69, 91), (72, 85), (86, 83), (98, 82)], FAR)       # this paw is off the ground
    p.shape([(98, 58), (116, 50), (170, 66), (188, 80), (184, 92), (164, 94), (142, 92), (120, 90), (102, 80)], SOOT)
    p.shape([(156, 78), (182, 74), (194, 84), (194, 94), (188, 99), (194, 103), (191, 108), (182, 112), (160, 112), (159, 108), (170, 104), (174, 100), (162, 97), (152, 90)], SOOT)
    p.shape([(104, 66), (128, 74), (129, 88), (119, 96), (113, 105), (114, 112), (97, 112), (95, 108), (103, 104), (106, 92), (101, 80)], SOOT)
    p.shape([(106, 56), (118, 46), (172, 60), (188, 72), (186, 82), (152, 82), (122, 80), (106, 70)], RED)
    p.shape([(90, 50), (108, 44), (113, 66), (98, 71)], EMBER)
    p.shape([(100, 30), (104, 41), (124, 44), (112, 34)], SOOT)                                     # ear
    p.shape([(94, 46), (84, 38), (64, 30), (59, 34), (66, 44), (82, 54), (94, 57)], SOOT)            # jaw open, to the sky
    p.shape([(107, 41), (103, 28), (91, 20), (77, 8), (71, 12), (80, 29), (88, 44), (97, 49)], RED)
    p.shape([(89, 30), (96, 33), (95, 35), (88, 32)], BLACK)                                        # eye shut
    # Beaten: on his side, the head on a limp front leg.
    p.shape([(182, 216), (200, 224), (216, 227), (216, 232), (198, 231), (180, 226)], SOOT)
    hind = [(158, 206), (184, 204), (192, 214), (188, 224), (172, 228), (152, 232), (134, 232), (130, 228), (135, 224), (152, 222), (162, 218), (154, 214)]
    p.shape([(x - 15, y - 2) for x, y in hind], FAR)
    p.shape([(92, 210), (112, 200), (150, 198), (180, 202), (190, 214), (186, 224), (150, 224), (112, 226), (94, 222)], SOOT)
    p.shape(hind, SOOT)
    p.shape([(106, 208), (126, 208), (129, 219), (115, 227), (92, 232), (64, 232), (60, 228), (64, 224), (90, 222), (104, 216)], SOOT)
    p.shape([(98, 206), (112, 196), (152, 194), (182, 199), (188, 210), (152, 213), (114, 215), (98, 214)], RED)
    p.shape([(94, 200), (106, 202), (108, 219), (96, 220)], EMBER)
    p.shape([(56, 216), (88, 216), (84, 225), (62, 224)], SOOT)
    p.shape([(92, 195), (98, 209), (90, 217), (62, 218), (46, 216), (46, 210), (66, 202), (80, 196)], RED)
    p.shape([(88, 197), (95, 203), (112, 197), (98, 191)], SOOT)
    p.shape([(68, 208), (76, 207), (76, 209), (68, 210)], BLACK)
    return p


class Soldier(Right):
    """The parts of the shield bearer, so that hat, coat, mace and shield are as large in every pose as where he stands."""

    def coat(self, neck, turn=0):
        put = lambda points, color: self.put([(x - 127, y - 143) for x, y in points], neck, turn, color)
        put([(98, 146), (112, 141), (140, 141), (152, 150), (154, 176), (156, 202), (140, 207), (120, 204), (98, 208), (94, 178)], SOOT)   # padded
        put([(116, 142), (138, 142), (142, 206), (118, 204)], RED)
        put([(94, 176), (154, 174), (155, 180), (94, 182)], BLACK)                                  # belt

    def mace(self, at, turn):
        self.put([(-20, -3), (24, -3), (24, 3), (-20, 3)], at, turn, BLACK)
        for y in (-1, 1): self.put([(21, 4 * y), (24, 13 * y), (39, 13 * y), (43, 4 * y)], at, turn, STEEL)   # flanges on both sides, blunt
        self.put([(19, -5), (45, -5), (48, 0), (45, 5), (19, 5)], at, turn, STEEL)
        self.put([(17, -6), (22, -6), (22, 6), (17, 6)], at, turn, BLACK)                          # the collar under its head

    def head(self, neck, turn=0, eyes=EMBER):
        put = lambda points, color: self.put([(x - 127, y - 143) for x, y in points], neck, turn, color)
        put([(110, 136), (142, 134), (144, 146), (128, 151), (110, 147)], RED)                      # a cloth around the neck
        put([(110, 126), (146, 126), (145, 138), (134, 145), (114, 142)], BLACK)                    # the face in shadow
        put([(126, 131), (147, 131), (147, 135), (126, 135)], eyes)
        put([(106, 128), (108, 116), (117, 107), (130, 104), (143, 108), (150, 118), (151, 128)], SOOT)   # bowl of the hat
        put([(97, 130), (106, 125), (150, 125), (161, 129), (156, 133), (128, 130), (102, 134)], RED)     # its brim

    def tower(self, middle, turn=0):
        """The shield: a frame, a plate, a stripe."""
        put = lambda points, color, rim=1.5: self.put([(x - 166, y - 185) for x, y in points], middle, turn, color, rim)
        put([(142, 144), (164, 138), (188, 142), (190, 214), (178, 230), (164, 232), (146, 228), (140, 212)], DARK, 2.5)
        put([(148, 151), (164, 146), (182, 149), (184, 210), (174, 222), (164, 224), (152, 221), (147, 208)], RED)
        put([(159, 147), (170, 147), (171, 223), (160, 224)], EMBER)


class Ghost(Right):
    """The parts of the mage, as large in every pose as where he hovers."""

    def staff(self, at, turn=0):
        """`at` is the hand on it. Upright at 0, the crystal on top."""
        put = lambda points, color, rim=1.5: self.put([(x - 172, y - 172) for x, y in points], at, turn, color, rim)
        self.put([(-52, -2), (55, -2), (55, 2), (-52, 2)], at, turn + 93, BLACK)
        put([(167, 124), (184, 124), (181, 131), (170, 131)], SOOT)                                 # a plain holder, no claws
        put([(175, 94), (184, 103), (184, 116), (179, 125), (171, 125), (166, 116), (166, 103)], EMBER)   # a cut crystal: a dark, a light and a middle face, and the slanted ones above
        put([(166, 103), (172, 106), (172, 125), (166, 116)], (190, 78, 26), 1)
        put([(172, 106), (179, 106), (179, 125), (172, 125)], (255, 206, 120), 1)
        put([(175, 94), (172, 106), (166, 103)], (228, 116, 32), 1)

    def hood(self, neck, turn=0, eyes=True):
        put = lambda points, color, rim=1.5: self.put([(x - 125, y - 45) for x, y in points], neck, turn, color, rim)
        put([(104, 9), (113, 2), (125, 0), (138, 6), (147, 17), (150, 28), (146, 38), (134, 45), (112, 44), (102, 37), (97, 28), (95, 19), (98, 12)], CLOTH)   # falls back in one soft fold
        put([(108, 7), (112, 8), (106, 17), (106, 28), (110, 38), (106, 36), (102, 27), (102, 16)], (66, 50, 72), 0)   # the shadow of that fold
        put([(124, 15), (138, 15), (145, 27), (142, 37), (131, 41), (123, 32)], BLACK)              # nothing in it but shadow
        c, s = np.cos(np.radians(turn)), np.sin(np.radians(turn))
        if eyes:
            for x in (6, 15): self.ball(neck[0] + x * c + 19 * s, neck[1] + x * s - 19 * c, 2.5, 2.5, EMBER)


def shield():
    """Stocky, behind a tower shield as high as his chin. Kettle hat with a brim, a cloth over nose and mouth, shadow with one slit between them."""
    p = Soldier("green")
    p.leg((112, 184), (103, 205), (98, 223), SOOT, 24)
    p.coat((127, 143))
    p.leg((142, 190), (150, 207), (147, 223), SOOT, 24)
    p.mace((84, 200), 148)                                                                          # hangs low at the left
    p.arm((104, 154), (86, 174), (82, 191), SOOT, 18, (-14, RED))
    p.fist((83, 200), 148)
    p.head((127, 143))
    p.tower((166, 185))
    return p


def shield_moves_a():
    """Above the mace swung back over the shoulder, the shield drawn close. Below flat on his back under his own shield. The upper one has more than half, for the mace needs the height."""
    p = Soldier("green")
    p.down = -82
    p.leg((112, 190), (94, 206), (86, 223), SOOT, 24)
    p.coat((117, 147), -8)
    p.leg((140, 192), (156, 206), (152, 223), SOOT, 24)
    p.head((116, 146), -8)
    p.mace((66, 130), 212)
    p.arm((94, 160), (68, 164), (66, 141), SOOT, 18, (-22, RED))
    p.fist((66, 130), 212)
    p.tower((172, 184), -7)

    p.down = 18
    p.leg((150, 210), (182, 206), (212, 221), SOOT, 24, -84)
    p.leg((150, 214), (176, 219), (198, 221), SOOT, 24, -84)
    p.coat((88, 200), -88)
    p.head((84, 200), -76, BLACK)
    p.tower((142, 196), 86)
    p.arm((92, 200), (84, 216), (98, 223), SOOT, 17)
    p.mace((112, 219), 0)
    p.fist((108, 219), 0)
    return p


def shield_moves_b():
    """Above the shield rammed forward in a long step, below struck: thrown back, the shield knocked up."""
    p = Soldier("green")
    p.down = -107
    p.leg((100, 194), (80, 208), (62, 223), SOOT, 24)
    p.coat((129, 151), 16)
    p.leg((122, 194), (148, 204), (146, 223), SOOT, 24)
    p.mace((64, 192), 158)
    p.arm((108, 160), (82, 170), (69, 185), SOOT, 18, (4, RED))
    p.fist((64, 192), 158)
    p.head((132, 151), 12)
    p.arm((146, 164), (158, 178), (178, 176), SOOT, 18)                                             # his arm is through the grip behind the shield
    p.tower((187, 181), 13)

    p.down = 20
    p.leg((118, 194), (108, 209), (98, 223), SOOT, 24)
    p.coat((106, 153), -16)
    p.leg((140, 196), (164, 206), (170, 214), SOOT, 24, -24)
    p.mace((60, 186), 152)
    p.arm((86, 164), (66, 162), (62, 176), SOOT, 18, (-30, RED))
    p.fist((60, 186), 152)
    p.head((101, 153), -22)
    p.arm((126, 164), (144, 176), (166, 168), SOOT, 18)
    p.tower((174, 170), -24)
    return p


def mage():
    """No legs and no face: a pointed hood with an opening, wide sleeves that hang, closed thin hands, a robe in long torn strips."""
    p = Ghost("green")
    low = GROUND - HOVERS["mage"]
    top = low - ROWS["mage"]
    hem = [(157, 199), (154, 206), (149, 203), (147, 211), (141, 213), (138, 207), (132, 209), (130, low - 2), (122, low), (118, 213), (112, 215), (109, 207), (103, 208), (100, 214), (93, 211), (91, 203), (85, 201)]
    p.shape([(104, 152), (118, 147), (140, 148), (152, 156), (150, 180), *hem, (98, 178)], CLOTH)   # robe, its hem torn in broad blunt rags. It glows by code, not here: orange corners become teeth
    p.shape([(126, 150), (140, 150), (143, 196), (136, 201), (128, 196)], RED)                      # stole
    p.limb([(110, 160), (98, 178), (94, 194)], [16, 20, 27], CLOTH)                                  # the sleeve behind hangs, wide below
    p.fist((94, 199), 80, size=.72)
    p.staff((172, 172))
    p.shape([(136, 154), (147, 153), (158, 164), (169, 164), (168, 176), (162, 194), (150, 186), (140, 174)], CLOTH)   # the sleeve in front falls from the wrist
    p.fist((172, 171), 93, size=.75)
    p.hood((125, top + 45))
    return p


def mage_moves_a():
    """Above he rears back, the staff drawn far back. Below the robe lies empty on the ground."""
    p = Ghost("green")
    p.down = -82
    p.shape([(100, 154), (116, 149), (136, 150), (147, 160), (150, 182), (164, 198), (178, 204), (176, 213), (168, 211), (165, 219), (156, 220), (152, 212), (145, 213), (141, 220), (131, 217), (127, 208), (119, 210), (111, 203), (101, 196), (97, 178)], CLOTH)
    p.shape([(122, 151), (136, 151), (143, 186), (152, 202), (142, 207), (129, 192)], RED)
    p.staff((78, 168), -58)
    p.shape([(114, 156), (102, 154), (91, 162), (81, 162), (80, 175), (87, 194), (99, 189), (111, 177)], CLOTH)
    p.fist((78, 168), 35, size=.75)
    p.shape([(130, 157), (143, 153), (156, 157), (168, 149), (172, 160), (167, 181), (153, 178), (139, 171)], CLOTH)
    p.fist((172, 150), -40, size=.75)
    p.hood((116, 160), -13)

    p.down = 18
    p.shape([(66, 206), (84, 198), (108, 194), (132, 199), (154, 208), (174, 212), (186, 219), (198, 221), (197, 231), (182, 232), (56, 232), (50, 226), (54, 214)], CLOTH)
    p.shape([(100, 198), (115, 197), (140, 212), (154, 230), (138, 230), (124, 216)], RED)
    p.hood((82, 224), -24, False)
    p.staff((122, 222), 90)
    p.shape([(100, 204), (112, 203), (122, 213), (120, 226), (108, 230), (98, 222)], CLOTH)
    p.fist((124, 221), 3, size=.75)
    return p


def mage_moves_b():
    """Above the staff thrust level, all cloth streams back. Below struck: bent back, arms flung wide, the staff sinks."""
    p = Ghost("green")
    p.down = -100
    p.limb([(116, 166), (98, 162), (86, 152)], [16, 20, 25], CLOTH)
    p.fist((81, 148), 40, size=.72)
    p.shape([(140, 158), (147, 170), (140, 185), (120, 197), (100, 205), (88, 205), (85, 214), (75, 215), (71, 207), (61, 210), (56, 202), (46, 204), (43, 196), (52, 190), (47, 182), (62, 180), (82, 172), (100, 160), (118, 151)], CLOTH)
    p.shape([(126, 160), (138, 164), (124, 182), (96, 196), (88, 190), (112, 176)], RED)
    p.staff((160, 171), 90)
    p.shape([(126, 163), (139, 159), (150, 164), (158, 163), (158, 178), (149, 194), (136, 188), (126, 177)], CLOTH)
    p.fist((161, 170), 3, size=.75)
    p.hood((126, 162), 20)

    p.down = 20
    p.limb([(94, 162), (74, 158), (60, 148)], [16, 20, 25], CLOTH)
    p.fist((54, 143), 40, size=.72)
    p.shape([(90, 156), (108, 152), (125, 156), (134, 166), (131, 184), (116, 196), (106, 207), (102, 217), (93, 219), (89, 211), (80, 215), (74, 208), (65, 211), (60, 203), (67, 197), (58, 191), (72, 184), (82, 172)], CLOTH)
    p.shape([(110, 154), (124, 158), (122, 178), (104, 198), (95, 194), (108, 176)], RED)
    p.staff((164, 160), 128)
    p.shape([(118, 161), (131, 156), (147, 160), (159, 154), (162, 166), (155, 187), (141, 182), (125, 174)], CLOTH)
    p.fist((165, 159), 41, size=.75)
    p.hood((103, 162), -24)
    return p


def knight_moves_a():
    """Left the sword over the head, right sunk on both knees and leaning on it. As large as he stands. The blade keeps its length, so it lies nearly level in the wind-up: the cell of the app has 180 rows above the ground, and a bought drawing strays by a few."""
    p = Right("green")
    p.shape([(68, 150), (52, 172), (36, 204), (48, 200), (54, 212), (64, 200), (76, 192)], DARK)    # cloak
    p.leg((74, 188), (58, 206), (46, 222), DARK, 23)
    p.leg((92, 188), (110, 205), (110, 222), RED, 23)
    grip = (111, 92)
    p.arm((66, 156), (48, 128), (95, 99), RED, 17, (-16, RED), True)
    p.cuirass((82, 144), (82, 182))
    p.helmet((82, 142), -4)
    p.sword(grip, 194, (1,))
    p.arm((100, 157), (131, 142), (127, 107), RED, 17, (10, RED), True)
    p.fist(p.on(grip, 194, -15), 194)

    p.shape([(168, 166), (154, 186), (142, 222), (154, 216), (158, 228), (170, 214), (182, 200)], DARK)
    p.limb([(172, 204), (180, 218), (188, 224)], [22, 22, 18], DARK)
    p.shape([(198, 214), (198, 232), (154, 232), (148, 228), (150, 219), (164, 220), (178, 212)], DARK)   # shin and boot of the leg behind, flat on the ground
    grip = (235, 125)
    p.cuirass((191, 168), (180, 202))
    p.limb([(178, 204), (194, 212), (206, 223)], [24, 23, 19], RED)                                 # thigh to the knee on the ground
    p.shape([(214, 216), (215, 231), (208, 232), (160, 232), (154, 227), (157, 219), (172, 221), (196, 213)], RED)
    p.helmet((190, 165), 26, BLACK)
    p.arm((206, 180), (222, 170), (229, 143), RED, 17, (14, RED), True)
    p.sword(grip, 90, (1,))
    p.arm((184, 180), (182, 200), (196, 208), RED, 17, (12, RED), True)
    p.fist((203, 210), 20)                                                                          # rests on his thigh
    return p


def knight_moves_b():
    """Above the blow brought down in a deep lunge, below struck and thrown back, the sword dragged along."""
    p = Right("green")
    p.down = -107
    p.shape([(76, 160), (56, 166), (38, 190), (52, 188), (52, 202), (66, 194), (80, 190)], DARK)
    p.leg((72, 194), (60, 209), (44, 222), DARK, 23)
    p.leg((88, 196), (126, 202), (140, 222), RED, 23)
    grip = (137, 163)
    p.arm((104, 166), (116, 176), (120, 163), RED, 16, (30, RED), True)
    p.cuirass((90, 158), (76, 190))
    p.helmet((86, 155), 10)
    p.sword(grip, 40.5)
    p.arm((90, 174), (108, 191), (130, 173), RED, 17, (24, RED), True)
    p.fist(p.on(grip, 40.5, 5), 40.5)

    p.down = 20
    p.shape([(156, 166), (144, 184), (130, 212), (143, 206), (148, 215), (158, 204), (174, 192)], DARK)
    p.leg((178, 192), (168, 208), (156, 222), DARK, 23)
    p.leg((192, 192), (212, 200), (218, 213), RED, 23, -24)
    grip = (130, 167)
    p.sword(grip, 144, ())
    p.arm((160, 168), (146, 176), (138, 171), RED, 17, (-30, RED), True)
    p.fist(p.on(grip, 144, 2), 144)
    p.cuirass((173, 158), (186, 188))
    p.helmet((170, 155), -22)
    p.arm((190, 164), (210, 161), (222, 147), RED, 17, (-16, RED), True)
    p.fist((227, 140), -52)
    return p


def knight():
    """Each limb is one outline from shoulder or hip to wrist or sole, narrow at wrist and ankle, as in hound(): from tubes with balls the seller makes tubes with balls. The hands are fists around the grip, with lines between the fingers."""
    p = Foe("green")
    p.shape([(132, 148), (160, 151), (174, 178), (188, 214), (177, 211), (170, 221), (158, 212), (142, 204)], DARK)   # cloak
    p.shape([(131, 184), (153, 184), (160, 197), (158, 210), (158, 221), (163, 227), (163, 232), (134, 232), (134, 227), (143, 221), (142, 210), (134, 198)], DARK)  # leg behind
    p.shape([(103, 184), (130, 184), (132, 197), (125, 209), (124, 221), (128, 227), (128, 232), (94, 232), (94, 227), (106, 220), (106, 208), (99, 196)], RED)      # leg in front
    p.shape([(119, 138), (138, 138), (141, 152), (116, 152)], SOOT)                                 # neck, seen between helmet and shoulders
    p.shape([(98, 154), (114, 149), (128, 152), (143, 149), (162, 154), (160, 168), (151, 178), (157, 192), (146, 198), (129, 193), (110, 198), (99, 192), (106, 178), (98, 168)], RED)  # chest, waist, skirt of plates
    p.shape([(106, 175), (152, 175), (153, 180), (105, 180)], SOOT)                                 # belt
    p.shape([(155, 152), (170, 154), (178, 165), (175, 178), (165, 187), (154, 190), (150, 183), (158, 177), (163, 170), (156, 164)], RED)       # arm behind, narrow at the wrist
    p.shape([(145, 157), (152, 147), (163, 145), (174, 152), (178, 164), (162, 161), (148, 167)], RED)  # its shoulder plate
    p.shape([(146, 170), (158, 182), (213, 125), (217, 107), (201, 113)], STEEL, 2)                 # the blade lies on the shoulder
    p.bar((149, 178), (118, 206), 6, BLACK)
    p.ball(117, 207, 4, 4, GOLD)                                                                    # pommel
    p.shape([(142, 167), (147, 164), (163, 180), (158, 185)], GOLD)
    p.shape([(94, 153), (110, 154), (112, 166), (105, 175), (109, 183), (119, 191), (115, 200), (103, 196), (91, 187), (85, 175), (87, 162)], RED)  # arm in front, narrow at the wrist
    # Closed gauntlets: a cuff, then a fist whose four fingers lie across the grip.
    for x, y in ((144, 184), (126, 200)):
        p.shape([(x - 10, y - 2), (x - 6, y - 8), (x, y - 11), (x + 7, y - 7), (x + 10, y), (x + 7, y + 6), (x + 1, y + 10), (x - 6, y + 6)], GLOVE)
        for k in (-4, 0, 4): p.shape([(x + k - 3, y - k - 4), (x + k + 4, y - k + 3), (x + k + 3, y - k + 3), (x + k - 4, y - k - 4)], BLACK, 0)
    p.shape([(112, 187), (118, 189), (116, 203), (108, 201)], RED); p.shape([(153, 178), (159, 175), (163, 188), (156, 191)], RED)   # cuffs
    p.shape([(83, 164), (86, 152), (97, 145), (109, 147), (117, 157), (113, 168), (98, 163)], RED)   # shoulder plate in front
    p.shape([(112, 126), (118, 115), (130, 110), (142, 113), (149, 124), (148, 134), (141, 142), (128, 145), (114, 142), (106, 135)], RED)  # closed helmet
    p.shape([(107, 128), (129, 125), (130, 130), (107, 134)], EMBER)
    p.shape([(116, 116), (127, 108), (141, 109), (152, 118), (163, 130), (152, 125), (141, 115), (128, 113)], BLACK)  # a low narrow crest, swept back
    return p


BODIES = {"hound": hound, "hound_moves_a": hound_moves_a, "hound_moves_b": hound_moves_b, "shield": shield, "shield_moves_a": shield_moves_a, "shield_moves_b": shield_moves_b, "mage": mage, "mage_moves_a": mage_moves_a, "mage_moves_b": mage_moves_b, "knight": knight, "knight_moves_a": knight_moves_a, "knight_moves_b": knight_moves_b}

if __name__ == "__main__":
    out = Path(sys.argv[1])
    out.mkdir(parents=True)
    for name, draw in BODIES.items(): cv2.imwrite(str(out / f"{name}.png"), np.ascontiguousarray(draw().picture()))
