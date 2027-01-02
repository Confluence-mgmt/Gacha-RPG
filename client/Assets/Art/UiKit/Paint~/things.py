# A sign of its own for each thing that lies in the bag or pays in the shop (T-267, ruling R120: no two things with one picture).
#   python3 client/Assets/Art/UiKit/Paint~/things.py        from the root of the repo; needs pillow and numpy
# Two ways, both ours: put together out of the painted signs of the kit (coin, swords, banner, lantern, scroll, book, blade, staff, shield, potion, horn), or drawn here by code
# in the same light, from the upper left, with the same dark outline. No model was asked, nothing was fetched, nothing is bought.
# gem_small, gem_medium, gem_large and shard are gray: for an element that this app does not know yet. Each element has files of its own beside them, and the book too, in the color that look.json
# gives it and with its badge: a page that forgets the color shows five kinds of stones as one (T-272).
import math
import sys
import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter
P = 'client/Assets/Art/UiKit/Resources/Looks/Plain/Pictures/icon_'
N, K = 192, 4  # the size of a sign, and how much larger it is drawn
DARK = (22, 16, 30)
load = lambda n: Image.open(P + n + '.png').convert('RGBA').resize((N, N), Image.LANCZOS)
empty = lambda: Image.new('RGBA', (N, N))


def scaled(im, size, x, y, turn=0):
    """im, so large, with its middle there, on an empty sign."""
    o = empty(); im = im.rotate(turn, Image.BICUBIC, expand=True) if turn else im; im = im.resize((round(size * im.width / N), round(size * im.height / N)), Image.LANCZOS)
    o.paste(im, (round(x - im.width / 2), round(y - im.height / 2)), im); return o


def rim(im, wide=3, color=DARK):
    """A dark line round it, so that it stands out from what lies under it."""
    a = im.getchannel('A'); big = a.filter(ImageFilter.MaxFilter(wide * 2 + 1)).filter(ImageFilter.GaussianBlur(.7)); o = Image.new('RGBA', im.size, color + (0,)); o.putalpha(big); o.alpha_composite(im); return o


def paint(im, dark, light, keep=0):
    """The same picture in other metal: its light and dark between two colors. keep: so much of its own color stays."""
    a = np.asarray(im).astype('f4'); g = (a[..., :3] @ np.array([.3, .59, .11], 'f4') / 255)[..., None]; low, high = np.array(dark, 'f4'), np.array(light, 'f4')
    c = np.where(g < .75, low * .25 + (high - low * .25) * (g / .75) ** 1.15, high + (255 - high) * (g - .75) / .25 * .8); a[..., :3] = c * (1 - keep) + a[..., :3] * keep
    return Image.fromarray(a.clip(0, 255).astype('u1'))


def over(*all_):
    o = empty()
    for im in all_: o.alpha_composite(im)
    return o


def shape(draw, color, light=(255, 255, 255), strong=.45):
    """A filled shape with light from the upper left, a dark foot and an outline."""
    big = Image.new('L', (N * K, N * K)); draw(ImageDraw.Draw(big), K); m = big.resize((N, N), Image.LANCZOS); a = np.asarray(m).astype('f4') / 255
    y, x = np.mgrid[0:N, 0:N] / N; ys, xs = np.where(a > .5); u = (x - xs.min() / N) / max(.01, (xs.max() - xs.min()) / N); v = (y - ys.min() / N) / max(.01, (ys.max() - ys.min()) / N)
    d = (u * .45 + v * .75).clip(0, 1.2)[..., None]; c = np.array(color, 'f4'); l = np.array(light, 'f4')
    rgb = c * (1.12 - .62 * d) + (l - c) * strong * np.clip(.55 - d, 0, 1) * 1.6
    inner = np.asarray(m.filter(ImageFilter.MinFilter(7))).astype('f4') / 255; rgb = rgb * (.62 + .38 * inner[..., None])
    return rim(Image.fromarray(np.dstack([rgb.clip(0, 255), a * 255]).astype('u1')))


poly = lambda *pts: lambda d, k: d.polygon([(x * k, y * k) for x, y in pts], fill=255)
round_ = lambda x0, y0, x1, y1: lambda d, k: d.ellipse([x0 * k, y0 * k, x1 * k, y1 * k], fill=255)
line = lambda wide, *pts: lambda d, k: (d.line([(x * k, y * k) for x, y in pts], fill=255, width=round(wide * k), joint='curve'), [d.ellipse([(x - wide / 2) * k, (y - wide / 2) * k, (x + wide / 2) * k, (y + wide / 2) * k], fill=255) for x, y in (pts[0], pts[-1])])
GOLD, IRON, WOOD = (214, 150, 40), (150, 158, 176), (150, 92, 48)
coin, sheet = load('gold'), load('news')


def swords():
    b = load('blade'); return over(rim(b.transpose(Image.FLIP_LEFT_RIGHT), 3), rim(b, 3))


def medal():
    ribbon = [shape(poly((44, 6), (84, 6), (112, 84), (78, 92)), (176, 34, 44)), shape(poly((148, 6), (108, 6), (80, 84), (114, 92)), (208, 52, 56))]
    return over(*ribbon, rim(scaled(paint(coin, (70, 80, 110), (226, 234, 248)), 138, 96, 120)), scaled(swords(), 92, 96, 120))


def mark():
    return over(shape(poly((96, 4), (180, 50), (180, 142), (96, 188), (12, 142), (12, 50)), (158, 96, 46), (255, 214, 150)), shape(poly((96, 20), (166, 58), (166, 134), (96, 172), (26, 134), (26, 58)), (92, 46, 30)), rim(scaled(load('guild'), 128, 96, 98), 2))


def war_coin():
    return over(rim(scaled(paint(coin, (60, 16, 20), (206, 92, 74)), 176, 96, 96)), rim(scaled(load('blade'), 132, 96, 96), 2))


def black_lantern():
    a = np.asarray(load('lantern')).astype('f4'); warm = ((a[..., 0] - a[..., 2]) / 255 * (a[..., 0] / 255)).clip(0, 1)[..., None] ** 1.4; g = a[..., :3].mean(-1, keepdims=True)
    a[..., :3] = g * np.array([.42, .42, .55], 'f4') * (1 - warm) + np.array([150, 90, 255], 'f4') * warm * (g / 130).clip(0, 1.5); return Image.fromarray(a.clip(0, 255).astype('u1'))


def hymn():
    im = paint(sheet, (96, 84, 140), (226, 222, 250), .25); m = Image.new('L', (N * K, N * K)); pts = [(0, 0), (N, 0), (N, 104)] + [(N - 16 * i, 104 + (18 if i % 2 else -8) + i * 3) for i in range(1, 12)] + [(0, 150)]
    poly(*pts)(ImageDraw.Draw(m), K); im.putalpha(ImageChops.multiply(im.getchannel('A'), m.resize((N, N), Image.LANCZOS))); notes = [over(shape(line(5, (x + 9, y - 30), (x + 9, y)), (70, 40, 110)), shape(round_(x - 8, y - 7, x + 11, y + 8), (70, 40, 110))) for x, y in ((74, 84), (112, 96))]
    return rim(scaled(over(im, *notes), 196, 98, 118), 2)


def gear():
    teeth = lambda d, k: [d.polygon([((96 + r * math.cos(t + w)) * k, (96 + r * math.sin(t + w)) * k) for r, w in ((56, -.24), (90, -.16), (90, .16), (56, .24))], fill=255) for t in (i * math.pi / 4 for i in range(8))] and d.ellipse([28 * k, 28 * k, 164 * k, 164 * k], fill=255)
    return over(shape(teeth, (196, 138, 52), (255, 236, 170)), shape(round_(46, 46, 146, 146), (150, 96, 34)), shape(round_(56, 56, 136, 136), (212, 156, 66), (255, 240, 190)), *[shape(round_(96 + 24 * math.cos(t) - 8, 96 + 24 * math.sin(t) - 8, 96 + 24 * math.cos(t) + 8, 96 + 24 * math.sin(t) + 8), (70, 40, 20)) for t in (.78, 2.36, 3.93, 5.5)])


def ribbon():
    tail = [shape(poly((84, 96), (112, 104), (84, 186), (66, 168), (42, 176)), (30, 92, 178)), shape(poly((108, 96), (80, 104), (108, 186), (126, 168), (150, 176)), (44, 116, 206))]
    return over(*tail, shape(poly((92, 82), (20, 34), (10, 84), (22, 128)), (52, 130, 224)), shape(poly((100, 82), (172, 34), (182, 84), (170, 128)), (52, 130, 224)), shape(round_(70, 56, 122, 108), GOLD, (255, 240, 190)))


def rope():
    """Light hemp: it lies on dark pages. The turns of the strands are thin and without an outline of their own."""
    coil = []
    for r, y in ((78, 122), (74, 98), (70, 74)):
        coil.append(shape(lambda d, k, r=r, y=y: d.ellipse([(96 - r) * k, (y - 34) * k, (96 + r) * k, (y + 34) * k], outline=255, width=24 * k), (236, 200, 138), (255, 246, 214)))
        big = Image.new('RGBA', (N * K, N * K)); d = ImageDraw.Draw(big)
        for t in (i * math.pi / 7 + .1 for i in range(14)):
            d.line([(x * K, v * K) for x, v in ((96 + (r - 20) * math.cos(t), y + 13 * math.sin(t)), (96 + (r - 4) * math.cos(t + .16), y + 29 * math.sin(t + .16)))], fill=(150, 102, 54, 255), width=3 * K)
        coil.append(big.resize((N, N), Image.LANCZOS))
    return over(*coil)


def nails():
    def one(x, y, turn):
        body = over(shape(poly((88, 44), (104, 44), (101, 150), (96, 180), (91, 150)), IRON), shape(poly((66, 26), (126, 26), (118, 48), (74, 48)), (176, 184, 204))); return scaled(body, 176, x, y, turn)
    return over(one(62, 102, 24), one(130, 102, -24), one(96, 92, 0))


def acorn():
    cap = shape(lambda d, k: d.pieslice([30 * k, 26 * k, 162 * k, 150 * k], 180, 360, fill=255), (122, 74, 40), (230, 180, 120))
    return over(shape(line(11, (96, 32), (104, 10)), WOOD), shape(poly((44, 84), (148, 84), (146, 124), (122, 162), (96, 186), (70, 162), (46, 124)), (196, 44, 40), (255, 190, 160)), cap, *[shape(line(3, (x, 78), (x + 14, 46)), (78, 42, 22)) for x in (52, 74, 96, 118)])


def powder():
    sack = shape(poly((60, 62), (132, 62), (168, 120), (166, 166), (140, 184), (52, 184), (26, 166), (24, 120)), (134, 84, 52), (236, 190, 140))
    top = shape(poly((56, 20), (78, 34), (96, 18), (114, 34), (136, 20), (130, 60), (62, 60)), (158, 104, 66), (240, 200, 150))
    return over(top, sack, shape(line(10, (58, 62), (134, 62)), GOLD), *[shape(round_(x - r, y - r, x + r, y + r), (255, 176, 60), (255, 250, 210), .8) for x, y, r in ((96, 122, 20), (66, 138, 9), (126, 142, 11), (84, 158, 8), (112, 96, 7))])


def ingots():
    bar = lambda x, y: over(shape(poly((x - 42, y + 30), (x - 30, y - 8), (x + 30, y - 8), (x + 42, y + 30)), (122, 136, 166), (240, 246, 255)), shape(poly((x - 30, y - 8), (x - 20, y - 24), (x + 20, y - 24), (x + 30, y - 8)), (190, 202, 226)))
    return over(bar(52, 140), bar(140, 140), bar(96, 84))


def whetstone(color, sign, turn=0):
    slab = over(shape(poly((12, 124), (56, 92), (180, 112), (140, 150)), tuple(min(255, c + 46) for c in color), strong=.3), shape(poly((12, 124), (140, 150), (140, 182), (12, 156)), color, strong=.2), shape(poly((140, 150), (180, 112), (180, 144), (140, 182)), tuple(c * 2 // 3 for c in color), strong=.1))
    return over(slab, rim(scaled(load(sign), 122, 100, 68, turn), 2))


def seed(color, light, king, mark):
    """HP, ATK and DEF differ in color and in the mark on them: a cross, a sword, a shield."""
    body = shape(poly((96, 34), (126, 62), (146, 104), (142, 146), (120, 174), (96, 184), (72, 174), (50, 146), (46, 104), (66, 62)), color, light, .7)
    all_ = [body, shape(poly((98, 40), (112, 14), (146, 10), (134, 36)), (70, 156, 64), (210, 255, 170))]
    if mark == 'cross': on = shape(poly((82, 74), (110, 74), (110, 98), (134, 98), (134, 126), (110, 126), (110, 150), (82, 150), (82, 126), (58, 126), (58, 98), (82, 98)), (255, 255, 255))
    else: on = rim(scaled(load(mark), 104, 96, 112), 3)
    all_.append(on)
    if king: all_ = [scaled(over(body, on), 164, 96, 110), shape(poly((48, 62), (40, 12), (70, 34), (96, 4), (122, 34), (152, 12), (144, 62)), GOLD, (255, 246, 190), .7), *[shape(round_(x - 7, 42, x + 7, 56), (206, 40, 60), (255, 200, 210), .8) for x in (70, 96, 122)]]
    return over(*all_)


def arena():
    """Two swords against each other in a wreath. The sword and the shield of before are Equipment's alone."""
    leaves = []
    for side in (-1, 1):
        for i in range(9):
            t = math.pi / 2 + side * (.16 + i * .29); x, y = 96 + 70 * math.cos(t), 98 + 70 * math.sin(t); u = t + side * math.pi / 2
            for v in (u + .62, u - .62):
                c, d = math.cos(v), math.sin(v); leaves.append(poly((x, y), (x + 14 * c - 9 * d, y + 14 * d + 9 * c), (x + 34 * c, y + 34 * d), (x + 14 * c + 9 * d, y + 14 * d - 9 * c)))
    wreath = shape(lambda d, k: [leaf(d, k) for leaf in leaves], (244, 184, 60), (255, 250, 200), .7)
    return over(scaled(wreath, 184, 96, 98), scaled(swords(), 136, 96, 92))


def shop():
    """The chest of the tab at the foot, and before it the coins that are paid. The chest alone is the prize of a fight."""
    return over(scaled(load('chest'), 166, 86, 84), rim(scaled(coin, 78, 104, 148), 2), rim(scaled(coin, 88, 146, 138), 2))


def books():
    b = load('book'); return over(scaled(rim(b, 2), 128, 74, 62, 10), scaled(rim(b, 2), 128, 122, 78, -8), scaled(rim(b, 3), 142, 94, 128))


def gem(x, y, s):
    """One cut stone, gray: the look gives it the color of its element."""
    p = lambda *q: poly(*[(x + a * s, y + b * s) for a, b in q])
    return over(shape(p((0, -1), (.62, -.45), (.62, .4), (0, 1), (-.62, .4), (-.62, -.45)), (196, 196, 204)), shape(p((0, -.8), (.3, -.36), (0, .1), (-.3, -.36)), (246, 246, 252), strong=.2), shape(p((.3, -.36), (.5, .3), (0, .78), (0, .1)), (150, 150, 162), strong=.1))


def shard():
    return over(shape(poly((60, 186), (20, 112), (52, 20), (92, 58), (120, 6), (176, 92), (132, 176)), (190, 190, 200)), shape(poly((92, 58), (120, 6), (176, 92), (112, 112)), (240, 240, 248), strong=.2), shape(poly((60, 186), (72, 112), (112, 112), (132, 176)), (136, 136, 150), strong=.1))


def core():
    ring = shape(lambda d, k: d.ellipse([10 * k, 10 * k, 182 * k, 182 * k], outline=255, width=20 * k), GOLD, (255, 240, 190))
    return over(shape(round_(22, 22, 170, 170), (94, 34, 160), (230, 170, 255), .9), shape(round_(62, 62, 130, 130), (222, 120, 255), (255, 250, 255), .9), ring, *[shape(poly((96 + 92 * math.cos(t), 96 + 92 * math.sin(t)), (96 + 66 * math.cos(t + .16), 96 + 66 * math.sin(t + .16)), (96 + 66 * math.cos(t - .16), 96 + 66 * math.sin(t - .16))), (255, 210, 110)) for t in (0, 1.57, 3.14, 4.71)])


def of(element, sign):
    """The same thing of one element: its color, and its badge at the foot, so that nobody has to tell them apart by color alone."""
    import json
    c = np.array(json.load(open('client/Assets/Art/UiKit/Resources/Looks/Plain/look.json'))['color']['element_' + element]['$value']['components'], 'f4')
    a = np.asarray(sign).astype('f4'); a[..., :3] = (a[..., :3] * (.18 + .95 * c)).clip(0, 255)
    return over(scaled(Image.fromarray(a.astype('u1')), 180, 90, 88), rim(scaled(Image.open(P.replace('icon_', 'element_') + element + '-element_' + element + '.png').convert('RGBA').resize((N, N), Image.LANCZOS), 84, 148, 148), 3))


def limit():
    """A chain that gives way, for breaking a limit: the portal is Summon's alone."""
    link = lambda x, y, turn: scaled(shape(lambda d, k: d.rounded_rectangle([20 * k, 60 * k, 172 * k, 132 * k], radius=36 * k, outline=255, width=30 * k), (184, 192, 212), (255, 255, 255), .9), 116, x, y, turn)
    spark = shape(poly(*[(96 + (r := 50 if i % 2 == 0 else 20) * math.cos(i * math.pi / 8), 96 + r * math.sin(i * math.pi / 8)) for i in range(16)]), (255, 196, 60), (255, 255, 220), .9)
    return over(link(46, 146, 45), link(146, 46, 45), spark)


ELEMENTS = ('fire', 'water', 'earth', 'light', 'dark')
ALL = {
    'medal_arena': medal, 'mark_guild': mark, 'coin_war': war_coin, 'lantern_black': black_lantern, 'hymn': hymn, 'gear_brass': gear, 'ribbon': ribbon, 'rope': rope, 'nails': nails, 'acorn': acorn,
    'powder': powder, 'ingots': ingots, 'stone_physical': lambda: whetstone((150, 74, 62), 'blade'), 'stone_magic': lambda: whetstone((104, 78, 158), 'staff'), 'stone_defense': lambda: whetstone((78, 104, 150), 'shield'),
    'stone_heal': lambda: whetstone((82, 138, 88), 'potion'), 'stone_support': lambda: whetstone((170, 128, 62), 'horn'),
    'seed_hp': lambda: seed((64, 164, 74), (226, 255, 190), False, 'cross'), 'seed_atk': lambda: seed((206, 62, 48), (255, 214, 170), False, 'blade'), 'seed_def': lambda: seed((58, 110, 200), (200, 236, 255), False, 'shield'),
    'seed_hp_king': lambda: seed((64, 164, 74), (226, 255, 190), True, 'cross'), 'seed_atk_king': lambda: seed((206, 62, 48), (255, 214, 170), True, 'blade'), 'seed_def_king': lambda: seed((58, 110, 200), (200, 236, 255), True, 'shield'),
    'limit': limit, 'arena': arena, 'shop': shop, 'books': books, 'gem_small': lambda: gem(96, 100, 62), 'gem_medium': lambda: over(gem(62, 84, 68), gem(126, 112, 72)), 'gem_large': lambda: over(gem(50, 104, 62), gem(142, 104, 62), gem(96, 96, 88)), 'shard': shard, 'core': core,
}
for _e in ELEMENTS:
    for _n in ('gem_small', 'gem_medium', 'gem_large', 'shard'): ALL[_n + '_' + _e] = lambda e=_e, n=_n: of(e, ALL[n]())
    ALL['book_' + _e] = lambda e=_e: of(e, load('book'))
# Painted since T-261: art-src/items/into_app.py makes these out of bought sheets, with the crown, the badges and the signs from here. What is drawn for them above is no longer written, it only served as the plan for the painter.
PAINTED = {n for n in ALL if n.startswith(('gem_', 'shard', 'stone_', 'seed_'))} | {'hymn', 'gear_brass', 'ribbon', 'rope', 'nails', 'acorn', 'powder', 'ingots', 'core'}
if __name__ == '__main__':
    mine = {n: make for n, make in ALL.items() if n not in PAINTED}
    for name, make in mine.items(): make().save(P + name + '.png', optimize=True)
    print(len(mine), 'signs')
