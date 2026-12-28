"""Brings the painted effects of the film into the app: python3 painted.py <a whole pack of tools/art/post/run.sh motion>
Copies the atlases of the effects, with the color of the edge under the clear pixels beside it (else the edge gets dark), and writes painted.json: where each picture lies, and how much there is in each of 16 x 16 parts
of it, for the limits of light (a texture cannot be read on the phone). Run it in the environment of tools/art/post."""
import base64
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

OUT = Path(__file__).resolve().parents[3] / "Art/Effects/Resources/PaintedEffects/fire"
FINE, RIM = 16, (.34, .46, .74, .86)  # the same stand in PaintedBook.cs and in Effects.shader


def coarse(p):
    """Straight alpha -> for each part, the highest row first: how much of the burning rim is there, how much of the rest, and the light of both."""
    c, a = p[..., :3].astype("f4") / 255, p[..., 3].astype("f4") / 255
    light = c @ np.float32([.35, .45, .2])
    step = lambda low, high: (lambda t: t * t * (3 - 2 * t))(np.clip((light - low) / (high - low), 0, 1))
    h = step(*RIM[:2]) * (1 - step(*RIM[2:]))
    light = np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4) @ np.float32([.2126, .7152, .0722])
    all_ = np.dstack([h * a, (1 - h) * a, h * a * light, (1 - h) * a * light])
    rows, columns = [np.linspace(0, n, FINE + 1).astype(int) for n in p.shape[:2]]
    # A part of a small stone can be less than a pixel wide.
    cell = lambda r, k: all_[rows[r]:max(rows[r + 1], rows[r] + 1), columns[k]:max(columns[k + 1], columns[k] + 1)].mean((0, 1))
    return np.ceil(np.float32([[cell(r, k) for k in range(FINE)] for r in range(FINE)]) * 255 - .001).astype("u1")


def bleed(p):
    """The color of what is beside them for clear pixels, four pixels wide: the phone mixes them with it, and packs 6 x 6 of them together."""
    c, there = p[..., :3].astype("f4"), p[..., 3] > 0
    for _ in range(4):
        n, s = np.zeros(there.shape, "f4"), np.zeros_like(c)
        for y, x in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            t = np.roll(there, (y, x), (0, 1)); n += t; s += np.roll(c, (y, x), (0, 1)) * t[..., None]
        new = ~there & (n > 0)
        c[new] = s[new] / n[new][:, None]; there = there | new
    return Image.fromarray(np.dstack([c.round().astype("u1"), p[..., 3]]))


def main(pack):
    parts = json.loads((pack / "motion_parts.json").read_text())
    names = [n for n in parts["atlases"] if n.startswith("motion_effects_")]
    atlases = [np.asarray(Image.open(pack / n).convert("RGBA")) for n in names]
    rows = []
    for name, pictures in parts["effects"].items():
        for i, p in enumerate(pictures):
            x, y, w, h = p["rect"]
            text = base64.b64encode(coarse(atlases[p["atlas"]][y:y + h, x:x + w]).tobytes()).decode()
            rows.append("  " + json.dumps({"name": name, "at": i, "page": p["atlas"], "rect": p["rect"], "offset": p["offset"], "size": p["size"], "parts": text}))
    OUT.mkdir(parents=True, exist_ok=True)
    for i, n in enumerate(names): bleed(atlases[i]).save(OUT / f"painted_{i}.png", optimize=True)
    pages = [[a.shape[1], a.shape[0]] for a in atlases]
    (OUT / "painted.json").write_text('{\n "pages": ' + json.dumps(pages) + ',\n "pictures": [\n' + ",\n".join(rows) + "\n ]\n}\n")
    print(f"painted: {len(rows)} pictures, {len(names)} atlases, {parts['mb']['effects']} MB on the phone")


main(Path(sys.argv[1]))
