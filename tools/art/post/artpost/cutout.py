"""Step 6, first half: takes the figure off the green.

Pictures inside this package are float32 arrays of height x width x 4: blue, green, red (0 to 255, not multiplied) and alpha (0 to 1).
The matte is the usual green-difference one: how much greener than red and blue a pixel is, against the screen's own colour.
"""
import cv2
import numpy as np

from .settings import SETTINGS, InputError

CUT = SETTINGS["cut"]


def greenness(bgr):
    return bgr[..., 1] - np.maximum(bgr[..., 0], bgr[..., 2])


def screen_of(bgr):
    """The colour of the screen and how uneven it is, from a ring along the border. Measured in every frame: it drifts."""
    m = max(4, min(bgr.shape[:2]) // 40)
    ring = np.concatenate([p.reshape(-1, 3) for p in (bgr[:m], bgr[-m:], bgr[:, :m], bgr[:, -m:])]).astype(np.float32)
    key = np.median(ring, axis=0)
    if greenness(key) < CUT["min_screen_green"]:
        raise InputError(f"the background is not green (its colour is red {key[2]:.0f}, green {key[1]:.0f}, blue {key[0]:.0f})")
    return key, float(np.percentile(np.abs(ring - key).max(axis=1), 85))


def nearest_colors(bgr, good):
    """For each pixel the colour of the closest good pixel, and how far away that is."""
    if not good.any(): return bgr.copy(), np.full(good.shape, 1e6, np.float32)
    dist, labels = cv2.distanceTransformWithLabels((~good).astype(np.uint8), cv2.DIST_L2, 5, labelType=cv2.DIST_LABEL_PIXEL)
    table = np.zeros((labels.max() + 1, 3), np.float32)
    table[labels[good]] = bgr[good]
    return table[labels], dist


def drop_specks(alpha):
    """Noise leaves crumbs. Anything larger stays, so that the check for foreign objects sees it."""
    n, labels, stats, _ = cv2.connectedComponentsWithStats((alpha > 0.1).astype(np.uint8), connectivity=8)
    if n < 2: raise InputError("a frame holds no figure")
    areas = stats[1:, cv2.CC_STAT_AREA]
    keep = np.zeros(n, bool)
    keep[1:] = areas >= areas.max() * CUT["speck_share"]
    return np.where(keep[labels], alpha, 0).astype(np.float32)


def matte(img):
    """How much of each pixel is figure, before anything is filled or cleaned."""
    raw = img[..., :3].astype(np.float32)
    key, _ = screen_of(img[..., :3])
    part = 1 - greenness(cv2.GaussianBlur(raw, (3, 3), 0)) / greenness(key)
    alpha = np.clip((part - CUT["alpha_low"]) / (CUT["alpha_high"] - CUT["alpha_low"]), 0, 1)
    return raw, key, drop_specks(alpha)


def rim_width(alpha):
    """How many pixels wide the half clear rim is, on average. A haze around the figure makes it wide."""
    lines = cv2.findContours((alpha > .5).astype(np.uint8), cv2.RETR_LIST, cv2.CHAIN_APPROX_NONE)[0]
    return float(((alpha > .08) & (alpha < .92)).sum() / max(1.0, sum(cv2.arcLength(c, True) for c in lines)))


def cut_out(img, keeps_green=False):
    """One picture without its green. keeps_green: the character wears green, so only the rim is cleaned of spill."""
    if img.shape[2] == 4 and img[..., 3].min() < 250:
        out = img.astype(np.float32); out[..., 3] /= 255
        return out
    raw, key, full = matte(img)
    # The slow part only looks at the figure and a little around it.
    rows, cols = np.where(full.any(axis=1))[0], np.where(full.any(axis=0))[0]
    part = np.s_[max(0, rows[0] - 4):rows[-1] + 5, max(0, cols[0] - 4):cols[-1] + 5]
    raw, alpha = raw[part], full[part]
    # Green cloth inside the figure is not a hole: only a real opening reaches the colour of the screen.
    inside = alpha > 0.05
    n, labels, stats, _ = cv2.connectedComponentsWithStats((~inside).astype(np.uint8), connectivity=4)
    small = np.zeros(n, bool); small[1:] = stats[1:, cv2.CC_STAT_AREA] < inside.sum() * 0.0008
    inside |= small[labels]
    depth = cv2.distanceTransform(inside.astype(np.uint8), cv2.DIST_L2, 5)
    alpha[depth > CUT["solid_after_px"]] = 1
    # Take the screen's share out of mixed pixels, then the spill, then let the rim take its colour from just inside.
    a = np.maximum(alpha, 0.15)[..., None]
    color = np.clip((raw - (1 - a) * key) / a, 0, 255)
    near = depth <= max(4, CUT["spill_band"] * (rows[-1] - rows[0])) if keeps_green else np.ones(alpha.shape, bool)
    color[..., 1] = np.where(near, np.minimum(color[..., 1], np.maximum(color[..., 0], color[..., 2])), color[..., 1])
    core = (alpha > 0.95) & (depth >= 2.5)
    inner, far = nearest_colors(color, core)
    out = np.zeros((*img.shape[:2], 4), np.float32)
    out[part] = np.dstack([np.where((~core & (far <= 4))[..., None], inner, color), alpha])
    return out


def wears_green(master):
    """Does the approved still hold green of its own, well away from its rim?"""
    if master.shape[2] == 4 and master[..., 3].min() < 250:
        inside, bgr = master[..., 3] > 127, master[..., :3].astype(np.float32)
    else:
        bgr = master[..., :3].astype(np.float32)
        key, _ = screen_of(master[..., :3])
        inside = greenness(bgr) < 0.55 * greenness(key)
    deep = cv2.distanceTransform(inside.astype(np.uint8), cv2.DIST_L2, 5) > max(5, 0.02 * inside.any(axis=1).sum())
    return bool(deep.any() and (greenness(bgr)[deep] > 25).mean() > 0.01)


def resize(pic, scale):
    """Works on multiplied colours, so no dark or green seam appears."""
    h, w = pic.shape[:2]
    size = (max(1, round(w * scale)), max(1, round(h * scale)))
    pre = np.dstack([pic[..., :3] * pic[..., 3:], pic[..., 3]])
    return _divide(cv2.resize(pre, size, interpolation=cv2.INTER_AREA if scale < 1 else cv2.INTER_LINEAR))


def place(pic, shift, size):
    """Moves the picture by a part of a pixel if need be, onto a square canvas."""
    pre = np.dstack([pic[..., :3] * pic[..., 3:], pic[..., 3]])
    return _divide(cv2.warpAffine(pre, np.float32([[1, 0, shift[0]], [0, 1, shift[1]]]), (size, size), flags=cv2.INTER_CUBIC))


def _divide(pre):
    alpha = np.clip(pre[..., 3:], 0, 1)
    return np.dstack([np.where(alpha > 0.004, pre[..., :3] / np.maximum(alpha, 0.004), 0).clip(0, 255), alpha]).astype(np.float32)
