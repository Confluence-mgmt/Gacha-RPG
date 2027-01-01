# The pictures of the raid (T-220): the boss behind the title, the crowns of the first three and the painted button, all out of pictures we own. No model, nothing fetched.
#   python3 raid.py      writes them into ../Resources/Looks/Plain/Pictures. Needs numpy, scipy, opencv, pillow and the painted sheets (git lfs pull). Run twice it writes the same files.
# scene_raid, boss_giant, boss_giant2, giant_fight and emblem_hero have their records beside them in art-src/units/menu/still.
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE + '/../../../Art/UiKit/Paint~')
from kit import *
OUT = HERE + '/../Resources/Looks/Plain/Pictures/'
GOLD = [(0, '#FFF6C4'), (.18, '#FFD766'), (.45, '#D9942B'), (.6, '#8E4F16'), (.8, '#E3A33A'), (1, '#FFE79A')]; IRON = [(0, '#4A4260'), (.3, '#241C38'), (1, '#120C20')]; INK = '#0A0512'

# ---- the crown of our own badge. The grip of its sword, which lies over the band, gives way to the band beside it
badge = trim(key(raw('emblem_hero'))); a = np.asarray(badge.crop((int(badge.width * .28), 0, int(badge.width * .72), int(badge.height * .33)))).copy()
a[250:300, 205:231] = a[250:300, 179:205][:, ::-1]; a[250:300, 231:257] = a[250:300, 257:283][:, ::-1]
h, w = a.shape[:2]; y, x = np.mgrid[:h, :w]
foot = 281 + 20 * ((x - 230) / 135.) ** 2                        # the lower edge of the band
there = np.clip(foot - y, 0, 1) * (np.abs(x - 230) < 205)
there *= ~((y > 262) & (np.abs(x - 230) > 142))                  # the wings of the badge begin here
a[..., 3] = (a[..., 3] * there).astype('u1'); dark = np.clip((foot - y) / 5, 0, 1)[..., None]; a[..., :3] = (a[..., :3] * (.25 + .75 * dark)).astype('u1')
crown = trim(Image.fromarray(a))
def metal(im, stops):
    """The same crown in another metal: its light and dark stay, and so does the stone."""
    p = np.asarray(im).astype('f4'); r, g, b = p[..., 0], p[..., 1], p[..., 2]; v = (r * .35 + g * .5 + b * .15) / 255; stone = np.clip((r - g - 90) / 50, 0, 1) * (b > g - 12)
    q = np.stack([np.interp(v, [s for s, _ in stops], [hexc(c)[k] for _, c in stops]) for k in range(3)], -1); p[..., :3] = q * (1 - stone[..., None]) + p[..., :3] * stone[..., None]
    return Image.fromarray(p.clip(0, 255).astype('u1'))
for name, im in (('raid_crown_1', crown), ('raid_crown_2', metal(crown, [(0, '#0E1018'), (.3, '#4C566B'), (.6, '#A9B6CB'), (.85, '#E9F1FB'), (1, '#FFFFFF')])), ('raid_crown_3', metal(crown, [(0, '#140805'), (.3, '#5E2A14'), (.6, '#B9683A'), (.85, '#F0AE7C'), (1, '#FFE2C4')]))):
    fit(im, 232, 160).save(OUT + name + '.png', optimize=True)

# ---- the boss, as wide as a tablet: dark at the left, where his name stands, and gone at the foot, where the page goes on
W, H = 1440, 600
def soft(im, left=.9, top=0):
    p = np.asarray(im.convert('RGBA')).astype('f4'); yy, xx = np.mgrid[:H, :W]; u, v = xx / W, yy / H
    p[..., :3] *= (1 - left * np.clip((.50 - u) / .34, 0, 1) ** .8)[..., None]
    p[..., 3] = 255 * np.clip((1 - v) / .26, 0, 1) ** 1.3 * np.clip(v / .10 + top, 0, 1); return Image.fromarray(p.clip(0, 255).astype('u1'))
red = cover(raw('scene_raid'), W, H, .5, .2, 1.0)
def behind(blur, up): return shade(red.filter(ImageFilter.GaussianBlur(blur)).convert('RGBA'), up)
def stands(name, high, x, y, glow):
    o = behind(26, .8); o.alpha_composite(light(W, H, (x + high * .3) / W, .45, .42, .8, glow, .55)); g = trim(key(raw(name))); g = premul(g, (round(g.width * high / g.height), high)); shadow(o, g, x, y, 0, .8, 22); o.alpha_composite(g.crop((0, max(0, -y), g.width, min(g.height, H - y))), (x, max(0, y))); return o
face = cover(raw('scene_raid'), 1440, 720, .5, .5).convert('RGBA').crop((0, 30, 1440, 630))
# his face stands right of the middle: the left half is the name's
moved = behind(20, .9); moved.alpha_composite(face.crop((0, 0, W - 190, H)), (190, 0)); m = np.ones((H, W), 'f4'); m[:, :190] = 0; m = cv2.GaussianBlur(m, (0, 0), 40)
moved = Image.composite(moved, behind(20, .9), Image.fromarray((np.clip((m - .5) * 2, 0, 1) * 255).astype('u1')))
for name, im in (('raid_boss_face', moved), ('raid_boss_iron', stands('boss_giant', 1150, 410, -10, '#FF6A2A')), ('raid_boss_fire', stands('boss_giant2', 1000, 400, 0, '#FF5A1E'))):
    soft(im).save(OUT + name + '.png', optimize=True)

# ---- the button that opens a raid, in the frame of the painted ones (../../../Art/UiKit/Paint~/look.py), twice as large as it stands there
w, h = 472 * 2, 173 * 2 # and 5 free at each side, as the one beside it
def frame(body, c=36, t=2.5, gem=76):
    o = Image.new('RGBA', (w, h)); poly = lambda i: cutc(w, h, i, max(1, c - i * .59))
    for i, g in ((0, [(0, INK), (1, INK)]), (1.6, GOLD), (4.2, IRON), (7.6, GOLD[::-1]), (9.4, [(0, INK), (1, INK)])): lay(o, grad(w, h, g), mask(w, h, poly(i * t)))
    m = mask(w, h, poly(10.4 * t)); lay(o, body, m); lay(o, Image.new('RGBA', (w, h), (8, 2, 20, 255)), ImageChops.subtract(m, mask(w, h, [(px, py + 12) for px, py in poly(13.4 * t)], blur=10)).point(lambda v: int(v * .7)))
    f = trim(key(raw('frame_a_heavy'))); q = int(f.height * .31); k = premul(f.crop((0, 0, q, q)), (gem, gem))
    for p, px, py in ((k, 0, 0), (k.transpose(0), w - gem, 0), (k.transpose(1), 0, h - gem), (k.transpose(0).transpose(1), w - gem, h - gem)): o.alpha_composite(p, (px, py))
    return o
b = shade(cover(raw('scene_raid'), w, h, .1, .2, 1.1).filter(ImageFilter.GaussianBlur(7)).convert('RGBA'), 1.15); b.alpha_composite(light(w, h, .62, .5, .5, .9, '#FF7A22', .8))
four = key(raw('giant_fight')); one = trim(four.crop((0, 0, 1024, 1024))); z = 860; one = premul(one, (round(one.width * z / one.height), z)); b.alpha_composite(one.crop((0, 0, min(one.width, w - 330), h)), (330, 20))
b.alpha_composite(light(w, h, .42, .80, .60, .42, '#0A0418', .72)); o = Image.new('RGBA', (w + 20, h + 20)); o.alpha_composite(frame(b), (10, 10)); o.save(OUT + 'raid_open.png', optimize=True)
