"""Step 6, second half: finds the feet and the head, and works out how far to move each frame."""
import cv2
import numpy as np

from .settings import SETTINGS

ALIGN = SETTINGS["align"]


def _edge(alpha, side, count):
    """Where the figure ends on one side, to a part of a pixel: in every row (or column) the place where alpha passes
    one half, then the mean of the outermost few. side is top, bottom, left or right."""
    a = alpha if side in ("top", "bottom") else alpha.T
    if side in ("bottom", "right"): a = a[::-1]
    a = np.vstack([np.zeros((1, a.shape[1]), a.dtype), a])
    cols = np.where((a > 0.5).any(axis=0))[0]
    if not len(cols): return np.nan
    row = (a[:, cols] > 0.5).argmax(axis=0)
    now, before = a[row, cols].astype(float), a[row - 1, cols].astype(float)
    place = np.sort(row - (now - 0.5) / (now - before) - 0.5)[:count].mean()
    return float(len(a) - 1 - place if side in ("bottom", "right") else place)


def body_of(alpha, figure):
    """The figure without thin things: a blade that dips below the feet is not a foot."""
    solid = (alpha > 0.5).astype(np.uint8)
    size = max(3, int(figure * 0.035) | 1)
    thick = cv2.morphologyEx(solid, cv2.MORPH_OPEN, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (size, size)))
    return np.where(cv2.dilate(thick, np.ones((3, 3), np.uint8)) > 0, alpha, 0) if thick.any() else alpha


def measure(pic, figure):
    """Feet and head of one frame. bottom, top, left, right, middle, chest: all in pixels, with parts."""
    alpha = pic[..., 3]
    body = body_of(alpha, figure)
    bottom, top = _edge(body, "bottom", max(6, int(figure * 0.05))), _edge(alpha, "top", 4)
    strip = body[max(0, int(bottom - figure * 0.04)):int(np.ceil(bottom))]
    left, right = _edge(strip, "left", 4), _edge(strip, "right", 4)
    tall = bottom - top
    chest = body[int(top + .3 * tall):int(top + .6 * tall) + 1].sum(axis=0) + 1e-6
    return dict(bottom=bottom, top=top, left=left, right=right, middle=(left + right) / 2,
                chest=float(np.average(np.arange(len(chest)) + .5, weights=chest)))


def smooth_path(values):
    """The slow drift in a row of measurements: a curve that real steps and jumps do not pull along."""
    v = np.asarray(values, float)
    t = np.linspace(-1, 1, len(v))
    if len(v) < 4: return np.full(len(v), np.median(v))
    weight, fit = np.ones(len(v)), v
    for _ in range(20):
        fit = np.polyval(np.polyfit(t, v, 2, w=weight), t)
        off = np.abs(v - fit)
        weight = 1 / np.maximum(off, 0.3)
    return fit


def snapped(values, limit=ALIGN["snap_to_px"]):
    """What to undo: the slow drift, plus small slips. A big jump is left in, because hiding it would hide a broken clip."""
    v, path = np.asarray(values, float), smooth_path(values)
    off = np.abs(v - path)
    return np.where((off > ALIGN["snap_from_px"]) & (off <= limit), v, path), path


def plan(marks, master, mode, pivot):
    """The move for each frame, where the feet should end up, and the drift that was found.

    planted: the foot that holds still best is the anchor, so the other one may step.
    stride: walking on the spot. The chest is the anchor across, the lower foot is the anchor below.
    leap: like planted, but only the first and last frame stand on the ground.
    fall: the first frame is the anchor across, the lowest point of the body is the anchor below.
    """
    col = lambda name: np.array([m[name] for m in marks])
    ground = col("bottom")
    if mode == "leap":
        down = path = np.linspace(ground[0], ground[-1], len(marks))
    else: down, path = snapped(ground, np.inf if mode == "fall" else ALIGN["snap_to_px"])
    if mode == "stride":
        name = "chest"; across = xpath = smooth_path(col(name))
    elif mode in ("fall", "leap"):
        name = "middle"
        across = xpath = np.full(len(marks), col(name)[0]) if mode == "fall" else np.linspace(col(name)[0], col(name)[-1], len(marks))
    else:
        loose = {n: np.abs(col(n) - smooth_path(col(n))).max() for n in ("middle", "left", "right")}
        name = min(loose, key=lambda n: loose[n] + (0 if n == "middle" else 0.5))
        across, xpath = snapped(col(name))
    goal = pivot[0] + master[name] - master["middle"]
    span = lambda p: float(p.max() - p.min())
    return dict(shifts=[(goal - x, pivot[1] - y) for x, y in zip(across, down)], anchor=name, goal=goal,
                pan=max(span(xpath), span(path)))


def drift(marks, plan_, mode, pivot):
    """How far the feet still are from their place, at worst."""
    rows = [marks[0], marks[-1]] if mode == "leap" else marks
    down = max(abs(m["bottom"] - pivot[1]) for m in rows)
    if mode == "stride": return down
    if mode == "fall": rows = marks[:1]
    return max(down, max(abs(m[plan_["anchor"]] - plan_["goal"]) for m in rows))
