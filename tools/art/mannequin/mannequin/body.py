"""The body: MakeHuman's CC0 mesh, shaped by a small text file, and its skeleton. No code of an add-on is run, only data is read.

Axes as in the mesh: x to her left, y up, z to the front. One unit is a tenth of a metre.
"""
import gzip
import json
import sys

import numpy as np

BODY_END = 13380  # after it come helper shapes: eyes, lashes, clothes to wrap, cubes that mark joints
EYES = {"L": (14598, 14670), "R": (14670, 14742)}
DATA = "src/mpfb/data/"
DROPPED = ("toe", "tongue", "oris", "levator", "risorius")  # small bones that no pose turns
SEGMENTS = {  # part: bones whose skin gives its thickness
    "upperarm": ("upperarm01", "upperarm02"), "forearm": ("lowerarm01", "lowerarm02"),
    "thigh": ("upperleg01", "upperleg02"), "shin": ("lowerleg01", "lowerleg02"),
}


class Mesh:
    def __init__(self, folder, shape, look=None):
        points, faces, groups, group = [], [], {}, None
        for line in (folder / DATA / "3dobjs/base.obj").read_text().splitlines():
            if line.startswith("v "):
                points.append([float(n) for n in line.split()[1:4]])
            elif line.startswith("g "):
                group = line.split()[1]
            elif line.startswith("f "):
                face = [int(n.split("/")[0]) - 1 for n in line.split()[1:]]
                faces.append(face)
                groups.setdefault(group, set()).update(face)
        self.points = np.array(points)
        self.base = self.points.copy()
        for name, amount in {**shape["targets"], **{"expression/units/caucasian/" + k: v for k, v in (look or {}).items()}}.items():
            with gzip.open(folder / DATA / "targets" / f"{name}.target.gz", "rt") as lines:
                for line in lines:
                    if line.strip() and not line.startswith("#"):
                        index, *move = line.split()
                        self.points[int(index)] += amount * np.array([float(n) for n in move])
        for lo, hi in EYES.values():  # larger eyes than a real face has, lids and all
            centre = self.points[lo:hi].mean(0)
            away = np.linalg.norm(self.points - centre, axis=1)
            self.points += (self.points - centre) * (shape.get("larger_eyes", 0) * np.exp(-(away / .42) ** 4))[:, None]
        self.faces = [f for f in faces if max(f) < BODY_END]
        self.all_faces = faces
        rig = json.loads((folder / DATA / "rigs/standard/rig.default.json").read_text())
        rig = rig.get("bones", rig)
        self.bones = {}
        todo = [n for n, b in rig.items()]
        while todo:  # parents first
            for name in list(todo):
                parent = rig[name]["parent"]
                if not parent or parent in self.bones:
                    self.bones[name] = {"parent": parent, "head": self._place(rig[name]["head"], groups),
                                        "tail": self._place(rig[name]["tail"], groups)}
                    todo.remove(name)
        weights = json.loads((folder / DATA / "rigs/standard/weights.default.json").read_text())["weights"]
        self.names = list(self.bones)
        self.weights = np.zeros((len(self.points), len(self.names)))
        for name, pairs in weights.items():
            if name in self.bones and pairs:
                index, value = zip(*pairs)
                self.weights[list(index), self.names.index(name)] = value
        total = self.weights.sum(1, keepdims=True)
        self.weights /= np.where(total == 0, 1, total)

    def _place(self, how, groups):
        if how["strategy"] == "CUBE":
            index = sorted(groups[how["cube_name"]])
        elif how["strategy"] == "VERTEX":
            index = [how["vertex_index"]]
        else:
            index = how["vertex_indices"]
        return self.points[index].mean(0)

    def balls(self, close=.05, reach=1.5):
        """The body filled with balls: for the checks, which have no mesh. Each touches the skin at one point and meets it again
        on the other side. Taken until no point of the skin lies more than 'close' outside of them."""
        body = self.points[:BODY_END]
        fingers = sum(self.weights[:BODY_END, i] for i, n in enumerate(self.names) if n.startswith(("finger", "metacarpal", "toe", "eye", "tongue")))
        normal = np.zeros_like(body)
        for f in self.faces:
            n = np.cross(body[f[2]] - body[f[0]], body[f[-1]] - body[f[1]])
            normal[f] += n
        size = np.linalg.norm(normal, axis=1)
        mine = np.flatnonzero((fingers < .5) & (size > 0))
        normal[mine] /= size[mine, None]
        starts = mine[::3]
        spots, other = [], []
        for i in starts:
            p, n, radius, touch = body[i], normal[i], reach, i
            for _ in range(12):
                centre = p - n * radius
                far = np.linalg.norm(body[mine] - centre, axis=1)
                q = mine[np.argmin(far)]
                if far.min() > radius - 1e-3:
                    break
                way = p - body[q]
                radius, touch = min(radius, way @ way / max(2 * (n @ way), 1e-6)), q
            spots.append((*(p - n * radius), radius))
            other.append((i, touch))
        spots = np.array(spots)
        away = np.stack([np.linalg.norm(body[mine] - s[:3], axis=1) - s[3] for s in spots])
        left, taken = np.full(len(mine), 9.0), []
        while left.max() > close and len(taken) < 700:
            gain = np.maximum(0, np.minimum(left, 1)[None] - np.maximum(away, 0)).sum(1) if len(taken) < 40 else \
                ((away <= close) & (left > close)[None]).sum(1)
            if gain.max() < 1e-6 or (len(taken) >= 40 and gain.max() == 0):
                break
            best = int(np.argmax(gain))
            taken.append(best)
            left = np.minimum(left, np.maximum(away[best], 0))
        out = []
        kept = [n for n in self.names if not n.startswith(DROPPED)]
        for k in taken:
            weights = self.weights[other[k][0]] + self.weights[other[k][1]]
            share = {}
            for j in np.argsort(-weights)[:4]:
                name = self.names[j]
                while name not in kept:
                    name = self.bones[name]["parent"]
                if weights[j] > .1:
                    share[name] = share.get(name, 0) + weights[j]
            whole = sum(share.values())
            out.append([*(round(float(v), 3) for v in spots[k]), {n: round(float(v / whole), 2) for n, v in share.items()}])
        print("balls", len(out), "farthest skin", round(float(left.max()), 3), "mean", round(float(left.mean()), 4), file=sys.stderr)
        return out

    def skeleton(self, balls=None):
        """All that posing and the checks need, small enough for the repo."""
        keep = {n: {"parent": b["parent"], "head": b["head"].round(4).tolist(), "tail": b["tail"].round(4).tolist()}
                for n, b in self.bones.items() if not n.startswith(DROPPED)}
        for name in keep:
            assert not keep[name]["parent"] or keep[name]["parent"] in keep, name
        body = self.points[:BODY_END]
        thick = {}
        for part, bones in SEGMENTS.items():
            a, b = self.bones[bones[0] + ".L"]["head"], self.bones[bones[1] + ".L"]["tail"]
            mine = self.weights[:BODY_END, [self.names.index(n + ".L") for n in bones]].sum(1) > .9
            axis = (b - a) / np.linalg.norm(b - a)
            along = (body[mine] - a) @ axis / np.linalg.norm(b - a)
            away = np.linalg.norm((body[mine] - a) - np.outer((body[mine] - a) @ axis, axis), axis=1)
            thick[part] = [round(float(away[(along > lo) & (along < lo + .3)].mean()), 4) for lo in (.1, .4, .7)]
        eyes = {}
        for side, (lo, hi) in EYES.items():
            ball = self.points[lo:hi]
            centre = self.bones["eye." + side]["head"]
            eyes[side] = {"centre": centre.round(4).tolist(),
                          "radius": round(float(np.linalg.norm(ball - centre, axis=1).max()), 4)}
        middle = body[np.abs(body[:, 0]) < .12]
        head = self.bones["head"]["head"]
        front = middle[middle[:, 2] > head[2]]
        neck = self.bones["neck02"]["head"][1]
        chin = front[(front[:, 1] > neck) & (front[:, 1] < head[1] + .6)]
        chin = chin[chin[:, 2] > chin[:, 2].max() - .35][:, 1].min()
        crotch = middle[(middle[:, 1] < self.bones["upperleg01.L"]["head"][1])][:, 1].min()
        tips = {}
        for finger in range(1, 6):
            for side in "LR":
                tips[f"{finger}.{side}"] = self.bones[f"finger{finger}-3.{side}"]["tail"].round(4).tolist()
        shoulders = {}
        for side in "LR":  # the point a tape is held to: the bone on top of the shoulder, above the joint
            joint = self.bones["upperarm01." + side]["head"]
            near = body[(np.abs(body[:, 0] - joint[0]) < .15) & (np.abs(body[:, 2] - joint[2]) < .5) & (body[:, 1] > joint[1])]
            shoulders[side] = [round(float(joint[0]), 4), round(float(near[:, 1].max()) - .05, 4), round(float(joint[2]), 4)]
        eye = self.bones["eye.L"]["head"]
        high = eye[1] - chin
        marks = {}
        for name, x, y in (("chin", 0, chin + .10 * high), ("mouth", 0, chin + .40 * high), ("eye L", eye[0], eye[1]), ("eye R", -eye[0], eye[1]),
                           ("cheek L", .46, chin + .58 * high), ("cheek R", -.46, chin + .58 * high), ("jaw L", .36, chin + .24 * high), ("jaw R", -.36, chin + .24 * high)):
            near = body[(np.hypot(body[:, 0] - x, body[:, 1] - y) < .12) & (body[:, 2] > head[2])]
            marks[name] = [round(float(x), 4), round(float(y), 4), round(float(near[:, 2].max()), 4)]
        top, bottom = float(body[:, 1].max()), float(body[:, 1].min())
        return {"bones": keep, "balls": balls or self.balls(), "thick": thick, "eyes": eyes, "face": marks, "tips": tips, "shoulder_top": shoulders,
                "chin": round(float(chin), 4), "top": round(top, 4), "sole": round(bottom, 4),
                "hairline": round(float(chin + .80 * (top - chin)), 4), "crotch": round(float(crotch), 4)}
