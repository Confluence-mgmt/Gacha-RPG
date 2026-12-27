"""All ten battle stills side by side, exactly two screen pixels for each of theirs, on dark stone and on light ground. The ground is
drawn here, only to see how a figure stands out. A unit with a second still in pixels_b that waits for the person can be shown twice, as A
and B.

python3 art-src/units/line_up.py <out.png> [u01 ...]      the units to show as A and B
"""
import json
import random
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
TEN = ("u01", "u02", "u03", "u04", "u05", "u07", "u08", "u10", "u14", "u15")
GAP, ABOVE, BELOW = 8, 204, 26


def wall(wide, high, stone, floor, spread):
    """Blocks of stone and a floor, in the pixels of the figures."""
    dice, img = random.Random(7), Image.new("RGB", (wide, high), stone)
    d = ImageDraw.Draw(img)
    for row, y in enumerate(range(0, ABOVE, 22)):
        for x in range(-40 + row % 2 * 20, wide, 40):
            t = dice.randint(-spread, spread)
            d.rectangle((x, y, x + 38, y + 20), fill=tuple(c + t for c in stone))
    d.rectangle((0, ABOVE - 4, wide, high), fill=floor)
    return img


def main():
    ten = []
    twice = sys.argv[2:]
    for u, still, mark in [(u, *v) for u in TEN for v in ([("pixels", "A"), ("pixels_b", "B")] if u in twice else [("pixels", "")])]:
        pic, about = Image.open(HERE / u / "still" / still / "pixels.png").convert("RGBA"), json.loads((HERE / u / "figure.json").read_text(encoding="utf-8"))
        left, top, right, bottom = pic.getbbox()
        ten.append((pic.crop((left, top, right, bottom)), about["feet"][1] - top, mark))
    wide = sum(p.width + GAP for p, _, _ in ten) + GAP
    rows = []
    for ground in ((44, 44, 54), (30, 30, 38), 4), ((206, 200, 188), (168, 158, 142), 6):
        img, x = wall(wide, ABOVE + BELOW, *ground), GAP
        for pic, up, mark in ten:
            img.paste(pic, (x, ABOVE - up), pic)
            if mark: ImageDraw.Draw(img).text((x + pic.width // 2, ABOVE + 4), mark, (240, 180, 60) if ground[0][0] < 99 else (120, 40, 20), ImageFont.load_default(18))
            x += pic.width + GAP
        rows.append(img.resize((img.width * 2, img.height * 2), Image.NEAREST))
    out = Image.new("RGB", (rows[0].width, rows[0].height * 2))
    for i, r in enumerate(rows): out.paste(r, (0, i * r.height))
    out.save(sys.argv[1])
    print(out.size)


if __name__ == "__main__": main()
