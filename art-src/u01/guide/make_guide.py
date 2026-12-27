"""The size guide for the battle still: our own first try, shrunk to 104 rows with a head of 38, on the canvas of 256 x 256.

Rough on purpose. It only says where she stands and how large head and body are. Run once:
python3 art-src/u01/guide/make_guide.py <first try as read by tools/art/post, png> <out.png>
"""
import sys

import cv2
import numpy as np
from PIL import Image

WHOLE, HEAD, BLUE = 104, 38, (0, 0, 255)

src = Image.open(sys.argv[1]).convert("RGBA")
a = np.asarray(src).copy()
rgb = a[..., :3].astype(int)
on = a[..., 3] > 0
# The head is what is red hair or skin and all between, above the collar.
hair = on & (rgb[..., 0] > 110) & (rgb[..., 0] > rgb[..., 1] * 1.7) & (rgb[..., 2] < 90)
top = int(np.flatnonzero(hair[:, 100:].sum(axis=1) > 6)[0])
soles = int(np.flatnonzero(on.any(axis=1))[-1]) + 1
high = soles - top
chin = top + round(high * .255)
print("hair", top, "chin", chin, "soles", soles)
cols = np.flatnonzero(hair[top:chin].sum(axis=0) > 2)
left, right = int(cols[0]), int(cols[-1]) + 1
skin = on & (rgb.sum(axis=2) > 480) & (rgb[..., 0] > rgb[..., 2] + 50)
closed = cv2.morphologyEx((hair | skin).astype(np.uint8)[top:chin + 4, left:right], cv2.MORPH_OPEN, np.ones((2, 2), np.uint8))
closed = cv2.morphologyEx(closed, cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8))
count, parts, stats, _ = cv2.connectedComponentsWithStats(closed)
part = a[top:chin + 4, left:right].copy()
part[parts != 1 + int(stats[1:, cv2.CC_STAT_AREA].argmax()), 3] = 0
head = Image.fromarray(part)
# The old sword goes out of the body, all but the hand. A new one, as long as she is high and nearly as broad as her chest, is drawn below.
box = src.getbbox()
pommel, tip = np.array([box[0], box[1] + 95.0]), np.array([box[0] + 174.0, box[1]])
hand = pommel + .2 * (tip - pommel)
way = (tip - pommel) / np.linalg.norm(tip - pommel)
yy, xx = np.mgrid[0:a.shape[0], 0:a.shape[1]]
band = np.abs((xx - pommel[0]) * way[1] - (yy - pommel[1]) * way[0]) < 22
cloth = (rgb[..., 0] > 130) & (rgb[..., 1] < 70)
a[band & ~skin & ~cloth & ((xx < 98) | (xx > 158)), 3] = 0
src = Image.fromarray(a)


def draw_sword(at):
    """Drawn eight times as large with its hand at `at`, shrunk again: a picture of 256 x 256 with clear pixels."""
    k, side = 8, np.array([-way[1], way[0]])
    img = np.zeros((256 * k, 256 * k, 4), np.uint8)
    def shape(points, color): cv2.fillPoly(img, [np.int32([(at + (u - 16) * way + v * side) * k for u, v in points])], (*color, 255))
    steel, dark, clay, shade, gold, black, fire = (205, 214, 222), (140, 150, 165), (196, 172, 140), (150, 124, 98), (226, 170, 60), (40, 34, 34), (255, 120, 20)
    shape([(24, -9), (90, -9), (104, 0), (90, 9), (24, 9)], steel)
    shape([(24, 0), (104, 0), (90, 9), (24, 9)], dark)
    shape([(24, -11), (40, -12), (76, -11), (70, -5), (78, -1), (71, 4), (75, 11), (50, 12), (24, 11)], clay)
    shape([(24, 2), (74, 2), (71, 4), (75, 11), (50, 12), (24, 11)], shade)
    for u, v in ((30, -6), (50, 4), (62, -7)): shape([(u, v), (u + 6, v + 3), (u + 12, v), (u + 12, v + 2), (u + 6, v + 5), (u, v + 2)], fire)
    for u in (42, 62): shape([(u, -13), (u + 4, -13), (u + 4, 13), (u, 13)], gold)
    shape([(5, -2), (21, -2), (21, 2), (5, 2)], black)
    shape([(20, -13), (24, -13), (24, 13), (20, 13)], gold)
    shape([(0, 0), (3, -4), (6, 0), (3, 4)], gold)
    return Image.fromarray(img[k // 2::k, k // 2::k])


body = (WHOLE - HEAD) / (soles - chin)
up = HEAD / (chin - top)
canvas = Image.new("RGB", (256, 256), BLUE)
small = src.resize((round(src.width * body), round(src.height * body)), Image.BOX)
x, y = 128 - round(128 * body), 232 - round(soles * body)
sword = draw_sword(np.array([x, y]) + hand * body)
canvas.paste(sword, (0, 0), sword)
canvas.paste(small, (x, y), small)
big = head.resize((round(head.width * up), round(head.height * up)), Image.BOX)
middle = x + (left + right) / 2 * body
canvas.paste(big, (round(middle - big.width / 2), 232 - WHOLE), big)
canvas.resize((2048, 2048), Image.NEAREST).save(sys.argv[2])
