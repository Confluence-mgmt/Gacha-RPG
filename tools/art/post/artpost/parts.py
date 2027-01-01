"""Packs the pictures that motion.json names: the drawings of the hero, the large effects, the drawings of the enemy and the layers of the
showcases. They come from the same prepared parts the film is played from (tools/motion/prep.py, <home>/pic), so film and app show the same.
Writes motion_*.png and motion_parts.json, which says where each picture lies; the enemy into a folder of his own. Fields: docs/MOTION.md."""
import json
import os
import tempfile
from pathlib import Path

import cv2
import numpy as np

from . import motion
from .motion import links
from .pack import pack_frames
from .settings import SETTINGS, InputError

BUDGET = SETTINGS["motion"]
FIGURE = (256, 256, 4)  # a drawing of the hero in true pixels (R75)
SERIES = {"slash_a": ("slash_a", 13), "slash_b": ("slash_b", 13), "burst": ("burst", 13), "pillar": ("pillar", 13), "cone": ("pillar", 13), "comet": ("comet", 3), "crack": ("crack", 1), "aura": ("aura", 2)}
STONES = ("rocks", "crater")  # they throw or lay the same stones
TOWERS = "towers"
LARGE = ("burst", "pillar")  # their lightest color is a deep yellow, that of the thin ones a pale one
LIGHT = np.float32([.35, .45, .2])  # how light a color is, as the tones count it
BY_CODE = ("gather", "glint", "ring", "embers", "dust", "cut", "rays")  # lines and light, the app makes them itself
ENEMY = {"struck": "giant_struck", "hurt": "giant_hurt", "knee": "giant_knee", "sink": "giant_sink", "stand": "giant", "windup": "giant_windup", "punch": "giant_punch"}


def megabytes(pictures):
    """On the phone in ASTC 6x6: 16 bytes for every block of 36 pixels."""
    return sum(-(-p.shape[0] // 6) * -(-p.shape[1] // 6) * 16 for p in pictures) / 1e6


def straight(a):
    """Colors that were multiplied with their alpha, red first -> straight alpha, blue first. 8 bits each."""
    a = np.asarray(a).astype("f4") / (255 if a.dtype == np.uint8 else 1)
    c = np.where(a[..., 3:] > 1 / 255, a[..., :3] / np.maximum(a[..., 3:], 1 / 255), 0)
    out = (np.dstack([c[..., ::-1], a[..., 3]]).clip(0, 1) * 255 + .5).astype("u1")
    out[out[..., 3] == 0] = 0
    return out


def capped(a, lightest):
    """No effect picture is white, whoever draws it later (R87). The film holds the same limit while it draws."""
    a = np.asarray(a).astype("f4") / (255 if a.dtype == np.uint8 else 1)
    return np.dstack([np.minimum(a[..., :3], a[..., 3:] * color(lightest)), a[..., 3]])


def color(c): return np.float32([int(c[i:i + 2], 16) / 255 for i in (1, 3, 5)])


def element(unit): return links.ELEMENT.get(unit, "fire")


def lightest(rules, size, unit):
    """The lightest color of a large or a thin effect, in the colors of the element of the unit (rules.json)."""
    return rules[f"{size}_effect_lightest" + ("" if element(unit) == "fire" else "_" + element(unit))]


def tones(lightest, of="fire"):
    """The other lights of an effect, by how light the packed picture is: the limit took the top away, so the steps move with it."""
    at = np.linspace(0, 1, 1001)
    plain, others = (links.FIRE, links.TONES) if of == "fire" else (links.WATER, links.TONES_WATER)
    fire = np.stack([np.interp(at, [s for s, _ in plain], [c[k] for _, c in plain]) for k in range(3)], -1)
    was, now = fire @ LIGHT, np.minimum(fire, color(lightest)) @ LIGHT
    return {name: [[round(float(np.interp(s, was, now)), 3), c] for s, c in steps] for name, steps in others.items()}


def smaller(a, k):
    if k >= 1: return np.asarray(a)
    h, w = a.shape[:2]
    return cv2.resize(np.asarray(a), (round(w * k), round(h * k)), interpolation=cv2.INTER_AREA)


class Parts:
    """<home>/pic, and what is missing there in words."""
    def __init__(self, home):
        self.pic = Path(home) / "pic"
        if not self.pic.is_dir(): raise InputError(f"{self.pic} is not there. Make it with tools/motion/run.sh prep.py")
        self.poses = self.archive("poses")

    def archive(self, name):
        try:
            with open(self.pic / f"{name}.npz", "rb") as file, np.load(file) as z: found = {k: z[k] for k in z.files}
        except FileNotFoundError: raise InputError(f"the pack has no {name}: {self.pic / name}.npz is missing") from None
        except Exception:  # A damaged header ends numpy in a dozen different ways.
            raise InputError(f"{self.pic / name}.npz is damaged and cannot be read") from None
        for k, p in found.items(): self.colored(f"{k} in {name}.npz", p, 3)
        return found

    def picture(self, name, dimensions=3):
        try:
            found = np.load(self.pic / f"{name}.npy", mmap_mode="r")
            if not isinstance(found, np.ndarray): raise ValueError
        except FileNotFoundError: raise InputError(f"the sheets name {name}, but {self.pic / name}.npy is missing") from None
        except Exception:  # A damaged header ends numpy in a dozen different ways.
            raise InputError(f"{self.pic / name}.npy is damaged and cannot be read") from None
        return self.colored(f"{name}.npy", found, dimensions)

    def colored(self, name, p, dimensions):
        """Pictures with red, green, blue and alpha, 8 bits or shares of 1."""
        if p.ndim != dimensions or p.shape[-1] != 4 or not p.size or p.dtype not in (np.uint8, np.float16, np.float32, np.float64) or not np.isfinite(p).all():
            raise InputError(f"{name} in {self.pic} holds no pictures in color and alpha: {p.shape}, {p.dtype}")
        return p


def at_least(name, p, px):
    """A picture is made smaller for the phone, never larger: that would be mud."""
    if max(p.shape[:2]) < px: raise InputError(f"{name} is {p.shape[1]} x {p.shape[0]}, and its longer side needs {px}")
    return smaller(p, px / max(p.shape[:2]))


def drawn(doc, parts):
    """The drawings of the hero that motion.json names."""
    need = [n for d in doc["drawings"].values() for k in ("pictures", "breaking", "freed") for n in d.get(k, [])]
    lost = sorted(set(need) - set(parts.poses))
    if lost: raise InputError(f"the sheets name drawings of the hero that are not there: {', '.join(lost)}")
    for n in sorted(set(need)):
        if parts.poses[n].shape != FIGURE or parts.poses[n].dtype != np.uint8: raise InputError(f"the drawing {n} is {parts.poses[n].shape[1]} x {parts.poses[n].shape[0]}. A hero is drawn on 256 x 256 true pixels, 8 bits (R75)")
    hero = {n: [parts.poses[n][..., [2, 1, 0, 3]]] for n in sorted(set(need))}
    empty = [n for n, (f,) in hero.items() if not f[..., 3].any()]
    if empty: raise InputError(f"a picture of {empty[0]} (drawings) is empty")
    return hero


def collect(doc, home):
    """Everything motion.json names, as pictures. What is not there is refused."""
    parts = Parts(home)
    hero = drawn(doc, parts)

    names = {e["what"] for a in doc["actions"].values() for e in a["effects"]}
    lost = sorted(names - set(SERIES) - set(STONES) - {TOWERS} - set(BY_CODE))
    if lost: raise InputError(f"the sheets name effects nobody draws: {', '.join(lost)}")
    effects = {}
    rules = json.loads((motion.TOOLS / "rules.json").read_text(encoding="utf-8"))
    most = lambda name: lightest(rules, "large" if name in LARGE else "thin", doc["unit"])
    for name, many in sorted({SERIES[n] for n in names & set(SERIES)}):
        a = parts.picture(name, 4)
        if len(a) < many: raise InputError(f"the effect {name} has {len(a)} pictures, not {many}")
        effects[name] = [straight(capped(at_least(name, f, BUDGET["effect_px"]), most(name))) for f in a[:many]]
    if names & set(STONES):
        effects["stones"] = [straight(at_least(f"the stone {k}", s, BUDGET["stone_px"])) for k, s in parts.archive("stones").items()]
        if not effects["stones"]: raise InputError(f"the sheets throw stones ({', '.join(sorted(names & set(STONES)))}), but there is none in {parts.pic / 'stones.npz'}")
    if TOWERS in names:
        from towers import towers_drawing  # the burning cities; another element brings its own horizon
        horizon = towers_drawing() if element(doc["unit"]) == "fire" else parts.picture(TOWERS)
        effects[TOWERS] = [straight(smaller(horizon, BUDGET["towers_px"] / 1500))]

    enemy = {}
    named = {e["pose"] for a in doc["actions"].values() for e in a.get("enemy", [])}
    if named - set(ENEMY): raise InputError(f"the sheets name drawings of the enemy nobody knows: {', '.join(sorted(named - set(ENEMY)))}")
    for n in ENEMY:  # all of them: he strikes by his own sheet
        enemy[n] = [straight(smaller(parts.picture(ENEMY[n]), links.ENEMY))]

    layers = {}
    for a in doc["actions"].values():
        kind = a.get("showcase", {}).get("kind")
        for l in a.get("showcase", {}).get("layers", []):
            f = parts.picture(f"{kind}_{l}" if kind == "arts" else f"{kind}_layer_{l}")
            layers[f"{kind}_{l}"] = straight(at_least(f"the layer {l} of the showcase {kind}", f, BUDGET["layer_px"]))
    for name, group in (("effects", effects), ("enemy", enemy), ("showcase", {n: [p] for n, p in layers.items()})):
        for n, frames in group.items():
            if any(not f[..., 3].any() for f in frames): raise InputError(f"a picture of {n} ({name}) is empty")
    return hero, effects, enemy, layers


def table(prefix, groups):
    """Atlases, and for each picture its place, its own size and where it lies in it."""
    sheets, rows = pack_frames(groups)
    files = {f"{prefix}_{i}.png": s for i, s in enumerate(sheets)}
    return files, {n: [r | {"size": [f.shape[1], f.shape[0]]} for r, f in zip(rows[n], groups[n])] for n in groups}


def fits(name, pictures):
    mb, most = megabytes(pictures), BUDGET["most_mb"][name]
    if mb > most: raise InputError(f"the {name} take {mb:.1f} MB on the phone, the budget is {most} MB (docs/MOTION.md)")
    return round(mb, 2)


def write(unit, out, home, scores=None, points=None):
    """motion.json last, so that an app which finds it finds everything it names."""
    out = Path(out)
    for folder in (out, out / "enemy"): own(folder)
    text = motion.write(unit, scores, points)
    hero, effects, enemy, layers = collect(json.loads(text), home)
    files, places = {}, {}
    for name, group in (("drawings", hero), ("effects", effects)):
        made, places[name] = table(f"motion_{name}", group)
        files |= made
        places.setdefault("mb", {})[name] = fits(name, made.values())
    foe, where = table("motion_enemy", enemy)
    places["mb"]["showcase"] = fits("showcase", layers.values())
    files |= {f"motion_showcase_{n}.png": p for n, p in layers.items()}
    rules = json.loads((motion.TOOLS / "rules.json").read_text(encoding="utf-8"))
    doc = {"unit": unit, "atlases": {n: [p.shape[1], p.shape[0]] for n, p in files.items()}, "mb": places.pop("mb"),
           "tones": {size: tones(lightest(rules, size, unit), element(unit)) for size in ("large", "thin")},
           "same_as": {n: SERIES[n][0] for n in SERIES if SERIES[n][0] != n} | {n: "stones" for n in STONES}, "by_code": list(BY_CODE), **places}
    him = {"atlases": {n: [p.shape[1], p.shape[0]] for n, p in foe.items()}, "mb": fits("enemy", foe.values()), "soles": links.ENEMY_SOLES, "field": links.W, "drawings": where}
    line = lambda d: "{\n" + ",\n".join(f" {json.dumps(k)}: " + ("{\n" + ",\n".join(f"  {json.dumps(n)}: {json.dumps(v)}" for n, v in x.items()) + "\n }" if k in ("drawings", "effects") else json.dumps(x)) for k, x in d.items()) + "\n}\n"
    save(out / "enemy", foe, {"enemy_parts.json": line(him)})
    save(out, files, {"motion_parts.json": line(doc), "motion.json": text})
    return doc["mb"] | {"enemy": him["mb"]}


def write_drawings(unit, out, home, scores=None, points=None):
    """Only the hero himself: his score sheets and his drawings, with the size and the parts file they have in the whole pack."""
    out = Path(out)
    own(out)
    text = motion.write(unit, scores, points)
    made, rows = table("motion_drawings", drawn(json.loads(text), Parts(home)))
    mb = {"drawings": fits("drawings", made.values())}
    line = "{\n" + ",\n".join(f' {json.dumps(k)}: {json.dumps(v)}' for k, v in (("unit", unit), ("atlases", {n: [p.shape[1], p.shape[0]] for n, p in made.items()}), ("mb", mb)))
    line += ',\n "drawings": {\n' + ",\n".join(f"  {json.dumps(n)}: {json.dumps(v)}" for n, v in rows.items()) + "\n }\n}\n"
    save(out, made, {"motion_parts.json": line, "motion.json": text})
    return mb


def own(folder):
    """What lies behind a link is not ours to write or to delete."""
    if folder.is_symlink(): raise InputError(f"{folder} is a link. The pack is written only into a folder of its own")
    if folder.exists() and not folder.is_dir(): raise InputError(f"{folder} is a file, not a folder")


def save(out, pictures, texts):
    """Pictures of an older pack that nobody names any more go."""
    put(out, pictures, texts)
    for old in out.glob("motion_*.png"):
        if old.name not in pictures: old.unlink()


def put(out, pictures, texts):
    """Each file made beside its place and moved in one step."""
    own(out)
    try:
        out.mkdir(parents=True, exist_ok=True)
        with tempfile.TemporaryDirectory(dir=out.parent, prefix=out.name + "-new-") as new:
            for n, p in pictures.items():
                if not cv2.imwrite(f"{new}/{n}", p, [cv2.IMWRITE_PNG_COMPRESSION, 6]): raise OSError(f"no {n}")
            for n, t in texts.items(): Path(new, n).write_text(t, encoding="utf-8")
            for n in [*pictures, *texts]: os.replace(f"{new}/{n}", out / n)
    except OSError as e: raise InputError(f"{out} cannot be written: {e}") from None
