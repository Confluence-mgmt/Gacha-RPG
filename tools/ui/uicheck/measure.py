"""Contrast of text as it is in the picture. The method of our parked style guide (T-025, measure.js), for two pictures:
one as the player sees it, one of the same moment without letters. So nobody has to guess what is letter and what is ground."""
import numpy as np
from PIL import Image, ImageChops, ImageFilter

OFF = 36        # how far a color may be from the one expected, 0 to 255, before it counts as another color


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


def grow(mask, n):
    return np.asarray(Image.fromarray(mask.astype(np.uint8) * 255).filter(ImageFilter.MaxFilter(2 * n + 1))) > 0


def changed_outside(pic, bare, boxes):
    """How many pixels differ between the two pictures although no listed text is near, and the frame around them. boxes in pixels."""
    r, g, b = ImageChops.difference(pic, bare).split()
    d = ImageChops.lighter(ImageChops.lighter(r, g), b).point([0] * 17 + [255] * 239)
    for x0, y0, x1, y1 in boxes:
        x0, y0, x1, y1 = max(0, int(x0)), max(0, int(y0)), min(d.width, int(x1)), min(d.height, int(y1))
        if x1 > x0 and y1 > y0: d.paste(0, (x0, y0, x1, y1))
    return d.histogram()[255], d.getbbox()


class Line:
    """The pixels of one line of text, or of a part of it"""
    FIELDS = ("p", "b", "known", "a", "rest", "way", "changed", "fits", "other", "flat")

    def __init__(self, pic, bare, box, color):
        x0, y0 = max(0, int(box[0])), max(0, int(box[1]))
        x1, y1 = min(pic.width, int(np.ceil(box[0] + box[2]))), min(pic.height, int(np.ceil(box[1] + box[3])))
        self.p = np.zeros((0, 0, 3))
        if x1 - x0 < 1 or y1 - y0 < 1: return
        self.p, self.b = (np.asarray(im.crop((x0, y0, x1, y1)), dtype=np.float32) for im in (pic, bare))
        # picture = ground + strength * (text color - ground). rest = what this cannot explain, such as an outline
        way = self.way = np.asarray(color, dtype=np.float32) - self.b
        length = (way ** 2).sum(axis=2)
        self.known = length >= 40 ** 2
        self.a = np.where(self.known, ((self.p - self.b) * way).sum(axis=2) / np.maximum(length, 1), 0)
        self.rest = np.sqrt(((self.p - self.b - self.a[..., None] * way) ** 2).sum(axis=2))
        diff = np.abs(self.p - self.b).max(axis=2)
        self.changed = diff >= 6
        self.fits = self.known & self.changed & (self.rest <= OFF) & (self.a > .04) & (self.a <= 1.15)
        self.other = (diff >= 24) & (~self.known | (self.rest > OFF) | (self.a < -.08) | (self.a > 1.15))
        # inside a letter or an outline, not on its edge: the same color to the right or below
        self.flat = np.zeros_like(self.changed)
        for axis in (0, 1):
            step = np.abs(np.diff(self.p, axis=axis)).max(axis=2) <= 6
            self.flat |= np.pad(step, ((0, 1), (0, 0)) if axis == 0 else ((0, 0), (0, 1)))
        self.flat &= self.known & (diff >= 24)

    def cells(self, size):
        """In pieces about one letter wide, so that one bad spot is not lost in a long line"""
        w = self.p.shape[1]; n = max(1, int(w // size))
        for i in range(n):
            c = object.__new__(Line)
            for f in self.FIELDS: setattr(c, f, getattr(self, f)[:, w * i // n:w * (i + 1) // n])
            yield c


def strength(a):
    """How much of the text color is left. The strongest pixels: the edge of a letter is always a mix"""
    s = float(np.percentile(a, 97))
    return 1.0 if s > .93 else s


def text_contrast(pic, bare, lines, size, color):
    """The weakest place of a text: (contrast, None), or (None, what is wrong) if the letters are not there or not in this color.
    lines and size in pixels."""
    rows = [r for r in (Line(pic, bare, line, color) for line in lines) if r.p.size]
    if not rows: return None, "hidden"
    flat = sum(int(r.flat.sum()) for r in rows)
    if flat >= 20 and sum(int((r.flat & r.fits).sum()) for r in rows) < .05 * flat: return None, "color"
    fits = np.concatenate([r.a[r.fits] for r in rows])
    plain = strength(fits) if len(fits) >= 20 else 1.0
    worst = 99.0
    for c in (c for r in rows for c in r.cells(size)):
        s = strength(c.a[c.fits]) if c.fits.sum() >= 30 else plain
        fill = c.b + s * c.way
        # the letters as they are, on every spot of the ground here. The weakest quarter counts, a speck does not
        r = float(np.percentile(contrast(fill, c.b), 25))
        if not c.changed.any() and r >= 1.5: return None, "hidden"
        if c.other.sum() > .08 * max(1, c.changed.sum()): r = max(r, beside(c, s, fill))
        worst = min(worst, r)
    return worst, None


def beside(c, s, fill):
    """Text with an outline: the letter against what really lies next to it"""
    core = np.where(c.known, (c.rest <= OFF) & (c.a >= .8 * s) & (c.a <= 1.15), np.sqrt(((c.p - fill) ** 2).sum(axis=2)) <= OFF)
    if not core.any(): return 1.0
    tone = np.median(c.p[core], axis=0)
    part = c.known & (c.rest <= OFF) & (c.a > .08) & (c.a <= 1.15)      # half covered edge of a letter
    best, before = 1.0, grow(core, 1)
    for n in (2, 3):
        now = grow(core, n); ring = now & ~before & ~part; before = now
        if ring.any(): best = max(best, float(np.percentile(contrast(c.p[ring], tone), 25)))
    return best
