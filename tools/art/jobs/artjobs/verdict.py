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
from PIL import Image, ImageDraw

from . import JOBS, Refused, guard, mend, record, reviewed
from .brief import LEGS, NORTH, SIDES, sides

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
        if shows["legs"] == "whole": out.update({f"knee_{s}": f"Is the knee at the {s} of the picture there?", f"foot_{s}": f"Is the foot at the {s} of the picture there, whole and right?"})
    out.update({f"side_{k}": f"Is {t['name']} on its side, at the {t['side']} of the picture?" for k, t in shows["one_side"].items()})
    return {**out, "legs": "Do the legs read at once as two human legs side by side?", "whole": "The whole picture: is it beautiful, do the eyes live, is it as good as the best one we have?"}


# Asked beside the others when the rules cannot tell or say "look": one question for each such point, never one for two.
EXTRA = {
    "hand_size": "Is the largest hand no larger than it should be beside the face?",
    "at_you": "Does no foot, knee, hand or weapon come at us out of the picture?",
    "underside": "Do we see no sole and no chin from below?",
    "open_hands": "Is there no open hand that hangs there and holds nothing?",
    "cut": "Is the picture cut above the feet, with no foot in it?",
    "outside": "Is everything outside the repaired spot just as it was?",
    "figure": "Is there surely no person in it, also not small or half hidden?",
}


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
    if not isinstance(boxes, dict) or set(boxes) - {"eyes", "hand", "leg", "arm", "thing"}: raise Refused("boxes holds eyes, hand, arm, leg and thing")
    want = {"eyes": SIDES, "hand": [s for s in SIDES if s not in shows["not_drawn"]], "leg": SIDES if shows["legs"] == "whole" else (), "thing": tuple(shows["one_side"]),
            # An arm that is marked in the mannequin is found by its joints. Any other gets a box, so that the person sees it enlarged.
            "arm": [s for s in SIDES if s not in shows["arms"] and (s not in shows["not_drawn"] or s in (boxes.get("arm") or {}))]}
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


def _joints(shows, side, wide):
    """The arm of the mannequin in the pixels of this picture: a draft has half its size."""
    more = wide / shows["arms"]["size"][0]
    return [[x * more, y * more] for x, y in shows["arms"][side]]


def _hue(pic, shows, boxes):
    rule = _rules()["body"]["eye_colour"]
    return _judge("script").look_at(pic, boxes["eyes"]["left"]["iris"], boxes["eyes"]["right"]["iris"], shows["eye_hue"], {"between_eyes": rule["no_over"], "card_look": rule["card_look"], "card_no": rule["card_no"], "look_under": rule["look_under"]})


def by_the_rules(pic, shows, boxes, seen):
    """{part: (no, fine, look or unclear; why)}."""
    if "thing" in shows:
        counts = [seen["thing"].get(k) for k in PEOPLE]
        if any(_number(n) and n > 0 for n in counts): return {"figure": ("no", f"a figure was seen: {json.dumps(seen['thing'])}")}
        return {"figure": ("fine" if all(type(n) is int and n == 0 for n in counts) else "unclear", "no people")}
    exam, body = _judge("exam"), _rules()["body"]
    whole = seen["figure"]
    hue = _hue(pic, shows, boxes)
    out = {"gaze": exam.gaze(seen["eyes_left"], seen["eyes_right"], body["gaze"]), "eye_colour": (hue["verdict"], f"{hue['between'] or 0:.0f} degrees apart, {hue.get('from_card') or 0:.0f} from the card")}
    for s in SIDES:
        if f"hand_{s}" in seen: out[f"hand_{s}"] = exam.fingers(seen[f"hand_{s}"], body["fingers"])
        if s in shows["arms"]:
            joints = _joints(shows, s, pic.shape[1])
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


def _ours(paper, root): return root / "art-src" in paper.resolve().parents  # What lies in artifacts/ is pretend: nothing of it is kept or counted.


def _copy(root, sha): return reviewed.copy_of(root, "verdicts", f"{sha}.jsonl")


def _versions(root, sha):
    """(what the tool wrote, what lies in any commit): every verdict about these very bytes, wherever they lay."""
    copy = _copy(root, sha)
    tool = [json.loads(line) for line in reviewed._lines(copy.read_bytes())] if copy and copy.is_file() else []
    old = []
    for _, data in reviewed.ever(root, "verdict.json"):
        try: one = json.loads(data)
        except ValueError: continue
        if isinstance(one, dict) and one.get("picture") == sha and one not in tool: old.append(one)
    return tool, old


def _nos_before(root, paper, about, pic, sha):
    """Every no that was ever said about these bytes, by a rule or by the person. It stays, whatever was written later."""
    found = {}
    for one in (v for part in _versions(root, sha) for v in part):
        for told in one["person"] if isinstance(one.get("person"), list) else ():
            if isinstance(told, dict) and told.get("says") == "no": found[str(told.get("question"))] = "the person said no"
        try: rules = by_the_rules(pic, shows_of(about, one.get("shows")), one["boxes"], one["seen"])
        except (Refused, TypeError, KeyError, ValueError, AttributeError, ZeroDivisionError, IndexError): continue  # Never a whole verdict: nothing followed from it.
        _older(about, rules)
        found.update({k: v[1] for k, v in rules.items() if v[0] == "no"})
    return found


def _same_look(one, other): return all(one.get(k) == other.get(k) for k in FIELDS - {"person"})


def _missing(now, versions):
    """Answers about the same look that stand in one of the versions and not in this one."""
    found = []
    for then in versions:
        if _same_look(now, then): found += [one for one in then["person"] if one not in now["person"] and one not in found]
    return found


def _nothing_missing(root, paper, kept):
    if _ours(paper, root) and _missing(kept, _versions(root, kept["picture"])[0]):
        raise Refused(f"{paper.parent.name}: this file is an older one, the tool kept answers of the person that are not in it. First: run.sh restore {record.read(paper).get('unit', '<unit>')}")


def steadfast(root, paper, first):
    """What the observers saw is what was first written and first committed, and every answer of the person is still there. More may follow. The order says nothing: a no wins."""
    now, tool = _read(paper), _versions(root, _read(paper)["picture"])[0]
    first = json.loads(first) if first else None
    main = reviewed.on_main(root, paper.resolve().relative_to(root).as_posix())
    # Two machines may have looked at one picture. Then the look that main holds counts, and a no of the other one still stands (_nos_before).
    known = not tool or any(_same_look(now, then) for then in tool) or main is not None and _same_look(now, json.loads(main))
    if first and not _same_look(now, first) or not known:
        raise Refused(f"{paper.parent.name}: its verdict says something other than when it was first written. A picture is judged once. Bring the first one back from the git history or from main, or take this file away and: run.sh restore {record.read(paper).get('unit', '<unit>')}")
    if _missing(now, [*([first] if first else []), *tool]): raise Refused(f"{paper.parent.name}: its verdict says something other than when it was written, an answer of the person is not in it any more. It comes back with: run.sh restore {record.read(paper).get('unit', '<unit>')}")


def restore(root, paper, about):
    """Joins what the tool kept of this verdict with what lies here. Answers that went apart stand side by side, and a no wins. True when something was written."""
    sha = (about.get("file") or {}).get("sha256")
    if not sha or not _ours(paper, root): return False
    tool, old = _versions(root, sha)
    try: now = _read(paper)
    except Refused:  # Gone, or not to be read, such as with the marks of a conflict.
        versions = [one for one in [*tool, *old] if set(one) == FIELDS and isinstance(one["person"], list)]
        if not versions: return False
        now = {**versions[0], "person": []}
        now["person"] = _missing(now, versions)
    else:
        more = _missing(now, tool)
        if not more: return False
        now["person"] += more
    _put(root, paper, now)
    return True


def _put(root, paper, kept):
    """First the tool's own copy in the folder of git, then the file."""
    if _ours(paper, root) and (copy := _copy(root, kept["picture"])): reviewed.add(copy, json.dumps(kept, ensure_ascii=False).encode())
    new = paper.parent / "verdict.json.new"
    new.write_text(json.dumps(kept, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
    new.replace(paper.parent / "verdict.json")


def same_card(paper, brief, name):
    """An older picture brought its own list of what is on it. It has to be the hero's, or a question was left out.
    How much of the body it shows is its own: a whole figure may go along to a cut one, with the questions of a whole figure answered. Whether `legs` is true, the "cut" question asks."""
    shows = _read(paper)["shows"] or {}
    if shows.get("eye_hue") != brief["eye_hue"] or any((shows.get("one_side") or {}).get(k) != part for k, part in brief["one_side"].items()):
        raise Refused(f"reference: {name} was judged by another card than the brief: the same eye_hue and every part of one_side have to be there")


def _picture(root, paper, about, sha):
    path = paper.parent / ((about.get("file") or {}).get("name") or "-")
    guard.fetched(path)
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
        if not isinstance(one, dict) or set(one) != {"question", "says", "said_on", "picture", "number", "sheet", "words"} or one["question"] not in {**asked, **EXTRA} or one["says"] not in ("yes", "no") or one["picture"] != kept["picture"]: raise Refused("person holds one answer for one question about this picture: yes or no, with its day")
    return shows, asked


def _older(about, rules):
    """A picture from before the north star has no brief of its own. Where it is cut, and whether the script's colour is right, the person says."""
    if about.get("kind") == "paint": return
    if rules.get("cut", ("",))[0] == "fine": rules["cut"] = "look", "its papers do not say where it is cut"
    if rules.get("eye_colour", ("",))[0] == "no": rules["eye_colour"] = "look", rules["eye_colour"][1]


def decide(root, paper):
    """{state: refused, open or passed; rules; person; open: the questions that wait; nos: what said no; mend: the parts that may be repaired once}."""
    about = record.read(paper)
    file = paper.parent / ((about.get("file") or {}).get("name") or "-")
    guard.fetched(file)
    if file.is_file() and guard.sha256(file) != about["file"]["sha256"]: raise Refused(f"{paper.parent.name}: another picture lies there than the one of its record")
    if wrong := not_ordered(paper, about): return {"state": "refused", "rules": {"file": ("no", wrong)}, "person": {}, "open": [], "nos": ["file"], "mend": [], "asked": {}}
    told = _refused_before(root, paper, about)
    if told and not (paper.parent / "verdict.json").is_file(): return {"state": "refused", "rules": {}, "person": {}, "open": [], "nos": told, "mend": [], "asked": {}}  # Nobody has to look at it any more.
    kept = _read(paper)
    pic = _picture(root, paper, about, kept["picture"])
    shows, asked = _whole(kept, about, pic)
    before = _nos_before(root, paper, about, pic, kept["picture"]) if _ours(paper, root) else {}
    try: rules = by_the_rules(pic, shows, kept["boxes"], kept["seen"])
    except (TypeError, KeyError, ValueError, AttributeError, ZeroDivisionError, IndexError) as e: raise Refused(f"what was seen on {paper.parent.name} cannot be read by the rules ({type(e).__name__}). It is asked again as tools/art/judge/questions.md says") from None
    if about.get("stage") == "repair": rules["outside"] = _outside(root, about, paper.parent / about["file"]["name"])
    _older(about, rules)
    for part in [k for k, v in rules.items() if v[0] not in ("no", "fine") and k not in asked]: asked = {**{q: t for q, t in asked.items() if q != "whole"}, part: EXTRA[part], "whole": asked["whole"]}
    person = {}
    for one in kept["person"]: person[one["question"]] = "no" if "no" in (one["says"], person.get(one["question"])) else "yes"  # A no stays a no.
    nos = list(dict.fromkeys([k for k, v in rules.items() if v[0] == "no"] + [k for k, v in person.items() if v == "no"] + list(before) + told))
    waits = [q for q in asked if q not in person]
    state = "refused" if nos else "open" if waits else "passed"
    return {"state": state, "rules": rules, "person": person, "open": [] if nos else waits, "nos": nos, "mend": _mendable(nos, kept, about, pic), "asked": asked}


def _refused_before(root, paper, about):
    """["review", ...]: what a reviewer rejected, and every word that was written down against these very bytes. It outlives the record and the verdict."""
    found = ["review"] if (about.get("review") or {}).get("verdict") == "rejected" else []
    sha = (about.get("file") or {}).get("sha256")
    if sha and _ours(paper, root): found += [no for one in refused(root) if one["picture"] == sha for no in one.get("nos") or ["refused"]]
    return list(dict.fromkeys(found))


def not_ordered(paper, about):
    """Why a painted picture is not what was ordered, or None. Worked out from the file each time: a mark can be taken out of a record."""
    file = paper.parent / ((about.get("file") or {}).get("name") or "-")
    if about.get("kind") != "paint" or "artifacts" in paper.resolve().parts or not file.is_file(): return None
    rule, repair = NORTH["arrival"], about.get("stage") == "repair"
    came = paper.parent / "painted-patch.png" if repair and (paper.parent / "painted-patch.png").is_file() else file
    try:
        with Image.open(came) as img: kind, (wide, high) = img.format, img.size
        with Image.open(file) as img: whole = img.size
    except (OSError, ValueError, SyntaxError, Image.DecompressionBombError): return None  # In Git LFS, or broken: _picture() says it.
    if kind != "PNG": return f"a {kind} came, a PNG was ordered"
    if repair:
        if guard.sha256(came) == guard.sha256(file): return "the painted spot has another form than what was sent, nothing was pasted"
        return None
    asked = about.get("settings") or {}
    side, (left, right) = rule["sides"].get(asked.get("resolution")), map(int, (asked.get("shape") or "0:1").split(":"))
    if side and right and left and rule["area"][0] <= wide * high / side ** 2 <= rule["area"][1] and abs(wide / high * right / left - 1) <= rule["shape"]: return None
    return f"{whole[0]} x {whole[1]} came, {asked.get('resolution')} at {asked.get('shape')} was ordered"


def _outside(root, about, file):
    """A repair changed nothing outside its spot, looked at again on the file as it lies there."""
    first = about["references"][0]
    path = root / first["path"]
    if not path.is_file() or guard.sha256(path) != first["sha256"]: return "no", "the picture it was made from is gone or changed"
    with Image.open(path) as old, Image.open(file) as new:
        if old.info.get("icc_profile") != new.info.get("icc_profile"): return "no", "it has another colour profile, so every colour shows differently"
        before, after = (np.asarray(img.convert("RGBA")) for img in (old, new))
    out = _judge("script").outside(before, after, about["spot"])
    return out["verdict"], f"{out['pixels']} pixels outside the spot changed"


def _mendable(nos, kept, about, pic):
    """One hand, one eye or one ornament of a final, all else sound, and the spot small enough. A limb, a joint, crossing legs, another face or body: thrown away."""
    if about.get("kind") != "paint" or about.get("stage") != "final": return []
    out = []
    for part in _parts_to_mend(nos, kept):
        try: mend.spot_of((pic.shape[1], pic.shape[0]), _box_of(kept, part)); out.append(part)
        except Refused: pass
    return out


def _parts_to_mend(nos, kept):
    largest = f"hand_{kept['seen']['figure'].get('largest_hand')}" if "figure" in kept["seen"] else ""
    which = {largest if n == "hand_size" else n for n in nos}
    if len(which) == 1 and which <= {"hand_left", "hand_right"}: return sorted(which)
    if nos and set(nos) <= {"gaze", "eye_colour"}: return ["eyes_left", "eyes_right"]
    if len(nos) == 1 and nos[0].startswith("side_"): return [nos[0]]
    return []


def only_too_large(paper, nos, part): return (paper.parent / "verdict.json").is_file() and part in _parts_to_mend(nos, _read(paper))


def spot_box(paper, part):
    """The box of a part, as it was marked before anybody spoke of a repair."""
    return _box_of(_read(paper), part)


def _box_of(kept, part):
    what, _, side = part.partition("_")
    return kept["boxes"]["eyes"][side]["box"] if what == "eyes" else kept["boxes"]["thing" if what == "side" else what][side]


def _judge_once(root, paper):
    """The record, or Refused when this picture was looked at already or has no need of it."""
    about = record.read(paper)
    sha = (about.get("file") or {}).get("sha256")
    if wrong := not_ordered(paper, about): raise Refused(f"{paper.parent.name} is not what was ordered: {wrong}. It is refused as it came, nobody has to look at it")
    if (paper.parent / "verdict.json").exists() or _ours(paper, root) and any(_versions(root, sha)): raise Refused(f"{paper.parent.name} was looked at already. It is judged once: a second look until it fits is no judgement. A verdict that is gone comes back with: run.sh restore <unit>")
    if told := _refused_before(root, paper, about): raise Refused(f"{paper.parent.name} is refused already: {', '.join(told)}. Nobody has to look at it")
    return about


def write(root, paper, boxes, seen, shows=None):
    """Keeps what the observers saw, once. An answer nobody likes is not asked for again."""
    about = _judge_once(root, paper)
    kept = {"schema": "verdict.v1", "picture": (about.get("file") or {}).get("sha256"), "shows": shows, "boxes": boxes, "seen": seen, "person": []}
    pic = _picture(root, paper, about, kept["picture"])
    wanted, _ = _whole(kept, about, pic)
    by_the_rules(pic, wanted, boxes, seen)
    return _keep(root, paper, kept)


def answer(root, paper, says, words, said_on):
    """The person's answers to one sheet: "1 fine 2 fine 3 no", a word for every number of it, or none is taken. words: what they really said."""
    now, kept = decide(root, paper), _read(paper)
    _nothing_missing(root, paper, kept)
    if now["nos"]: raise Refused(f"this picture is refused already: {', '.join(now['nos'])}. The person is not asked about it")
    try: page = json.loads((paper.parent / "sheet.json").read_text(encoding="utf-8"))
    except (OSError, ValueError): raise Refused("there is no sheet with these numbers yet: run.sh ask") from None
    if not isinstance(page, dict) or page.get("picture") != kept["picture"]: raise Refused("the sheet shows another picture. Make a new one: run.sh ask")
    if not now["open"] or page.get("questions") != now["open"]: raise Refused("the sheet has other questions than those that are open now. Make a new one: run.sh ask")
    numbers = list(range(1, len(now["open"]) + 1))
    if not isinstance(says, str) or not re.fullmatch(r"(\s*\d+\s*:?\s*(fine|no)\b[\s,.;]*)+", says): raise Refused(f"a word for every number, fine or no: \"1 fine 2 no\", up to {numbers[-1]}")
    said = [(int(n), word) for n, word in re.findall(r"(\d+)\s*:?\s*(fine|no)\b", says)]
    given = [n for n, _ in said]
    twice, missing, odd = sorted({n for n in given if given.count(n) > 1}), sorted(set(numbers) - set(given)), sorted(set(given) - set(numbers))
    if twice: raise Refused(f"a word for every number, and one only: {twice[0]} stands there twice")
    if missing or odd: raise Refused(f"a word for every number. {'missing: ' + ', '.join(map(str, missing)) if missing else ''}{'not on the sheet: ' + ', '.join(map(str, odd)) if odd else ''}. Ask the person, never fill it in")
    if not isinstance(words, str) or not words.strip(): raise Refused("the person's own words go along, as they said them")
    try: good = re.fullmatch(r"\d{4}-\d\d-\d\d", said_on) and date.fromisoformat(said_on) <= datetime.now(timezone.utc).date()
    except (TypeError, ValueError): good = False
    if not good: raise Refused("the day of the answer is missing, as 2026-12-31")
    word = dict(said)
    kept["person"] += [{"question": q, "says": "yes" if word[n] == "fine" else "no", "said_on": said_on, "picture": kept["picture"], "number": n, "sheet": page["sheet"], "words": words.strip()} for n, q in zip(numbers, now["open"])]
    return _keep(root, paper, kept)


def _keep(root, paper, kept):
    """Gives what follows, and keeps a no where every later picture is held against it."""
    with record.lock(record.home_of(paper)): _put(root, paper, kept)
    now = decide(root, paper)
    if now["nos"]: refuse(root, paper, now["nos"])
    return now


def look(img):
    """16 x 16 signs of light and dark: the same for a picture that was only saved again, made smaller, grey or a little brighter."""
    small = np.asarray(img.convert("L").resize((17, 16), Image.Resampling.BOX)).astype(int)
    return small[:, 1:] > small[:, :-1]


def refuse(root, paper, nos):
    """One line about a refused picture: its bytes, its look and what it was made from. It outlives the picture."""
    if not _ours(paper, root): return
    about = record.read(paper)
    try:
        with Image.open(paper.parent / about["file"]["name"]) as img: signs = np.packbits(look(img)).tobytes().hex()
    except (OSError, ValueError, SyntaxError): return  # Without the file there is no look. Its verdict still says no to its bytes.
    unit = about.get("unit") or paper.parent.name
    body = [about["mannequin"]["sha256"]] if about.get("mannequin") else []
    line = json.dumps({"picture": about["file"]["sha256"], "look": signs, "name": paper.parent.resolve().relative_to(root / "art-src").as_posix(), "nos": sorted(nos), "made_from": [*body, *(r["sha256"] for r in about.get("references") or [])]}).encode()
    if copy := reviewed.copy_of(root, "refused", f"{unit}.jsonl"): reviewed.add(copy, line)
    reviewed.add(root / "art-src/units" / unit / "refused.jsonl", line)


def refused(root):
    """[every line about a refused picture]: of this folder, of the tool's own copy and of every commit, also when the picture is long gone."""
    good = lambda one: isinstance(one.get("picture"), str) and re.fullmatch("[0-9a-f]{64}", str(one.get("look"))) and isinstance(one.get("made_from"), list)
    parts = lambda data: [json.loads(line) for line in reviewed._lines(data)]
    for path in root.glob("art-src/units/*/refused.jsonl"):
        if not all(map(good, parts(path.read_bytes()))): raise Refused(f"{path.relative_to(root).as_posix()}: a line that nobody can read. Bring it back from the git history")
    files = [p.read_bytes() for p in root.glob("art-src/units/*/refused.jsonl")] + [data for _, data in reviewed.ever(root, "refused.jsonl")]
    if copies := reviewed.copy_of(root, "refused"): files += [p.read_bytes() for p in copies.glob("*.jsonl")]
    # Nobody can mend an old commit. A damaged line in one still says no to its bytes, only its look is not known.
    return [one if good(one) else {**one, "look": None, "made_from": [], "nos": one.get("nos") or ["refused"], "name": one.get("name", "?")}
            for one in {json.dumps(line, sort_keys=True): line for data in dict.fromkeys(files) for line in parts(data)}.values() if isinstance(one.get("picture"), str)]


def spots(pic, shows, boxes, seen):
    """{question: the box of its part}. What concerns the whole picture has none."""
    high, wide = pic.shape[:2]
    of = lambda name, side: (boxes.get(name) or {}).get(side)
    if "thing" in shows: return {}
    out = {f"side_{k}": of("thing", k) for k in shows["one_side"]}
    around = lambda parts: [min(b[0] for b in parts), min(b[1] for b in parts), max(b[0] + b[2] for b in parts) - min(b[0] for b in parts), max(b[1] + b[3] for b in parts) - min(b[1] for b in parts)]
    eyes = [boxes["eyes"][s]["box"] for s in SIDES]
    out["gaze"] = out["eye_colour"] = around(eyes)
    out["legs"] = [0, high // 2, wide, high - high // 2]
    out["cut"] = [0, high - high // 3, wide, high // 3]
    for s in SIDES:
        out[f"hand_{s}"], out[f"knee_{s}"], out[f"foot_{s}"] = of("hand", s), of("leg", s), of("leg", s)
        out[f"forearm_{s}"] = _judge("parts").arm_frame(_joints(shows, s, wide))[0] if s in shows["arms"] else of("arm", s)
    largest = of("hand", seen["figure"].get("largest_hand")) or next(iter((boxes.get("hand") or {}).values()), None)
    if largest: out["hand_size"] = around([*eyes, largest])
    return {q: box for q, box in out.items() if box}


WIDE, TILE, GAP = 1680, 536, 18  # of the page, of one part, between them


def _written(pen, at, text, wide, size=26):
    """Writes the text in lines that fit and gives how high it is."""
    lines, line = [], ""
    for word in text.split():
        if line and pen.textlength(f"{line} {word}", font_size=size) > wide: lines.append(line); line = word
        else: line = f"{line} {word}".strip()
    for n, line in enumerate([*lines, line]): pen.text((at[0], at[1] + n * (size + 6)), line, fill=(20, 20, 20), font_size=size)
    return (len(lines) + 1) * (size + 6)


def sheet(root, paper, folder):
    """One page for the person: the whole picture, and every open point with its number, its part enlarged and one plain line.
    Gives [{number, question, text, box, at: where the part lies on the page}]. sheet.json beside the picture keeps which number asked what."""
    now, about, kept = decide(root, paper), record.read(paper), _read(paper)
    _nothing_missing(root, paper, kept)
    if now["nos"]: raise Refused(f"this picture is refused already: {', '.join(now['nos'])}. The person is not asked about it")
    if not now["open"]: raise Refused("nothing is open: the person has answered every point")
    pic, cut = _picture(root, paper, about, kept["picture"]), _judge("parts").cut
    shows = shows_of(about, kept["shows"])
    boxes = spots(pic, shows, kept["boxes"] or {}, kept["seen"])
    numbers = [{"number": n, "question": q, "text": now["asked"][q], "box": boxes.get(q), "at": None} for n, q in enumerate(now["open"], 1)]
    whole = cut(pic, [0, 0, pic.shape[1], pic.shape[0]], WIDE - 2 * TILE + TILE - 3 * GAP - 40)
    page = Image.new("RGB", (WIDE, 8000), (238, 238, 238))
    pen = ImageDraw.Draw(page)
    page.paste(whole, (GAP, GAP))
    more, x, y = whole.width / pic.shape[1], whole.width + 2 * GAP, GAP
    y += _written(pen, (x, y), f"{len(numbers)} numbers. Please one word for each: fine or no. Such as: 1 fine 2 fine 3 no", WIDE - x - GAP, 30) + GAP
    for one in numbers:
        if not one["box"]: y += _written(pen, (x, y), f"{one['number']}: {one['text']}", WIDE - x - GAP) + GAP
    marks = {}
    for one in numbers:
        if one["box"] and one["question"] not in ("legs", "cut", "hand_size"): marks.setdefault(tuple(one["box"]), []).append(str(one["number"]))
    for (a, b, w, h), those in marks.items():
        a, b, w, h = (v * more for v in (a, b, w, h))
        pen.rectangle((GAP + a, GAP + b, GAP + a + w, GAP + b + h), outline=(255, 255, 0), width=2)
        pen.text((GAP + a + 5, GAP + b + 2), ", ".join(those), fill=(255, 255, 0), stroke_width=3, stroke_fill=(0, 0, 0), font_size=24)
    y = max(y, whole.height + 2 * GAP)
    parts = [one for one in numbers if one["box"]]
    for row in (parts[n:n + 3] for n in range(0, len(parts), 3)):
        low = y
        for n, one in enumerate(row):
            left = GAP + n * (TILE + GAP)
            down = _written(pen, (left, y), f"{one['number']}: {one['text']}", TILE) + 8
            one["line"] = down
        top = y + max(one.pop("line") for one in row)
        for n, one in enumerate(row):
            part = cut(pic, one["box"], TILE)
            one["at"] = [GAP + n * (TILE + GAP), top, part.width, part.height]
            page.paste(part, tuple(one["at"][:2]))
            low = max(low, top + part.height)
        y = low + 2 * GAP
    folder.mkdir(parents=True, exist_ok=True)
    page.crop((0, 0, WIDE, y)).save(folder / "sheet.png")
    note = {"schema": "sheet.v1", "picture": kept["picture"], "sheet": guard.sha256(folder / "sheet.png"), "questions": [one["question"] for one in numbers]}
    (paper.parent / "sheet.json").write_text(json.dumps(note, indent=1) + "\n", encoding="utf-8")
    return numbers


def observers(root, paper, boxes, shows, folder, measure=None):
    """What the observers get: a folder for each, with one enlarged part and the words that go along. The joints of the mannequin are scaled
    to the size of this picture here. Gives [{part, folder, observers: how many are asked, each afresh}]. measure: (picture, its boxes)."""
    about = record.read(paper)
    pic = _picture(root, paper, about, (about.get("file") or {}).get("sha256"))
    wanted, (parts, exam) = shows_of(about, shows), (_judge("parts"), _judge("exam"))
    _boxes(boxes, wanted, (pic.shape[1], pic.shape[0]))
    made = []
    if "thing" in wanted:
        (folder / "thing").mkdir(parents=True, exist_ok=True)
        Image.fromarray(pic).save(folder / "thing/1.png")
        (folder / "thing/words.txt").write_text(f"{exam.sections()['everyone']}\n\nPictures: {folder / 'thing/1.png'}\n\nFor 1.png:\n\n{THING_QUESTION}\n", encoding="utf-8")
        return [{"part": "thing", "folder": folder / "thing", "observers": 1}]
    if not measure:
        try: measure = _judge("pictures").load("showcase_arts_2"), _judge("pictures").read("parts.json")["showcase_arts_2"]
        except _judge("pictures").Wrong as e: raise Refused(f"the measure cannot be shown beside: {e}") from None
    places = {**boxes, "arm": {s: _joints(wanted, s, pic.shape[1]) for s in SIDES if s in wanted["arms"]}, "things": wanted["one_side"]}
    for part in needed(wanted):
        view, _, where = part.partition("_")
        home = folder / part
        _judge("pictures").save(parts.view(pic, places, view, where or None, *measure), home / "1.png")
        (home / "words.txt").write_text(exam.words(home, {"1.png": {"view": view, "where": where, "picture": "it"}}, {"it": places}), encoding="utf-8")
        made.append({"part": part, "folder": home, "observers": 2 if view == "arm" else 1})
    return made


def eyes(root, paper, boxes, shows=None):
    """What the script measures in the marked eyes, in one line. Shown before anything is kept, because a mark beside the iris measures skin."""
    about = record.read(paper)
    wanted, pic = shows_of(about, shows), _picture(root, paper, about, (about.get("file") or {}).get("sha256"))
    if "thing" in wanted: return "no eyes to measure"
    _boxes(boxes, wanted, (pic.shape[1], pic.shape[0]))
    found = _hue(pic, wanted, boxes)
    said = " and ".join(f"{found[s]:.0f}" if found[s] is not None else word for s, word in zip(SIDES, found["seen"]))
    return f"eyes: hue {said}, the card says {wanted['eye_hue']:g}. That is: {found['verdict']}. If it surprises you, the iris is marked beside its place"


def trial(root, paper, boxes, seen, shows=None):
    """Everything write() asks for, but nothing is written. What follows from the observers' words is not told, or somebody asks until it fits."""
    about = _judge_once(root, paper)
    kept = {"picture": (about.get("file") or {}).get("sha256"), "shows": shows, "boxes": boxes, "seen": seen, "person": []}
    pic = _picture(root, paper, about, kept["picture"])
    wanted, _ = _whole(kept, about, pic)
    by_the_rules(pic, wanted, boxes, seen)
    return eyes(root, paper, boxes, shows)
