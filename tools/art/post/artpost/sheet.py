"""Step 11: one picture with everything a reviewer needs to judge the result without seeing how it was made."""
import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

CELL, COLS, GAP, HEAD = 150, 12, 4, 26
BACK = {"grey": (112, 112, 118), "dark": (24, 22, 30), "light": (238, 236, 230)}


def _on(frame, back):
    a = frame[..., 3:].astype(np.float32) / 255
    return Image.fromarray((frame[..., 2::-1] * a + np.array(back, np.float32) * (1 - a)).astype(np.uint8))


def contact_sheet(path, title, master, actions, timing, reports, figure):
    """Row by row: every frame with its number, the hit frame in red, the loop's first frame in blue. After each action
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
        full.paste(_on(frame, back), (-box[0], -box[1]))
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
        return _on(frame, BACK["grey"]).crop((x - half, y - half, x + half, y + half)).resize((CELL, CELL), Image.NEAREST)

    blocks = [("approved still", ("", ""), [(cell(master, BACK[b]), b, None) for b in ("grey", "dark", "light")] + [(outline(master), "120 px", None)])]
    for name, frames in actions.items():
        row, key = timing[name], frames[timing[name]["hits"][0] if timing[name]["hits"] else len(frames) // 2]
        cells = [(cell(f, BACK["grey"]), str(i), "red" if i in row["hits"] else "deepskyblue" if row["loop"] and i == row["loop_from"] else None)
                 for i, f in enumerate(frames)]
        cells += [(cell(key, BACK["dark"]), "dark", None), (cell(key, BACK["light"]), "light", None), (outline(key), "120 px", None)]
        place = reports[name]["worst_place"]
        cells += [(close(master, place), "still 200%", None), (close(frames[0], place), "frame 0 200%", None)]
        bad = [c for c in reports[name]["checks"] if not c["ok"]]
        blocks.append((f"{name}   {row['frames']} frames" + (f", hit {row['hits'][0]}" if row["hits"] else "") + (", loop" if row["loop"] else ""),
                       ("; ".join(f"{c['check']}: {c['say']}" for c in bad), "; ".join(reports[name]["notes"])), cells))
    height = sum(HEAD * (2 if said[1] else 1) + -(-len(c) // COLS) * (CELL + GAP) + 10 for _, said, c in blocks) + 40
    sheet = Image.new("RGB", (COLS * (CELL + GAP) + GAP, height), (58, 58, 64))
    draw = ImageDraw.Draw(sheet)
    draw.text((8, 10), title, font=font, fill="white")
    y = 40
    for name, (bad, note), cells in blocks:
        draw.text((8, y + 3), name, font=font, fill="white")
        if name != "approved still": draw.text((330, y + 3), bad or "script checks passed", font=font, fill="salmon" if bad else "lightgreen")
        y += HEAD
        if note: draw.text((8, y + 3), "Look here: " + note, font=font, fill="gold"); y += HEAD
        for i, (img, label, mark) in enumerate(cells):
            x0, y0 = GAP + (i % COLS) * (CELL + GAP), y + (i // COLS) * (CELL + GAP)
            sheet.paste(img, (x0, y0))
            if mark: draw.rectangle((x0, y0, x0 + CELL - 1, y0 + CELL - 1), outline=mark, width=3)
            draw.text((x0 + 6, y0 + 4), label, font=small, fill="black" if label in ("light", "120 px") else "white")
        y += -(-len(cells) // COLS) * (CELL + GAP) + 10
    sheet.save(path)
