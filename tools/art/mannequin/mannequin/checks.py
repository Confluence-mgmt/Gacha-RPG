"""Step 3 of the north star, measured on the posed body. Every line has its number and its limit; nothing is judged by eye here.

Works from the skeleton and the 634 balls that fill the body (Mesh.balls), so it runs everywhere, without the body's mesh.
Where a limit comes from:
  star   docs/ART_NORTH_STAR.md, step 3
  CDC    the table of the CDC in docs/ART_EVIDENCE.md, women of 20 to 44, their mean
  AAOS   the usual figures of the American Academy of Orthopaedic Surgeons. Read in the excerpt of a search only, the page did not open: not certain
  ours   set here, for the reason that stands there
What no check sees: README.md, "What it does not see".
"""
import numpy as np

from .camera import lamp
from .dress import Dress, collar
from .pose import FINGER, TRUNK
from .turns import between, swing, turned_about, unit

GUARD = 1.42  # half the length of the bar between grip and blade, see dress.weapon
# name: (lowest, highest, what the number is)
LIMITS = {
    "forearm to upper arm": (.72, .84, "elbow to wrist against top of the shoulder to elbow (star)"),
    "hanging wrist": (-.04, .04, "height of the wrist above the crotch, in body heights (star)"),
    "hand to face": (.65, 1.0, "wrist to fingertip against chin to hairline (star)"),
    "knee bend": (0, 140, "degrees; below 0 the knee bends forward (star)"),
    "elbow bend": (0, 150, "degrees (star, CDC 150)"),
    "arm raised": (0, 170, "degrees from hanging (star, CDC 172)"),
    "shoulder up": (-10, 45, "degrees the collarbone rises or sinks from rest (ours: 45 and 10 are usual in anatomy books, read in a search excerpt)"),
    "shoulder forward": (-30, 30, "degrees the collarbone goes forward or back (ours: likewise, 30 to 35)"),
    "wrist bend, grip": (0, 30, "degrees (star)"),
    "wrist bend, resting": (0, 80, "degrees (star)"),
    "forearm turn": (-82, 82, "degrees from 'thumb up' (CDC: 82 inward; outward 90, the smaller holds for both)"),
    "head turned": (0, 80, "degrees against the chest (ours: a neck gives 60 to 80, the rest would have to come from the chest)"),
    "head tipped": (-45, 45, "degrees an ear goes to a shoulder, against the chest (AAOS 45)"),
    "head bowed": (-45, 45, "degrees forward, below 0 back, against the chest (AAOS 45)"),
    "waist turned": (0, 65, "degrees shoulders against hips (ours: AAOS 45 for the spine; a figure drawn with energy gets 20 more, Super Arts has 60)"),
    "waist sideways": (-35, 35, "degrees (AAOS 35)"),
    "waist bowed": (-25, 80, "degrees forward, below 0 back (AAOS 25 and 80)"),
    "thigh forward": (-18, 133, "degrees against the hips, below 0 back (CDC 18 and 133)"),
    "thigh outward": (-20, 45, "degrees against the hips, below 0 inward (AAOS 45; inward 20 to 30)"),
    "thigh twisted": (-45, 45, "degrees about its own length against the hips, below 0 outward (AAOS 45 both ways)"),
    "hand off the shaft": (0, .06, "tenths of a metre from the line of the shaft to the middle of the fist (ours: 6 mm, not to be seen)"),
    "fist against the shaft": (0, 12, "degrees between the shaft and the hollow of the fist (ours: more, and the shaft leaves the palm at one end)"),
    "reach missed": (0, .05, "tenths of a metre the arm is too short (ours: 5 mm, not to be seen)"),
    "fists apart": (.75, 3.5, "tenths of a metre between two fists on one shaft (ours: a fist is .75 broad; no grip is longer than 3.5)"),
    "fingers closed": (150, 330, "degrees the four fingers and palm go around the shaft (ours: under half a circle a hand does not hold)"),
    "finger off the shaft": (0, .15, "tenths of a metre from the end of the worst finger to the skin of the shaft (ours: a straight finger has .5 and more)"),
    "finger in the shaft": (-.05, 9, "tenths of a metre between shaft and the nearest finger; below 0 inside (ours: 5 mm is what flesh gives way)"),
    "thumb before the palm": (.05, 9, "tenths of a metre the tip of the thumb lies on the inner side of the hand; below 0 it is turned back (ours)"),
    "hand off the hip": (0, .9, "tenths of a metre from the palm to the hip (ours: half a hand)"),
    "laid finger bend": (0, 45, "degrees at each joint of a finger that lies on the body (ours: a hand at rest is almost open; a folded finger has 60 and more)"),
    "laid finger beside the next": (0, 25, "degrees the same joint differs from that of the finger beside it (ours: resting fingers bend together)"),
    "laid finger seen": (.80, 99, "how much of a finger, thumb too, the lens sees, against the longest-seen finger of this hand, each by its own length "
                                  "(ours: a hand laid on the hip is read by its five fingers)"),
    "laid finger behind cloth": (0, .15, "share of its points, from the root to the tip, that lie behind cloth as it is drawn; only draw asks it (ours: a sleeve or fold "
                                         "may take a nail's breadth)"),
    "finger in the body": (.03, 99, "tenths of a metre between skin of a finger and skin of the trunk (ours: .03 is the cloth between)"),
    "arm in the body": (0, 99, "tenths of a metre between the lower half of the upper arm, forearm or fist and the trunk (ours)"),
    "eye off the point": (0, 1.5, "degrees between where an eye points and the named point (ours: a tenth of an iris)"),
    "eye turned": (0, 32, "degrees out of the middle (ours: more, and the lids hide a part of the iris)"),
    "forearm seen": (.80, 1.25, "length of the forearm in the PICTURE against its upper arm there (ours, T-263: a painter copies what is seen. Kaeda's Super Arts was refused twice "
                                "at .73, where a cuff hid the rest; the two poses that were painted without a fault have .83 to 1.19)"),
    "forearm in sight": (.60, 1, "share of a forearm, elbow to wrist, that no other arm or hand covers, seen from the lens (ours, T-263: a judge guessed the wrist at .5; "
                                 "a whole one is not asked for, because two hands on one grip lie close)"),
    "elbow seen": (40, 150, "degrees the arm bends at the elbow in the PICTURE (ours, T-263: at 32 two judges found no elbow and a forearm far too long; the sound poses have 110 to 145)"),
    "knee missing": (0, 20, "degrees a thigh points at the lens (ours: at 20 it still shows 94% of its length; 90 is straight at us)"),
    "thighs apart": (1.0, 99, "smallest distance of the two thigh lines in the picture, in thigh widths, from hip to knee (R96, star: they may touch, that is 1; "
                              "showcase_arts_2 touches. Less, and one lies over the other)"),
    "shins apart": (1.0, 99, "the same from knee to ankle, in shin widths, also below the edge of the picture (R96, ours: 1 is touching)"),
    "cut": (.30, .70, "where the edge of the picture cuts each thigh: 0 the hip, .5 its middle, 1 the knee (star: the middle; ours: a fifth of the thigh either way)"),
    "toward the lens": (.8, 1.15, "size of a hand or knee through its distance, against the face (ours: 15% is less than hands differ)"),
    "blade toward the lens": (-90, 20, "degrees the point of the weapon comes out of the picture (star: nothing comes at the lens; ours: 20 shows 94% of its length)"),
    "blade in the body": (.10, 99, "tenths of a metre between sword, all of it, and skin, hand and wrist left out (ours: .10 is the coat)"),
    "guard in the hair": (.30, 99, "tenths of a metre between the guard and the skin of head and jaw (ours: hair lies .3 thick)"),
    "weapon in the picture": (0, 1, "distance of tip and pommel from the nearest edge, in picture widths; below 0 they are cut off (ours)"),
    "blade seen": (.30, 1, "share of the blade in the picture, only asked of a pose in LEAVES (the person approved this cut on 27 December; not a measured limit)"),
    "blade unbroken": (0, 0, "0: from the guard down to the bottom edge the blade is in the picture without a gap, and leaves only there (the person approved this cut, likewise)"),
    "hands in the picture": (.01, 1, "distance of any finger or wrist from the nearest edge, in picture widths (ours)"),
    "pommel at the throat": (.60, 99, "tenths of a metre between the pommel and the skin of chin and neck (ours: the collar stands .5 off the neck)"),
    "camera height": (-15, 15, "degrees (star: a little)"),
    "camera tilt": (-15, 15, "degrees (star)"),
    "face in the picture": (.02, .60, "height of the eyes, from the top (ours, R95: in the upper half, a tenth to spare)"),
    "face hidden": (0, 0, "hands, arms, shoulder plate or weapon in front of the face (ours)"),
    "face covered": (.40, 99, "tenths of a metre that arm, hand, plate, collar and sword stay beside eyes, cheeks, mouth, jaw and chin, seen from the lens "
                            "(ours: the poses the person approved keep .43, True Arts at the chin, and .80, Arts)"),
    "face in the shade": (.05, 99, "the same seen from the main light (ours: nearer, and the soft edge of the shadow lies on the face)"),
    "face behind the picture's parts": (0, .10, "share of the rays from the lens to a spot of 1.2 cm around those points that meet cloth, plate, sword or hair as they "
                                         "are drawn; only draw asks it (ours: Arts and True Arts have 0; a tenth is a single hair)"),
    "plate on the wrong side": (0, 0, "0: the shoulder plate is worn where the hero file says it belongs (star: parts on one side only)"),
}


LEAVES = {("u01", "True Arts")}  # the only poses whose blade may leave the picture, at the bottom: the person chose this close cut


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
    trunk, solid = _capsules(pose)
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
        sign = 1 if s == "L" else -1
        collar = chest.T @ pose.turn[f"clavicle.{s}"] @ np.array([sign, 0, 0])
        flat = camera.seen(np.array([a, b, c]))[:, :2] * camera.size
        if (flat >= 0).all() and (flat[1:] <= camera.size).all():  # an arm whose elbow and wrist the picture shows
            say("forearm seen", s, np.linalg.norm(flat[2] - flat[1]) / np.linalg.norm(flat[1] - flat[0]))
            say("elbow seen", s, between(flat[1] - flat[0], flat[2] - flat[1]))
        say("shoulder up", s, np.degrees(np.arcsin(np.clip(collar[1], -1, 1))))
        say("shoulder forward", s, np.degrees(np.arctan2(collar[2], sign * collar[0])))
        fist = pose.at(f"wrist.{s}", np.mean(bones.hand[s]["roots"], 0))
        say("arm in the body", s, min(trunk(a + (b - a) * .5, b) - .34, trunk(b, c) - .26, trunk(c, fist) - .20))
        job = told["hands"][s]
        grips = job["job"] in ("shaft", "handle", "string")
        say("wrist bend, grip" if grips or job["job"] == "fist" else "wrist bend, resting", s,
            between(c - b, pose.turn[f"wrist.{s}"] @ bones.hand[s]["reach"]))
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
            skin = [np.linalg.norm(np.cross(line - spot, way), axis=1) - radius - FINGER for line in _fingers(pose, s)]
            holds = skin[1:4] if job["job"] == "string" else skin[1:]  # three fingers draw a string
            say("finger off the shaft", s, max(line[-1] for line in holds))
            say("finger in the shaft", s, min(line.min() for line in skin))
        if grips or job["job"] == "fist":
            tip = pose.end(f"finger1-3.{s}")
            say("thumb before the palm", s, (tip - pose.at(f"wrist.{s}")) @ (pose.turn[f"wrist.{s}"] @ bones.hand[s]["palm"]))
        seen = camera.seen(np.concatenate([[c], *_fingers(pose, s)]))[:, :2]
        say("hands in the picture", s, np.minimum(seen, 1 - seen).min())
        say("finger in the body", s, min(trunk(line) for line in _fingers(pose, s)) - FINGER)
        if job["job"] == "hip":
            bends = np.array([[between(a, b) for a, b in zip(row, row[1:])] for row in _bones_of_fingers(pose, s)])
            for finger, row in enumerate(bends, 2):
                say("laid finger bend", f"{s} {finger}", row.max())
                if finger < 5:
                    say("laid finger beside the next", f"{s} {finger}", np.abs(row - bends[finger - 1]).max())
            shown = _digits_seen(pose, s, camera)
            for finger, value in enumerate(shown, 1):
                say("laid finger seen", f"{s} {finger}", value / max(shown))
            hand = pose.at(f"wrist.{s}", bones.hand[s]["wrist"] * .4 + np.mean(bones.hand[s]["roots"], 0) * .6)
            hip = bones.head[f"upperleg01.{s}"]
            crest = pose.at("root", [sign * (abs(hip[0]) + .55), hip[1] + 1.1, hip[2]])
            say("hand off the hip", s, np.linalg.norm(hand - crest))
        thigh, knee, ankle = (pose.at(f"{n}.{s}") for n in ("upperleg01", "lowerleg01", "foot"))
        # with a sign: the shin of a sound knee goes back, seen from the front of the thigh
        along, shin = unit(knee - thigh), unit(ankle - knee)
        front = pose.turn[f"upperleg02.{s}"] @ swing(unit(bones.head[f"lowerleg01.{s}"] - bones.head[f"upperleg01.{s}"]), [0, -1, 0]).T @ np.array([0, 0, 1.0])
        say("knee bend", s, np.degrees(np.arctan2(-shin @ unit(front - along * (front @ along)), shin @ along)))
        line = pose.turn["root"].T @ along
        say("thigh forward", s, np.degrees(np.arctan2(line[2], -line[1])))
        say("thigh outward", s, np.degrees(np.arcsin(np.clip(sign * line[0], -1, 1))))
        rest = swing([0, -1, 0], line)
        say("thigh twisted", s, -sign * turned_about(line, rest @ np.array([0, 0, 1.0]), pose.turn["root"].T @ front))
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
    for s in "LR":
        say("forearm in sight", s, _in_sight(pose, camera, s))
    say("head turned", "", between(chest @ np.array([0, 0, 1.0]), pose.turn["head"] @ np.array([0, 0, 1.0])))
    seen = chest.T @ pose.turn["head"] @ np.array([0, 1.0, 0])
    say("head tipped", "", np.degrees(np.arctan2(seen[0], seen[1])))
    say("head bowed", "", np.degrees(np.arctan2(seen[2], seen[1])))
    seen = pose.turn["root"].T @ chest @ np.array([0, 1.0, 0])
    say("waist sideways", "", np.degrees(np.arctan2(seen[0], seen[1])))
    say("waist bowed", "", np.degrees(np.arctan2(seen[2], seen[1])))
    say("waist turned", "", between(_flat(chest), _flat(pose.turn["root"])))
    gap, cuts = _legs(pose, camera)
    say("thighs apart", "", gap["thigh"])
    say("shins apart", "", gap["shin"])
    if told.get("plate"):
        say("plate on the wrong side", "", told["plate"]["worn"] != told["plate"]["right"])
        s = told["plate"]["worn"]
        if s:
            joint = pose.at(f"upperarm01.{s}")
            elbow = pose.at(f"lowerarm01.{s}")
            say("face hidden", "plate", _covers(camera, face_middle, face, [(joint, joint + (elbow - joint) * .4, .85)]))
    things = _before_the_face(pose, told.get("weapon", {}).get("size"))
    light = unit(np.stack([camera.right, camera.up, camera.back], 1) @ lamp(told))
    for name, spot in _marks(pose).items():
        say("face covered", name, _free(spot, unit(camera.place - spot), things))
        say("face in the shade", name, _free(spot, light, things))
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
            body, head, throat = sword_gap(pose, looks, solid)
            say("blade in the body", "", body)
            say("guard in the hair", "", head)
            say("pommel at the throat", "", throat)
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


def _before_the_face(pose, size):
    """What can cover a face, as balls: arms in their sleeves, hands, plate, collar, sword. Hair is only known when the picture is made: covered()."""
    middles, radii, names = pose.balls()
    out = []
    for name, sleeve in (("upperarm", .12), ("lowerarm01", .15), ("lowerarm02", .32), ("wrist", 0)):
        mine = np.array([n.startswith(name) for n in names])
        out.append((middles[mine], radii[mine] + sleeve))
    lines = [line for s in "LR" for line in _fingers(pose, s)]
    out.append((np.concatenate(lines), FINGER))
    if pose.told.get("plate", {}).get("worn"):
        points = np.concatenate([p["points"] for p in Dress._plate(pose, pose.told["plate"]["worn"])])
        out.append((points, .10))
    out.append((collar(pose)[0], .08))
    if size:
        turn, middle, r = pose.shaft["turn"], pose.shaft["middle"], pose.shaft["radius"]
        along, over = np.linspace(size["from"], size["to"], 100), np.linspace(-.5, .5, 14) * size["wide"]
        blade = np.array([[a, 0, o] for a in along for o in over])
        guard = np.array([[size["from"] - .15, 0, o] for o in np.linspace(-GUARD, GUARD, 24)])
        grip = np.array([[a, 0, 0] for a in np.linspace(-size["back"], size["from"], 16)])
        knob = np.array([[-size["back"] - .3, 0, 0]])
        out += [(p @ turn.T + middle, w) for p, w in ((blade, .10), (guard, .24), (grip, r), (knob, .33))]
    return np.concatenate([p for p, _ in out]), np.concatenate([np.full(len(p), r) if np.isscalar(r) else r for p, r in out])


def _free(point, way, things):
    """How far the nearest thing stays from the line that leaves the point along 'way'; below 0 it stands in it."""
    middles, radii = things
    ahead = (middles - point) @ way
    far = np.linalg.norm(middles - point - ahead[:, None] * way, axis=1) - radii
    return far[ahead > .1].min(initial=9)


def covered(pose, camera, parts, spot=.12):
    """For draw: the face, and fingers laid on the body, against the triangles that are drawn, hair too. Skin is left out: measure() knows it."""
    a, b, c = [], [], []
    for part in parts:
        if part["name"] in ("skin", "eyeball", "iris", "lashes", "brow", "teeth"):
            continue
        points = np.asarray(part["points"], float)
        ways = np.array([(f[0], f[i], f[i + 1]) for f in part["faces"] for i in range(1, len(f) - 1)])
        for into, corner in zip((a, b, c), ways.T):
            into.append(points[corner])
    a, b, c = (camera.seen(np.concatenate(v)) for v in (a, b, c))

    def hidden(point, gap):
        x, y, deep = camera.seen(point)[0]
        e, f, g = ((q[:, 0] - x) * (r[:, 1] - y) - (r[:, 0] - x) * (q[:, 1] - y) for q, r in ((b, c), (c, a), (a, b)))
        whole = e + f + g
        inside = (np.abs(whole) > 1e-12) & (e * whole >= 0) & (f * whole >= 0) & (g * whole >= 0)
        depth = (e * a[:, 2] + f * b[:, 2] + g * c[:, 2])[inside] / whole[inside]
        return bool((depth < deep - gap).any())
    out = []
    turns = np.radians(np.arange(0, 360, 30))
    for name, middle in _marks(pose).items():
        hits = [hidden(middle + (camera.right * np.cos(t) + camera.up * np.sin(t)) * spot * far, .1) for t in turns for far in (.5, 1)]
        out.append(("face behind the picture's parts", name, float(np.mean(hits))))
    for s in "LR":
        if pose.told["hands"][s]["job"] == "hip":
            for finger, line in enumerate(_fingers(pose, s), 1):  # the skin of a finger lies nearer to us than its middle
                out.append(("laid finger behind cloth", f"{s} {finger}", float(np.mean([hidden(p, FINGER) for p in line]))))
    return judge(out)


def _marks(pose):
    return {name: pose.at("head", spot) for name, spot in pose.bones.facts["face"].items()}


def _around(pose, s, way, spot):
    """How far fingers and palm go around the shaft, from the root of the hand to the tips. The least closed finger counts."""
    out = []
    for finger in range(2, 6):
        points = [pose.at(f"wrist.{s}")] + [pose.at(f"finger{finger}-{j}.{s}") for j in (1, 2, 3)] + [pose.end(f"finger{finger}-3.{s}")]
        flat = [unit(p - spot - way * ((p - spot) @ way)) for p in points]
        out.append(sum(between(a, b) for a, b in zip(flat, flat[1:])))
    return min(out)


def _capsules(pose):
    """trunk(points...) : how far a line, or a row of points, stays from the skin of the trunk, head and thighs."""
    middles, radii, names = pose.balls()
    mine = np.array([n.startswith(TRUNK) for n in names])

    def trunk(a, b=None):
        line = np.atleast_2d(a) if b is None else a + (b - a) * np.linspace(0, 1, 9)[:, None]
        return (np.linalg.norm(line[:, None] - middles[mine][None], axis=2) - radii[mine]).min()
    return trunk, (middles, radii, names)


def _fingers(pose, s):
    """Thumb first: each finger as a row of points from its root to its tip."""
    out = []
    for f in range(1, 6):
        ends = [pose.at(f"finger{f}-{j}.{s}") for j in (1, 2, 3)] + [pose.end(f"finger{f}-3.{s}")]
        out.append(np.concatenate([a + (b - a) * np.linspace(0, 1, 5)[:, None] for a, b in zip(ends[f == 1:], ends[(f == 1) + 1:])]))
    return out


def _bones_of_fingers(pose, s):
    """For the four fingers: the way of the hand toward this finger, then of its three bones."""
    out = []
    for f in range(2, 6):
        ends = [pose.at(f"finger{f}-{j}.{s}") for j in (1, 2, 3)] + [pose.end(f"finger{f}-3.{s}")]
        ways = [b - a for a, b in zip(ends, ends[1:])]
        palm = pose.turn[f"wrist.{s}"] @ pose.bones.hand[s]["palm"]
        flat = ways[0] - palm * (ways[0] @ palm)  # a fan is no bend
        out.append([flat, *ways])
    return out


def _digits_seen(pose, s, camera):
    """For thumb and fingers: length in the picture of what neither palm, other fingers nor body hide, by the real length."""
    lines = _fingers(pose, s)
    middles, radii, names = pose.balls()
    mine = np.array([n.startswith(TRUNK) for n in names])
    wrist = pose.at(f"wrist.{s}")
    out = []
    for i, line in enumerate(lines):
        things = [(middles[mine], radii[mine])]
        for j in range(5):
            if j != i:
                things.append((lines[j], np.full(len(lines[j]), FINGER)))
            if j:
                hand = wrist + (lines[j][0] - wrist) * np.linspace(.2, .95, 10)[:, None]
                things.append((hand, np.full(10, .13)))
        things = np.concatenate([a for a, _ in things]), np.concatenate([b for _, b in things])
        free = np.array([_free(p, unit(camera.place - p), things) > 0 for p in line])
        flat = camera.seen(line)[:, :2]
        long = np.linalg.norm(np.diff(flat, axis=0), axis=1) * camera.wide
        out.append(float((long * (free[1:] & free[:-1])).sum() / np.linalg.norm(np.diff(line, axis=0), axis=1).sum()))
    return out


def _legs(pose, camera):
    """Both legs, followed row by row from the hips to the ankles, also below the edge of the picture: a wider cut must not show a crossing."""
    lines, cuts = {}, {}
    thick = pose.bones.facts["thick"]
    for s in "LR":
        ends = [pose.at(f"{n}.{s}") for n in ("upperleg01", "lowerleg01", "foot")]
        t = np.linspace(0, 1, 60)
        for part, a, b in (("thigh", *ends[:2]), ("shin", *ends[1:])):
            seen = camera.seen(a + (b - a) * t[:, None])
            lines[part, s] = seen, np.interp(t, [0, .5, 1], thick[part]) * 2 * camera.lens / 36 / seen[:, 2]
        below = np.flatnonzero(lines["thigh", s][0][:, 1] >= 1)
        cuts[s] = t[below[0]] if len(below) else 1.0
    # her left leg is at the right of the picture when we see her front, at the left when we see her back
    side = 1 if (pose.turn["root"] @ np.array([1.0, 0, 0])) @ camera.right >= 0 else -1
    gaps = {}
    for part in ("thigh", "shin"):
        (one, wide), whole = lines[part, "L"], np.concatenate([lines["thigh", "R"][0], lines["shin", "R"][0]])
        (two, broad), other = lines[part, "R"], np.concatenate([lines["thigh", "L"][0], lines["shin", "L"][0]])
        found = []
        for (x, y, _), w in zip(one, wide):  # every place of this leg against all of the other, so that no row stays without a partner
            found += [side * (x - at) / w for at in _crossings(whole, y)]
        for (x, y, _), w in zip(two, broad):
            found += [side * (at - x) / w for at in _crossings(other, y)]
        gaps[part] = min(found) if found else 99
    return gaps, cuts


def _crossings(line, y):
    """Where a line in the picture passes the row y."""
    a, b = line[:-1], line[1:]
    hit = np.flatnonzero((np.minimum(a[:, 1], b[:, 1]) <= y) & (y <= np.maximum(a[:, 1], b[:, 1])) & (a[:, 1] != b[:, 1]))
    return [a[i, 0] + (b[i, 0] - a[i, 0]) * (y - a[i, 1]) / (b[i, 1] - a[i, 1]) for i in hit]


def _in_sight(pose, camera, s):
    """How much of her forearm the lens sees past the other arm and its hand, in their sleeves."""
    other = "R" if s == "L" else "L"
    joints = [pose.at(f"{n}.{other}") for n in ("upperarm01", "lowerarm01", "wrist", "finger3-2")]
    line = np.linspace(pose.at(f"lowerarm01.{s}"), pose.at(f"wrist.{s}"), 41)
    hidden = np.zeros(len(line), bool)
    for (a, b), thick in zip(zip(joints, joints[1:]), (.40, .32, .34)):
        for i, spot in enumerate(line):
            way = unit(camera.place - spot)
            across = np.linspace(a, b, 41) - spot
            before = across @ way
            hidden[i] |= ((before > 0) & (np.linalg.norm(across - before[:, None] * way, axis=1) < thick)).any()
    return 1 - hidden.mean()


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


def _framed(pose, camera, size, leaves, say):
    """The whole weapon lies in the picture. Only a pose of LEAVES that says "leaves": "bottom" may let its blade run out, there and nowhere else."""
    if leaves not in (None, "bottom"):
        raise ValueError(f"a blade may leave the picture at the bottom only, not: {leaves}")
    middle, turn = pose.shaft["middle"], pose.shaft["turn"]
    ends = [[-size["from"] - .1, 0, 0], [size["to"], 0, 0]]
    if leaves is None or (pose.told["hero"], pose.told["step"]) not in LEAVES:
        seen = camera.seen(np.array(ends) @ turn.T + middle)[:, :2]
        say("weapon in the picture", "", np.minimum(seen, 1 - seen).min())
        return
    hilt = camera.seen(np.array([ends[0], [size["from"], 0, GUARD], [size["from"], 0, -GUARD]]) @ turn.T + middle)[:, :2]
    along = np.linspace(size["from"], size["to"], 101)
    sides = [camera.seen(np.stack([along, 0 * along, 0 * along + z], 1) @ turn.T + middle)[:, :2] for z in (-size["wide"] / 2, size["wide"] / 2)]
    inside = (sides[0][:, 1] <= 1) & (sides[1][:, 1] <= 1)
    edges = [np.minimum(hilt, 1 - hilt).min()] + [np.min([p[inside, 0].min(), 1 - p[inside, 0].max(), p[:, 1].min()]) for p in sides if inside.any()]
    say("weapon in the picture", "", min(edges))
    say("blade seen", "", inside.mean())
    say("blade unbroken", "", not (inside[0] and not inside[-1] and (np.diff(inside.astype(int)) != 0).sum() == 1))


def sword_gap(pose, size, solid=None):
    """Smallest distance between the sword, a few boxes, and the skin: of the whole body but for hands and wrists; of its guard and the head alone; of its pommel, chin and neck."""
    middles, radii, names = solid or pose.balls()
    turn, middle = pose.shaft["turn"], pose.shaft["middle"]
    inside = (middles - middle) @ turn
    grip, r = size["from"] - .5, pose.shaft["radius"]
    guard = [grip + .12, -.2, -GUARD], [grip + .78, .2, GUARD]
    boxes = [([size["from"], -size["thick"] / 2, -size["wide"] / 2], [size["to"], size["thick"] / 2, size["wide"] / 2]), guard,
             ([-size["back"] - .62, -.3, -.3], [-size["back"], .3, .3]), ([-size["back"], -r, -r], [grip, r, r])]
    away = lambda box, who: (np.linalg.norm(inside[who] - np.clip(inside[who], *box), axis=1) - radii[who]).min()  # noqa: E731
    body = np.array([not n.startswith(("wrist", "finger", "metacarpal", "lowerarm")) for n in names])
    head = np.array([n.startswith(("head", "jaw", "special", "orbicularis")) for n in names])
    neck = head | np.array([n.startswith("neck") for n in names])
    return min(away(np.array(box), body) for box in boxes), away(np.array(guard), head), away(np.array(boxes[2]), neck)
