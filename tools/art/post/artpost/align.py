"""Step 6, second half: finds the feet and the head, and works out how far to move each frame.

Feet are followed one by one with OpenCV's template matching (TM_CCOEFF_NORMED, docs.opencv.org tutorial "Template Matching"):
the foot of the approved still is looked for near the place where it was in the frame before. So a blade that dips below the
soles is not taken for a foot.
"""
import cv2
import numpy as np

from .settings import SETTINGS, InputError

ALIGN = SETTINGS["align"]
BACK = np.float32([200, 0, 200])  # Behind the figure while matching: far from skin, leather and steel.


def _edge(alpha, side, count):
    """Where the figure ends on one side, to a part of a pixel: in every row (or column) the place where alpha passes
    one half, then the mean of the outermost few. side is top, bottom, left or right."""
    a = alpha if side in ("top", "bottom") else alpha.T
    if side in ("bottom", "right"): a = a[::-1]
    a = np.vstack([np.zeros((1, a.shape[1]), a.dtype), a])
    cols = np.where((a > 0.5).any(axis=0))[0]
    if not len(cols): raise InputError("a frame holds no solid figure")
    row = (a[:, cols] > 0.5).argmax(axis=0)
    now, before = a[row, cols].astype(float), a[row - 1, cols].astype(float)
    place = np.sort(row - (now - 0.5) / (now - before) - 0.5)[:count].mean()
    return float(len(a) - 1 - place if side in ("bottom", "right") else place)


def body_of(alpha, figure):
    """The figure without thin things such as blades and strands."""
    solid = (alpha > 0.5).astype(np.uint8)
    size = max(3, int(figure * 0.055) | 1)
    thick = cv2.morphologyEx(solid, cv2.MORPH_OPEN, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (size, size)))
    if not thick.any(): raise InputError("a frame holds only thin lines, no figure")
    return np.where(cv2.dilate(thick, np.ones((3, 3), np.uint8)) > 0, alpha, 0)


def measure(pic, figure):
    """Head and ground of one frame. bottom, top, left, right, middle, chest: all in pixels, with parts."""
    alpha = pic[..., 3]
    body = body_of(alpha, figure)
    bottom, top = _edge(body, "bottom", max(6, int(figure * 0.05))), _edge(alpha, "top", 4)
    strip = body[max(0, int(bottom - figure * 0.04)):int(np.ceil(bottom))]
    left, right = _edge(strip, "left", 4), _edge(strip, "right", 4)
    tall = bottom - top
    chest = body[max(0, int(top + .3 * tall)):int(top + .6 * tall) + 1].sum(axis=0) + 1e-6
    return dict(bottom=bottom, top=top, left=left, right=right, middle=(left + right) / 2,
                chest=float(np.average(np.arange(len(chest)) + .5, weights=chest)))


def _flat(pic): return (pic[..., :3] * pic[..., 3:] + BACK * (1 - pic[..., 3:])).astype(np.float32)


def find_feet(master, figure):
    """One or two feet of the approved still: x, y of the patch's corner, and the patch."""
    body = body_of(master[..., 3], figure)
    ground = _edge(body, "bottom", max(6, int(figure * 0.05)))
    low = (body[int(ground - figure * 0.045):int(np.ceil(ground))] > 0.5).any(axis=0).astype(int)
    ends = np.flatnonzero(np.diff(np.concatenate([[0], low, [0]])))
    runs = sorted(((b - a, a, b) for a, b in zip(ends[::2], ends[1::2]) if b - a >= figure * 0.03), reverse=True)[:2]
    if not runs: runs = [(ends[-1] - ends[0], ends[0], ends[-1])]
    feet, flat = [], _flat(master)
    for _, a, b in sorted(runs, key=lambda r: r[1]):
        x0, x1 = max(0, a - 5), min(master.shape[1], b + 5)
        y0, y1 = int(ground - figure * 0.1), min(master.shape[0], int(ground) + 7)
        feet.append((int(x0), y0, flat[y0:y1, x0:x1]))
    return feet


def _best(area, patch, reach=None, taken=()):
    """The place that fits best, how well, and the row and column of fits around it."""
    fit = cv2.matchTemplate(area, patch, cv2.TM_CCOEFF_NORMED)
    for x, y in taken:  # Here stands another foot, which may look the same, also in part.
        h, w = (n * 2 // 3 for n in patch.shape[:2])
        fit[max(0, y - h):max(0, y + h + 1), max(0, x - w):max(0, x + w + 1)] = -1
    if reach:  # Of two places that fit alike, the nearer one: the other foot often looks the same.
        y, x = np.mgrid[-reach:reach + 1, -reach:reach + 1]
        r, c = np.unravel_index((fit - 0.15 * np.hypot(x, y) / reach).argmax(), fit.shape)
    else: r, c = np.unravel_index(fit.argmax(), fit.shape)
    return float(fit[r, c]), r + _peak(fit[:, c], r), c + _peak(fit[r], c)


def follow(pics, feet, guess, figure):
    """For each foot and each frame how far it is from its place in the approved still, as x and y, near the place of the
    frame before or else anywhere in the picture. NaN when it is nowhere. Second result: whether something covers a
    foot that is not found, so that it may still stand there."""
    out, covered = np.full((len(feet), len(pics), 2), np.nan), np.zeros((len(feet), len(pics)), bool)
    flats = [_flat(p) for p in pics]
    for f, (x0, y0, patch) in enumerate(feet):
        last, (h, w) = np.array(guess, float), patch.shape[:2]
        solid = np.abs(patch - BACK).max(axis=2) > 60
        for i, flat in enumerate(flats):
            reach = int(figure * (0.12 if i == 0 else 0.08))
            pad = reach + max(h, w)
            area = cv2.copyMakeBorder(flat, pad, pad, pad, pad, cv2.BORDER_CONSTANT, value=BACK.tolist())
            left, top = (int(np.clip(round(v), -w, n)) + pad for v, n in ((x0 + last[0], flat.shape[1]), (y0 + last[1], flat.shape[0])))
            good, r, c = _best(area[top - reach:top + h + reach, left - reach:left + w + reach], patch, reach)
            r, c = r + top - reach, c + left - reach
            if good < ALIGN["foot_match"]:
                others = [(round(x + last[0]) + pad, round(y + last[1]) + pad) for k, (x, y, _) in enumerate(feet) if k != f]
                good, r, c = _best(area, patch, taken=others)
            if good >= ALIGN["foot_match"]:
                out[f, i] = last = np.array([c - pad - x0, r - pad - y0])
                continue
            here = cv2.copyMakeBorder(pics[i][..., 3], pad, pad, pad, pad, cv2.BORDER_CONSTANT, value=0)[top:top + h, left:left + w]
            covered[f, i] = (here[solid] > .5).mean() >= ALIGN["foot_covered"]
    return out, covered


def jump(pics, figure):
    """How far the whole body moves at once between two frames without changing its shape. A step or a swing changes it."""
    worst, bodies = 0.0, [body_of(p[..., 3], figure) > 0.5 for p in pics]
    for a, b in zip(bodies, bodies[1:]):
        middle = [np.array([m.mean() for m in np.nonzero(s)]) for s in (a, b)]
        y, x = np.round(middle[1] - middle[0])
        if max(abs(x), abs(y)) <= ALIGN["jump_share"] * figure: continue
        moved = cv2.warpAffine(a.astype(np.uint8), np.float32([[1, 0, x], [0, 1, y]]), a.shape[::-1]) > 0
        same = lambda s: (s & b).sum() / max(1, (s | b).sum())
        if same(moved) > .7 and same(moved) > same(a) + .2: worst = max(worst, float(np.hypot(x, y)))
    return worst


def _peak(line, i):
    """The top of a parabola through the best place and its two neighbours, as a part of a pixel."""
    if not 0 < i < len(line) - 1: return 0.0
    a, b, c = (float(v) for v in line[i - 1:i + 2])
    return float(np.clip((a - c) / (2 * (a - 2 * b + c)), -.5, .5)) if a - 2 * b + c < 0 else 0.0


def smooth_path(values, times):
    """The slow drift in a row of measurements: a curve that real steps and jumps do not pull along. times: the frames of
    the clip they come from. After retiming these are not evenly spaced, and the camera drifts in the clip's time."""
    v = np.asarray(values, float)
    t = np.interp(times, (times[0], times[-1]), (-1, 1))
    if len(v) < 4: return np.full(len(v), np.median(v))
    weight, fit = np.ones(len(v)), v
    for _ in range(20):
        fit = np.polyval(np.polyfit(t, v, 2, w=weight), t)
        off = np.abs(v - fit)
        weight = 1 / np.maximum(off, 0.3)
    return fit


def snapped(values, times, limit):
    """What to undo: the slow drift, plus small slips. A big jump is left in, because hiding it would hide a broken clip."""
    v, path = np.asarray(values, float), smooth_path(values, times)
    off = np.abs(v - path)
    return np.where((off > ALIGN["snap_from_px"]) & (off <= limit), v, path), path


def _whole(track):
    """A foot that is hidden for a frame or two was between its last and its next place."""
    t, seen = np.arange(len(track)), ~np.isnan(track[:, 0])
    if not seen.any(): return np.zeros_like(track)
    return np.stack([np.interp(t, t[seen], track[seen, k]) for k in (0, 1)], axis=1)


def plan(pics, marks, times, feet, guess, master, mode, pivot, figure):
    """The move for each frame, the foot that carries the figure, and the drift that was found. The first picture is the
    clip's own first frame, which only starts the search for the feet. times: the numbers of the clip's frames, each once.

    both: both feet hold still, and both are checked.
    planted: the foot that holds still best carries the figure, the other one may step.
    leap: like planted, but only the first and last frame stand on the ground.
    stride: walking on the spot. The chest is the anchor across, the lower foot is the anchor below.
    fall: the first frame is the anchor across, the lowest point of the body is the anchor below.
    """
    span, slip = lambda p: float(p.max() - p.min()), ALIGN["snap_to_px"] * figure / 260  # The same slip is twice as big on a boss.
    if mode in ("stride", "fall"):
        col = lambda name: np.array([m[name] for m in marks])
        down, path = snapped(col("bottom"), times, np.inf if mode == "fall" else slip)
        if mode == "stride": across, goal = smooth_path(col("chest"), times), pivot[0] + master["chest"] - master["middle"]
        else: across, goal = np.full(len(marks), col("middle")[0]), pivot[0]
        return dict(shifts=[(goal - x, pivot[1] - y) for x, y in zip(across, down)], foot=None, pan=max(span(across), span(path)))
    tracks = follow(pics, feet, guess, figure)[0][:, 1:]
    whole = np.stack([_whole(t) for t in tracks])
    lost = np.isnan(tracks[..., 0]).mean(axis=1)
    loose = [max(np.abs(w[:, k] - smooth_path(w[:, k], times)).max() for k in (0, 1)) + 10 * share for w, share in zip(whole, lost)]
    foot = int(np.argmin(loose))
    way = whole.mean(axis=0) if mode == "both" else whole[foot]
    if mode == "leap": undo = path = np.stack([np.interp(times, (times[0], times[-1]), (w[0], w[-1])) for w in way.T], axis=1)
    else: undo, path = (np.stack(p, axis=1) for p in zip(snapped(way[:, 0], times, slip), snapped(way[:, 1], times, slip)))
    return dict(shifts=[(-x, -y) for x, y in undo], foot=foot, pan=max(span(path[:, 0]), span(path[:, 1])))


def drift(pics, marks, feet, plan_, mode, pivot, figure):
    """How far the feet still are from their place in the finished frames, at worst. A foot that cannot be found counts as
    99, unless something covers it, the body still stands on the ground, and it is seen again in most frames."""
    ground = np.array([abs(m["bottom"] - pivot[1]) for m in marks])  # marks: measured in the same finished frames.
    if mode in ("stride", "fall"): return float(ground.max())
    tracks, covered = follow(pics, feet, (0, 0), figure)
    if mode != "both": tracks, covered = tracks[[plan_["foot"]]], covered[[plan_["foot"]]]
    if mode == "leap": tracks, covered, ground = tracks[:, [0, -1]], covered[:, [0, -1]], ground[[0, -1]]
    lost = np.isnan(tracks[..., 0])
    excused = covered & (ground < SETTINGS["limits"]["feet_px"] + 1)[None]
    if (lost & ~excused).any() or lost.mean(axis=1).max() > ALIGN["foot_lost_share"]: return 99.0
    return float(np.nanmax(np.abs(tracks)))
