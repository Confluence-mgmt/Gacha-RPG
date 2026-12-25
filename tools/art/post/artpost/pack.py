"""Step 9: trims the frames, lays them into atlases row by row, and writes animation.json."""
import json
import os

import cv2
import numpy as np

from .settings import SETTINGS

ATLAS = SETTINGS["atlas"]


def trim(frame):
    """The part that is not empty. Its colours under clear pixels stay."""
    seen = frame[..., 3] > 0
    rows, cols = np.where(seen.any(axis=1))[0], np.where(seen.any(axis=0))[0]
    x, y = int(cols[0]), int(rows[0])
    return x, y, frame[y:int(rows[-1]) + 1, x:int(cols[-1]) + 1]


def shelves(sizes):
    """A place (atlas, x, y) for each width and height: a grid whose rows are as high as their first and highest frame."""
    where, (sheet, x, y, high) = {}, (0, 0, 0, 0)
    for i in sorted(range(len(sizes)), key=lambda i: (-sizes[i][1], -sizes[i][0], i)):
        w, h = sizes[i]
        if x + w > ATLAS["max"]: x, y, high = 0, y + high, 0
        if y + h > ATLAS["max"]: sheet, x, y, high = sheet + 1, 0, 0, 0
        where[i] = (sheet, x, y)
        x, high = x + w, max(high, h)
    return where


def pack_frames(actions):
    """actions: name to list of finished frames. Gives the atlas pictures, and for each action its sprites."""
    pad, cuts, seen, sprites = ATLAS["padding"], [], {}, {}
    for name, frames in actions.items():
        sprites[name] = []
        for f in frames:
            x, y, cut = trim(f)
            key = (cut.shape, cut.tobytes())
            if key not in seen: seen[key] = len(cuts); cuts.append(cut)
            sprites[name].append((seen[key], x, y))
    where = {i: (b, x + pad, y + pad) for i, (b, x, y) in shelves([(c.shape[1] + 2 * pad, c.shape[0] + 2 * pad) for c in cuts]).items()}
    sheets = []
    for b in range(1 + max(w[0] for w in where.values())):
        mine = [(i, x, y) for i, (n, x, y) in where.items() if n == b]
        up = lambda n: min(ATLAS["max"], -(-n // ATLAS["multiple"]) * ATLAS["multiple"])
        w = up(max(x + cuts[i].shape[1] + pad for i, x, _ in mine)); h = up(max(y + cuts[i].shape[0] + pad for i, _, y in mine))
        sheet = np.zeros((h, w, 4), np.uint8)
        for i, x, y in mine: sheet[y:y + cuts[i].shape[0], x:x + cuts[i].shape[1]] = cuts[i]
        sheets.append(sheet)
    table = {name: [dict(atlas=where[i][0], rect=[where[i][1], where[i][2], cuts[i].shape[1], cuts[i].shape[0]], offset=[x, y])
                    for i, x, y in rows] for name, rows in sprites.items()}
    return sheets, table


def write(out, unit, kind, timing, actions, effects, anchors, color=None):
    """Into an empty folder. swap_in then puts the files in their place."""
    sheets, sprites = pack_frames(actions)
    names = [f"atlas_{i}.png" for i in range(len(sheets))]
    for n, s in zip(names, sheets):
        if not cv2.imwrite(str(out / n), s, [cv2.IMWRITE_PNG_COMPRESSION, 6]): raise RuntimeError(f"could not write {out / n}")
    size = kind["frame"]
    doc = {"unit": unit, "fps": kind["fps"], "pivot": kind["pivot"], "frame_size": [size, size],
           "atlases": [{"file": n, "size": [s.shape[1], s.shape[0]]} for n, s in zip(names, sheets)]}
    if color: doc["color"] = color
    if anchors: doc["anchors"] = anchors
    doc["actions"] = {}
    for name in actions:
        row = timing[name]
        doc["actions"][name] = {"frames": row["frames"], "loop": row["loop"], **({"loop_from": row["loop_from"]} if row["loop_from"] > 1 else {}),
                                **({"smear": row["smear"]} if row["hits"] else {}), "hits": row["hits"], "effects": effects.get(name, []), "sprites": sprites[name]}
    (out / "animation.json").write_text(json.dumps(doc, indent=1) + "\n", encoding="utf-8")
    return doc


def swap_in(new, out, packed):
    """Moves finished files into place, each in one step, animation.json last. Files of others in the folder stay, such as
    Unity's .meta files."""
    names = sorted((p.name for p in new.iterdir()), key=lambda n: n == "animation.json")
    for n in names: os.replace(new / n, out / n)
    for old in (p for name in ("atlas_[0-9]*.png", "smear_*.png", "held_poses.png") for p in out.glob(name)):
        if packed and old.name not in names: old.unlink()  # From an older pack with more atlases or attacks.
