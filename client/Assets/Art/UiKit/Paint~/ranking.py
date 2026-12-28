# The two signs of the ranking (T-200): who may not be shown, and a place that nobody has yet.
#   python3 ranking.py        writes icon_hooded and icon_masters into Resources/Looks/Plain/Pictures. Needs pillow and numpy, and the painted sheet (git lfs pull)
# icon_masters is cut out of our own painted badge emblem_hero (record beside it in art-src). icon_hooded is drawn here, in the shape of heads.py. No model, nothing fetched.
import os
import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter
HERE = os.path.dirname(os.path.abspath(__file__))
P = os.path.join(HERE, '../Resources/Looks/Plain/Pictures/')
SIZE = 320

# ---- The crest of the Masters: the green goes, also its spill at the rim.
a = np.asarray(Image.open(os.path.join(HERE, '../../../../../art-src/units/menu/still/emblem_hero/level-0-1/generated.png')).convert('RGB')).astype('f4')
r, g, b = a[..., 0], a[..., 1], a[..., 2]
alpha = 1 - np.clip((g - np.maximum(r, b) - 24) / 110, 0, 1)
a[..., 1] = np.minimum(g, np.maximum(r, b))
crest = Image.fromarray(np.dstack([a, alpha * 255]).clip(0, 255).astype('u1'))
crest = crest.crop(crest.getchannel('A').point(lambda v: 255 * (v > 24)).getbbox())
k = SIZE / max(crest.size)
crest = crest.convert('RGBa').resize((round(crest.width * k), round(crest.height * k)), Image.LANCZOS).convert('RGBA')
out = Image.new('RGBA', (SIZE, SIZE))
out.alpha_composite(crest, ((SIZE - crest.width) // 2, (SIZE - crest.height) // 2))
out.save(P + 'icon_masters.png')

# ---- Somebody under a hood, before the rays that all portraits have.
S = SIZE * 4
def at(x, y): return (x * S / 100, y * S / 100)
def curve(*q):
    """Through cubic pieces: a start, and then three points for each piece, in hundredths of the picture."""
    o, p = [], q[0]
    for i in range(1, len(q), 3):
        for t in np.linspace(0, 1, 40): o.append(at(*[(1 - t) ** 3 * p[n] + 3 * t * (1 - t) ** 2 * q[i][n] + 3 * t * t * (1 - t) * q[i + 1][n] + t ** 3 * q[i + 2][n] for n in (0, 1)]))
        p = q[i + 2]
    return o
def both(*q): return list(q) + [(100 - x, y) for x, y in reversed(q[:-1])]  # the right half is the left one in a mirror
def shape(points):
    m = Image.new('L', (S, S)); ImageDraw.Draw(m).polygon(points, fill=255); return m
def fall(top, foot):
    c = [np.array([int(h[i:i + 2], 16) for i in (1, 3, 5)], 'f4') for h in (top, foot)]; t = np.linspace(0, 1, S)[:, None]
    return Image.fromarray(np.broadcast_to((c[0] * (1 - t) + c[1] * t)[:, None], (S, S, 3)).astype('u1'))
im = fall('#6D6496', '#332B57')
rays = Image.new('L', (S, S)); d = ImageDraw.Draw(rays)
for i in range(12):
    w = [np.radians(30 * i + o) for o in (-7.5, 7.5)]; d.polygon([at(50, 46)] + [at(50 + 90 * np.cos(v), 46 + 90 * np.sin(v)) for v in w], fill=70)
im.paste(Image.new('RGB', (S, S), '#B9AEE0'), mask=rays)
cloak = shape(curve(*both((4, 104), (6, 82), (18, 74), (32, 70), (24, 62), (21, 46), (25, 33), (29, 19), (40, 11), (50, 7))))
hole = shape(curve(*both((50, 80), (41, 76), (33, 66), (33, 50), (33, 36), (40, 27), (50, 22))))
im.paste(Image.new('RGB', (S, S), '#0E0920'), mask=cloak.filter(ImageFilter.MaxFilter(21)))
im.paste(fall('#6A55B8', '#2C2060'), mask=cloak)
# Two flat steps, with the light from above and the left: the lit side of the hood, and its rim.
lit = ImageChops.subtract(cloak, ImageChops.offset(cloak, S // 14, S // 18)); lit.paste(0, (S * 6 // 10, S // 2, S, S)); im.paste(Image.new('RGB', (S, S), '#9C88EA'), mask=ImageChops.multiply(lit, cloak))
rim = hole.filter(ImageFilter.MaxFilter(41)); im.paste(Image.new('RGB', (S, S), '#0E0920'), mask=rim.filter(ImageFilter.MaxFilter(15)))
im.paste(fall('#FFE08A', '#A8661E'), mask=rim); im.paste(fall('#0B0618', '#241850'), mask=hole)
for x in (43, 57):  # two calm eyes in the dark
    eye = shape(curve((x - 4, 51), (x - 2, 48.4), (x + 2, 48.4), (x + 4, 51), (x + 2, 52.6), (x - 2, 52.6), (x - 4, 51)))
    im.paste(Image.new('RGB', (S, S), '#7C6BD8'), mask=eye.filter(ImageFilter.GaussianBlur(S // 60))); im.paste(Image.new('RGB', (S, S), '#E9E2FF'), mask=eye)
c = S * .11
im.putalpha(shape([(c, 0), (S - c, 0), (S, c), (S, S - c), (S - c, S), (c, S), (0, S - c), (0, c)]))
im.resize((SIZE, SIZE), Image.LANCZOS).save(P + 'icon_hooded.png')
