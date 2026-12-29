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

RED, DARK, SOOT, EMBER, CLOTH = (168, 30, 40), (104, 22, 34), (70, 60, 72), (255, 150, 40), (92, 70, 96)
# From the highest pixel of the body to the lowest, weapon and crest not counted. A usual hero has 104.
ROWS = {"hound": 78, "shield": 108, "mage": 104, "knight": 122}
HOVERS = {"mage": 12}  # so many rows of air under the lowest rag of the robe


class Foe(Plan):
    """Drawn facing left, as the tools beside it do, then turned to the right."""

    def picture(self): return super().picture()[:, ::-1]


def hound():
    p = Foe("green")
    top = GROUND - ROWS["hound"]
    p.shape([(172, 172), (190, 170), (206, 158), (210, 163), (196, 178), (176, 182)], SOOT)         # tail
    for x, color in ((116, BLACK), (166, BLACK), (100, SOOT), (178, SOOT)):                       # the two far legs first, darker
        if x < 140:                                                                               # front: straight, a wrist low down
            p.bar((x + 2, 190), (x, 216), 10, color); p.bar((x, 216), (x, GROUND - 5), 7, color)
        else:                                                                                     # behind: thigh forward, hock back
            p.shape([(x - 14, 176), (x + 8, 174), (x + 4, 200), (x - 8, 206)], color)
            p.bar((x - 4, 200), (x + 8, 213), 7, color); p.bar((x + 8, 213), (x + 3, GROUND - 5), 6, color)
        p.shape([(x - 10, GROUND - 6), (x + 5, GROUND - 6), (x + 5, GROUND), (x - 11, GROUND)], color)
    p.shape([(88, 172), (110, 162), (174, 168), (186, 180), (170, 192), (146, 192), (118, 206), (94, 202)], SOOT)  # deep chest, drawn in belly
    p.shape([(94, 168), (112, 158), (178, 166), (186, 180), (150, 184), (120, 192), (98, 188)], RED)   # plate on the back
    p.shape([(104, 158), (92, 156), (74, 178), (88, 194), (104, 186)], SOOT)                        # neck
    p.shape([(94, 160), (106, 163), (100, 190), (86, 189)], EMBER)                                  # burning collar
    p.shape([(92, top), (97, 168), (86, 184), (58, 187), (48, 178), (66, 166), (76, 160), (82, 162)], RED)  # head in a plate, one pointed ear up
    p.shape([(54, 182), (80, 180), (76, 191), (58, 193)], SOOT)                                     # jaw
    p.ball(73, 170, 2.5, 2, EMBER)
    return p


def shield():
    p = Foe("green")
    top = GROUND - ROWS["shield"]
    p.body(top + 4, 34, 24, SOOT, BLACK, SOOT, DARK, 13, 15)
    p.ball(130, top + 19, 18, 19, SOOT)                                                             # iron hat
    p.shape([(108, top + 16), (150, top + 14), (154, top + 21), (104, top + 23)], RED)
    p.shape([(112, top + 26), (128, top + 25), (128, top + 29), (112, top + 30)], EMBER)            # slit of the eyes
    p.arm((150, 172), (164, 188), (152, 202), 13, SOOT, STEEL)                                      # the hand behind: a short mace
    p.bar((152, 202), (182, 182), 4, BLACK); p.ball(186, 179, 8, 8, STEEL)
    p.shape([(72, 142), (118, 138), (122, 228), (96, GROUND), (70, 226)], RED, 2.5)                 # the tower shield, as high as his chin
    p.shape([(79, 149), (112, 146), (115, 220), (96, 224), (77, 219)], DARK)
    p.shape([(91, 146), (100, 145), (102, 224), (92, 224)], EMBER)                                  # red hot in the middle
    return p


def mage():
    p = Foe("green")
    low = GROUND - HOVERS["mage"]
    top = low - ROWS["mage"]
    p.shape([(108, 160), (150, 160), (170, 206), (160, low - 4), (150, 208), (140, low), (128, 206), (116, low - 2), (108, 204), (98, low - 8), (100, 190)], CLOTH)
    p.shape([(98, low - 8), (108, 204), (116, low - 2), (128, 206), (140, low), (150, 208), (160, low - 4), (156, 200), (102, 198)], EMBER)  # the hem glows
    p.shape([(106, 156), (152, 156), (146, 184), (112, 184)], CLOTH)
    p.shape([(122, 156), (134, 156), (138, 200), (118, 200)], RED)
    p.shape([(130, top), (152, 142), (150, 162), (112, 164), (106, 142), (116, 126)], CLOTH)         # hood
    p.shape([(108, 140), (128, 136), (130, 156), (114, 158)], BLACK)                                # no face, two eyes
    p.ball(114, 147, 2.5, 2.5, EMBER); p.ball(123, 146, 2.5, 2.5, EMBER)
    p.arm((146, 164), (158, 180), (150, 194), 12, CLOTH, STEEL)
    p.arm((112, 166), (96, 178), (78, 170), 12, CLOTH, STEEL)                                       # the hand in front holds the staff
    p.bar((80, 108), (74, 214), 4, BLACK); p.shape([(70, 108), (80, 92), (90, 106), (80, 120)], EMBER)
    return p


def knight():
    p = Foe("green")
    top = GROUND - ROWS["knight"]
    p.shape([(134, 150), (156, 152), (184, 222), (150, 214)], DARK)                                 # cloak
    p.body(top + 6, 38, 27, RED, DARK, RED, DARK, 15, 17)
    p.shape([(102, 180), (154, 180), (160, 198), (146, 202), (128, 196), (110, 202), (96, 198)], RED)
    p.ball(98, 156, 14, 11, RED); p.ball(158, 156, 14, 11, RED)
    p.ball(128, top + 21, 18, 20, RED)                                                             # closed helmet
    p.shape([(108, top + 19), (130, top + 17), (130, top + 22), (108, top + 24)], EMBER)
    p.shape([(126, top + 1), (138, top - 5), (152, top + 14), (142, top + 18)], BLACK)               # ridge
    p.arm((158, 162), (166, 182), (146, 194), 14, RED, SOOT)
    p.arm((98, 162), (96, 182), (116, 192), 14, RED, SOOT)
    p.bar((112, 196), (168, 178), 5, BLACK)                                                        # grip in both fists, blade back over the shoulder
    p.shape([(166, 170), (218, 118), (232, 116), (230, 130), (180, 184)], STEEL, 2)
    p.shape([(160, 170), (170, 188), (175, 185), (165, 167)], GOLD)
    return p


BODIES = {"hound": hound, "shield": shield, "mage": mage, "knight": knight}

if __name__ == "__main__":
    out = Path(sys.argv[1])
    out.mkdir(parents=True)
    for name, draw in BODIES.items(): cv2.imwrite(str(out / f"{name}.png"), np.ascontiguousarray(draw().picture()))
