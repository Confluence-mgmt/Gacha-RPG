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
# The sword is a layer of its own, so that it stays 0.95 of her height: all that lies near the line from pommel to tip.
box = src.getbbox()
pommel, tip = np.array([box[0], box[1] + 95.0]), np.array([box[2] if box[2] - box[0] < 178 else box[0] + 174.0, box[1]])
hand = pommel + .2 * (tip - pommel)
way = (tip - pommel) / np.linalg.norm(tip - pommel)
yy, xx = np.mgrid[0:a.shape[0], 0:a.shape[1]]
blade = a.copy()
blade[np.abs((xx - pommel[0]) * way[1] - (yy - pommel[1]) * way[0]) > 17, 3] = 0
blade[hair, 3] = 0
body = (WHOLE - HEAD) / (soles - chin)
up = HEAD / (chin - top)
canvas = Image.new("RGB", (256, 256), BLUE)
long = .95 * WHOLE / np.linalg.norm(tip - pommel)
sword = Image.fromarray(blade).resize((round(src.width * long), round(src.height * long)), Image.BOX)
small = src.resize((round(src.width * body), round(src.height * body)), Image.BOX)
x, y = 128 - round(128 * body), 232 - round(soles * body)
canvas.paste(sword, (round(x + hand[0] * (body - long)), round(y + hand[1] * (body - long))), sword)
canvas.paste(small, (x, y), small)
big = head.resize((round(head.width * up), round(head.height * up)), Image.BOX)
middle = x + (left + right) / 2 * body
canvas.paste(big, (round(middle - big.width / 2), 232 - WHOLE), big)
canvas.resize((2048, 2048), Image.NEAREST).save(sys.argv[2])
