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

def rock(wide, turned=False):
    """The rock under it alone, with the grass on its edge."""
    r = HOUSE.crop((0, round(HOUSE.height * .665), HOUSE.width, HOUSE.height)); r = r.transpose(0) if turned else r
    return premul(r, (wide, round(r.height * wide / r.width)))

def tint(im, c, k):
    a = np.asarray(im).astype('f4'); a[..., :3] = np.clip(a[..., :3] * (1 - k + k * hexc(c) / 128), 0, 255); return Image.fromarray(a.astype('u1'))

def isle(house, wide, sinks, lamp, turned=False, up=1.25, things=()):
    """A house on a rock of its own, its grass in the light of the town, and a light behind it. things: a sign of the trade, as (picture, height, x, y of its foot)."""
    r = shade(tint(rock(wide, turned), '#6A9080', .55), .8); house = shade(house, up)
    w, h = max(wide, house.width) + 160, house.height + r.height + 160 - sinks; o = light(w, h, .5, .46, .5, .44, lamp, 1); foot = 80 + house.height
    put(o, r, (w - r.width) / 2, foot - sinks); put(o, house, (w - house.width) / 2, 80)
    for i, tall, x, y in things: i = premul(i, (round(i.width * tall / i.height), tall)); shadow(o, i, w * x - i.width / 2, foot + y - tall, 8, .7, 6)
    return o

# along the edges of two houses that stand free in the painting
GABLE = [(301, 352), (330, 344), (352, 322), (372, 300), (374, 284), (380, 276), (386, 284), (404, 278), (424, 262), (445, 242), (454, 232), (456, 222), (464, 219), (467, 232), (468, 250), (474, 282), (484, 308), (498, 332), (512, 346), (500, 351), (484, 348), (482, 372), (510, 372), (514, 400), (480, 408), (400, 412), (296, 414), (296, 368), (318, 364), (302, 360)]
LONG = [(988, 330), (992, 334), (1012, 316), (1030, 292), (1038, 268), (1036, 256), (1038, 238), (1046, 238), (1056, 250), (1100, 262), (1140, 280), (1190, 300), (1212, 300), (1216, 314), (1226, 344), (1244, 368), (1260, 380), (1238, 380), (1238, 436), (1250, 446), (1180, 436), (1080, 414), (990, 403), (990, 345)]
# the round place of the drowned island, in pixels of its picture shown 1610 wide
RING = [(590, 690), (588, 575), (640, 566), (678, 532), (682, 508), (697, 508), (704, 530), (752, 526), (756, 508), (772, 508), (778, 526), (840, 528), (842, 512), (854, 512), (858, 530), (918, 540), (935, 556), (985, 580), (996, 566), (1014, 570), (1020, 600), (1030, 625), (1030, 680), (985, 698), (925, 730), (850, 748), (770, 748), (700, 734), (640, 708)]

def houses():
    save('town_forge', isle(bigger(cut(TOWN, GABLE), 1.75), 400, 34, '#FF7A1E', things=[(SIGNS1[2], 150, .24, 22)]))
    save('town_alchemist', isle(bigger(cut(TOWN, LONG).transpose(0), 1.45), 420, 34, '#B44BFF', True, 1.5, things=[(SIGNS3[4], 150, .74, 26)]))
    r = cut(pink(raw('land_2')).crop((840, 730, 1580, 1270)), [(x * 1.5 - 840, y * 1.5 - 730) for x, y in RING]); r = premul(r, (440, round(r.height * 440 / r.width)))
    save('town_arena', isle(r, 420, 66, '#FF4A3A', up=1.12))
    g = premul(HOUSE, (440, round(HOUSE.height * 440 / HOUSE.width))); s = trim(key(raw('sign_guild'))); s = premul(s, (120, round(s.height * 120 / s.width)))
    w, h = 600, g.height + 150; o = light(w, h, .5, .47, .5, .46, '#FFC04A', .9); put(o, shade(g, 1.05), 70, 70); put(o, s, 74, 70 + g.height * .33); save('town_guild', o)
    t = trim(pink(raw('land_3'))); t = premul(t, (640, round(t.height * 640 / t.width))); o = light(760, t.height + 100, .5, .4, .5, .5, '#FF9A6A', .75); put(o, shade(t, 1.18), 60, 50); save('town_shrine', o)

def smoke():
    """One puff, soft at its edges."""
    o = Image.new('RGBA', (128, 128))
    for x, y, r, k in ((.5, .55, .42, .55), (.36, .5, .28, .5), (.63, .46, .30, .5), (.5, .36, .26, .45)): o.alpha_composite(light(128, 128, x, y, r, r, '#C9BCE4', k))
    o.save(OUT + 'town_smoke.png')

def save(n, i):
    # the light fades out by itself at three sides; below, the picture ends with the rock
    box = i.getchannel('A').point(lambda v: 255 * (v > 3)).getbbox(); i = i.crop(box[:3] + (i.getchannel('A').point(lambda v: 255 * (v > 160)).getbbox()[3],)); i.save(OUT + n + '.png'); print(n, i.size)

SIDE, WIDE, HIGH = 1300, 1620, 2240     # a part of the town is SIDE wide (SideWay), a tablet sees more of it
def ground():
    w = SIDE + WIDE; far = raw('field_a_far2'); a = np.asarray(far).astype('f4')
    sky = Image.fromarray(np.clip(a * (.50, .52, .80), 0, 255).astype('u1')).convert('RGBA')
    # as wide as both parts: the painting, and once more turned round, so that its edges meet
    k = HIGH / sky.height; sky = sky.resize((round(sky.width * k), HIGH), Image.LANCZOS); o = Image.new('RGBA', (w, HIGH))
    o.paste(sky, (0, 0)); o.paste(sky.transpose(0), (sky.width, 0))
    big = shade(bigger(TOWN, 1.28), 1.18); x, y = -20, 330
    g, p = glow(big, '#FFB04A', 60, .35); put(o, g, x - p, y - p); put(o, big, x, y)
    # the second part: the same town far away and small, and clouds between
    small = shade(bigger(TOWN.transpose(0), .62), .92); hazy = Image.blend(small.convert('RGB'), Image.new('RGB', small.size, (52, 40, 92)), .38); hazy.putalpha(small.getchannel('A')); put(o, hazy, 1790, 900)
    drowned = trim(pink(raw('land_2'))); drowned = shade(premul(drowned, (640, round(drowned.height * 640 / drowned.width))), .8); hazy = Image.blend(drowned.convert('RGB'), Image.new('RGB', drowned.size, (52, 40, 92)), .30); hazy.putalpha(drowned.getchannel('A')); isle_ = hazy
    c = trim(key(raw('cloud_bank'))); c = tint(shade(c, .50), '#6A78C0', .6)
    for cx, cy, cw in ((-260, 960, 900), (380, 1010, 1100), (1000, 990, 1000), (1880, 1130, 900), (2250, 1100, 800), (-240, 1290, 1100), (700, 1330, 1200), (1500, 1400, 1000), (2050, 1480, 1200), (1150, 1700, 1300), (-100, 1690, 1300), (2100, 1850, 1100), (500, 1930, 1500)):
        i = premul(c, (cw, round(c.height * cw / c.width))); put(o, i, cx, cy)
        if (cx, cy) == (2050, 1480): put(o, isle_, 1640, 1330)
    o.alpha_composite(light(w, HIGH, .5, 1.02, 1.2, .5, '#0A0418', .95))
    for n, x in ((1, 0), (2, SIDE)): o.crop((x, 0, x + WIDE, HIGH)).convert('RGB').save(OUT + f'town_ground{n}.png')

if __name__ == '__main__': houses(); smoke(); ground()
