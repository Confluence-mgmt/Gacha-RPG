# The banners of chapters, events, giants, material, training, missions and news, each a cut of its own out of pictures we own (T-216).
#   [HEROES=<folder>] python3 banners.py [name ... | heroes | grounds]      writes into ../Resources/Looks/Plain/Pictures. Needs numpy, scipy, opencv, pillow. No model is asked, nothing is painted anew.
# Each is 1200 x 400. A banner shows the middle 270 of it, the news and the missions more. What it is about stands right of the middle; at the left it is dark, there the name lies.
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from town import *
import cv2
W, H = 1200, 400

def sky(n, y, turned=False, up=1.0, x=0):
    """A stretch of one of our skies, as wide as the banner."""
    i = raw(n); k = W / (i.width - 2 * abs(x)); i = i.resize((round(i.width * k), round(i.height * k)), Image.LANCZOS); i = i.transpose(0) if turned else i
    return shade(i.crop((round(abs(x) * k), round(y), round(abs(x) * k) + W, round(y) + H)).convert('RGBA'), up)

def spot(i, box, turned=False, up=1.0):
    """A cut, box in pixels of the picture shown 1610 wide: left, top, width."""
    k = i.width / 1610; x, y, w = (v * k for v in box); h = w * H / W; p = Image.new('RGBA', (round(w), round(h))); p.paste(i, (-round(x), -round(y)))
    c = premul(p, (W, H)); r, g, b, a = c.split(); c = Image.merge('RGB', (r, g, b)).filter(ImageFilter.UnsharpMask(1.4, 60, 2)); c.putalpha(a); c = c.transpose(0) if turned else c
    return shade(c, up)

def on(ground, *over):
    o = ground.convert('RGBA')
    for i, x, y in over: put(o, i, x, y)
    return o

def tall(i, h): return premul(i, (round(i.width * h / i.height), h))

def finish(n, i, lamp=None, dark=.80):
    """Dark at the left for the name, a little at the foot, and a light where the picture is about something."""
    o = i.convert('RGBA')
    if lamp: o.alpha_composite(light(W, H, .72, .5, .5, .9, lamp, .32))
    x = np.linspace(0, 1, W)[None]; y = np.linspace(0, 1, H)[:, None]; a = np.zeros((H, W, 4), 'u1'); a[..., :3] = (12, 4, 26)
    a[..., 3] = 255 * np.clip(dark * np.clip((.62 - x) / .50, 0, 1) ** .8 + .42 * np.clip((y - .62) / .38, 0, 1) ** 1.3, 0, .9); o.alpha_composite(Image.fromarray(a))
    o.convert('RGB').save(OUT + 'banner_' + n + '.png')
    # the same for a card that is as high as wide: what it is about, without the dark side
    if n in CARDS:
        c = i.convert('RGBA'); c.alpha_composite(light(W, H, .72, .5, .5, .9, lamp or '#FFFFFF', .2)); at = CARDS[n]; c.crop((at, 0, at + H, H)).convert('RGB').save(OUT + 'card_' + n + '.png')

CARDS = dict(event=560, siege=520, choir=560, forge=560, roots=560, market=620, ferry=640, engines=560, flags=600)

def all_():
    one, two, three = (pink(raw(f'land_{i}')) for i in (1, 2, 3)); whole = lambda i, h: tall(trim(i), h)
    dusk, day = 'field_a_far2', 'field_b_far'
    heroes, night = raw('home_heroes'), raw('scene_exploring')
    crystal = premul(trim(key(raw('field_a_mid2'))), (1500, round(1500 * trim(key(raw('field_a_mid2'))).height / trim(key(raw('field_a_mid2'))).width)))
    boss, iron = trim(key(raw('boss_giant2'))), trim(key(raw('boss_giant')))
    red = lambda: shade(cover(raw('scene_raid'), W, H, .1, .1, 1.7).filter(ImageFilter.GaussianBlur(5)).convert('RGBA'), .95)
    scene = lambda n, cy, z=1.0, cx=.5, up=1.35: shade(cover(raw('scene_' + n), W, H, cx, cy, z).convert('RGBA'), up)
    sprites = lambda ground, things: on(ground, *[(tall(i, h), x, y) for i, h, x, y in things])
    swirl = raw('aura_fire').resize((560, 753), Image.LANCZOS); f = np.asarray(swirl); swirl = Image.fromarray(np.dstack([f, f.max(-1)]).astype('u1'))
    make = dict(
        # chapter 1, the burning gate
        c1_1=lambda: (on(sky(dusk, 400, up=.55), (spot(one, (150, 545, 640), up=1.2), 0, 0)), '#FF7A2E'),
        c1_2=lambda: (on(sky(dusk, 330, up=.7), (spot(one, (240, 92, 760), up=1.25), 0, 0)), '#FF7A2E'),
        c1_3=lambda: (spot(one, (285, 385, 420), up=1.25), '#FF7A2E'),
        c1_4=lambda: (spot(one, (860, 455, 420), up=1.25), '#FF7A2E'),
        c1_5=lambda: (on(sky(dusk, 560, up=.8), (spot(raw(dusk).convert('RGBA'), (0, 640, 860), True, .85), 0, 0)), '#FF9A4E'),
        # chapter 2, the drowned crusade
        c2_1=lambda: (spot(two, (560, 745, 560), up=1.25), '#40E0D0'),
        c2_2=lambda: (on(sky(dusk, 300, up=.5), (spot(two, (690, 160, 620), up=1.3), 0, 0)), '#40C8FF'),
        c2_3=lambda: (spot(two, (800, 440, 620), up=1.2), '#40E0B0'),
        c2_4=lambda: (spot(two, (130, 480, 480), True, 1.25), '#40E0D0'),
        c2_5=lambda: (spot(two, (250, 215, 700), up=1.1), '#BFE8FF'),
        # chapter 3, the walking wood
        c3_1=lambda: (on(sky(dusk, 420, up=.9), (crystal.transpose(0), -330, -400)), '#B48CFF'),
        c3_2=lambda: (on(sky(dusk, 330, True, .6), (spot(three, (100, 430, 640), up=1.3), 0, 0)), '#7AE08A'),
        c3_3=lambda: (on(sky(dusk, 330, up=.6), (spot(three, (380, 340, 720), up=1.3), 0, 0)), '#FF8A5A'),
        c3_4=lambda: (spot(three, (440, 500, 640), up=1.3), '#FFD27A'),
        c3_5=lambda: (on(sky(dusk, 330, True, .8), (spot(three, (430, 40, 760), up=1.2), 0, 0)), '#FF6A4A'),
        # events
        event=lambda: (shade(sky(day, 560), .66), '#FFD27A'),
        siege=lambda: (on(sky(dusk, 400, up=.5), (spot(one, (195, 640, 400), up=1.35), 0, 0)), '#FFB45A'),
        choir=lambda: (on(sky(day, 120, True, .8), (tall(cut(two, [(x * two.width / 1610, y * two.width / 1610) for x, y in ((495, 360), (510, 300), (600, 265), (690, 225), (775, 195), (810, 260), (855, 370), (930, 365), (935, 390), (850, 470), (790, 505), (610, 495), (530, 490))]), 430), 600, 0)), '#FFF0B0'),
        forge=lambda: (spot(one, (600, 215, 330), up=1.3), '#FF7A2E'),
        roots=lambda: (spot(three, (560, 440, 520), up=1.35), '#FF8A4A'),
        market=lambda: (on(sky(dusk, 250, True, .6), (shade(bigger(TOWN, 1.0), 1.35), -120, -45)), '#FFC46A'),
        ferry=lambda: (scene('exploring', .18, 1.25, .75, 1.35), '#8A7BFF'),
        engines=lambda: (on(sky(dusk, 400, up=.5), (spot(one, (440, 742, 345), up=1.35), 0, 0)), '#FFB45A'),
        flags=lambda: (shade(cover(heroes, W, H, .5, .24, 1.05).convert('RGBA'), 1.25), '#FFB08A'),
        # giants
        giant_fire=lambda: (on(red(), (tall(boss, 720), 500, 58)), '#FF5A2E'),
        giant_iron=lambda: (on(sky(dusk, 420, up=.6), (tall(iron, 820), 480, 62)), '#FF7A2E'),
        giant=lambda: (scene('raid', .25, 1.0, .5, 1.3), '#FF3A2E'),
        # material: a shrine for each element
        shrine_fire=lambda: (on(shade(sky(dusk, 560, up=.55), 1), (swirl.rotate(-8), 600, -150)), '#FF6A1E'),
        shrine_water=lambda: (on(sky(dusk, 300, up=.7), (spot(two, (900, 200, 520), up=1.4), 0, 0)), '#4AB4FF'),
        shrine_earth=lambda: (spot(three, (380, 690, 560), up=1.35), '#7AF08A'),
        shrine_light=lambda: (shade(cover(raw('scene_quests').crop((190, 150, 830, 470)), W, H, 0, .6, 1.0).convert('RGBA'), 1.0), '#FFE27A'),
        shrine_dark=lambda: (shade(cover(heroes, W, H, 1, .72, 1.25).convert('RGBA'), 1.35), '#A050FF'),
        tools=lambda: (sprites(shade(spot(one, (600, 215, 330)), .55), [(SIGNS3[2], 230, 560, 60), (SIGNS3[11], 270, 960, 70), (SIGNS1[2], 330, 700, 45)]), '#FFB45A'),
        # training
        yard=lambda: (scene('arena', .2, 1.0, .5, 1.7), '#FF5A3A'),
        gold=lambda: (sprites(on(sky(dusk, 900, up=.45)), [(SIGNS1[3], 330, 740, 50), (SIGNS4[2], 190, 620, 180), (SIGNS4[2], 130, 1060, 240), (SIGNS4[2], 100, 700, 70)]), '#FFC23A'),
        # missions and what is left
        missions=lambda: (scene('missions', .35, 1.0, .5, 1.7), '#60FFA0'),
        join=lambda: (scene('join', .35, 1.0, .5, 1.05), '#FFC46A'),
        town=lambda: (on(sky(dusk, 250, up=.7), (shade(bigger(TOWN, 1.12), 1.35), -220, -75)), '#FFC46A'),
        sky=lambda: (sky(dusk, 330, up=.95), '#FFB08A'),
    )
    for n in sys.argv[1:] or make: finish(n, *make[n]()); print(n)

# Head to waist of each painted hero of ../../Heroes (T-215): left, top and width in its figure shown 400 wide. u14 stands in a frame there, so nothing can be cut out.
HEROES = dict(u01=(86, 69, 265), u02=(77, 77, 316), u03=(68, 66, 326), u04=(6, 116, 337), u05=(15, 60, 302), u07=(82, 217, 318), u08=(54, 94, 312), u10=(29, 136, 342), u15=(51, 57, 339))
def heroes(where):
    for u, (x, y, w) in HEROES.items():
        i = Image.open(f'{where}/figure_{u}.png').convert('RGBA'); k = i.width / 400; i = i.crop(tuple(round(v * k) for v in (x, y, x + w, y + w / 1.1)))
        # soft where the frame cuts through fire, cloak or shield: at both sides and over the head
        i = premul(i, (462, 420)); x = np.linspace(0, 1, 462)[None]; y = np.linspace(0, 1, 420)[:, None]; soft = np.clip(x / .24, 0, 1) * np.clip((1 - x) / .10, 0, 1) * np.clip(y / .05, 0, 1)
        a = np.asarray(i).copy(); a[..., 3] = (a[..., 3] * (soft * soft * (3 - 2 * soft))).astype('u1'); Image.fromarray(a).save(OUT + f'banner_{u}.png')

# The ground behind what is to be read, one for each part of the app (T-273): a painting of ours, a little out of focus, in the color of that part (hue_* in look.json).
# Its light lies in a narrow band: never near black, and never so bright that white words need more than it gives (4.5 to 1). GroundTests measures both.
#   picture, the part of it (left, top, right, bottom), color, where it is cut, how much of the color, how bright
GROUNDS = dict(
    quests=('field_b_far', (0, 0, 1, 1), '#3A6CE8', (.5, .5), .45, 89),
    units=('home_heroes', (0, 0, 1, 1), '#1688A8', (.5, .5), .42, 79),
    equip=('scene_quests', (.20, .10, .80, .68), '#4A8C48', (.45, .5), .22, 80),
    shop=('field_a_far2', (0, 0, 1, 1), '#A84890', (.2, .5), .36, 83),
    summon=('scene_exploring', (0, 0, 1, 1), '#8B5CE6', (.78, .5), .34, 78),
    fight=('scene_arena', (0, 0, 1, 1), '#806C5A', (.02, .5), .86, 73),
    people=('scene_town', (0, 0, 1, 1), '#2CA08C', (.5, .5), .34, 78),
    calm=('field_a_ground', (0, .42, 1, 1), '#6078B0', (.5, .5), .45, 78))

def eye(p):
    """The light of a color as the eye reckons it (WCAG 2.2)."""
    q = np.clip(p, 0, 255) / 255; return np.where(q <= .04045, q / 12.92, ((q + .055) / 1.055) ** 2.4) @ np.array([.2126, .7152, .0722])

def ground(n, top=.150):
    src, box, hue, at, much, mean = GROUNDS[n]; i = raw(src); w, h = i.size; grey = np.array([.3, .59, .11])
    i = cover(i.crop(tuple(round(v * k) for v, k in zip(box, (w, h, w, h)))), 720, 1560, *at).filter(ImageFilter.GaussianBlur(1.6)); a = np.asarray(i).astype('f8'); l = a @ grey
    f = l - cv2.GaussianBlur(l, (0, 0), 220); v = mean + 40 * np.tanh(f / max(f.std(), 1) / 1.5) # its light and shade, without its bright and its dark half
    v = v * (1.08 - .16 * np.linspace(0, 1, 1560)[:, None]); c = np.array([int(hue[j:j + 2], 16) for j in (1, 3, 5)], 'f8'); c /= c @ grey
    m = much * c + (1 - much) * np.clip(a / np.maximum(l, 12)[..., None], .3, 2.2); p = v[..., None] * m / (m @ grey)[..., None]
    for _ in range(6): p = p * np.minimum(1, (top / np.maximum(eye(p), 1e-4)) ** .45)[..., None]
    Image.fromarray(np.clip(p, 0, 255).round().astype('u1')).save(OUT + f'ground_{n}.png'); print('ground_' + n)
    # the inside of a large window: the painted stone that it always had, lit, with a breath of that color. No painting shows through it, or the window looks hollow, and no flat color, or it looks unpainted (four blind judges)
    w = np.asarray(cover(raw('field_a_ground').crop((500, 1380, 780, 1824)), 480, 760).convert('L').filter(ImageFilter.GaussianBlur(1.5))).astype('f8'); w = w - cv2.GaussianBlur(w, (0, 0), 40)
    t = (62 + 11 * np.tanh(w / max(w.std(), 1) / 1.6)) * (1.10 - .2 * np.linspace(0, 1, 760)[:, None]); warm = np.array([1.05, .99, .93]); m = .78 * warm / (warm @ grey) + .22 * c
    Image.fromarray(np.clip(t[..., None] * m / (m @ grey), 0, 255).round().astype('u1')).resize((320, 506), Image.LANCZOS).save(OUT + f'window_{n}.png')

def cloud():
    """A cloud of the sky behind the quests, which goes over it: soft, and a little lighter than what lies under it."""
    i = trim(key(raw('cloud_bank'))); i = premul(i, (864, round(864 * i.height / i.width))); a = np.asarray(i).astype('f8'); there = a[..., 3] / 255; soft = lambda v: cv2.GaussianBlur(v, (0, 0), 2)
    l = soft(a[..., :3] @ np.array([.3, .59, .11]) * there) / np.maximum(soft(there), 1e-3) # only what is there counts, so its edge is not darker
    light_ = np.clip(l / max(l.max(), 1), 0, 1); o = np.zeros(a.shape); o[..., :3] = np.array([112, 140, 204]); o[..., 3] = 255 * cv2.GaussianBlur(there, (0, 0), 9) * there * (.25 + .55 * light_)
    Image.fromarray(np.clip(o, 0, 255).round().astype('u1')).save(OUT + 'ground_cloud.png')

def fade():
    """From nothing to the night of the town: over its sky, and behind what stands at the foot of a banner."""
    y = np.linspace(0, 1, 240)[:, None]; o = np.zeros((240, 48, 4), 'u1'); o[..., :3] = (41, 21, 68); o[..., 3] = 255 * y ** 1.2
    Image.fromarray(o).save(OUT + 'ground_fade.png')

if __name__ == '__main__':
    if sys.argv[1:] == ['grounds']: [ground(n) for n in GROUNDS]; cloud(); sys.exit()
    if sys.argv[1:] != ['heroes']: all_()
    if len(sys.argv) < 2: [ground(n) for n in GROUNDS]; cloud(); fade()
    if sys.argv[1:] in ([], ['heroes']): heroes(os.environ.get('HEROES') or os.path.join(OUT, '../../../../../Heroes/Resources/Looks/Plain/Pictures'))
