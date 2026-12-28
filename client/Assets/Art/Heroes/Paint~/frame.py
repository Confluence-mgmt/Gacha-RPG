# Puts the heroes of cut.py into their frames: figure (whole), face, bust and head for each of the ten, all by one rule.
#   HERO_WORK=<folder> python3 frame.py [u02 ...]     cut_<unit>.png of cut.py lie there; that of u01 is hero_2b.png of ../../UiKit/Paint~/cut2b.py under this name
# The eyes stand at the same height in every frame. In face, bust and head the way from eyes to chin is the same too, so all heads are as large as each other.
# In a whole figure the pose decides how large he can be, and the weapon stays inside. Light behind them is by code; only the fire of u01 is our painted aura_fire.
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE + '/../../UiKit/Paint~')
from kit import *
WORK = os.environ['HERO_WORK'].rstrip('/') + '/'; OUT = HERE + '/../Resources/Looks/Plain/Pictures/'
# Between the eyes, and the chin, in a picture 1400 high; how large the figure is, 1 = 1400 high; and the element.
AT = dict(u01=(540, 159, 219, .95, 'fire'), u02=(456, 322, 385, 1.0, 'water'), u03=(422, 351, 410, 1.05, 'dark'), u04=(381, 372, 447, 1.08, 'earth'), u05=(515, 220, 283, 1.02, 'light'),
          u07=(822, 244, 294, .77, 'earth'), u08=(482, 235, 290, 1.02, 'fire'), u10=(310, 563, 643, .92, 'water'), u14=(496, 259, 320, 1.02, 'light'), u15=(495, 274, 334, 1.03, 'dark'))
GLOW = dict(fire=('#FF6A1E', '#FFC27A'), water=('#2F8CFF', '#A8E4FF'), earth=('#22B573', '#B8F5A0'), light=('#FFB62E', '#FFF0B0'), dark=('#8A3CF0', '#E0B0FF'))
ENAMEL = dict(fire=('#FF5A4A', '#B01530', '#4A0420'), water=('#4FB6FF', '#1658C4', '#0B1E63'), earth=('#2FE0A0', '#07795F', '#033A3C'), light=('#FFB04A', '#F0541C', '#8A1408'), dark=('#B77BFF', '#6223C0', '#260A5C'))
W, H, EYES = 1050, 1694, .30          # the whole figure
S, LINE, HEAD = 1280, .53, .114       # the portrait: the eyes, and from there to the chin
# u14: the raised hand has five fingers and no thumb, and nails on a glove. Nobody sees it: it is cut away, and a light by code stands in the place of that hand.
def hero(u):
    im = Image.open(WORK + f'cut_{u}.png').convert('RGBA')
    a = np.asarray(im).astype('f4').copy(); k = im.height / 1400; y, x = np.mgrid[0:im.height, 0:im.width]; x, y = x / k, y / k
    # The ground under u07 ends with the painting: only a round piece at the foot of the shield stays. Under the boot of u04 were crumbs of it.
    if u == 'u07':
        sole = np.interp(x, (612, 640, 680, 716, 736, 752, 796, 800, 802, 1008, 1012, 1020), (1262, 1272, 1275, 1263, 1251, 1256, 1247, 1238, 1226, 1226, 1260, 1319))
        a[..., 3] *= np.where((y > 1130) & (x < 612), np.maximum(np.clip((1 - np.hypot((x - 335) / 300, (y - 1190) / 200)) / .4, 0, 1), np.where(x > 330, np.clip((1205 - y) / 25, 0, 1), 0)), np.where(x >= 612, np.clip((sole + 1 - y) / 2, 0, 1), np.clip(x / 20, 0, 1)))
    if u == 'u04': a[..., 3] *= np.where(x > 840, np.clip((1346 - (x - 862) * .1 - y) / 2, 0, 1) * np.where(y > 1300, np.clip((990 - x) / 2, 0, 1), 1), 1)
    if u == 'u14':  # sleeve and cuff stay, the hand goes; so does the ring where the tips of the fingers lie on it
        ring = (np.hypot((x - 609) / 393, (y - 399) / 368) < 1) & (np.hypot((x - 609) / 330, (y - 399) / 303) > 1)
        arm = np.clip((y - 236) / 12, 0, 1); tips = np.clip((1.35 - np.hypot((x - 754) / 22, (y - 130) / 24)) * 3, 0, 1)
        a[..., 3] *= np.where((x > 678) & (x < 790) & (y < 250), np.where(ring, 1 - tips, arm), 1)
    return Image.fromarray(a.round().astype('u1'))
def placed(u, w, h, scale, x, y):
    """The hero on an empty frame: scale for a picture 1400 high, and where the point between the eyes comes."""
    im = hero(u); ex, ey = AT[u][:2]; k = scale * 1400 / im.height
    im = premul(im, (round(im.width * k), round(im.height * k))); o = Image.new('RGBA', (w, h)); o.paste(im, (round(x - ex * scale), round(y - ey * scale))); return o
def save(kind, u, im, size): im.convert('RGBa' if im.mode == 'RGBA' else 'RGB').resize(size, Image.LANCZOS).convert(im.mode).save(OUT + f'{kind}_{u}.png', optimize=True)
def fade(im, left, right, top, foot):
    a = np.asarray(im).astype('f4').copy(); h, w = a.shape[:2]; x = np.arange(w)[None]; y = np.arange(h)[:, None]; one = np.ones((h, w))
    for d, n in ((x, left), (w - 1 - x, right), (y, top), (h - 1 - y, foot)):
        if n: one *= np.clip(d / n, 0, 1) ** 1.3
    a[..., 3] *= one; return Image.fromarray(a.round().astype('u1'))
def reach(o, k, x, y):
    """The light that the hand of u14 is in: solid in the middle, so that nothing below it is seen."""
    ex, ey = AT['u14'][:2]; w, h = o.size; yy, xx = np.mgrid[0:h, 0:w]; xx, yy = (xx - x) / k + ex, (yy - y) / k + ey
    d = np.hypot((xx - 738) / .92, yy - 166)
    for c, r, al in (('#FFB62E', 185, .7), ('#FFE08A', 120, 1.6), ('#FFFFFF', 88, 1.9)):
        v = np.clip(np.clip(1 - d / r, 0, 1) ** 1.4 * al, 0, 1); o.alpha_composite(Image.fromarray(np.dstack([np.broadcast_to(hexc(c), (h, w, 3)), v * 255]).astype('u1')))
def figure(u):
    ex, ey, _, k, element = AT[u]; box = hero(u).getchannel('A').point(lambda v: 255 * (v > 90)).getbbox(); n = hero(u).height / 1400
    middle = (box[0] + box[2]) / 2 / n
    x = min(max(W / 2 - (middle - ex) * k, 40), W - 40)
    h = placed(u, W, H, k, x, H * EYES); deep, bright = GLOW[element]
    o = light(W, H, x / W * .4 + .3, .42, .5, .42, deep, .5)
    if u == 'u01':
        a = np.asarray(raw('aura_fire')).astype('f4'); m = np.clip((a.max(-1) - 26) / 200, 0, 1); fire = Image.fromarray(np.dstack([np.clip(a / np.maximum(m[..., None], .25), 0, 255), m * 255]).astype('u1')).resize((1050, 1400), Image.LANCZOS)
        put(o, fire, 0, H - 1400)
    for c, r, al in ((deep, 36, .6), (bright, 7, .4)): g, p = glow(h, c, r, al); o.alpha_composite(g.crop((p, p, p + W, p + H)))
    o.alpha_composite(h)
    if u == 'u14': reach(o, k, x, H * EYES)
    save('figure', u, fade(o, 36, 36, 10, 40), (W, H))
def portrait(u):
    ex, ey, chin, _, element = AT[u]; a, b, c = ENAMEL[element]
    o = grad(S, S, [(0, b), (.55, c), (.75, c), (1, b)])
    for q in ((.5, 1, .95, .95, a, 1), (.5, -.1, 1.1, .6, a, .8), (.5, .02, .8, .3, '#FFFFFF', .28)): o.alpha_composite(light(S, S, *q))
    y, x = np.mgrid[0:S, 0:S]; rays = np.zeros((S, S, 4), 'u1'); rays[..., :3] = 255; rays[..., 3] = (np.cos(np.arctan2(y - S * .49, x - S / 2) * 18) > .2) * 70
    o.alpha_composite(Image.fromarray(rays)); o.alpha_composite(light(S, S, .5, .5, .4, .4, '#FFFFFF', .35))
    h = placed(u, S, S, HEAD * S / (chin - ey), S / 2, S * LINE); g, p = glow(h, '#FFFFFF', 20, .5); o.alpha_composite(g.crop((p, p, p + S, p + S))); o.alpha_composite(h)
    if u == 'u14': reach(o, HEAD * S / (chin - ey), S / 2, S * LINE)
    o = o.convert('RGB')
    cut = lambda l, t, r, f: o.crop([round(S * v) for v in (l, t, r, f)])
    save('face', u, o, (512, 512)); save('bust', u, cut(.1, .084, .9, .884), (448, 448))
    n, c = 288, 288 * 4 * .11; m = Image.new('L', (n * 4, n * 4)); e = n * 4; ImageDraw.Draw(m).polygon([(c, 0), (e - c, 0), (e, c), (e, e - c), (e - c, e), (c, e), (0, e - c), (0, c)], fill=255)
    q = cut(.25, .24, .75, .74).resize((n, n), Image.LANCZOS); q.putalpha(m.resize((n, n), Image.LANCZOS)); q.save(OUT + f'head_{u}.png', optimize=True)
if __name__ == '__main__':
    for u in sys.argv[1:] or AT: figure(u); portrait(u)
