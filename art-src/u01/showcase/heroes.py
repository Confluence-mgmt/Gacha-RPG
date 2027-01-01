"""The cut-ins of the nine heroes who have no bought one yet (T-217): each from the key picture that we own, by code. No model paints here and nothing is bought.
usage: HERO_WORK=<folder> heroes.py [u02 ...]      cut_<unit>.png of client/Assets/Art/Heroes/Paint~/cut.py lie in that folder
Writes one picture for each hero, which its three steps share, and showcase.json beside it.
Kaeda is not here: her Arts picture is bought and approved (R96), the other two come with the plan that the person approves."""
import hashlib, json, os, sys, uuid
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

sys.path.insert(0, str(Path(__file__).parent))
from app import ROOT, light, small, write

WORK = Path(os.environ["HERO_WORK"]) if __name__ == "__main__" else None
# All in thousandths of the width of the key picture, found by eye.
#   square: left, foot, side. The foot is where the body is cut: the middle of the thigh, or the hip for who crouches, never a joint (R95)
#   face: its middle. head: from the hair to the chin, so that all heads are about as large as each other
#   sign: what the hero fights with: the lantern, the blade, the fist. It is on the glass with the face in every step, and may be another thing in each
#   look: where the close look of the superArts begins, if not at the sign
HEROES = dict(
    u02=dict(key="key_u02", square=(0, 790, 1000), face=(440, 310), head=180, sign=(850, 245)),
    u03=dict(key="key_u03", square=(125, 800, 850), face=(400, 335), head=170, sign=(740, 360)),
    u04=dict(key="key_u04d", square=(120, 755, 830), face=(367, 367), head=225, sign=(218, 545), super=2),
    u05=dict(key="key_u05b", square=(45, 800, 880), face=(487, 206), head=165, sign=(225, 130)),
    u07=dict(key="key_b4b", square=(60, 640, 890), face=(597, 180), head=160, sign=dict(arts=(360, 300), true=(895, 320), super=(360, 300))),
    u08=dict(key="key_u08c", square=(110, 750, 790), face=(456, 234), head=170, sign=(755, 150), super=1.42),
    u10=dict(key="key_u10", square=(50, 870, 930), face=(312, 540), head=190, sign=(655, 205)),
    u14=dict(key="key_u14", square=(115, 820, 880), face=(469, 250), head=140, sign=(700, 150), look=(545, 430), true=1.04),
    u15=dict(key="key_u15c", square=(90, 800, 865), face=(472, 269), head=150, sign=(735, 225)))
# How large a head is, as a share of the painting when that just fills its place. The step decides how near one is.
HEAD = {"arts": .31, "true": .2, "super": .3}


def star(pic, k):
    """u14: his raised hand has five fingers and no thumb (T-215), so nobody may see it. A star of his light burns where it is, and the hand is gone under it."""
    a = np.asarray(pic).astype("f4").copy(); y, x = np.mgrid[0:a.shape[0], 0:a.shape[1]] / k; dx, dy = x - 700, y - 150
    far, turn = np.hypot(dx, dy), np.arctan2(dy, dx)
    hand = (x > 645) & (x < 760) & (y > 90)  # the ring goes on behind it; below, the light runs over the cuff
    a[..., 3] *= 1 - np.clip((100 - far) / 30, 0, 1) * hand
    beams = sum(w * np.clip(1 - np.abs(np.sin(turn - at)) * far / thick, 0, 1) * np.clip(1 - far / reach, 0, 1) ** 1.4 for at, thick, reach, w in ((0, 9, 145, 1), (np.pi / 2, 9, 145, 1), (.8, 6, 120, .8), (2.36, 6, 120, .8)))
    there = np.clip(np.clip((118 - far) / 56, 0, 1) ** .9 + beams + .4 * np.clip(1 - far / 140, 0, 1) ** 2, 0, 1)
    hot = np.clip((96 - far) / 74, 0, 1)[..., None] + np.clip(beams, 0, 1)[..., None] * .6; hot = np.clip(hot, 0, 1)
    color = np.array([255, 190, 60], "f4") * (1 - hot) + np.array([255, 248, 214], "f4") * hot
    under = a[..., 3] / 255; all_ = there + under * (1 - there)
    a[..., :3] = (color * there[..., None] + a[..., :3] * (under * (1 - there))[..., None]) / np.maximum(all_, 1e-4)[..., None]; a[..., 3] = all_ * 255
    return Image.fromarray(a.round().astype("u1"), "RGBA")


def square(unit):
    one = HEROES[unit]; pic = Image.open(WORK / f"cut_{unit}.png").convert("RGBA"); k = pic.width / 1000
    if unit == "u14": pic = star(pic, k)
    left, foot, side = (round(v * k) for v in one["square"]); out = Image.new("RGBA", (side, side)); out.paste(pic, (-left, side - foot))
    # What goes on beyond a side (water, a torn coat, hair) ends softly there and not as if cut with a knife.
    a = np.asarray(out).astype("f4").copy(); x = np.arange(side); a[..., 3] *= np.clip(np.minimum(x, side - 1 - x) / (side * .05), 0, 1)[None] ** .7
    return Image.fromarray(a.round().astype("u1"), "RGBA")


def aura(done):
    """The hero as a soft shape of light, white: the code lays it behind in the color of the element. A copy of the painting would be as dark there as the coat is."""
    a = Image.fromarray(done[..., 3]).resize((500, 500), Image.LANCZOS); wide = a.filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(3)); far = a.filter(ImageFilter.GaussianBlur(14))
    v = np.clip(np.asarray(wide) * .85 + np.asarray(far) * .3, 0, 255); edge = np.arange(500); v *= np.clip(np.minimum(edge, 499 - edge) / 30, 0, 1)[None] * np.clip(edge / 30, 0, 1)[:, None]
    return np.dstack([np.full((500, 500, 3), 255, "u1"), v.round().astype("u1")])


def record(unit, home, one):
    """Law 8: where it comes from stands in the asset.json of the unit."""
    file = ROOT / f"client/Assets/Art/Units/{unit}/asset.json"; all_ = json.loads(file.read_text()); sha = lambda name: hashlib.sha256((home / name).read_bytes()).hexdigest()
    all_["showcases"] = {
        "where": f"Resources/Showcase/{unit}/showcase_figure.png and showcase_aura.png, their lines in showcase.json. All three steps share them (T-217)",
        "tool": f"client/Assets/Art/Heroes/Paint~/cut.py {unit}, then art-src/u01/showcase/heroes.py {unit}. No model paints here and nothing was bought",
        "sources": f"art-src/units/u01/still/{one['key']}/level-0-1/generated.png, asset.json there: model, prompt, date, terms, cost. The same key picture as in the menus (T-215)",
        "licence": "ours", "changed_by_a_person": "nothing", "sha256": {n: sha(n + ".png") for n in ("showcase_figure", "showcase_aura")}}
    if unit == "u14": all_["showcases"]["hidden"] = "his raised hand, which has five fingers and no thumb (T-215): gone under a star of light, by code"
    file.write_text(json.dumps(all_, indent=2, ensure_ascii=False) + "\n")


def make(unit):
    one = HEROES[unit]; left, foot, side = one["square"]; top = foot - side; done = small(square(unit))
    place = lambda p: [round((p[0] - left) / side, 3), round((p[1] - top) / side, 3)]
    home = ROOT / f"client/Assets/Art/Units/{unit}/Resources/Showcase/{unit}"; home.mkdir(parents=True, exist_ok=True)
    Image.fromarray(done, "RGBA").save(home / "showcase_figure.png", optimize=True)
    glow = aura(done); Image.fromarray(glow, "RGBA").save(home / "showcase_aura.png", optimize=True)
    line = {"file": "showcase_figure", "from": f"art-src/units/u01/still/{one['key']}/level-0-1/generated.png", "light": light(done.astype(float))}
    book = {s: {"face": place(one["face"]), "near": one.get(s) or round(min(max({"arts": .9, "true": 1, "super": 1.35}[s], HEAD[s] * side / one["head"]), {"arts": 1.9, "true": 1.15, "super": 1.6}[s]), 2), "sign": place(one["sign"][s] if isinstance(one["sign"], dict) else one["sign"]), **({"look": place(one["look"])} if "look" in one else {}), "aura": {"file": "showcase_aura", "from": line["from"], "light": light(glow.astype(float))}, "layers": [line]} for s in ("arts", "true", "super")}
    write(home / "showcase.json", unit, book)
    for file in (home.parent.parent, home.parent, home, home / "showcase_figure.png", home / "showcase_aura.png", home / "showcase.json"):
        meta = file.parent / (file.name + ".meta")
        if not meta.exists(): meta.write_text(f"fileFormatVersion: 2\nguid: {uuid.uuid4().hex}\n")
    record(unit, home, one)
    print(unit, {s: book[s]["near"] for s in book}, book["arts"]["face"])


if __name__ == "__main__":
    for hero in sys.argv[1:] or HEROES: make(hero)
