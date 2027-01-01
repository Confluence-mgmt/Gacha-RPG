# Puts the heroes of cut.py into their frames: figure (whole), face, bust and head for each of the ten, all by one rule.
#   HERO_WORK=<folder> python3 frame.py [u02 ...]     cut_<unit>.png lie there: mend.py --cut writes them out of alpha/ (T-265). First they came from cut.py, and for u01 from ../../UiKit/Paint~/cut2b.py
# In face, bust and head the eyes stand at the same height, and the way from eyes to chin is the same, so all heads are as large as each other.
# Whole figures stand on one line, so that nobody hangs above the others; the pose decides how large each can be, and the weapon stays inside. Light behind them is by code; only the fire of u01 is our painted aura_fire.
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE + '/../../UiKit/Paint~')
from kit import *
WORK = os.environ['HERO_WORK'].rstrip('/') + '/'; OUT = HERE + '/../Resources/Looks/Plain/Pictures/'
# Between the eyes, the chin, how large the whole figure is, 1 = 1400 high, the lowest sole, and the element. All in a picture 1400 high.
AT = dict(u01=(540, 159, 219, 1.02, 1360, 'fire'), u02=(456, 322, 385, 1.02, 1368, 'water'), u03=(422, 351, 410, 1.06, 1357, 'dark'), u04=(381, 372, 447, 1.1, 1346, 'earth'), u05=(515, 220, 283, 1.08, 1346, 'light'),
          u07=(822, 244, 294, .85, 1320, 'earth'), u08=(482, 235, 290, 1.06, 1362, 'fire'), u10=(310, 563, 643, 1.05, 1366, 'water'), u14=(496, 259, 320, 1.66, None, 'light'), u15=(495, 274, 334, 1.09, 1352, 'dark'))
GLOW = dict(fire=('#FF6A1E', '#FFC27A'), water=('#2F8CFF', '#A8E4FF'), earth=('#22B573', '#B8F5A0'), light=('#FFB62E', '#FFF0B0'), dark=('#8A3CF0', '#E0B0FF'))
ENAMEL = dict(fire=('#FF5A4A', '#B01530', '#4A0420'), water=('#4FB6FF', '#1658C4', '#0B1E63'), earth=('#2FE0A0', '#07795F', '#033A3C'), light=('#FFB04A', '#F0541C', '#8A1408'), dark=('#B77BFF', '#6223C0', '#260A5C'))
W, H, FOOT = 1050, 1694, 1600         # the whole figure, and the line on which all stand
S, LINE, HEAD = 1280, .53, .114       # the portrait: the eyes, and from there to the chin
# u04 fights with the fists of a volcano: his rim is warm, or its green looks like something left over from the cut. The ground of his portrait keeps the color of his element.
RIM = dict(u04=('#FF7A2A', '#FFD59A'))
# u14: the raised hand has five fingers and no thumb, and nails on a glove. Nobody sees it: every picture of him ends at LAST, before that hand, and his whole one is a painting in a golden arch.
LAST = 672
# How strong the light behind a whole figure is. Until T-265 there were three lights, two of them a line round the body: every hero had the same halo, and the widest was cut straight at the top.
QUIET = .5
def hero(u):
    im = Image.open(WORK + f'cut_{u}.png').convert('RGBA')
    a = np.asarray(im).astype('f4').copy(); k = im.height / 1400; y, x = np.mgrid[0:im.height, 0:im.width]; x, y = x / k, y / k
    # The ground under u07 ends with the painting: only a round piece at the foot of the shield stays. Under the boot of u04 were crumbs of it.
    if u == 'u07':
        sole = np.interp(x, (612, 640, 680, 716, 736, 752, 796, 800, 802, 1008, 1012, 1020), (1262, 1272, 1275, 1263, 1251, 1256, 1247, 1238, 1226, 1226, 1260, 1319))
        a[..., 3] *= np.where((y > 1130) & (x < 612), np.maximum(np.clip((1 - np.hypot((x - 335) / 300, (y - 1190) / 200)) / .4, 0, 1), np.where(x > 330, np.clip((1205 - y) / 25, 0, 1), 0)), np.where(x >= 612, np.clip((sole + 1 - y) / 2, 0, 1), np.clip(x / 20, 0, 1)))
    if u == 'u04': a[..., 3] *= np.where(x > 840, np.clip((1346 - (x - 862) * .1 - y) / 2, 0, 1) * np.where(y > 1300, np.clip((990 - x) / 2, 0, 1), 1), 1)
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
def ground(w, h, element, cx, cy):
    """The enamel of the element with rays, as behind all portraits."""
    a, b, c = ENAMEL[element]; o = grad(w, h, [(0, b), (.55, c), (.75, c), (1, b)])
    for q in ((.5, 1, .95, .95, a, 1), (.5, -.1, 1.1, .6, a, .8), (.5, .02, .8, .3, '#FFFFFF', .28)): o.alpha_composite(light(w, h, *q))
    y, x = np.mgrid[0:h, 0:w]; rays = np.zeros((h, w, 4), 'u1'); rays[..., :3] = 255; rays[..., 3] = (np.cos(np.arctan2(y - cy * h, x - cx * w) * 18) > .2) * 70
    o.alpha_composite(Image.fromarray(rays)); return o
def arch(u):
    """Head to thigh in an arch as that of a gate, with a rim of gold. What stands in it was painted for T-215 and is taken as it ships; only the light round the arch is ours to make again."""
    w, h, t = 760, 1440, 2; left, top = (W - w) // 2, FOOT - h
    m = Image.new('L', (W * t, H * t)); d = ImageDraw.Draw(m); x0, y0, x1, y1 = [v * t for v in (left, top, left + w, top + h)]; r = (x1 - x0) / 2
    d.ellipse((x0, y0, x1, y0 + 2 * r), fill=255); d.rectangle((x0, y0 + r, x1, y1), fill=255); m = m.resize((W, H), Image.LANCZOS)
    old = np.asarray(Image.open(OUT + f'figure_{u}.png').convert('RGBA')).copy(); old[np.asarray(m) < 250, :3] = (0x1A, 0x0F, 0x08); old[..., 3] = np.asarray(m)
    o = behind(W, H, W / 2, top + h / 2, GLOW[AT[u][5]][0], QUIET); o.alpha_composite(Image.fromarray(old)); return o
def behind(w, h, x, y, color, strength, seed=265):
    """The one light behind a hero (T-265): widest in the middle, and nothing at all long before the frame ends. Its steps are broken by grain, so no ring shows."""
    yy, xx = np.mgrid[0:h, 0:w]; x = min(max(x, w * .42), w * .58); y = min(max(y, h * .36), h * .64); rx, ry = min(x, w - x) * .97, min(y, h - y) * .97
    a = np.clip(1 - ((xx - x) / rx) ** 2 - ((yy - y) / ry) ** 2, 0, 1) ** 3 * 255 * strength
    grain = np.random.default_rng(seed); a = np.where(a > .5, a + grain.random(a.shape) - grain.random(a.shape), 0)
    return Image.fromarray(np.dstack([np.broadcast_to(hexc(color), (h, w, 3)), np.clip(a + .5, 0, 255)]).astype('u1'))
def figure(u):
    if u == 'u14': save('figure', u, arch(u), (W, H)); return
    ex, ey, _, k, sole, element = AT[u]; box = hero(u).getchannel('A').point(lambda v: 255 * (v > 90)).getbbox(); n = hero(u).height / 1400
    x = min(max(W / 2 - ((box[0] + box[2]) / 2 / n - ex) * k, 40), W - 40); y = FOOT - (sole - ey) * k
    h = placed(u, W, H, k, x, y); deep, _ = RIM.get(u, GLOW[element]); foot = (box[1] + box[3]) / 2 / n
    o = behind(W, H, W / 2, y + (foot - ey) * k, deep, QUIET)
    if u == 'u01':
        a = np.asarray(raw('aura_fire')).astype('f4'); m = np.clip((a.max(-1) - 26) / 200, 0, 1); fire = Image.fromarray(np.dstack([np.clip(a / np.maximum(m[..., None], .25), 0, 255), m * 255]).astype('u1')).resize((1050, 1400), Image.LANCZOS)
        put(o, fire, 0, FOOT + 40 - 1400)
    o.alpha_composite(h); save('figure', u, fade(o, 36, 36, 10, 40), (W, H))
def portrait(u):
    ex, ey, chin, _, _, element = AT[u]; k = HEAD * S / (chin - ey); mid = S - (LAST - ex) * k if u == 'u14' else S / 2
    o = ground(S, S, element, mid / S, .49); o.alpha_composite(light(S, S, mid / S, .5, .4, .4, '#FFFFFF', .35))
    h = placed(u, S, S, k, mid, S * LINE); g, p = glow(h, '#FFFFFF', 20, .5); o.alpha_composite(g.crop((p, p, p + S, p + S))); o.alpha_composite(h); o = o.convert('RGB')
    cut = lambda x, half, t, f: o.crop([round(v) for v in (x - half * S, t * S, x + half * S, f * S)])
    save('face', u, o, (512, 512)); save('bust', u, cut(min(mid, S * .6), .4, .084, .884), (448, 448))
    n, c = 288, 288 * 4 * .11; m = Image.new('L', (n * 4, n * 4)); e = n * 4; ImageDraw.Draw(m).polygon([(c, 0), (e - c, 0), (e, c), (e, e - c), (e - c, e), (c, e), (0, e - c), (0, c)], fill=255)
    q = cut(mid, .25, .24, .74).resize((n, n), Image.LANCZOS); q.putalpha(m.resize((n, n), Image.LANCZOS)); q.save(OUT + f'head_{u}.png', optimize=True)
# u14: between his hair and his collar stood a piece of the old ground, white (T-265). In pixels of the key picture, and a place beside it that is open ground in every picture of him.
WEDGE, BESIDE = [(810, 534), (811, 550), (811, 566), (823, 563), (817, 553), (813, 540)], (782, 564)
def mended():
    """Once: the pictures of u14 as they ship, with the color of their own ground in that place."""
    ex, ey, chin, k, *_ = AT['u14']; p = HEAD * S / (chin - ey); mid = S - (LAST - ex) * p; n = 2368 / 1400
    for kind, scale, x, y in (('figure', k, (W + 760) / 2 - 14 - (LAST - ex) * k, FOOT - 1440 + 330), ('face', p / 2.5, mid / 2.5, S * LINE / 2.5), ('bust', p * .4375, (mid - min(mid, S * .6) + .4 * S) * .4375, (S * LINE - round(.084 * S)) * .4375), ('head', p * .45, .25 * S * .45, (S * LINE - round(.24 * S)) * .45)):
        at = lambda q: (x + (q[0] / n - ex) * scale, y + (q[1] / n - ey) * scale); f = OUT + f'{kind}_u14.png'; im = Image.open(f); a = np.asarray(im).astype('f4').copy(); h, w = a.shape[:2]
        m = np.asarray(mask(w, h, [at(q) for q in WEDGE], 8, .45)).astype('f4')[..., None] / 255; m = np.clip(m * 1.5, 0, 1); bx, by = (round(v) for v in at(BESIDE)); color = np.median(a[by - 2:by + 3, bx - 2:bx + 3, :3].reshape(-1, 3), 0)
        a[..., :3] = a[..., :3] * (1 - m) + color * m; Image.fromarray(a.round().astype('u1')).save(f, optimize=True)
def record():
    """Writes into asset.json what each picture is, so that none can take the place of another one unseen. One run at a time."""
    import glob, hashlib, json
    f = HERE + '/../asset.json'; r = json.load(open(f)); r['made'] = {os.path.basename(p)[:-4]: hashlib.sha256(open(p, 'rb').read()).hexdigest() for p in sorted(glob.glob(OUT + '*.png'))}
    open(f, 'w').write(json.dumps(r, indent=2) + '\n')
if __name__ == '__main__':
    if sys.argv[1:] == ['mended']: mended(); record(); sys.exit()
    for u in sys.argv[1:] or AT:
        figure(u)
        if u != 'u14': portrait(u)
    record()
