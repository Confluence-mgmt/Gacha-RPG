# The pictures of the ranking (T-200): signs for who may not be shown and for a place that nobody has yet, and the portraits of the first three.
#   python3 ranking.py        writes icon_hooded, icon_masters, medal, card_podium and bust to bust5 into Resources/Looks/Plain/Pictures. Needs pillow and numpy, and the painted sheet (git lfs pull)
# icon_masters is cut out of our own painted badge emblem_hero (record beside it in art-src). icon_hooded is drawn here, in the shape of heads.py. No model, nothing fetched.
# bust is cut out of the portraits of look.py, which have the middle of the head at 49 of 100 from the top and make it 34 high. Run this after it.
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
# The sword of the badge gives way to the split crystal, the sign of our world: dark iron over the sword, and the crystal of the portal on it.
iron = Image.new('L', (SIZE * 4, SIZE * 4)); ImageDraw.Draw(iron).polygon([(v[0] * SIZE * 4, v[1] * SIZE * 4) for v in ((.38, .335), (.62, .335), (.625, .56), (.585, .69), (.5, .80), (.415, .69), (.375, .56))], fill=255)
iron = iron.resize((SIZE, SIZE), Image.LANCZOS).filter(ImageFilter.GaussianBlur(3))
out.paste(Image.new('RGBA', out.size, '#1B1430'), mask=ImageChops.multiply(iron, out.getchannel('A')))
key = Image.open(os.path.join(HERE, '../../../Game/SummonScreens/Resources/Looks/Plain/Pictures/portal_key.png')).convert('RGBA').rotate(180)  # fire above, as at the top of every page
key = key.convert('RGBa').resize((round(SIZE * .46 * key.width / key.height), round(SIZE * .46)), Image.LANCZOS).convert('RGBA')
out.alpha_composite(key, ((SIZE - key.width) // 2, round(SIZE * .33)))
out.save(P + 'icon_masters.png')

# ---- The medal of the others: the same crystal in its ring, as at the top of every page, in gray for the metals to tint, and dark in the middle for a number.
ring = Image.open(P + 'icon_arena-skill.png').convert('RGBA'); w, h = ring.size
v = np.asarray(ring).astype('f4'); y, x = np.mgrid[:h, :w]
lum = v[..., :3].max(-1) * .5 + v[..., :3].mean(-1) * .5
lum = np.clip(255 * (lum / 255) ** .62 * 1.1, 0, 255)
near = np.clip((.27 - np.hypot(x / w - .56, (y / h - .52) * h / w)) / .03, 0, 1)
lum = lum * (1 - near) + (26 + lum * .16) * near
full = np.maximum(v[..., 3], near * 255)
Image.fromarray(np.dstack([lum, lum, lum, full]).clip(0, 255).astype('u1')).save(P + 'medal.png', optimize=True)

# ---- The card of the first three: the one of a fight, but its dark foot begins softly, so that shoulders show behind the name.
card = Image.open(P + 'card_ready.png').convert('RGBA'); w, h = card.size
box = (23, 32, w - 23, h - 23); bw, bh = box[2] - box[0], box[3] - box[1]
glow = card.crop((box[0], box[1], box[2], 300)).resize((bw, bh), Image.LANCZOS)
t = np.linspace(box[1] / h, box[3] / h, bh); dark = np.interp(t, [0, .5, .72, .8, 1], [0, 0, .9, .94, .86])
foot = np.zeros((bh, bw, 4), 'f4'); foot[..., 3] = dark[:, None] * 255; foot[..., :3] = np.interp(t, [.75, 1], [12, 96])[:, None, None]
inside = Image.fromarray(foot.astype('u1')); g = np.asarray(glow).copy(); g[..., 3] = (g[..., 3] * np.interp(t, [0, .6, .85], [1, .9, .25])[:, None]).astype('u1')
inside.alpha_composite(Image.fromarray(g))
keep = Image.new('L', card.size, 255); ImageDraw.Draw(keep).polygon([(box[0] + 14, box[1]), (box[2] - 14, box[1]), (box[2], box[1] + 14), (box[2], box[3] - 14), (box[2] - 14, box[3]), (box[0] + 14, box[3]), (box[0], box[3] - 14), (box[0], box[1] + 14)], fill=0)
new = Image.new('RGBA', card.size); new.paste(inside, box[:2])
new.paste(card, mask=keep)
# As large as it stands on the page, with a line under slice in look.json: for a player with larger words the kit makes a list taller, and stretches only what has one.
new = new.convert('RGBa').resize((320, 354), Image.LANCZOS).convert('RGBA')
new.save(P + 'card_podium.png', optimize=True)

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

# ---- The first three: closer than a portrait, and with room above the head, where the place stands. The chin is at 72 of 100.
for n in ('', '2', '3', '4', '5'):
    im = Image.open(P + 'face' + n + '.png').convert('RGB')
    im.crop([round(im.width * v) for v in (.1, .084, .9, .884)]).save(P + 'bust' + n + '.png', optimize=True)
