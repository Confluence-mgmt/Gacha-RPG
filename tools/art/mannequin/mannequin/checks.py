"""Step 3 of the north star, measured on the posed body. Every line has its number and its limit; nothing is judged by eye here.

Works from the skeleton alone, so it runs everywhere. Limits: docs/ART_NORTH_STAR.md, step 3; those marked 'ours' are set here.
"""
import numpy as np

from .turns import between, unit

GUARD = 1.42  # half the length of the bar between grip and blade, see dress.weapon
# name: (lowest, highest, what the number is)
LIMITS = {
    "forearm to upper arm": (.72, .84, "elbow to wrist against top of the shoulder to elbow"),
    "hanging wrist": (-.04, .04, "height of the wrist above the crotch, in body heights"),
    "hand to face": (.65, 1.0, "wrist to fingertip against chin to hairline"),
    "knee bend": (0, 140, "degrees; below 0 a knee would bend forward"),
    "elbow bend": (0, 150, "degrees"),
    "arm raised": (0, 170, "degrees from hanging"),
    "wrist bend, grip": (0, 30, "degrees"),
    "wrist bend, resting": (0, 80, "degrees"),
    "forearm turn": (-85, 85, "degrees from 'thumb up'"),
    "head turned": (0, 80, "degrees against the chest"),
    "waist turned": (0, 65, "degrees shoulders against hips"),
    "hand off the shaft": (0, .06, "tenths of a metre from the line of the shaft to the middle of the fist"),
    "fist against the shaft": (0, 12, "degrees between the shaft and the hollow of the fist"),
    "reach missed": (0, .05, "tenths of a metre the arm is too short"),
    "fists apart": (.75, 3.5, "tenths of a metre between two fists on one shaft"),
    "fingers closed": (150, 330, "degrees the four fingers and palm go around the shaft"),
    "hand off the hip": (0, .9, "tenths of a metre from the palm to the hip"),
    "eye off the point": (0, 1.5, "degrees between where an eye points and the named point"),
    "eye turned": (0, 32, "degrees out of the middle; more, and the iris is hidden (ours)"),
    "knee missing": (0, 25, "degrees a thigh in the picture points at the lens and hides its knee (ours: 90 is straight at us)"),
    "thighs apart": (.80, 99, "smallest distance of the two thigh lines in the picture, in thigh widths: 1 they touch, 0 they cross (ours)"),
    "cut": (.30, .70, "where the edge of the picture cuts each thigh: 0 the hip, .5 its middle, 1 the knee (ours)"),
    "toward the lens": (.8, 1.15, "size of a hand or knee through its distance, against the face (ours)"),
    "blade toward the lens": (-90, 20, "degrees the point of the weapon comes out of the picture (ours)"),
    "blade in the body": (.0, 99, "tenths of a metre between the blade or its guard and the body (ours)"),
    "weapon in the picture": (0, 1, "distance of tip and pommel from the nearest edge, in picture widths; below 0 they are cut off (ours)"),
    "blade seen": (.5, 1, "share of the blade in the picture, only asked of a pose that says its blade leaves at the bottom (ours)"),
    "camera height": (-15, 15, "degrees"),
    "camera tilt": (-15, 15, "degrees"),
    "face in the picture": (.02, .60, "height of the eyes, from the top (ours, R95: in the upper half)"),
    "face hidden": (0, 0, "hands, arms or weapon in front of the face (ours)"),
}


def measure(pose, camera):
    """A list of (name, who, number)."""
    out = []
    say = lambda name, who, value: out.append((name, who, float(value)))  # noqa: E731
    bones, facts, told = pose.bones, pose.bones.facts, pose.told
    face = facts["hairline"] - facts["chin"]
    tall = facts["top"] - facts["sole"]
    face_middle = pose.at("head", [0, (facts["hairline"] + facts["chin"]) / 2, facts["eyes"]["L"]["centre"][2]])
    face_far = camera.seen(face_middle)[0][2]
    chest = pose.turn["spine01"]
    for s in "LR":
        at = lambda n: bones.head[f"{n}.{s}"]  # noqa: E731
        shoulder, elbow, wrist = at("upperarm01"), at("lowerarm01"), at("wrist")
        top = np.array(facts["shoulder_top"][s])
        upper, fore = np.linalg.norm(elbow - top), np.linalg.norm(wrist - elbow)
        say("forearm to upper arm", s, fore / upper)
        say("hanging wrist", s, (top[1] - upper - fore - facts["crotch"]) / tall)
        tip = np.array(facts["tips"][f"3.{s}"])
        say("hand to face", s, _path([wrist, at("finger3-1"), at("finger3-2"), at("finger3-3"), tip]) / face)
        a, b, c = pose.at(f"upperarm01.{s}"), pose.at(f"lowerarm01.{s}"), pose.at(f"wrist.{s}")
        say("elbow bend", s, between(b - a, c - b))
        say("arm raised", s, between(b - a, chest @ np.array([0, -1.0, 0])))
        job = told["hands"][s]
        grips = job["job"] in ("shaft", "handle", "string")
        say("wrist bend, grip" if grips or job["job"] == "fist" else "wrist bend, resting", s, pose.notes[s]["wrist"])
        say("forearm turn", s, pose.notes[s]["forearm_twist"])
        say("reach missed", s, pose.notes[s]["short"])
        if grips:
            way, spot, radius = pose.held(s, job)
            centre = pose.at(f"wrist.{s}", pose._grip_centre(s, radius, job["job"]))
            say("hand off the shaft", s, np.linalg.norm(np.cross(centre - spot, way)))
            lies = pose.turn[f"wrist.{s}"] @ bones.hand[s]["lies"]
            say("fist against the shaft", s, min(between(lies, way), between(-lies, way)))
            if job["job"] != "string":
                say("fingers closed", s, _around(pose, s, way, spot))
        if job["job"] == "hip":
            hand = pose.at(f"wrist.{s}", bones.hand[s]["wrist"] * .4 + np.mean(bones.hand[s]["roots"], 0) * .6)
            sign = 1 if s == "L" else -1
            hip = bones.head[f"upperleg01.{s}"]
            crest = pose.at("root", [sign * (abs(hip[0]) + .55), hip[1] + 1.1, hip[2]])
            say("hand off the hip", s, np.linalg.norm(hand - crest))
        thigh, knee, ankle = (pose.at(f"{n}.{s}") for n in ("upperleg01", "lowerleg01", "foot"))
        # with a sign: the shin of a sound knee goes back, seen from the front of the thigh
        bend = between(knee - thigh, ankle - knee)
        front = pose.turn[f"upperleg02.{s}"] @ np.array([0, 0, 1.0])
        say("knee bend", s, bend if (ankle - knee) @ front <= 0 or bend < 4 else -bend)
        middle = thigh + (knee - thigh) * .5
        say("knee missing", s, max(0, 90 - between(knee - thigh, camera.place - middle)))
        eye = pose.turn[f"eye.{s}"] @ np.array([0, 0, 1.0])
        say("eye off the point", s, between(eye, pose.goal - pose.look[s]))
        say("eye turned", s, between(eye, pose.turn["head"] @ np.array([0, 0, 1.0])))
        for what, point in (("hand", pose.at(f"finger3-1.{s}")), ("knee", knee)):
            seen = camera.seen(point)[0]
            if what == "hand" or 0 <= seen[1] <= 1:
                say("toward the lens", f"{what} {s}", face_far / seen[2])
        say("face hidden", f"arm {s}", _covers(camera, face_middle, face, [(a, b, .35), (b, c, .28), (c, pose.at(f"finger3-2.{s}"), .30)]))
    say("head turned", "", between(chest @ np.array([0, 0, 1.0]), pose.turn["head"] @ np.array([0, 0, 1.0])))
    say("waist turned", "", between(_flat(chest), _flat(pose.turn["root"])))
    gap, cuts = _legs(pose, camera)
    say("thighs apart", "", gap)
    if told.get("cut", "thigh") == "thigh":
        for s in "LR":
            say("cut", s, cuts[s])
    say("camera height", "", told["camera"].get("below", 0))
    say("camera tilt", "", told["camera"].get("roll", 0))
    say("face in the picture", "", camera.seen(face_middle)[0][1])
    if pose.shaft:
        way = pose.shaft["way"]
        say("blade toward the lens", "", 90 - between(way, camera.back))
        on = [s for s in "LR" if told["hands"][s]["job"] == "shaft"]
        if len(on) == 2:
            say("fists apart", "", np.linalg.norm(pose.at("wrist.L", pose._grip_centre("L", pose.shaft["radius"]))
                                                  - pose.at("wrist.R", pose._grip_centre("R", pose.shaft["radius"]))))
        looks = told["weapon"].get("size")
        if looks:
            say("blade in the body", "", blade_gap(pose, looks))
            _framed(pose, camera, looks, told["weapon"].get("leaves"), say)
            start, end = (pose.shaft["middle"] + way * looks[k] for k in ("from", "to"))
            say("face hidden", "blade", _covers(camera, face_middle, face, [(start, end, looks["wide"] / 2)]))
    return out


def judge(measured):
    """The same list with the verdict: (name, who, number, lowest, highest, sound)."""
    return [(n, w, v, *LIMITS[n][:2], LIMITS[n][0] - 1e-6 <= v <= LIMITS[n][1] + 1e-6) for n, w, v in measured]


def wrong(pose, camera):
    return sorted({name for name, _, _, _, _, sound in judge(measure(pose, camera)) if not sound})


def _path(points):
    return sum(np.linalg.norm(b - a) for a, b in zip(points, points[1:]))


def _flat(turn):
    v = turn @ np.array([0, 0, 1.0])
    return unit([v[0], 0, v[2]])


def _around(pose, s, way, spot):
    """How far fingers and palm go around the shaft, from the root of the hand to the tips. The least closed finger counts."""
    out = []
    for finger in range(2, 6):
        points = [pose.at(f"wrist.{s}")] + [pose.at(f"finger{finger}-{j}.{s}") for j in (1, 2, 3)] + [pose.end(f"finger{finger}-3.{s}")]
        flat = [unit(p - spot - way * ((p - spot) @ way)) for p in points]
        out.append(sum(between(a, b) for a, b in zip(flat, flat[1:])))
    return min(out)


def _legs(pose, camera):
    """Both thigh lines, followed row by row from the hips to the knee, also below the edge of the picture: a wider cut must not show a crossing."""
    lines, cuts = {}, {}
    thick = pose.bones.facts["thick"]["thigh"]
    for s in "LR":
        a, b = pose.at(f"upperleg01.{s}"), pose.at(f"lowerleg01.{s}")
        t = np.linspace(0, 1, 60)
        seen = camera.seen(a + (b - a) * t[:, None])
        lines[s] = seen, np.interp(t, [0, .5, 1], thick) * 2 * camera.lens / 36 / seen[:, 2]
        below = np.flatnonzero(seen[:, 1] >= 1)
        cuts[s] = t[below[0]] if len(below) else 1.0
    # her left leg is at the right of the picture when we see her front, at the left when we see her back
    side = 1 if (pose.turn["root"] @ np.array([1.0, 0, 0])) @ camera.right >= 0 else -1
    (one, wide), (two, _) = lines["L"], lines["R"]
    order = np.argsort(two[:, 1])
    gaps = []
    for (x, y, _), w in zip(one, wide):
        if two[:, 1].min() <= y <= two[:, 1].max():
            gaps.append(side * (x - np.interp(y, two[order, 1], two[order, 0])) / w)
    return (min(gaps) if gaps else 0), cuts


def _covers(camera, face_middle, face, rods):
    """1 when one of these thick lines lies in front of eyes, nose or mouth."""
    middle = camera.seen(face_middle)[0]
    half = face * .36 * camera.lens / 36 / middle[2]
    for a, b, radius in rods:
        for t in np.linspace(0, 1, 40):
            seen = camera.seen(a + (b - a) * t)[0]
            if seen[2] < middle[2] - .2 and np.linalg.norm(seen[:2] - middle[:2]) < half + radius * camera.lens / 36 / seen[2] * .8:
                return 1
    return 0


def balls(pose):
    """The body as balls: head, neck, trunk and thighs. (middle, radius)"""
    facts = pose.bones.facts
    out = [(pose.at("head", [0, (facts["top"] + facts["chin"]) / 2 + .1, facts["eyes"]["L"]["centre"][2] - .95]), .88),
           (pose.at("neck02"), .42), (pose.at("spine01", pose.bones.head["spine01"] + [0, 0, .1]), .95),
           (pose.at("spine03", pose.bones.head["spine02"] * .5 + pose.bones.head["spine03"] * .5 + [0, 0, .35]), .85),
           (pose.at("root", pose.bones.head["spine04"] + [0, -.3, .45]), .95)]
    for s in "LR":
        a, b = pose.at(f"upperleg01.{s}"), pose.at(f"lowerleg01.{s}")
        out += [(a + (b - a) * t, float(np.interp(t, [0, .5, 1], facts["thick"]["thigh"]))) for t in np.linspace(0, 1, 6)]
        a, b = pose.at(f"upperarm01.{s}"), pose.at(f"lowerarm01.{s}")
        out += [(a + (b - a) * t, .32) for t in np.linspace(0, .9, 5)]
    return out


def _framed(pose, camera, size, leaves, say):
    """The whole weapon lies in the picture. Only a pose that says "leaves": "bottom" may let its blade run out, there and nowhere else."""
    middle, turn = pose.shaft["middle"], pose.shaft["turn"]
    ends = [[-size["from"] - .1, 0, 0], [size["to"], 0, 0]]
    if leaves is None:
        seen = camera.seen(np.array(ends) @ turn.T + middle)[:, :2]
        say("weapon in the picture", "", np.minimum(seen, 1 - seen).min())
        return
    if leaves != "bottom":
        raise ValueError(f"a blade may leave the picture at the bottom only, not: {leaves}")
    hilt = camera.seen(np.array([ends[0], [size["from"], 0, GUARD], [size["from"], 0, -GUARD]]) @ turn.T + middle)[:, :2]
    along = np.linspace(size["from"], size["to"], 101)
    sides = [camera.seen(np.stack([along, 0 * along, 0 * along + z], 1) @ turn.T + middle)[:, :2] for z in (-size["wide"] / 2, size["wide"] / 2)]
    inside = (sides[0][:, 1] <= 1) & (sides[1][:, 1] <= 1)
    edges = [np.minimum(hilt, 1 - hilt).min()] + [np.min([p[inside, 0].min(), 1 - p[inside, 0].max(), p[:, 1].min()]) for p in sides if inside.any()]
    say("weapon in the picture", "", min(edges))
    say("blade seen", "", inside.mean())


def blade_gap(pose, size):
    """Smallest distance between the blade or its guard, two flat boxes, and the body."""
    turn, middle = pose.shaft["turn"], pose.shaft["middle"]
    boxes = [([size["from"], -size["thick"] / 2, -size["wide"] / 2], [size["to"], size["thick"] / 2, size["wide"] / 2]),
             ([size["from"] - .3, -.2, -GUARD], [size["from"] + .2, .2, GUARD])]
    out = []
    for centre, radius in balls(pose):
        inside = turn.T @ (centre - middle)
        out += [np.linalg.norm(inside - np.clip(inside, low, high)) - radius for low, high in boxes]
    return min(out)
