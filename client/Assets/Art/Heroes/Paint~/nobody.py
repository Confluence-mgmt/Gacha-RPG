# Who has no painting yet: somebody under a hood, whole, in the frame of the heroes. The same one as icon_hooded of ../../UiKit/Paint~/ranking.py, whose shapes and colors these are.
#   python3 nobody.py      writes figure_nobody. Needs pillow and numpy. Drawn by code, nothing fetched
import os
import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter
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
cloak = shape(curve(*both((250, 1600), (300, 1330), (270, 1060), (300, 860), (318, 740), (380, 700), (430, 670), (385, 610), (375, 540), (395, 460), (415, 385), (470, 335), (525, 300)))
              + curve((800, 1600), (700, 1640), (620, 1590), (525, 1625), (430, 1590), (350, 1640), (250, 1600)))
hole = shape(curve(*both((525, 655), (480, 635), (440, 590), (440, 508), (440, 440), (475, 395), (525, 370))))
o = Image.new('RGB', cloak.size, '#0E0920'); o.paste(fall('#6A55B8', '#1E1546', 300, 1600), mask=cloak)
lit = ImageChops.subtract(cloak, ImageChops.offset(cloak, 26 * T, 20 * T)); lit.paste(0, (W * T // 2, 0, W * T, H * T)); o.paste(fall('#9C88EA', '#3A2C78', 300, 1500), mask=ImageChops.multiply(lit, cloak))
for fold in (curve((470, 760), (440, 1000), (455, 1300), (400, 1590)) + curve((425, 1590), (480, 1300), (462, 1000), (470, 760)), curve((585, 760), (620, 1000), (600, 1300), (660, 1590)) + curve((625, 1590), (570, 1300), (596, 1000), (585, 760))): o.paste(fall('#3A2C78', '#120B30', 760, 1500), mask=shape(fold))
rim = hole.filter(ImageFilter.MaxFilter(23)); o.paste(Image.new('RGB', cloak.size, '#0E0920'), mask=rim.filter(ImageFilter.MaxFilter(11))); o.paste(fall('#FFE08A', '#A8661E', 350, 670), mask=rim); o.paste(fall('#0B0618', '#241850', 370, 655), mask=hole)
for x in (490, 560):
    eye = shape(curve((x - 19, 510), (x - 9, 497), (x + 9, 497), (x + 19, 510), (x + 9, 518), (x - 9, 518), (x - 19, 510)))
    o.paste(Image.new('RGB', cloak.size, '#7C6BD8'), mask=eye.filter(ImageFilter.GaussianBlur(14))); o.paste(Image.new('RGB', cloak.size, '#E9E2FF'), mask=eye)
line = cloak.filter(ImageFilter.MaxFilter(15)); o.putalpha(line); o = o.convert('RGBa').resize((W, H), Image.LANCZOS).convert('RGBA')
g = Image.new('RGBA', (W, H), (124, 107, 216, 0)); g.putalpha(o.getchannel('A').filter(ImageFilter.GaussianBlur(34)).point(lambda v: v * 6 // 10)); g.alpha_composite(o); g.save(OUT + 'figure_nobody.png', optimize=True)
