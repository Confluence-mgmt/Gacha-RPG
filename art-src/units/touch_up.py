"""A small change by script to a finished still, asked for after the blind judge (u01/review.md). Only colors the still has already.

u03  the pixels just inside the outline of her dark parts one or two steps lighter, so that she does not sink on dark stone

python3 art-src/units/touch_up.py u03 <still.png> <out.png>
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image

def light(c): return np.asarray(c, float)[..., :3] @ (.299, .587, .114)


def edge(pic):
    """Pixels one step inside the outline: opaque, beside a pixel of the outline that touches the clear ground."""
    seen = np.pad(pic[..., 3] > 0, 1)
    near = lambda m: m[:-2, 1:-1] | m[2:, 1:-1] | m[1:-1, :-2] | m[1:-1, 2:]
    rim = seen[1:-1, 1:-1] & near(~seen)
    return seen[1:-1, 1:-1] & ~rim & near(np.pad(rim, 1))


def u03(pic):
    out = pic.copy()
    colors = np.unique(pic[pic[..., 3] > 0][:, :3], axis=0)
    greys = np.array(sorted((c for c in colors if int(max(c)) - int(min(c)) < 26 and 60 < light(c) < 130), key=light))
    dark = (np.ptp(pic[..., :3].astype(int), axis=2) < 26) & (light(pic) < 60) & edge(pic)
    dark[:, 175:] = False  # The sword has an edge of its own.
    where = np.argwhere(dark)
    for y, x in where: out[y, x, :3] = greys[min(len(greys) - 1, 1 if light(pic[y, x]) < 36 else 2)]
    print(len(where), "pixels lighter, greys", greys[:3].tolist())
    return out


if __name__ == "__main__":
    _, source, target = sys.argv[1:4]
    if Path(target).exists(): sys.exit(f"{target} is there already")
    Image.fromarray(u03(np.asarray(Image.open(source).convert("RGBA")))).save(target)
