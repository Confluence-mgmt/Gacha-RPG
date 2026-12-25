"""The script half of 15.4. Each check says what it measured, what was allowed, and in plain words what is wrong."""
import cv2
import numpy as np

from .cutout import excess
from .finish import nearest, to_lab
from .settings import LIMITS, phases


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


def _areas(pic, groups):
    """Where the figure is, and where each clearly different colour of it is, at half size. A sword that passes in front
    of the body shows only in the colours."""
    small = cv2.resize(pic, None, fx=.5, fy=.5, interpolation=cv2.INTER_AREA)
    solid = small[..., 3] > 127
    which = np.full(solid.shape, -1)
    which[solid] = nearest(to_lab(small[solid][:, :3]), groups)[0]
    # Single pixels are noise of the palette, not a part that moved.
    return [solid.astype(np.uint8)] + [cv2.morphologyEx((which == g).astype(np.uint8), cv2.MORPH_OPEN, np.ones((2, 2), np.uint8)) for g in range(len(groups))]


def steps(pics, palette, figure):
    """How much the eye sees move from each picture to the next: all that changed place, times how far it went, as a share
    of the figure. Distance counts (cv2.distanceTransform), because a plain difference of two pictures is as big for a
    sword that jumps as for one that creeps by its own width."""
    groups = _groups(to_lab(palette))
    looks, out = {}, []

    def look(p):
        if id(p) not in looks: looks[id(p)] = _areas(p, groups)
        return looks[id(p)]

    def away(area):  # How far each pixel is from this area.
        return np.minimum(cv2.distanceTransform(1 - area, cv2.DIST_L2, 3), figure / 4) if area.any() else np.full(area.shape, figure / 4, np.float32)
    for a, b in zip(pics, pics[1:]):
        if a is b: out.append(0.0); continue
        way = sum(float(away(y)[(x > 0) & (y == 0)].sum() + away(x)[(y > 0) & (x == 0)].sum()) for x, y in zip(look(a), look(b)))
        out.append(way / max(1, int(look(a)[0].sum())) / (figure / 2))
    return out


def motion(pics, row, palette, figure):
    """The timing of 9.2 as it is seen: what is held is the very same picture, and the two steps of the strike, into the
    smear and into the hit, are the biggest of all."""
    # Held means: the same as the frame before, which is the end of the wind-up or the hit.
    moved = [n for word, a, b in phases(row) if word == "held" for n in range(a, b + 1) if not np.array_equal(pics[n - 1], pics[n - 2])]
    step, hit = steps(pics, palette, figure), row["hits"][0]
    strike = min(step[hit - 3:hit - 1])
    calm = max(step[:hit - 3] + step[hit - 1:], default=0.0)
    return [result("held", len(moved), 0, f"a pose that must stand still moves in frames {', '.join(map(str, moved))}"),
            result("strike", strike, LIMITS["strike_least"], "next to nothing moves in the strike", ok=strike >= LIMITS["strike_least"]),
            result("strike_fastest", calm / max(strike, 1e-6), LIMITS["calm_share"],
                   "even speed: the strike is not the fastest part, wind-up or way back move as much, so the attack floats", ok=calm < strike * LIMITS["calm_share"])]


def windup(first, back, palette, figure):
    """Without a wind-up nobody sees the strike coming, and it has no weight."""
    value = steps([first, back], palette, figure)[0]
    return result("windup", value, LIMITS["strike_least"], "there is no wind-up: next to nothing moves from the first pose to back", ok=value >= LIMITS["strike_least"])


def _middle(pic): return float(np.average(np.arange(pic.shape[1]), weights=pic[..., 3].sum(axis=0, dtype=np.float64) + 1e-9))


def leans(first, back):
    """How far the figure and its weapon went to the right, away from the enemy, in the wind-up."""
    return _middle(back) - _middle(first)


def turned(first, master):
    """The first frame must fit the approved still better than its mirror picture."""
    value = _step(first, master) / max(1e-3, _step(first, cv2.flip(master, 1)))
    return result("turned", value, LIMITS["turned_times"], "the figure looks the other way than in the approved still")


def strikes_left(back, hit, figure, mirrored=False):
    """The enemy is on the left. Most strikes carry weapon and body that way. Not all: a caster may lean back at the hit."""
    turn, keep = ("true", "false") if not mirrored else ("false", "false, and turn the still and the clips themselves")
    return result("faces_left", (_middle(hit) - _middle(back)) / figure, LIMITS["strike_right"],
                  "the strike goes to the right, away from the enemy. Mostly the figure faces right then, but look at the still first"
                  f"{', as it is turned now' if mirrored else ''}. It faces right: set \"mirror\": {turn} in unit.json, a retake is not needed. "
                  f"It faces left, as a caster who leans back does: set \"mirror\": {keep}. That says a person has looked")


def cropped(cuts, placed):
    """Touches the border of the clip, or does not fit on the canvas."""
    def run(p):
        a = p[..., 3] > 0.5
        return max(int(line.sum()) for line in (a[0], a[-1], a[:, 0], a[:, -1]))
    value = max(map(run, cuts + placed))
    where = "is cut off at the border of the clip" if any(run(p) > 2 for p in cuts) else 'does not fit on the canvas, which is too small for this pose. Set a smaller "figure" in unit.json'
    return result("cropped", value, 2, f"a part of the figure {where}")
