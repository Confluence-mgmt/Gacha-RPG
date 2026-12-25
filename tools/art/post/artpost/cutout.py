"""Step 6, first half: takes the figure off the screen.

Pictures inside this package are float32 arrays of height x width x 4: blue, green, red (0 to 255, not multiplied) and alpha (0 to 1).

The method is published, nothing here is our own idea:
- Matte: the Second Vlahos Form, alpha = 1 - a1 * (B - a2 * (a5 * max(r, g) + (1 - a5) * min(r, g))), with a5 = 1 and a1 from the
  screen's own colour. Smith and Blinn, "Blue Screen Matting", SIGGRAPH 1996, https://www.alvyray.com/Papers/CG/blusig96.pdf
- Colour: the same paper's Co = Cf - (1 - alpha) * Ck: the screen's share is subtracted, so half clear parts stay half clear.
- Spill: the screen's channel is limited to the average of the other two, as in ffmpeg's despill filter with mix 0.5.
The paper also shows the limit: one screen cannot tell a green coat from a see-through one. So a still with green in it is
refused, and the way out is the usual one, a screen of another colour.
"""
import functools

import cv2
import numpy as np

from .settings import SETTINGS, InputError

CUT = SETTINGS["cut"]
SCREENS = ("green", "blue", "magenta")


def excess(bgr, screen):
    """How much more of the screen's colour a pixel has than a neutral thing could have."""
    b, g, r = bgr[..., 0], bgr[..., 1], bgr[..., 2]
    if screen == "green": return g - np.maximum(b, r)
    if screen == "blue": return b - np.maximum(g, r)
    return np.minimum(b, r) - g


def despill(bgr, screen, average):
    """average: limit to the mean of the other two channels, for mixed pixels. Else to the larger one, which keeps yellow yellow."""
    b, g, r = bgr[..., 0], bgr[..., 1], bgr[..., 2]
    limit = (lambda p, q: (p + q) / 2) if average else np.maximum
    if screen == "green": g = np.minimum(g, limit(b, r))
    elif screen == "blue": b = np.minimum(b, limit(g, r))
    else:
        spill = np.maximum(np.minimum(b, r) - g, 0)
        b, r = b - spill, r - spill
    return np.stack([b, g, r], axis=-1)


def screen_of(bgr, screen="green"):
    """The colour of the screen and how uneven it is, from a ring along the border. Measured in every frame: it drifts."""
    m = max(4, min(bgr.shape[:2]) // 40)
    ring = np.concatenate([p[..., :3].reshape(-1, 3) for p in (bgr[:m], bgr[-m:], bgr[:, :m], bgr[:, -m:])]).astype(np.float32)
    key = np.median(ring, axis=0)
    if excess(key, screen) < CUT["min_screen"]:
        raise InputError(f"the background is not {screen} (its colour is red {key[2]:.0f}, green {key[1]:.0f}, blue {key[0]:.0f})")
    return key, float(np.percentile(np.abs(ring - key).max(axis=1), 85))


@functools.lru_cache(maxsize=4)
def _slopes(h, w):
    """For each pixel 1, u, v, uu, uv, vv. The same for all frames of a clip, so it is worked out once."""
    u, v = np.meshgrid(np.arange(w, dtype=np.float32) / w - .5, np.arange(h, dtype=np.float32) / h - .5)
    return np.stack([np.ones_like(u), u, v, u * u, u * v, v * v], axis=2)


def plate(raw, key):
    """The empty screen behind the figure: a gentle slope of light, fitted to the pixels that show it (a "clean plate")."""
    h, w = raw.shape[:2]
    y, x = np.mgrid[0:h:8, 0:w:8]
    some = raw[y, x]
    seen = np.abs(some - key).max(axis=2) < 30
    if seen.sum() < 50: return np.broadcast_to(key, raw.shape)
    t = _slopes(h, w)
    fit = np.linalg.lstsq(t[y[seen], x[seen]], some[seen], rcond=None)[0]
    return t @ fit.astype(np.float32)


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
    return np.where(cv2.dilate(keep[labels].astype(np.uint8), np.ones((3, 3), np.uint8)) > 0, alpha, 0).astype(np.float32)


def core_of(alpha, calm, see_through):
    """The sure inside of the figure, as in a trimap (sure figure, sure screen, and an unknown rim between them): away from
    the rim and hardly tinted. Real colours such as teal are a little greener than grey, and they are not glass."""
    tint = CUT["core_tint"] if not see_through else CUT["own_tint"]
    sure = ((calm < tint) & (alpha > 0)).astype(np.uint8)
    # Thin things have no inside. From a wide part, the inside starts a few pixels in.
    return cv2.distanceTransform(sure, cv2.DIST_L2, 5) > CUT["rim_px"]


def matte(img, screen="green", see_through=False):
    """The picture, the empty screen behind it, how much of each pixel is figure, and the sure inside."""
    raw = img[..., :3].astype(np.float32)
    back = plate(raw, screen_of(img, screen)[0])
    part = excess(raw, screen) / np.maximum(excess(back, screen), CUT["min_screen"] / 2)
    alpha = np.clip(1 - part, 0, 1)
    # Grain in the plain screen and in solid parts goes. Whether a place is plain is asked of a softened copy, so that
    # a thin strand keeps its own sharp values.
    calm = 1 - cv2.GaussianBlur(part, (5, 5), 0)
    alpha[calm < CUT["clear_below"]] = 0
    solid = CUT["solid_above"]
    alpha = np.where(alpha > solid - .2, np.minimum(1, solid - .2 + (alpha - solid + .2) * (1.2 - solid) / .2), alpha)
    tint = excess(cv2.GaussianBlur(raw, (3, 3), 0), screen)
    core = core_of(alpha, tint, see_through)
    alpha[core] = 1
    alpha = drop_specks(alpha)
    return raw, back, alpha, core & (alpha > 0)


def rim_width(alpha):
    """How far it is from the outline to the empty screen, at the middle half of all outline pixels. A haze makes it wide,
    a blade that is blurred by its speed does not."""
    solid = (alpha > .5).astype(np.uint8)
    line = (solid > 0) & (cv2.erode(solid, np.ones((3, 3), np.uint8)) == 0)
    far = cv2.distanceTransform((alpha > .08).astype(np.uint8), cv2.DIST_L2, 5)
    if not line.any(): return 0.0
    low, high = np.percentile(far[line], [25, 75])
    return float(far[line & (far >= low) & (far <= high)].mean())


def has_own_alpha(img): return img.shape[2] == 4 and img[..., 3].min() < 250


def known_colors(raw, back, alpha, colors, core):
    """The formula above takes every colour for a neutral one, so a red hair in front of green comes out too solid and too
    brown. When the character's colours are known, a mixed pixel can be solved for each of them: how much of colour F over
    screen K gives this C, and how well. The best one wins (Smith and Blinn: with a known colour there is a solution; choosing
    it from samples: He et al., "A Global Sampling Method for Alpha Matting", CVPR 2011). Gives alpha and colour."""
    spot = (alpha > 0) & (cv2.dilate((alpha < .5).astype(np.uint8), np.ones((3, 3), np.uint8)) > 0) | (alpha > 0) & (alpha < 1)
    # Not in wide half clear parts (a veil, a blurred blade): their colour need not be in the palette.
    spot &= cv2.dilate(cv2.morphologyEx(((alpha > 0) & (alpha < 1)).astype(np.uint8), cv2.MORPH_OPEN, np.ones((7, 7), np.uint8)), np.ones((3, 3), np.uint8)) == 0
    spot &= ~core
    if not spot.any(): return alpha, np.zeros((*alpha.shape, 3), np.float32), spot
    c, key, was = raw[spot], np.median(back[spot], axis=0), alpha[spot]
    c = c - back[spot]
    way = colors - key
    a = np.clip(c @ way.T / np.maximum((way * way).sum(axis=1), 1), 0, 1)
    miss = np.sqrt(np.maximum((c * c).sum(axis=1)[:, None] - 2 * a * (c @ way.T) + a * a * (way * way).sum(axis=1), 0))
    best = (miss + 12 * np.abs(a - was[:, None])).argmin(axis=1)
    row = np.arange(len(best))
    good = miss[row, best] < CUT["known_color_miss"]
    alpha, color, sure = alpha.copy(), np.zeros((*alpha.shape, 3), np.float32), np.zeros(alpha.shape, bool)
    alpha[spot] = np.where(good, a[row, best], was)
    color[spot] = colors[best]; sure[spot] = good
    return alpha, color, sure


def far_from(bgr, colors):
    """How far each colour is from the nearest one of the palette."""
    # One row for each colour of the palette: the smallest along the short side is found four times faster than along rows.
    off = (colors * colors).sum(axis=1)[:, None] - 2 * colors @ bgr.T
    return np.sqrt(np.maximum((bgr * bgr).sum(axis=1) + off.min(axis=0), 0))


def limit_tint(bgr, screen):
    """Takes off only the tint that no costume may have (own_tint)."""
    tint = excess(bgr, screen)
    share = np.maximum(tint - CUT["own_tint"], 0) / np.maximum(tint, 1)
    return bgr + (despill(bgr, screen, False) - bgr) * share[..., None]


def clean_core(raw, screen, colors):
    """The inside keeps its colour. The approved still (colors is None) loses only what no costume may have. In a clip there
    can be screen light on it: of the colour as it is and the colour without the tint, the one that is nearer to a colour of
    the approved still is right. In doubt the colour stays."""
    if colors is None: return limit_tint(raw, screen)
    strip = despill(raw, screen, False)
    out, tinted = raw.copy(), excess(raw, screen) > 2
    if tinted.any():
        soft = cv2.GaussianBlur(raw, (5, 5), 0)[tinted]
        out[tinted] = np.where((far_from(despill(soft, screen, False), colors) + CUT["spill_doubt"] < far_from(soft, colors))[:, None], strip[tinted], raw[tinted])
    return out


def cut_out(img, screen="green", colors=None, see_through=False):
    """One picture without its screen. colors: the palette of the approved still, once it is known."""
    if has_own_alpha(img):
        out = img.astype(np.float32); out[..., 3] /= 255
        return out
    raw, back, full, core = matte(img, screen, see_through)
    # The slow part only looks at the figure and a little around it.
    rows, cols = np.where(full.any(axis=1))[0], np.where(full.any(axis=0))[0]
    part = np.s_[max(0, rows[0] - 4):rows[-1] + 5, max(0, cols[0] - 4):cols[-1] + 5]
    raw, back, alpha, core = raw[part], back[part], full[part], core[part]
    if colors is not None: alpha, own, sure = known_colors(raw, back, alpha, colors, core)
    a = np.maximum(alpha, 0.1)[..., None]
    color = np.clip((raw - (1 - a) * back) / a, 0, 255)
    mixed = cv2.dilate((alpha < 1).astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
    if colors is None: color = np.where(mixed[..., None], despill(color, screen, True), despill(color, screen, False))
    else:  # On the rim the average limit would turn teal blue and lime orange. The character's own colours decide.
        ways = np.stack([despill(color, screen, True), despill(color, screen, False), limit_tint(color, screen)])
        flat = ways[:, mixed]
        which = np.stack([far_from(w, colors) + k for k, w in enumerate(flat)]).argmin(axis=0)
        color = ways[1]
        color[mixed] = flat[which, np.arange(flat.shape[1])]
    # Dividing by a tiny alpha blows up the grain, so an almost clear pixel takes the colour beside it.
    beside, far = nearest_colors(color, alpha > 0.4)
    out = np.zeros((*img.shape[:2], 4), np.float32)
    color = np.where(((alpha <= 0.4) & (far <= 2))[..., None], beside, color)
    if colors is not None: color = np.where(sure[..., None], own, color)
    color = np.where(core[..., None], clean_core(raw, screen, colors), color)
    out[part] = np.dstack([color, alpha])
    return out


def refuse_screen_color(master, screen, see_through):
    """The approved still may not wear the screen's colour: such parts would turn into holes or glass."""
    if has_own_alpha(master):
        bgr, inside = master[..., :3].astype(np.float32), master[..., 3] > 200
        wrong = inside & (excess(bgr, screen) > CUT["own_tint"])
    else:
        raw, back, alpha, _ = matte(master, screen, True)
        inside = alpha > 0.5
        tint = excess(cv2.GaussianBlur(raw, (3, 3), 0), screen)
        # Greener than a costume may be, or not at all clear but plainly another shade than the screen.
        shade = np.abs(raw - back).max(axis=2) > 24
        shade |= (np.abs(cv2.blur(raw, (5, 5)) - back).max(axis=2) > 10) & (cv2.dilate((alpha > 0).astype(np.uint8), np.ones((13, 13), np.uint8)) == 0)
        wrong = (tint > CUT["own_tint"]) & (alpha > 0) | (alpha == 0) & shade
    size = max(5, int(0.02 * inside.any(axis=1).sum()) | 1)  # An ordinary soft rim is thinner than this.
    wide = cv2.morphologyEx(wrong.astype(np.uint8), cv2.MORPH_OPEN, np.ones((size, size), np.uint8))
    if wide.sum() > 0.0015 * inside.sum() and not see_through:
        raise InputError(f"the approved still holds colours too near its {screen} screen, or see-through parts. Draw it on another "
                         f"screen ({', '.join(s for s in SCREENS if s != screen)}, 'screen' in unit.json), or say 'see_through': true if it is glass or thin cloth")


def refuse_changed_colors(master, cut):
    """The approved still before and after cutting: its solid inside must be the same, or every check against it is worthless."""
    if has_own_alpha(master): return
    deep = cv2.erode((cut[..., 3] > .5).astype(np.uint8), np.ones((11, 11), np.uint8)) > 0
    veil = cv2.morphologyEx(((cut[..., 3] > .2) & (cut[..., 3] < .98)).astype(np.uint8), cv2.MORPH_OPEN, np.ones((7, 7), np.uint8)) > 0
    deep &= ~cv2.dilate(veil.astype(np.uint8), np.ones((9, 9), np.uint8)).astype(bool)
    lab = lambda c: cv2.cvtColor((c[deep][:, :3].astype(np.float32) / 255).reshape(-1, 1, 3), cv2.COLOR_BGR2Lab)
    if not deep.any(): return
    off = np.linalg.norm(lab(master[..., :3]) - lab(cut), axis=2).ravel()
    share = float(((off > CUT["changed_color"]) | (cut[..., 3][deep] < .98)).mean())
    if share > CUT["changed_share"]:
        raise InputError(f"cutting out changes {share:.0%} of the inside of the approved still. Try another screen ({', '.join(SCREENS)})")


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
