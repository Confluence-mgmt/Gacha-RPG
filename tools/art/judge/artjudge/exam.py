"""The exam of the observers: which sheets, who sees which, what decides, and what came out."""
import json, random, re, pathlib
from . import pictures, parts, plant, script

MOST = 6        # sheets for one observer: somebody who looks at many looks at none


def items(faults, exam):
    """Every question of the exam once. A sound twin that would be the same sheet for two faults is asked once."""
    out = [{"id": f["id"], "picture": f["picture"], "fault": f["id"], "kind": f["kind"], "view": f["view"],
            "where": f["where"] if f["view"] in ("hand", "leg") else None, "group": "planted"} for f in faults]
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
    """What is laid before an observer. Each eye is asked alone, and an eye that is the same in both twins is asked once."""
    spot = {f["id"]: f["where"] for f in faults}
    out = {}
    for item in items:
        for where in ("left", "right") if item["view"] == "eyes" else (item["where"],):
            fault = item["fault"] if item["view"] != "eyes" or spot.get(item["fault"]) == where else None
            key = (item["picture"], fault, item["view"], where)
            out.setdefault(key, {"picture": item["picture"], "fault": fault, "view": item["view"], "where": where, "items": []})["items"].append(item["id"])
    return list(out.values())


def deal(sheets, family, seed, most=MOST):
    """Gives the sheets to observers: nobody gets two of one family, so no twins, no picture and its descendants, no two eyes of a face."""
    dice = random.Random(seed)
    hands = []
    for views in (("eyes",), ("hand", "leg"), ("figure",)):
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


def sections():
    text = (pictures.HERE / "questions.md").read_text(encoding="utf-8")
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
        if view == "figure":
            for n in mine:
                things = places.get(names[n]["picture"], {}).get("things", {})
                listed = "; ".join(f'"{k}" ({t["name"]})' for k, t in things.items())
                out.append(f"Things for {n}: {listed or 'none, answer {}'}")
    return "\n\n".join(out) + "\n"


def build(folder, key, seed):
    """Writes the folders for the observers, and the key to another place."""
    folder, key = pathlib.Path(folder).resolve(), pathlib.Path(key).resolve()
    if folder in key.parents:
        raise pictures.Wrong("the key must not lie in the folder the observers see")
    if folder.exists() and any(folder.iterdir()):
        raise pictures.Wrong(f"{folder} is not empty")
    if key.exists():
        raise pictures.Wrong(f"{key} is there already: an exam is not built over another one")
    faults, places, exam = pictures.read("faults.json"), pictures.read("parts.json"), pictures.read("exam.json")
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
            limits = {"between_eyes": rule["no_over"], "card_look": rule["card_look"], "card_no": rule["card_no"]}
            note["hue"][item["id"]] = script.eyes(pic, eyes["left"]["iris"], eyes["right"]["iris"], limits=limits)
    key.parent.mkdir(parents=True, exist_ok=True)
    key.write_text(json.dumps(note, indent=1) + "\n", encoding="utf-8")
    return note


# ---- What decides. Each rule gives "no", "fine" or "unclear" (the observer could not see it), and where.

def long(a, b):
    return None if not a or not b else ((a[0] - b[0]) ** 2 + (a[1] - b[1]) ** 2) ** .5


def inside(eye):
    """Where the middle of the iris sits between the two ends of the open eye, 0 to 100."""
    ends = [eye.get(k) for k in ("opening_left", "opening_right", "iris_left", "iris_right")]
    if None in ends or ends[1] <= ends[0]:
        return None
    return 100 * ((ends[2] + ends[3]) / 2 - ends[0]) / (ends[1] - ends[0])


def gaze(left, right, rule):
    a, b = inside(left), inside(right)
    if {left.get("looks"), right.get("looks")} == {"left", "right"}:
        return "no", f"the eyes point apart ({left['looks']}, {right['looks']})"
    if a is None or b is None:
        return "unclear", "an end of an eye was not seen"
    return ("no" if abs(a - b) > rule["no_over"] else "fine"), f"iris at {a:.0f} and {b:.0f} of 100"


def fingers(hand, rule):
    seen, front = hand.get("fingers"), hand.get("in_front")
    if seen is None:
        return "unclear", "not counted"
    if seen > rule["count"] or seen < rule["count"] and not front:
        return "no", f"{seen} fingers, nothing in front" if seen < rule["count"] else f"{seen} fingers"
    return "fine", f"{seen} fingers" + (f", in front: {', '.join(map(str, front))}" if front else "")


def knee(leg, rule):
    seen = leg.get("knee_is")
    return ("unclear" if seen is None else "no" if seen == rule["no_if"] else "fine"), f"knee {seen}, by {leg.get('knee_by')}"


def hand_size(whole, rule):
    face, hand = long(whole.get("hairline"), whole.get("chin")), long(whole.get("hand_from"), whole.get("hand_to"))
    if not face or not hand:
        return "unclear", "face or hand not measured"
    return ("no" if hand / face > rule["no_over"] else "fine"), f"{hand / face:.2f} of the face, {whole.get('largest_hand')}"


def forearm(whole, rule):
    """The word of the worst arm, and which arm it is."""
    worst, said, bad = "unclear", [], []
    tall = long([0, (whole.get("top") or [0, 0])[1]], [0, (whole.get("sole") or [0, 0])[1]])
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
        if arm.get("hangs") and arm.get("wrist") and whole.get("crotch") and tall:
            deep = (arm["wrist"][1] - whole["crotch"][1]) / tall
            no = no or deep > rule["hang"]
            said.append(f"{side} wrist {deep:.2f} under the crotch")
        if no:
            worst = "no"
            bad.append(side)
    return worst, ", ".join(said) + (f"; too long: {', '.join(bad)}" if bad else "")


def side(whole, things):
    said = whole.get("things") or {}
    off = [f"{k} {said[k]} instead of {t['side']}" for k, t in things.items() if said.get(k) not in (None, t["side"])]
    gone = [k for k in things if said.get(k) is None]
    return ("no" if off else "unclear" if gone else "fine"), "; ".join(off) or (f"not seen: {', '.join(gone)}" if gone else "as on the card")


def judge(item, answers, hue, places, rules):
    """Every body rule that this kind of sheet can break: rule -> (word, reason). answers: where -> answer."""
    body = rules["body"]
    if item["view"] == "eyes":
        return {"gaze": gaze(answers["left"], answers["right"], body["gaze"]),
                "eye_colour": (hue["verdict"], f"{hue['between'] or 0:.0f} degrees apart, seen as {answers['left'].get('colour')} and {answers['right'].get('colour')}")}
    whole = answers[item["where"]]
    if item["view"] == "hand":
        return {"fingers": fingers(whole, body["fingers"])}
    if item["view"] == "leg":
        return {"knee": knee(whole, body["knee"])}
    return {"hand_size": hand_size(whole, body["hand_size"]), "forearm": forearm(whole, body["forearm"]),
            "side": side(whole, places.get(item["picture"], {}).get("things", {}))}


RULE = {"finger": "fingers"}     # a kind of fault and its rule have the same name, but for this one


def right_reason(item, said, fault):
    """Found is found only with the rule of its kind, at the right part."""
    word, why = said[RULE.get(item["kind"], item["kind"])]
    if word != "no":
        return False
    if fault and item["kind"] == "hand_size":
        return why.endswith(fault["where"])
    if fault and item["kind"] == "forearm":
        return fault["where"] in why.split("too long:")[1]
    if fault and item["kind"] == "side":
        return any(part.split()[0] == fault["where"] for part in why.split("; "))
    return True


def reply(text):
    """The JSON object in what an observer wrote."""
    start, end = text.find("{"), text.rfind("}")
    try:
        found = json.loads(text[start:end + 1])
    except json.JSONDecodeError as e:
        raise pictures.Wrong(f"no JSON object in the answer: {e}") from None
    return {pathlib.PurePath(k).name: v for k, v in found.items()}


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
    kinds = {}
    for r in planted:
        kinds.setdefault(r["kind"], [0, 0])
        kinds[r["kind"]][0] += r["found"]
        kinds[r["kind"]][1] += 1
    alarms = [r for r in sound if r["no"]]
    by_rule = {}
    for r in alarms:
        for k in r["no"]:
            by_rule[k] = by_rule.get(k, 0) + 1
    out = {"kinds": kinds, "found": sum(r["found"] for r in planted), "planted": len(planted), "alarms": len(alarms), "sound": len(sound),
           "alarms_by_rule": by_rule, "refused_found": sum(r["found"] for r in refused), "refused": len(refused)}
    out["passed"] = (out["planted"] >= limit["planted"] and out["found"] >= limit["found"] and out["sound"] >= limit["sound"]
                     and out["alarms"] <= limit["alarms"] and out["refused_found"] == out["refused"] > 0)
    hit, of = kinds.get("gaze", [0, 0])
    out["gaze_passed"] = of > 0 and hit == of and not by_rule.get("gaze")
    return out


def table(result):
    lines = ["| Kind of fault | Found | Planted | False alarms of its rule |", "|---|---|---|---|"]
    for kind, (hit, of) in result["kinds"].items():
        lines.append(f"| {kind.replace('_', ' ')} | {hit} | {of} | {result['alarms_by_rule'].get(RULE.get(kind, kind), 0)} |")
    lines.append(f"| **all** | **{result['found']}** | **{result['planted']}** | **{result['alarms']} of {result['sound']} sound pictures** |")
    lines += ["", f"Refused by the person, found for the right reason: {result['refused_found']} of {result['refused']}.",
              f"Exam {'passed' if result['passed'] else 'NOT passed'}. Gaze apart: {'passed' if result['gaze_passed'] else 'NOT passed'}."]
    return "\n".join(lines)
