"""Writes Tests/Logic/silhouettes.json from the finished figures: python3 -I client/Assets/Game/BattleView/Tests/silhouettes.py
One line for each row of cells, a cell is 4 x 4 pixels of the art, a hex digit has 4 cells. "x" and "y" say where the first cell lies, seen from the
feet. FieldTests.NobodyIsCutOff puts them beside each other. Needs Pillow, and first: git lfs pull --include "art-src/units/*/still/pixels/pixels.png"."""
import json
from pathlib import Path
from PIL import Image

HERE = Path(__file__).resolve().parent
UNITS = next(p for p in HERE.parents if (p / "art-src").is_dir()) / "art-src/units"
CELL = 4
out = {}
for file in sorted(UNITS.glob("*/figure.json")):
    say = json.loads(file.read_text(encoding="utf-8"))
    solid = Image.open(file.parent / "still/pixels/pixels.png").convert("RGBA").getchannel("A").point(lambda a: 255 * (a > 127))
    left, top, right, bottom = solid.getbbox()
    wide = -(-(right - left) // (4 * CELL)) * 4
    rows = []
    for y in range(top, bottom, CELL):
        bits = 0
        for x in range(wide):
            cell = solid.crop((left + x * CELL, y, left + (x + 1) * CELL, y + CELL))
            bits = bits * 2 + (cell.histogram()[255] * 2 >= CELL * CELL)
        rows.append(f"{bits:0{wide // 4}x}")
    crown = say.get("crown", [say["feet"][0]])[0] - say["feet"][0]
    out[file.parent.name] = {"x": left - say["feet"][0], "y": top - say["feet"][1], "right": right - say["feet"][0], "head": crown, "cells": rows}
(HERE / "Logic/silhouettes.json").write_text(json.dumps(out, indent=1) + "\n", encoding="utf-8")
