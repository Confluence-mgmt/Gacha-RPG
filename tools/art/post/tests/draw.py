"""Test clips drawn by code: a jointed puppet on green, then made as bad as a video model makes it.

What is imitated: a lossy video file (blocks, colour at half size), green light on the figure's rim, soft edges, a green that
is not quite the asked one, and a picture that drifts slowly. Nothing here is taken from a game.
"""
import json
import math
from pathlib import Path

import cv2
import numpy as np

W, H = 480, 400
GREEN = (72, 190, 38)  # blue, green, red: a video model's idea of "flat green"
SCREENS = {"green": GREEN, "blue": (205, 70, 45), "magenta": (200, 40, 215)}
SKIN, HAIR, COAT, LEGS, BOOT, STEEL, INK, GOLD = (150, 190, 235), (60, 50, 150), (150, 70, 60), (90, 80, 80), (40, 45, 70), (225, 215, 205), (30, 20, 25), (70, 180, 235)


def puppet(arm=20, breath=0.0, stride=0.0, crouch=0.0, dx=0.0, dy=0.0, zoom=1.0, tall=1.0, third_arm=False, ball=False, coat=COAT,
           front_step=0.0, fall=0.0, sash=None, mark=None, blade=78, no_feet=False, screen=GREEN, lean=0.0, right=False, robe=False):
    """One clean frame, facing left unless right is set. arm: angle of the sword arm in degrees, 90 is straight ahead.
    lean: how far the head is ahead of the feet. robe: another build, wide and long, with a staff in place of the sword. dx and dy move the picture. Lengths are in pixels of the clip."""
    s = 2
    img = np.full((H * s, W * s, 3), screen, np.uint8)
    ground, mid, ahead = 360.0, 215.0, 1 if right else -1

    def at(x, y):
        x, y = x - mid + lean * max(0, ground - y) / 220, (y - ground) * tall
        if fall: x, y = x * math.cos(fall) - y * math.sin(fall), min(-12, x * math.sin(fall) + y * math.cos(fall))
        return int(round((mid + ahead * x * zoom + dx) * s * 16)), int(round((ground + y * zoom + dy) * s * 16))

    def limb(points, width, color):
        pts = [np.array([at(*p) for p in points], np.int32)]
        for w, c in ((width + 6, INK), (width, color)): cv2.polylines(img, pts, False, c, max(1, int(w * s * zoom)), cv2.LINE_AA, 4)

    def blob(x, y, rx, ry, color):
        c = tuple(v // 16 for v in at(x, y))
        for e, k in ((3, INK), (0, color)): cv2.ellipse(img, c, (int((rx + e) * s * zoom), int((ry + e) * s * zoom * tall)), ahead * math.degrees(fall), 0, 360, k, -1, cv2.LINE_AA)
    drop = 40 * crouch - 2.0 * breath
    hip, neck = 235 + drop, 165 + drop
    for side in (-1, 1):
        swing = stride * side
        foot = mid + side * 30 + 26 * swing + (front_step if side > 0 else 0)
        lift = max(0.0, swing) * 6 * abs(stride)
        limb([(mid + side * 12, hip), (mid + side * 22 + 14 * swing + crouch * side * 14, 300 + drop * .5), (foot, 345 - lift)][:2 if no_feet else 3], 19, LEGS)
        if not no_feet: limb([(foot - 7, 350 - lift), (foot + 13, 350 - lift)], 13, BOOT)
    limb([(mid - 18, neck + 12), (mid - 38 - 8 * stride, neck + 52), (mid - 30 - 14 * stride, neck + 86)], 15, coat)
    limb([(mid, neck + 14), (mid, hip - 4)], 50, coat)
    if robe: limb([(mid, hip - 20), (mid, 318)], 74, coat)
    limb([(mid - 22, hip - 12), (mid + 22, hip - 12)], 8, GOLD)
    if sash: limb([(mid - 8, neck + 22), (mid + 8, neck + 40)], 20, sash)
    blob(mid + 3, neck - 27, 29, 31, SKIN)
    blob(mid - 5, neck - 40, 32, 22, HAIR)
    blob(mid + 15, neck - 23, 3, 5, INK)
    if third_arm: limb([(mid - 18, neck + 12), (mid - 70, neck - 8), (mid - 105, neck - 30)], 17, coat)
    a = math.radians(arm)
    hand = (mid + 14 + 58 * math.sin(a), neck + 16 + 58 * math.cos(a))
    tip = (hand[0] + blade * math.sin(a + .5), hand[1] + blade * math.cos(a + .5))
    limb([(2 * hand[0] - tip[0], 2 * hand[1] - tip[1]) if robe else hand, tip], 6, LEGS if robe else STEEL)
    if robe: blob(*tip, 10, 10, GOLD)
    limb([(mid + 14, neck + 16), hand], 16, coat)
    blob(*hand, 9, 9, SKIN)
    if ball: blob(400, 120, 11, 11, GOLD)
    if mark is not None: limb([(mid - 14, hip - 30), (mid + 14, hip - 30)], 14, mark)
    return cv2.resize(img, (W, H), interpolation=cv2.INTER_AREA)


# One large sheet of grain. Every frame shows another corner of it, which is much faster than new grain each time.
GRAIN = cv2.GaussianBlur(np.random.RandomState(5).normal(0, 2, (H + 200, W + 200, 3)).astype(np.float32), (0, 0), 0.7)


def spoil(clean, rng, noise=4.0, spill=0.35, screen=GREEN):
    """Green light creeps over the rim, the edge goes soft, and grain comes on top."""
    img = clean.astype(np.float32)
    figure = (np.abs(img - screen).max(axis=2) > 24).astype(np.float32)
    light = cv2.GaussianBlur(1 - figure, (0, 0), 5) * spill * figure
    img += (np.float32(screen) - img) * light[..., None] * np.where(np.float32(screen) > 100, 1, .45).astype(np.float32)
    img = cv2.GaussianBlur(img, (0, 0), 0.8)
    y, x = rng.randint(0, 200, 2)
    return np.clip(img + noise * GRAIN[y:y + H, x:x + W], 0, 255).astype(np.uint8)


def save_clip(path, frames, seed=1, **how):
    """A real, lossy video file."""
    path.parent.mkdir(parents=True, exist_ok=True)
    video = cv2.VideoWriter(str(path), cv2.CAP_FFMPEG, cv2.VideoWriter_fourcc(*"mp4v"), 24, (W, H))
    assert video.isOpened(), "this OpenCV cannot write video"
    rng = np.random.RandomState(seed)
    for f in frames: video.write(spoil(f, rng, **how))
    video.release()


def fine(img, what, dx=0.0):
    """Lays one fine part over a clean frame, with a share of cover that is known. Gives the frame, the cover and the colour."""
    s = 8  # cv2 counts eighths of a pixel here.
    cover = np.zeros((H * 4, W * 4), np.float32)
    x = lambda u, v: (int(round((429 - u + dx) * 4 * s)), int(round(v * 4 * s)))  # Facing left like the puppet, and on the same
    # pairs of pixels as before it was mirrored: video keeps colour for pairs, which decides how a thin red hair comes out.
    if what == "strands":  # Dark hairs one pixel wide, away from the head.
        for k in range(4): cv2.line(cover, x(196, 118 + 9 * k), x(140, 100 + 16 * k), 1.0, 4, cv2.LINE_AA, 3)
        color = HAIR
    elif what == "red":
        for k in range(4): cv2.line(cover, x(196, 118 + 9 * k), x(140, 100 + 16 * k), 1.0, 8, cv2.LINE_AA, 3)
        color = (40, 40, 200)
    elif what == "blur":  # A blade that moved while the shutter was open.
        hand = (266, 208)
        for k in range(40):
            one = np.zeros_like(cover)
            a = math.radians(60 + k * 1.0)
            cv2.line(one, x(*hand), x(hand[0] + 85 * math.sin(a), hand[1] + 85 * math.cos(a)), 1.0, 24, cv2.LINE_AA, 3)
            cover += one / 40
        color = STEEL
    elif what == "cloth":  # A thin veil that hangs between the legs.
        cv2.fillPoly(cover, [np.array([x(190, 260), x(240, 260), x(250, 335), x(180, 335)], np.int32)], 0.45, cv2.LINE_AA, 3)
        color = (210, 130, 120)
    cover = cv2.resize(cover, (W, H), interpolation=cv2.INTER_AREA)
    return np.round(img + (np.float32(color) - img) * cover[..., None]).astype(np.uint8), cover, color


COLOR, COLOR_BGR = "#ff7a30", (48, 122, 255)  # Of the test unit. The smear is drawn in it.
wave = lambda t: math.sin(2 * math.pi * t)


def poses(action, n):
    """The puppet's pose for each of n frames, with the slow drift of a camera that is almost locked."""
    out = []
    for i in range(n):
        t = i / (n - 1)
        p = dict(dx=4 * t + 1.5 * wave(t * .5), dy=-3 * t)
        if action in ("idle", "guard"): p.update(breath=wave(t), arm=20 + 5 * wave(t))
        elif action == "move": p.update(stride=wave(t), arm=20 + 18 * wave(t))
        elif action == "victory": p.update(arm=20 + 150 * min(1, t * 2.5) + (6 * wave((t - .5) * 2) if t > .5 else 0))
        elif action == "ko": p.update(fall=-math.pi / 2 * min(1, t * 1.4) ** 2, dx=-105 * min(1, t * 1.4) ** 2, dy=0)
        elif action == "hit": p.update(crouch=.25 * math.sin(math.pi * t), arm=20 - 15 * math.sin(math.pi * t))
        else:  # An attack: wind up, strike at 45% of the clip, and back.
            arm = np.interp(t, [0, .3, .45, .6, 1], [20, -35, 95, 80, 20])
            p.update(arm=float(arm), crouch=.5 * float(np.interp(t, [0, .3, .45, 1], [0, 1, .4, 0])), lean=float(np.interp(t, [0, .3, .45, .6, 1], [0, -14, 16, 14, 0])))
        out.append(p)
    return out


def even(n, back=-35, hit=95, lean=14, drift=1.0):
    """An attack as a video model likes to make it: arm and body move at one speed from ready to wound up, to the strike and
    back to ready, with a slow drift on top. Gives the poses and the frames of back and hit, counted from 1."""
    turns, leans = [20, back, hit, 20], [0, -lean, lean, 0]
    way = np.concatenate([[0], np.cumsum(np.abs(np.diff(turns)))]) / np.abs(np.diff(turns)).sum() * (n - 1)
    marks = np.round(way)
    out = [dict(arm=float(np.interp(i, marks, turns)), lean=float(np.interp(i, marks, leans)), dx=drift * (5 * i / n + math.sin(i / 5)), dy=-drift * 3 * i / n)
           for i in range(n)]
    return out, dict(back=int(marks[1]) + 1, hit=int(marks[2]) + 1)


def write_unit(folder, clips, kind="unit", unit="u_test_01", master=None, extra_part=None, **more):
    """clips: action name to (list of poses, extra keys for unit.json) or only the poses. extra_part: see fine()."""
    screen = SCREENS[more.get("screen", "green")]
    show = lambda p: puppet(**{**(master or {}), "screen": screen, **p})
    whole = (lambda p: fine(show(p), extra_part, p.get("dx", 0))[0]) if extra_part else show
    folder = Path(folder)
    folder.mkdir(parents=True, exist_ok=True)
    cv2.imwrite(str(folder / "master.png"), whole({}))
    actions = {}
    for i, (name, clip) in enumerate(clips.items()):
        rows, extra = clip if isinstance(clip, tuple) else (clip, {})
        save_clip(folder / "clips" / f"{name}.mp4", [whole(p) for p in rows], seed=i + 1, screen=screen)
        actions[name] = {"clip": f"clips/{name}.mp4", **extra}
    (folder / "unit.json").write_text(json.dumps({"unit": unit, "kind": kind, "master": "master.png", "color": COLOR, "actions": actions, **more}))
    return folder
