"""Faults of Maren's bought drawings, mended in the pixels. The bought pictures stay as they are; no color comes in that the drawing or her still does not have.
  run.sh mend_u02.py folder_of_grid out_folder     <folder>/<name>.png or <folder>/<name>/<name>.png, 256 x 256, from split.py and tools/art/post grid
Each entry names what is wrong and touches only its box.
Her first sheet had another head than her still: a plain hood, and in `float` another woman. HEAD lays the head of `command`, a good sheet of hers, over it:
the same pixels, moved by whole ones. So the folder has to hold `command` too. The scarf tabs on her chest come from her still."""
import sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

LINE, SOLE, SHINE, SKIN, LASH = (36, 30, 36), (42, 37, 58), (80, 70, 94), (255, 207, 168), (96, 40, 36)
HAIR, HAIRSHADE = (164, 132, 222), (120, 88, 168)
CAPE, SHADE, DEEP, GOLD, WOOD, DARKWOOD = (96, 58, 144), (80, 48, 121), (65, 39, 99), (223, 176, 98), (106, 78, 60), (72, 50, 46)

# colors of her still, for what a drawing has too little of
STILL_CAPE, STILL_SHADE, STILL_DEEP, STILL_GOLD, STILL_BRASS, LINING, LININGSHADE, STILL_SHINE = STILL = ((96, 58, 144), (80, 48, 121), (65, 39, 99), (225, 178, 101), (161, 108, 53), (128, 145, 204), (95, 108, 160), (80, 70, 94))


class Drawing:
    def __init__(self, a):
        self.a = a.copy(); seen = np.unique(a[a[..., 3] > 0][:, :3], axis=0).astype(int)
        self.near = lambda c: (*seen[np.abs(seen - c).sum(1).argmin()], 255)
    def dot(self, color, x, y, x1=None, y1=None):
        """x to x1 and y to y1, both ends too. color None: empty."""
        self.a[y:(y1 or y) + 1, x:(x1 or x) + 1] = self.near(color) if color else 0
    def clear_right(self, rows):
        """{(from row, to row): first empty column}"""
        for (y, y1), x in rows.items(): self.a[y:y1 + 1, x:] = 0


def float_(d):
    d.clear_right({(118, 135): 158, (136, 138): 159, (139, 141): 160, (142, 144): 161})  # hair like a horn on the hood
    d.dot(None, 135, 212, 145, 226)  # a leg like a stake: a round boot, toes down
    for y, y1, x, x1 in ((212, 214, 134, 142), (215, 217, 134, 141), (218, 219, 134, 140), (220, 220, 135, 139)):
        d.dot(SOLE, x, y, x1, y1); d.dot(LINE, x, y, x, y1); d.dot(LINE, x1, y, x1, y1)
    d.dot(LINE, 136, 221, 138, 221); d.dot(SHINE, 136, 216, 137, 217)
    d.dot(SKIN, 121, 141, 134, 143)  # a black bar for an eye: two closed lids
    for color, x, y in ((LASH, 128, 141), (LINE, 129, 142), (LINE, 130, 143), (LINE, 131, 143), (LINE, 132, 143), (LINE, 133, 142), (LASH, 134, 141), (LINE, 122, 142), (LINE, 123, 142), (LASH, 124, 141)): d.dot(color, x, y)


def thrust(d):
    d.clear_right({(148, 149): 163, (150, 152): 164, (153, 155): 165, (156, 158): 166, (159, 160): 167})  # hair like a horn
    d.dot(DEEP, 142, 180, 148, 185)  # the staff ended in her shoulder: it passes behind it and comes out behind the cape
    for y, x in ((180, 144), (181, 143), (182, 143), (183, 142), (184, 142), (185, 141)): d.dot(LINE, x, y); d.dot(SHADE, x + 1, y, x + 2, y)
    d.dot(GOLD, 149, 180)
    free = d.a[180:186, 180:197, 3] == 0; end = np.zeros((6, 17, 4), 'u1'); end[:] = d.near(LINE); end[1:3, :-1] = d.near(WOOD); end[3:5, :-1] = d.near(DARKWOOD)
    d.a[180:186, 180:197][free] = end[free]


def hip(d):
    edge = {**{y: 114 for y in range(180, 185)}, **{y: 113 for y in range(185, 194)}, 194: 112, 195: 111, 196: 111, 197: 110, 198: 110, 199: 109, 200: 109}  # a window with a gold frame in the cape: one closed front
    for y in range(179, 201):
        x = edge.get(y, 115); d.dot(CAPE, 104, y, x - 1, y)
        if y > 179: d.dot(GOLD, x, y); d.dot(LINE, x + 1, y)
    for y in range(184, 200): d.dot(SHADE, 109 - (y - 184) // 5, y); d.dot(DEEP, 110 - (y - 184) // 5, y)
    a = d.a; box = a[189:194, 130:142]; r, g, b = (box[..., i].astype(int) for i in range(3)); box[(box[..., 3] > 0) & (r > 130) & (g < 200) & (b < 110)] = d.near(SHADE)  # a loose patch of gold over her right hand: the sleeve goes on


def lying(d):
    d.dot(None, 90, 200, 103, 233)  # two legs like a box: two boots on their heels, toes up
    for x0, top, shine in ((97, 207, False), (92, 210, True)):  # the far one first
        for y in range(top, 233):
            k = y - top; x, x1 = x0 + (2 if k == 0 else 1 if k < 3 else 0) + (1 if y == 232 else 0), min(103, x0 + (5 if k == 0 else 7 if k < 7 else 12))
            d.dot(SOLE, x, y, x1, y); d.dot(LINE, x, y)
            if k < 9 and x1 < 103: d.dot(LINE, x1, y)
            if k == 0 or y == 232: d.dot(LINE, x, y, x1, y)
        if shine: d.dot(SHINE, x0 + 2, top + 2, x0 + 3, top + 4)
    d.dot(SHINE, 104, 221, 104, 230)
    d.dot(SKIN, 161, 198, 165, 206)  # a black bar for an eye: a closed lid
    for color, x, y, y1 in ((LASH, 162, 199, 199), (LINE, 163, 200, 204), (LASH, 162, 205, 205)): d.dot(color, x, y, x, y1)


def calm(d):
    """From behind the seller drew a plain purple block. The pattern of her still on the rim of the hood and on the hem, folds, and the lining where the cape turns over."""
    a = d.a; r, g, b = (a[..., i].astype(int) for i in range(3)); al = a[..., 3] > 0; cloth = al & (b > r + 20) & (r > g + 20)
    d.dot(HAIR, 118, 144, 121, 157); d.dot(HAIRSHADE, 120, 144, 121, 157); d.dot(LINE, 122, 144, 122, 157)  # a sliver of cheek in a black frame beside the hood: hair
    y, x = np.mgrid[:256, :256]
    # the hood: a ball of cloth that hangs into a point at the nape, its rim to the left where she looks
    hood = cloth & (y > 122) & (y < 164) & (x > 122); hood = ndimage.binary_opening(hood, np.ones((3, 3))); deep = ndimage.distance_transform_edt(np.pad(hood, 1))[1:-1, 1:-1]
    def paint(m, c): a[m] = (*c, 255)
    round_ = ((x - 136) / 21) ** 2 + ((y - 138) / 21) ** 2
    paint(hood, STILL_CAPE); paint(hood & (round_ > .92), STILL_SHADE); paint(hood & ((x > 153) | (y > 157)), STILL_DEEP)
    for x0, x1, bow in ((133, 137, 5), (142, 142, 7), (150, 147, 6)):  # seams from the crown to the nape
        for k in range(30):
            t = k / 29; yy = 131 + round(28 * t); xx = round(x0 + (x1 - x0) * t + bow * np.sin(np.pi * t))
            if hood[yy, xx]: a[yy, xx] = (*(STILL_DEEP if .15 < t < .95 else STILL_SHADE), 255)
            if .3 < t < .9 and hood[yy, xx - 1]: a[yy, xx - 1] = (*STILL_SHADE, 255)
    rim = hood & (x < 143 - (y - 125) * .35)
    paint(rim & (deep > 1) & (deep <= 2), STILL_GOLD); paint(rim & (deep > 3) & (deep <= 4) & ((x + y) % 3 > 0), STILL_BRASS); paint(rim & (deep > 4) & (deep <= 5.2) & ((x + 2 * y) % 7 == 0), STILL_GOLD)
    # the cape: folds that widen to the hem, the lining turned over at both sides, gold along every edge
    for y0 in range(172, 223):
        row = np.flatnonzero(cloth[y0] & (x[y0] > 111) & (x[y0] < 167) & (np.abs(x[y0] - 138) < 14 + (y0 - 172) * .33))
        if len(row) < 8: continue
        l, w = row[0], row[-1] - row[0]; t = (y0 - 172) / 50
        if y0 < 182: continue
        a[y0, row] = (*STILL_CAPE, 255)
        for at, wide in ((.20, 3), (.37, 2), (.55, 4), (.74, 3)):
            m = round(l + w * (at + (at - .5) * .12 * t)); n = 1 + round(wide * t)
            a[y0, m:m + n] = (*STILL_DEEP, 255); a[y0, m + n:m + n + 1 + round(t)] = (*STILL_SHADE, 255)
        turn = max(0, round((y0 - 192) / 4.5))
        for side in (0, 1):
            edge = l if side == 0 else l + w; way = 1 if side == 0 else -1
            for k in range(turn): a[y0, edge + way * k] = (*(LINING if k < turn - 2 else LININGSHADE), 255)
            a[y0, edge + way * turn] = (*STILL_GOLD, 255)
            if turn: a[y0, edge + way * (turn + 1)] = (*STILL_DEEP, 255)
    for x0 in range(105, 172):
        col = np.flatnonzero(cloth[205:224, x0])
        if not len(col): continue
        low = 205 + int(col[-1]); lined = tuple(a[low, x0, :3]) in (LINING, LININGSHADE)
        if lined: continue
        a[low, x0] = (*STILL_GOLD, 255)
        if x0 % 3: a[low - 2, x0] = (*STILL_BRASS, 255)
        if x0 % 6 == 1: a[low - 3, x0] = (*STILL_GOLD, 255); a[low - 4, x0] = (*STILL_BRASS, 255)
    for x0, y0, x1, y1 in ((114, 224, 116, 226), (133, 224, 135, 226)):  # light on the boots
        a[y0:y1, x0:x1][a[y0:y1, x0:x1, 3] > 0] = (*STILL_SHINE, 255)


# Her head out of `command`: all of it down to the hem of the hood, below that only the strands of hair
HEAD, STRANDS = (126, 170, 90, 147), (170, 180, 93, 124)  # first row, row after the last, first column, column after the last
# Where it goes in the drawings of the first sheet (columns, rows), the row where the hood that stood there ends, and the columns it took
HEADS = {'raise': ((18, 2), 171, (109, 166)), 'hip': ((-5, 5), 174, (84, 142)), 'thrust': ((23, 5), 174, (113, 169)), 'float': ((16, -11), 158, (110, 165))}


def hair(a):
    r, g, b = (a[..., i].astype(int) for i in range(3)); return (a[..., 3] > 0) & (r > 110) & (b > 125) & (b - g > 45) & (r - g > 15) & (b - r > 10)


def head_of(a):
    """The head alone, on 256 x 256."""
    m = np.zeros((256, 256), bool); y, y1, x, x1 = HEAD; m[y:y1, x:x1] = a[y:y1, x:x1, 3] > 0
    y, y1, x, x1 = STRANDS; m[y:y1, x:x1] = hair(a)[y:y1, x:x1]
    bits, n = ndimage.label(m, np.ones((3, 3))); return np.where((bits == 1 + np.argmax(np.bincount(bits.ravel())[1:]))[..., None], a, 0).astype('u1')


def head(name, a, command):
    (dx, dy), end, (x0, x1) = HEADS[name]; out = a.copy(); y, x = np.mgrid[:256, :256]; column = (x >= x0) & (x < x1)
    bits, _ = ndimage.label((a[..., 3] > 0) & column & (y <= end) & ~body_beside(name, x, y), np.ones((3, 3)))  # what stood there, not the staff and not an arm beside it
    out[bits == bits[end - 25, (x0 + x1) // 2]] = 0
    old = hair(out) & column & (y > end) & (y < end + 12); far, (v, u) = ndimage.distance_transform_edt(old | (out[..., 3] == 0) | (out[..., :3].astype(int).sum(-1) < 130), return_indices=True); out[old] = out[v, u][old]  # strands that hung over her clothes: the cloth goes on
    new = np.roll(head_of(command), (dy, dx), (0, 1)); return np.where(new[..., 3:] > 0, new, out)


def body_beside(name, x, y):
    """Shoulder, sleeve and hand that reach up beside the head."""
    if name == 'raise': return (x < 121) & (y > 156 + (x - 112) * 1.3) | (x < 112) & (y > 150)
    if name == 'float': return (x > 156) & (y > 149) & (y > 157 - (x - 157)) | (y > 156) & (x < 114)
    if name == 'thrust': return (x > 161) & (y > 166)
    return np.zeros_like(x, bool)


# The two scarf tabs with their clasps, in her still: first column, first row, last column, last row; and how far they move in a drawing that shows her chest
TABS = ((132, 167, 138, 187), (150, 167, 159, 187))
TABBED = {'raise': ((-5, 6), (-11, 6)), 'float': ((-6, -7), (-12, -7))}


def tabs(name, a, still):
    """Only the tab: its gold, its pale cloth and the line round it, none of the tunic behind."""
    out = a.copy(); r, g, b = (still[..., i].astype(int) for i in range(3)); y, x = np.mgrid[:256, :256]
    for (x0, y0, x1, y1), (dx, dy) in zip(TABS, TABBED[name]):
        m = (x >= x0) & (x <= x1) & (y >= y0) & (y <= y1) & (still[..., 3] > 0); cloth = m & ((r > b + 30) & (r > 140) | (b > 170) & (g > 110)); bits, _ = ndimage.label(cloth, np.ones((3, 3)))
        cloth = bits == 1 + np.argmax(np.bincount(bits.ravel())[1:]); m &= cloth | ndimage.binary_dilation(cloth) & (r + g + b < 130)
        new = np.roll(np.where(m[..., None], still, 0), (dy, dx), (0, 1)); out = np.where(new[..., 3:] > 0, new, out)
    return out.astype('u1')


MENDED = {'float': float_, 'thrust': thrust, 'hip': hip, 'lying': lying, 'calm': calm}
def mend(name, a, command, still):
    d = Drawing(a)
    if name in MENDED: MENDED[name](d)
    a = tabs(name, d.a, still) if name in TABBED else d.a
    return head(name, a, command) if name in HEADS else a


if __name__ == '__main__':
    home, out = map(Path, sys.argv[1:3]); out.mkdir(parents=True, exist_ok=True)
    found = {f.stem: f for f in sorted([*home.glob('*/*.png'), *home.glob('*.png')]) if (f.parent == home or f.parent.name == f.stem) and not f.stem.endswith('_big')}
    read = lambda f: np.array(Image.open(f).convert('RGBA')); still = read(Path(__file__).resolve().parents[2] / 'art-src/units/u02/still/pixels/pixels.png')
    if set(HEADS) & set(found) and 'command' not in found: sys.exit('command.png is missing: her head comes from it')
    for n, f in found.items(): Image.fromarray(mend(n, read(f), read(found['command']) if n in HEADS else None, still)).save(out / f.name); print(n, 'mended' if n in MENDED or n in HEADS else 'as it is')
