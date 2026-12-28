"""Brings the painted effects of the film into the app: python3 painted.py <a whole pack of tools/art/post/run.sh motion>
Copies the atlases of the effects as they are and writes painted.json: where each picture lies, and how much there is in each of 16 x 16 parts
of it, for the limits of light (a texture cannot be read on the phone). Run it in the environment of tools/art/post."""
import base64
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

OUT = Path(__file__).resolve().parents[3] / "Art/Effects/Resources/PaintedEffects/fire"
FINE, FROM, TO = 16, .40, .62  # the same three stand in PaintedBook.cs


def coarse(p):
    """Straight alpha -> for each part, the highest row first: how much of the bright heart is there, how much of the rest, and the light of both."""
    c, a = p[..., :3].astype("f4") / 255, p[..., 3].astype("f4") / 255
    h = np.clip((c @ np.float32([.35, .45, .2]) - FROM) / (TO - FROM), 0, 1)
    h = h * h * (3 - 2 * h)
    light = np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4) @ np.float32([.2126, .7152, .0722])
    all_ = np.dstack([h * a, (1 - h) * a, h * a * light, (1 - h) * a * light])
    rows, columns = [np.linspace(0, n, FINE + 1).astype(int) for n in p.shape[:2]]
    # A part of a small stone can be less than a pixel wide.
    cell = lambda r, k: all_[rows[r]:max(rows[r + 1], rows[r] + 1), columns[k]:max(columns[k + 1], columns[k] + 1)].mean((0, 1))
    return np.ceil(np.float32([[cell(r, k) for k in range(FINE)] for r in range(FINE)]) * 255 - .001).astype("u1")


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
    for i, n in enumerate(names): (OUT / f"painted_{i}.png").write_bytes((pack / n).read_bytes())
    pages = [[a.shape[1], a.shape[0]] for a in atlases]
    (OUT / "painted.json").write_text('{\n "pages": ' + json.dumps(pages) + ',\n "pictures": [\n' + ",\n".join(rows) + "\n ]\n}\n")
    print(f"painted: {len(rows)} pictures, {len(names)} atlases, {parts['mb']['effects']} MB on the phone")


main(Path(sys.argv[1]))
