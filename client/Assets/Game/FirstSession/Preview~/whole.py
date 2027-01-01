"""Halden (u14) from head to foot, for pages on which several heroes stand side by side (T-266). Everybody else stands there as figure_<unit>; his is a painting in an arch.
  tools/art/post/run.sh makes the environment; then from the root of the repo:  <its python> client/Assets/Game/FirstSession/Preview~/whole.py
Nothing is bought, downloaded or painted: the body comes out of the key picture that we own (art-src/units/u01/still/key_u14), with GrabCut (Rother and others, 2004, in OpenCV) and edges that were traced by eye.
The great ring behind him stays behind. His raised hand has five fingers and no thumb (Art/Heroes/Paint~/frame.py), so the light that he calls shines there and covers it.
"""
import os
import cv2
import numpy as np
from PIL import Image
KEY = 'art-src/units/u01/still/key_u14/level-0-1/generated.png'
OUT = 'client/Assets/Game/FirstSession/Resources/Looks/Plain/Pictures/whole_u14.png'
W, H, FOOT = 1050, 1694, 1600  # the frame of Art/Heroes/Paint~/frame.py, and the line on which all stand
# All places in a picture 700 wide. Somewhere in here he is,
MAY = [(318, 122), (345, 124), (372, 136), (385, 165), (392, 190), (430, 190), (455, 160), (458, 138), (455, 118), (452, 92), (470, 82), (488, 70), (510, 66), (520, 80), (508, 105), (508, 130), (516, 160), (512, 200), (500, 212), (470, 232), (520, 228), (560, 240), (592, 280), (592, 345), (560, 392), (530, 396), (470, 362), (440, 362),
       (432, 375), (450, 430), (490, 500), (512, 546), (555, 598), (605, 638), (655, 690), (655, 704), (622, 738), (600, 788), (558, 822), (552, 822), (520, 760), (480, 760), (482, 800), (500, 870), (506, 915), (462, 922), (440, 885), (440, 830), (400, 715), (320, 722), (326, 790), (324, 835), (290, 856), (222, 868), (212, 856),
       (240, 830), (272, 795), (276, 740), (230, 752), (180, 775), (180, 820), (160, 815), (150, 740), (180, 610), (235, 520), (205, 505), (160, 560), (162, 640), (120, 665), (60, 735), (8, 792), (2, 784), (50, 680), (62, 620), (66, 592), (120, 600), (160, 530), (180, 495), (182, 465), (200, 440), (196, 420), (240, 330), (256, 295),
       (258, 250), (300, 230), (296, 205), (302, 150)]
# and this is he for sure: his body, and the white coat on the white ground.
IS = [[(320, 140), (350, 135), (372, 150), (375, 200), (340, 222), (312, 180)], [(300, 260), (420, 215), (440, 240), (400, 330), (430, 420), (470, 560), (300, 480), (260, 460), (290, 370)], [(475, 190), (490, 160), (500, 190), (460, 215)], [(285, 500), (330, 500), (310, 780), (285, 780)], [(370, 500), (420, 560), (470, 860), (455, 880), (400, 690)],
      [(210, 470), (225, 455), (215, 480), (145, 585), (135, 580)], [(402, 212), (428, 197), (440, 198), (444, 205), (438, 214), (422, 222), (412, 238), (405, 225)],
      [(412, 318), (414, 375), (429, 410), (444, 440), (464, 468), (484, 505), (506, 548), (528, 578), (549, 600), (578, 620), (598, 640), (620, 662), (638, 684), (647, 697), (638, 711), (614, 735), (608, 757), (593, 782), (558, 814), (553, 800), (533, 735), (490, 640), (440, 520), (400, 430)],
      [(183, 745), (210, 690), (240, 600), (278, 600), (279, 722), (244, 725), (241, 744), (200, 756), (183, 765)], [(325, 600), (396, 610), (398, 694), (380, 698), (350, 715), (330, 712)], [(440, 610), (500, 680), (526, 721), (500, 729), (486, 724), (474, 695), (462, 690)],
      [(10, 783), (48, 715), (86, 654), (102, 622), (114, 606), (128, 606), (130, 622), (108, 655), (44, 742)]]
# Here the ground looks through.
NOT = [[(463, 696), (468, 696), (473, 702), (481, 720), (490, 730), (500, 733), (530, 724), (545, 792), (556, 820), (488, 850), (482, 815), (475, 780), (467, 735)], [(331, 719), (347, 721), (354, 717), (380, 703), (399, 699), (404, 706), (411, 720), (420, 740), (426, 760), (434, 782), (436, 801), (439, 822), (445, 845), (447, 875), (452, 903), (430, 906), (327, 880), (323, 800), (321, 780), (324, 740)],
       [(180, 772), (200, 761), (243, 750), (246, 728), (277, 727), (279, 740), (278, 768), (274, 785), (275, 800), (262, 812), (200, 840)], [(417, 322), (426, 322), (420, 348), (415, 352)], [(528, 400), (600, 380), (600, 420), (540, 420)]]
# The head of the spear, the back of his head, his collar and the cord on the shoulder, his elbow and the lock over it: gold and grey like the ring and the light behind them, so traced and not guessed.
IS += [[(174, 540), (172, 551), (163, 554), (161, 562), (156, 567), (153, 574), (153, 581), (150, 585), (151, 590), (146, 593), (143, 600), (143, 608), (146, 611), (150, 609), (152, 614), (148, 618), (145, 622), (144, 628), (147, 632), (150, 630), (154, 632), (147, 644), (133, 658), (136, 648), (136, 637), (131, 632), (126, 633), (116, 646), (104, 662), (88, 685), (75, 700),
        (50, 696), (62, 676), (75, 655), (85, 636), (92, 622), (93, 615), (89, 612), (81, 614), (72, 619), (66, 625), (69, 617), (75, 606), (83, 596), (86, 598), (86, 601), (91, 603), (96, 601), (99, 596), (100, 590), (105, 589), (108, 592), (114, 592), (121, 587), (125, 582), (125, 578), (131, 577), (133, 569), (140, 567), (146, 563), (147, 555), (151, 553), (155, 549), (155, 540)],
       [(340, 128), (351, 129.5), (365, 134.5), (374.5, 145), (380.5, 158), (385, 168), (388, 178), (396, 188), (406, 195), (417, 200), (410, 206), (398, 212), (385, 195), (375, 170), (360, 140)],
       [(362, 212), (388, 202), (391, 210), (395, 216), (410, 207), (412, 213), (398, 222), (380, 225)], [(470, 210), (499, 210), (496, 222), (495, 229), (492, 234), (486, 239), (470, 236)],
       [(515, 254), (530, 241), (545, 234), (556, 232), (567, 234), (576, 238), (583, 245), (586, 252), (583, 259), (576, 264), (581, 255), (580, 248), (574, 240), (565, 236), (554, 236), (545, 241), (535, 250), (520, 258)],
       [(545, 254), (560, 260), (570, 266), (577, 275), (577, 283), (572, 292), (567, 292), (571, 288), (573, 280), (569, 271), (562, 263)], [(434, 310), (442, 317), (445, 333), (443, 343), (436, 356), (433, 356), (440, 343), (440, 333), (436, 320)]]
# Between the two edges of the spear, and between the locks of his hair.
NOT += [[(93, 650), (85, 661), (63, 697), (51, 716), (53, 716), (59, 703), (78, 677), (96, 650)], [(486, 284), (512, 284), (520, 288), (508, 292), (499, 293)], [(508, 295), (521, 290), (530, 294), (539, 300), (525, 300), (512, 297)], [(546, 284), (560, 283), (562, 288), (559, 292), (554, 291)],
        [(563, 266), (567, 271), (570, 279), (568, 281), (566, 271)], [(568, 284), (570, 285), (568, 289), (566, 290)], [(537, 244), (547, 237), (548, 248), (542, 246)], [(551, 239), (558, 237), (566, 238), (556, 245), (552, 248)], [(444, 319), (452, 322), (463, 325), (465, 334), (458, 332), (448, 330), (444, 326)], [(488, 330), (500, 330), (506, 335), (508, 342), (505, 348), (500, 348), (492, 343), (487, 336)],
        [(533, 342), (538, 348), (540, 355), (537, 361), (536, 352)], [(524, 240), (535, 235), (527, 243)], [(488, 240), (505, 236), (520, 234), (523, 240), (505, 244), (494, 245)], [(302, 185), (306, 190), (309, 199), (306, 203), (301, 195)],
        [(311, 203), (314, 205), (315, 222), (311, 226), (309, 234), (307, 236), (304, 228), (304, 218), (307, 210)], [(320, 212), (324, 221), (321, 222), (319, 218)], [(429, 310), (435, 320), (436, 326), (424, 326), (424, 320)]]
# The pale ground that is left beside his legs and along the hem: here whatever is as light as it and hangs together with the outside goes.
PALE = [[(388, 634), (412, 634), (412, 712), (399.5, 712), (399.5, 700), (397.5, 682), (393.5, 659), (388.5, 646), (388, 634)], [(405, 712), (452, 712), (462, 880), (420, 880), (405, 760)], [(518, 712), (533, 722), (548, 764), (562, 816), (545, 832), (518, 760)]]
# The dust of the ring, which stayed behind, across his legs and his coat: from here to there, so far to both sides. Not on the golden hems, where it is gold on gold.
DUST, WIDE = [(330, 603), (420, 578), (455, 566), (515, 544)], 17
THICK = 12
HEMS = [[(405, 512), (413, 512), (417, 555), (422, 566), (427, 592), (433, 615), (425, 615), (419, 592), (413, 568)], [(429, 512), (436, 512), (462, 563), (472, 582), (487, 611), (478, 611), (463, 582), (454, 563)],
        [(342, 573), (345, 573), (348, 620), (340, 620)], [(318, 560), (327, 560), (327, 625), (318, 625)]]
SPOTS = [[(505, 684), (514, 684), (516, 694), (505, 694)], [(440, 592), (462, 592), (462, 645), (440, 645)], [(385, 560), (405, 560), (405, 590), (385, 590)]]
SOLE, HAND = 915, (488, 103)


def clean(a, k):
    """His clothes without the dust: each grain is warmer than the cloth round it, and the cloth closes over it."""
    at = lambda p: [np.round(np.array(p) * k).astype('i4')]; near, hems = np.zeros(a.shape[:2], 'u1'), np.zeros(a.shape[:2], 'u1')
    cv2.polylines(near, at(DUST), False, 1, round(2 * WIDE * k))
    for p in SPOTS: cv2.fillPoly(near, at(p), 1)
    for p in HEMS: cv2.fillPoly(hems, at(p), 1)
    cloth = cv2.medianBlur(a, 121).astype('f4'); b = a.astype('f4'); warm = (b[..., 2] - b[..., 0]) - (cloth[..., 2] - cloth[..., 0])
    grain = (near > 0) & (hems == 0) & (warm > 14) & ((b[..., 2] > cloth[..., 2] + 8) | (cloth.min(-1) > 120))
    a = cv2.inpaint(a, cv2.dilate(grain.astype('u1'), np.ones((5, 5), 'u1')), 6, cv2.INPAINT_TELEA)
    # From his leg to the edge of the coat it lies so thick that no cloth is left between the grains: there the cloth above and below it meet, along the fall of the hem.
    yy, xx = np.mgrid[round(525 * k):round(600 * k), round(421 * k):round(516 * k)].astype('f4'); u, v = xx / k, yy / k
    line = np.interp(u, [p[0] for p in DUST], [p[1] for p in DUST]); lean = np.interp(u, [424, 458], [.15, .52]); far = THICK * np.clip(np.minimum((u - 421) / 3, (516 - u) / 8), 0, 1); t = v - line
    soft = cv2.GaussianBlur(a, (0, 0), 3)
    def beyond(to): return cv2.remap(soft, ((u + (to - t) * lean) * k).astype('f4'), ((v + to - t) * k).astype('f4'), cv2.INTER_LINEAR).astype('f4')
    part = np.clip((t + far) / np.maximum(2 * far, .1), 0, 1)[..., None]; fill = beyond(-far) * (1 - part) + beyond(far) * part
    box = np.s_[round(525 * k):round(600 * k), round(421 * k):round(516 * k)]
    there = np.clip((far - np.abs(t)) / 1.5, 0, 1) * (1 - cv2.GaussianBlur(hems.astype('f4'), (0, 0), 1.2)[box]); there = np.where(hems[box] > 0, 0, there)[..., None]
    a[box] = (fill * there + a[box] * (1 - there)).round().astype('u1')
    return a


def cut():
    """He alone, color and how solid, in the size of the key picture."""
    a = cv2.imread(KEY); k = a.shape[1] / 700; to = lambda p: [np.round(np.array(p) * k / 2).astype('i4')]
    small = cv2.resize(a, None, fx=.5, fy=.5, interpolation=cv2.INTER_AREA); m = np.full(small.shape[:2], cv2.GC_BGD, 'u1')
    cv2.fillPoly(m, to(MAY), cv2.GC_PR_FGD)
    for p in IS: cv2.fillPoly(m, to(p), cv2.GC_FGD)
    for p in NOT: cv2.fillPoly(m, to(p), cv2.GC_BGD)
    cv2.setRNGSeed(1); cv2.grabCut(small, m, None, np.zeros((1, 65)), np.zeros((1, 65)), 6, cv2.GC_INIT_WITH_MASK)
    f = ((m == cv2.GC_FGD) | (m == cv2.GC_PR_FGD)).astype('u1')
    here = np.zeros_like(f)
    for p in PALE: cv2.fillPoly(here, to(p), 1)
    n, l = cv2.connectedComponents(((here > 0) & (f > 0) & (small.min(-1) > 165)).astype('u1')); beside = np.unique(l[cv2.dilate(1 - f, np.ones((5, 5), 'u1')) > 0])
    f[np.isin(l, beside[beside > 0])] = 0
    _, l, s, _ = cv2.connectedComponentsWithStats(f); f = (l == 1 + np.argmax(s[1:, 4])).astype('f4')
    # A little inside the dark line that runs round him, and soft there: so nothing of the light ground comes along.
    al = np.clip((cv2.GaussianBlur(f, (0, 0), 1.6) - .5) * 2.2, 0, 1)
    a = clean(a, k)
    return a[..., ::-1].astype('f4'), cv2.resize(al, (a.shape[1], a.shape[0]), interpolation=cv2.INTER_CUBIC).clip(0, 1)


# In the finished picture: along the shaft, under the two hooks, and in the slit of the blade.
THERE = [[(318, 984), (338, 984), (300, 1046), (262, 1112), (250, 1100), (285, 1040)], [(128, 1135), (190, 1135), (190, 1162), (128, 1166)], [(215, 1160), (262, 1160), (262, 1190), (215, 1190)], [(160, 1196), (190, 1196), (116, 1304), (98, 1304)]]


def peel(o):
    """What lies outside his dark outline and is pale is the ground: pixel by pixel it goes, until the outline is the outside. Only at the spear: his hair, his glove and his coat are pale themselves (the measure "line" of tools/art/post/cutouts.py)."""
    first = o[..., 3].copy()
    here = np.zeros(first.shape, 'u1')
    for p in THERE: cv2.fillPoly(here, [np.array(p, 'i4')], 1)
    for _ in range(3):
        deep = cv2.distanceTransform((o[..., 3] > 110).astype('u1'), cv2.DIST_L2, 5); c = o[..., :3]; lum = c @ np.array([.2126, .7152, .0722], 'f4')
        dark = cv2.erode(np.where(deep >= 2.2, lum, 999).astype('f4'), np.ones((9, 9)))
        pale = (here > 0) & (deep < 2.2) & (o[..., 3] > 0) & (c.max(-1) - c.min(-1) < 48) & (lum > 105) & (lum - dark > 65) & (dark < 900)
        o[..., 3] = np.where(pale, 0, o[..., 3])
    gone = cv2.dilate((first > o[..., 3] + 40).astype('u1'), np.ones((5, 5), 'u1')) > 0
    o[..., 3] = np.where(gone, np.minimum(first, np.clip((cv2.GaussianBlur(o[..., 3], (0, 0), .9) - 70) * 1.5, 0, 255)), o[..., 3]); return o


def main():
    rgb, al = cut(); k = rgb.shape[1] / 700
    # As large as the others: 1400 of the frame is a key picture's height.
    scale = 1400 / rgb.shape[0]; x, y = W / 2 - 330 * k * scale, FOOT - SOLE * k * scale
    M = np.array([[scale, 0, x], [0, scale, y]], 'f4'); pre = np.dstack([rgb * al[..., None], al * 255]); pre = cv2.GaussianBlur(pre, (0, 0), .45 / scale)
    o = cv2.warpAffine(pre, M, (W, H), flags=cv2.INTER_LINEAR, borderValue=(0, 0, 0, 0)); o[..., :3] = np.where(o[..., 3:] > .5, o[..., :3] * 255 / np.maximum(o[..., 3:], .5), 0)
    o = peel(o)
    # The light in his hand: a white heart, gold round it, and at zero long before it ends.
    hx, hy = HAND[0] * k * scale + x, HAND[1] * k * scale + y; yy, xx = np.mgrid[0:H, 0:W].astype('f4'); r = np.hypot(xx - hx, yy - hy)
    star = np.exp(-(np.abs((xx - hx) * (yy - hy)) / 260)) * np.clip(1 - r / 170, 0, 1) ** 1.5
    heart = np.clip(1.25 * np.exp(-(r / 62) ** 4), 0, 1); glow = np.clip(1 - r / 190, 0, 1) ** 2 * .75; light = np.maximum(np.maximum(heart, glow), star)
    warm = np.clip(np.exp(-(r / 72) ** 2) + star * .7, 0, 1)[..., None]; color = np.array([255, 196, 84], 'f4') * (1 - warm) + np.array([255, 250, 226], 'f4') * warm
    under = o[..., 3] / 255; out = light + under * (1 - light); grain = np.random.default_rng(14).uniform(-.5, .5, (H, W))
    c = (color * light[..., None] + o[..., :3] * (under * (1 - light))[..., None]) / np.maximum(out, 1e-3)[..., None]
    both = np.dstack([c, np.where(out > 0, out * 255 + grain * (light > 0) * (out < .98), 0)]).clip(0, 255).round().astype('u1'); both[both[..., 3] == 0] = 0
    os.makedirs(os.path.dirname(OUT), exist_ok=True); Image.fromarray(both).save(OUT, optimize=True); print(OUT, both.shape, Image.fromarray(both[..., 3]).point(lambda v: 255 * (v > 128)).getbbox())


if __name__ == '__main__': main()
