"""The script half of 15.4. Each check says what it measured, what was allowed, and in plain words what is wrong."""
import cv2
import numpy as np

from .cutout import excess
from .finish import nearest, to_lab
from .settings import LIMITS


def result(name, value, limit, say, ok=None):
    ok = bool(value <= limit if ok is None else ok)
    return dict(check=name, ok=ok, value=round(float(value), 4), limit=limit, say="" if ok else say)


def worst_run(values, length=3):
    """The middle value of the worst few frames in a row: one bad guess does not count, a short fault does."""
    n = min(length, len(values))
    return float(max(np.median(values[i:i + n]) for i in range(len(values) - n + 1))) if len(values) else 0.0


def feet(off):
    """off: how far a foot is from its place, found again in the finished frames."""
    return result("feet", off, LIMITS["feet_px"], "the feet slip, leave the ground or cannot be found", ok=off < LIMITS["feet_px"])


def height(marks, master, how, pivot):
    want = master["bottom"] - master["top"]
    tall = np.array([pivot[1] - m["top"] for m in marks])
    tall = {"all": tall, "middle": np.median(tall, keepdims=True), "ends": tall[[0, -1]], "first": tall[:1]}[how]
    return result("height", np.abs(tall / want - 1).max(), LIMITS["height_share"], "the figure is not as tall as the approved still")


def shape(first, master):
    """The first frame shows the pose of the still, so it covers as much."""
    off = abs(first[..., 3].sum() / master[..., 3].sum() - 1)
    return result("shape", off, LIMITS["shape_share"], "the first frame does not have the build of the approved still")


def _groups(lab, room=20.0):
    """A few clearly different colours of the palette. Two shades of one cloth must not count as two colours, or noise
    would move the cloth from one to the other."""
    kept = [lab[0]]
    for c in lab[1:]:
        if min(np.linalg.norm(c - k) for k in kept) >= room: kept.append(c)
    return np.float32(kept)


def colors(pics, master, palette):
    lab = to_lab(palette)
    groups = _groups(lab)

    def look(pic):
        px = to_lab(cv2.GaussianBlur(pic[..., :3], (3, 3), 0)[cv2.erode(pic[..., 3], np.ones((5, 5))) > 0.98])[::3]
        use = np.bincount(nearest(px, groups)[0], minlength=len(groups)) / max(1, len(px))
        return (nearest(px, lab)[1] > LIMITS["color_far"]).mean(), use
    _, want = look(master)
    looks = [look(p) for p in pics]
    far = worst_run([f for f, _ in looks])
    use = worst_run([np.abs(u - want).sum() / 2 for _, u in looks])
    return [result("palette", far, LIMITS["color_far_share"], "too many colours that the approved still does not have"),
            result("palette_use", use, LIMITS["color_use_shift"], "the colours cover other parts than in the approved still")]


def _trunk(pic, figure):
    solid = (pic[..., 3] > 0.5).astype(np.uint8)
    r = int(figure * 0.13) | 1
    return solid, cv2.morphologyEx(solid, cv2.MORPH_OPEN, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (r, r)))


def _limbs(pic, figure):
    solid, trunk = _trunk(pic, figure)
    rest = solid & ~cv2.dilate(trunk, np.ones((5, 5), np.uint8)) & 1
    _, _, stats, _ = cv2.connectedComponentsWithStats(rest, connectivity=8)
    return int((stats[1:, cv2.CC_STAT_AREA] > solid.sum() * LIMITS["limb_share"]).sum())


def limbs(pics, master, allowed, figure):
    want = _limbs(master, figure) + allowed
    share = float(np.mean([_limbs(p, figure) > want for p in pics]))
    return result("limbs", share, LIMITS["limb_frames_share"], "more arms, legs or other parts stick out than in the approved still")


def objects(pics):
    def parts(p):
        area = cv2.connectedComponentsWithStats((p[..., 3] > 0.3).astype(np.uint8), connectivity=8)[2][1:, cv2.CC_STAT_AREA]
        return int((area >= area.max() * LIMITS["object_share"]).sum())
    extra = max(parts(p) for p in pics) - 1
    return result("objects", extra, 0, "something that does not touch the figure is in the picture")


def zoom(pics, figure):
    """How much the torso grows or shrinks, whatever arms and legs do. Points on the torso are followed (Lucas-Kanade) and
    the size comes from the similarity that fits most of them (RANSAC), both as OpenCV has them."""
    grey = [cv2.cvtColor((p[..., :3] * p[..., 3:] + 128 * (1 - p[..., 3:])).astype(np.uint8), cv2.COLOR_BGR2GRAY) for p in pics]
    torso = []
    for p in pics:
        t = _trunk(p, figure)[1]
        torso.append(t if t.any() else (p[..., 3] > 0.5).astype(np.uint8))

    def points(i): return cv2.goodFeaturesToTrack(grey[i], 150, 0.01, 4, mask=cv2.dilate(torso[i], np.ones((5, 5), np.uint8)))
    cv2.setRNGSeed(27)
    start = now = points(0)
    base, size, sizes = 1.0, 1.0, []
    for i in range(1, len(pics)):
        if start is not None and len(start):
            now, ok, _ = cv2.calcOpticalFlowPyrLK(grey[i - 1], grey[i], now, None, winSize=(21, 21), maxLevel=3)
            start, now = start[ok.ravel() == 1], now[ok.ravel() == 1]
            m, inside = cv2.estimateAffinePartial2D(start, now, method=cv2.RANSAC, ransacReprojThreshold=1.0) if len(now) >= 6 else (None, None)
            if m is not None and inside.sum() >= max(6, .4 * len(now)): size = base * float(np.hypot(m[0, 0], m[1, 0]))
        sizes.append(abs(size - 1))
        if start is None or len(start) < 12:  # Too many points are hidden by now: go on with new ones from here.
            start = now = points(i); base = size
    return worst_run(sizes)


def camera(pan, zoomed, mode, figure):
    limit = LIMITS["pan_share_stride" if mode == "stride" else "pan_share"]
    if mode == "fall": pan = 0.0  # The lowest point of a falling body moves by itself.
    return [result("camera_pan", pan / figure, limit, "the camera slides: the whole figure wanders across the picture"),
            result("camera_zoom", zoomed, LIMITS["zoom_share"], "the camera zooms: the whole figure grows or shrinks")]


def _step(a, b):
    pre = lambda p: np.dstack([p[..., :3] * p[..., 3:] / 255, p[..., 3]])
    return float(np.abs(pre(a) - pre(b)).mean(axis=2).sum() / max(1.0, np.maximum(a[..., 3], b[..., 3]).sum()))


def loop(pics, start):
    """From the last frame back to the first must be a step like any other in the loop."""
    ring = pics[start:]
    usual = max(_step(a, b) for a, b in zip(ring, ring[1:]))
    limit = round(max(LIMITS["loop_seam_floor"], usual * LIMITS["loop_seam_times"]), 4)
    return result("loop", _step(ring[-1], ring[0]), limit, "the loop jumps from its last frame to its first")


def edges(done, rims, spreads, screen):
    """rims: how wide the half clear rim was in each frame, on a figure of 260 px."""
    rim, inside = 0.0, 0.0
    for d in done:
        shown = (d[..., 3] > 25).astype(np.uint8)
        near = cv2.distanceTransform(shown, cv2.DIST_L2, 5) <= 3
        wrong = (excess(d[..., :3].astype(int), screen) > LIMITS["screen_excess"]) & (shown > 0)
        rim = max(rim, float(wrong[near].sum() / max(1, (near & (shown > 0)).sum())))
        inside = max(inside, float((wrong & ~near).sum() / max(1, (shown > 0).sum())))
    return [result("edges_screen", rim, LIMITS["screen_share"], "the screen's colour is left on the rim"),
            result("inside_screen", inside, LIMITS["screen_share"], "the screen's colour shows inside the figure"),
            result("edges_soft", max(rims), LIMITS["soft_edge_px"], "the rim is a haze: glow, smoke or heavy blur around the figure"),
            result("screen", max(spreads), LIMITS["screen_spread"], "the screen behind the figure is not even")]


def cropped(cuts, placed):
    """Touches the border of the clip, or does not fit on the canvas."""
    def run(p):
        a = p[..., 3] > 0.5
        return max(int(line.sum()) for line in (a[0], a[-1], a[:, 0], a[:, -1]))
    return result("cropped", max(run(p) for p in cuts + placed), 2, "a part of the figure is cut off at the border")
