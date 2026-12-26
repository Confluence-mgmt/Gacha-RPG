"""Step 11: one picture with everything a reviewer needs to judge the result without seeing how it was made."""
import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

from .review import on, phase_of, stands

CELL, COLS, GAP, HEAD = 150, 12, 4, 26
BACK = {"grey": (112, 112, 118), "dark": (24, 22, 30), "light": (238, 236, 230)}


def ask(name, row, poses=False):
    """What no script can judge, in words, for the one who looks at the sheet."""
    every = "On every frame: hands, weapon, eyes and costume the same as in the still?"
    if poses and row["hits"]:
        return [f"Is each pose strong as a picture by itself (held_poses.png)? Does it lean away from the enemy, to the right, before the strike? Is there no light or arc painted into it? {every}"]
    if row["hits"]:
        still = " and ".join(f"{a} to {b}" for _, a, b in stands(row))
        return [f"Does the wind-up (up to {row['smear'] - 1}) lean away from the enemy, to the right? Frames {still} stand still: is that pose strong as a picture by itself (held_poses.png)?",
                f"Frame {row['smear']}, framed in the unit's colour, gets a stretched arc of the weapon. Do hair and cloth arrive 2 to 3 frames after the body? {every}"]
    if name == "idle": return [f"Does it have a personality of its own, unlike the idle of every other unit? {every}"]
    return [f"Does it have weight? {every}"]


def marks_of(row, source, color, shows="clip"):
    """For each frame its words, with the clip's frame it shows, and the colour of its border, if it has one."""
    return [(f"{i} {phase_of(row, i)} ({shows} {n})", "red" if i in row["hits"] else color if i == row.get("smear") else "deepskyblue" if row["loop"] and i == row["loop_from"] else None)
            for i, n in enumerate(source, 1)]


def contact_sheet(path, title, master, actions, timing, reports, figure, firsts, color, still_notes):
    """Row by row: every frame with its number, counted from 1, what it is, and which frame of the clip it shows: the hit frame in red, the smear frame in the
    unit's colour, the loop's first frame in blue. Above it what to look at, in words. After each action
    its key frame on dark, on light, and as a bare outline 120 px tall, then the place that changed most against the approved
    still, both at 200%."""
    font, small = ImageFont.load_default(16), ImageFont.load_default(12)
    size = master.shape[0]
    used = np.max([f[..., 3] for frames in actions.values() for f in frames] + [master[..., 3]], axis=0) > 0
    rows, cols = np.where(used.any(axis=1))[0], np.where(used.any(axis=0))[0]
    side = int(max(rows[-1] - rows[0], cols[-1] - cols[0])) + 9
    cx, cy = (int(cols[0]) + int(cols[-1])) // 2, (int(rows[0]) + int(rows[-1])) // 2
    box = (cx - side // 2, cy - side // 2, cx - side // 2 + side, cy - side // 2 + side)

    def cell(frame, back):
        full = Image.new("RGB", (side, side), back)
        full.paste(on(frame, back), (-box[0], -box[1]))
        full.paste(back, (0, 0, side, max(0, -box[1])))
        return full.resize((CELL, CELL), Image.LANCZOS)

    def outline(frame):
        h = 120 / figure
        a = cv2.resize(frame[..., 3], None, fx=h, fy=h, interpolation=cv2.INTER_AREA)
        img = Image.fromarray(255 - a).convert("RGB")
        x, y = (img.width - CELL) // 2, min(max(0, int((cy * h) - CELL / 2)), max(0, img.height - CELL))
        return img.crop((x, y, x + CELL, y + CELL))

    def close(frame, place):
        half = CELL // 4
        x, y = (int(np.clip(v, half, size - half)) for v in place)
        return on(frame, BACK["grey"]).crop((x - half, y - half, x + half, y + half)).resize((CELL, CELL), Image.NEAREST)

    look = ["Battle figures face left, towards the enemy. Does this one? Would you know the unit from its outline alone?"]
    blocks = [("approved still", "", still_notes, look, [(cell(master, BACK[b]), b, None) for b in ("grey", "dark", "light")] + [(outline(master), "120 px", None)])]
    for name, frames in actions.items():
        row, key = timing[name], frames[timing[name]["hits"][0] - 1 if timing[name]["hits"] else len(frames) // 2]
        cells = [(cell(f, BACK["grey"]), *mark) for f, mark in zip(frames, marks_of(row, reports[name]["source_frames"], color, reports[name].get("shows", "clip")))]
        cells += [(cell(key, BACK["dark"]), "dark", None), (cell(key, BACK["light"]), "light", None), (outline(key), "120 px", None)]
        place = reports[name]["worst_place"]
        cells += [(close(master, place), "still 200%", None), (close(firsts[name], place), "first pose 200%", None)]
        bad = [c for c in reports[name]["checks"] if not c["ok"]]
        blocks.append((f"{name}   {row['frames']} frames" + (f", hit {row['hits'][0]}" if row["hits"] else "") + (", loop" if row["loop"] else ""),
                       "; ".join(f"{c['check']}: {c['say']}" for c in bad), reports[name]["notes"], ask(name, row, "shows" in reports[name]), cells))
    height = sum(HEAD * (1 + len(notes) + len(look)) + -(-len(c) // COLS) * (CELL + GAP) + 10 for _, _, notes, look, c in blocks) + 40
    sheet = Image.new("RGB", (COLS * (CELL + GAP) + GAP, height), (58, 58, 64))
    draw = ImageDraw.Draw(sheet)
    draw.text((8, 10), title, font=font, fill="white")
    y = 40
    for name, bad, notes, look, cells in blocks:
        draw.text((8, y + 3), name, font=font, fill="white")
        if name != "approved still": draw.text((330, y + 3), bad or ("held poses: only an eye can judge them" if "shows" in reports.get(name.split()[0], {}) else "script checks passed"), font=font, fill="salmon" if bad else "gold" if "shows" in reports.get(name.split()[0], {}) else "lightgreen")
        y += HEAD
        for words in ["Look here: " + n for n in notes] + look:
            draw.text((8, y + 3), words, font=font, fill="gold" if words.startswith("Look here") else "white"); y += HEAD
        for i, (img, label, mark) in enumerate(cells):
            x0, y0 = GAP + (i % COLS) * (CELL + GAP), y + (i // COLS) * (CELL + GAP)
            sheet.paste(img, (x0, y0))
            if mark: draw.rectangle((x0, y0, x0 + CELL - 1, y0 + CELL - 1), outline=mark, width=3)
            draw.text((x0 + 6, y0 + 4), label, font=small, fill="black" if label in ("light", "120 px") else "white")
        y += -(-len(cells) // COLS) * (CELL + GAP) + 10
    sheet.save(path)
