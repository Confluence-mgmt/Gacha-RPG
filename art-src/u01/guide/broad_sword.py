"""The guide for the last try of the battle still: our own third try with a broader sword painted in by script.

python3 art-src/u01/guide/broad_sword.py <third try, 2048 x 2048> <out.png>
"""
import sys

import cv2
import numpy as np
from PIL import Image

big = np.asarray(Image.open(sys.argv[1]).convert("RGB"))
pic = big[4::8, 4::8].copy()  # One cell is 8 pixels.
rgb = pic.astype(int)
r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
blue = (b > 150) & (r < 90) & (g < 90)
key = np.median(pic[:20, :20].reshape(-1, 3), axis=0)
yy, xx = np.mgrid[0:256, 0:256]
POMMEL, TIP = np.array([91.0, 182.0]), np.array([177.0, 135.0])
way = (TIP - POMMEL) / np.linalg.norm(TIP - POMMEL)
near = np.abs((xx - POMMEL[0]) * way[1] - (yy - POMMEL[1]) * way[0]) < 11
hair = (r > 90) & (g < r * .62) & (b < 90) & (yy < 170) & (xx < 150)
hand = (xx >= 102) & (xx <= 111) & (yy >= 169) & (yy <= 185) & ~blue
out = near & ~hair & ~hand & ((xx < 112) | (xx > 143)) & (yy < 188)
body = ~blue & ~out
k, side, at = 8, np.array([-way[1], way[0]]), np.array([106.0, 174.0])
img = np.zeros((2048, 2048, 4), np.uint8)


def shape(points, color): cv2.fillPoly(img, [np.int32([(at + (u - 14) * way + v * side) * k for u, v in points])], (*color, 255))


line, steel, dark, clay, shade = (52, 40, 44), (222, 230, 236), (146, 156, 172), (206, 184, 152), (156, 130, 104)
gold, deep, black, fire = (236, 182, 70), (166, 108, 36), (40, 34, 34), (255, 120, 20)
shape([(20, -11), (88, -11), (105, 0), (88, 11), (20, 11)], line)
shape([(20, -13), (76, -13), (80, 0), (77, 13), (20, 13)], line)
shape([(22, -10), (88, -10), (103, 0), (88, 10), (22, 10)], steel)
shape([(22, 0), (103, 0), (88, 10), (22, 10)], dark)
shape([(22, -12), (75, -12), (69, -6), (78, -1), (70, 4), (76, 12), (22, 12)], clay)
shape([(22, 2), (74, 2), (70, 4), (76, 12), (22, 12)], shade)
for u, v in ((26, -7), (46, 4), (64, -8), (62, 5)): shape([(u, v), (u + 5, v + 3), (u + 11, v), (u + 11, v + 1.4), (u + 5, v + 4.6), (u, v + 1.4)], fire)
for u in (36, 57): shape([(u, -14), (u + 4, -14), (u + 4, 14), (u, 14)], gold); shape([(u, 3), (u + 4, 3), (u + 4, 14), (u, 14)], deep)
shape([(3, -2.4), (18, -2.4), (18, 2.4), (3, 2.4)], black)
shape([(17, -14), (21, -14), (21, 14), (17, 14)], gold)
shape([(-2, 0), (2, -4), (6, 0), (2, 4)], gold)
sword = img[4::8, 4::8]
done = np.tile(np.uint8(key), (256, 256, 1))
done[sword[..., 3] > 0] = sword[sword[..., 3] > 0][:, :3]
done[body] = pic[body]
Image.fromarray(done).resize((2048, 2048), Image.NEAREST).save(sys.argv[2])
