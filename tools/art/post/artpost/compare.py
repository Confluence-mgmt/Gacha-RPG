"""Several ways to make the same action, side by side, moving with their real holds, as large as on a phone. For the founder to choose.

It reads finished packs, exactly as the app does, so what is seen is what the app would show."""
import json
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont


from .settings import InputError

WIDE, HIGH, GROUND, FIGURE = 540, 460, 400, 200  # One panel: half of a phone's 1080 pixels. The figure is twice its size.


def quiet():
    """Evening air over even ground."""
    img = np.zeros((HIGH, WIDE, 3), np.uint8)
    img[:] = (92, 74, 70)
    img[GROUND - 24:] = (70, 58, 58)
    return img


def busy():
    """A street with bricks, windows, posts and flags, in all colors a figure may wear: what a weak outline gets lost in."""
    small, dice = np.zeros((HIGH // 2, WIDE // 2, 3), np.uint8), np.random.RandomState(7)
    for y in range(0, HIGH // 2, 9):
        for x in range(-8, WIDE // 2, 18):
            tint = dice.randint(-22, 23)
            cv2.rectangle(small, (x + y % 2 * 9, y), (x + y % 2 * 9 + 16, y + 7), tuple(int(c + tint) for c in (84, 96, 128)), -1)
    for x in range(10, WIDE // 2, 58):
        cv2.rectangle(small, (x, 40), (x + 22, 80), (60, 40, 30), -1); cv2.rectangle(small, (x + 2, 42), (x + 20, 78), (120, 214, 250), -1); cv2.line(small, (x + 11, 40), (x + 11, 80), (60, 40, 30), 2)
        flag = ((60, 60, 190), (180, 120, 40), (80, 160, 90), (200, 200, 210))[x // 58 % 4]
        cv2.fillPoly(small, [np.int32([(x + 30, 92), (x + 48, 92), (x + 39, 132)])], flag)
        cv2.rectangle(small, (x + 28, 88), (x + 30, HIGH // 2), (40, 58, 84), -1)
    for y in range(GROUND // 2 - 8, HIGH // 2, 6):
        for x in range(0, WIDE // 2, 12): cv2.rectangle(small, (x, y), (x + 10, y + 4), tuple(int(c) for c in dice.randint(70, 150, 1).repeat(3)), -1)
    return cv2.resize(small, (WIDE, HIGH), interpolation=cv2.INTER_NEAREST)


BACKS = (("quiet", quiet), ("busy", busy))


def read_pack(folder):
    """animation.json and its atlases, put together again as the player does it: name of the action to (row, frames)."""
    path = Path(folder) / "animation.json"
    try: doc = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, ValueError): raise InputError(f"{folder} holds no pack with an animation.json. Make it with: run.sh run") from None
    sheets = [cv2.imread(str(Path(folder) / a["file"]), cv2.IMREAD_UNCHANGED) for a in doc["atlases"]]
    if any(s is None for s in sheets): raise InputError(f"{folder}: an atlas is missing")
    size, out = doc["frame_size"], {}
    for name, row in doc["actions"].items():
        frames = []
        for s in row["sprites"]:
            (x, y, w, h), (ox, oy) = s["rect"], s["offset"]
            f = np.zeros((size[1], size[0], 4), np.uint8)
            f[oy:oy + h, ox:ox + w] = sheets[s["atlas"]][y:y + h, x:x + w]
            frames.append(f)
        out[name] = (row, frames)
    return doc, out


def _scale(doc, frame):
    """Pixels are doubled exactly. A figure made the old way is brought to the same height."""
    if doc["frame_size"][0] <= 256: return 2.0
    rows = np.flatnonzero((frame[..., 3] > 127).any(axis=1))
    return FIGURE / max(1, rows[-1] - rows[0] + 1)


def panel(frame, doc, scale, back):
    big = cv2.resize(frame, None, fx=scale, fy=scale, interpolation=cv2.INTER_NEAREST if scale >= 1 else cv2.INTER_AREA)
    left, top = round(WIDE * .55 - doc["pivot"][0] * scale), round(GROUND - doc["pivot"][1] * scale)
    full = np.zeros((HIGH, WIDE, 4), np.uint8)
    y0, x0, y1, x1 = max(0, top), max(0, left), min(HIGH, top + big.shape[0]), min(WIDE, left + big.shape[1])
    full[y0:y1, x0:x1] = big[y0 - top:y1 - top, x0 - left:x1 - left]
    a = full[..., 3:].astype(np.float32) / 255
    return Image.fromarray(np.round(full[..., :3] * a + back * (1 - a)).astype(np.uint8)[..., ::-1])


def _runs(frames):
    """(place in the list, how many) for each picture that stands still."""
    out = []
    for i, f in enumerate(frames):
        if i and np.array_equal(f, frames[i - 1]): out[-1][1] += 1
        else: out.append([i, 1])
    return out


def compare(ways, action, out):
    """ways: (name, folder with a pack), in this order. Writes compare_<action>.webp and compare_<action>.png."""
    if len(ways) < 2: raise InputError("name at least two ways to compare")
    if len({n for n, _ in ways}) < len(ways): raise InputError("two ways have the same name")
    packs = []
    for name, folder in ways:
        doc, actions = read_pack(folder)
        if action not in actions: raise InputError(f"way {name} has no action {action}. It has: {', '.join(actions)}")
        row, frames = actions[action]
        packs.append((name, doc, row, frames, _scale(doc, frames[0]), _runs(frames)))
    backs, font = [(n, make()) for n, make in BACKS], ImageFont.load_default(20)
    out = Path(out); out.mkdir(parents=True, exist_ok=True)

    def label(img, words):
        draw = ImageDraw.Draw(img)
        draw.rectangle((0, 0, 16 + draw.textlength(words, font=font), 32), fill=(24, 22, 30))
        draw.text((8, 4), words, font=font, fill="white")
        return img
    # Every way keeps its own clock: a change anywhere is a new picture, shown until the next change. Times are rounded on the clock, not one by one.
    cuts = [sorted({round(1000 * i / doc["fps"]) for i, _ in runs} | {round(1000 * len(frames) / doc["fps"])}) for _, doc, _, frames, _, runs in packs]
    end = max(c[-1] for c in cuts)
    times = sorted({t for c in cuts for t in c} | {0, end})
    drawn = {}

    def shown(w, i, b):
        name, doc, _, frames, scale, runs = packs[w]
        first = max(r for r, _ in runs if r <= i)
        if (w, first, b) not in drawn: drawn[w, first, b] = label(panel(frames[first], doc, scale, backs[b][1]), f"{name}, {backs[b][0]}")
        return drawn[w, first, b]
    shots = []
    for t in times[:-1]:
        img = Image.new("RGB", (WIDE * 2, HIGH * len(packs)))
        for w, (_, doc, _, frames, _, _) in enumerate(packs):
            i = min(len(frames) - 1, int((t + 1) * doc["fps"] / 1000))
            for b in range(2): img.paste(shown(w, i, b), (b * WIDE, w * HIGH))
        shots.append(img)
    moving, sheet = out / f"compare_{action}.webp", out / f"compare_{action}.png"
    shots[0].save(moving, save_all=True, append_images=shots[1:], duration=[b - a for a, b in zip(times, times[1:])], loop=0, quality=90, method=0)

    most = max(len(p[5]) for p in packs)
    page = Image.new("RGB", (most * (WIDE // 2 + 6) + 6, 50 + len(packs) * (HIGH + 46)), (58, 58, 64))
    draw = ImageDraw.Draw(page)
    draw.text((8, 4), f"{action}: every way, every pose, on quiet and on busy ground.\nWhich figure is one person throughout? Which strike hits hardest?", font=ImageFont.load_default(16), fill="gold")
    for w, (name, doc, row, frames, scale, runs) in enumerate(packs):
        y = 50 + w * (HIGH + 46)
        draw.text((8, y + 4), f"{name}: {len(runs)} pictures, {len(frames)} frames" + (f", hit on frame {row['hits'][0]}" if row["hits"] else ""), font=font, fill="white")
        for i, (first, held) in enumerate(runs):
            x = 6 + i * (WIDE // 2 + 6)
            for b in range(2): page.paste(panel(frames[first], doc, scale, backs[b][1]).resize((WIDE // 2, HIGH // 2), Image.LANCZOS), (x, y + 32 + b * (HIGH // 2)))
            draw.text((x + 6, y + 36), f"{first + 1} to {first + held}" + (" HIT" if first + 1 in row["hits"] else ""), font=font, fill="salmon" if first + 1 in row["hits"] else "white")
    page.save(sheet)
    return moving, sheet
