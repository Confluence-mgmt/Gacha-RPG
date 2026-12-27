"""Size guide for u04: his third still with both arms painted over, full arms and fists that fit them.

usage: smaller_fists.py <the still in pixels, 256 x 256> <out.png, 2048 x 2048>
The still is `../../units/u04/still/battle_3/level-0-2/generated.png` after `tools/art/post/run.sh grid`.
Fist 25 pixels, forearm 20, head with mane 53: a fist is at most 60% of the head and 1.3 times the forearm.
"""
import sys

import numpy as np
from PIL import Image, ImageDraw

BLUE, LINE = (0, 71, 255), (24, 20, 26)
TAN, STONE, DARK, BRONZE, LAVA = (232, 150, 98), (92, 82, 82), (62, 50, 54), (184, 122, 48), (255, 110, 30)

still = Image.open(sys.argv[1]).convert("RGBA")
pic = Image.new("RGB", still.size, BLUE); pic.paste(still, (0, 0), still)
draw = ImageDraw.Draw(pic)


def limb(a, b, width, color):
    a, b = np.array(a, float), np.array(b, float)
    for r, c in ((width / 2 + 1, LINE), (width / 2, color)):
        for t in np.linspace(0, 1, 60):
            x, y = a + (b - a) * t; draw.ellipse((x - r, y - r, x + r, y + r), fill=c)


def cuff(a, b, width):
    """Stone from a to b between two bronze bands."""
    a, b = np.array(a, float), np.array(b, float); d = (b - a) / np.linalg.norm(b - a); n = np.array((-d[1], d[0])) * width / 2
    def box(p, q, k, c): draw.polygon([tuple(p - n * k), tuple(q - n * k), tuple(q + n * k), tuple(p + n * k)], fill=c, outline=LINE)
    box(a, b, 1, DARK); draw.line([tuple(a + d * 4 - n * .7), tuple((a + b) / 2), tuple(b - d * 4 + n * .7)], fill=LAVA)
    for p in (a, b): box(p - d * 2, p + d * 2, 1.12, BRONZE)


def fist(x, y):
    """25 x 25, the fingers to the left, thumb across them, cracks on fingers and back."""
    draw.rounded_rectangle((x - 12, y - 12, x + 12, y + 12), 5, fill=STONE, outline=LINE)
    for i in range(1, 4): draw.line((x - 12, y - 12 + 6 * i, x, y - 12 + 6 * i), fill=LINE)
    draw.rounded_rectangle((x - 5, y - 4, x + 1, y + 8), 2, fill=DARK, outline=LINE)
    draw.line([(x - 9, y - 8), (x - 3, y - 9), (x + 4, y - 4), (x + 9, y - 6)], fill=LAVA); draw.line([(x + 4, y - 4), (x + 5, y + 4), (x + 10, y + 8)], fill=LAVA); draw.line([(x - 10, y + 3), (x - 7, y + 3)], fill=LAVA)


shoulder = pic.crop((90, 146, 118, 170))
draw.rectangle((20, 146, 90, 192), fill=BLUE); draw.rectangle((90, 162, 103, 183), fill=BLUE)
draw.rectangle((163, 112, 202, 184), fill=BLUE); draw.rectangle((203, 112, 210, 170), fill=BLUE)
limb((100, 164), (82, 176), 21, TAN); limb((82, 176), (64, 170), 20, TAN); cuff((78, 175), (66, 171), 21); fist(54, 167)
pic.paste(shoulder.crop((0, 0, 28, 17)), (90, 146)); draw.rectangle((86, 146, 90, 152), fill=BLUE)
limb((155, 157), (178, 170), 22, TAN); limb((178, 170), (175, 154), 20, TAN); cuff((178, 163), (176, 151), 21); fist(174, 139)
pic.resize((2048, 2048), Image.NEAREST).save(sys.argv[2])
