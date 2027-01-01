# The town out of pictures we own (T-216): the sky with the painted town, twice wide, and the five houses to tap, each on an island of its own.
#   python3 town.py          writes into ../Resources/Looks/Plain/Pictures. Needs numpy, scipy, opencv, pillow. No model is asked.
# scene_town shows a bell in its tower. R74: no bells. A lantern of ours hangs there now.
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)) + '/../../UiKit/Paint~')
from kit import *
OUT = os.path.abspath(os.path.dirname(os.path.abspath(__file__)) + '/../Resources/Looks/Plain/Pictures') + '/'
os.makedirs(OUT, exist_ok=True)

def pink(im):
    """Off the pink ground of the islands."""
    a = np.asarray(im).astype('f4'); b = np.median(np.concatenate([a[:12].reshape(-1, 3), a[-12:].reshape(-1, 3)]), 0)
    p = np.minimum(a[..., 0], a[..., 2]) - a[..., 1]; k = np.clip(p / (min(b[0], b[2]) - b[1]), 0, 1)
    # violet rock is less pink than the ground: only what is nearly as pink as it goes, and its rim
    near = np.abs(a - b).max(-1); solid = nd.binary_dilation(near < 60, iterations=2)
    al = np.where(solid, 1 - np.clip((k - .35) / .5, 0, 1), 1); al = np.where(near < 60, 0, al)
    c = np.where(al[..., None] < .98, (a - b * (1 - al[..., None])) / np.maximum(al[..., None], .25), a)
    rim = (al < .98) | nd.binary_dilation(al < .5, iterations=2)
    c[..., 0] = np.where(rim, np.minimum(c[..., 0], c[..., 1] + 60), c[..., 0]); c[..., 2] = np.where(rim, np.minimum(c[..., 2], c[..., 1] + 80), c[..., 2])
    # smoke took the pink of the ground on: it is gray again. The violet rock is far bluer than red and stays.
    spill = (c[..., 0] > c[..., 1] + 28) & (c[..., 2] > c[..., 1] + 28) & (c[..., 0] > c[..., 2] * .86) & (c.max(-1) < 150)
    c[..., 0] = np.where(spill, c[..., 1] + 26, c[..., 0]); c[..., 2] = np.where(spill, c[..., 1] + 38, c[..., 2])
    al = np.where((c[..., 0] > 165) & (c[..., 2] > 150) & (c[..., 1] < .72 * c[..., 0]) & (c[..., 1] < .72 * c[..., 2]) & (c[..., 0] > c[..., 2] * .9), 0, al) # what is left of the ground in mist
    return Image.fromarray(np.dstack([np.clip(c, 0, 255), al * 255]).astype('u1'))

SIGNS1 = parts(key(raw('signs_1'))); SIGNS4 = parts(key(raw('signs_4'))); SIGNS3 = parts(key(raw('signs_3')))
LANTERN = SIGNS3[6]

def town():
    """The painted town without its bell, and without its sky."""
    im = np.asarray(raw('scene_town'))[..., ::-1].copy(); h, w = im.shape[:2]
    # the outline by eye: outside is sky, inside is town, and grabCut finds the edge between them
    out = [(20, 470), (20, 300), (60, 250), (150, 140), (240, 140), (320, 190), (350, 160), (380, 140), (450, 170), (480, 105), (560, 90), (600, 120), (655, 100), (690, 120), (740, 160), (790, 130), (850, 120), (890, 100), (945, 105), (970, 130), (955, 60), (1015, 5), (1090, 95), (1080, 140), (1130, 125), (1200, 180), (1200, 200), (1270, 170), (1350, 190), (1420, 280), (1430, 340), (1400, 440), (1390, 500), (1330, 560), (1250, 620), (1090, 719), (440, 719), (330, 690), (250, 540), (120, 480)]
    inn = [(90, 330), (170, 220), (230, 210), (260, 290), (355, 200), (440, 250), (520, 180), (600, 190), (660, 140), (740, 210), (800, 190), (890, 140), (980, 200), (1040, 215), (1100, 220), (1180, 240), (1240, 250), (1300, 220), (1380, 300), (1340, 380), (1320, 470), (1200, 600), (1060, 700), (460, 700), (280, 480), (160, 420), (100, 380)]
    m = np.full((h, w), cv2.GC_BGD, 'u1'); k = np.zeros((h, w), 'u1'); cv2.fillPoly(k, [np.array(out)], 1)
    m[cv2.dilate(k, np.ones((25, 25))) > 0] = cv2.GC_PR_BGD; m[k > 0] = cv2.GC_PR_FGD; cv2.fillPoly(m, [np.array(inn)], cv2.GC_FGD); cv2.rectangle(m, (990, 70), (1050, 100), cv2.GC_FGD, -1)
    cv2.setRNGSeed(7); a, b = np.zeros((1, 65)), np.zeros((1, 65)); cv2.grabCut(im, m, None, a, b, 6, cv2.GC_INIT_WITH_MASK)
    al = np.where((m == 1) | (m == 3), 255, 0).astype('u1'); _, l, s, _ = cv2.connectedComponentsWithStats(al); al[l != 1 + np.argmax(s[1:, 4])] = 0
    # sky that was taken for town, beside and inside the tower
    sky = (im[..., 0].astype(int) > im[..., 2].astype(int) + 14) & (im[..., 0].astype(int) >= im[..., 1].astype(int) - 6); sky[:, :985] = 0; sky[:, 1200:] = 0; sky[182:] = 0
    al[nd.binary_opening(sky, iterations=1)] = 0
    # the bell goes, a lantern comes
    bell = np.zeros((h, w), 'u1'); cv2.fillPoly(bell, [np.array([(1012, 104), (1026, 104), (1040, 142), (1040, 153), (1000, 153), (1000, 142)])], 255)
    al[bell > 0] = 0
    rgba = np.dstack([im[..., ::-1], cv2.GaussianBlur(al, (0, 0), .8)]); o = Image.fromarray(rgba)
    o.alpha_composite(premul(LANTERN, (26, 40)), (1007, 108))
    return o

def bigger(im, k): 
    i = premul(im, (round(im.width * k), round(im.height * k))); r, g, b, a = i.split(); c = Image.merge('RGB', (r, g, b)).filter(ImageFilter.UnsharpMask(1.6 * max(k, 1), 70, 2)); c.putalpha(a); return c

def cut(im, poly):
    """A house out of the town, along its own edges."""
    m = mask(im.width, im.height, poly); i = im.copy(); i.putalpha(ImageChops.multiply(im.getchannel('A'), m)); return trim(i)

TOWN = town()
HOUSE = SIGNS4[1]                       # the red roof with the blue flag, on its rock

def wood():
    """The island of the wood, off its pink ground."""
    whole = np.asarray(raw('land_3')); p = np.asarray(pink(raw('land_3'))).copy()
    # where the rock is nearly as pink as the ground, pink() had eaten holes into it. What is closed in by rock is rock, in its own color with less pink
    there = p[..., 3] > 128; hole = nd.binary_fill_holes(nd.binary_closing(there, iterations=7)) & ~nd.binary_erosion(there, iterations=1); c = whole.astype('f4'); g = c[..., 1]
    hole &= (np.minimum(c[..., 0], c[..., 2]) - g) < 130
    p[hole] = np.dstack([np.minimum(c[..., 0], g + 50), g, np.minimum(c[..., 2], g + 105), np.full(g.shape, 255)])[hole].clip(0, 255).astype('u1')
    return Image.fromarray(p)

def rock(wide, turned=False):
    """A corner of the island of the wood: grass, a path, violet rock below. One hand painted it and the houses."""
    k = 1.5; p = wood()
    # the far right corner goes along the grass: behind it hung a wisp of mist
    r = cut(p, [(x * k, y * k) for x, y in ((575, 850), (640, 792), (740, 768), (840, 762), (930, 770), (985, 826), (1060, 834), (1130, 856), (1080, 925), (1010, 1060), (900, 1082), (838, 1138), (780, 1092), (690, 1062), (610, 950))])
    # below the grass the cut went straight through the stone: it breaks off there in splinters, darker at the break
    a = np.asarray(r).copy(); h, w = a.shape[:2]; y = np.mgrid[0:h, 0:w][0] / h; deep = nd.distance_transform_edt(np.pad(a[..., 3] > 128, 1))[1:-1, 1:-1]; g = np.random.default_rng(265)
    n = sum(v * (lambda q: (q - q.mean()) / q.std())(nd.gaussian_filter(g.random((h, w)), q)) for q, v in ((12, 5), (5, 3.5), (2, 1.5))); n = np.clip(9 + n, 0, 24) * np.clip((y - .34) / .06, 0, 1)
    a[..., :3] = a[..., :3] * np.where(deep < n + 3, .55, 1)[..., None]; a[..., 3] = a[..., 3] * np.clip(deep - n + .5, 0, 1); r = trim(Image.fromarray(a))
    r = r.transpose(0) if turned else r
    return premul(r, (wide, round(r.height * wide / r.width)))

def bush(box, wide):
    """A piece of the crown of a tree of the town with a ragged edge, as leaves have it: it hides where a wall meets the grass."""
    i = TOWN.crop(box); w, h = i.size; y, x = np.mgrid[0:h, 0:w]; n = nd.gaussian_filter(np.random.default_rng(box[0]).random((h, w)), 2.6); n = (n - n.mean()) / n.std()
    m = np.clip((1 - np.hypot((x - w / 2) / (w * .46), (y - h * .55) / (h * .43)) + n * .07) * 14, 0, 1); i.putalpha(ImageChops.multiply(i.getchannel('A'), Image.fromarray((m * 255).astype('u1')))); i = trim(i)
    return premul(i, (wide, round(i.height * wide / i.width)))

def tint(im, c, k):
    a = np.asarray(im).astype('f4'); a[..., :3] = np.clip(a[..., :3] * (1 - k + k * hexc(c) / 128), 0, 255); return Image.fromarray(a.astype('u1'))

NIGHT, LAMP = (.60, .66, .92), '#FFA848'
def behind(w, h, color, strength, seed=265):
    """One quiet light behind an island: nothing of it is left where the picture ends, and grain breaks its steps (T-265)."""
    y, x = np.mgrid[0:h, 0:w]; a = np.clip(1 - ((x - w / 2) / (w * .39)) ** 2 - ((y - h * .42) / (h * .405)) ** 2, 0, 1) ** 3 * 255 * strength; g = np.random.default_rng(seed)
    a = np.where(a > .5, a + g.random(a.shape) - g.random(a.shape), 0); return Image.fromarray(np.dstack([np.broadcast_to(hexc(color), (h, w, 3)), np.clip(a + .5, 0, 255)]).astype('u1'))
def evening(i, up=1.0):
    """The rocks were painted by day, the houses by night. Here both stand in the night of the houses: its light comes from the upper left, so what looks to the right and down is darker."""
    a = np.asarray(i).astype('f4'); h, w = a.shape[:2]; y, x = np.mgrid[0:h, 0:w]; k = np.clip(1.16 - .34 * x / w - .30 * y / h, 0, 2)[..., None]
    a[..., :3] = np.clip(a[..., :3] * np.array(NIGHT, 'f4') * k * up, 0, 255); return Image.fromarray(a.astype('u1'))
def fallen(w, h, x, y, rx, ry, strength):
    """The shadow where something touches the ground: dark and narrow at the wall, and wider and soft to the right, away from the light."""
    yy, xx = np.mgrid[0:h, 0:w]; a = np.zeros((h, w))
    for cx, cy, kx, ky, s in ((0, 0, 1, .55, 1), (rx * .16, ry * .35, 1.12, 1, .62)): a = np.maximum(a, np.clip(1 - np.hypot((xx - x - cx) / (rx * kx), (yy - y - cy) / (ry * ky)), 0, 1) ** .9 * s)
    return Image.fromarray(np.dstack([np.broadcast_to(hexc('#05030E'), (h, w, 3)), a * 255 * strength]).astype('u1'))
def onto(o, r, x, y, *what):
    """Light and shadow fall on the rock only, never on the air beside it."""
    t = Image.new('RGBA', o.size); t.paste(r, (round(x), round(y))); m = t.getchannel('A')
    for i in what: t.alpha_composite(i)
    t.putalpha(m); o.alpha_composite(t)

def isle(house, wide, sinks, lamp, up=1.25, door=None, bushes=True, left=(116, .27, 20)):
    """A house on a rock of its own. Nobody and nothing is pasted before it (T-265): its name says what it is. door: where the light of its window falls, as a share of the width."""
    r = evening(rock(wide), 1.6); house = shade(house, up)
    w, h = max(wide, house.width) + 160, house.height + r.height + 160 - sinks; o = behind(w, h, lamp, .42); foot = 80 + house.height
    dark = fallen(w, h, w / 2, foot + 2, house.width * .56, 62, .95); fall = [dark]
    if door is not None: fall.append(light(w, h, door, (foot + 30) / h, .17, 62 / h, LAMP, .55))
    onto(o, r, (w - r.width) / 2, foot - sinks, *fall); put(o, house, (w - house.width) / 2, 80)
    if bushes:
        for box, bw, x, y in (((92, 160, 250, 260), *left), ((90, 160, 250, 260), 124, .74, 22)):
            i = shade(bush(box, bw), 1.2); px, py = w * x - bw / 2, foot + y - i.height; s = fallen(w, h, w * x + 4, foot + y - 4, bw * .56, 20, .7); t = Image.new('RGBA', o.size); t.alpha_composite(s); t.putalpha(ImageChops.multiply(t.getchannel('A'), o.getchannel('A'))); o.alpha_composite(t); put(o, i, px, py)
    return o

# along the edges of two houses that stand free in the painting
GABLE = [(301, 352), (330, 344), (352, 322), (372, 300), (374, 284), (380, 276), (386, 284), (404, 278), (424, 262), (445, 242), (454, 232), (456, 222), (464, 219), (467, 232), (468, 250), (474, 282), (484, 308), (498, 332), (512, 346), (500, 351), (486, 348), (484, 372), (484, 407), (460, 411), (430, 408), (400, 412), (370, 409), (337, 412), (337, 366), (318, 361), (302, 360)]
LONG = [(988, 330), (992, 334), (1012, 316), (1030, 292), (1038, 268), (1036, 256), (1038, 238), (1046, 238), (1056, 250), (1100, 262), (1140, 280), (1190, 300), (1212, 300), (1216, 314), (1226, 344), (1244, 368), (1260, 380), (1238, 380), (1238, 436), (1250, 446), (1180, 436), (1080, 414), (990, 403), (990, 345)]
# the round place of the drowned island, in pixels of its picture shown 1610 wide
RING = [(590, 690), (588, 575), (640, 566), (678, 532), (682, 508), (697, 508), (704, 530), (752, 526), (756, 508), (772, 508), (778, 526), (840, 528), (842, 512), (854, 512), (858, 530), (918, 540), (935, 556), (985, 580), (996, 566), (1014, 570), (1020, 600), (1030, 625), (1030, 680), (985, 698), (925, 730), (850, 748), (770, 748), (700, 734), (640, 708)]

# the large house in the middle of the painting, with its porch
HALL = [(566, 316), (590, 298), (612, 262), (628, 214), (626, 190), (634, 183), (643, 188), (648, 206), (680, 226), (720, 246), (752, 262), (782, 296), (812, 326), (800, 334), (776, 330), (774, 376), (768, 392), (700, 392), (626, 390), (612, 388), (606, 340), (600, 318)]

def houses():
    save('town_forge', isle(bigger(cut(TOWN, GABLE), 1.75), 440, 70, '#FF7A1E', door=.47))
    save('town_alchemist', isle(bigger(cut(TOWN, LONG), 1.32), 500, 128, '#B44BFF', 1.5, door=.60, left=(170, .29, 4)))
    r = cut(pink(raw('land_2')).crop((840, 730, 1580, 1270)), [(x * 1.5 - 840, y * 1.5 - 730) for x, y in RING]); r = premul(r, (400, round(r.height * 400 / r.width)))
    save('town_arena', isle(evening(r, 1.5), 490, 140, '#FF4A3A', up=1, bushes=False))
    save('town_guild', isle(bigger(cut(TOWN, HALL), 1.65), 470, 72, '#FFC04A', door=.40))
    t = trim(wood()); t = premul(t, (640, round(t.height * 640 / t.width))); w, h = 760, t.height + 100; o = behind(w, h, '#FF9A6A', .36); put(o, evening(t, 1.6), 60, 50); save('town_shrine', o)

def save(n, i):
    # the light fades out by itself at three sides; below, the picture ends with the rock
    box = i.getchannel('A').point(lambda v: 255 * (v > 0)).getbbox(); i = i.crop(box[:3] + (i.getchannel('A').point(lambda v: 255 * (v > 160)).getbbox()[3],)); i.save(OUT + n + '.png'); print(n, i.size)

SIDE, WIDE, HIGH = 1300, 1620, 2240     # a part of the town is SIDE wide (SideWay), a tablet sees more of it
def ground():
    w = SIDE + WIDE; far = raw('field_a_far2'); a = np.asarray(far).astype('f4')
    sky = Image.fromarray(np.clip(a * (.50, .52, .80), 0, 255).astype('u1')).convert('RGBA')
    # as wide as both parts: the painting, and once more turned round, so that its edges meet
    k = HIGH / sky.height; sky = sky.resize((round(sky.width * k), HIGH), Image.LANCZOS); o = Image.new('RGBA', (w, HIGH))
    o.paste(sky, (0, 0)); o.paste(sky.transpose(0), (sky.width, 0))
    big = shade(bigger(TOWN, 1.28), 1.18); x, y = -20, 330
    put(o, big, x, y)  # without a line of light round it: that had an outline of its own (T-265)
    # the second part: the same town far away and small, and clouds between
    small = shade(bigger(TOWN.transpose(0), .62), .92); hazy = Image.blend(small.convert('RGB'), Image.new('RGB', small.size, (52, 40, 92)), .38); hazy.putalpha(small.getchannel('A')); put(o, hazy, 1790, 900)
    c = trim(key(raw('cloud_bank'))); c = tint(shade(c, .50), '#6A78C0', .6)
    for cx, cy, cw in ((-260, 960, 900), (380, 1010, 1100), (1000, 990, 1000), (1880, 1130, 900), (2250, 1100, 800), (-240, 1290, 1100), (700, 1330, 1200), (1500, 1400, 1000), (2050, 1480, 1200), (1150, 1700, 1300), (-100, 1690, 1300), (2100, 1850, 1100), (500, 1930, 1500)):
        i = premul(c, (cw, round(c.height * cw / c.width))); put(o, i, cx, cy)
    o.alpha_composite(light(w, HIGH, .5, 1.02, 1.2, .5, '#0A0418', .95))
    for n, x in ((1, 0), (2, SIDE)): o.crop((x, 0, x + WIDE, HIGH)).convert('RGB').save(OUT + f'town_ground{n}.png')

def made():
    """Says in the record that these five come out of this script as it is now, and out of nothing else (T-265): CutOutTests holds both against it."""
    import hashlib, json
    here = os.path.dirname(os.path.abspath(__file__)); f = here + '/../asset.json'; r = json.load(open(f)); sha = lambda p: hashlib.sha256(open(p, 'rb').read()).hexdigest()
    r['town_made'] = dict(by={n: sha(here + '/' + n) for n in ('town.py', '../../UiKit/Paint~/kit.py')}, pictures={n: sha(OUT + n + '.png') for n in ('town_alchemist', 'town_arena', 'town_forge', 'town_guild', 'town_shrine')}); open(f, 'w').write(json.dumps(r, indent=2) + '\n')

if __name__ == '__main__':
    houses(); made()
    if 'houses' not in sys.argv: ground()
