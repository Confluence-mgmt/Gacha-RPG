"""Two small changes by hand to finished stills, asked for after the blind judge (u01/review.md). Only colors the still has already.

u03  the pixels just inside the outline of her dark parts one or two steps lighter, so that she does not sink on dark stone
u07  four fingers over the inner rim of the shield, so that one sees who holds it

python3 art-src/units/touch_up.py u03 <still.png> <out.png>
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image

OUTLINE = (24, 20, 26)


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


def u07(pic):
    out = pic.copy()
    colors = np.unique(pic[pic[..., 3] > 0][:, :3], axis=0)
    pick = lambda want: colors[np.abs(colors.astype(int) - want).sum(axis=1).argmin()]
    line, skin, shade, shine = pick(OUTLINE), pick((226, 160, 118)), pick((184, 108, 78)), pick((244, 186, 142))
    x0, y0 = 127, 208
    for f in range(4):
        y, x = y0 + f * 5, x0 + (1 if f in (0, 3) else 0)
        out[y - 1:y + 5, x - 1:x0 + 12, :3] = line
        out[y:y + 4, x:x0 + 12, :3] = skin
        out[y, x + 1:x0 + 11, :3] = shine
        out[y + 3, x:x0 + 12, :3] = shade
        out[[y, y + 3], x, :3] = line
    return out


if __name__ == "__main__":
    unit, source, target = sys.argv[1:4]
    if Path(target).exists(): sys.exit(f"{target} is there already")
    Image.fromarray({"u03": u03, "u07": u07}[unit](np.asarray(Image.open(source).convert("RGBA")))).save(target)
