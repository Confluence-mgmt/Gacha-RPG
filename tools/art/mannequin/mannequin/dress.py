"""What is not the body: tight clothes, coat, plate, hair, eyes and the weapon. Simple shapes of our own, all grey.

They are here because a pose is read through them: the wind in hair and cloth, the line of the blade. Lengths in tenths of a metre.
"""
import numpy as np

from .body import BODY_END, EYES
from .turns import about, frame, unit

HEAD_AND_HANDS = ("head", "neck", "wrist", "finger", "metacarpal", "eye", "jaw", "special", "temporalis", "orbicularis",
                  "oculi", "oris", "levator", "risorius", "tongue")


CHEST = .42  # how far around, in tenths of a metre, the cloth over the chest is evened out


class Dress:
    def __init__(self, mesh, hero):
        self.mesh, self.hero = mesh, hero
        points = mesh.points[:BODY_END]
        self.near = _neighbours(mesh.faces, BODY_END)
        share = {}
        for i, name in enumerate(mesh.names):
            share[name.split(".")[0]] = share.get(name.split(".")[0], 0) + mesh.weights[:BODY_END, i]
        self.share = share
        bare = sum(v for k, v in share.items() if k.startswith(HEAD_AND_HANDS))
        self.bare = bare > .5
        arms = sum(v for k, v in share.items() if k.startswith(("upperarm", "lowerarm")))
        smooth = points.copy()
        for _ in range(14):  # cloth lies over the body, it does not show every detail of it
            smooth += (.5 * (_mean(smooth, self.near) - smooth)) * (~self.bare)[:, None]
        feet = sum(v for k, v in share.items() if k.startswith(("foot", "toe")))[:, None]
        for _ in range(300):  # a boot shows no toes
            smooth += .5 * feet * (_mean(smooth, self.near) - smooth)
        self.smooth, self.normal = self._chest(smooth, share)
        x, y, z = points.T
        hip = mesh.bones["root"]["head"][1]
        waist = self.waist = mesh.bones["spine04"]["head"][1] + .35
        # Each piece is where its number is above zero; the edge is cut through the faces, so it is smooth.
        cloth = np.where(self.bare & (share["neck01"] < .3), -1.0, 1.0)
        along = np.where(x > 0, self._along("L"), self._along("R"))
        self.sleeve = np.where(arms > .5, along, 0)  # wrist and hand stay bare
        cloth = np.where(arms > .5, np.minimum(1, (.72 - along) * 4), cloth)
        self.inside = {
            "suit": cloth,
            "belt": np.where((arms < .1) & ~self.bare, .34 - np.abs(y - waist), -1),
            "coat": self._coat(x, y, z, arms),
        }
        for name, inside in self.inside.items():  # hands, face and sleeves meet the cloth in steps of the mesh: even them out
            inside = np.clip(inside, -.5, .5)
            for _ in range(5):
                inside = inside + .5 * (_mean(inside[:, None], self.near)[:, 0] - inside)
            self.inside[name] = inside
        self.inside["scalp"] = self._scalp(x, y, z)

    def _chest(self, smooth, share):
        """Coat and vest span the chest as one soft shape. Evened out by distance and area: the mesh is so dense at the tips
        that evening out from neighbour to neighbour leaves them standing. Then moved out by what that took away."""
        core = share["breast"] > .25
        far = np.min([np.linalg.norm(smooth - p, axis=1) for p in smooth[core][::5]], 0)
        soft = np.clip(1 - far / 1.1, 0, 1) * ~self.bare
        soft = (soft * soft * (3 - 2 * soft))[:, None]
        area = np.zeros(BODY_END)
        for f in self.mesh.faces:
            area[f] += np.linalg.norm(np.cross(smooth[f[2]] - smooth[f[0]], smooth[f[-1]] - smooth[f[1]])) / 8
        mine = np.flatnonzero(soft[:, 0] > 0)
        normal, flat = _normals(smooth, self.mesh.faces), smooth.copy()
        around = np.flatnonzero((np.min([np.linalg.norm(smooth - p, axis=1) for p in smooth[mine][::20]], 0) < 1.2) & ~self.bare & (normal[:, 2] > -.3))
        away = np.linalg.norm(smooth[mine][:, None] - smooth[around][None], axis=2)
        pull = np.exp(-.5 * (away / CHEST) ** 2) * area[around]
        pull /= pull.sum(1, keepdims=True)
        out = pull @ normal[around]  # the way out of the cloth, not of each fold under it: points move only along it
        out /= np.linalg.norm(out, axis=1, keepdims=True)
        for _ in range(3):
            flat[mine] += soft[mine] * out * ((pull @ flat[around] - flat[mine]) * out).sum(1, keepdims=True)
        lost = ((smooth - flat)[mine] * out).sum(1)[core[mine]].mean()
        flat[mine] += soft[mine] * out * lost
        normal[mine] += soft[mine] * (out - normal[mine])
        return flat, normal / np.linalg.norm(normal, axis=1, keepdims=True)

    def _along(self, s):
        """How far along her forearm every point lies: 0 the elbow, 1 the wrist."""
        a, b = self.mesh.bones[f"lowerarm01.{s}"]["head"], self.mesh.bones[f"wrist.{s}"]["head"]
        return (self.mesh.points[:BODY_END] - a) @ (b - a) / ((b - a) @ (b - a))

    def _coat(self, x, y, z, arms):
        top = self.mesh.bones["neck01"]["head"][1]
        opening = np.interp(y, [self.waist, top], [.95, .40])
        torso = np.where(self.normal[:, 2] > -.1, np.abs(x) - opening, 1)
        torso = np.minimum(torso, np.minimum(y - self.waist + .1, top + .15 - y))
        sleeve = np.where(x > 0, .86 - self._along("L"), .86 - self._along("R")) * 2
        hand = self.bare & (np.abs(x) > 2)
        return np.where(hand, -.3, np.where(arms > .5, np.minimum(sleeve, 1), np.where(self.bare, -.3, torso)))

    def _scalp(self, x, y, z):
        eye = self.mesh.bones["eye.L"]["head"]
        line = np.interp(z - eye[2], [-1.6, -1.05, -.55, -.1], [-.75, -.55, .30, .62])
        head = self.share["head"] + sum(v for k, v in self.share.items() if k.startswith(("temporalis", "oculi")))
        return np.where(head > .4, y - eye[1] - line, -1)

    def _hairline(self, step=.045):
        """Points along the line where the hair begins on brow and temples, evenly spaced, and the way out of the skin there."""
        inside, points = self.inside["scalp"], self.mesh.points[:BODY_END]
        eye = self.mesh.bones["eye.L"]["head"]
        found = []
        for a, b in {(min(p), max(p)) for f in self.mesh.faces for p in zip(f, f[1:] + f[:1]) if (inside[p[0]] > 0) != (inside[p[1]] > 0)}:
            t = inside[a] / (inside[a] - inside[b])
            spot = points[a] * (1 - t) + points[b] * t
            if spot[2] > eye[2] - 1.0 and spot[1] > eye[1] - .2:
                found.append((*spot, *(self.normal[a] * (1 - t) + self.normal[b] * t)))
        found = np.array(sorted(found))  # from her right temple over the brow to her left one
        order = found[np.argsort(np.arctan2(found[:, 0], found[:, 1] - eye[1] + .6))]
        way = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(order[:, :3], axis=0), axis=1))])
        even = np.arange(0, way[-1], step)
        out = np.stack([np.interp(even, way, order[:, k]) for k in range(6)], 1)
        return out[:, :3], out[:, 3:]

    def _to_the_edge(self, name, edge, away):
        """Cloth lies on what is under it where it ends. Without this a black slit shows there."""
        return np.interp(self.inside[name], [0, .35], [edge, away])

    def shell(self, name, away, posed, grey, flare=None, **more):
        """A piece of cloth that lies on the body and follows it."""
        inside = self.inside[name]
        base = self.smooth if name != "scalp" else self.mesh.points[:BODY_END]
        points = base + self.normal * (away if flare is None else away + flare)[..., None]
        kept, faces, index = [], [], {}

        def corner(a, b=None):
            key = (a, a) if b is None else (min(a, b), max(a, b))
            if key not in index:
                a, b = key
                t = 0 if a == b else inside[a] / (inside[a] - inside[b])
                index[key] = len(kept)
                kept.append((a, b, t))
            return index[key]

        for face in self.mesh.faces:
            new = []
            for i, a in enumerate(face):
                b = face[(i + 1) % len(face)]
                if inside[a] > 0:
                    new.append(corner(a))
                if (inside[a] > 0) != (inside[b] > 0):
                    new.append(corner(a, b))
            if len(new) > 2:
                faces.append(new)
        a, b, t = (np.array(v) for v in zip(*kept))
        t = t[:, None]
        weights = self.mesh.weights[a] * (1 - t) + self.mesh.weights[b] * t
        return {"name": name, "points": posed(points[a] * (1 - t) + points[b] * t, weights), "faces": faces, "grey": grey, "finer": 1, **more}

    def parts(self, pose, posed):
        told, looks = pose.told, self.hero["dress"]
        mesh = self.mesh
        neck = self.share["neck01"] + self.share["neck02"] + self.share["neck03"] > .02  # goes on under the collar of the vest, so that no gap shows
        skin = [f for f in mesh.faces if self.bare[f].any() or self.sleeve[f].max() > .55 or neck[f].all()]
        everything = posed(mesh.points, mesh.weights)
        out = [{"name": "skin", "points": everything[:BODY_END], "faces": skin, "grey": .58, "finer": 2, "shine": .2},
               self.shell("suit", self._to_the_edge("suit", .008, .03), posed, .34),
               self.shell("belt", np.array(.14), posed, .12, thick=.06)]
        out += self._face(pose, everything)
        if looks.get("coat"):
            out += self._long_coat(pose, posed, told.get("coat", {}))
        if looks.get("plate"):
            out += self._plate(pose, looks["plate"])
        out += self._hair(pose, posed, {**looks["hair"], **told.get("hair", {})})
        if pose.shaft:
            struck = told["weapon"].get("strikes")
            sword = {**looks["weapon"], **told["weapon"].get("looks", {})}
            out += weapon(pose, sword, struck.get("deep", .9) if struck else 0)
            if struck:
                out.append(broken_ground(pose.shaft["middle"] + pose.shaft["way"] * (sword["grip"][1] + .5 + sword["blade"][2]), **struck))
        return out

    # the face

    def _face(self, pose, everything):
        out = []
        mesh = self.mesh
        for s, (lo, hi) in EYES.items():
            faces = [[i - lo for i in f] for f in mesh.all_faces if lo <= min(f) and max(f) < hi]
            out.append({"name": "eyeball", "points": everything[lo:hi], "faces": faces, "grey": .93, "finer": 1, "flat": .25})
            centre, radius = pose.look[s], pose.bones.facts["eyes"][s]["radius"]
            look = unit(pose.goal - centre)
            over = unit(np.cross(look, pose.turn["head"] @ np.array([1.0, 0, 0])))
            aside = np.cross(over, look)
            for size, grey, lift in ((.112, .02, 1.008), (.098, .24, 1.016), (.048, .005, 1.03)):
                out.append(_cap(centre, look, over, aside, radius * lift, size, grey))
            glint = unit(look + over * .28 - pose.turn["head"] @ np.array([.22, 0, 0]))
            out.append(_cap(centre, glint, over, aside, radius * 1.05, .026, 1.0))
        for lo, hi, s in ((14742, 14867, "L"), (14867, 14992, "R")):
            level = mesh.bones["eye." + s]["head"][1] + .02
            faces = [[i - lo for i in f] for f in mesh.all_faces
                     if lo <= min(f) and max(f) < hi and mesh.points[f, 1].mean() > level]
            out.append({"name": "lashes", "points": everything[lo:hi], "faces": faces, "grey": .02, "thick": .018})
        lo, hi = 15060, 15128  # the upper teeth, seen only in an open mouth
        out.append({"name": "teeth", "points": everything[lo:hi], "faces": [[i - lo for i in f] for f in mesh.all_faces if lo <= min(f) and max(f) < hi],
                    "grey": .85, "finer": 1, "flat": .1})
        out += [self._brow(pose, s, everything) for s in "LR"]
        return out

    def _brow(self, pose, s, everything):
        """A thin dark band on the skin above the eye. 'brows' of the pose: lift of the inner and of the outer end."""
        sign = 1 if s == "L" else -1
        inner, outer = pose.told.get("brows", {}).get(s, [-.02, .06])
        eye = self.mesh.bones["eye." + s]["head"]
        front = np.flatnonzero((self.mesh.points[:BODY_END, 2] > eye[2] - .25) & self.bare)
        flat = self.mesh.points[front]
        top, bottom = [], []
        for t in np.linspace(0, 1, 9):
            x = sign * (.13 + .47 * t)
            y = eye[1] + .235 + (inner * (1 - t) + outer * t) + .05 * np.sin(np.pi * t)
            half = .035 * (1 - t) ** .5 + .006
            for row, dy in ((top, half), (bottom, -half)):
                near = np.argsort((flat[:, 0] - x) ** 2 + (flat[:, 1] - y - dy) ** 2 + 0 * flat[:, 2])[:6]
                away = 1 / (((flat[near, :2] - [x, y + dy]) ** 2).sum(1) + 1e-4)
                z = (flat[near, 2] * away).sum() / away.sum()
                row.append([x, y + dy, z + .055])
        points = np.array(top + bottom)
        points = points @ pose.turn["head"].T + pose.move["head"]
        return {"name": "brow", "points": points, "faces": [[i, i + 1, i + 10, i + 9] for i in range(8)], "grey": .05,
                "thick": .03, "finer": 2}

    # the coat

    def _long_coat(self, pose, posed, told):
        arms = np.zeros(BODY_END)
        for s in "LR":
            along = self._along(s)
            mine = (self.share["lowerarm01"] + self.share["lowerarm02"] > .5) & (np.sign(self.mesh.points[:BODY_END, 0]) == (1 if s == "L" else -1))
            arms[mine] = np.clip(along[mine] - .35, 0, 1) * .36
        out = [self.shell("coat", self._to_the_edge("coat", .056, .10), posed, .62, flare=arms, thick=.05, rough=.8)]
        out.append(self._skirt(pose, told))
        out.append(self._collar(pose))
        return out

    def _collar(self, pose):
        """Stands up around the neck, open in front."""
        base = self.mesh.bones["neck01"]["head"]
        points, across, high = [], 25, 5
        for j in range(high):
            t = j / (high - 1)
            for i in range(across):
                a = np.radians(38 + 284 * i / (across - 1))
                open_front = 1 - np.exp(-((min(i, across - 1 - i)) / 3.0))
                wide = .74 + .36 * t + .10 * (1 - open_front)
                points.append(base + [np.sin(a) * wide, .02 + (.95 - .30 * (1 - open_front)) * t - .28 * np.cos(a) * (1 - t),
                                      np.cos(a) * wide * .92 + .08])
        points = np.array(points)
        turn = pose.turn["spine01"]
        faces = [[j * across + i, j * across + i + 1, (j + 1) * across + i + 1, (j + 1) * across + i]
                 for j in range(high - 1) for i in range(across - 1)]
        return {"name": "collar", "points": points @ turn.T + pose.move["spine01"], "faces": faces, "grey": .62, "thick": .06,
                "finer": 1, "rough": .8}

    def _skirt(self, pose, told):
        """From the waist, open in front. The wind of the pose is told for three places: her right edge, the back, her left edge."""
        columns, rows, length = 121, 30, told.get("length", 8.5)
        winds = {k: [np.array(v, float) for v in told.get(k, d)] for k, d in {
            "right": [[-.25, -1, .1], [-.12, -1, .05]], "back": [[0, -1, -.3], [0, -1, -.15]], "left": [[.25, -1, .1], [.12, -1, .05]]}.items()}
        fold, tail = told.get("folds", .22), told.get("tail", .0)
        turn, move = pose.turn["spine05"], pose.move["spine05"]
        ring = np.array([0, self.waist - .15, .08])
        balls = self._round(pose)
        grid = np.zeros((rows, columns, 3))
        for i in range(columns):
            u = i / (columns - 1)
            a = np.radians(-48 - 264 * u)
            spot = turn @ (ring + np.array([np.sin(a) * 1.10, 0, np.cos(a) * .92])) + move
            outward = turn @ np.array([np.sin(a), 0, np.cos(a)])
            aside = turn @ np.array([np.cos(a), 0, -np.sin(a)])
            w = np.array([np.clip(1 - 2 * u, 0, 1), 1 - abs(2 * u - 1), np.clip(2 * u - 1, 0, 1)])
            first, last = (sum(w[k] * winds[n][e] for k, n in enumerate(("right", "back", "left"))) for e in (0, 1))
            long = length * (1 + tail * (abs(2 * u - 1) ** 2 - .4) + .05 * np.sin(u * 19))
            if told.get("tongues"):  # the hem of the final form ends in flames
                many, deep = told["tongues"]
                long *= 1 - deep * (.5 - .5 * np.cos(2 * np.pi * many * u)) ** .7 * (.75 + .25 * np.sin(u * 23))
            for j in range(rows):
                t = j / (rows - 1)
                wave = np.sin(u * 2 * np.pi * told.get("waves", 5.5) + 1.3 * np.sin(t * 3 + u * 5) + t * told.get("twist", 1.0))
                grid[j, i] = _outside(spot + outward * (fold * wave * t ** .7) + aside * fold * .4 * wave * t, balls)
                way = unit(first * (1 - t) + last * t) + outward * .25 * (1 - t) ** 2
                spot = spot + unit(way) * long / (rows - 1)
        faces = [[j * columns + i, j * columns + i + 1, (j + 1) * columns + i + 1, (j + 1) * columns + i]
                 for j in range(rows - 1) for i in range(columns - 1)]
        return {"name": "skirt", "points": grid.reshape(-1, 3), "faces": faces, "grey": .62, "thick": .05, "finer": 1, "rough": .8}

    @staticmethod
    def _round(pose):
        """Hips and thighs as balls, so that cloth never runs through them."""
        thick = pose.bones.facts["thick"]["thigh"]
        balls = [(pose.at("root", pose.bones.head["root"] + [0, .1, .05]), 1.02)]
        for s in "LR":
            a, b = pose.at(f"upperleg01.{s}"), pose.at(f"lowerleg01.{s}")
            balls += [(a + (b - a) * t, float(np.interp(t, [0, .5, 1], thick)) + .12) for t in np.linspace(.0, 1, 9)]
        return balls

    # the plate on one shoulder

    @staticmethod
    def _plate(pose, side):
        out = []
        sign = 1 if side == "L" else -1
        joint = pose.at(f"upperarm01.{side}")
        arm = unit(pose.at(f"lowerarm01.{side}") - joint)
        outward = unit(pose.turn["spine01"] @ np.array([sign * 1.0, .75, .15]))
        outward = unit(outward - arm * (outward @ arm) * .8)
        turn = frame(outward, arm)
        for step, (size, slide) in enumerate(((.92, -.10), (.80, .42), (.70, .85))):
            points, n = [], 17
            for j in range(9):
                for i in range(n):
                    a, b = np.radians(-88 + 176 * i / (n - 1)), np.radians(-62 + 118 * j / 8)
                    points.append([np.cos(a) * np.cos(b) * size * .80, np.sin(b) * size * .86 + slide, np.sin(a) * np.cos(b) * size])
            points = np.array(points) @ turn.T + joint - outward * .06
            faces = [[j * n + i, j * n + i + 1, (j + 1) * n + i + 1, (j + 1) * n + i] for j in range(8) for i in range(n - 1)]
            out.append({"name": f"plate {step}", "points": points, "faces": faces, "grey": .13, "thick": .07, "finer": 1, "shine": .8,
                        "rough": .3})
        return out

    # hair

    def _hair(self, pose, posed, told):
        """Locks that grow from the head and follow the wind of the pose. Always the same for the same numbers."""
        mesh = self.mesh
        turn, move = pose.turn["head"], pose.move["head"]
        roots = np.flatnonzero(self.inside["scalp"] > 0)
        spots, outs = mesh.points[roots], self.normal[roots]
        edge, edge_out = self._hairline()
        chance = np.random.default_rng(told.get("seed", 7))
        eye = mesh.bones["eye.L"]["head"]
        middle = np.array([0, eye[1] + .22, spots[:, 2].mean()])
        # evenly over the head: always the point that is farthest from those taken
        taken = [int(np.argmax(spots[:, 1]))]
        far = np.linalg.norm(spots - spots[taken[0]], axis=1)
        for _ in range(told.get("locks", 170) - 1):
            taken.append(int(np.argmax(far)))
            far = np.minimum(far, np.linalg.norm(spots - spots[taken[-1]], axis=1))
        winds = [np.array(told["wind"][0], float), np.array(told["wind"][1], float)]
        head = [(turn @ np.array([0, eye[1] + .28, eye[2] - 1.0]) + move, 1.06), (turn @ np.array([0, eye[1] + .1, eye[2] - .62]) + move, .86)]
        neck = [(pose.at("neck02"), .52), (pose.at("neck01"), .62)] + [(pose.at(f"upperarm01.{s}") + [0, .05, 0], .62) for s in "LR"] \
            + [(pose.at(f"clavicle.{s}") * .4 + pose.at(f"upperarm01.{s}") * .6, .55) for s in "LR"]
        parting = told.get("parting", .28)
        out_points, out_faces, count = [], [], 0
        steps, around = 18, 6
        lines, skull, away = [], spots @ turn.T + move, outs @ turn.T
        thin = told.get("edge", .42)  # fine strands cover the line where the hair begins
        for spot, out, share in [(spots[k], outs[k], 1) for k in taken] + [(p, n, thin) for p, n in zip(edge, edge_out)]:
            fore = np.clip((spot[2] - (eye[2] - .75)) / .7, 0, 1)
            side = np.sign(spot[0] - parting) or 1
            # combed: from the parting to the sides and back
            comb = turn @ unit(np.array([side * (.9 + .3 * fore), .35 * fore + .1, -.55 - .2 * fore]))
            if share < 1:  # straight back over the head, only leaning to its side of the parting
                comb = turn @ unit(np.array([np.clip((spot[0] - parting) * 1.1, -.9, .9), .45, -.75]))
            lift = turn @ out
            long = told["length"] * chance.uniform(.72, 1.12) * (1 - .22 * fore)
            thick = told["lock"] * chance.uniform(.7, 1.25) * share
            long *= 1 if share == 1 else chance.uniform(.35, .75)
            phase, turns = chance.uniform(0, 6.28), told.get("curls", 2.2) * chance.uniform(.8, 1.2)
            sway = unit(chance.normal(size=3))
            wild = told.get("wild", .25)
            place = turn @ (spot - out * (.05 if share == 1 else 0)) + move
            line = []
            for j in range(steps):
                t = j / (steps - 1)
                wind = winds[0] * (1 - t) + winds[1] * t
                spread = told.get("spread", .5) * (turn @ np.array([side * 1.0, 0, -.35])) * (1 - .55 * t)
                way = lift * told.get("lift", .9) * (1 - t) ** 3 + comb * 1.1 * (1 - t) ** 2 + unit(wind) * min(1, t * 2.2 + .1) * 1.25 \
                    + spread * min(1, t * 2) + sway * wild * t
                a = phase + turns * 6.28 * t
                across = unit(np.cross(way, [.2, .3, 1]))
                other = unit(np.cross(way, across))
                line.append(place + (across * np.cos(a) + other * np.sin(a) * .6) * told.get("wave", .13) * min(1, t * 2.5))
                place = _outside(place + unit(way) * long / (steps - 1), head, .04)
                place = _outside(place, neck, .03)
                if share < 1:  # these lie on the skull itself
                    near = np.argmin(((skull - place) ** 2).sum(1))
                    place = place + away[near] * max(0, .07 - (place - skull[near]) @ away[near])
            lines.append((np.array(line), thick))
        # Hair falls in tongues: the ends of neighbouring locks run together. The first locks taken lie farthest apart and lead.
        lead = [line for line, _ in lines[:told.get("tongues", 24)]]
        run = told.get("together", .8) * np.linspace(0, 1, steps)[:, None] ** 1.6
        centre = head[0][0]
        for k, (line, thick) in enumerate(lines):
            if k >= len(lead):
                nearest = min(lead, key=lambda other: np.linalg.norm(other[0] - line[0]) + .35 * np.linalg.norm(other[-1] - line[-1]))
                line = line + (nearest - line) * run
            for j in range(steps):
                t = j / (steps - 1)
                way = unit(line[min(j + 1, steps - 1)] - line[max(j - 1, 0)])
                flat = unit(np.cross(way, line[j] - centre + 1e-6))
                up = np.cross(flat, way)
                size = thick * (.40 + .60 * np.sin(np.pi * min(1, t * 1.6 + .12))) * (1 - t ** 3) ** .8 * min(1, .08 + j * .5) + .004  # a root is a point, not a cut tube
                for i in range(around):
                    a = 6.2832 * i / around
                    out_points.append(line[j] + flat * np.cos(a) * size + up * np.sin(a) * size * .42)
            for j in range(steps - 1):
                for i in range(around):
                    p, q = count + j * around, count + (j + 1) * around
                    out_faces.append([p + i, p + (i + 1) % around, q + (i + 1) % around, q + i])
            count += steps * around
        cap = self.shell("scalp", np.array(.03), posed, .17, shine=.5, rough=.45)
        return [cap, {"name": "hair", "points": np.array(out_points), "faces": out_faces, "grey": .17, "finer": 1, "shine": .5, "rough": .45}]


def weapon(pose, looks, buried=0):
    """A great sword along the shaft: grip, guard, blade, pommel. It is one straight line because it is built on one."""
    shaft = pose.shaft
    back, front = looks["grip"]
    place = lambda p: np.asarray(p, float) @ shaft["turn"].T + shaft["middle"]  # noqa: E731
    ring = lambda x, r, n=16: [[x, np.cos(a) * r, np.sin(a) * r] for a in np.linspace(0, 2 * np.pi, n, endpoint=False)]  # noqa: E731
    out = []

    def turned(name, steps, grey, **more):
        points = np.array([p for x, r in steps for p in ring(x, r)])
        n = 16
        faces = [[j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i] for j in range(len(steps) - 1) for i in range(n)]
        faces += [list(range(n))[::-1], list(range((len(steps) - 1) * n, len(steps) * n))]
        out.append({"name": name, "points": place(points), "faces": faces, "grey": grey, **more})

    r = shaft["radius"]
    turned("grip", [(-back, r), (front, r)], .07)
    turned("pommel", [(-back - .62, .10), (-back - .50, .27), (-back - .28, .33), (-back - .10, .22), (-back + .02, .24)], .42, shine=.7, rough=.3)
    turned("neck of the guard", [(front - .05, .24), (front + .1, .32), (front + .3, .30)], .42, shine=.7, rough=.3)
    wide, thick, long = looks["blade"]
    # the guard: a bar that swells at both ends
    points, sections = [], [(-1.42, .30), (-1.25, .42), (-1.0, .22), (-.5, .22), (0, .46), (.5, .22), (1.0, .22), (1.25, .42), (1.42, .30)]
    for z, h in sections:
        lean = .22 * (z / 1.42) ** 2
        points += [[front + .35 - h / 2 + lean, .13 + h * .16, z], [front + .35 + h / 2 + lean, .13 + h * .16, z],
                   [front + .35 + h / 2 + lean, -.13 - h * .16, z], [front + .35 - h / 2 + lean, -.13 - h * .16, z]]
    faces = [[j * 4 + i, j * 4 + (i + 1) % 4, j * 4 + 4 + (i + 1) % 4, j * 4 + 4 + i] for j in range(len(sections) - 1) for i in range(4)]
    out.append({"name": "guard", "points": place(points), "faces": faces + [[3, 2, 1, 0], [-4 + len(points), -3 + len(points), -2 + len(points), -1 + len(points)]],
                "grey": .42, "shine": .7, "rough": .3, "smooth": False})
    start, w = front + .5, wide / 2
    edge = [(start, .80), (start + .5, .92), (start + long * .8, 1.0), (start + long * .92, .72), (start + long, .02)]
    if buried:  # what is in the ground is not drawn
        x = start + long - buried
        edge = [e for e in edge if e[0] < x] + [(x, float(np.interp(x, *zip(*edge))))]
    points, n = [], 6
    for x, share in edge:
        a, b = w * share, thick / 2 * min(1, share * 1.3)
        points += [[x, 0, a], [x, b, a * .55], [x, b, -a * .55], [x, 0, -a], [x, -b, -a * .55], [x, -b, a * .55]]
    faces = [[j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i] for j in range(len(edge) - 1) for i in range(n)]
    out.append({"name": "blade", "points": place(points), "faces": faces + [list(range(n))[::-1]], "grey": looks.get("grey", .50), "smooth": False,
                "flat": looks.get("light", 0), "rough": .7})
    for share in looks.get("bands", []):
        x, a, b = start + long * share, w * 1.06, thick / 2 * 1.25
        points = [p for dx in (-.2, .2) for p in ([x + dx, 0, a], [x + dx, b, a * .55], [x + dx, b, -a * .55], [x + dx, 0, -a], [x + dx, -b, -a * .55], [x + dx, -b, a * .55])]
        out.append({"name": "band", "points": place(points), "faces": [[i, (i + 1) % n, n + (i + 1) % n, n + i] for i in range(n)], "grey": .42,
                    "thick": .06, "smooth": False, "shine": .7, "rough": .3})
    return out


def broken_ground(tip, deep=.9, stones=34, wind=(0, 0, 0), seed=3):
    """Splinters of stone that stand up where the blade went in and fly off with the wind. The tip lies 'deep' under the ground."""
    chance = np.random.default_rng(seed)
    points, faces = [], []
    for i in range(stones):
        a, far = chance.uniform(0, 2 * np.pi), chance.uniform(.7, 3.2)
        out = np.array([np.cos(a), 0, np.sin(a) * .6])
        flies = i % 3 == 0
        spot = tip + out * far + [0, deep, 0] + (np.array(wind, float) * far * .5 + [0, chance.uniform(.4, 2.2), 0] if flies else 0)
        long, wide = (chance.uniform(.15, .4), chance.uniform(.08, .2)) if flies else (chance.uniform(.4, 1.3) * (1.35 - far / 4), chance.uniform(.2, .45))
        up = unit(chance.normal(size=3)) if flies else unit(out * .8 + [0, 1, 0] + chance.normal(size=3) * .15)
        side = unit(np.cross(up, chance.normal(size=3)))
        other = np.cross(up, side)
        n = len(points)
        points += [spot + side * wide, spot + other * wide * .7, spot - side * wide, spot - other * wide * .7, spot + up * long + side * wide * .3, spot - up * long * .3]
        faces += [[n + j, n + (j + 1) % 4, n + 4] for j in range(4)] + [[n + (j + 1) % 4, n + j, n + 5] for j in range(4)]
    return {"name": "stones", "points": np.array(points), "faces": faces, "grey": .30, "smooth": False, "rough": .9}


def _cap(centre, look, over, aside, radius, size, grey):
    """A round spot that lies on the ball of the eye."""
    points, faces, n = [centre + look * radius], [], 24
    for ring in (1, 2, 3):
        a = size / radius * ring / 3
        points += [centre + radius * (look * np.cos(a) + np.sin(a) * (np.cos(b) * aside + np.sin(b) * over)) for b in np.linspace(0, 2 * np.pi, n, endpoint=False)]
    faces += [[0, 1 + i, 1 + (i + 1) % n] for i in range(n)]
    faces += [[1 + r * n + i, 1 + (r + 1) * n + i, 1 + (r + 1) * n + (i + 1) % n, 1 + r * n + (i + 1) % n] for r in (0, 1) for i in range(n)]
    return {"name": "iris", "points": np.array(points), "faces": faces, "grey": grey, "flat": .5 if grey > .5 else .1, "shine": 0}


def _outside(spot, balls, gap=0):
    for centre, radius in balls:
        way = spot - centre
        far = np.linalg.norm(way)
        if far < radius + gap:
            spot = centre + way / max(far, 1e-6) * (radius + gap)
    return spot


def _neighbours(faces, count):
    pairs = {(f[i], f[(i + 1) % len(f)]) for f in faces for i in range(len(f))}
    pairs |= {(b, a) for a, b in pairs}
    a, b = np.array(sorted(pairs)).T
    return a, b, np.maximum(np.bincount(a, minlength=count), 1)


def _mean(points, near):
    a, b, many = near
    return np.stack([np.bincount(a, points[b, k], len(points)) for k in range(points.shape[1])], 1) / many[:, None]


def _normals(points, faces):
    out = np.zeros_like(points)
    quads = np.array([f if len(f) == 4 else [*f, f[-1]] for f in faces])
    n = np.cross(points[quads[:, 2]] - points[quads[:, 0]], points[quads[:, 3]] - points[quads[:, 1]])
    for i in range(4):
        np.add.at(out, quads[:, i], n)
    return out / np.maximum(np.linalg.norm(out, axis=1, keepdims=True), 1e-9)
