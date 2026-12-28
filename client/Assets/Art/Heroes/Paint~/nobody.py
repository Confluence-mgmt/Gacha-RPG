# Who has no painting yet: a shadow in a cloak, without a face, in the four frames of the heroes. No hood: that is who will not be shown in the ranking (icon_hooded).
#   python3 nobody.py      writes figure_, face_, bust_ and head_nobody. Needs numpy, scipy, opencv, pillow. Drawn by code, nothing fetched
import os, sys
os.environ.setdefault('HERO_WORK', '.')
import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import frame
OUT = os.path.dirname(os.path.abspath(__file__)) + '/../Resources/Looks/Plain/Pictures/'
W, H, T = 1050, 1694, 2
def curve(*q):
    """Through cubic pieces, in pixels of the frame."""
    o, p = [], q[0]
    for i in range(1, len(q), 3):
        for t in np.linspace(0, 1, 40): o.append(tuple(T * ((1 - t) ** 3 * p[n] + 3 * t * (1 - t) ** 2 * q[i][n] + 3 * t * t * (1 - t) * q[i + 1][n] + t ** 3 * q[i + 2][n]) for n in (0, 1)))
        p = q[i + 2]
    return o
def both(*q): return list(q) + [(W - x, y) for x, y in reversed(q[:-1])]
def shape(points): m = Image.new('L', (W * T, H * T)); ImageDraw.Draw(m).polygon(points, fill=255); return m
def fall(top, foot, y0=0, y1=H):
    c = [np.array([int(h[i:i + 2], 16) for i in (1, 3, 5)], 'f4') for h in (top, foot)]; t = np.clip((np.arange(H * T) / T - y0) / (y1 - y0), 0, 1)[:, None]
    return Image.fromarray(np.broadcast_to((c[0] * (1 - t) + c[1] * t)[:, None], (H * T, W * T, 3)).astype('u1'))
cloak = shape(curve(*both((250, 1600), (300, 1330), (270, 1060), (300, 860), (318, 740), (380, 700), (452, 672), (470, 660), (478, 640), (478, 612), (440, 580), (430, 520), (436, 470), (442, 400), (480, 366), (525, 366)))
              + curve((800, 1600), (700, 1640), (620, 1590), (525, 1625), (430, 1590), (350, 1640), (250, 1600)))
hair = shape(curve((430, 560), (404, 520), (404, 430), (446, 382), (484, 340), (560, 330), (606, 376), (650, 420), (640, 520), (664, 600), (640, 590), (626, 580), (618, 560), (600, 460), (450, 460), (430, 560)))
who = ImageChops.lighter(cloak, hair)
o = Image.new('RGB', who.size, '#9C88EA'); inside = who.filter(ImageFilter.MinFilter(9)); o.paste(fall('#2E2160', '#120B30', 350, 1600), mask=inside)
lit = ImageChops.subtract(inside, ImageChops.offset(inside, 20 * T, 16 * T)); lit.paste(0, (W * T * 6 // 10, 0, W * T, H * T)); o.paste(fall('#5A48A4', '#241850', 350, 1500), mask=lit)
o.putalpha(who); o = o.convert('RGBa').resize((W, H), Image.LANCZOS).convert('RGBA')
g = Image.new('RGBA', (W, H), (124, 107, 216, 0)); g.putalpha(o.getchannel('A').filter(ImageFilter.GaussianBlur(34)).point(lambda v: v * 6 // 10)); g.alpha_composite(o); g.save(OUT + 'figure_nobody.png', optimize=True)
# The portraits by the same rule as all: eyes would be at 508 and the chin at 606 of the frame.
k = 1400 / H; frame.AT['nobody'] = (525 * k, 508 * k, 606 * k, 1, None, 'none'); frame.ENAMEL['none'] = ('#8A80B8', '#4A4178', '#241C46'); frame.hero = lambda u: o; frame.portrait('nobody'); frame.record()
