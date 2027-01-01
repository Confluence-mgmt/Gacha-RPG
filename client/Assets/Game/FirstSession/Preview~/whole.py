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
       [(180, 772), (200, 761), (243, 750), (246, 728), (277, 727), (279, 740), (278, 768), (274, 785), (275, 800), (262, 812), (200, 840)], [(417, 322), (426, 322), (420, 348), (415, 352)], [(528, 400), (600, 380), (600, 420), (540, 420)], [(72, 616), (82, 616), (89, 630), (76, 654), (64, 652)]]
SOLE, HAND = 915, (488, 103)


def cut():
    """He alone, color and how solid, in the size of the key picture."""
    a = cv2.imread(KEY); k = a.shape[1] / 700; to = lambda p: [np.round(np.array(p) * k / 2).astype('i4')]
    small = cv2.resize(a, None, fx=.5, fy=.5, interpolation=cv2.INTER_AREA); m = np.full(small.shape[:2], cv2.GC_BGD, 'u1')
    cv2.fillPoly(m, to(MAY), cv2.GC_PR_FGD)
    for p in IS: cv2.fillPoly(m, to(p), cv2.GC_FGD)
    for p in NOT: cv2.fillPoly(m, to(p), cv2.GC_BGD)
    cv2.setRNGSeed(1); cv2.grabCut(small, m, None, np.zeros((1, 65)), np.zeros((1, 65)), 6, cv2.GC_INIT_WITH_MASK)
    f = ((m == cv2.GC_FGD) | (m == cv2.GC_PR_FGD)).astype('u1')
    _, l, s, _ = cv2.connectedComponentsWithStats(f); f = (l == 1 + np.argmax(s[1:, 4])).astype('f4')
    # A little inside the dark line that runs round him, and soft there: so nothing of the light ground comes along.
    al = np.clip((cv2.GaussianBlur(f, (0, 0), 1.6) - .5) * 2.2, 0, 1)
    return a[..., ::-1].astype('f4'), cv2.resize(al, (a.shape[1], a.shape[0]), interpolation=cv2.INTER_CUBIC).clip(0, 1)


def main():
    rgb, al = cut(); k = rgb.shape[1] / 700
    # As large as the others: 1400 of the frame is a key picture's height.
    scale = 1400 / rgb.shape[0]; x, y = W / 2 - 330 * k * scale, FOOT - SOLE * k * scale
    M = np.array([[scale, 0, x], [0, scale, y]], 'f4'); pre = np.dstack([rgb * al[..., None], al * 255]); pre = cv2.GaussianBlur(pre, (0, 0), .45 / scale)
    o = cv2.warpAffine(pre, M, (W, H), flags=cv2.INTER_LINEAR, borderValue=(0, 0, 0, 0)); o[..., :3] = np.where(o[..., 3:] > .5, o[..., :3] * 255 / np.maximum(o[..., 3:], .5), 0)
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
