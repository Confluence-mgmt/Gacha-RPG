"""From the few numbers of a pose file to every bone. No mesh and no Blender is needed here.

Left and right are hers. x to her left (the right of the picture when she faces us), y up, z towards us.
"""
import numpy as np

from .turns import about, between, body_turn, cross, frame, part, skin, swing, turned_about, unit

SPINE = {"spine05": .10, "spine04": .20, "spine03": .25, "spine02": .25, "spine01": .20}
NECK = {"neck01": .3, "neck02": .25, "neck03": .25, "head": .2}
PALM = .15    # half the thickness of a palm
FINGER = .065  # half the thickness of a finger
RESTS = .15    # a finger that rests on the body lies on belt or coat, that far from the skin
TRUNK = ("root", "spine", "pelvis", "breast", "upperleg", "neck", "head", "jaw", "special", "orbicularis")
SLANT = 14     # degrees a shaft lies slanted in the hand
CURL = (92, 105, 70)  # as far as the three joints of a finger close


class Skeleton:
    def __init__(self, facts):
        self.facts = facts
        self.head = {n: np.array(b["head"]) for n, b in facts["bones"].items()}
        self.tail = {n: np.array(b["tail"]) for n, b in facts["bones"].items()}
        self.parent = {n: b["parent"] for n, b in facts["bones"].items()}
        self.names = list(self.head)
        for s in "LR":  # half way along a limb it only turns about its own line, so that joint has to lie on the line
            for a, middle, b in (("upperarm01", "upperarm02", "lowerarm01"), ("lowerarm01", "lowerarm02", "wrist"), ("upperleg01", "upperleg02", "lowerleg01")):
                start, way = self.head[f"{a}.{s}"], unit(self.head[f"{b}.{s}"] - self.head[f"{a}.{s}"])
                self.head[f"{middle}.{s}"] = start + way * ((self.head[f"{middle}.{s}"] - start) @ way)
        self.hand = {s: self._hand(s) for s in "LR"}

    def _hand(self, s):
        wrist = self.head[f"wrist.{s}"]
        roots = [self.head[f"finger{i}-1.{s}"] for i in range(2, 6)]
        reach = unit(np.mean(roots, 0) - wrist)
        across = unit(roots[0] - roots[3])  # from the little finger to the index
        palm = unit(cross(reach, across))
        if palm @ (np.array(self.facts["tips"][f"1.{s}"]) - wrist) < 0:
            palm = -palm
        across = unit(across - palm * (across @ palm))
        # A shaft lies a little diagonally in a hand, from the root of the index to the heel of the palm.
        lies = unit(across * np.cos(np.radians(SLANT)) + reach * np.sin(np.radians(SLANT)))
        return {"wrist": wrist, "roots": roots, "reach": reach, "palm": palm, "across": across, "lies": lies}


class Pose:
    """turn[bone] and move[bone] carry a point of the body at rest to its place: turn @ point + move."""

    def __init__(self, skeleton, told, weapon=None):
        self.bones, self.told, self.weapon = skeleton, told, weapon
        self.turn, self.move, self.own = {}, {}, {}
        self.notes = {}
        hips = body_turn(**told.get("hips", {}))
        self.own["root"] = hips
        chest = body_turn(**told.get("chest", {}))
        for name, share in SPINE.items():
            self.own[name] = part(chest, share)
        self._spread()
        want = body_turn(**told.get("head", {}))
        rest = self.turn["spine01"].T @ want
        for name, share in NECK.items():
            self.own[name] = part(rest, share)
        self._spread()
        self.shaft = self._shaft()
        for s in "LR":
            self._leg(s, told.get("legs", {}).get(s, {}))
        for s in "LR":  # after the legs, because a hand on the hip lies on what is there
            self._arm(s, told["hands"][s])
        self._spread()
        self._eyes()

    def _spread(self):
        """Parents first: each bone turns about its own joint, carried along by its parent."""
        for name in self.bones.names:
            p = self.bones.parent[name]
            turn, move = (self.turn[p], self.move[p]) if p else (np.eye(3), np.zeros(3))
            own, joint = self.own.get(name, np.eye(3)), self.bones.head[name]
            self.turn[name] = turn @ own
            self.move[name] = turn @ (joint - own @ joint) + move

    def at(self, name, point=None):
        """Where a joint, or a point carried by that bone, has gone."""
        return self.turn[name] @ (self.bones.head[name] if point is None else np.asarray(point, float)) + self.move[name]

    def end(self, name):
        return self.at(name, self.bones.tail[name])

    def _set(self, name, turn):
        """Gives the bone this turn in the world."""
        self.own[name] = self.turn[self.bones.parent[name]].T @ turn
        self._spread()

    def _shaft(self):
        told = self.told.get("weapon")
        if not told:
            return None
        chest = self.at("spine01")
        way = unit(told["points"])
        flat = np.asarray(told.get("flat", [0, 0, 1]), float)
        turn = frame(way, flat)  # columns: to the tip, out of the flat side, along the guard
        return {"middle": chest + np.asarray(told["at"], float), "way": way, "turn": turn,
                "radius": told.get("radius", .17)}

    def balls(self):
        """The whole body as the balls that Mesh.balls filled it with, where this pose carries them: middles, radii, main bones."""
        told = self.bones.facts["balls"]
        names = list(self.turn)
        share = np.zeros((len(told), len(names)))
        for i, ball in enumerate(told):
            for name, part_of in ball[4].items():
                share[i, names.index(name)] = part_of
        share /= share.sum(1, keepdims=True)
        middles = skin(np.array([b[:3] for b in told]), share, np.array([self.turn[n] for n in names]), np.array([self.move[n] for n in names]))
        return middles, np.array([b[3] for b in told]), np.array([max(b[4], key=b[4].get) for b in told])

    # arms

    def _arm(self, s, job):
        hand, sign = self.bones.hand[s], 1 if s == "L" else -1
        shoulder = self.told.get("shoulders", {}).get(s, {})
        up, front = shoulder.get("up", 0), shoulder.get("front", 0)
        self._set(f"clavicle.{s}", self.turn["spine01"] @ about([0, 0, 1], sign * up) @ about([0, 1, 0], -sign * front))
        target = self._hand_target(s, job)
        joint = self.at(f"upperarm01.{s}")
        rest = {n: self.bones.head[f"{n}.{s}"] for n in ("upperarm01", "lowerarm01", "wrist")}
        long = np.linalg.norm(rest["lowerarm01"] - rest["upperarm01"]), np.linalg.norm(rest["wrist"] - rest["lowerarm01"])
        best = None
        want = job.get("elbow", 20)
        for roll, place, turn in target:
            for elbow in (range(int(want) - 20, int(want) + 21, 10) if len(target) > 1 else [want]):
                found = self._reach(s, joint, place, elbow, long)
                bend, twist = self._wrist(s, found, turn)
                cost = bend ** 2 + max(0, abs(twist) - 55) ** 2 * 4 + (elbow - want) ** 2 * .3 + 1e5 * found["short"] ** 2
                cost += job.get("near", .5) * ((roll - job.get("roll", roll) + 180) % 360 - 180) ** 2
                if best is None or cost < best[0]:
                    best = cost, found, turn, bend, twist, roll, elbow
        _, found, turn, bend, twist, roll, elbow = best
        self.notes[s] = {"wrist": bend, "forearm_twist": twist, "elbow": found["angle"], "short": found["short"],
                         "roll": roll, "swivel": elbow}
        upper, fore, hinge = found["upper"], found["fore"], found["hinge"]
        rest_upper, rest_fore = rest["lowerarm01"] - rest["upperarm01"], rest["wrist"] - rest["lowerarm01"]
        rest_hinge = cross(rest_upper, rest_fore)
        whole = frame(upper, hinge) @ frame(rest_upper, rest_hinge).T
        carried = self.turn[f"shoulder01.{s}"]
        only_swing = swing(carried @ rest_upper, upper) @ carried
        self._set(f"upperarm01.{s}", part(whole @ only_swing.T, .5) @ only_swing)
        self._set(f"upperarm02.{s}", whole)
        lower = frame(fore, hinge) @ frame(rest_fore, rest_hinge).T
        # the turn of the hand about the forearm is spread along the forearm, as the two bones of a forearm do it
        over = turned_about(fore, lower @ hand["palm"], turn @ hand["palm"])
        self._set(f"lowerarm01.{s}", about(fore, over * .3) @ lower)
        self._set(f"lowerarm02.{s}", about(fore, over * .75) @ lower)
        self._set(f"wrist.{s}", turn)
        self._fingers(s, job)

    def _reach(self, s, joint, place, elbow, long):
        """Two bones to one point. The elbow hangs down at 0 and goes outward to 90."""
        way = place - joint
        far = np.linalg.norm(way)
        a, b = long
        reach = np.clip(far, abs(a - b) * 1.05 + .3, (a + b) * .998)
        way = way / far
        down = np.array([0, -1.0, 0]) if abs(way[1]) < .97 else -self.turn["spine01"][:, 2]
        down = unit(down - way * (down @ way))
        out = cross(way, down)
        if out @ (self.turn["spine01"] @ [1 if s == "L" else -1, 0, 0]) < 0:
            out = -out
        side = np.cos(np.radians(elbow)) * down + np.sin(np.radians(elbow)) * out
        along = (a * a - b * b + reach * reach) / (2 * reach)
        knee = joint + way * along + side * np.sqrt(max(a * a - along * along, 0))
        hand = joint + way * reach
        upper, fore = unit(knee - joint), unit(hand - knee)
        return {"upper": upper, "fore": fore, "hinge": unit(cross(upper, fore) + 1e-9),
                "angle": between(upper, fore), "short": abs(far - reach)}

    def _wrist(self, s, found, turn):
        """How far the hand bends from the forearm, and how far the forearm turns from 'thumb up'."""
        hand = self.bones.hand[s]
        inward = found["hinge"] * (1 if s == "L" else -1)
        return between(found["fore"], turn @ hand["reach"]), turned_about(found["fore"], inward, turn @ hand["palm"])

    def _grip_centre(self, s, radius, job="shaft"):
        """Where the middle of a shaft lies in the hand at rest."""
        hand = self.bones.hand[s]
        middle = np.mean(hand["roots"], 0)
        if job == "string":
            return middle + hand["reach"] * .33 + hand["palm"] * .22
        return middle - hand["reach"] * .20 + hand["palm"] * (radius + PALM)

    def _hand_target(self, s, job):
        """All ways this hand may lie: (roll, place of the wrist, turn of the hand)."""
        hand, kind = self.bones.hand[s], job["job"]
        if kind in ("shaft", "string", "handle"):
            way, spot, radius = self.held(s, job)
            thumb = 1 if job.get("thumb", "tip") == "tip" else -1
            rest = frame(hand["lies"], hand["palm"])
            centre = self._grip_centre(s, radius, kind) - hand["wrist"]
            start = unit(cross(way, [0, 1, 0] if abs(way[1]) < .9 else [1, 0, 0]))
            ways = []
            for roll in range(0, 360, 5):
                turn = frame(way * thumb, about(way, roll) @ start) @ rest.T
                ways.append((roll, spot - turn @ centre, turn))
            return ways
        if kind == "hip":
            body = self.turn["root"]
            sign = 1 if s == "L" else -1
            place = self.at("root", self._hip_spot(s) + np.array(job.get("shift", [0, 0, 0])) * [sign, 1, 1])
            fingers = body @ unit(np.array(job.get("fingers", [-.45, -.45, .75])) * [sign, 1, 1])
            palm = body @ unit(np.array(job.get("palm", [-1, .1, -.35])) * [sign, 1, 1])
            turn = frame(fingers, palm) @ frame(hand["reach"], hand["palm"]).T
            return [(0, place, turn)]
        if kind == "fist":
            chest = self.turn["spine01"]
            place = self.at("spine01") + np.array(job["at"], float)
            sign = 1 if s == "L" else -1
            fingers = unit(np.array(job["fingers"], float))
            palm = unit(np.array(job["palm"], float))
            return [(0, place, frame(fingers, palm) @ frame(hand["reach"], hand["palm"]).T)]
        raise ValueError(f"a hand without a job: {kind}")

    def held(self, s, job):
        """The line, the point and the thickness this hand closes around."""
        if job["job"] == "shaft":
            shaft = self.shaft
            return shaft["way"], shaft["middle"] + shaft["way"] * job.get("along", 0), shaft["radius"]
        chest = self.at("spine01")
        return unit(job["way"]), chest + np.array(job["at"], float), job.get("radius", .05 if job["job"] == "string" else .16)

    def _hip_spot(self, s):
        """The wrist of a hand on the hip: outside the crest of the hip bone, a little behind the middle."""
        hip = self.bones.head[f"upperleg01.{s}"]
        sign = 1 if s == "L" else -1
        return np.array([sign * (abs(hip[0]) + .95), hip[1] + 1.25, hip[2] - .15])

    # fingers

    def _fingers(self, s, job):
        hand, kind = self.bones.hand[s], job["job"]
        closed = kind in ("shaft", "string", "handle")
        beside = None  # how the finger before this one is bent
        if closed:
            radius = self.held(s, job)[2]
            centre, axis = self._grip_centre(s, radius, kind), hand["lies"]
        for finger in range(2, 6):
            names = [f"finger{finger}-{j}.{s}" for j in (1, 2, 3)]
            points = [self.bones.head[n] for n in names] + [np.array(self.bones.facts["tips"][f"{finger}.{s}"])]
            # the fingers of a hand at rest stand a little apart; a hand that holds something closes them
            apart = turned_about(hand["palm"], hand["reach"], points[1] - points[0])
            together = about(hand["palm"], -apart * (.75 if closed or kind == "fist" else job.get("together", .35)))
            points = [points[0] + together @ (p - points[0]) for p in points]
            hinges = [unit(cross(points[j + 1] - points[j], hand["palm"])) for j in range(3)]
            if closed and not (kind == "string" and finger == 5):
                angles = self._close(points, hinges, centre, axis, radius + FINGER)
            elif kind == "fist":
                angles = 78, 98, 62
            else:
                angles = [c + {2: -6, 3: 0, 4: 3, 5: 2}[finger] for c in job.get("curl", [8, 14, 10])]
            if kind == "hip":
                angles = beside = self._lay(s, points, hinges, beside or angles, job.get("cloth", RESTS) + FINGER)
            for name, hinge, angle in zip(names, hinges, angles):
                self.own[name] = about(together.T @ hinge, angle)
            self.own[names[0]] = together @ self.own[names[0]]
        self._thumb(s, job, closed)
        self._spread()

    def _lay(self, s, points, hinges, wanted, gap):
        """Bends a finger so that it lies on the body: near it, never in it, and much as 'wanted', the finger beside it."""
        middles, radii, names = self.balls()
        wrist = f"wrist.{s}"
        near = np.array([n.startswith(TRUNK) for n in names])
        middles = (middles[near] - self.move[wrist]) @ self.turn[wrist]
        radii = radii[near]
        close = np.linalg.norm(middles - points[0], axis=1) - radii < 1.6
        if not close.any():  # a hand in the air, with nothing to lie on
            return wanted
        middles, radii = middles[close], radii[close]
        tries = np.array([(a, b, c) for a in range(-16, 41, 4) for b in range(4, 45, 5) for c in range(4, 29, 6)])
        turns, ends, ways = np.eye(3)[None], points[0][None], []
        for j in range(3):
            bend = {a: about(hinges[j], a) for a in set(tries[:, j].tolist())}
            turns = turns @ np.array([bend[a] for a in tries[:, j].tolist()])
            ways.append(turns @ (points[j + 1] - points[j]))
        ends = points[0] + np.cumsum(ways, 0)
        spots = np.concatenate([ends - ways, ends - np.array(ways) / 2, ends]).transpose(1, 0, 2)
        away = (np.linalg.norm(spots[:, :, None] - middles, axis=3) - radii).min(2) - gap
        cost = 40 * (np.minimum(away, 0) ** 2).sum(1) + (away[:, 3:] ** 2).sum(1) + 3e-4 * ((tries - np.array(wanted)) ** 2).sum(1)
        return tuple(tries[np.argmin(cost)].tolist())

    @staticmethod
    def _close(points, hinges, centre, axis, gap):
        """Closes the three joints of a finger so that each of its bones lies on the shaft and none goes into it."""
        spot, turns = points[0][None], np.eye(3)[None]
        cost, angles = np.zeros(1), np.zeros((1, 0))
        for j, tries in enumerate((range(0, CURL[0] + 1, 4), range(10, CURL[1] + 1, 5), range(8, CURL[2] + 1, 6))):
            bends = np.array([about(hinges[j], a) for a in tries])
            turns = np.einsum("aij,njk->anik", bends, turns) if j == 0 else np.einsum("nij,ajk->anik", turns, bends)
            turns = turns.reshape(-1, 3, 3)
            way = turns @ (points[j + 1] - points[j])
            spot = np.tile(spot, (len(bends), 1))
            steps = spot[:, None] + np.linspace(.2, 1, 5)[None, :, None] * way[:, None] - centre
            away = np.linalg.norm(steps - (steps @ axis)[..., None] * axis, axis=2)
            off = away.min(1) - gap
            cost = np.tile(cost, len(bends)) + off ** 2 * np.where(off < 0, 12, 1) + (away[:, -1] - gap) ** 2 * .3
            angles = np.concatenate([np.tile(angles, (len(bends), 1)), np.repeat(list(tries), len(spot) // len(bends))[:, None]], 1)
            spot = spot + way
        return angles[np.argmin(cost + (np.diff(angles, axis=1) ** 2).sum(1) * 2e-7)]

    def _thumb(self, s, job, closed):
        """The thumb lies across the closed fingers. Four angles, found by small steps towards the wanted place."""
        hand, kind = self.bones.hand[s], job["job"]
        names = [f"finger1-{j}.{s}" for j in (1, 2, 3)]
        points = [self.bones.head[n] for n in names] + [np.array(self.bones.facts["tips"][f"1.{s}"])]
        ways = [points[j + 1] - points[j] for j in range(3)]
        if kind == "hip":
            goal = points[0] + unit(np.array(job.get("thumb", [-.15, .8, .75])) @ [hand["reach"], hand["across"], hand["palm"]]) * 1.05
        elif closed and kind != "string":
            radius = self.held(s, job)[2]
            goal = self._grip_centre(s, radius) + hand["lies"] * .27 + unit(hand["palm"] + hand["reach"] * .35) * (radius + .16)
        else:
            goal = np.mean(hand["roots"][:2], 0) + hand["palm"] * .42 + hand["reach"] * .18
        bend = unit(cross(ways[1], goal - points[1]))

        def chain(a):
            first = about(hand["across"], a[0]) @ about(hand["reach"], a[1])
            second = first @ about(bend, a[2])
            third = second @ about(bend, a[3])
            end = points[0]
            path = []
            for turn, way in zip((first, second, third), ways):
                end = end + turn @ way
                path.append(end)
            return (first, second, third), path

        def miss(a):
            path = chain(a)[1]
            soft = np.array(a) * [.004, .004, .003, .003]
            over = [max(0, -20 - a[2]) * .02, max(0, a[2] - 60) * .02, max(0, -15 - a[3]) * .02, max(0, a[3] - 70) * .02]
            return np.concatenate([path[2] - goal, soft, over])

        a = np.array([0., 0., 5., 10.])
        for _ in range(60):
            now = miss(a)
            slope = np.stack([(miss(a + step) - now) / .5 for step in np.eye(4) * .5], 1)
            a = a - np.clip(np.linalg.solve(slope.T @ slope + np.eye(4) * 1e-5, slope.T @ now), -8, 8)
        turns = chain(a)[0]
        self.own[names[0]] = turns[0]
        self.own[names[1]] = turns[0].T @ turns[1]
        self.own[names[2]] = turns[1].T @ turns[2]
        self.notes[s]["thumb_misses"] = float(np.linalg.norm(chain(a)[1][2] - goal))

    # legs and eyes

    def _leg(self, s, told):
        """front: the thigh goes forward. out: to the side. turn: the knee looks outward. knee: how far it is bent."""
        sign = 1 if s == "L" else -1
        rest_hip, rest_knee, rest_ankle = (self.bones.head[f"{n}.{s}"] for n in ("upperleg01", "lowerleg01", "foot"))
        down = swing(rest_knee - rest_hip, [0, -1, 0])
        thigh = about([0, 0, 1], sign * told.get("out", 4)) @ about([1, 0, 0], -told.get("front", 0)) \
            @ about([0, 1, 0], sign * told.get("turn", 5)) @ down
        # the shin at rest already leans a little; a straight leg is a straight line
        straight = swing(rest_ankle - rest_knee, rest_knee - rest_hip)
        hinge = down.T @ np.array([1, 0, 0])
        shin = about(hinge, told.get("knee", 3)) @ straight
        whole, carried = self.turn["root"] @ thigh, self.turn[f"pelvis.{s}"]
        only_swing = swing(carried @ (rest_knee - rest_hip), whole @ (rest_knee - rest_hip)) @ carried
        self._set(f"upperleg01.{s}", part(whole @ only_swing.T, .5) @ only_swing)
        self._set(f"upperleg02.{s}", whole)
        self.own[f"lowerleg01.{s}"] = shin
        self.own[f"foot.{s}"] = about([1, 0, 0], told.get("foot", 0))
        self.notes["knee." + s] = float(told.get("knee", 3))
        self._spread()

    def _eyes(self):
        gaze = self.told["gaze"]
        self.gaze = np.asarray(gaze, float) if not isinstance(gaze, str) else None
        self.look = {}
        for s in "LR":
            centre = np.array(self.bones.facts["eyes"][s]["centre"])
            self.look[s] = self.at("head", centre)

    def aim(self, camera_place):
        """Both eyes at the one point: 'us' is the camera itself."""
        goal = self.gaze if self.gaze is not None else np.asarray(camera_place)
        self.goal = goal
        for s in "LR":
            eye = f"eye.{s}"
            ahead = self.turn["head"] @ np.array([0, 0, 1.0])
            self._set(eye, swing(ahead, goal - self.look[s]) @ self.turn["head"])
        return self
