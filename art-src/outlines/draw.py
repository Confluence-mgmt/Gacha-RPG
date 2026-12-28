"""All 23 heroes as black shapes: row.png (one row, a normal hero 120 pixels high), sheet.png (for the person: in rows, large, with
number and name) and shapes/<unit>.png.

python3 art-src/outlines/draw.py                    all pictures, about a minute. Needs numpy and Pillow, no Blender, costs nothing
python3 art-src/outlines/draw.py --cards <new folder> <pixels> <number>...   the pictures for a judge, one set for each number, which mixes them
"""
import hashlib
import json
import random
import sys
from concurrent.futures import ProcessPoolExecutor
from itertools import combinations
from pathlib import Path

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.dont_write_bytecode = True
from figure import FINE, GROUND, HIGH, MIDDLE, patches  # noqa: E402
from units import APPROVED, DRAW, ORDER  # noqa: E402

NORMAL = 104  # rows of a normal hero, ruling R77
FONTS = HERE.parent.parent / "client/Assets/Art/UiKit/Resources/Looks/Plain"
INK, PAPER, SOFT, LINE = (18, 17, 20), (246, 243, 236), (112, 106, 98), (214, 207, 194)


def one(unit):
    figure = DRAW[unit]()
    bad = {k: round(float(v), 1) for k, v in figure.misses.items() if v > 3}
    if bad:
        raise SystemExit(f"{unit}: a hand or foot cannot reach its place: {bad}")
    shape = figure.shape()
    left, top, right, _ = shape.getbbox()
    if left <= 0 or top <= 0 or right >= shape.width:
        raise SystemExit(f"{unit}: runs off the paper")
    return unit, shape.crop((left, top, right, (HIGH - GROUND) * FINE + 4)), facts(figure, shape), shape.resize((shape.width // 20, shape.height // 20))


def facts(figure, shape):
    """What tests/test_outlines.py wants to know of a posed body, in rows."""
    ink = np.asarray(shape) > 127
    pieces = sum(1 for p in patches(~ink) if sum(b - a for _, a, b in p) > FINE ** 2)
    if not hasattr(figure, "at"):  # an approved figure: is all of it there?
        high, wide = figure.pixels.shape
        big = Image.new("L", shape.size, 0)
        big.paste(Image.fromarray(figure.pixels.astype(np.uint8) * 255).resize((wide * FINE, high * FINE), Image.Resampling.NEAREST),
                  ((MIDDLE - figure.x) * FINE, (HIGH - GROUND - figure.y) * FINE))
        big = np.asarray(big) > 127
        return {"approved_figure": True, "pieces": pieces, "of_the_approved": round(float((ink & big).sum() / big.sum()), 3),
                "beyond_the_approved": round(float((ink & ~big).sum() / big.sum()), 3)}
    miss = figure.misses
    a, b = figure.at["ankle.R"], figure.at["ankle.L"]
    light = 0
    for y in range(2, 40):  # from the ground up: how many rows show light between the two legs?
        ends = [int((x + MIDDLE) * FINE) for x in sorted((a[0], b[0]))]
        line = shape.crop((ends[0], round((HIGH - GROUND - y) * FINE), ends[1], round((HIGH - GROUND - y) * FINE) + 1))
        light += line.getextrema()[0] == 0
    def covered(*joints):  # how much of the line through these joints lies in the ink
        path = np.concatenate([np.linspace(figure.at[p], figure.at[q], 40) for p, q in zip(joints, joints[1:])])
        x, y = ((path[:, 0] + MIDDLE) * FINE).astype(int), ((HIGH - GROUND - path[:, 1]) * FINE).astype(int)
        return round(float(ink[y, x].mean()), 3)
    parts = {"trunk": covered("skull", "neck01", "spine03", "root")}
    for s, side in (("R", "right"), ("L", "left")):
        parts[side + " arm"] = covered("shoulder." + s, "elbow." + s, "hand." + s, "fist." + s)
        parts[side + " leg"] = covered("hip." + s, "knee." + s, "ankle." + s)
    return {"pieces": pieces, "parts": parts, "hand_misses": round(float(max(miss["hand R"], miss["hand L"])), 1), "foot_misses": round(float(max(miss["foot R"], miss["foot L"])), 2),
            "between_the_legs": light}


def most_alike(small):
    """The two shapes that cover each other most, feet on the same spot: common part by the whole of both."""
    sets = {u: np.asarray(p) > 127 for u, p in small.items()}
    best = max(((a, b, (sets[a] & sets[b]).sum() / (sets[a] | sets[b]).sum()) for a, b in combinations(sets, 2)), key=lambda x: x[2])
    return [best[0], best[1], round(float(best[2]), 3)]


def mark(path):
    data = path.read_bytes()
    return hashlib.sha256(data.replace(b"\r\n", b"\n") if path.suffix in (".py", ".json") else data).hexdigest()


def scaled(shape, normal):
    k = normal / (NORMAL * FINE)
    return shape.resize((max(1, round(shape.width * k)), max(1, round(shape.height * k))), Image.Resampling.LANCZOS)


def row(shapes, order, normal=120, gap=16):
    small = [scaled(shapes[u], normal) for u in order]
    high = max(s.height for s in small) + 2 * gap
    out, x = Image.new("L", (sum(s.width + gap for s in small) + gap, high), 0), gap
    for s in small:
        out.paste(s, (x, high - gap - s.height), s)
        x += s.width + gap
    return ImageChops.invert(out)


def sheet(shapes, told, normal=330):
    big, small = ImageFont.truetype(str(FONTS / "Grenze-800.ttf"), 62), None
    small = ImageFont.truetype(str(next(FONTS.glob("Barlow*600*.ttf"), next(FONTS.glob("Barlow*.ttf")))), 38)
    lines = [ORDER[i:i + 4] for i in range(0, 20, 4)] + [ORDER[20:]]
    cell = 1010
    wide, blocks = 4 * cell, []
    for units in lines:
        pics = [scaled(shapes[u], normal) for u in units]
        high = max(p.height for p in pics)
        block = Image.new("RGB", (wide, high + 270), PAPER)
        ink = ImageDraw.Draw(block)
        ink.line((60, high + 62, wide - 60, high + 62), fill=LINE, width=4)
        start = (4 - len(units)) * cell // 2
        for i, (u, p) in enumerate(zip(units, pics)):
            x = start + i * cell + cell // 2
            block.paste(INK, (x - p.width // 2, 60 + high - p.height), p)
            ink.text((x, high + 84), f"{ORDER.index(u) + 1}  {told[u]['name']}", font=big, fill=INK, anchor="ma")
            ink.text((x, high + 164), told[u]["short"], font=small, fill=SOFT, anchor="ma")
        blocks.append(block)
    out, y = Image.new("RGB", (wide, sum(b.height for b in blocks) + 60), PAPER), 30
    for b in blocks:
        out.paste(b, (0, y))
        y += b.height
    return out


def cards(shapes, told, folder, seed, normal=120):
    """For a judge: 'seen.png' shows each hero once with his name; 'first.png' and 'second.png' all of them again, 120 pixels high, in
    another order, looking the other way, with nothing but a number. The answers are printed, never written beside the pictures."""
    folder.mkdir(parents=True, exist_ok=True)
    font, dice = ImageFont.truetype(str(FONTS / "Grenze-800.ttf"), 30), random.Random(seed)
    def lines(units, words, size, columns, turned):
        pics = [scaled(shapes[u], size) for u in units]
        pics = [p.transpose(Image.Transpose.FLIP_LEFT_RIGHT) if turned else p for p in pics]
        wide, high = max(p.width for p in pics) + 24, max(p.height for p in pics) + 60
        out = Image.new("L", (wide * columns, high * -(-len(units) // columns)), 255)
        ink = ImageDraw.Draw(out)
        for i, (p, word) in enumerate(zip(pics, words)):
            x, y = i % columns * wide + wide // 2, i // columns * high + high - 48
            out.paste(0, (x - p.width // 2, y - p.height), p)
            ink.text((x, y + 6), word, font=font, fill=0, anchor="ma")
        return out
    learn, ask = dice.sample(ORDER, 23), dice.sample(ORDER, 23)
    lines(learn, [told[u]["name"].split()[0] for u in learn], 200, 6, False).save(folder / "seen.png")
    lines(ask[:12], [str(i + 1) for i in range(12)], normal, 6, True).save(folder / "first.png")
    lines(ask[12:], [str(i + 13) for i in range(11)], normal, 6, True).save(folder / "second.png")
    print(folder, " ".join(f"{i + 1}={told[u]['name'].split()[0]}" for i, u in enumerate(ask)))


def main():
    with ProcessPoolExecutor(4) as pool:
        drawn = list(pool.map(one, ORDER))
    shapes = {u: s for u, s, *_ in drawn}
    told = {u["id"]: u for u in json.loads((HERE / "roster.json").read_text(encoding="utf-8"))["units"]}
    if sys.argv[1:2] == ["--cards"]:
        for seed in sys.argv[4:]:
            cards(shapes, told, Path(sys.argv[2]) / seed, int(seed), int(sys.argv[3]))
        return
    row(shapes, ORDER).save(HERE / "row.png", optimize=True)
    sheet(shapes, told).quantize(32).save(HERE / "sheet.png", optimize=True)
    (HERE / "shapes").mkdir(exist_ok=True)
    for u, s in shapes.items():
        ImageChops.invert(scaled(s, 4 * NORMAL)).save(HERE / "shapes" / f"{u}.png", optimize=True)
    names = ["row.png", "sheet.png", *(f"shapes/{u}.png" for u in ORDER)]
    made_of = ["draw.py", "figure.py", "roster.json", "shapes.json", "units.py"]
    alike = most_alike({u: p for u, _, _, p in drawn})
    (HERE / "facts.json").write_text(json.dumps({
        "normal_hero_pixels": 120, "order": ORDER, "most_alike": alike, "units": {u: f for u, _, f, _ in drawn},
        "made_of": {n: mark(HERE / n) for n in made_of},
        "approved": {u: mark(HERE.parent / f"units/{u}/still/pixels/pixels.png") for u in APPROVED}, "pictures": {n: mark(HERE / n) for n in names}}, indent=1) + "\n")
    print("23 shapes, most alike:", alike)


if __name__ == "__main__":
    main()
