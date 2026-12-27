"""What a score sheet of the film (tools/motion/scores) may say: one list of fields for each kind of line, one list of words for each word.
A field nobody knows would silently be another picture, so it is refused by its name. What the app itself refuses: reader.py."""
import json

from .reader import EFFECTS, LAYERS, ORIGINS, SHOWCASES, is_number, say
from .settings import SETTINGS, InputError

POSES = ("stand", "windup", "punch", "hurt", "knee")  # of the enemy; the short ones between them come by themselves
LOOKS = ("", "plain", "tense", "fire", "white")
STATES = {0: "whole", 1: "breaking", 2: "freed"}
NUMBER, DAMAGE, SECONDS, SWITCH, WHOLE, TEXT, NUMBERS = "a number", "a whole number, 0 or more", "a number, 0 or more", "0, 1, true or false", "a whole number", "a text", "a list of whole numbers, 0 or more"
is_damage = lambda v: type(v) is int and 0 <= v < 10 ** 12
FITS = {DAMAGE: is_damage, NUMBER: is_number, SECONDS: lambda v: is_number(v) and v >= 0, SWITCH: lambda v: type(v) in (bool, int, float) and v in (0, 1),
        WHOLE: lambda v: is_number(v) and v == int(v), TEXT: lambda v: isinstance(v, str), NUMBERS: lambda v: isinstance(v, list) and all(map(is_damage, v))}


def fields(needed, **more): return needed, {**needed, **more}


def numbers(words, kind=NUMBER): return {w: kind for w in words.split()}


VEIL = fields({"at": NUMBER, "for": SECONDS}, much=SECONDS, color=TEXT, hit=WHOLE, **numbers("in out", SECONDS))
LINES = {
    "body": fields({"at": NUMBER, "pose": TEXT}, look=LOOKS, ease=("in", "out"), step=WHOLE, go=SECONDS, **numbers("x y rot punch shade shade_x"), **numbers("flash right stiff behind", SWITCH)),
    "effects": fields({"at": NUMBER, "what": EFFECTS}, layer=LAYERS, tone=("", "storm", "deep"), flip=("", "h"), color=TEXT, gives=SWITCH, **{"from": TEXT, "for": SECONDS},
                      **numbers("x y x1 y1 w rot hot alpha thin slim flat thick tall size grow reach up wide spread ang g"), **numbers("hit n seed", WHOLE)),
    "hits": fields({"at": NUMBER}, numbers=NUMBERS, row=WHOLE, **numbers("push life cut x y ny cx punch"), **numbers("big core on flash", SWITCH)),
    "giant": fields({"at": NUMBER, "pose": POSES}, hit=WHOLE),
    "stagger": fields({"at": NUMBER, "for": SECONDS}, **numbers("rot x sink")),
    "camera": fields({"at": NUMBER, "zoom": NUMBER, "for": SECONDS}, hit=WHOLE, **{"from": ORIGINS}, **numbers("x y"), **numbers("go back", SECONDS)),
    "dark": VEIL, "flood": VEIL,
    "weapon": fields({"at": NUMBER, "state": tuple(STATES)}),
    "freeze": fields({"at": NUMBER, "for": SECONDS}),
    "shake": fields({"at": NUMBER, "for": SECONDS, "much": NUMBER})}
OBJECTS = {"showcase": fields({"kind": tuple(SHOWCASES)}, name=TEXT), "total": fields({"at": NUMBER, "sum": DAMAGE, "for": SECONDS})}
SHEET = {"length": SECONDS, "start": SECONDS, "gives": NUMBER, **numbers("ability name rules", TEXT)}
IN_ORDER = ("body", "hits", "giant", "weapon")  # what stands until the next line comes


def read(path):
    """The sheet as it lies there, or in words why not."""
    try:
        if path.stat().st_size > SETTINGS["motion"]["most_kb"] * 1024: raise InputError(f"{path} is larger than {SETTINGS['motion']['most_kb']} KB. No ability is")
        return json.loads(path.read_text(encoding="utf-8"))
    except (OSError, ValueError, RecursionError) as e: raise InputError(f"{path} cannot be read: {type(e).__name__}") from None


def fitting(where, value, needed, known):
    if not isinstance(value, dict): raise InputError(f"{where}: this is no line with fields")
    for k, v in value.items():
        if k not in known: raise InputError(f"{where}: nobody knows \"{k}\". Known: {', '.join(known)}")
        rule = known[k]
        if isinstance(rule, tuple):
            if type(v) not in (str, int) or v not in rule: raise InputError(f"{where}: nobody knows the {k} \"{v}\". Known: {', '.join(map(str, rule))}")
        elif not FITS[rule](v): raise InputError(f"{where}: {k} is {v!r}, and must be {rule}")
    for k in needed:
        if k not in value: raise InputError(f"{where}: {k} is missing")


def check(where, sheet, poses):
    """poses: the drawings of the hero that exist, and "none"."""
    if not isinstance(sheet, dict): raise InputError(f"{where}: this is no score sheet")
    unknown = sorted(set(sheet) - set(SHEET) - set(LINES) - set(OBJECTS))
    if unknown: raise InputError(f"{where}: nobody writes {', '.join(unknown)} for the app")
    fitting(where, {k: v for k, v in sheet.items() if k in SHEET}, ("length",), SHEET)
    for k in OBJECTS:
        if k in sheet: fitting(f"{where}, {k}", sheet[k], *OBJECTS[k])
    most = SETTINGS["motion"]["most_lines"]
    for k in LINES:
        lines = sheet.get(k, [])
        if not isinstance(lines, list): raise InputError(f"{where}: {k} must be a list")
        if len(lines) > most: raise InputError(f"{where}: {k} has {len(lines)} lines, {most} are the most")
        for i, line in enumerate(lines, 1): fitting(f"{where}, {k} {i}", line, *LINES[k])
        if k in IN_ORDER and any(b["at"] <= a["at"] for a, b in zip(lines, lines[1:])): raise InputError(f"{where}: the {k} do not follow one another")
    start, body = sheet.get("start", 0), sheet.get("body", [])
    if not body or body[0]["at"] > start: raise InputError(f"{where}: no line of the body says what is to be seen at its start")
    for i, b in enumerate(body, 1):
        if b["pose"] not in poses: raise InputError(f"{where}, body {i}: there is no drawing \"{b['pose']}\". Known: {', '.join(sorted(poses))}")
        if b["at"] >= sheet["length"]: raise InputError(f"{where}, body {i}: it comes at {say(b['at'])}, and the sheet ends at {say(sheet['length'])}")
    for i, h in enumerate(sheet.get("hits", []), 1):
        if not h.get("on") and "cut" not in h: raise InputError(f"{where}, hits {i}: cut is missing, the angle of the cut")
