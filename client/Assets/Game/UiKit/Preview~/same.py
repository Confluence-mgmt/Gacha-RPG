#!/usr/bin/env python3
"""Does our preview draw the same as Unity? The pages of parts show the same things on both sides, so their boxes are held against each other.

  python3 same.py <captures of Unity> <captures of preview.mjs>       the folders with parts-1, parts-2 and so on. Needs pillow and numpy

Unity's are the artifact "pictures" of a run on main. Ours: the test PiecesForThePreview, then  node preview.mjs shots <folder> Plain '^parts-'
Of the same commit, or what was changed in between is found too. T-272, 1 January 2027: 233 of 1,884 boxes were more than 6 of 255 apart before light was mixed as light, 18 of 1,444 after."""
import json, sys
from pathlib import Path
import numpy as np
from PIL import Image

MOST = 6    # so far apart may the middle of a box be, of 255. The edges of letters and signs make up to 5


def blocks(path):
    """In squares of 8 pixels: half a pixel more to the left is no difference."""
    with Image.open(path) as im: return np.asarray(im.convert("RGB").resize((im.width // 8, im.height // 8), Image.Resampling.BOX)).astype(float)


def main(theirs, ours):
    found, boxes = [], 0
    for folder in sorted(ours.glob("parts-*/*-normal")):
        other = theirs / folder.relative_to(ours)
        if not (other / "bare.png").is_file(): continue
        a, b = blocks(other / "bare.png"), blocks(folder / "bare.png")
        if a.shape != b.shape: continue     # the tall phone has two sizes
        apart = np.abs(a - b).max(-1)
        for e in json.loads((folder / "layout.json").read_text(encoding="utf-8"))["elements"]:
            if e["kind"] != "box": continue
            x, y, w, h = (v / 8 for v in e["rect"])
            part = apart[max(0, int(y) + 1):int(y + h), max(0, int(x) + 1):int(x + w)]
            if part.size <= 4: continue
            boxes += 1
            if part.mean() > MOST: found.append((part.mean(), f"{folder.parent.name} {folder.name} {e['id']}"))
    for much, where in sorted(found, reverse=True): print(f"  {much:5.1f}  {where}")
    print(f"same: {boxes} boxes, {len(found)} are more than {MOST} of 255 apart")
    return 0 if boxes and not found else 1


if __name__ == "__main__":
    if len(sys.argv) != 3: sys.exit(__doc__)
    sys.exit(main(Path(sys.argv[1]), Path(sys.argv[2])))
