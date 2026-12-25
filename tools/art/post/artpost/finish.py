"""Step 8: one palette for the whole unit, an even outline, and noise that stays in its place, so that nothing shimmers."""
import cv2
import numpy as np

from .cutout import nearest_colors
from .settings import SETTINGS

FINISH = SETTINGS["finish"]
THICK = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (7, 7))


def to_lab(bgr):
    """0 to 255 colours in, Lab out, in any shape that ends in 3."""
    flat = np.asarray(bgr, np.float32).reshape(-1, 1, 3) / 255
    return cv2.cvtColor(flat, cv2.COLOR_BGR2Lab).reshape(np.shape(bgr))


def palette_of(master, colors=None):
    """The colours of the approved still. Small things such as eyes count for more than their size."""
    # Thin cloth counts too: half clear, but wider than any soft rim.
    veil = cv2.morphologyEx(((master[..., 3] > .2) & (master[..., 3] <= .98)).astype(np.uint8), cv2.MORPH_OPEN, np.ones((7, 7), np.uint8)) > 0
    px = master[(master[..., 3] > 0.98) | veil][:, :3]
    bins, which, count = np.unique((px / 8).astype(np.int32), axis=0, return_inverse=True, return_counts=True)
    means = np.stack([np.bincount(which.ravel(), weights=px[:, k]) for k in range(3)], axis=1) / count[:, None]
    count, bins = count[count > 1], means[count > 1]
    data = np.repeat(to_lab(bins), np.ceil(np.sqrt(count)).astype(int), axis=0).astype(np.float32)
    k = min(colors or FINISH["colors"], len(bins))
    cv2.setRNGSeed(27)
    _, _, lab = cv2.kmeans(data, k, None, (cv2.TERM_CRITERIA_EPS + cv2.TERM_CRITERIA_MAX_ITER, 40, 0.1), 3, cv2.KMEANS_PP_CENTERS)
    lab = lab[np.lexsort(lab.T)]
    bgr = np.round(cv2.cvtColor(lab.reshape(-1, 1, 3), cv2.COLOR_Lab2BGR).reshape(-1, 3) * 255).clip(0, 255)
    return bgr.astype(np.float32)


def nearest(lab, palette_lab):
    """Index of the closest palette colour, and the distance to it."""
    a, b = lab.reshape(-1, 3).astype(np.float32), palette_lab.reshape(-1, 3).astype(np.float32)
    d = (a * a).sum(axis=1)[:, None] + (b * b).sum(axis=1)[None] - 2 * a @ b.T
    best = d.argmin(axis=1)
    return best, np.sqrt(np.maximum(d[np.arange(len(a)), best], 0))


def fixed_noise(size):
    """One tile of fine noise, the same for every frame of every unit."""
    tile = np.random.RandomState(27).rand(64, 64).astype(np.float32)
    tile = tile - cv2.blur(tile, (3, 3), borderType=cv2.BORDER_REFLECT)
    tile /= np.abs(tile).max()
    return np.tile(tile, (size // 64 + 1, size // 64 + 1))[:size, :size]


def hold(pics, loops, afresh=()):
    """A pixel keeps its value until it has really changed. This takes out the noise of video between frames.
    afresh: places in pics where a pose begins that stands still. It is taken as it is, because the slow steps before it are
    too small to count and would leave pieces of older pictures in it.
    Next to a line inside the figure more is allowed, because there a hundredth of a pixel of movement already shows."""
    box, around = np.ones((3, 3), np.uint8), np.ones((11, 11), np.uint8)

    def look(p):
        return cv2.GaussianBlur(np.dstack([p[..., :3] * p[..., 3:], p[..., 3] * 255]), (3, 3), 0)
    def spread(p): return cv2.dilate(p, box) - cv2.erode(p, box)
    soft = [look(p) for p in pics]
    held, held_soft, out = pics[0], soft[0], []
    for _ in range(2 if loops else 1):  # A loop goes round once first, so that its start also follows from its end.
        out = []
        for i, (now, now_soft) in enumerate(zip(pics, soft)):
            if i in afresh: held, held_soft = now, now_soft; out.append(held); continue
            # A line gives room only where both pictures have it. Otherwise the trace of a blade that has gone would stay.
            off = np.abs(now_soft - held_soft) - FINISH["hold_slope"] * np.minimum(spread(held_soft), spread(now_soft))
            new = (cv2.max(cv2.max(off[..., 0], off[..., 1]), off[..., 2]) > FINISH["hold_color"]) | (off[..., 3] > FINISH["hold_alpha"] * 255)
            new = (new | ((now_soft[..., 3] < 3) & (held_soft[..., 3] > 20))).astype(np.uint8)
            new &= (cv2.boxFilter(new, -1, (3, 3), normalize=False) >= 4).astype(np.uint8)  # A pixel or two alone is noise.
            # What moves takes its surroundings along: a rim that is half old and half new would look torn.
            new = cv2.dilate(new, around)[..., None] > 0
            held, held_soft = np.where(new, now, held), np.where(new, now_soft, held_soft)
            out.append(held)
    return out


def finish(pics, palette, loops, afresh=()):
    """loops: the last frame leads back to the first. afresh: see hold."""
    size = pics[0].shape[0]
    # Only the part of the canvas that is used, with room for the bleed. The noise stays tied to the canvas.
    used = np.max([p[..., 3] for p in pics], axis=0) > 0
    rows, cols = np.where(used.any(axis=1))[0], np.where(used.any(axis=0))[0]
    part = np.s_[max(0, rows[0] - 8):rows[-1] + 9, max(0, cols[0] - 8):cols[-1] + 9]
    noise = fixed_noise(size)[part][..., None] * np.float32([FINISH["noise"], 0, 0])
    lab, dark = to_lab(palette), palette[palette.sum(axis=1).argmin()]
    out = []
    for pic in hold([p[part] for p in pics], loops, afresh):
        alpha = np.clip((pic[..., 3] - 0.06) / 0.88, 0, 1)
        color = pic[..., :3]
        depth = cv2.distanceTransform((alpha > 0.5).astype(np.uint8), cv2.DIST_L2, 5)
        # Only thick, solid parts get the line. On a strand of hair or a blurred blade it would paint over everything.
        firm = cv2.dilate(cv2.morphologyEx((alpha > 0.95).astype(np.uint8), cv2.MORPH_OPEN, THICK), np.ones((5, 5), np.uint8))
        line = np.clip(FINISH["outline_px"] + 0.5 - depth, 0, 1) * FINISH["outline_strength"] * firm
        color = color + (dark - color) * line[..., None]
        shown = alpha > 0
        best, _ = nearest((to_lab(color) + noise)[shown], lab)
        flat = np.zeros_like(color); flat[shown] = palette[best]
        # Colour under the clear pixels next to the figure: a renderer that blends neighbours would otherwise pull in black.
        near, far = nearest_colors(flat, alpha > 0.5)
        flat = np.where((~shown & (far <= FINISH["bleed_px"]))[..., None], near, flat)
        done = np.zeros((size, size, 4), np.uint8)
        done[part] = np.dstack([flat, np.round(alpha * 255)])
        out.append(done)
    return out
