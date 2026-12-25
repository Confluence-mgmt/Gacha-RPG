"""Reads unit.json and says in plain words what is wrong with it."""
import json
import re

from .cutout import SCREENS
from .settings import SETTINGS, InputError, timing

FEET = ("both", "planted", "stride", "leap", "fall")
number = lambda v: type(v) in (int, float)
count = lambda v: type(v) is int and v >= 1
text = lambda v: type(v) is str and v != ""
name = lambda v: text(v) and re.fullmatch(r"[a-z0-9_]+", v) is not None
KNOWN = {
    "unit": (name, "a name of small letters, digits and _"), "kind": (text, "a text"), "master": (text, "a file name"),
    "actions": (lambda v: type(v) is dict and v, "an object with one entry for each clip"),
    "anchors": (lambda v: type(v) is dict and all(type(p) is list and len(p) == 2 and all(map(number, p)) for p in v.values()),
                "an object of points, such as {\"weapon\": [250, 210]}"),
    "figure": (lambda v: number(v) and 40 <= v <= 700, "a height from 40 to 700 pixels"),
    "screen": (lambda v: v in SCREENS, f"one of {', '.join(SCREENS)}"), "see_through": (lambda v: type(v) is bool, "true or false"),
    "mirror": (lambda v: type(v) is bool, "true or false"), "color": (lambda v: text(v) and re.fullmatch(r"#[0-9a-fA-F]{6}", v) is not None, "a colour such as \"#ff7a30\""),
}
ACTION = {
    "clip": (text, "a file or folder name"), "smear": (text, "a file name"), "feet": (lambda v: v in FEET, f"one of {', '.join(FEET)}"),
    **{k: (count, "a frame number of the clip, whole and from 1") for k in ("start", "back", "hit", "end", "loop_start")},
    "effects": (lambda v: type(v) is list and all(type(e) is dict and set(e) == {"frame", "id", "at"} and count(e["frame"]) and text(e["id"])
                and text(e["at"]) for e in v), "a list of objects with frame (a whole number from 1), id and at, nothing else"),
}


def _look(obj, rules, must, where):
    if type(obj) is not dict: raise InputError(f"{where} must be an object")
    for key in must:
        if key not in obj: raise InputError(f"{where}: '{key}' is missing")
    for key, v in obj.items():
        if key not in rules: raise InputError(f"{where}: '{key}' is not known. Known: {', '.join(rules)}")
        good, words = rules[key]
        if not good(v): raise InputError(f"{where}: '{key}' must be {words}")


def read_job(path):
    try: job = json.loads(path.read_text(encoding="utf-8"))
    except FileNotFoundError: raise InputError(f"{path} is missing")
    except (OSError, ValueError) as e: raise InputError(f"{path}: {e}")
    _look(job, KNOWN, ("unit", "kind", "master", "actions"), "unit.json")
    table, size = timing(job["kind"]), SETTINGS["kinds"][job["kind"]]["frame"]
    for k, p in job.get("anchors", {}).items():
        if not all(0 <= v < size for v in p): raise InputError(f"unit.json: anchor '{k}' lies outside the canvas of {size}")
    for action, a in job["actions"].items():
        if action not in table: raise InputError(f"a {job['kind']} has no action '{action}'. It has: {', '.join(table)}")
        _look(a, ACTION, ("clip",), action)
        hits = table[action]["hits"]
        if hits and "color" not in job: raise InputError(f"unit.json: 'color' is missing. The smear frame of {action} is drawn in it")
        wrong = [k for k in ("back", "hit", "smear") if k in a and not hits]
        if wrong: raise InputError(f"{action}: '{wrong[0]}' is only for attacks")
        for e in a.get("effects", []):
            if e["frame"] > table[action]["frames"]: raise InputError(f"{action}: effect {e['id']} is after the last frame")
            if e["at"] != "pivot" and e["at"] not in job.get("anchors", {}):
                raise InputError(f"{action}: effect {e['id']} is at '{e['at']}', which is not in anchors")
    return job
