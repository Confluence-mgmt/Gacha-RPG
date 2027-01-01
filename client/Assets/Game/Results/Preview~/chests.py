"""The chests of the drops, made from our own painted one (UiKit, icon_chest.png): that one is open, so the lid is laid over it anew, from its own wood and iron.
No picture model, nothing fetched.   python3 -I chests.py     needs Pillow and numpy
  chest_closed.png      the same chest with its lid down
  chest_rare.png        closed, in violet enamel with gold: somebody rare is in it. chest_rare_open.png: the open one in the same colors
  chest_glow.png        a soft round light, white: the look gives it a color
"""
import colorsys
import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
OPEN = os.path.join(HERE, '../../../Art/UiKit/Resources/Looks/Plain/Pictures/icon_chest.png')
OUT = os.path.join(HERE, '../Resources/Looks/Plain/Pictures')
S = 6  # painted so many times as large, and then made smaller

# The upper edge of the box, in pixels of the painting: front left, front right, back right. And how high the lid is.
A, B, C, HIGH = np.array([5.5, 89.]), np.array([112., 123.]), np.array([161.5, 94.]), 47
DARK = (12, 8, 14)


def at(theta, s):
    """A point of the lid: theta goes from the front edge over the top to the back, s from the right end to the left."""
    return B + (C - B) * (1 - math.cos(theta)) / 2 + np.array([0, -HIGH]) * math.sin(theta) + (A - B) * s


def texture(image, corners, u, v):
    """A parallelogram of the painting: top left, top right, bottom left."""
    o, x, y = (np.array(c, float) for c in corners)
    p = o + (x - o) * (u % 1) + (y - o) * (v % 1)
    near = image.getpixel((int(round(p[0])), int(round(p[1]))))[:3]
    return np.array(near, float) * .45 + PLAIN[corners] * .55


WOOD = ((72, 128), (95, 135), (72, 136))  # beside the clasp, which is no wood
IRON = ((34, 147), (90, 164), (34, 150))
PLAIN = {WOOD: np.array([132., 56, 36]), IRON: np.array([112., 102, 116])}


def closed(painted):
    big = painted.resize((192 * S, 192 * S), Image.LANCZOS)
    # Of the open one only the box stays: everything over its upper edge goes.
    keep = Image.new('L', big.size, 0)
    ImageDraw.Draw(keep).polygon([tuple(p * S) for p in (A + [-6, -1], B + [0, -1], C + [1.5, -2], np.array([163, 192]), np.array([0, 192]))], fill=255)
    out = Image.new('RGBA', big.size)
    out.paste(big, (0, 0), keep)
    lid = Image.new('RGBA', big.size)
    draw = ImageDraw.Draw(lid)
    steps, rows = 110, 46
    # Seen from the front: where the lid begins to fall behind its own top, nobody sees it.
    away = np.array([-(A - B)[1], (A - B)[0]])
    ridge = max(range(rows), key=lambda i: np.dot(at(math.pi * i / rows, 0), away))
    for i in range(ridge):
        t0, t1 = math.pi * i / rows, math.pi * (i + 1) / rows
        middle = (t0 + t1) / 2
        light = .72 + .75 * math.exp(-((middle - .95) / .42) ** 2) - .3 * max(0, middle - 1.3)
        for j in range(steps):
            s0, s1 = j / steps, (j + 1) / steps
            iron = s0 < .11 or s1 > .9 or i < 5
            edge = abs(s0 - .11) < .008 or abs(s1 - .9) < .008 or i == 5
            color = texture(painted, IRON, s0 * 3, (i % 5) / 5) * 1.25 if iron else texture(painted, WOOD, (1 - s0) * 3, (i % 9) / 9)
            color = color * light * (.35 if edge else 1)
            if not iron and i % 9 == 5: color = color * .5  # between two planks
            q = [at(t0, s0), at(t0, s1 + .004), at(t1 + .02, s1 + .004), at(t1 + .02, s0)]
            draw.polygon([tuple(p * S) for p in q], fill=tuple(int(min(255, c)) for c in color) + (255,))
    # The end at the right: an iron arch with wood in it.
    def arch(share):
        foot = (B + C) / 2
        return [tuple((foot + (at(math.pi * k / 40, 0) - foot) * share) * S) for k in range(41)]
    draw.polygon(arch(1), fill=(108, 96, 118, 255))
    draw.line(arch(1)[:28], fill=(178, 168, 188, 255), width=S)
    draw.polygon(arch(.74), fill=DARK + (255,))
    draw.polygon(arch(.68), fill=(98, 40, 27, 255))
    for share in (.24, .46):
        draw.line([tuple((np.array(p) / S + 0) * S) for p in arch(share)], fill=(62, 24, 18, 255), width=S // 2)
    # Nails, and the golden clasp that comes down over the lock.
    for theta, s in ((.3, .055), (1.1, .055), (.3, .95), (1.1, .95)):
        x, y = at(theta, s) * S
        for r, c in ((2.9, DARK), (2.2, (176, 116, 32)), (1.1, (248, 206, 104))): draw.ellipse([x - r * S, y - r * S, x + r * S, y + r * S], fill=c + (255,))
    clasp = [at(0, .645) + [0, 5], at(.5, .645), at(.95, .645), at(.95, .465), at(.5, .465), at(0, .465) + [0, 5]]
    draw.polygon([tuple(p * S) for p in clasp], fill=(206, 144, 36, 255))
    draw.polygon([tuple(p * S) for p in (clasp[1], clasp[2], clasp[3], clasp[4])], fill=(250, 208, 92, 255))
    draw.line([tuple(p * S) for p in clasp + clasp[:1]], fill=DARK + (255,), width=int(1.4 * S))
    shape = lid.getchannel('A')
    wide = shape.filter(ImageFilter.MaxFilter(2 * int(1.6 * S) + 1)).filter(ImageFilter.GaussianBlur(S / 3))
    line = Image.new('RGBA', big.size, DARK + (255,))
    line.putalpha(wide)
    out.alpha_composite(line)
    out.alpha_composite(lid)
    return out.resize((192, 192), Image.LANCZOS)


def rare(image):
    """Wood becomes violet enamel, iron becomes gold. Coins and crystals stay."""
    a = np.array(image).astype(float)
    for y in range(a.shape[0]):
        for x in range(a.shape[1]):
            r, g, b, alpha = a[y, x]
            if alpha == 0: continue
            h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
            if (h < .065 or h > .93) and s > .42: h, s, v = .755, min(1, s * .95), min(1, v * 1.3)
            elif s < .36 and .2 < v < .84: h, s, v = .115, .68 - .4 * max(0, v - .6), min(1, v * 1.5)
            a[y, x, :3] = [c * 255 for c in colorsys.hsv_to_rgb(h, s, v)]
    return Image.fromarray(a.clip(0, 255).astype('uint8'), 'RGBA')


def glow(size=256):
    y, x = np.mgrid[0:size, 0:size]
    far = np.hypot(x - size / 2 + .5, y - size / 2 + .5) / (size / 2)
    a = np.full((size, size, 4), 255, 'uint8')
    a[..., 3] = (255 * np.clip(1 - far, 0, 1) ** 1.8).astype('uint8')
    return Image.fromarray(a, 'RGBA')


if __name__ == '__main__':
    painted = Image.open(OPEN).convert('RGBA')
    shut = closed(painted)
    for name, image in (('chest_closed', shut), ('chest_rare', rare(shut)), ('chest_rare_open', rare(painted)), ('chest_glow', glow())):
        image.save(os.path.join(OUT, name + '.png'), optimize=True)
