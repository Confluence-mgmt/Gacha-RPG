"""Puts one layer of a painting into the app: a picture of 1500 and its line in showcase.json. A step without a line keeps the cut-in that everybody has.
usage: app.py <unit> <arts|true|super> <layer> <source.png> <face x> <face y> [moves]
  layer  figure, or back, fire, figure, blade: call it once for each, from the back to the front. The same name again takes the place of the old one
  face   its middle, from the top left, 0 to 1. The same for all layers of a step
  moves  so far the layer may go against the one behind it, in pixels of 2048 (showcase.md, "Layers for the app"). 10 when left out
Only pictures that the person has approved (R95, R97). Then write the picture into asset.json of the unit."""
import json, sys
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[3]
REFUSED = ("showcase_super/", *(f"showcase_super_{n}/" for n in range(2, 10)), "showcase_super_layer", "showcase_super_10/level-0-1", "showcase_super_10/level-0-2", "showcase_true_3", "showcase_true_layer")  # R95, R96, docs/ART_NORTH_STAR.md, "The measure", and T-263
SIDE, FINE = 1500, 16


def bleed(pic):
    """Under clear pixels the colour of the nearest ones, or a dark rim shows when the glass mixes neighbours."""
    color, there = pic[..., :3].copy(), pic[..., 3] > 8
    for _ in range(12):
        grown, count = np.zeros_like(color), np.zeros(there.shape)
        for axis, way in ((0, 1), (0, -1), (1, 1), (1, -1)):
            near = np.roll(there, way, axis)
            grown += np.roll(color, way, axis) * near[..., None]; count += near
        new = ~there & (count > 0)
        color[new] = grown[new] / count[new][:, None]; there |= new
    color[~there] = 0
    return np.dstack([color, pic[..., 3]])


def light(pic):
    """How much of each place is there, and how much light it brings (WCAG), the lowest row first, two digits each."""
    c = pic[..., :3] / 255; c = np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
    alpha = pic[..., 3] / 255; lum = (c @ (.2126, .7152, .0722)) * alpha; edges = np.linspace(0, len(pic), FINE + 1).round().astype(int)
    out = []
    for row in range(FINE - 1, -1, -1):
        for col in range(FINE):
            spot = np.s_[edges[row]:edges[row + 1], edges[col]:edges[col + 1]]
            out += [alpha[spot].mean(), lum[spot].mean()]
    return "".join(f"{round(float(v) * 255):02x}" for v in out)


def small(pic):
    """A layer as it goes into the app. Colour and clearness are made smaller together, so that nothing clear mixes in."""
    full = bleed(np.asarray(pic).astype(float)); a = full[..., 3:] / 255
    parts = [np.asarray(Image.fromarray(p.astype("f4")).resize((SIDE, SIDE), Image.LANCZOS)) for p in np.moveaxis(np.dstack([full[..., :3] * a, a * 255]), 2, 0)]
    alpha = np.clip(parts[3], 0, 255); color = np.clip(np.dstack(parts[:3]) / np.maximum(alpha / 255, 1e-3)[..., None], 0, 255)
    return bleed(np.dstack([color, np.where(alpha < 2, 0, alpha)])).round().astype(np.uint8)


def write(file, unit, book):
    """One line for each layer, so that a change can be read."""
    steps = [f' "{s}": {{' + "".join(f"{json.dumps(k)}: {json.dumps(v)}, " for k, v in book[s].items() if k != "layers") + '"layers": [\n' + ",\n".join("  " + json.dumps(l) for l in book[s]["layers"]) + "]}" for s in ("arts", "true", "super") if s in book]
    file.write_text(f'{{"unit": "{unit}",\n' + ",\n".join(steps) + "\n}\n")


def main(unit, step, layer, source, x, y, moves=10):
    if step not in ("arts", "true", "super"): sys.exit("the step is arts, true or super")
    source = Path(source).resolve().relative_to(ROOT).as_posix()
    if any(word in source for word in REFUSED): sys.exit(f"{source} is refused (R95, R96): it goes nowhere")
    pic = Image.open(ROOT / source).convert("RGBA")
    if pic.width != pic.height: sys.exit("a painting is a square")
    done = small(pic)
    home = ROOT / f"client/Assets/Art/Units/{unit}/Resources/Showcase/{unit}"; home.mkdir(parents=True, exist_ok=True)
    name = f"showcase_{step}_{layer}"; Image.fromarray(done, "RGBA").save(home / f"{name}.png", optimize=True)
    file = home / "showcase.json"; book = json.loads(file.read_text()) if file.exists() else {"unit": unit}
    line = {"file": name, "from": source, "moves": round(float(moves) / 2048, 5), "light": light(done.astype(float))}
    layers = book.get(step, {}).get("layers", []); at = next((i for i, l in enumerate(layers) if l["file"] == name), len(layers)); layers[at:at + 1] = [line]
    book[step] = {**book.get(step, {}), "face": [float(x), float(y)], "layers": layers}
    write(file, unit, book)


if __name__ == "__main__":
    if len(sys.argv) not in (7, 8): sys.exit(__doc__)
    main(*sys.argv[1:])
