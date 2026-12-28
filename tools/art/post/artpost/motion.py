"""Writes motion.json, the score sheets of a unit for the app, out of the sheets the film plays (tools/motion/scores). The fields: docs/MOTION.md.

The film draws on a field of its own, with the hero and the enemy at fixed places. The app has other enemies, rows and phones, so every place is
turned into a distance from the hero, the enemy or the weapon. What the hits themselves do (number, push, stop, shake) is not written: the app
does that when the sim says that a hit happened."""
import json
import re
import sys
from pathlib import Path

from . import reader, score
from .score import STATES
from .settings import SETTINGS, InputError

PROJECT = Path(__file__).resolve().parents[4]
TOOLS = PROJECT / "tools" / "motion"
sys.path.insert(0, str(TOOLS))
import links  # noqa: E402  the same constants as the player of the film

NAMES = dict(attack="basic", skill="skill", arts="arts", true="true_arts", super="super_arts", hurt="hit", win="victory", fall="ko")
IDS = dict(attack="basic", skill="skill", arts="arts", true="true", super="super")  # as in config/skills.json
LAYERS = dict(arts=["cut"], true=["back", "fire", "figure", "blade"], super=["back", "figure", "hand"])
SERIES = {"idle": (["idle0", "idle1", "idle2", "idle3"], 4), "run": (["run", "run_b"], 15)}  # drawings and how many a second
FLOOR = ("crack", "crater", "rocks", "towers", "aura", "dust")  # drawn on the ground, whatever height a sheet says
TAIL = .5  # so long after the last hit anything else may begin (R92)
BLOW = {"hurt": ("struck", .05), "knee": ("sink", .10), "stand": ("struck", .07)}  # the enemy never changes without a drawing between
MOST_HITS = 12  # of one ability (R92)
PICTURE = 1 / 24  # a hero who is struck may stand still for so long before he flinches


def n(v): return round(float(v), 4) + 0.0


def way(x):
    """0 where the hero stands, 1 at the enemy's edge where he strikes, 2 as far behind the enemy."""
    return n((links.HOME - x) / (links.HOME - links.EDGE) if x >= links.EDGE else 1 + (links.EDGE - x) / (2 * (links.EDGE - links.BOSS)))


def place(sheet, frm, at, x, y, points):
    """From a place on the film's field to a distance: to the right and up, in widths of the field."""
    if frm == "enemy": return n(x - links.BOSS), n(y)
    if frm == "field": return n(x - .5), n(y)
    if frm == "hero":
        _, hx, hy = links.spot(sheet, at)
        return n(x - hx), n(y - hy)
    if frm == "weapon":
        try: tx, ty = links.tip(sheet, at, points)
        except ValueError as e: raise InputError(f"what comes from the weapon at {at}: {e}") from None
        return n(x - tx), n(y - ty)
    raise InputError(f'an effect comes from "{frm}". Known: enemy, hero, weapon, field')


def moment(say, is_ability, s, start, hits):
    """The second at which an ability without hits (a heal, a shield) brings what it brings. None for all others."""
    gives = s.get("gives")
    if hits or not is_ability:
        if gives is not None: raise InputError(f"{say}: only an ability without hits says when it gives. The others give with their last hit (R92)")
        return None
    if gives is None: raise InputError(f'{say}: it has no hits, so the sheet must say when it gives: "gives", a second of the sheet')
    if not start <= gives <= s["length"]: raise InputError(f"{say}: it gives at {gives}, and that is not between its start and its end")
    return gives


def sheet_of(name, s, unit, points):
    """One sheet of the film as one action of the app."""
    say = f"{unit} {name}"
    start, hits = s.get("start", 0), [h for h in s.get("hits", []) if not h.get("on")]
    out = {}
    if name in IDS: out["for"] = f"{unit}_{IDS[name]}"
    gives = moment(say, name in IDS, s, start, hits)
    last = hits[-1]["at"] if hits else gives
    out |= {"length": n(s["length"]), "start": n(start), "tail": n(s["length"] if last is None else last + TAIL), "hits": [n(h["at"]) for h in hits]}
    if hits and name not in IDS: raise InputError(f"{say}: only an ability strikes")
    if len(hits) > MOST_HITS: raise InputError(f"{say}: it strikes {len(hits)} times, {MOST_HITS} are the most (R92)")
    if hits and hits[0]["at"] < start: raise InputError(f"{say}: the first hit lies before its start")
    if out["tail"] > out["length"]: raise InputError(f"{say}: it ends sooner than .5 s after its last moment, and so long it stays (R92)")
    if gives is not None: out["gives"] = n(gives)

    def tied(line, e):
        if "hit" not in e: return line
        if not 0 <= e["hit"] < len(hits): raise InputError(f"{say}: a line belongs to hit {e['hit']}, there are {len(hits)}, and the first one is called 0 as in the sim")
        return line | {"hit": e["hit"]}

    if s.get("showcase"): out["showcase"] = {"kind": s["showcase"]["kind"], "layers": LAYERS[s["showcase"]["kind"]]}
    out["body"] = []
    x = links.HOME
    for b, nxt in zip(s["body"], s["body"][1:] + [{"at": s["length"]}]):
        x = b.get("x", x)
        if nxt["at"] <= start + 1e-6: continue
        if b["at"] < start: b = b | {"at": start, "go": 0}  # the drawing that stands when the action begins
        line = {"at": n(b["at"]), "pose": b["pose"], "way": way(x), "up": n(b.get("y", 0)), "go": n(b.get("go", 0))}
        if b.get("look") in ("tense", "fire"): line["look"] = b["look"]
        if b["pose"].startswith("sm_"): line["smear"] = True
        if b.get("go") and b.get("look") != "plain": line["ghosts"] = 4
        for ours, theirs in (("right", "mirror"), ("stiff", "stiff"), ("flash", "swings"), ("behind", "behind")):
            if b.get(ours): line[theirs] = True
        out["body"].append(line | {k: b[k] for k in ("ease", "rot", "punch", "shade") if k in b})
    out["effects"] = []
    for e in s.get("effects", []):
        if e["at"] < start:  # it belongs to the run, which the walk of the sim replaces
            if e.get("gives") or e.get("hit") is not None: raise InputError(f"{say}: the {e['what']} at {e['at']} belongs to a hit, but begins before the start, so nobody would see it")
            continue
        if "from" not in e: raise InputError(f"{say}: the {e['what']} at {e['at']} does not say from where it comes")
        gx, gy = place(s, e["from"], e["at"], e.get("x", links.BOSS), 0 if e["what"] in FLOOR else e.get("y", .30), points)
        if e["what"] in FLOOR: gy = 0.0
        line = tied({"at": n(e["at"])}, e) | {"what": e["what"], "from": e["from"], "x": gx, "y": gy}
        if ("x1" in e) != ("y1" in e) or (e["what"] == "comet" and "x1" not in e): raise InputError(f"{say}: the {e['what']} at {e['at']} does not say where it flies to: x1 and y1")
        if "x1" in e: line["x1"], line["y1"] = place(s, e["from"], e["at"], e["x1"], e["y1"], points)
        if e.get("gives") and name not in IDS: raise InputError(f"{say}: only an ability gives something")
        if e.get("gives") and not hits:
            if e["at"] < gives - links.LEAD - 1e-6: raise InputError(f"{say}: the {e['what']} at {e['at']} shows what comes at {gives}, more than {links.LEAD} s before it gives")
        elif e.get("gives") and e.get("hit") != len(hits) - 1: raise InputError(f"{say}: what an ability brings besides damage lands with its last hit (R92), not with {e.get('hit')}")
        given = {"gives": True} if e.get("gives") else {}
        out["effects"].append(line | {"layer": e.get("layer", "over")} | {k: v for k, v in e.items() if k not in line and k not in ("layer", "gives")} | given)
    for i, h in enumerate(hits):  # the short bright cut along the way of the weapon
        big = bool(h.get("big") or h.get("core"))
        out["effects"].append({"at": n(h["at"]), "hit": i, "what": "cut", "from": "enemy", "x": n(h.get("cx", .03)), "y": n(h.get("y", .42)), "layer": "over", "w": .68 if big else .44, "rot": h["cut"], "for": .12})
    out["enemy"] = []
    was, tail = "stand", s["length"]
    for g, nxt in zip(s.get("giant", []), s.get("giant", [])[1:] + [{"at": tail}]) if hits else ():
        if g["pose"] not in BLOW: raise InputError(f"{say}: the enemy shows \"{g['pose']}\" at {g['at']}. While he is struck he knows {', '.join(BLOW)}")
        first, long = BLOW[g["pose"]]
        end = nxt["at"]
        if g["pose"] == "stand" and was != "hurt": first = None
        if g["pose"] != "stand" and "hit" not in g: raise InputError(f"{say}: the enemy changes at {g['at']} without a hit")
        if first and (end <= g["at"] + long if g["pose"] != "stand" else nxt["at"] < min(g["at"] + long, tail)): raise InputError(f"{say}: the enemy changes at {g['at']} and again at {end}, sooner than the drawing between them is gone ({long} s)")
        hit = {"hit": g["hit"]} if "hit" in g else {"hit": out["enemy"][-1]["hit"]} if out["enemy"] else {}
        if first: out["enemy"].append({"at": n(g["at"])} | hit | {"pose": first, "for": long})
        if g["pose"] != "stand": out["enemy"].append({"at": n(g["at"] + long)} | hit | {"pose": g["pose"], "for": n(end - g["at"] - long)})
        was = g["pose"]
    if name in IDS and not hits and any(g["pose"] in ("hurt", "knee") for g in s.get("giant", [])): raise InputError(f"{say}: the enemy is struck, but there is no hit")
    for g in s.get("stagger", []) if hits else ():
        hit = max((i for i, h in enumerate(hits) if h["at"] <= g["at"] + links.LEAD), default=None)
        if hit is None: raise InputError(f"{say}: the enemy leans at {g['at']}, before the first hit")
        out.setdefault("lean", []).append({"at": n(g["at"]), "hit": hit} | {k: g[k] for k in ("rot", "x", "sink", "for") if k in g})
    out["camera"] = []
    for c in s.get("camera", []):
        a = max(c["at"], start)
        if c["at"] + c["for"] <= a and c["at"] < start: continue  # it belongs to the run
        if "from" not in c: raise InputError(f"{say}: the camera at {c['at']} does not say from where it counts")
        cx, cy = place(s, c["from"], a, c.get("x", .5), c.get("y", .3), points)
        out["camera"].append(tied({"at": n(a)}, c) | {"zoom": c["zoom"], "from": c["from"], "x": cx, "y": cy, "go": c.get("go", .2), "for": n(c["at"] + c["for"] - a), "back": c.get("back", .3)})
    for kind, much, come, leave, color in (("dark", .8, .08, .25, "#0a0208"), ("flood", 1, .03, .18, "#ff8a20")):
        out[kind] = []
        for k in s.get(kind, []):
            a = max(k["at"], start)
            if k["at"] + k["for"] > a: out[kind].append(tied({"at": n(a)}, k) | {"much": k.get("much", much), "color": k.get("color", color), "in": k.get("in", come), "for": n(k["at"] + k["for"] - a), "out": k.get("out", leave)})
    out["weapon"] = [{"at": n(w["at"]), "state": STATES[w["state"]]} for w in s.get("weapon", [])]
    return out


def drawings(sheets, points):
    """Every drawing the sheets name: its pictures, how many a second, and where guard and tip of the weapon are. breaking and freed
    only where a sheet shows them."""
    used = {}
    for s in sheets.values():
        ends = [b["at"] for b in s["body"][1:]] + [s["length"]]
        states = [{"at": -1, "state": 0}] + s.get("weapon", [])
        for b, end in zip(s["body"], ends):
            if b["pose"] == "none" or end <= s.get("start", 0): continue
            for w, over in zip(states, [w["at"] for w in states[1:]] + [s["length"]]):
                if w["at"] < end and over > b["at"]: used.setdefault(b["pose"], set()).add(w["state"])
    out = {}
    for pose in sorted(used):
        names, fps = SERIES.get(pose, ([pose], 0))
        smear = pose.startswith("sm_")
        d = {"pictures": [f"{p}~0" if smear else p for p in names]} | ({"fps": fps} if fps else {})
        for state, name, many, speed in ((1, "breaking", 2, 12), (2, "freed", 3, 15)):
            if state not in used[pose]: continue
            if fps: raise InputError(f"the drawing {pose} moves by itself, it has no weapon that is {name}")
            d[name] = [f"{pose}~{state}"] if smear else [f"{pose}~{state}{k}" for k in range(many)]
            if not smear: d[name + "_fps"] = speed
        out[pose] = d | points.get(pose, {})
    return out


def read(unit, scores=None, points=None):
    """The sheets of a unit, each one checked, and where its weapon is in every drawing."""
    if not re.fullmatch(r"[a-z][a-z0-9_]*", unit): raise InputError(f'"{unit}" is no unit. A unit is called like u01')
    folder = scores or TOOLS / "scores" / unit
    if not folder.is_dir(): raise InputError(f"no score sheet lies in {folder}")
    strange = sorted(p.name for p in folder.glob("*.json") if p.stem not in NAMES)
    if strange: raise InputError(f"{folder}: nobody plays {', '.join(strange)}. Known: {', '.join(NAMES)}")
    sheets = {n: score.read(folder / f"{n}.json") for n in NAMES if (folder / f"{n}.json").is_file()}
    if not sheets: raise InputError(f"no score sheet lies in {folder}")
    lines = score.read(TOOLS / f"weapon_{unit}.json")
    try:
        points = points or links.tips(unit)
        poses = {p for p in points if not re.fullmatch(r"idle\d", p)} | {"run", "none"} | {s for d in lines["drawings"].values() for s in d.get("smears", {})}
    except (KeyError, TypeError, IndexError, AttributeError) as e: raise InputError(f"weapon_{unit}.json does not say guard and tip of every drawing, idle0 too: {type(e).__name__} {e}") from None
    for name, s in sheets.items(): score.check(f"{unit} {name}", s, poses)
    return sheets, points


def warnings(unit, scores=None):
    """What is written all the same, but is hardly meant. A hero who is struck or falls must not stand still first: the sim says it at the blow."""
    out = []
    for name, s in read(unit, scores)[0].items():
        start = s.get("start", 0)
        moves = next((b["at"] for b in s["body"] if b["pose"] != "idle"), None)
        if name not in ("hurt", "fall") or moves is None or moves - start <= PICTURE: continue
        first = min([moves] + [e["at"] for e in s.get("effects", []) if e["at"] >= start])
        out.append(f"{unit} {name}: he stands still for {n(moves - start)} s before he flinches. Let the sheet start there: \"start\" {n(first)}")
    return out


def write(unit, scores=None, points=None):
    """The whole motion.json as text: the same sheets give the same letters."""
    sheets, points = read(unit, scores, points)
    doc = {"unit": unit, "pixel": links.PIXEL, "drawings": drawings(sheets, points), "actions": {NAMES[k]: sheet_of(k, s, unit, points) for k, s in sheets.items()}}
    out = text(doc)
    reader.check(json.loads(out), unit)
    if len(out) > SETTINGS["motion"]["most_kb"] * 1024: raise InputError(f"motion.json of {unit} has {len(out) // 1024} KB, {SETTINGS['motion']['most_kb']} are the most")
    return out


def text(doc):
    """One line for one line of a sheet, so that a change can be read."""
    row = lambda v: json.dumps(v, ensure_ascii=False)
    out = [f'{{\n "unit": {row(doc["unit"])}, "pixel": {row(doc["pixel"])},']
    out.append(' "drawings": {\n' + ",\n".join(f"  {row(k)}: {row(v)}" for k, v in doc["drawings"].items()) + "\n },")
    acts = []
    for name, a in doc["actions"].items():
        fields = [f"   {row(k)}: " + ("[\n" + ",\n".join(f"    {row(x)}" for x in v) + "\n   ]" if v and isinstance(v, list) and isinstance(v[0], dict) else row(v)) for k, v in a.items()]
        acts.append(f"  {row(name)}: {{\n" + ",\n".join(fields) + "\n  }")
    out.append(' "actions": {\n' + ",\n".join(acts) + "\n }\n}\n")
    return "\n".join(out)
