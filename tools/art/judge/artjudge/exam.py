"""The exam of the observers: which sheets, who sees which, what decides, and what came out."""
import json, math, random, re, pathlib
from . import pictures, parts, plant, script

MOST = 6        # sheets for one observer: somebody who looks at many looks at none


def items(faults, exam):
    """Every question of the exam once. A sound twin that would be the same sheet for two faults is asked once."""
    out = [{"id": f["id"], "picture": f["picture"], "fault": f["id"], "kind": f["kind"], "view": f["view"],
            "where": f["where"] if f["view"] in ("hand", "leg", "arm") else None, "group": "planted"} for f in faults]
    seen = set()
    twins = [{"picture": i["picture"], "view": i["view"], "where": i["where"]} for i in out]
    for one in twins + exam["sound"]:
        same = (one["picture"], one["view"], one["where"])
        if same not in seen:
            seen.add(same)
            out.append({"id": f"s{len(seen):02}", "fault": None, "kind": None, "group": "sound", **one})
    out += [{"id": f"r{i + 1}", "fault": None, "kind": one["reason"], "group": "refused", **{k: one[k] for k in ("picture", "view", "where")}}
            for i, one in enumerate(exam["refused"])]
    out += [{"id": f"x{i + 1}", "fault": None, "kind": None, "group": "apart", **one} for i, one in enumerate(exam["apart"])]
    return out


def sheets(items, faults):
    """What is laid before an observer. Each eye is asked alone, and an eye that is the same in both twins is asked once.
    An arm goes to two observers, because a joint under cloth is read by feel; their mean counts."""
    spot = {f["id"]: f["where"] for f in faults}
    out = {}
    for item in items:
        for where in ("left", "right") if item["view"] == "eyes" else (item["where"],):
            fault = item["fault"] if item["view"] != "eyes" or spot.get(item["fault"]) == where else None
            key = (item["picture"], fault, item["view"], where)
            for copy in (1, 2) if item["view"] == "arm" else (1,):
                out.setdefault((*key, copy), {"picture": item["picture"], "fault": fault, "view": item["view"], "where": where, "items": []})["items"].append(item["id"])
    return list(out.values())


def deal(sheets, family, seed, most=MOST):
    """Gives the sheets to observers: nobody gets two of one family, so no twins, no picture and its descendants, no two eyes of a face."""
    dice = random.Random(seed)
    hands = []
    for views in (("eyes",), ("hand", "leg"), ("arm",), ("figure",)):
        mine = [s for s in sheets if s["view"] in views]
        dice.shuffle(mine)
        count = {}
        for s in mine:
            count[family[s["picture"]]] = count.get(family[s["picture"]], 0) + 1
        mine.sort(key=lambda s: -count[family[s["picture"]]])      # the largest families first, else they do not fit any more
        group = [[] for _ in range(max(max(count.values(), default=0), -(-len(mine) // most)))]
        for s in mine:
            free = [h for h in group if len(h) < most and all(family[o["picture"]] != family[s["picture"]] for o in h)]
            if not free:
                free = [[]]
                group.append(free[0])
            low = min(len(h) for h in free)
            dice.choice([h for h in free if len(h) == low]).append(s)
        hands += group
    dice.shuffle(hands)
    for hand in hands:
        dice.shuffle(hand)
    return hands


def sections(file="questions.md"):
    text = (pictures.HERE / file).read_text(encoding="utf-8")
    found = re.split(r"^## (\w+)\n", text, flags=re.M)
    return {name: body.strip() for name, body in zip(found[1::2], found[2::2])}


def words(folder, names, places):
    """The exact message for one observer. names: file name -> sheet."""
    asked = sections()
    out = [asked["everyone"], "Pictures: " + ", ".join(str(folder / n) for n in names)]
    for view in parts.VIEWS:
        mine = [n for n, s in names.items() if s["view"] == view]
        if not mine:
            continue
        out.append(f"For {', '.join(mine)}:\n\n{asked[view]}")
        if view == "arm":
            out.append("\n".join(f"In {n}: the arm further to the {names[n]['where']}" for n in mine))
        if view == "figure":
            for n in mine:
                things = places.get(names[n]["picture"], {}).get("things", {})
                listed = "; ".join(f'"{k}" ({t["name"]})' for k, t in things.items())
                out.append(f"Things for {n}: {listed or 'none, answer {}'}")
    return "\n\n".join(out) + "\n"


def build(folder, key, seed, used=None):
    """Writes the folders for the observers, and the key to another place. used: the exams that had these faults; looked up if not given."""
    folder, key = pathlib.Path(folder).resolve(), pathlib.Path(key).resolve()
    if folder in key.parents:
        raise pictures.Wrong("the key must not lie in the folder the observers see")
    if folder.exists() and any(folder.iterdir()):
        raise pictures.Wrong(f"{folder} is not empty")
    if key.exists():
        raise pictures.Wrong(f"{key} is there already: an exam is not built over another one")
    faults, places, exam = pictures.read("faults.json"), pictures.read("parts.json"), pictures.read("exam.json")
    if used is None:
        used = [p.parent for p in (pictures.HERE / "exams").glob("*/faults.json") if json.loads(p.read_text(encoding="utf-8")) == faults]
    if used:
        raise pictures.Wrong(f"these faults were used up in {used[0].name}: plant new ones in faults.json before another exam")
    asked = items(faults, exam)
    hands = deal(sheets(asked, faults), pictures.families(), seed)
    by_id = {f["id"]: f for f in faults}
    rule = pictures.read("rules.json")["body"]["eye_colour"]
    measure = pictures.load("showcase_arts_2")
    note = {"seed": seed, "items": asked, "observers": {}, "hue": {}}
    for i, hand in enumerate(hands):
        name = f"observer-{i + 1:02}"
        names = {f"{j + 1}.png": s for j, s in enumerate(hand)}
        for n, s in names.items():
            pic = pictures.load(s["picture"])
            if s["fault"]:
                pic = plant.make(by_id[s["fault"]], pic)
            sheet = parts.view(pic, places.get(s["picture"], {}), s["view"], s["where"], measure, places["showcase_arts_2"])
            pictures.save(sheet, folder / name / n)
        (folder / name / "words.txt").write_text(words(folder / name, names, places), encoding="utf-8")
        note["observers"][name] = names
    for item in asked:
        if item["view"] == "eyes":
            pic = pictures.load(item["picture"])
            if item["fault"]:
                pic = plant.make(by_id[item["fault"]], pic)
            eyes = places[item["picture"]]["eyes"]
            limits = {"between_eyes": rule["no_over"], "card_look": rule["card_look"], "card_no": rule["card_no"],
                      "look_under": rule["look_under"]}
            note["hue"][item["id"]] = script.eyes(pic, eyes["left"]["iris"], eyes["right"]["iris"], limits=limits)
    key.parent.mkdir(parents=True, exist_ok=True)
    key.write_text(small(note), encoding="utf-8")
    return note


def small(note):
    """The key with one line for each thing, to be kept in exams/."""
    line = lambda x: json.dumps(x, separators=(",", ":"), ensure_ascii=False)
    block = lambda d: "{\n" + ",\n".join(f'"{k}":{line(v)}' for k, v in d.items()) + "\n}"
    return ('{"seed":' + str(note["seed"]) + ',\n"items":[\n' + ",\n".join(map(line, note["items"])) + '\n],\n"observers":{\n'
            + ",\n".join(f'"{o}":{block(names)}' for o, names in note["observers"].items()) + '\n},\n"hue":' + block(note["hue"]) + "}\n")


def kept(folder):
    """An exam that was held, as it lies in exams/<n>: its own faults, rules, key and answers. Scored again without any picture."""
    places_of = [f for f in (pathlib.Path(folder), pictures.HERE / folder) if (f / "key.json").is_file()]
    if not places_of:
        raise pictures.Wrong(f"there is no kept exam {folder}, neither here nor in {pictures.HERE}")
    folder = places_of[0]
    note, replies, faults, places, rules = (json.loads((folder / f"{n}.json").read_text(encoding="utf-8")) for n in ("key", "answers", "faults", "parts", "rules"))
    return score(note, replies, faults, places, rules)


def keep(folder, note, replies):
    """Lays an exam that was held into the repo, with everything that decided it."""
    folder = pictures.HERE / folder
    if folder.exists():
        raise pictures.Wrong(f"{folder} is there already: an exam that was held is not written over")
    folder.mkdir(parents=True)
    for name in ("faults.json", "planted.json", "exam.json", "rules.json", "questions.md", "parts.json"):
        (folder / name).write_text((pictures.HERE / name).read_text(encoding="utf-8"), encoding="utf-8")
    (folder / "key.json").write_text(small(note), encoding="utf-8")
    line = lambda x: json.dumps(x, separators=(",", ":"), ensure_ascii=False)
    (folder / "answers.json").write_text("{\n" + ",\n".join(f'"{o}":{{\n' + ",\n".join(f'"{n}":{line(a)}' for n, a in names.items()) + "\n}"
                                         for o, names in sorted(replies.items())) + "\n}\n", encoding="utf-8")


# ---- What decides. Each rule gives "no", "fine" or "unclear" (the observer could not see it), and where.

# Only known words and finite numbers count. All else ("not seen", "", NaN, "Guessed") is as if nothing had been said, so it is "unclear".

def number(x):
    return x if isinstance(x, (int, float)) and not isinstance(x, bool) and math.isfinite(x) else None


def point(x):
    return x if isinstance(x, list) and len(x) == 2 and all(number(v) is not None for v in x) else None


def word(x, known):
    return x if isinstance(x, str) and x in known else None


def told(x):
    """Free words, if they name anything."""
    return x if isinstance(x, str) and x.strip(" .-").lower() not in ("", "none", "nothing", "null", "no", "n/a", "not seen", "unknown") else None


def long(a, b):
    a, b = point(a), point(b)
    return None if a is None or b is None else ((a[0] - b[0]) ** 2 + (a[1] - b[1]) ** 2) ** .5


def inside(eye):
    """Where the middle of the iris sits between the two ends of the open eye, 0 to 100. Outside of it nobody read an eye, but another scale."""
    ends = [number(eye.get(k)) for k in ("opening_left", "opening_right", "iris_left", "iris_right")]
    if None in ends or ends[1] <= ends[0] or ends[3] <= ends[2]:
        return None
    at = 100 * ((ends[2] + ends[3]) / 2 - ends[0]) / (ends[1] - ends[0])
    return at if 0 <= at <= 100 else None


def gaze(left, right, rule):
    a, b = inside(left), inside(right)
    # Exam 1 also asked where an eye "looks". The word caught nothing the numbers had not, and made its only false alarm.
    if "turned" in rule:
        if a is None or b is None:
            return "unclear", "an end of an eye was not seen, or the iris lies outside the eye"
        wide = [eye["opening_right"] - eye["opening_left"] for eye in (left, right)]
        turned = min(wide) / max(wide) < rule["turned"]
        limit = rule["no_over_turned"] if turned else rule["no_over"]
        return ("no" if abs(a - b) > limit else "fine"), f"iris at {a:.0f} and {b:.0f} of 100" + (", face turned away" if turned else "")
    if {left.get("looks"), right.get("looks")} == {"left", "right"}:
        return "no", f"the eyes point apart ({left['looks']}, {right['looks']})"
    if a is None or b is None:
        return "unclear", "an end of an eye was not seen, or the iris lies outside the eye"
    return ("no" if abs(a - b) > rule["no_over"] else "fine"), f"iris at {a:.0f} and {b:.0f} of 100"


def fingers(hand, rule):
    seen, front = number(hand.get("fingers")), hand.get("in_front")
    if seen is None or seen < 0 or seen != int(seen):
        return "unclear", "not counted"
    if seen > rule["count"]:
        return "no", f"{seen} fingers"
    if not isinstance(front, list) or None in map(told, front):
        return "unclear", f"{seen} fingers, and what is in front was not told"
    if seen < rule["count"]:
        # What covers a finger is told in free words that no rule can check, so the person looks.
        return ("unclear", f"{seen} fingers, in front: {', '.join(front)}") if front else ("no", f"{seen} fingers, nothing in front")
    return "fine", f"{seen} fingers" + (f", in front: {', '.join(front)}" if front else "")


def knee(leg, rule):
    seen, by = word(leg.get("knee_is"), ("seen", "guessed")), leg.get("knee_by")
    return ("no" if seen == rule["no_if"] else "unclear" if seen is None or told(by) is None else "fine"), f"knee {seen}, by {by}"


def hand_size(whole, rule):
    face, hand = long(whole.get("hairline"), whole.get("chin")), long(whole.get("hand_from"), whole.get("hand_to"))
    if not face or not hand:
        return "unclear", "face or hand not measured"
    which = word(whole.get("largest_hand"), ("left", "right"))
    return ("no" if hand / face > rule["no_over"] else "fine" if which else "unclear"), f"{hand / face:.2f} of the face, {which}"


def forearm(whole, rule):
    """The word of the worst arm, and which arm it is."""
    worst, said, bad = "unclear", [], []
    tall = long([0, (point(whole.get("top")) or [0, 0])[1]], [0, (point(whole.get("sole")) or [0, 0])[1]])
    for side in ("left", "right"):
        arm = (whole.get("arms") or {}).get(side) or {}
        if arm.get("towards_you"):
            continue
        upper, lower = long(arm.get("shoulder"), arm.get("elbow")), long(arm.get("elbow"), arm.get("wrist"))
        no = False
        if upper and lower:
            worst = "fine" if worst == "unclear" else worst
            no = lower / upper > rule["no_over"]
            said.append(f"{side} {lower / upper:.2f}")
        if arm.get("hangs") is True and point(arm.get("wrist")) and point(whole.get("crotch")) and tall:
            deep = (arm["wrist"][1] - whole["crotch"][1]) / tall
            no = no or deep > rule["hang"]
            said.append(f"{side} wrist {deep:.2f} under the crotch")
        if no:
            worst = "no"
            bad.append(side)
    return worst, ", ".join(said) + (f"; too long: {', '.join(bad)}" if bad else "")


def arm(read, joints, frame, rule):
    """The whole arm, shoulder to elbow to wrist, against the arm of the mannequin the picture was painted over. The elbow, which is
    read worst, moves along the arm and so hardly changes the sum. frame: the box and how much it was enlarged."""
    want = long(joints[0], joints[1]) + long(joints[1], joints[2])
    got = [(long(a.get("shoulder"), a.get("elbow")) or 0) + (long(a.get("elbow"), a.get("wrist")) or 0) if all(point(a.get(k)) for k in ("shoulder", "elbow", "wrist"))
           else None for a in read]
    if None in got:
        return "unclear", "a joint was not seen"
    parts_of = [g / frame[1] / want for g in got]
    mean = sum(parts_of) / len(parts_of)
    said = f"{mean:.2f} of the mannequin's arm (read as {', '.join(f'{p:.2f}' for p in parts_of)})"
    if max(parts_of) - min(parts_of) > rule["apart"]:
        return "unclear", said + ", the readings are too far apart"
    return ("no" if abs(mean - 1) > rule["no_over"] else "fine"), said + ("; too long" if mean > 1 + rule["no_over"] else "")


def side(whole, things):
    said = whole.get("things")
    said = {k: word(v, ("left", "right", "middle")) for k, v in said.items()} if isinstance(said, dict) else {}
    off = [f"{k} {said[k]} instead of {t['side']}" for k, t in things.items() if said.get(k) not in (None, t["side"])]
    gone = [k for k in things if said.get(k) is None]
    return ("no" if off else "unclear" if gone else "fine"), "; ".join(off) or (f"not seen: {', '.join(gone)}" if gone else "as on the card")


def judge(item, answers, hue, places, rules):
    """Every body rule that this kind of sheet can break: rule -> (word, reason). answers: where -> answer."""
    body = rules["body"]
    if item["view"] == "eyes":
        hue = {"between": None, **(hue or {})}
        return {"gaze": gaze(answers["left"], answers["right"], body["gaze"]),
                "eye_colour": (word(hue.get("verdict"), ("no", "look", "fine")) or "unclear", f"{hue['between'] or 0:.0f} degrees apart, seen as {answers['left'].get('colour')} and {answers['right'].get('colour')}")}
    if item["view"] == "arm":
        joints = places[item["picture"]]["arm"][item["where"]]
        return {"arm": arm(answers[item["where"]], joints, parts.arm_frame(joints), body["arm"])}
    whole = answers[item["where"]]
    if item["view"] == "hand":
        return {"fingers": fingers(whole, body["fingers"])}
    if item["view"] == "leg":
        return {"knee": knee(whole, body["knee"])}
    return {"hand_size": hand_size(whole, body["hand_size"]), **({"forearm": forearm(whole, body["forearm"])} if "forearm" in body else {}),
            "side": side(whole, places.get(item["picture"], {}).get("things", {}))}


def rule_of(kind, view=None):
    """A kind of fault and its rule have the same name, but for these. In exam 1 the forearm was still read from the whole figure."""
    return "arm" if view == "arm" else {"finger": "fingers"}.get(kind, kind)


def right_reason(item, said, fault):
    """Found is found only with the rule of its kind, at the right part."""
    word, why = said[rule_of(item["kind"], item["view"])]
    if word != "no":
        return False
    if fault and item["kind"] == "hand_size":
        return why.endswith(fault["where"])
    if item["view"] == "arm":
        return why.endswith("too long")
    if fault and item["kind"] == "forearm":
        return fault["where"] in why.split("too long:")[1]
    if fault and item["kind"] == "side":
        return any(part.split()[0] == fault["where"] for part in why.split("; "))
    return True


def reply(text, observer=None):
    """The JSON object in what an observer wrote: file name -> answer. A path into the folder of another observer is refused, and so is a
    name that comes twice. Two bare names that were swapped cannot be seen."""
    def once(pairs):
        names = [k for k, _ in pairs]
        for k in names:
            if names.count(k) > 1:
                raise pictures.Wrong(f"{observer or 'the answer'} says {k} twice")
        return dict(pairs)
    start, end = text.find("{"), text.rfind("}")
    try:
        found = json.loads(text[start:end + 1], object_pairs_hook=once)
    except json.JSONDecodeError as e:
        raise pictures.Wrong(f"no JSON object in the answer: {e}") from None
    for k in found:
        others = [p for p in pathlib.PurePath(k).parts[:-1] if re.fullmatch(r"observer-\d+", p) and p != observer]
        if observer and others:
            raise pictures.Wrong(f"the answer of {observer} is about a picture of {others[0]}: {k}")
    return once([(pathlib.PurePath(k).name, v) for k, v in found.items()])


def score(note, replies, faults, places, rules):
    """replies: observer -> {file: answer}. An answer that is missing stops it: an exam is scored whole or not at all."""
    got, missing = {}, []
    for observer, names in note["observers"].items():
        for file, sheet in names.items():
            answer = replies.get(observer, {}).get(file)
            if not isinstance(answer, dict):
                missing.append(f"{observer}/{file}")
                continue
            for item in sheet["items"]:
                if sheet["view"] == "arm":
                    got.setdefault(item, {}).setdefault(sheet["where"], []).append(answer)
                else:
                    got.setdefault(item, {})[sheet["where"]] = answer
    if missing:
        raise pictures.Wrong("no answer for " + ", ".join(missing))
    by_id = {f["id"]: f for f in faults}
    rows = []
    for item in note["items"]:
        said = judge(item, got[item["id"]], note["hue"].get(item["id"]), places, rules)
        row = {**{k: item[k] for k in ("id", "picture", "view", "where", "group", "kind")}, "said": {k: list(v) for k, v in said.items()}}
        if item["kind"]:
            row["found"] = right_reason(item, said, by_id.get(item["fault"]))
        row["no"] = [k for k, v in said.items() if v[0] == "no"]
        if item["view"] == "figure":
            row["brief"] = [k for k in rules["brief"] if got[item["id"]][None].get(k)]
        rows.append(row)
    return {"rows": rows, **summed(rows, rules["pass"])}


def summed(rows, limit):
    planted, sound, refused = ([r for r in rows if r["group"] == g] for g in ("planted", "sound", "refused"))
    kinds, rule_for = {}, {}
    for r in planted:
        kinds.setdefault(r["kind"], [0, 0])
        kinds[r["kind"]][0] += r["found"]
        kinds[r["kind"]][1] += 1
        rule_for[r["kind"]] = rule_of(r["kind"], r["view"])
    alarms = [r for r in sound if r["no"]]
    by_rule = {}
    for r in alarms:
        for k in r["no"]:
            by_rule[k] = by_rule.get(k, 0) + 1
    out = {"kinds": kinds, "found": sum(r["found"] for r in planted), "planted": len(planted), "alarms": len(alarms), "sound": len(sound),
           "alarms_by_rule": by_rule, "refused_found": sum(r["found"] for r in refused), "refused": len(refused)}
    out["passed"] = (out["planted"] >= limit["planted"] and out["found"] >= limit["found"] and out["sound"] >= limit["sound"]
                     and out["alarms"] <= limit["alarms"] and out["refused_found"] == out["refused"] > 0)
    out["alarms_by_kind"] = {k: by_rule.get(r, 0) for k, r in rule_for.items()}
    out["sound_by_kind"] = {k: sum(r in s["said"] for s in sound) for k, r in rule_for.items()}
    hit, of = kinds.get("gaze", [0, 0])
    out["gaze_passed"] = of > 0 and hit == of and not by_rule.get("gaze")
    return out


def table(result):
    lines = ["| Kind of fault | Found | Planted | False alarms of its rule, of the sound ones it was asked about |", "|---|---|---|---|"]
    for kind, (hit, of) in result["kinds"].items():
        lines.append(f"| {kind.replace('_', ' ')} | {hit} | {of} | {result['alarms_by_kind'][kind]} of {result['sound_by_kind'][kind]} |")
    lines.append(f"| **all** | **{result['found']}** | **{result['planted']}** | **{result['alarms']} of {result['sound']} sound pictures** |")
    lines += ["", f"Refused by the person, found for the right reason: {result['refused_found']} of {result['refused']}.",
              f"Exam {'passed' if result['passed'] else 'NOT passed'}. Gaze apart: {'passed' if result['gaze_passed'] else 'NOT passed'}."]
    return "\n".join(lines)
