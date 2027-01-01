"""Kaeda's bought showcases (T-263, ruling R121) as the app wants them: cut off the flat blue ground, with a light along the blade and a shape of light behind her.
No model paints here, and the painted picture itself is not changed: our light is a layer of its own over it.
usage: bought.py true        writes the pictures, their lines in showcase.json and the record in asset.json"""
import hashlib, json, sys, uuid
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).parent))
from app import ROOT, light, small, write
from heroes import aura

HOME = ROOT / "client/Assets/Art/Units/u01/Resources/Showcase/u01"
# In pixels of the painting, 2048 wide. blade: its flat below the guard. hem: where the coat flies out of the painting it ends in a drawn hem: from, over, to.
# room: (how large she stands in the picture of the app, how far from its top). Below her it is clear: the app hides that part behind the bar of the name (T-264),
# and so the blade is seen over it. face and sign as shares of the painting. sign: well down the blade, for what lies above it is never hidden (Framed in ShowcaseShow).
STEPS = {"true": dict(source="art-src/units/u01/still/showcase_true_4/level-0-1/generated.png", face=(.424, .25), sign=(.43, .84), near=1.25, room=(.72, .01),
                      blade=[(783, 1320), (985, 1320), (991, 2048), (781, 2048)], hem=[(1905, 1288), (2085, 1330), (1935, 1548)])}
GROUND_MOST = .002  # of her outline may still be bluer than she is anywhere


def cut(pic):
    """(colour, how much is there 0 to 1). Nothing on her is blue, so how much bluer than its other colours a pixel is says how much ground is in it."""
    ground = np.median(pic[:40, :40].reshape(-1, 3), axis=0); full = ground[2] - ground[:2].max()
    over = pic[..., 2] - pic[..., :2].max(-1)
    there = 1 - np.clip((over - 14) / (full * .9 - 14), 0, 1)
    color = np.clip((pic - (1 - there[..., None]) * ground) / np.maximum(there, .06)[..., None], 0, 255)
    # The last shine of the ground: near the outline no colour is bluer than it is green. Violet hair is what one would see.
    near = cv2.dilate((there < .98).astype("u1"), np.ones((23, 23), "u1")) > 0
    color[..., 2] = np.where(near, np.minimum(color[..., 2], color[..., 1] + 6), color[..., 2])
    return color, np.where(there < .04, 0, there)


def ground_left(rgba):
    """Share of the outline where the blue ground still shows: violet or blue, on whatever lies behind her."""
    a = rgba[..., 3]; c = rgba[..., :3].astype("f4"); inside = cv2.distanceTransform((a > 24).astype("u1"), cv2.DIST_L2, 5); outline = (inside > 0) & (inside < 6)
    return float(((c[..., 2] - c[..., 1] > 24) & (c[..., 2] > 60))[outline].mean()) if outline.any() else 0.0


def hemmed(color, there, hem):
    """The coat flies out of the painting. Neither a knife's cut nor a blur: a rounded hem with the same dark line as the rest of her."""
    a, over, b = (np.array(p, float) for p in hem); t = np.linspace(0, 1, 80)[:, None]; curve = (1 - t) ** 2 * a + 2 * t * (1 - t) * over + t ** 2 * b
    side = there.shape[1]; beyond = np.vstack([curve, [[side + 9, b[1]], [side + 9, a[1] - 90], [a[0], a[1] - 90]]]); fine = 4
    gone = np.zeros((side, side), "u1"); cv2.fillPoly(gone, [np.round(beyond * 2 ** fine).astype("i4")], 255, cv2.LINE_AA, fine)
    line = np.zeros((side, side), "u1"); cv2.polylines(line, [np.round(curve * 2 ** fine).astype("i4")], False, 255, 3, cv2.LINE_AA, fine)
    ink = (line / 255. * (there > .5))[..., None]; color = color * (1 - ink) + np.array((38, 24, 30.)) * ink
    return color, there * np.maximum(1 - gone / 255., ink[..., 0])


def roomy(pic, room):
    """She in a clear picture of the same size, smaller, with room below her."""
    side = pic.shape[0]; large, top = (round(v * side) for v in room); a = pic[..., 3:] / 255
    parts = cv2.resize(np.dstack([pic[..., :3] * a, a]).astype("f4"), (large, large), interpolation=cv2.INTER_AREA); out = np.zeros((side, side, 4), "f8"); left = (side - large) // 2
    out[top:top + large, left:left + large] = np.dstack([parts[..., :3] / np.maximum(parts[..., 3:], 1e-3), parts[..., 3:] * 255]); return out


def inside(at, room): return [round((1 - room[0]) / 2 + at[0] * room[0], 3), round(room[1] + at[1] * room[0], 3)]


def along(color, there, blade):
    """Our own light: the blade glows evenly through its shell, hottest in the cracks and at its two edges, and she is in shade beside it. So the sword is seen before the coat is (R121).
    All of it ends at nothing, and above the guard there is none."""
    side = there.shape[0]; flat = np.zeros(there.shape, "u1"); cv2.fillPoly(flat, [np.array(blade, "i4")], 1); on = flat > 0
    soft = lambda m, r: cv2.GaussianBlur(m.astype("f4"), (0, 0), r, borderType=cv2.BORDER_REPLICATE)
    cracks = soft((color[..., 0] - color[..., 2] > 95) & (color[..., 0] > 205) & on, 4)
    deep = cv2.distanceTransform(cv2.copyMakeBorder(flat, 0, 200, 0, 0, cv2.BORDER_REPLICATE), cv2.DIST_L2, 5)[:side]; far = cv2.distanceTransform(1 - flat, cv2.DIST_L2, 5)
    hot = np.clip(np.maximum(cracks * 1.6, np.exp(-(deep / 9) ** 2)), 0, 1) * on
    gold, white, ember, shade = (np.array(c, "f4") for c in ((255, 196, 74), (255, 250, 214), (255, 132, 24), (34, 8, 14)))
    lit, strong = gold * (1 - hot[..., None]) + white * hot[..., None], .6 + .35 * hot
    glow, dark = np.exp(-(far / 16) ** 2) * .85, np.exp(-(far / 95) ** 2) * .62; beside = glow + dark * (1 - glow)
    out = (ember * glow[..., None] + shade * (dark * (1 - glow))[..., None]) / np.maximum(beside, 1e-3)[..., None]
    alpha = np.where(on, strong, beside) * np.clip((np.arange(side) - blade[0][1]) / 40, 0, 1)[:, None] * (there > .5)
    # The guard stays as it is painted: gold, and brighter than the shade would leave it.
    return np.dstack([np.where(on[..., None], lit, out), alpha * 255])


def record(step, one, names):
    file = ROOT / "client/Assets/Art/Units/u01/asset.json"; all_ = json.loads(file.read_text()); hers = all_["showcases"]
    sums = hers["sha256"] if isinstance(hers["sha256"], dict) else {"showcase_arts_figure": hers["sha256"]}
    sums.update({n: hashlib.sha256((HOME / f"{n}.png").read_bytes()).hexdigest() for n in names}); hers["sha256"] = sums
    hers[step] = {"where": ", ".join(names), "tool": f"art-src/u01/showcase/bought.py {step}", "source": one["source"] + ", asset.json there: model, prompt, date, terms, cost (R121)",
                  "foot": round(sum(one["room"]), 3), "ground_left": round(ground_left(np.asarray(Image.open(HOME / f"showcase_{step}_figure.png"))), 5)}
    hers["where"] = f"Resources/Showcase/u01/: {', '.join(sums)}, their lines in showcase.json. superArts has no painting yet: the pictures that were made are refused (R95, T-263)"
    hers["tool"] = hers["tool"].split(", and ")[0] + ", and art-src/u01/showcase/bought.py true"
    hers["sources"] = hers["sources"].split(". For trueArts ")[0] + f". For trueArts {one['source']}"
    file.write_text(json.dumps(all_, indent=2 if '\n  "' in file.read_text() else 1, ensure_ascii=False) + "\n")


def main(step):
    one = STEPS[step]; color, there = cut(np.asarray(Image.open(ROOT / one["source"]).convert("RGB")).astype("f8")); color, there = hemmed(color, there, one["hem"])
    figure = small(roomy(np.dstack([color, there * 255]), one["room"])); edge = figure[..., 3] < 250
    figure[..., 2] = np.where(edge, np.minimum(figure[..., 2], figure[..., 1].astype(int) + 6), figure[..., 2])  # making it smaller brings a little violet back on the thinnest hair
    glow = small(roomy(along(color, there, one["blade"]), one["room"])); shape = aura(figure)
    if (left := ground_left(figure)) > GROUND_MOST: sys.exit(f"{left:.2%} of her outline still shows the blue ground")
    made = {f"showcase_{step}_figure": figure, f"showcase_{step}_light": glow, f"showcase_{step}_aura": shape}
    for name, pic in made.items():
        Image.fromarray(pic, "RGBA").save(HOME / f"{name}.png", optimize=True); meta = HOME / f"{name}.png.meta"
        if not meta.exists(): meta.write_text(f"fileFormatVersion: 2\nguid: {uuid.uuid4().hex}\n")
    line = lambda name, **more: {"file": name, "from": one["source"], **more, "light": light(made[name].astype(float))}
    file = HOME / "showcase.json"; book = json.loads(file.read_text())
    book[step] = {"face": inside(one["face"], one["room"]), "near": one["near"], "sign": inside(one["sign"], one["room"]), "aura": line(f"showcase_{step}_aura"), "layers": [line(f"showcase_{step}_figure"), line(f"showcase_{step}_light", moves=0)]}
    write(file, "u01", book); record(step, one, list(made)); print(f"{step}: {left:.3%} of her outline shows ground")


if __name__ == "__main__": main(*sys.argv[1:])
