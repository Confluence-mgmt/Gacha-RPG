"""What a person needs to judge the movement (9.3 of the design add-on): every clip at a quarter of its speed, and the poses
that stand still, large, as pictures of their own."""
import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

from .settings import phases

GREY, INK, LINE = (112, 112, 118), (58, 58, 64), (160, 160, 168)


def on(frame, back):
    a = frame[..., 3:].astype(np.float32) / 255
    return Image.fromarray((frame[..., 2::-1] * a + np.array(back, np.float32) * (1 - a)).astype(np.uint8))


def phase_of(row, n):
    return next((word for word, a, b in phases(row) if a <= n <= b), "")


def stands(row):
    """The poses that stand still, as (word, first frame, last frame). The frame before a hold already shows the pose."""
    if not row["hits"]: return []
    (wind, wait, _, _, stay, _), hit = row["timing"], row["hits"][0]
    return [("wind-up", wind, wind + wait)] * (wait > 0) + [("strike", hit, hit + stay)]


def quarter_speed(path, actions, timing, kind):
    """One picture that moves, readable in every browser: all actions after each other, loops go round twice. The line
    stands on the ground, so that a sliding foot shows. No frame is blended in."""
    font, shots, ground = ImageFont.load_default(16), [], kind["pivot"][1]
    for name, frames in actions.items():
        row = timing[name]
        order = [*range(1, row["frames"] + 1), *(range(row["loop_from"], row["frames"] + 1) if row["loop"] else ())]
        for n in order:
            img = Image.new("RGB", (kind["frame"], kind["frame"] + 28), INK)
            img.paste(on(frames[n - 1], GREY), (0, 28))
            draw = ImageDraw.Draw(img)
            draw.line((0, 28 + ground, kind["frame"], 28 + ground), fill=LINE)
            draw.text((8, 5), f"{name}   frame {n} of {row['frames']}   {phase_of(row, n)}", font=font, fill="salmon" if n in row["hits"] else "white")
            shots.append(img)
    # Lossy and quick: it is for looking, the exact pictures are in the atlas.
    shots[0].save(path, save_all=True, append_images=shots[1:], duration=round(4000 / kind["fps"]), loop=0, quality=80, method=0)


def held_poses(path, title, still, actions, timing, fps):
    """The poses that stand still, at full size, beside the approved still, and each as a bare outline."""
    font, big, size = ImageFont.load_default(16), ImageFont.load_default(20), still.shape[0]
    rows = []
    for name, frames in actions.items():
        cells = [(on(still, GREY), "approved still")]
        for word, first, last in stands(timing[name]):
            pose = frames[first - 1]
            text = f"{word}, frames {first} to {last}, stands {(last - first + 1) / fps:.2f} s"
            cells += [(on(pose, GREY), text), (Image.fromarray(255 - pose[..., 3]).convert("RGB"), "its outline")]
        rows.append((name, cells))
    wide = max(len(c) for _, c in rows)
    sheet = Image.new("RGB", (wide * (size + 6) + 6, 74 + len(rows) * (size + 58)), INK)
    draw = ImageDraw.Draw(sheet)
    draw.text((8, 8), f"{title}: the poses that stand still", font=big, fill="white")
    draw.text((8, 40), "Look here: each must be a strong picture by itself, like a statue. Clear outline? Weight on the feet? Hands, weapon and eyes right? "
                       "The same person as the approved still? One no: the action fails.", font=font, fill="gold")
    for r, (name, cells) in enumerate(rows):
        y = 74 + r * (size + 58)
        draw.text((8, y), name, font=big, fill="white")
        for i, (img, label) in enumerate(cells):
            draw.text((8 + i * (size + 6), y + 28), label, font=font, fill="white")
            sheet.paste(img, (6 + i * (size + 6), y + 50))
    sheet.save(path)
