"""The rough plan of poses that goes along with a bought sheet of Maren as picture 2: flat blocks of color, drawn here, costs nothing.
  run.sh plan_u02.py motion_a out.png      2048 x 2048, one square of the art is 8 x 8 pixels
The seller copies the shapes he sees (art-src/worlds/README.md): every limb is one outline that tapers, no tubes, no joints, no spikes, boots are round, and the hands are closed round what they hold.
motion_a is the plan as it went along on 29 December 2026: its loose hair came back as horns and one foot as a stake (mend_u02.py). The later ones have neither."""
import sys
import cv2
import numpy as np

GREEN, LINE = (22, 155, 38), (36, 28, 40)
CAPE, LINING, TUNIC, TIGHTS, SKIN, HAIR, HOOD, WOOD, GOLD, WATER = (91, 55, 145), (120, 136, 200), (76, 46, 116), (46, 42, 62), (255, 207, 168), (165, 132, 226), (91, 55, 145), (98, 70, 54), (222, 168, 62), (140, 205, 245)
GROUND = 121  # of a quarter, 128 x 128


class Plan:
    def __init__(self): self.a = np.full((256, 256, 3), GREEN, 'u1'); self.at = (0, 0)
    def quarter(self, right, low): self.at = (128 * right, 128 * low)
    def block(self, color, *points, line=True):
        p = np.int32([[round(x + self.at[0]), round(y + self.at[1])] for x, y in points])
        cv2.fillPoly(self.a, [p], color)
        if line: cv2.polylines(self.a, [p], True, LINE, 1)

    def head(self, x, y, turn=0, shut=False, hair=()):
        """x, y: the root of the neck. The size is that of her still. turn: degrees, plus lifts the chin."""
        t = np.radians(turn); c, s = np.cos(t), np.sin(t)
        put = lambda *ps: [(x + c * (a - 126) - s * (b - 167), y + s * (a - 126) + c * (b - 167)) for a, b in ps]
        for strand in hair: self.block(HAIR, *strand)
        self.block(HOOD, *put((106, 150), (107, 141), (112, 133), (120, 128), (131, 127), (139, 130), (146, 137), (150, 146), (154, 158), (150, 166), (138, 170), (124, 170), (112, 165)))
        self.block(HAIR, *put((106, 150), (110, 139), (118, 134), (129, 134), (137, 139), (141, 150), (139, 164), (133, 170), (122, 168), (111, 172), (107, 163)))
        self.block(SKIN, *put((112, 149), (123, 140), (129, 149), (128, 160), (122, 165), (115, 162), (112, 156)))
        self.block(LINE, *put(*(((120, 153), (126, 152), (126, 153), (120, 154)) if shut else ((121, 149), (125, 149), (125, 153), (121, 153)))), line=False)

    def lantern(self, x, y, k=1.):
        """x, y: the hook it hangs on. Always straight down."""
        put = lambda *ps: [(x + a * k, y + b * k) for a, b in ps]
        self.block(GOLD, *put((-3, 0), (3, 0), (6, 5), (-6, 5)))
        self.block(WATER, *put((-11, 9), (11, 9), (11, 22), (6, 32), (-6, 32), (-11, 22)))
        self.block(GOLD, *put((-13, 5), (13, 5), (12, 10), (-12, 10)))
        self.block(GOLD, *put((-7, 30), (7, 30), (0, 41)))

    def boot(self, x, y, toes=0):
        """A round boot, facing left. x: its heel at the right, y: the sole. toes: how many degrees they point down."""
        t = np.radians(-toes); c, s = np.cos(t), np.sin(t)
        self.block(TIGHTS, *[(x + c * a - s * b, y + s * a + c * b) for a, b in ((0, -12), (-2, -14), (-9, -14), (-11, -12), (-12, -8), (-16, -6), (-18, -3), (-16, 0), (-3, 0), (0, -3))])

    def head_back(self, x, y):
        """Seen from behind: the hood, and at the left a little hair and cheek."""
        self.block(HAIR, (x - 21, y - 24), (x - 16, y - 28), (x - 12, y - 8), (x - 18, y + 2), (x - 21, y - 6)); self.block(SKIN, (x - 20, y - 20), (x - 15, y - 20), (x - 14, y - 9), (x - 18, y - 9))
        self.block(HOOD, (x - 16, y - 30), (x - 8, y - 38), (x + 4, y - 40), (x + 15, y - 36), (x + 22, y - 26), (x + 24, y - 12), (x + 20, y + 1), (x + 4, y + 4), (x - 10, y + 2), (x - 15, y - 12))

    def fist(self, x, y): self.block(SKIN, (x - 4, y - 3), (x + 2, y - 4), (x + 4, y), (x + 2, y + 4), (x - 4, y + 3))


def motion_a():
    p = Plan()
    p.quarter(0, 0)  # raise
    p.block(CAPE, (72, 58), (86, 60), (100, 68), (113, 70), (123, 80), (114, 86), (118, 98), (104, 95), (98, 106), (86, 98))
    p.block(TIGHTS, (75, 96), (87, 96), (86, 108), (87, GROUND), (72, GROUND), (72, 117), (77, 112))
    p.block(TIGHTS, (64, 96), (77, 96), (75, 108), (75, GROUND), (59, GROUND), (59, 117), (65, 112))
    p.block(TUNIC, (66, 57), (85, 57), (83, 79), (91, 102), (60, 102), (68, 79))
    p.block(CAPE, (80, 59), (87, 62), (94, 76), (104, 79), (103, 85), (91, 84), (81, 72))
    p.block(SKIN, (103, 78), (108, 74), (110, 77), (109, 83), (103, 85))
    p.block(WOOD, (45, 15), (49, 15), (49, 94), (45, 94)); p.block(WOOD, (28, 7), (40, 5), (49, 12), (49, 20), (45, 20), (38, 10), (28, 12))
    p.lantern(28, 11)
    p.head(76, 57, 9)
    p.block(CAPE, (66, 58), (76, 62), (72, 72), (58, 66), (50, 53), (55, 47), (63, 57))
    p.fist(48, 47)

    p.quarter(1, 0)  # hip
    p.block(TIGHTS, (62, 98), (76, 95), (84, 108), (80, GROUND), (66, GROUND), (66, 117), (71, 110))
    p.block(TIGHTS, (50, 95), (65, 99), (52, 108), (54, GROUND), (37, GROUND), (37, 117), (42, 111), (40, 103))
    p.block(TUNIC, (54, 63), (74, 63), (76, 82), (83, 104), (48, 104), (56, 83))
    p.block(WOOD, (30, 88), (30, 92), (98, 88), (98, 84)); p.block(WOOD, (96, 84), (104, 76), (113, 75), (113, 79), (105, 81), (98, 89))
    p.lantern(112, 78, .95)
    p.head(62, 63, -4)
    p.block(CAPE, (66, 63), (76, 65), (90, 78), (88, 86), (80, 87), (68, 76))
    p.fist(84, 86)
    p.block(CAPE, (50, 62), (66, 65), (62, 78), (64, 85), (58, 91), (55, 98), (44, 108), (30, 104), (38, 92), (42, 76))
    p.block(CAPE, (56, 70), (64, 72), (62, 82), (66, 86), (62, 91), (54, 86))
    p.fist(65, 88)

    p.quarter(0, 1)  # thrust
    p.block(CAPE, (78, 63), (92, 62), (108, 56), (122, 60), (116, 68), (124, 78), (108, 80), (96, 88), (84, 84))
    p.block(TIGHTS, (86, 92), (98, 90), (110, 106), (122, 115), (122, GROUND), (106, GROUND), (98, 110))
    p.block(TIGHTS, (70, 92), (88, 97), (68, 104), (62, 110), (62, GROUND), (44, GROUND), (44, 117), (50, 112), (50, 100))
    p.block(TUNIC, (68, 64), (86, 63), (90, 80), (101, 99), (68, 104), (72, 83))
    p.block(WOOD, (24, 70), (84, 70), (84, 74), (24, 74)); p.block(WOOD, (14, 66), (20, 65), (27, 70), (26, 75), (20, 70), (14, 70))
    p.lantern(15, 69)
    p.head(76, 63, -3, hair=[((92, 40), (106, 38), (118, 44), (106, 47), (98, 54))])
    p.block(CAPE, (70, 65), (80, 68), (76, 79), (62, 79), (50, 77), (50, 70), (60, 66))
    p.fist(37, 72); p.fist(47, 73)

    p.quarter(1, 1)  # float
    p.block(CAPE, (68, 52), (86, 52), (104, 60), (124, 54), (121, 76), (112, 74), (112, 94), (98, 86), (88, 98), (78, 88), (62, 96), (56, 82))
    p.block(LINING, (70, 56), (86, 56), (98, 68), (106, 68), (100, 82), (90, 80), (84, 92), (70, 88), (62, 84))
    p.block(TIGHTS, (78, 86), (88, 86), (87, 100), (83, 114), (78, 118), (78, 104))
    p.block(TIGHTS, (68, 86), (80, 86), (70, 96), (76, 104), (74, 112), (68, 110), (68, 103), (59, 95))
    p.block(TUNIC, (68, 49), (86, 49), (84, 70), (92, 92), (62, 92), (70, 70))
    p.block(CAPE, (82, 50), (90, 51), (108, 47), (109, 53), (92, 60), (83, 59)); p.block(SKIN, (108, 46), (116, 43), (118, 46), (114, 51), (108, 53))
    p.block(WOOD, (45, 14), (49, 14), (49, 104), (45, 104)); p.block(WOOD, (28, 7), (40, 5), (49, 12), (49, 20), (45, 20), (38, 10), (28, 12))
    p.lantern(28, 11)
    p.head(76, 50, 4, shut=True, hair=[((94, 32), (106, 24), (114, 12), (112, 30), (98, 42))])
    p.block(CAPE, (68, 51), (77, 54), (72, 64), (56, 61), (51, 60), (52, 53), (60, 54))
    p.fist(48, 57)
    return p.a


def motion_b():
    p = Plan()
    for right in (0, 1):  # run, run_b
        p.quarter(right, 0); up = 2 * right
        p.block(CAPE, *(((64, 58), (78, 60), (96, 50), (112, 53), (119, 61), (113, 67), (100, 70), (88, 78), (76, 80)) if right else ((64, 60), (78, 60), (98, 56), (114, 47), (121, 54), (116, 64), (102, 69), (90, 80), (76, 80))))
        if right:
            p.block(TIGHTS, (66, 90), (80, 94), (72, 102), (84, 104), (94, 102), (96, 107), (90, 112), (74, 111), (60, 106)); p.boot(102, 113, 50)
            p.block(TIGHTS, (56, 90), (74, 94), (62, 104), (66, 111), (55, 111), (48, 103)); p.boot(68, GROUND)
        else:
            p.block(TIGHTS, (64, 90), (80, 92), (90, 100), (99, 103), (95, 112), (82, 110), (66, 101)); p.boot(104, 112, 45)
            p.block(TIGHTS, (54, 90), (74, 94), (56, 104), (46, 112), (36, 107), (42, 98)); p.boot(46, GROUND - 1)
        p.block(TUNIC, (52, 60 - up), (70, 60 - up), (74, 78), (82, 96), (50, 99), (56, 80))
        p.block(WOOD, (30, 99), (30, 95), (94, 74), (94, 78)); p.block(WOOD, (92, 75), (98, 66), (110, 63), (110, 67), (101, 70), (95, 78))
        p.lantern(109, 66, .98)
        p.head(60, 60 - up, -6)
        p.block(CAPE, (60, 60 - up), (70, 62 - up), (76, 74), (74, 83), (65, 83), (61, 74))
        p.fist(70, 84)

    p.quarter(0, 1)  # sweep
    p.block(CAPE, (72, 64), (86, 64), (104, 72), (118, 84), (122, 97), (114, 105), (104, 99), (92, 98), (82, 88))
    p.block(TIGHTS, (82, 92), (94, 92), (104, 104), (112, 110), (104, 116), (92, 108)); p.boot(122, GROUND)
    p.block(TIGHTS, (62, 92), (84, 98), (64, 106), (62, 112), (50, 112), (46, 102)); p.boot(63, GROUND)
    p.block(TUNIC, (62, 64), (82, 64), (86, 80), (95, 99), (60, 102), (65, 82))
    p.block(CAPE, (78, 64), (88, 64), (104, 58), (106, 65), (92, 73), (80, 73)); p.block(SKIN, (104, 57), (112, 54), (114, 58), (111, 63), (105, 65))
    p.block(WOOD, (20, 78), (98, 91), (98, 95), (20, 82)); p.block(WOOD, (13, 71), (21, 71), (27, 78), (25, 83), (20, 76), (13, 76))
    p.lantern(14, 75, .98)
    p.head(68, 64, -8)
    p.block(CAPE, (62, 66), (72, 69), (68, 79), (52, 86), (46, 83), (47, 77), (56, 73))
    p.fist(43, 82)

    p.quarter(1, 1); p.at = (120, 128)  # hurt, a little to the left: the staff leans out behind her
    p.block(CAPE, (74, 62), (84, 66), (94, 76), (104, 92), (106, 102), (94, 101), (86, 96), (78, 84))
    p.block(TIGHTS, (64, 92), (80, 92), (84, 102), (90, 108), (80, 113), (70, 104)); p.boot(94, 116, 25)
    p.block(TIGHTS, (54, 92), (70, 94), (58, 106), (54, 113), (42, 110), (48, 100)); p.boot(54, GROUND, -12)
    p.block(TUNIC, (62, 62), (80, 63), (79, 80), (82, 98), (50, 98), (59, 80))
    p.block(WOOD, (63, 110), (59, 107), (109, 49), (113, 52)); p.block(WOOD, (108, 51), (110, 41), (119, 36), (121, 40), (115, 44), (113, 53))
    p.lantern(120, 39, .98)
    p.head(70, 62, 22, shut=True)
    p.block(CAPE, (60, 63), (69, 66), (64, 76), (51, 80), (46, 80), (45, 73), (53, 70)); p.block(SKIN, (46, 73), (39, 71), (36, 75), (39, 80), (46, 80))
    p.block(CAPE, (72, 64), (82, 66), (88, 77), (84, 84), (77, 83), (75, 76))
    p.fist(78, 84)
    return p.a


def motion_c():
    p = Plan()
    p.quarter(0, 0)  # kneel
    p.block(CAPE, (68, 72), (80, 74), (94, 90), (104, 108), (118, 114), (122, GROUND), (76, GROUND), (76, 96))
    p.block(TIGHTS, (68, 102), (82, 104), (92, 112), (100, 113), (102, 119), (96, GROUND), (64, GROUND), (60, 114))
    p.block(TIGHTS, (60, 98), (76, 104), (60, 108), (58, 113), (46, 113), (46, 104)); p.boot(59, GROUND)
    p.block(TUNIC, (58, 73), (76, 73), (82, 90), (86, 109), (60, 110), (60, 90))
    p.block(WOOD, (28, 14), (32, 14), (32, GROUND), (28, GROUND)); p.block(WOOD, (14, 5), (24, 4), (32, 11), (32, 20), (28, 20), (22, 9), (14, 9))
    p.lantern(15, 8, .98)
    p.head(66, 74, -20, shut=True)
    p.block(CAPE, (60, 77), (70, 80), (66, 90), (48, 93), (35, 92), (35, 83), (52, 83))
    p.fist(32, 80); p.fist(32, 88)

    p.quarter(1, 0)  # lying
    p.block(CAPE, (84, 100), (94, 116), (100, GROUND), (30, GROUND), (38, 112), (56, 102))
    p.block(LINING, (80, 112), (94, 118), (90, GROUND), (40, GROUND), (50, 114))
    p.block(TIGHTS, (54, 100), (54, 118), (40, 119), (40, 104)); p.block(TIGHTS, (43, 119), (43, 107), (37, 105), (35, 100), (31, 99), (28, 102), (29, 119))
    p.block(TUNIC, (86, 96), (87, 116), (70, 116), (48, 120), (47, 99), (68, 99))
    p.head(86, 93, 90, shut=True)
    p.block(CAPE, (82, 98), (86, 107), (74, 113), (64, 112), (63, 106), (72, 104)); p.block(SKIN, (64, 105), (57, 107), (56, 111), (60, 113), (65, 112))
    p.block(WOOD, (104, 121), (104, 117), (30, 104), (28, 107)); p.block(WOOD, (13, 76), (24, 78), (32, 93), (33, 107), (28, 107), (27, 94), (21, 83), (13, 80))
    p.lantern(14, 79)

    p.quarter(0, 1)  # calm, from behind
    p.block(TIGHTS, (57, 100), (70, 100), (70, 110), (57, 110)); p.boot(70, GROUND); p.block(TIGHTS, (71, 100), (84, 100), (84, 110), (72, 110)); p.boot(86, GROUND)
    p.block(CAPE, (52, 60), (60, 54), (82, 54), (91, 60), (94, 82), (99, 110), (86, 107), (72, 112), (58, 108), (45, 111), (50, 84))
    p.head_back(72, 56)
    p.block(CAPE, (54, 60), (60, 66), (52, 76), (40, 70), (36, 62), (43, 59), (50, 66)); p.block(CAPE, (90, 60), (84, 66), (92, 76), (104, 70), (109, 62), (102, 59), (94, 66))
    p.block(WOOD, (24, 55), (120, 55), (120, 59), (24, 59)); p.block(WOOD, (14, 50), (21, 49), (28, 55), (26, 60), (20, 54), (14, 54))
    p.lantern(15, 53)
    for x in (40, 105): p.block(SKIN, (x - 3, 54), (x + 2, 53), (x + 3, 59), (x + 1, 64), (x - 2, 64), (x - 4, 59))

    p.quarter(1, 1)  # win
    p.block(CAPE, (74, 59), (86, 60), (100, 72), (112, 82), (121, 94), (112, 98), (106, 106), (94, 102), (84, 88))
    p.block(TIGHTS, (74, 96), (88, 96), (88, 111), (76, 111)); p.boot(90, GROUND); p.block(TIGHTS, (62, 96), (77, 96), (74, 111), (62, 111)); p.boot(74, GROUND)
    p.block(TUNIC, (64, 57), (84, 57), (84, 79), (93, 101), (60, 101), (67, 79))
    p.block(WOOD, (43, 14), (47, 14), (47, GROUND), (43, GROUND)); p.block(WOOD, (27, 6), (38, 5), (47, 12), (47, 20), (43, 20), (36, 9), (27, 10))
    p.lantern(28, 9)
    p.head(74, 58, -8)
    p.block(CAPE, (64, 60), (74, 63), (70, 75), (58, 82), (50, 81), (51, 74), (60, 71)); p.block(CAPE, (80, 60), (87, 64), (84, 78), (66, 86), (54, 87), (54, 81), (72, 77))
    p.fist(48, 77); p.fist(49, 84)
    return p.a


PLANS = dict(motion_a=motion_a, motion_b=motion_b, motion_c=motion_c)
if __name__ == '__main__':
    a = PLANS[sys.argv[1]]()
    cv2.imwrite(sys.argv[2], cv2.resize(a[..., ::-1], (2048, 2048), interpolation=cv2.INTER_NEAREST))
