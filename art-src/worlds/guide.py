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
    """Each limb is one outline from shoulder or hip to hand or sole, narrow at wrist and ankle, as in hound(): from tubes with balls the seller makes tubes with balls."""
    p = Foe("green")
    p.shape([(132, 144), (160, 148), (174, 176), (188, 214), (177, 211), (170, 221), (158, 212), (142, 204)], DARK)   # cloak
    p.shape([(131, 184), (153, 184), (160, 197), (158, 210), (158, 221), (163, 227), (163, 232), (134, 232), (134, 227), (143, 221), (142, 210), (134, 198)], DARK)  # leg behind
    p.shape([(103, 184), (130, 184), (132, 197), (125, 209), (124, 221), (128, 227), (128, 232), (94, 232), (94, 227), (106, 220), (106, 208), (99, 196)], RED)      # leg in front
    p.shape([(98, 150), (112, 142), (146, 142), (162, 150), (160, 166), (151, 178), (157, 192), (146, 198), (129, 193), (110, 198), (99, 192), (106, 178), (98, 166)], RED)  # chest, waist, skirt of plates
    p.shape([(106, 175), (152, 175), (153, 180), (105, 180)], SOOT)                                 # belt
    p.shape([(152, 148), (168, 150), (177, 162), (176, 176), (166, 186), (151, 192), (142, 189), (142, 180), (155, 176), (161, 169), (154, 162)], RED)
    p.shape([(143, 153), (150, 142), (162, 140), (173, 147), (178, 160), (161, 157), (146, 163)], RED)
    p.shape([(145, 171), (157, 183), (213, 125), (217, 107), (201, 113)], STEEL, 2)                 # the blade lies on the shoulder
    p.bar((149, 177), (124, 202), 5, BLACK)
    p.shape([(142, 168), (147, 165), (162, 180), (157, 185)], GOLD)
    p.shape([(94, 148), (110, 150), (112, 162), (105, 173), (111, 181), (126, 186), (131, 194), (125, 200), (110, 197), (94, 188), (86, 174), (87, 160)], RED)
    p.shape([(136, 181), (145, 178), (151, 185), (147, 192), (139, 192)], SOOT)                     # gloves on the grip
    p.shape([(122, 188), (131, 187), (136, 194), (131, 201), (123, 199)], SOOT)
    p.shape([(84, 159), (87, 147), (98, 140), (110, 142), (117, 152), (114, 163), (99, 158)], RED)   # shoulder plates
    p.shape([(112, 126), (118, 115), (130, 110), (142, 113), (149, 124), (149, 138), (142, 148), (128, 151), (113, 147), (106, 138)], RED)  # closed helmet
    p.shape([(107, 129), (129, 126), (130, 131), (107, 135)], EMBER)
    p.shape([(121, 113), (127, 102), (142, 102), (155, 112), (158, 126), (149, 121), (140, 112)], BLACK)  # ridge
    return p


BODIES = {"hound": hound, "hound_moves_a": hound_moves_a, "hound_moves_b": hound_moves_b, "shield": shield, "mage": mage, "knight": knight}

if __name__ == "__main__":
    out = Path(sys.argv[1])
    out.mkdir(parents=True)
    for name, draw in BODIES.items(): cv2.imwrite(str(out / f"{name}.png"), np.ascontiguousarray(draw().picture()))
