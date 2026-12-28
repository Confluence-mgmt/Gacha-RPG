"""Brings the painted effects of the film into the app: python3 painted.py <a whole pack of tools/art/post/run.sh motion>
Copies the atlases of the effects, with the order in which its pixels come in the alpha, and with the color of the edge under the clear pixels beside it (else the edge gets dark), and writes painted.json: where each picture lies, and how much there is in each of 16 x 16 parts
of it, for the limits of light (a texture cannot be read on the phone). Run it in the environment of tools/art/post."""
import base64
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

OUT = Path(__file__).resolve().parents[3] / "Art/Effects/Resources/PaintedEffects/fire"
FINE, RIM, HARD = 16, (.34, .46, .74, .86), 6  # the same stand in PaintedBook.cs and in Effects.shader

# The other lights in which the fire is shown: plain, storm and deep for each element, from the darkest to the lightest. None is white (R87).
# Storm and deep of the fire are TONES in tools/motion/links.py. The game reads them from painted.json.
LIGHTS = [
    ["#141416", "#4a4a50", "#94949c", "#d2d2d6"],
    ["#0d0210", "#26040f", "#5c0a0c", "#c22c0a"],
    ["#1c0206", "#7a0a08", "#c8240a", "#ffa030"],
    ["#020c20", "#0c3f86", "#2590dc", "#9be4f6"],
    ["#040814", "#0a1c44", "#10407c", "#1c78b8"],
    ["#030a22", "#0a2f78", "#1a6fc4", "#6fd0f0"],
    ["#120a04", "#5a3812", "#b07a28", "#ecd078"],
    ["#0c0804", "#2c1c0c", "#5c3c16", "#9c6a22"],
    ["#140a04", "#4c2c10", "#9a5e1e", "#e0b050"],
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


def strokes(m):
    """Lines by chance that run as the flames of the picture do: along what is alike in it."""
    down, right = np.gradient(blur(m, 2))
    wide = max(3, min(m.shape) // 14)
    twice = np.arctan2(blur(2 * right * down, wide), blur(right * right - down * down, wide)) / 2 + np.pi / 2
    y, x = np.mgrid[:m.shape[0], :m.shape[1]].astype("f4")
    chance, all_ = blur(np.random.default_rng(7).normal(size=m.shape).astype("f4"), 1), np.zeros_like(m)
    for way in (1, -1):
        nowY, nowX, wasY, wasX = y.copy(), x.copy(), way * np.sin(twice), way * np.cos(twice)
        for _ in range(20):
            at = np.clip(nowY, 0, m.shape[0] - 1).astype(int), np.clip(nowX, 0, m.shape[1] - 1).astype(int)
            all_ += chance[at]
            goY, goX = np.sin(twice[at]), np.cos(twice[at])
            same = np.where(goY * wasY + goX * wasX < 0, -1, 1)
            wasY, wasX = goY * same, goX * same
            nowY += wasY * 1.5; nowX += wasX * 1.5
    return (all_ - all_.mean()) / all_.std()


def order(p):
    """Writes into the alpha which pixel comes first when there may be less of a picture: it gets holes and does not get thin, for thin fire is mist. The lightest
    ones of what lies round about come first, so that any share of the picture is there in each place. A quarter of the numbers is the soft edge."""
    a = p[..., 3].astype("f4") / 255
    light, rim = looks(p)
    light = light + strokes(light * a) * .07  # broad flat color comes in strokes
    wide, first = max(2, min(p.shape[:2]) // 30), np.zeros_like(a)
    for band in (rim, 1 - rim):
        there = band * a + 1e-5
        n = blur(there, wide)
        mean = blur(light * there, wide) / n
        far = np.sqrt(np.maximum(blur((light - mean) ** 2 * there, wide) / n, 1e-6))
        near, at = (light - mean) / far, there > .02
        rank = np.zeros_like(a); rank[at] = near[at].argsort().argsort() / max(1, at.sum() - 1)  # evenly between 0 and 1
        # And evenly round about each pixel too: a third of the pixels there have the first third of the numbers, so a third of the fire is a third everywhere.
        marks = np.linspace(0, 1, 33)
        less = np.stack([blur(there * (rank <= m), wide) / n for m in marks])
        k = np.clip((rank * 32).astype(int), 0, 31); part = rank * 32 - k
        rank = np.clip(np.take_along_axis(less, k[None], 0)[0] * (1 - part) + np.take_along_axis(less, k[None] + 1, 0)[0] * part, 0, 1)
        first += band * rank
    return np.dstack([p[..., :3], np.ceil((np.clip(a * 2, 0, 1) * .25 + first * a * .75) * 255 - .001).astype("u1")])


def shown(alpha, share):
    """Effects.shader, how much of a pixel there is."""
    return np.clip(alpha * 4, 0, 1) * np.clip((np.clip((alpha - .25) / .75, 0, 1) - 1 + share) * HARD + .5, 0, 1) * min(1, share * 8)


def coarse(p):
    """For each part, the highest row first: how much of the burning rim is there, how much of the rest, and the light of both. If a share of a picture has more than its share
    of that, the most of it. In half steps of what one byte can say."""
    c, a = p[..., :3].astype("f4") / 255, p[..., 3].astype("f4") / 255
    rim = looks(p)[1]
    light = np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4) @ np.float32([.2126, .7152, .0722])
    rows, columns = [np.linspace(0, n, FINE + 1).astype(int) for n in p.shape[:2]]
    most = np.zeros((FINE, FINE, 4), "f4")
    for share in (.1, .25, .4, .6, .8, 1):
        s = shown(a, share) / share
        all_ = np.dstack([rim * s, (1 - rim) * s, rim * s * light, (1 - rim) * s * light])
        # A part of a small stone can be less than a pixel wide.
        cell = lambda r, k: all_[rows[r]:max(rows[r + 1], rows[r] + 1), columns[k]:max(columns[k + 1], columns[k] + 1)].mean((0, 1))
        most = np.maximum(most, np.float32([[cell(r, k) for k in range(FINE)] for r in range(FINE)]))
    return np.ceil(np.minimum(most / 2, 1) * 255 - .001).astype("u1")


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
    for p in (p for pictures in parts["effects"].values() for p in pictures):
        x, y, w, h = p["rect"]
        atlases[p["atlas"]][y:y + h, x:x + w] = order(atlases[p["atlas"]][y:y + h, x:x + w])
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
