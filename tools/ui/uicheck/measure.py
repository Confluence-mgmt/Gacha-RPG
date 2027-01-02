"""Contrast of text as it is in the picture. The method of our parked style guide (T-025, measure.js), for two pictures:
one as the player sees it, one of the same moment without letters. So nobody has to guess what is letter and what is ground."""
import re

import numpy as np
from PIL import Image, ImageChops, ImageFilter

OFF = 36        # how far a color may be from the one expected, 0 to 255, before it counts as another color

NEAR = 6        # the same for the flat color of a box. The two closest tokens, Night and Enamel, are 20 apart
ROOM = 4        # pixels beside a line in which its outline is looked for


def open_rgb(path):
    with Image.open(path) as im: return im.convert("RGB")


STEPS = np.arange(256) / 255
LINEAR = np.where(STEPS <= .04045, STEPS / 12.92, ((STEPS + .055) / 1.055) ** 2.4)


def luminance(c):
    """WCAG 2.2, relative luminance"""
    c = LINEAR[np.clip(np.rint(c), 0, 255).astype(np.uint8)]
    return c[..., 0] * .2126 + c[..., 1] * .7152 + c[..., 2] * .0722


def contrast(a, b):
    x, y = luminance(a), luminance(b)
    return (np.maximum(x, y) + .05) / (np.minimum(x, y) + .05)


# over the three colors of each pixel. NumPy's own sum and max are several times slower on so short an axis
def dot(a, b): return np.einsum("ijk,ijk->ij", a, b)
def largest(a): a = np.abs(a); return np.maximum(np.maximum(a[..., 0], a[..., 1]), a[..., 2])


def grow(mask, n):
    return np.asarray(Image.fromarray(mask.astype(np.uint8) * 255).filter(ImageFilter.MaxFilter(2 * n + 1))) > 0


def changed_outside(pic, bare, boxes):
    """How many pixels differ between the two pictures although no listed text is near, and the frame around them. boxes in pixels."""
    r, g, b = ImageChops.difference(pic, bare).split()
    d = ImageChops.lighter(ImageChops.lighter(r, g), b).point([0] * 17 + [255] * 239)
    for x0, y0, x1, y1 in boxes:
        x0, y0, x1, y1 = max(0, int(x0)), max(0, int(y0)), min(d.width, int(x1)), min(d.height, int(y1))
        if x1 > x0 and y1 > y0: d.paste(0, (x0, y0, x1, y1))
    at = d.getbbox()        # mostly there is none, and nothing to count
    return d.histogram()[255] if at else 0, at


class Line:
    """The pixels of one line of text, or of a part of it"""
    FIELDS = ("p", "b", "known", "a", "rest", "way", "changed", "fits", "other", "flat", "ink")

    def __init__(self, pic, bare, box, color):
        x0, y0 = max(0, int(box[0])), max(0, int(box[1]))
        x1, y1 = min(pic.width, int(np.ceil(box[0] + box[2]))), min(pic.height, int(np.ceil(box[1] + box[3])))
        self.p = np.zeros((0, 0, 3))
        if x1 - x0 < 1 or y1 - y0 < 1: return
        self.p, self.b = (np.asarray(im.crop((x0, y0, x1, y1)), dtype=np.float32) for im in (pic, bare))
        # picture = ground + strength * (text color - ground). rest = what this cannot explain, such as an outline
        way = self.way = np.asarray(color, dtype=np.float32) - self.b
        length = dot(way, way)
        self.known = length >= 40 ** 2
        step = self.p - self.b
        near = dot(step, way) / np.maximum(length, 1); left = step - near[..., None] * way; off = np.sqrt(dot(left, left))
        self.a = np.where(self.known, near, 0)
        self.rest = np.where(self.known, off, np.sqrt(dot(step, step)))
        diff = largest(step)
        self.changed = diff >= 6
        self.fits = self.known & self.changed & (self.rest <= OFF) & (self.a > .04) & (self.a <= 1.15)
        self.other = (diff >= 24) & (~self.known | (self.rest > OFF) | (self.a < -.08) | (self.a > 1.15))
        # surely letter: at least half its color. In a color that is the ground's own nobody can tell, so all that changed may be letter
        self.ink = self.changed & ((length < 36) | (near >= .5) & (off <= OFF))
        # inside a letter or an outline, not on its edge: the same color to the right or below
        self.flat = np.zeros_like(self.changed)
        for axis in (0, 1):
            step = largest(np.diff(self.p, axis=axis)) <= 6
            self.flat |= np.pad(step, ((0, 1), (0, 0)) if axis == 0 else ((0, 0), (0, 1)))
        self.flat &= self.known & (diff >= 24)

    def part(self, x0, y0, x1, y1):
        c = object.__new__(Line)
        for f in self.FIELDS: setattr(c, f, getattr(self, f)[max(0, y0):y1, max(0, x0):x1])
        return c


class Row(Line):
    """A line of text, and a bit more on every side: a lone "I" fills its box, its outline is only outside"""
    def __init__(self, pic, bare, box, color, room):
        x0, y0 = max(0, int(box[0])), max(0, int(box[1]))
        x1, y1 = min(pic.width, int(np.ceil(box[0] + box[2]))), min(pic.height, int(np.ceil(box[1] + box[3])))
        left, top = max(0, x0 - room), max(0, y0 - room); self.room = room
        self.wide = Line(pic, bare, (left, top, x1 + room - left, y1 + room - top), color)
        self.at = x0 - left, y0 - top, x1 - left, y1 - top
        if x1 <= x0 or y1 <= y0: self.p = np.zeros((0, 0, 3)); return
        self.__dict__.update(self.wide.part(*self.at).__dict__)

    def cells(self, size):
        """In pieces about one letter wide, so that one bad spot is not lost in a long line. With each the same piece with its room"""
        w = self.p.shape[1]; n = max(1, int(w // size)); x, y0, _, y1 = self.at; m = self.room
        for i in range(n):
            a, b = x + w * i // n, x + w * (i + 1) // n
            c = self.wide.part(a, y0, b, y1); c.wide = self.wide.part(a - m, y0 - m, b + m, y1 + m)
            left = a - max(0, a - m); c.inner = left, left + b - a
            yield c


def strength(a):
    """How much of the text color is left. The strongest pixels: the edge of a letter is always a mix"""
    s = float(np.percentile(a, 97))
    return 1.0 if s > .93 else s


def wide_gaps(words):
    """How wide the gaps are that the words themselves ask for, in letters: "HP        3 200", or a tab. The widest first"""
    gaps = re.findall(r"[^\S\n]{3,}|\t", words)
    return sorted((99 if "\t" in g else int(np.ceil(.35 * len(g))) for g in gaps), reverse=True)


def leave_gaps(row, words):
    """The pieces of a line, without those in which there is nothing to read. Only between letters, and only
    as many as the words ask for"""
    # the outline of the letters beside a gap may reach into it, and the last pixels of a letter
    empty = [c.ink.sum() <= .01 * c.ink.size for c in row]
    runs, i = [], 0
    while i < len(row):
        j = i
        while j < len(row) and empty[j]: j += 1
        if j > i and i > 0 and j < len(row): runs.append((j - i, i, j))
        i = max(j, i + 1)
    skip = set()
    for (n, i, j), allowed in zip(sorted(runs, reverse=True), wide_gaps(words)):
        if n <= allowed: skip |= set(range(i, j))
    return [c for i, c in enumerate(row) if i not in skip]


def ink(pic, bare, line, others, size, color, slack):
    """Where the letters of a line really are, (left, top, right, bottom), and how much more an outline may add. None: nothing to see.
    line: (left, top, right, bottom). others: the same of every other line, and its size. All in pixels. What lies in another line is not ours, and its outline is not either:
    a badge with a light word has an outline as dark as the letters beside it."""
    far = size * .6 + 8
    x0, y0 = max(0, int(line[0] - far)), max(0, int(line[1] - far))
    c = Line(pic, bare, (x0, y0, line[2] + far - x0, line[3] + far - y0), color)
    if not c.p.size: return None
    h, w = c.changed.shape
    def part(r, d):
        a = [int(np.floor(r[0] - d)) - x0, int(np.floor(r[1] - d)) - y0, int(np.ceil(r[2] + d)) - x0, int(np.ceil(r[3] + d)) - y0]
        return slice(max(0, a[1]), max(0, a[3])), slice(max(0, a[0]), max(0, a[2]))
    ours = np.ones((h, w), dtype=bool)
    for o, its in others: ours[part(o, slack + .2 * its)] = False
    ours[part(line, slack)] = True
    fits, near = c.fits & ours, part(line, 0)
    strong = fits & (c.a >= .5 * (strength(c.a[fits]) if fits.sum() >= 5 else 1))       # weaker is a glow, or the edge of a letter
    outlined = (c.other & ours).sum() > .08 * max(1, (c.changed & ours).sum())
    if outlined:        # that of the next line is not ours
        for o, its in others: ours[part(o, slack + .2 * max(size, its))] = False
        ours[part(line, slack)] = True
        if (~c.known[near]).mean() > .02: strong |= c.other      # on its own color only the outline shows
        strong &= ours
    ys, xs = np.where(strong.any(axis=1))[0], np.where(strong.any(axis=0))[0]
    if not len(ys): return None
    return (x0 + int(xs[0]), y0 + int(ys[0]), x0 + int(xs[-1]) + 1, y0 + int(ys[-1]) + 1), (.2 * size if outlined else 0)


def text_contrast(pic, bare, lines, size, color, words):
    """The weakest place of a text: (contrast, None), or (None, what is wrong) if the letters are not there or not in this color.
    lines and size in pixels."""
    rows = [r for r in (Row(pic, bare, line, color, ROOM) for line in lines) if r.p.size]
    if not rows: return None, "hidden"
    flat = sum(int(r.flat.sum()) for r in rows)
    if flat >= 20 and sum(int((r.flat & r.fits).sum()) for r in rows) < .05 * flat: return None, "color"
    # the same on a ground that is almost the color of the outline: something is there, and nothing at all of it is letter
    there = sum(int((r.changed & r.known).sum()) for r in rows)
    if there >= 20 and sum(int((r.known & r.ink).sum()) for r in rows) < .01 * there and sum(int(r.fits.sum()) for r in rows) <= .2 * there: return None, "color"
    fits = np.concatenate([r.a[r.fits] for r in rows])
    plain = strength(fits) if len(fits) >= 4 else 1.0
    worst = 99.0
    for c in (c for r in rows for c in leave_gaps(list(r.cells(size)), words)):
        s = strength(c.a[c.fits]) if c.fits.sum() >= 30 else plain
        fill = c.b + s * c.way
        # the letters as they are, on every spot of the ground here. The weakest quarter counts, a speck does not
        r = float(np.percentile(contrast(fill, c.b), 25))
        if not c.changed.any() and r >= 1.5: return None, "hidden"
        if c.wide.other.sum() > .08 * max(1, c.wide.changed.sum()): r = max(r, beside(c.wide, s, c.inner))
        worst = min(worst, r)
    return worst, None


def beside(c, s, inner):
    """Text with an outline: the letter against what really lies next to it. inner: where the piece begins and ends without its room"""
    fill = c.b + s * c.way
    far = lambda a: np.sqrt(((c.p - a) ** 2).sum(axis=2))
    # a letter almost in the color of its ground: what is nearer to the ground is ground. In the very same color nobody can tell
    core = np.where(c.known, (c.rest <= OFF) & (c.a >= .8 * s) & (c.a <= 1.15), (far(fill) <= OFF) & ((far(fill) < far(c.b)) | (np.abs(c.way).max(axis=2) < 6)))
    if not core.any(): return 1.0
    tone = np.median(c.p[core], axis=0)
    part = c.known & (c.rest <= OFF) & (c.a > .08) & (c.a <= 1.15)      # half covered edge of a letter
    # every spot on the rim of a letter needs a color that stands out within 2 pixels. One in five may lie badly: the small hole of an "a"
    rim = core & grow(~core, 1); rim[:, :inner[0]] = rim[:, inner[1]:] = False         # beyond that the picture is cut
    if not rim.any(): rim = core
    best = np.pad(np.where(part | core, 1, contrast(c.p, tone)), 2, constant_values=1)
    for axis in (0, 1): best = np.lib.stride_tricks.sliding_window_view(best, 5, axis).max(axis=-1)
    return float(np.percentile(best[rim], 20))


def tones(pixels, least):
    """The colors that fill at least this share of the pixels, the most frequent one first"""
    if not len(pixels): return []
    v, n = np.unique(pixels @ np.array([65536, 256, 1]), return_counts=True)
    return [np.array([c >> 16, c >> 8 & 255, c & 255]) for n, c in sorted(zip(n.tolist(), v.tolist()), reverse=True)[:8] if n >= least * len(pixels)]


def alike(pixels, tone, off): return np.abs(pixels - tone).max(axis=1) <= off


def surface(bare, box, over, behind, color, others, near, soft=()):
    """What is wrong with the color of a box, or None. bare: the picture without letters. box, over: (left, top, right, bottom)
    in pixels, over: what is drawn on the box later. behind: colors that may show through it. color: the one the file names, None: painted.
    others: every other color token, so that a wrong one is not taken for a see-through right one.
    near: how far a pixel may be from the color. soft: those of over that may be a light or a shadow, and cover what is under them only a little."""
    x0, y0, x1, y1 = max(0, int(np.ceil(box[0]))), max(0, int(np.ceil(box[1]))), min(bare.width, int(box[2])), min(bare.height, int(box[3]))
    if x1 - x0 < 3 or y1 - y0 < 3: return None
    w, h = x1 - x0, y1 - y0; less = max(1, (w * h / 10000) ** .5); nx, ny = max(3, int(w / less)), max(3, int(h / less))      # 10,000 pixels say enough
    free = np.ones((y1 - y0, x1 - x0), dtype=bool)
    def cover(boxes):
        for o in boxes: free[max(0, int(o[1]) - y0):max(0, int(np.ceil(o[3])) - y0), max(0, int(o[0]) - x0):max(0, int(np.ceil(o[2])) - x0)] = False
    cover([o for o in over if o not in soft]); firm = free.mean(); cover(soft)
    whole = bare.crop((x0, y0, x1, y1)); at = np.ix_(((np.arange(ny) + .5) * h / ny).astype(int), ((np.arange(nx) + .5) * w / nx).astype(int))       # the pixels NEAREST takes
    free_at = free[at]; p = np.asarray(whole.resize((nx, ny), Image.Resampling.NEAREST), dtype=np.int64)[free_at]
    if len(p) < max(1, .02 * nx * ny): return None                   # as good as all of it lies under other things
    # A light or a shadow leaves only a hair of the rim of a plate, and that is one color on every plate. Only what lies under such a one is let go: a board full of rows is measured between them
    if color is None and free.mean() < .125 <= firm: return None
    # the ground: what lies around the box shows at round corners, beside an icon and through a glass
    a, b, c, d = max(0, x0 - 4), max(0, y0 - 4), min(bare.width, x1 + 4), min(bare.height, y1 + 4)
    ring = [np.asarray(bare.crop(r), dtype=np.int64) for r in ((a, b, c, y0 - 1), (a, y1 + 1, c, d), (a, y0, x0 - 1, y1), (x1 + 1, y0, c, y1)) if r[2] > r[0] and r[3] > r[1]]
    behind = [np.array(c) for c in behind] + (tones(np.concatenate([r.reshape(-1, 3) for r in ring]), .1) if ring else [])
    own = p[~np.any([alike(p, g, near if near > NEAR else 2) for g in behind], axis=0)] if behind else p
    if color is None:
        if len(own) < .005 * len(p): own = p                         # nothing was drawn
        main = tones(own, 0)[0]
        flat = alike(own, main, 2).mean() >= .9
        if not flat:       # a flat plate with a border of any width: one tone in the middle, and two in all
            y, x = np.nonzero(free_at); middle = p[(np.abs((x + .5) / nx - .5) < .3) & (np.abs((y + .5) / ny - .5) < .3)]
            if len(middle) >= 20:
                main = tones(middle, 0)[0]; rest = own[~alike(own, main, 2)]; second = tones(rest, 0)[:1]
                flat = (alike(middle, main, 1).mean() >= .97 and sum(int((~alike(rest, c, 2)).sum()) for c in second) <= .05 * len(own))
        return f"is painted, but it is one flat color, {name_of(main)}. Then it names that color" if flat else None
    color = np.array(color)
    main = tones(own, 0)[0] if len(own) else color
    glass = lambda c: not any(alike(c[None], o, 2)[0] for o in others) and any(is_between(c, g, color) for g in behind)
    if alike(own, main, 2).sum() > .5 * len(p) and not alike(main[None], color, near)[0] and not glass(main): return f"is {name_of(main)} in the picture, not {name_of(color)}"
    if any(glass(c) for c in tones(own, .1)) or alike(p, color, near).mean() >= .02: return None
    if alike(np.asarray(whole, dtype=np.int64)[free], color, near).mean() < .005: return f"names its color, but {name_of(color)} is not in the picture"


def name_of(c): return "#%02X%02X%02X" % tuple(int(v) for v in c)


def is_between(c, ground, color):
    """Is c the color, at least a quarter of it, laid over the ground?"""
    way = (color - ground).astype(float); long = (way ** 2).sum()
    if long < 1: return False
    a = ((c - ground) * way).sum() / long
    return .25 <= a <= 1 and np.abs(ground + a * way - c).max() <= 3
