"""The body: MakeHuman's CC0 mesh, shaped by a small text file, and its skeleton. No code of an add-on is run, only data is read.

Axes as in the mesh: x to her left, y up, z to the front. One unit is a tenth of a metre.
"""
import gzip
import json

import numpy as np

BODY_END = 13380  # after it come helper shapes: eyes, lashes, clothes to wrap, cubes that mark joints
EYES = {"L": (14598, 14670), "R": (14670, 14742)}
DATA = "src/mpfb/data/"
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

    def skeleton(self, facts=None):
        """All that posing and the checks need, small enough for the repo."""
        keep = {n: {"parent": b["parent"], "head": b["head"].round(4).tolist(), "tail": b["tail"].round(4).tolist()}
                for n, b in self.bones.items() if not n.startswith(("toe", "tongue", "oris", "levator", "risorius"))}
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
        top, bottom = float(body[:, 1].max()), float(body[:, 1].min())
        return {"bones": keep, "thick": thick, "eyes": eyes, "tips": tips, "shoulder_top": shoulders,
                "chin": round(float(chin), 4), "top": round(top, 4), "sole": round(bottom, 4),
                "hairline": round(float(chin + .80 * (top - chin)), 4), "crotch": round(float(crotch), 4)}
