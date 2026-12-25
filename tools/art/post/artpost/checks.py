"""The script half of 15.4. Each check says what it measured, what was allowed, and in plain words what is wrong."""
import cv2
import numpy as np

from .align import drift
from .cutout import greenness
from .finish import nearest, to_lab
from .settings import LIMITS


def result(name, value, limit, say, ok=None):
    ok = bool(value <= limit if ok is None else ok)
    return dict(check=name, ok=ok, value=round(float(value), 4), limit=limit, say="" if ok else say)


def feet(marks, plan, mode, pivot):
    """marks: measured again in the finished frames."""
    off = drift(marks, plan, mode, pivot)
    return result("feet", off, LIMITS["feet_px"], "the feet slip or leave the ground")


def height(marks, master, how, pivot):
    want = master["bottom"] - master["top"]
    tall = np.array([pivot[1] - m["top"] for m in marks])
    tall = {"all": tall, "middle": np.median(tall, keepdims=True), "ends": tall[[0, -1]], "first": tall[:1]}[how]
    return result("height", np.abs(tall / want - 1).max(), LIMITS["height_share"], "the figure is not as tall as the approved still")


def shape(first, master):
    """The first frame shows the pose of the still, so it covers as much."""
    off = abs(first[..., 3].sum() / master[..., 3].sum() - 1)
    return result("shape", off, LIMITS["shape_share"], "the first frame does not have the build of the approved still")


def colors(pics, master, palette):
    lab = to_lab(palette)
    groups = to_lab(palette[np.linspace(0, len(palette) - 1, min(12, len(palette))).astype(int)])

    def look(pic):
        px = to_lab(cv2.GaussianBlur(pic[..., :3], (3, 3), 0)[cv2.erode(pic[..., 3], np.ones((5, 5))) > 0.98])[::3]
        use = np.bincount(nearest(px, groups)[0], minlength=len(groups)) / max(1, len(px))
        return (nearest(px, lab)[1] > LIMITS["color_far"]).mean(), use
    _, want = look(master)
    looks = [look(p) for p in pics]
    far = float(np.median([f for f, _ in looks]))
    use = float(np.median([np.abs(u - want).sum() / 2 for _, u in looks]))
    return [result("palette", far, LIMITS["color_far_share"], "too many colours that the approved still does not have"),
            result("palette_use", use, LIMITS["color_use_shift"], "the colours cover other parts than in the approved still")]


def _limbs(pic, figure):
    solid = (pic[..., 3] > 0.5).astype(np.uint8)
    r = int(figure * 0.13) | 1
    trunk = cv2.morphologyEx(solid, cv2.MORPH_OPEN, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (r, r)))
    rest = solid & ~cv2.dilate(trunk, np.ones((5, 5), np.uint8)) & 1
    _, _, stats, _ = cv2.connectedComponentsWithStats(rest, connectivity=8)
    return int((stats[1:, cv2.CC_STAT_AREA] > solid.sum() * LIMITS["limb_share"]).sum())


def limbs(pics, master, allowed, figure):
    want = _limbs(master, figure) + allowed
    share = float(np.mean([_limbs(p, figure) > want for p in pics]))
    return result("limbs", share, LIMITS["limb_frames_share"], "more arms, legs or other parts stick out than in the approved still")


def objects(pics):
    extra = max(cv2.connectedComponents((p[..., 3] > 0.3).astype(np.uint8), connectivity=8)[0] - 2 for p in pics)
    return result("objects", extra, 0, "something that does not touch the figure is in the picture")


def zoom(pics):
    """Follows points on the figure from the first frame on. When most of them moved apart together, the camera moved.
    A crouch or a swing moves only some of them."""
    grey = [cv2.cvtColor((p[..., :3] * p[..., 3:] + 128 * (1 - p[..., 3:])).astype(np.uint8), cv2.COLOR_BGR2GRAY) for p in pics]
    start = cv2.goodFeaturesToTrack(grey[0], 150, 0.01, 5, mask=(pics[0][..., 3] > 0.5).astype(np.uint8))
    if start is None: return 0.0
    now, sizes = start, []
    cv2.setRNGSeed(27)
    for a, b in zip(grey, grey[1:]):
        now, ok, _ = cv2.calcOpticalFlowPyrLK(a, b, now, None, winSize=(21, 21), maxLevel=3)
        start, now = start[ok.ravel() == 1], now[ok.ravel() == 1]
        if len(now) < 20: break
        m, inside = cv2.estimateAffinePartial2D(start, now, method=cv2.RANSAC, ransacReprojThreshold=1.5)
        sizes.append(abs(np.hypot(m[0, 0], m[1, 0]) - 1) if m is not None and inside.mean() >= 0.6 else 0.0)
    # The middle of three frames, so that one bad guess does not count.
    return float(max(np.median(sizes[i:i + 3]) for i in range(max(1, len(sizes) - 2)))) if sizes else 0.0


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


def edges(done, rims, spreads, palette, keeps_green):
    """rims: how wide the half clear rim was in each frame, before it was cleaned."""
    own = palette[greenness(palette) > LIMITS["green_excess"]] if keeps_green else np.empty((0, 3), np.float32)
    own = {tuple(c) for c in own.astype(int)}
    worst = 0.0
    for d in done:
        solid = (d[..., 3] > 25).astype(np.uint8)
        rim = (solid > 0) & (cv2.distanceTransform(solid, cv2.DIST_L2, 5) <= 3)
        px = d[rim][:, :3].astype(int)
        green = px[greenness(px) > LIMITS["green_excess"]]
        worst = max(worst, sum(tuple(c) not in own for c in green) / max(1, len(px)))
    return [result("edges_green", worst, LIMITS["green_share"], "green is left on the rim"),
            result("edges_soft", max(rims), LIMITS["soft_edge_px"], "the rim is a haze: glow, smoke or heavy blur around the figure"),
            result("screen", max(spreads), LIMITS["screen_spread"], "the green behind the figure is not even")]


def cropped(cuts, placed):
    """Touches the border of the clip, or does not fit on the canvas."""
    def run(p):
        a = p[..., 3] > 0.5
        return max(int(line.sum()) for line in (a[0], a[-1], a[:, 0], a[:, -1]))
    return result("cropped", max(run(p) for p in cuts + placed), 2, "a part of the figure is cut off at the border")
