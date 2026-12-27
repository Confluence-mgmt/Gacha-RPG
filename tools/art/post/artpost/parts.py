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


def tones(lightest):
    """The other lights of an effect, by how light the packed picture is: the limit took the top away, so the steps move with it."""
    at = np.linspace(0, 1, 1001)
    fire = np.stack([np.interp(at, [s for s, _ in links.FIRE], [c[k] for _, c in links.FIRE]) for k in range(3)], -1)
    was, now = fire @ LIGHT, np.minimum(fire, color(lightest)) @ LIGHT
    return {name: [[round(float(np.interp(s, was, now)), 3), c] for s, c in steps] for name, steps in links.TONES.items()}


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
            with np.load(self.pic / f"{name}.npz") as z: return {k: z[k] for k in z.files}
        except OSError: raise InputError(f"the pack has no {name}: {self.pic / name}.npz is missing") from None

    def picture(self, name):
        try: return np.load(self.pic / f"{name}.npy", mmap_mode="r")
        except OSError: raise InputError(f"the sheets name {name}, but {self.pic / name}.npy is missing") from None


def collect(doc, home):
    """Everything motion.json names, as pictures. What is not there is refused."""
    parts = Parts(home)
    need = [n for d in doc["drawings"].values() for k in ("pictures", "breaking", "freed") for n in d.get(k, [])]
    lost = sorted(set(need) - set(parts.poses))
    if lost: raise InputError(f"the sheets name drawings of the hero that are not there: {', '.join(lost)}")
    hero = {n: [parts.poses[n][..., [2, 1, 0, 3]]] for n in sorted(set(need))}

    names = {e["what"] for a in doc["actions"].values() for e in a["effects"]}
    lost = sorted(names - set(SERIES) - set(STONES) - {TOWERS} - set(BY_CODE))
    if lost: raise InputError(f"the sheets name effects nobody draws: {', '.join(lost)}")
    effects = {}
    rules = json.loads((motion.TOOLS / "rules.json").read_text(encoding="utf-8"))
    most = lambda name: rules["large_effect_lightest" if name in LARGE else "thin_effect_lightest"]
    for name, many in sorted({SERIES[n] for n in names & set(SERIES)}):
        a = parts.picture(name)
        if len(a) < many: raise InputError(f"the effect {name} has {len(a)} pictures, not {many}")
        effects[name] = [straight(capped(smaller(f, BUDGET["effect_px"] / max(f.shape[:2])), most(name))) for f in a[:many]]
    if names & set(STONES): effects["stones"] = [straight(smaller(s, BUDGET["stone_px"] / max(s.shape[:2]))) for s in parts.archive("stones").values()]
    if TOWERS in names:
        from towers import towers_drawing
        effects[TOWERS] = [straight(smaller(towers_drawing(), BUDGET["towers_px"] / 1500))]

    enemy = {}
    drawn = {e["pose"] for a in doc["actions"].values() for e in a.get("enemy", [])}
    if drawn - set(ENEMY): raise InputError(f"the sheets name drawings of the enemy nobody knows: {', '.join(sorted(drawn - set(ENEMY)))}")
    for n in ENEMY:  # all of them: he strikes by his own sheet
        enemy[n] = [straight(smaller(parts.picture(ENEMY[n]), links.ENEMY))]

    layers = {}
    for a in doc["actions"].values():
        kind = a.get("showcase", {}).get("kind")
        for l in a.get("showcase", {}).get("layers", []):
            f = parts.picture(f"{kind}_{l}" if kind == "arts" else f"{kind}_layer_{l}")
            layers[f"{kind}_{l}"] = straight(smaller(f, BUDGET["layer_px"] / max(f.shape[:2])))
    for name, group in (("effects", effects), ("enemy", enemy)):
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
           "tones": {"large": tones(rules["large_effect_lightest"]), "thin": tones(rules["thin_effect_lightest"])},
           "same_as": {n: SERIES[n][0] for n in SERIES if SERIES[n][0] != n} | {n: "stones" for n in STONES}, "by_code": list(BY_CODE), **places}
    him = {"atlases": {n: [p.shape[1], p.shape[0]] for n, p in foe.items()}, "mb": fits("enemy", foe.values()), "soles": links.ENEMY_SOLES, "field": links.W, "drawings": where}
    line = lambda d: "{\n" + ",\n".join(f" {json.dumps(k)}: " + ("{\n" + ",\n".join(f"  {json.dumps(n)}: {json.dumps(v)}" for n, v in x.items()) + "\n }" if k in ("drawings", "effects") else json.dumps(x)) for k, x in d.items()) + "\n}\n"
    out = Path(out)
    save(out / "enemy", foe, {"enemy_parts.json": line(him)})
    save(out, files, {"motion_parts.json": line(doc), "motion.json": text})
    return doc["mb"] | {"enemy": him["mb"]}


def save(out, pictures, texts):
    """Made beside its place and moved in one step each. Pictures of an older pack that nobody names any more go."""
    out.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=out.parent, prefix=out.name + "-new-") as new:
        for n, p in pictures.items():
            if not cv2.imwrite(f"{new}/{n}", p, [cv2.IMWRITE_PNG_COMPRESSION, 6]): raise RuntimeError(f"could not write {n}")
        for n, t in texts.items(): Path(new, n).write_text(t, encoding="utf-8")
        for n in [*pictures, *texts]: os.replace(f"{new}/{n}", out / n)
    for old in out.glob("motion_*.png"):
        if old.name not in pictures: old.unlink()
