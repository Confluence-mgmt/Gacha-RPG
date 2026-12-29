"""Small faults of Maren's bought drawings, mended in the pixels. The bought pictures stay as they are; no color comes in that the drawing does not have.
  run.sh mend_u02.py folder_of_grid out_folder     <folder>/<name>.png or <folder>/<name>/<name>.png, 256 x 256, from split.py and tools/art/post grid
Each entry names what is wrong and touches only its box."""
import sys
from pathlib import Path
import numpy as np
from PIL import Image

LINE, SOLE, SHINE, SKIN, LASH = (36, 30, 36), (42, 37, 58), (80, 70, 94), (255, 207, 168), (96, 40, 36)
HAIR, HAIRSHADE = (164, 132, 222), (120, 88, 168)
CAPE, SHADE, DEEP, GOLD, WOOD, DARKWOOD = (96, 58, 144), (80, 48, 121), (65, 39, 99), (223, 176, 98), (106, 78, 60), (72, 50, 46)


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
    for x in range(105, 172):  # the cape has its gold hem from behind too
        r, g, b = (d.a[205:224, x, i].astype(int) for i in range(3)); cloth = np.flatnonzero((d.a[205:224, x, 3] > 0) & (b > r + 20) & (r > g + 20))
        if len(cloth): d.dot(GOLD, x, 205 + int(cloth[-1]))
    d.dot(HAIR, 118, 144, 121, 157); d.dot(HAIRSHADE, 120, 144, 121, 157); d.dot(LINE, 122, 144, 122, 157)  # a sliver of cheek in a black frame beside the hood: hair


MENDED = {'float': float_, 'thrust': thrust, 'hip': hip, 'lying': lying, 'calm': calm}
def mend(name, a):
    d = Drawing(a)
    if name in MENDED: MENDED[name](d)
    return d.a


if __name__ == '__main__':
    home, out = map(Path, sys.argv[1:3]); out.mkdir(parents=True, exist_ok=True)
    for f in sorted([*home.glob('*/*.png'), *home.glob('*.png')]):
        if f.parent != home and f.parent.name != f.stem or f.stem.endswith('_big'): continue
        a = np.array(Image.open(f).convert('RGBA'))
        if a.shape == (256, 256, 4): Image.fromarray(mend(f.stem, a)).save(out / f.name); print(f.stem, 'mended' if f.stem in MENDED else 'as it is')
