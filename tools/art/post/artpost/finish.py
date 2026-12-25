"""Step 8: one palette for the whole unit, an even outline, and noise that stays in its place, so that nothing shimmers."""
import cv2
import numpy as np

from .cutout import nearest_colors
from .settings import SETTINGS

FINISH = SETTINGS["finish"]


def to_lab(bgr):
    """0 to 255 colours in, Lab out, in any shape that ends in 3."""
    flat = np.asarray(bgr, np.float32).reshape(-1, 1, 3) / 255
    return cv2.cvtColor(flat, cv2.COLOR_BGR2Lab).reshape(np.shape(bgr))


def palette_of(master, colors=None):
    """The colours of the approved still. Small things such as eyes count for more than their size."""
    px = master[master[..., 3] > 0.98][:, :3]
    bins, count = np.unique((px / 8).astype(np.int32), axis=0, return_counts=True)
    count, bins = count[count > 1], bins[count > 1]
    data = np.repeat(to_lab(bins * 8.0 + 4), np.ceil(np.sqrt(count)).astype(int), axis=0).astype(np.float32)
    k = min(colors or FINISH["colors"], len(bins))
    cv2.setRNGSeed(27)
    _, _, lab = cv2.kmeans(data, k, None, (cv2.TERM_CRITERIA_EPS + cv2.TERM_CRITERIA_MAX_ITER, 40, 0.1), 3, cv2.KMEANS_PP_CENTERS)
    lab = lab[np.lexsort(lab.T)]
    bgr = np.round(cv2.cvtColor(lab.reshape(-1, 1, 3), cv2.COLOR_Lab2BGR).reshape(-1, 3) * 255).clip(0, 255)
    return bgr.astype(np.float32)


def nearest(lab, palette_lab):
    """Index of the closest palette colour, and the distance to it."""
    best, dist = np.empty(len(lab), np.int32), np.empty(len(lab), np.float32)
    for i in range(0, len(lab), 20000):
        d = ((lab[i:i + 20000, None] - palette_lab[None]) ** 2).sum(axis=2)
        best[i:i + 20000] = d.argmin(axis=1); dist[i:i + 20000] = np.sqrt(d.min(axis=1))
    return best, dist


def fixed_noise(size):
    """One tile of fine noise, the same for every frame of every unit."""
    tile = np.random.RandomState(27).rand(64, 64).astype(np.float32)
    tile = tile - cv2.blur(tile, (3, 3), borderType=cv2.BORDER_REFLECT)
    tile /= np.abs(tile).max()
    return np.tile(tile, (size // 64 + 1, size // 64 + 1))[:size, :size]


def hold(pics, loops):
    """A pixel keeps its value until it has really changed. This takes out the noise of video between frames."""
    def step(now, held):
        pre = lambda p: np.dstack([p[..., :3] * p[..., 3:], p[..., 3] * 255])
        off = np.abs(cv2.GaussianBlur(pre(now), (3, 3), 0) - cv2.GaussianBlur(pre(held), (3, 3), 0))
        new = (off[..., :3].max(axis=2) > FINISH["hold_color"]) | (off[..., 3] > FINISH["hold_alpha"] * 255)
        return np.where(new[..., None], now, held)
    held, out = pics[0], []
    for _ in range(2 if loops else 1):  # A loop goes round once first, so that its start also follows from its end.
        out = []
        for p in pics:
            held = step(p, held); out.append(held)
    return out


def finish(pics, palette, loops):
    size = pics[0].shape[0]
    noise = fixed_noise(size)[..., None] * np.float32([FINISH["noise"], 0, 0])
    lab, dark = to_lab(palette), palette[palette.sum(axis=1).argmin()]
    out = []
    for pic in hold(pics, loops):
        alpha = np.clip((pic[..., 3] - 0.06) / 0.88, 0, 1)
        color = pic[..., :3]
        depth = cv2.distanceTransform((alpha > 0.5).astype(np.uint8), cv2.DIST_L2, 5)
        line = np.clip(FINISH["outline_px"] + 0.5 - depth, 0, 1) * FINISH["outline_strength"]
        color = color + (dark - color) * line[..., None]
        shown = alpha > 0
        best, _ = nearest((to_lab(color) + noise)[shown], lab)
        flat = np.zeros_like(color); flat[shown] = palette[best]
        # Colour under the clear pixels next to the figure: a renderer that blends neighbours would otherwise pull in black.
        near, far = nearest_colors(flat, alpha > 0.5)
        flat = np.where((~shown & (far <= FINISH["bleed_px"]))[..., None], near, flat)
        out.append(np.dstack([flat, np.round(alpha * 255)]).astype(np.uint8))
    return out
