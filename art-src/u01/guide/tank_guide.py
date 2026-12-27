"""The size guide for the battle still of the tank (u07): blocks of color drawn by script, 146 rows from the soles to the top of the hair
(ruling R77), a head of 42 rows, shield 128 rows high, on the canvas of 256 x 256. Rough on purpose: it says only how large and where.

python3 art-src/u01/guide/tank_guide.py <out.png>
"""
import sys

import cv2
import numpy as np

ROWS, HEAD, GROUND, BLUE = 146, 42, 232, (0, 71, 255)
k = 8
img = np.zeros((256 * k, 256 * k, 3), np.uint8)
img[:] = BLUE
top = GROUND - ROWS
line, skin, hair, fur, belt = (34, 30, 34), (226, 172, 132), (224, 204, 156), (52, 46, 50), (120, 82, 48)
green, iron, rock, moss, gold, trousers, boot = (84, 108, 52), (92, 96, 106), (126, 126, 128), (92, 116, 60), (212, 164, 74), (62, 54, 54), (74, 66, 64)


def shape(points, color, rim=1.5):
    p = np.int32([[(x * k, y * k) for x, y in points]])
    cv2.fillPoly(img, p, color)
    cv2.polylines(img, p, True, line, int(rim * k))


def ball(x, y, a, b, color):
    cv2.ellipse(img, (int(x * k), int(y * k)), (int(a * k), int(b * k)), 0, 0, 360, color, -1)
    cv2.ellipse(img, (int(x * k), int(y * k)), (int(a * k), int(b * k)), 0, 0, 360, line, int(1.5 * k))


for x in (112, 158): shape([(x - 11, 186), (x + 12, 186), (x + 13, 218), (x - 12, 218)], trousers); shape([(x - 17, 212), (x + 13, 212), (x + 13, GROUND), (x - 20, GROUND)], boot)
shape([(104, 172), (168, 172), (178, 206), (160, 200), (146, 212), (130, 202), (108, 208)], green)
shape([(94, 124), (178, 124), (170, 176), (102, 176)], skin)
shape([(102, 166), (170, 166), (171, 176), (101, 176)], belt)
shape([(84, 132), (92, 114), (122, 110), (150, 110), (182, 114), (190, 134), (160, 138), (136, 142), (108, 138)], fur)
ball(184, 146, 15, 19, skin)
shape([(176, 152), (200, 152), (206, 178), (186, 184)], iron)
ball(194, 186, 14, 12, iron)
ball(140, top + 22, 22, 22, hair)
shape([(120, top + 13), (146, top + 10), (150, top + 30), (124, top + 32)], skin)
shape([(119, top + 26), (148, top + 26), (142, top + 54), (130, top + 60), (122, top + 50)], hair)
shape([(34, 104), (44, 104), (44, 110), (54, 110), (54, 104), (64, 104), (64, 110), (76, 110), (76, 104), (88, 104), (88, 110), (100, 110), (100, 206), (68, 232), (34, 208)], iron)
shape([(42, 118), (92, 118), (92, 202), (68, 221), (42, 204)], rock)
shape([(42, 176), (92, 176), (92, 202), (68, 221), (42, 204)], moss)
for y in (130, 186): shape([(34, y), (100, y), (100, y + 7), (34, y + 7)], gold)
small = img[k // 2::k, k // 2::k]
small = np.where(np.abs(small.astype(int) - BLUE).sum(axis=2)[..., None] < 8, np.uint8(BLUE), small)
cv2.imwrite(sys.argv[1], cv2.resize(small, (2048, 2048), interpolation=cv2.INTER_NEAREST)[..., ::-1])
