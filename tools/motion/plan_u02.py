"""The rough plan of poses that goes along with a bought sheet of Maren as picture 2: flat blocks of color, drawn here, costs nothing.
  run.sh plan_u02.py motion_a out.png      2048 x 2048, one square of the art is 8 x 8 pixels
The seller copies the shapes he sees (art-src/worlds/README.md): every limb is one outline that tapers, no tubes, no joints, and the hands are closed round what they hold."""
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
        self.block(HAIR, *put((104, 150), (109, 139), (118, 133), (129, 133), (138, 139), (143, 150), (140, 164), (133, 170), (122, 168), (110, 172), (105, 163)))
        self.block(SKIN, *put((112, 149), (123, 140), (129, 149), (128, 160), (122, 165), (115, 162), (112, 156)))
        self.block(LINE, *put(*(((120, 153), (126, 152), (126, 153), (120, 154)) if shut else ((121, 149), (125, 149), (125, 153), (121, 153)))), line=False)

    def lantern(self, x, y, k=1.):
        """x, y: the hook it hangs on. Always straight down."""
        put = lambda *ps: [(x + a * k, y + b * k) for a, b in ps]
        self.block(GOLD, *put((-3, 0), (3, 0), (6, 5), (-6, 5)))
        self.block(WATER, *put((-11, 9), (11, 9), (11, 22), (6, 32), (-6, 32), (-11, 22)))
        self.block(GOLD, *put((-13, 5), (13, 5), (12, 10), (-12, 10)))
        self.block(GOLD, *put((-7, 30), (7, 30), (0, 41)))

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


PLANS = dict(motion_a=motion_a)
if __name__ == '__main__':
    a = PLANS[sys.argv[1]]()
    cv2.imwrite(sys.argv[2], cv2.resize(a[..., ::-1], (2048, 2048), interpolation=cv2.INTER_NEAREST))
