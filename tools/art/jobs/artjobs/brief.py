"""The brief of one picture (north star, step 1), and the words that are sent. They are made from the brief and from nothing else:
a job has no words of its own, so no word can ask for what the brief forbids.

A figure: art-src/units/<unit>/brief/<step>.json. Fields and an example: ../README.md, "The brief".
"""
import hashlib
import json
import math
import re

from . import JOBS, Refused, guard

NORTH = json.loads((JOBS / "north_star.json").read_text(encoding="utf-8"))
COMMON = {"schema": str, "unit": str, "step": str, "light": str, "background": str}
FIGURE = {**COMMON, "announces": str, "who": str, "action": str, "feeling": str, "gaze": str, "eye_colour": str, "eye_hue": (int, float), "hands": dict, "hands_look": str, "legs": str,
          "camera": dict, "diagonal": str, "transformed": dict, "told_apart": dict, "one_side": dict}
THING = {**COMMON, "what": str, "form": str, "material": str, "use": str, "shape": str}
SIDES = ("left", "right")
LEGS = {"hip": "Cut at the hips", "thigh": "Cut at the middle of the thighs", "whole": "The whole body, both legs side by side, with hip, knee and ankle of each"}
APART = {"pose", "face", "aura", "field"}

# What brought the four refused pictures, in the words it was asked for. R95, R96, docs/ART_EVIDENCE.md. The brief says what is wanted, so none of these is ever needed.
LENS = re.compile(r"\b(fish ?eye|wide angle|fore ?shorten\w*|worm s eye|from (far|deep) below|from (straight )?(above|below)|(at|to|toward|towards|into|onto|against) (the |our )?(lens|camera|viewer|screen|us)|out of the (picture|frame)|close to (the )?(lens|camera|viewer|us)|soles?)\b")
FALLS = re.compile(r"\b(fall(s|ing)?|dives?|diving|jump(s|ing)? (down|at)|leap(s|ing)? (down|at))\b")  # A whole body on its way down, asked for in the action. Cloth may fall.
CROSSED = re.compile(r"\b(cross(ed|es|ing|legged)?|over (the|her|his|its) other|one leg (before|in front|over|behind)|tangled|entwined|splits?)\b")
OPEN = re.compile(r"\b(open|empty|idle|spread|outstretched|nothing|waves?|waving|claws?|pointing|reaching|reaches)\b")
JOB = re.compile(r"\b(holds?|grips?|rests?|draws|carries|leans|lies|presses|clasps?)\b")
# A thing is no figure. Told by its words here, by the person's yes, by what goes along, and by a look at what came (gate.py).
PEOPLE = re.compile(r"\b(wom[ae]n|m[ae]n|girls?|boys?|lad(y|ies)|child(ren)?|persons?|people|humans?|hero(es|ine|ines)?|knights?|warriors?|fighters?|mages?|witch(es)?|archers?|soldiers?|kings?|queens?|princess(es)?|monsters?|giants?|creatures?|bosses|enem(y|ies)|figures?|characters?"
                    r"|bod(y|ies)|faces?|heads?|eyes?|hair|hands?|fists?|fingers?|arms?|elbows?|shoulders?|legs?|thighs?|knees?|foot|feet|torso|portraits?|statues?|god(s|dess|desses)?|angels?|demons?|dancers?|duell?ists?|samurai|ninjas?|priest(s|ess|esses)?|dolls?|skulls?|skeletons?|busts?|silhouettes?|someone|somebody|she|her|he|him|his|kaeda|maren|rusk|oriel|tamsin|lumi|dorrin|moss)\b")


def place(unit, step): return f"art-src/units/{unit}/brief/{step}.json"


def shows(unit):
    """"figure" or "thing", told by the unit alone. A job cannot say it."""
    if unit in NORTH["things"]: return "thing"
    if re.fullmatch(NORTH["figures"], unit): return "figure"
    raise Refused(f"unit: {unit} is neither a hero, enemy or boss nor one of {', '.join(NORTH['things'])}. Units are added in north_star.json")


def _said(value, path=""):
    """Every text in it, with its place."""
    if isinstance(value, str): yield path, value
    elif isinstance(value, dict):
        for k, v in value.items():
            yield path, str(k)
            yield from _said(v, f"{path}.{k}" if path else str(k))


def read(root, unit, step):
    rel, kind = place(unit, step), shows(unit)
    try: about = json.loads((root / rel).read_text(encoding="utf-8"))
    except FileNotFoundError: raise Refused(f"brief: there is none at {rel}. No picture without a brief (north star, step 1)") from None
    except (OSError, ValueError): raise Refused(f"brief: {rel} cannot be read") from None
    check(about, unit, step, kind)
    if kind == "figure" and (hue := card_hue(root, unit)) is not None and about["eye_hue"] != hue: raise Refused(f"brief: eye_hue is {about['eye_hue']:g}, the hero's card says {hue:g} ({card(unit)}). A brief of another colour refuses every picture that is right")
    return about


def card(unit): return f"art-src/units/{unit}/card.md"


def card_hue(root, unit):
    """The hue of the eyes on the hero's card (north star, step 2), measured there in the approved picture. None without a card."""
    if not (root / card(unit)).is_file(): return None
    said = re.findall(r"^Eye hue: (\d{1,3})\b", (root / card(unit)).read_text(encoding="utf-8"), re.M)
    if len(said) != 1 or int(said[0]) >= 360: raise Refused(f"{card(unit)} has no line \"Eye hue: 94\", or more than one. It is measured in the approved picture: tools/art/judge/run.sh hue")
    return int(said[0])


def check(about, unit, step, kind):
    fields = FIGURE if kind == "figure" else THING
    if not isinstance(about, dict): raise Refused("brief: it is one JSON object")
    odd, missing = sorted(set(about) - set(fields)), sorted(set(fields) - set(about))
    if odd or missing: raise Refused(f"brief: {'unknown: ' + ', '.join(odd) if odd else ''}{'; ' if odd and missing else ''}{'not filled in: ' + ', '.join(missing) if missing else ''}")
    for k, what in fields.items():
        if not isinstance(about[k], what) or isinstance(about[k], bool): raise Refused(f"brief: {k} is not of its kind")
    if about["schema"] != "brief.v1" or about["unit"] != unit or about["step"] != step: raise Refused(f"brief: it is for {about['unit']} {about['step']}, the job is for {unit} {step}")
    for where, text in _said({k: v for k, v in about.items() if k not in ("schema", "unit", "step")}):
        if not re.search(r"\w", text): raise Refused(f"brief: {where} is empty")
        if len(text) > 300: raise Refused(f"brief: {where} has {len(text)} signs. Say it in at most 300")
        guard.check_text(text, f"brief, {where}")
        guard.check_sameness(text, f"brief, {where}")
        plain = " ".join(guard.words(text))
        for wrong, why in ((LENS, "asks for what comes at the lens or is seen from below. That brought crossed legs and claw hands (R95)"), (CROSSED, "lets limbs cross (R96)")):
            found = wrong.search(plain)
            # "us" is a gaze, and the only thing that may go to us.
            if found and not (where == "gaze" and plain in ("us", "at us")): raise Refused(f"brief: {where}: \"{found[0]}\" {why}")
        if where == "action" and FALLS.search(plain): raise Refused(f"brief: action: \"{FALLS.search(plain)[0]}\" is a whole body falling at the lens. That is what was refused (R95)")
        if re.search(r"(\b\w\b ){3}", plain + " "): raise Refused(f"brief: {where}: single letters in a row can hide a word")
        if kind == "thing" and PEOPLE.search(plain): raise Refused(f"brief: {where}: \"{PEOPLE.search(plain)[0]}\" speaks of a figure, and {unit} holds things. A figure needs its hero, a mannequin and the brief of a figure")
    if about["light"] not in SIDES: raise Refused("brief: light comes from one side: left or right")
    if kind == "figure": _figure(about, step)
    elif not re.fullmatch(r"\d{1,2}:\d{1,2}", about["shape"]): raise Refused("brief: shape is wide to high, such as 1:1 or 16:9")


def _figure(about, step):
    showcase = NORTH["steps"][step]["showcase"]
    if len(guard.words(about["feeling"])) > 2: raise Refused("brief: feeling is one word for the face")
    if re.search(r"\b(and|or|then)\b|[,;/]", about["gaze"]): raise Refused("brief: gaze is one point for both eyes")
    if set(about["hands"]) != set(SIDES): raise Refused("brief: hands says for the left and the right one of the picture what each does")
    for side, job in about["hands"].items():
        if not isinstance(job, str): raise Refused(f"brief: hands.{side} is not a text")
        plain = " ".join(guard.words(job))
        if plain != "not drawn" and (OPEN.search(plain) or not JOB.search(plain)): raise Refused(f"brief: hands.{side} holds, grips or rests on something, or is \"not drawn\". An open hand without a job comes with six fingers")
    if about["legs"] not in LEGS or (about["legs"] == "whole") == showcase: raise Refused(f"brief: legs is {'hip or thigh: a showcase is cut there (R95)' if showcase else 'whole: a key art shows hip, knee and ankle of each leg (R96)'}")
    camera = about["camera"]
    if set(camera) != {"height", "tilt"} or camera["height"] not in ("level", "a little below", "a little above") or type(camera["tilt"]) not in (int, float) or not 0 <= camera["tilt"] <= 15:
        raise Refused("brief: camera has height (level, a little below, a little above) and tilt (0 to 15 degrees)")
    if about["diagonal"] not in ("weapon", "hair", "cloth"): raise Refused("brief: diagonal is one: weapon, hair or cloth")
    if not math.isfinite(about["eye_hue"]) or not 0 <= about["eye_hue"] < 360: raise Refused("brief: eye_hue is the hue of the eyes on the hero's card, 0 to 360")
    if not all(isinstance(v, str) for v in about["transformed"].values()) or bool(about["transformed"]) != (step == "super_arts"): raise Refused("brief: transformed names the changes of Super Arts, and is empty for every other picture")
    if set(about["told_apart"]) != APART or not all(isinstance(v, str) for v in about["told_apart"].values()): raise Refused(f"brief: told_apart says {', '.join(sorted(APART))}: how it differs from the hero's other two (R88)")
    sides(about["one_side"], "brief: one_side")


def sides(parts, where):
    for name, part in parts.items():
        if not re.fullmatch(r"[a-z][a-z0-9_]{0,30}", name) or not isinstance(part, dict) or set(part) != {"name", "side"} or not isinstance(part["name"], str) or part["side"] not in SIDES: raise Refused(f"{where} holds the parts that sit on one side: {{\"plate\": {{\"name\": \"the shoulder plate\", \"side\": \"right\"}}}}, by the side of the picture")


def idea(about, mannequin):
    """One idea is one brief on one mannequin. Whatever is changed in either makes it another one, and there are two. Only spelling, case and signs do not count."""
    said = [f"{k}={' '.join(guard.words(v))}" for k, v in _said(about)] + [json.dumps([about.get("eye_hue"), about.get("camera")], sort_keys=True), mannequin or ""]
    return hashlib.sha256("\n".join(said).encode()).hexdigest()[:16]


def _where(n): return " and ".join([", ".join(map(str, n[:-1])), str(n[-1])]) if len(n) > 1 else str(n[0])


def _at(gaze): return gaze if re.match(r"(at|beyond|over|past|down|up|along|to) ", gaze) else f"at {gaze}"


def prompt(about, kind, heroes, draft):
    """heroes: how many pictures of the hero go along after the mannequin. draft: a draft that passed goes along as the last one."""
    end = f"Flat {about['background'].strip()} background, nothing else."
    if kind == "thing":
        along = f"Picture{'s' if heroes > 1 else ''} {_where(range(1, heroes + 1))} show{'' if heroes > 1 else 's'} the manner: the same line, the same shading.\n" if heroes else ""
        last = f"Picture {heroes + 1} is the draft of this picture.\n" if draft else ""
        return f"{along}{last}{about['what'].strip()}. {about['form'].strip()}. {about['material'].strip()}.\nModern anime card illustration: clean ink line, two flat steps of shadow with hard edges, one light from the {about['light']}.\n{end}"
    numbers = list(range(2, heroes + 2))
    change = "; ".join(f"{k}: {v.strip()}" for k, v in about["transformed"].items())
    clothes = f"clothes and weapon as in picture {numbers[-1]}, but: {change}" if change else "same clothes and weapon"
    lines = ["Picture 1 shows pose, framing and proportions only: copy them exactly.",
             f"{'Pictures' if heroes > 1 else 'Picture'} {_where(numbers)} show{'' if heroes > 1 else 's'} who this is: same face, same body, {clothes}."]
    if draft: lines.append(f"Picture {heroes + 2} is the draft of this picture.")
    lines.append(f"{about['who'].strip()}. {about['action'].strip()}, {about['feeling'].strip()}. {LEGS[about['legs']]}.")
    lines += [f"The hand at the {side} of the picture {about['hands'][side].strip()}." for side in SIDES if guard.words(about["hands"][side]) != ["not", "drawn"]]
    lines += [f"Both eyes look {_at(about['gaze'].strip())}. {about['eye_colour'].strip().capitalize()}, the same in both.", f"{about['hands_look'].strip().capitalize()}.",
              f"Modern anime card illustration: clean ink line, two flat steps of shadow with hard edges, one light from the {about['light']}.", end]
    return "\n".join(lines)


def mend(about, part):
    """The words for a repair: the whole new part and nothing else."""
    what, _, side = part.partition("_")
    if what == "hand": said = f"{about['hands_look'].strip().capitalize()}. This hand {about['hands'][side].strip()}. Four fingers and a thumb."
    elif what == "eyes": said = f"One {re.sub(r' *eyes?$', '', about['eye_colour'].strip().lower())} eye that looks {_at(about['gaze'].strip())}."
    else: said = f"{about['one_side'][side]['name'].strip().capitalize()}."
    return f"Only the white part of the mask is painted: {said}\nThe same clean ink line, the same two flat steps of shadow with hard edges, one light from the {about['light']}."
