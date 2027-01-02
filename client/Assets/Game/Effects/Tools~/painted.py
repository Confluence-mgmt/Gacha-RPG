"""Brings the painted effects of the film into the app: python3 painted.py <a whole pack of tools/art/post/run.sh motion>
Copies the atlases of the effects, with what the storm shows of each pixel in the alpha, and with the color of the edge under the clear pixels beside it (else the edge gets dark), and writes painted.json: where each picture lies, and how much there is in each of 16 x 16 parts
of it, for the limits of light (a texture cannot be read on the phone). Run it in the environment of tools/art/post."""
import base64
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

OUT = Path(__file__).resolve().parents[3] / "Art/Effects/Resources/PaintedEffects/fire"
FINE, RIM, EDGE = 16, (.34, .46, .74, .86), .7  # the same stand in PaintedBook.cs and in Effects.shader

# The other lights in which the fire is shown: plain, storm and deep for each element, from the darkest to the lightest. None is white (R87).
# Storm and deep of the fire are TONES in tools/motion/links.py. The game reads them from painted.json.
LIGHTS = [
    ["#141416", "#4a4a50", "#94949c", "#d2d2d6"],
    ["#0d0210", "#26040f", "#5c0a0c", "#c22c0a"],
    ["#1c0206", "#7a0a08", "#c8240a", "#ffa030"],
    ["#020c20", "#0c3f86", "#2590dc", "#9be4f6"],
    ["#040814", "#0a1c44", "#10407c", "#1c78b8"],
    ["#030a22", "#0a2f78", "#1a6fc4", "#6fd0f0"],
    ["#06160c", "#0f5a2c", "#36b058", "#c8f0a4"],
    ["#030c07", "#0b2c18", "#1a5c30", "#3a9c50"],
    ["#04140a", "#0c4622", "#248a44", "#86dc80"],
    ["#1c1406", "#866414", "#dcb440", "#fbeaa4"],
    ["#141008", "#3c3012", "#7c6424", "#c49c3a"],
    ["#1c1204", "#6c4a10", "#c08c28", "#f4d878"],
    ["#0c0418", "#441474", "#8c34cc", "#dca0f4"],
    ["#08030f", "#200a3a", "#441668", "#7c2cae"],
    ["#10041c", "#380e5e", "#7424b0", "#c880ec"],
]


def blur(m, wide):
    """A soft mean over so many pixels each way, three boxes after each other."""
    for _ in range(3):
        for axis in (0, 1):
            pad = [(0, 0)] * m.ndim; pad[axis] = (wide + 1, wide)
            s = np.cumsum(np.pad(m, pad, mode="edge"), axis, dtype="f8")
            n = m.shape[axis]
            m = ((np.take(s, range(2 * wide + 1, n + 2 * wide + 1), axis) - np.take(s, range(n), axis)) / (2 * wide + 1)).astype("f4")
    return m


def step(low, high, v):
    v = np.clip((v - low) / (high - low), 0, 1)
    return v * v * (3 - 2 * v)


def looks(p):
    """The lightness as the eye has it, and how much of each pixel is burning rim."""
    light = p[..., :3].astype("f4") / 255 @ np.float32([.35, .45, .2])
    return light, step(*RIM[:2], light) * (1 - step(*RIM[2:], light))


def storm(p, at):
    """What the storm shows of each pixel, for the alpha: up to EDGE how light it is there, by the drawing in it and not flat, and above that the thin bright edge that runs along all that is
    solid. As toned() in tools/motion/play.py, which draws it at half the size: so its soft means are twice as wide here."""
    a = p[..., 3].astype("f4") / 255
    light = looks(p)[0]
    if at < 4:
        apart = np.abs(light * (a > 0) - blur(light * (a > 0), 4))
        light = np.clip(light * (.72 + .09 * at), 0, 1) * (.55 + .45 * np.clip(blur(apart, 1) * 6, 0, 1))
    solid = np.clip((a - .42) * 5, 0, 1)
    edge = np.clip(1 - np.abs(blur(solid, 2) - .52) * 4.2, 0, 1) * solid * (1 if at < 5 else max(.15, 1 - (at - 4) * .22))
    return np.where(edge > .05, EDGE + (1 - EDGE) * edge, np.clip(light, 0, 1) * EDGE)


def packed(p, at):
    """The first quarter of the alpha is the soft edge of the picture, the rest what the storm shows there."""
    a = p[..., 3].astype("f4") / 255
    return np.dstack([p[..., :3], np.where(a > 0, np.ceil((np.clip(a * 2, 0, 1) * .25 + storm(p, at) * np.clip(a * 2, 0, 1) * .75) * 255 - .001), 0).astype("u1")])


def coarse(p):
    """For each part, the highest row first: how much of the burning rim is there, how much of the rest, and the light of both. In half steps of what one byte can say."""
    c, there = p[..., :3].astype("f4") / 255, np.clip(p[..., 3].astype("f4") / 255 * 4, 0, 1)
    rim = looks(p)[1]
    light = np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4) @ np.float32([.2126, .7152, .0722])
    rows, columns = [np.linspace(0, n, FINE + 1).astype(int) for n in p.shape[:2]]
    all_ = np.dstack([rim * there, (1 - rim) * there, rim * there * light, (1 - rim) * there * light])
    # A part of a small stone can be less than a pixel wide.
    cell = lambda r, k: all_[rows[r]:max(rows[r + 1], rows[r] + 1), columns[k]:max(columns[k + 1], columns[k] + 1)].mean((0, 1))
    parts = np.float32([[cell(r, k) for k in range(FINE)] for r in range(FINE)])
    return np.ceil(np.minimum(parts / 2, 1) * 255 - .001).astype("u1")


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
    atlases = [np.array(Image.open(pack / n).convert("RGBA")) for n in names]
    rows = []
    for pictures in parts["effects"].values():
        for at, p in enumerate(pictures):
            x, y, w, h = p["rect"]
            atlases[p["atlas"]][y:y + h, x:x + w] = packed(atlases[p["atlas"]][y:y + h, x:x + w], at)
    for name, pictures in parts["effects"].items():
        for i, p in enumerate(pictures):
            x, y, w, h = p["rect"]
            text = base64.b64encode(coarse(atlases[p["atlas"]][y:y + h, x:x + w]).tobytes()).decode()
            rows.append("  " + json.dumps({"name": name, "at": i, "page": p["atlas"], "rect": p["rect"], "offset": p["offset"], "size": p["size"], "parts": text}))
    OUT.mkdir(parents=True, exist_ok=True)
    for i, n in enumerate(names): bleed(atlases[i]).save(OUT / f"painted_{i}.png", optimize=True)
    pages = [[a.shape[1], a.shape[0]] for a in atlases]
    (OUT / "painted.json").write_text('{\n "pages": ' + json.dumps(pages) + ',\n "lights": [\n' + ",\n".join("  " + json.dumps(light) for light in LIGHTS) + '\n ],\n "pictures": [\n' + ",\n".join(rows) + "\n ]\n}\n")
    print(f"painted: {len(rows)} pictures, {len(names)} atlases, {parts['mb']['effects']} MB on the phone")


main(Path(sys.argv[1]))
