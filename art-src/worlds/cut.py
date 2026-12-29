"""A bought sheet into single drawings, each alone on a picture of 2048 and in the same step of the pixel grid, for tools/art/post/run.sh grid (T-241).

  python3 -I art-src/worlds/cut.py sheet.png folder rows|sides|four name ...     - leaves one out

Which part belongs to which drawing: by the middle of the part. What is small and lies beside a large part goes with that one. It runs with the Python of tools/art/post:
~/.cache/gacha-rpg-art-post/*/bin/python (numpy, pillow, OpenCV).
"""
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

LARGE = 2048
PLACES = {"rows": lambda x, y: int(y > LARGE / 2), "sides": lambda x, y: int(x > LARGE / 2), "four": lambda x, y: 2 * int(y > LARGE / 2) + int(x > LARGE / 2)}


def main(sheet, folder, how, *names):
    picture = np.array(Image.open(sheet).convert("RGB")).astype(int)
    if picture.shape != (LARGE, LARGE, 3): raise SystemExit(f"{sheet}: {picture.shape}, not {LARGE} x {LARGE}")
    behind = np.median(np.concatenate([picture[0], picture[-1], picture[:, 0], picture[:, -1]]), axis=0)
    drawn = np.abs(picture - behind).sum(2) > 90
    # Six pixels are less than one cell: parts that nearly touch are one.
    cross = cv2.getStructuringElement(cv2.MORPH_CROSS, (3, 3))
    many, parts = cv2.connectedComponents(cv2.dilate(drawn.astype(np.uint8), cross, iterations=6), connectivity=4)
    many -= 1
    size = np.bincount(parts[drawn], minlength=many + 1)[1:]
    middle = lambda i: np.argwhere(drawn & (parts == i)).mean(0)
    large = [i + 1 for i in range(many) if size[i] >= 20_000]
    middles = {i: middle(i) for i in large}
    owner = {i: PLACES[how](x, y) for i, (y, x) in middles.items()}
    if sorted(owner.values()) != sorted(set(owner.values())): print("two large parts in one place: look whether they are one drawing")
    for i in range(1, many + 1):
        if i in owner or size[i - 1] < 300: continue
        y, x = middle(i)
        near = [(np.min(np.hypot(*(np.argwhere(drawn & (parts == j))[::50] - (y, x)).T)), j) for j in large]
        if near and min(near)[0] < 160: owner[i] = owner[min(near)[1]]
        else: print(f"left out: {int(size[i - 1])} pixels at {x:.0f}, {y:.0f}")
    Path(folder).mkdir(parents=True, exist_ok=True)
    for place, name in enumerate(names):
        if name == "-": continue
        mine = np.isin(parts, [i for i, at in owner.items() if at == place])
        if not mine.any(): raise SystemExit(f"{name}: there is nothing")
        y, x = np.nonzero(mine & drawn)
        if min(x.min(), y.min()) < 8 or max(x.max(), y.max()) > LARGE - 9: print(f"{name}: touches the border")
        # Whole steps of the grid, so that its lines stay where they were.
        down, right = (LARGE // 2 - (y.min() + y.max()) // 2) // 8 * 8, (LARGE // 2 - (x.min() + x.max()) // 2) // 8 * 8
        rows, columns = np.nonzero(mine)
        out = np.full((LARGE, LARGE, 3), behind, np.uint8)
        kept = (rows + down >= 0) & (rows + down < LARGE) & (columns + right >= 0) & (columns + right < LARGE)
        out[rows[kept] + down, columns[kept] + right] = picture[rows[kept], columns[kept]]
        Image.fromarray(out).save(Path(folder) / f"{name}.png")
        print(name, "cells wide and high", (x.max() - x.min() + 1) / 8, (y.max() - y.min() + 1) / 8)


if __name__ == "__main__": main(*sys.argv[1:])
