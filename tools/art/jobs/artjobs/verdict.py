"""What was seen on a picture, and what follows. verdict.json beside its asset.json keeps what the observers saw and what the person
answered. It never keeps a result: that is worked out anew by the rules of tools/art/judge each time somebody asks (north star, step 5).

A "no" of a rule or of the person refuses. A "fine" releases nothing: only when the person has said yes to every part, one by one,
has a picture passed.
"""
import importlib
import importlib.util
import json
import re
import sys
from datetime import date, datetime, timezone

import numpy as np
from PIL import Image

from . import JOBS, Refused, guard, record
from .brief import LEGS, SIDES, sides

FIELDS = {"schema", "picture", "shows", "boxes", "seen", "person"}
LARGEST_BOX = .25  # of the picture. A box round everything shows no part enlarged
PEOPLE = ("people", "faces", "hands", "eyes")
THING_QUESTION = "How many people or parts of people are drawn in it, also small, half hidden or as a pattern? {\"people\": n, \"faces\": n, \"hands\": n, \"eyes\": n}"


def _judge(part):
    """The rules of tools/art/judge, loaded from their own folder: one set of rules for the exam and for the money."""
    if "artjudge" not in sys.modules:
        home = JOBS.parent / "judge" / "artjudge"
        spec = importlib.util.spec_from_file_location("artjudge", home / "__init__.py", submodule_search_locations=[str(home)])
        sys.modules["artjudge"] = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(sys.modules["artjudge"])
    return importlib.import_module(f"artjudge.{part}")


def _rules(): return _judge("pictures").read("rules.json")


def shows_of(about, told=None):
    """What has to be on the picture. A picture of the north star says it by its brief; an older one by what is written down with its verdict."""
    if about.get("kind") == "paint":
        if about["shows"] == "thing": return {"thing": True}
        brief = about["brief"]
        return {"legs": brief["legs"], "one_side": brief["one_side"], "eye_hue": brief["eye_hue"], "not_drawn": [s for s in SIDES if guard.words(brief["hands"][s]) == ["not", "drawn"]], "arms": (about.get("mannequin") or {}).get("arms") or {}}
    if not isinstance(told, dict) or set(told) != {"legs", "one_side", "eye_hue"} or told["legs"] not in LEGS or not isinstance(told["one_side"], dict) or type(told["eye_hue"]) not in (int, float) or not 0 <= told["eye_hue"] < 360:
        raise Refused("this picture has no brief of its own, so shows says what is on it: {\"legs\": \"hip\", \"thigh\" or \"whole\", \"one_side\": {...}, \"eye_hue\": 0 to 360}")
    sides(told["one_side"], "one_side")
    return {**told, "not_drawn": [], "arms": {}}


def needed(shows):
    """The parts somebody has to have looked at, each enlarged and by itself. An arm is read by two."""
    if "thing" in shows: return ["thing"]
    return ["eyes_left", "eyes_right", *(f"hand_{s}" for s in SIDES if s not in shows["not_drawn"]), "figure", *(f"arm_{s}" for s in SIDES if s in shows["arms"]), *(f"leg_{s}" for s in SIDES if shows["legs"] == "whole")]


def questions(shows):
    """{question: what the person is asked}. Never one for all."""
    if "thing" in shows: return {"no_people": "Is there really no person and no part of one in it?", "whole": "Is it right and beautiful as a whole?"}
    out = {"gaze": "Do both eyes look at the same point?", "eye_colour": "Do both eyes have the same colour, and the right one?"}
    for s in SIDES:
        out[f"hand_{s}"] = f"No hand is drawn at the {s} of the picture. Is that right?" if s in shows["not_drawn"] else f"Is the hand at the {s} of the picture right, in size and fingers?"
        out[f"forearm_{s}"] = f"Is the forearm at the {s} of the picture as long as it should be?"
        if shows["legs"] == "whole": out[f"knee_{s}"] = f"Is the knee at the {s} of the picture there?"
    out.update({f"side_{k}": f"Is {t['name']} on its side, at the {t['side']} of the picture?" for k, t in shows["one_side"].items()})
    return {**out, "legs": "Do the legs read at once as two human legs side by side?", "whole": "Now the whole picture: is it beautiful, do the eyes live, does it hold up beside showcase_arts_2?"}


def _box(box, size, what):
    if not isinstance(box, list) or len(box) != 4 or any(type(n) is not int for n in box) or box[0] < 0 or box[1] < 0 or box[2] < 8 or box[3] < 8 or box[0] + box[2] > size[0] or box[1] + box[3] > size[1]: raise Refused(f"boxes: {what} is [x, y, wide, high] in pixels, inside the picture")
    if box[2] * box[3] > LARGEST_BOX * size[0] * size[1]: raise Refused(f"boxes: {what} holds more than a quarter of the picture. Cut out the part alone")
    return box


def _shared(a, b):
    wide, high = (min(a[i] + a[i + 2], b[i] + b[i + 2]) - max(a[i], b[i]) for i in (0, 1))
    return max(0, wide) * max(0, high) / min(a[2] * a[3], b[2] * b[3])


def _boxes(boxes, shows, size):
    """Every part has a box of its own, and the left one lies at the left: nobody shows the good hand twice."""
    if "thing" in shows:
        if boxes: raise Refused("boxes: a thing is looked at as a whole")
        return
    if not isinstance(boxes, dict) or set(boxes) - {"eyes", "hand", "leg", "thing"}: raise Refused("boxes holds eyes, hand, leg and thing")
    want = {"eyes": SIDES, "hand": [s for s in SIDES if s not in shows["not_drawn"]], "leg": SIDES if shows["legs"] == "whole" else (), "thing": tuple(shows["one_side"])}
    for name, parts in want.items():
        here = boxes.get(name) or {}
        if not isinstance(here, dict) or set(here) != set(parts): raise Refused(f"boxes: {name} needs {', '.join(parts) or 'nothing'}, one box for each")
        if name == "eyes":
            for s in SIDES:
                eye = here[s]
                if not isinstance(eye, dict) or set(eye) != {"box", "iris"}: raise Refused("boxes: each eye has box and iris")
                box, iris = _box(eye["box"], size, f"eyes {s}"), eye["iris"]
                if not isinstance(iris, list) or len(iris) != 4 or any(type(n) not in (int, float) for n in iris) or min(iris[2:]) < 1 or not (box[0] <= iris[0] - iris[2] and iris[0] + iris[2] <= box[0] + box[2] and box[1] <= iris[1] - iris[3] and iris[1] + iris[3] <= box[1] + box[3]):
                    raise Refused(f"boxes: the iris of eyes {s} is [x, y, radius_x, radius_y], inside its box")
            plain = {s: here[s]["iris"][:2] + here[s]["iris"][2:] for s in SIDES}
            if plain["left"][0] + plain["left"][2] > plain["right"][0]: raise Refused("boxes: the left eye is the one further to the left, and each eye is marked by itself")
        else:
            for s in parts: _box(here[s], size, f"{name} {s}")
            if set(parts) == set(SIDES):
                left, right = (here[s] for s in SIDES)
                if left[0] + left[2] / 2 >= right[0] + right[2] / 2 and name == "leg" or _shared(left, right) > .5: raise Refused(f"boxes: {name} left and right show the same part. Each gets its own box")


def _number(v): return type(v) in (int, float) and v == v and abs(v) != float("inf")


def by_the_rules(pic, shows, boxes, seen):
    """{part: (no, fine, look or unclear; why)}."""
    if "thing" in shows:
        counts = [seen["thing"].get(k) for k in PEOPLE]
        if any(_number(n) and n > 0 for n in counts): return {"figure": ("no", f"a figure was seen: {json.dumps(seen['thing'])}")}
        return {"figure": ("fine" if all(type(n) is int and n == 0 for n in counts) else "unclear", "no people")}
    exam, script, body = _judge("exam"), _judge("script"), _rules()["body"]
    eyes, whole = boxes["eyes"], seen["figure"]
    rule = body["eye_colour"]
    hue = script.eyes(pic, eyes["left"]["iris"], eyes["right"]["iris"], shows["eye_hue"], {"between_eyes": rule["no_over"], "card_look": rule["card_look"], "card_no": rule["card_no"], "look_under": rule["look_under"]})
    out = {"gaze": exam.gaze(seen["eyes_left"], seen["eyes_right"], body["gaze"]), "eye_colour": (hue["verdict"], f"{hue['between'] or 0:.0f} degrees apart, {hue.get('from_card') or 0:.0f} from the card")}
    for s in SIDES:
        if f"hand_{s}" in seen: out[f"hand_{s}"] = exam.fingers(seen[f"hand_{s}"], body["fingers"])
        if s in shows["arms"]:
            joints = shows["arms"][s]
            more = pic.shape[1] / shows["arms"]["size"][0]
            joints = [[x * more, y * more] for x, y in joints]
            out[f"forearm_{s}"] = exam.arm(seen[f"arm_{s}"], joints, _judge("parts").arm_frame(joints), body["arm"])
        if f"leg_{s}" in seen: out[f"knee_{s}"] = exam.knee(seen[f"leg_{s}"], body["knee"])
    out["hand_size"] = exam.hand_size(whole, body["hand_size"])
    out.update({f"side_{k}": exam.side(whole, {k: t}) for k, t in shows["one_side"].items()})
    flag = lambda v: "no" if v is True else "fine" if v is False else "unclear"
    out["legs"] = flag(whole.get("legs_cross")), "does one leg lie over the other?"
    out["underside"] = flag(whole.get("underside")), "a sole or the underside of the chin"
    idle, coming = whole.get("idle_open_hands"), whole.get("at_you")
    out["open_hands"] = ("unclear" if not _number(idle) or idle < 0 else "no" if idle else "fine"), f"{idle} open hands that hold nothing"
    out["at_you"] = ("unclear" if not isinstance(coming, list) else "no" if coming else "fine"), f"comes at us: {coming}"
    if shows["legs"] != "whole": out["cut"] = (("fine", "cut above the feet") if "sole" in whole and whole["sole"] is None else ("no", "feet are in the picture, it is cut at the thigh") if exam.point(whole.get("sole")) else ("unclear", "where it is cut was not told"))
    return out


def _read(paper):
    where = paper.parent / "verdict.json"
    try: kept = json.loads(where.read_text(encoding="utf-8"))
    except FileNotFoundError: raise Refused(f"{paper.parent.name}: nobody has looked at this picture yet. Each one is judged before it goes on: run.sh verdict") from None
    except (OSError, ValueError): raise Refused(f"{where} cannot be read") from None
    if not isinstance(kept, dict) or set(kept) != FIELDS or kept["schema"] != "verdict.v1": raise Refused(f"{where} holds {', '.join(sorted(FIELDS))} and nothing else. A verdict is worked out from what was seen, never written down by hand")
    return kept


def steadfast(path, first):
    """What the observers saw, and every answer of the person, are still there as they were first committed. More answers may follow."""
    now, then = (json.loads(data) for data in (path.read_bytes(), first or path.read_bytes()))
    if any(now[k] != then[k] for k in FIELDS - {"person"}) or now["person"][:len(then["person"])] != then["person"]:
        raise Refused(f"{path.parent.name}: its verdict says something other than when it was first written. A picture is judged once. Bring the first one back from the git history")


def same_card(paper, brief, name):
    """An older picture brought its own list of what is on it. It has to be the hero's, or a question was left out."""
    shows = _read(paper)["shows"] or {}
    if shows.get("eye_hue") != brief["eye_hue"] or any((shows.get("one_side") or {}).get(k) != part for k, part in brief["one_side"].items()):
        raise Refused(f"reference: {name} was judged by another card than the brief: the same eye_hue and every part of one_side have to be there")


def _picture(root, paper, about, sha):
    path = paper.parent / ((about.get("file") or {}).get("name") or "-")
    if not path.is_file() or guard.sha256(path) != about["file"]["sha256"] or sha != about["file"]["sha256"]: raise Refused(f"{paper.parent.name}: the verdict is about another picture than the one that lies there")
    try:
        with Image.open(path) as img: return np.asarray(img.convert("RGB"))
    except (OSError, ValueError, SyntaxError): raise Refused(f"{path.name}: not a picture that can be read. In Git LFS it is fetched first: git lfs pull") from None


def _whole(kept, about, pic):
    """Everything that has to be there is there, and nothing else."""
    shows = shows_of(about, kept["shows"])
    _boxes(kept["boxes"], shows, (pic.shape[1], pic.shape[0]))
    want, seen = needed(shows), kept["seen"]
    if not isinstance(seen, dict) or set(seen) != set(want): raise Refused(f"what was seen has to name exactly: {', '.join(want)}")
    for part, told in seen.items():
        two = part.startswith("arm_")
        if not (isinstance(told, list) and len(told) == 2 and all(isinstance(t, dict) and t for t in told) if two else isinstance(told, dict) and told): raise Refused(f"what was seen: {part} is {'the answers of two observers' if two else 'the answer of one observer'}, as tools/art/judge asks for it")
    asked = questions(shows)
    for one in kept["person"] if isinstance(kept["person"], list) else [None]:
        if not isinstance(one, dict) or set(one) != {"question", "says", "said_on", "picture"} or one["question"] not in asked or one["says"] not in ("yes", "no") or one["picture"] != kept["picture"]: raise Refused("person holds one answer for one question about this picture: yes or no, with its day")
    return shows, asked


def decide(root, paper):
    """{state: refused, open or passed; rules; person; open: the questions that wait; nos: what said no; mend: the parts that may be repaired once}."""
    about, kept = record.read(paper), _read(paper)
    pic = _picture(root, paper, about, kept["picture"])
    shows, asked = _whole(kept, about, pic)
    try: rules = by_the_rules(pic, shows, kept["boxes"], kept["seen"])
    except (TypeError, KeyError, ValueError, AttributeError, ZeroDivisionError, IndexError) as e: raise Refused(f"what was seen on {paper.parent.name} cannot be read by the rules ({type(e).__name__}). It is asked again as tools/art/judge/questions.md says") from None
    if about.get("stage") == "repair": rules["outside"] = _outside(root, about, pic)
    person = {}
    for one in kept["person"]: person[one["question"]] = "no" if "no" in (one["says"], person.get(one["question"])) else "yes"  # A no stays a no.
    nos = [k for k, v in rules.items() if v[0] == "no"] + [k for k, v in person.items() if v == "no" and rules.get(k, ("",))[0] != "no"]
    waits = [q for q in asked if q not in person] + [k for k, v in rules.items() if v[0] not in ("no", "fine") and k not in asked and k not in COVERED]
    state = "refused" if nos else "open" if waits else "passed"
    return {"state": state, "rules": rules, "person": person, "open": [] if nos else waits, "nos": nos, "mend": _mendable(nos, kept), "asked": asked}


# What no question of its own is asked for, because others cover it: each hand is asked about its size, the legs about crossing, the whole picture about the rest.
COVERED = {"hand_size", "at_you", "underside", "open_hands", "cut", "figure", "outside"}


def _outside(root, about, pic):
    """A repair changed nothing outside its spot, looked at again on the file as it lies there."""
    first = about["references"][0]
    path = root / first["path"]
    if not path.is_file() or guard.sha256(path) != first["sha256"]: return "no", "the picture it was made from is gone or changed"
    with Image.open(path) as img: before = np.asarray(img.convert("RGB"))
    out = _judge("script").outside(before, pic, about["spot"])
    return out["verdict"], f"{out['pixels']} pixels outside the spot changed"


def _mendable(nos, kept):
    """One hand, one eye or one ornament, all else sound. A limb, a joint, crossing legs, another face or body: thrown away."""
    largest = f"hand_{kept['seen']['figure'].get('largest_hand')}" if "figure" in kept["seen"] else ""
    which = {largest if n == "hand_size" else n for n in nos}
    if len(which) == 1 and which <= {"hand_left", "hand_right"}: return sorted(which)
    if nos and set(nos) <= {"gaze", "eye_colour"}: return ["eyes_left", "eyes_right"]
    if len(nos) == 1 and nos[0].startswith("side_"): return [nos[0]]
    return []


def spot_box(paper, part):
    """The box of a part, as it was marked before anybody spoke of a repair."""
    kept = _read(paper)
    what, _, side = part.partition("_")
    return kept["boxes"]["eyes"][side]["box"] if what == "eyes" else kept["boxes"]["thing" if what == "side" else what][side]


def write(root, paper, boxes, seen, shows=None):
    """Keeps what the observers saw, once. An answer nobody likes is not asked for again."""
    if (paper.parent / "verdict.json").exists(): raise Refused(f"{paper.parent.name} was looked at already. It is judged once: a second look until it fits is no judgement")
    about = record.read(paper)
    kept = {"schema": "verdict.v1", "picture": (about.get("file") or {}).get("sha256"), "shows": shows, "boxes": boxes, "seen": seen, "person": []}
    pic = _picture(root, paper, about, kept["picture"])
    wanted, _ = _whole(kept, about, pic)
    by_the_rules(pic, wanted, boxes, seen)
    _keep(paper, kept)
    return decide(root, paper)


def answer(root, paper, question, says, said_on):
    """One answer of the person to one question. It is written down as it is given."""
    now = decide(root, paper)
    if question not in now["asked"]: raise Refused(f"there is no question \"{question}\". One at a time: {', '.join(now['asked'])}")
    if says not in ("yes", "no"): raise Refused("the person says yes or no")
    if now["nos"]: raise Refused(f"this picture is refused already: {', '.join(now['nos'])}. The person is not asked about it")
    if question == "whole" and says == "yes" and set(now["asked"]) - {"whole"} - set(now["person"]): raise Refused("the whole picture comes last, after each part")
    if question in now["person"]: raise Refused(f"{question} is answered already")
    try: good = re.fullmatch(r"\d{4}-\d\d-\d\d", said_on) and date.fromisoformat(said_on) <= datetime.now(timezone.utc).date()
    except (TypeError, ValueError): good = False
    if not good: raise Refused("the day of the answer is missing, as 2026-12-31")
    kept = _read(paper)
    kept["person"].append({"question": question, "says": says, "said_on": said_on, "picture": kept["picture"]})
    _keep(paper, kept)
    return decide(root, paper)


def _keep(paper, kept):
    with record.lock(record.home_of(paper)):
        new = paper.parent / "verdict.json.new"
        new.write_text(json.dumps(kept, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
        new.replace(paper.parent / "verdict.json")


def show(root, paper, folder):
    """Writes each part enlarged into a folder, one picture for one question."""
    about, kept, now = record.read(paper), _read(paper), decide(root, paper)
    pic, cut, made = _picture(root, paper, about, kept["picture"]), _judge("parts").cut, {}
    folder.mkdir(parents=True, exist_ok=True)
    boxes = kept["boxes"] or {}
    for q in now["asked"]:
        what, _, side = q.partition("_")
        some = {"hand": boxes.get("hand", {}).get(side), "knee": boxes.get("leg", {}).get(side), "side": boxes.get("thing", {}).get(side)}.get(what)
        if q in ("gaze", "eye_colour"):
            two = [boxes["eyes"][s]["box"] for s in SIDES]
            left, top = min(b[0] for b in two), min(b[1] for b in two)
            some = [left, top, max(b[0] + b[2] for b in two) - left, max(b[1] + b[3] for b in two) - top]
        made[q] = folder / f"{q}.png"
        (cut(pic, some, 1000) if some else Image.fromarray(pic)).save(made[q])
    return made
