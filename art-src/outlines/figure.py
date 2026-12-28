"""One hero as a black shape: the body is our mannequin (T-171) with the proportions of the figures in the fight, posed by its own
solver, so arms, hands, legs and grips are those of a real body. Hair, clothes and weapon are drawn over it as clean shapes.

Measures are rows of the fight (a normal hero is 104 rows high, ruling R77). x goes to the right of the picture, y up, the ground is 0.
"""
import gzip
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter

V = np.array
HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
sys.path.insert(0, str(ROOT / "tools/art/mannequin"))
from mannequin import files  # noqa: E402
from mannequin.body import BODY_END, Mesh  # noqa: E402
from mannequin.pose import Pose, Skeleton  # noqa: E402
from mannequin.turns import about, body_turn, frame, skin, swing, unit  # noqa: E402

FINE = 10            # pixels for each row while drawing
WIDE, HIGH, GROUND = 380, 250, 20  # the paper, in rows
MIDDLE = WIDE // 2


# ---------------------------------------------------------------- the body

PARTS = {  # which bones belong together when the proportions change
    "head": ("head", "jaw", "eye", "tongue", "oris", "levator", "risorius", "special", "orbicularis", "temporalis", "oculi"),
    "neck": ("neck",),
    "arm": ("upperarm", "lowerarm"),
    "hand": ("wrist", "finger", "metacarpal"),
    "leg": ("upperleg", "lowerleg"),
    "foot": ("foot", "toe"),
}
CHIBI = {"head": 1.92, "neck": .55, "neck_thick": .95, "trunk": .60, "trunk_thick": .84, "arm": .67, "arm_thick": 1.0,
         "hand": 1.12, "leg": .575, "leg_thick": .98, "foot": .98}


def part_of(bone):
    return next((p for p, names in PARTS.items() if bone.startswith(names)), "trunk")


def fetch(shape):
    """The pinned CC0 data of the mannequin, and the further body shapes of the same commit, each with its fingerprint."""
    folder, pinned = files.assets(), files.read(files.PINNED)
    mine = json.loads((HERE / "shapes.json").read_text())
    for name in shape:
        path = f"src/mpfb/data/targets/{name}.target.gz"
        if path in pinned["files"]:
            continue
        file = folder / path
        if not file.exists() or files._mark(file.read_bytes()) != mine.get(name):
            data = files._fetch(pinned["from"] + pinned["commit"] + "/" + path)
            if name not in mine or files._mark(data) != mine[name]:
                sys.exit(f"outlines: {name} is not the shape we checked ({files._mark(data)}). See shapes.json")
            files._put(file, data)
    return folder


class Body:
    kept = {}

    def __new__(cls, targets, chibi):
        key = json.dumps([targets, chibi], sort_keys=True)
        if key not in cls.kept:
            cls.kept[key] = super().__new__(cls)
            cls.kept[key]._build(targets, {**CHIBI, **chibi})
        return cls.kept[key]

    def _build(self, targets, size):
        mesh = Mesh(fetch(targets), {"targets": targets})
        bones, new = mesh.bones, {}
        scale = {}
        for name, b in bones.items():
            part = part_of(name)
            along, thick = size[part], size.get(part + "_thick", size[part])
            if part in ("arm", "leg"):
                axis = unit(b["tail"] - b["head"])
            else:
                axis = np.array([0, 1.0, 0])
            scale[name] = thick * np.eye(3) + (along - thick) * np.outer(axis, axis)
            p = b["parent"]
            new[name] = new[p] + scale[p] @ (b["head"] - bones[p]["head"]) if p else b["head"] * 0
        points = np.zeros_like(mesh.points)
        for i, name in enumerate(mesh.names):
            mine = mesh.weights[:, i] > 0
            points[mine] += mesh.weights[mine, i, None] * (new[name] + (mesh.points[mine] - bones[name]["head"]) @ scale[name].T)
        self.points = points[:BODY_END]
        self.faces, self.names, self.weights = mesh.faces, mesh.names, mesh.weights[:BODY_END]
        ends = {n: new[n] + scale[n] @ (b["tail"] - b["head"]) for n, b in bones.items()}
        facts = {"bones": {n: {"parent": b["parent"], "head": new[n], "tail": ends[n]} for n, b in bones.items()},
                 "tips": {f"{f}.{s}": ends[f"finger{f}-3.{s}"] for f in range(1, 6) for s in "LR"},
                 "eyes": {s: {"centre": new["eye." + s]} for s in "LR"},
                 "balls": [[0, 99, 0, .1, {"root": 1.0}]]}
        self.skeleton = Skeleton(facts)
        self.high = self.points[:, 1].max() - self.points[:, 1].min()
        self.sole = self.points[:, 1].min()
        head = self.points[self.weights[:, self.names.index("head")] > .5]
        self.ankle = {s: new["foot." + s][1] - self.sole for s in "LR"}
        self.crown = head[np.argmax(head[:, 1])]


def step(body, hips, s, told, high):
    """Angles of one leg so that its ankle comes to the wanted place on the ground. x, z: from below the hips, in rows/K."""
    sk, sign = body.skeleton, 1 if s == "L" else -1
    hip, knee, ankle = (sk.head[f"{n}.{s}"] for n in ("upperleg01", "lowerleg01", "foot"))
    root = body_turn(**hips)
    down, straight = swing(knee - hip, [0, -1, 0]), swing(ankle - knee, knee - hip)
    hinge = down.T @ np.array([1, 0, 0])
    goal = np.array([told["x"], body.ankle[s] + told.get("lift", 0), told.get("z", 0)])
    start = np.array([0, high, 0]) + root @ (hip - sk.head["root"])

    def miss(a):
        thigh = about([0, 0, 1], sign * a[1]) @ about([1, 0, 0], -a[0]) @ about([0, 1, 0], sign * told.get("turn", 10)) @ down
        whole = root @ thigh
        end = start + whole @ (knee - hip) + whole @ about(hinge, a[2]) @ straight @ (ankle - knee)
        return np.concatenate([(end - goal) * 10, [max(0, 2 - a[2]) * .5, a[1] * .002]])

    best = None
    for front in (-40, 0, 40, 75):
        for knee_bend in (10, 60, 100):
            a = np.array([front, 10.0, knee_bend], float)
            for _ in range(40):
                now = miss(a)
                slope = np.stack([(miss(a + d) - now) / .2 for d in np.eye(3) * .2], 1)
                a = a - np.clip(np.linalg.solve(slope.T @ slope + np.eye(3) * 1e-4, slope.T @ now), -12, 12)
            cost = np.sum(miss(a) ** 2)
            if best is None or cost < best[0] - 1e-6:
                best = cost, a
    front, out, bend = best[1]
    return {"front": front, "out": out, "knee": max(0, bend), "turn": told.get("turn", 10)}, float(np.linalg.norm(miss(best[1])[:3]) / 10)


class Figure:
    """The posed body on paper. at[name] is where a joint lies, in rows."""

    def __init__(self, rows, targets=None, chibi=None, hips=None, chest=None, head=None, high=.94, feet=None, hands=None,
                 weapon=None, shoulders=None, shift=0):
        body = self.body = Body(targets or {}, chibi or {})
        self.k = k = rows / body.high  # rows for each unit of the mesh
        legs, sk = {}, body.skeleton
        hips = hips or {}
        long = sk.head["root"][1] - body.sole
        up = long * high
        self.misses = {}
        for s in "LR":
            told = {a: (b / k if a in ("x", "z", "lift") else b) for a, b in feet[s].items()}
            legs[s], self.misses["foot " + s] = step(body, hips, s, told, up)
        told = {"hips": hips, "chest": chest or {}, "head": head or {}, "gaze": "us", "legs": legs, "shoulders": shoulders or {},
                "hands": {s: {a: ([v / k for v in b] if a == "at" else b / k if a in ("along", "radius") else b) for a, b in h.items()} for s, h in hands.items()}}
        for s, h in hands.items():
            if h["job"] == "open":
                told["hands"][s] = self._open(sk, body_turn(**hips), s, h)
        if weapon:
            told["weapon"] = {**weapon, "at": [v / k for v in weapon["at"]], "radius": weapon.get("radius", 1.3) / k}
        self.pose = pose = Pose(sk, told)
        for s in "LR":  # the sole lies flat, unless the heel is said to be raised
            yaw = hips.get("turn", 0) + (1 if s == "L" else -1) * feet[s].get("toes", feet[s].get("turn", 10))
            pose._set("foot." + s, about([0, 1, 0], yaw) @ about([1, 0, 0], feet[s].get("heel", 0)))
        turns = np.array([pose.turn[n] for n in body.names])
        moves = np.array([pose.move[n] for n in body.names])
        self.lift = np.array([0, up, 0]) - pose.at("root")
        self.shift = shift
        self.skin = self._paper(skin(body.points, body.weights, turns, moves))
        self.at = {n: self._paper(pose.at(n))[0] for n in body.names}
        for s in "LR":
            self.at[f"tips.{s}"] = np.mean([self._paper(pose.at(f"finger{f}-3.{s}", sk.facts["tips"][f"{f}.{s}"]))[0] for f in range(2, 6)], 0)
            self.at[f"fist.{s}"] = np.mean([self._paper(pose.at(f"finger{f}-1.{s}"))[0] for f in range(2, 6)], 0)
            self.at[f"toes.{s}"] = self._paper(pose.end(f"toe1-2.{s}") if f"toe1-2.{s}" in pose.turn else pose.end("foot." + s))[0]
            self.at[f"shoulder.{s}"], self.at[f"elbow.{s}"] = self.at[f"upperarm01.{s}"], self.at[f"lowerarm01.{s}"]
            self.at[f"hand.{s}"], self.at[f"hip.{s}"] = self.at[f"wrist.{s}"], self.at[f"upperleg01.{s}"]
            self.at[f"knee.{s}"], self.at[f"ankle.{s}"] = self.at[f"lowerleg01.{s}"], self.at[f"foot.{s}"]
        self.at["crown"] = self._paper(pose.at("head", body.crown))[0]
        self.at["face"] = self._paper(pose.at("head", sk.head["eye.L"] * [0, 1, 1]))[0]
        self.at["skull"] = (self.at["crown"] + self._paper(pose.at("head"))[0]) / 2
        self.notes = pose.notes
        for s in "LR":
            self.misses["hand " + s] = pose.notes[s]["short"] * k
        self.paper = Image.new("L", (WIDE * FINE, HIGH * FINE), 0)
        self.ink = ImageDraw.Draw(self.paper)
        self._draw_skin()

    def _open(self, sk, root, s, h):
        """An open hand anywhere: 'at' in rows from the middle of the hips, fingers and palm as directions in the picture. The
        mannequin knows open hands only on the hip, so the place is told as a shift from there."""
        sign, joint = np.array([1 if s == "L" else -1, 1, 1]), sk.head["root"]
        hip = sk.head["upperleg01." + s]
        spot = np.array([sign[0] * (abs(hip[0]) + .95), hip[1] + 1.25, hip[2] - .15])  # _hip_spot of the mannequin
        place = root.T @ (np.asarray(h["at"], float) / self.k) + joint
        told = {"job": "hip", "shift": ((place - spot) * sign).tolist(), "elbow": h.get("elbow", 20), "curl": h.get("curl", [8, 14, 10]), "together": h.get("together", .35)}
        for way in ("fingers", "palm"):
            told[way] = (root.T @ unit(h[way]) * sign).tolist()
        return told

    def _paper(self, points):
        """From the mesh to rows."""
        p = (np.atleast_2d(points) + self.lift) * self.k
        return p[:, :2] + [self.shift, 0]

    def _draw_skin(self):
        p = self.pix(self.skin)
        for f in self.body.faces:
            self.ink.polygon([tuple(p[i]) for i in f], fill=255)

    @staticmethod
    def pix(points):
        p = np.atleast_2d(np.asarray(points, float))
        return np.stack([(p[:, 0] + MIDDLE) * FINE, (HIGH - GROUND - p[:, 1]) * FINE], 1)

    # -------------------------------------------------------- shapes

    def poly(self, points, fill=255):
        self.ink.polygon([tuple(q) for q in self.pix(points)], fill=fill)

    def blob(self, points, fill=255, sharp=()):
        """A closed soft line through the points. 'sharp': the numbers of points that stay corners."""
        self.poly(curve(points, True, sharp), fill)

    def disc(self, middle, radius, high=None, fill=255, tilt=0):
        t = np.linspace(0, 2 * np.pi, 120, endpoint=False)
        p = np.stack([np.cos(t) * radius, np.sin(t) * (high or radius)], 1)
        c, s = np.cos(np.radians(tilt)), np.sin(np.radians(tilt))
        self.poly(p @ np.array([[c, s], [-s, c]]) + middle, fill)

    def ribbon(self, points, widths, fill=255, soft=True, flat=False):
        """A band along a line, as wide as told at each point: locks, tails, straps, shafts."""
        path = curve(points, False) if soft and len(points) > 2 else np.asarray(points, float)
        far = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))])
        w = np.interp(far / far[-1], np.linspace(0, 1, len(widths)), widths) / 2
        way = np.gradient(path, axis=0)
        way /= np.maximum(np.linalg.norm(way, axis=1, keepdims=True), 1e-9)
        side = np.stack([-way[:, 1], way[:, 0]], 1) * w[:, None]
        self.poly(np.concatenate([path + side, (path - side)[::-1]]), fill)
        for p, r in ((path[0], w[0]), (path[-1], w[-1])):
            if r > .15 and not flat:
                self.disc(p, r, fill=fill)

    def limb(self, names, widths, fill=255):
        """Cloth, boots and armour around joints: the same line as the limb, a little wider."""
        self.ribbon([self.at[n] if isinstance(n, str) else n for n in names], widths, fill, soft=False)
        for n, w in zip(names, np.interp(np.linspace(0, 1, len(names)), np.linspace(0, 1, len(widths)), widths)):
            self.disc(self.at[n] if isinstance(n, str) else n, w / 2, fill=fill)

    def shaft(self, middle, way, back, front, wide, fill=255):
        way = np.asarray(way, float) / np.linalg.norm(way)
        self.ribbon([middle - way * back, middle + way * front], [wide, wide], fill, soft=False)
        return middle - way * back, middle + way * front

    def held(self):
        """Middle and direction of the weapon on paper."""
        shaft = self.pose.shaft
        a, b = self._paper(shaft["middle"])[0], self._paper(shaft["middle"] + shaft["way"])[0]
        return a, (b - a) / self.k

    # -------------------------------------------------------- things many of them wear

    def lock(self, start, *way, wide=6, end=.0):
        """A lock of hair or a tongue of cloth: from its root along steps, to a point."""
        path = np.cumsum([np.asarray(start, float), *np.asarray(way, float)], 0)
        self.ribbon(path, [wide * .8, wide, wide * .8, wide * .45, end])

    def spikes(self, told, middle=None, radius=14):
        """Tufts round the head. Each: (angle, length, width at the root, bend). 0 is to the right, 90 up."""
        c = self.at["skull"] if middle is None else np.asarray(middle, float)
        for angle, long, wide, bend in told:
            a, b = np.radians(angle), np.radians(angle + bend)
            out, side = np.array([np.cos(a), np.sin(a)]), np.array([-np.sin(a), np.cos(a)])
            root = c + out * radius * .8
            tip = c + out * radius + np.array([np.cos(b), np.sin(b)]) * long
            half = root + (tip - root) * .5 + (out * np.linalg.norm(tip - root) * .06)
            self.poly(np.concatenate([curve([root + side * wide / 2, half + side * wide * .3, tip], False),
                                      curve([tip, half - side * wide * .3, root - side * wide / 2], False)]))

    def cap(self, grow=1.5, back=0.0, low=-.3):
        """Hair that lies on the skull: from the brow over the crown to the nape."""
        c, up = self.at["skull"], self.at["crown"] - self.at["skull"]
        r = np.linalg.norm(up) + grow
        t = np.radians(np.linspace(168, -75, 26))
        self.poly(c + np.stack([np.cos(t) * r * (1 + back * (np.cos(t) > 0)), np.sin(t) * r], 1))

    def hem(self, left, right, *tips, fill=255, deep=.0):
        """Cloth from a belt down: left and right end of the belt, then the hem as points from right to left. Every second point is
        the bottom of a fold and stays sharp."""
        left, right = np.asarray(left, float), np.asarray(right, float)
        out = lambda a, b: (a + b) / 2 + V([(b - a)[1], -(b - a)[0]]) * -.10
        pts = [left, right, out(right, tips[0]), *tips, out(np.asarray(tips[-1], float), left)]
        self.blob(pts, fill, sharp=[0, 1] + [i for i in range(3, len(pts) - 1) if i % 2])

    def bangs(self, long=1.0):
        """Hair that falls over the brow and before the cheek."""
        c = self.at["skull"]
        self.blob([c + [4, 14], c + [-8, 15], c + [-16.5, 8], c + [-17.5, 0], c + [-20, -11 * long], c + [-14.5, -7.5 * long], c + [-9, -2], c + [2, 8]], sharp=(4,))

    def crest(self, tips, low=13.0, bend=.22, middle=None, start=175, end=-60):
        """Hair in tufts, drawn as one line: 'tips' are the points of the tufts seen from the middle of the skull, from the brow over the
        crown to the nape. Each may hold a third number, its own bend. Between two of them the line falls back to the head."""
        c = self.at["skull"] if middle is None else np.asarray(middle, float)
        t = V([q[:2] for q in tips], float)
        angles = np.unwrap(np.radians(np.degrees(np.arctan2(t[:, 1], t[:, 0])) % 360))
        cuts = np.degrees(np.concatenate([[np.radians(start)], (angles[1:] + angles[:-1]) / 2, [np.radians(end)]]))
        dips = [c + low * V([np.cos(np.radians(d)), np.sin(np.radians(d))]) for d in cuts]
        line = []
        for i, q in enumerate(tips):
            tip = c + V(q[:2], float)
            axis = tip - (dips[i] + dips[i + 1]) / 2
            side = V([-axis[1], axis[0]]) * (abs(q[2]) if len(q) > 2 else bend)
            for u, v, push in ((dips[i], tip, 1.0), (tip, dips[i + 1], .55)):
                k = np.linspace(0, 1, 18, endpoint=False)[:, None]
                m = (u + v) / 2 + side * push
                line.append((1 - k) ** 2 * u + 2 * k * (1 - k) * m + k ** 2 * v)
        self.poly(np.concatenate([*line, [dips[-1], c]]))

    def shoe(self, s, big=1.0, heel=0.0, point=0.0):
        """A shoe round the posed foot, with a flat sole; 'heel' lifts it at the back, 'point' lengthens the toe."""
        turn = self.pose.turn["foot." + s]
        fore, up = (turn @ [0, 0, 1])[:2], unit((turn @ [0, 1, 0])[:2])
        a = self.at["ankle." + s]
        h = self.body.ankle[s] * self.k
        long = np.linalg.norm(self.at["toes." + s] - a - up * (up @ (self.at["toes." + s] - a)))
        way = np.sign(fore[0] or -1) * V([up[1], -up[0]])
        base = a - up * h
        q = lambda x, y: base + way * x + up * y
        w, t = 4.5 * big, long + 1.6 * big + point
        k = np.linspace(0, 1, 14)[:, None]
        instep = (1 - k) ** 2 * q(w * .9, h + 2) + 2 * k * (1 - k) * q(w * .95, h * .3 + 3.4 * big) + k ** 2 * q(t * .97, 4.2 * big)
        self.poly([q(-w + 1, 0), q(-w - .4, 1.2), q(-w - .7, 3.4 * big), q(-w * .9, h + 2), *instep, q(t + .5, 3 * big), q(t + .7, 1.4), q(t - .3, 0)])
        if heel:
            self.poly([q(-w - .2, .1), q(-w + 3.2, .1), q(-w + 4.6, heel + .2), q(t * .42, heel * .9), q(t * .62, .1), q(t * .62, 0), q(-w + 3.2, 0)], fill=0)

    def boots(self, wide=1.0, up=.55, cuff=0, heel=0, point=0):
        """Boots: shoe, shaft and a cuff that stands off the leg."""
        for s in "LR":
            knee, ankle = self.at["knee." + s], self.at["ankle." + s]
            top = ankle + (knee - ankle) * up
            self.shoe(s, wide, heel, point)
            self.ribbon([knee + (self.at["hip." + s] - knee) * .35, knee, ankle], [10.8 * wide, 10.4 * wide, 7.8 * wide], soft=False)  # trousers
            self.ribbon([top, ankle + (top - ankle) * .3, ankle], [9.4 * wide, 8.0 * wide, 7.6 * wide], soft=False, flat=bool(cuff))
            if cuff:
                way = (knee - ankle) / np.linalg.norm(knee - ankle)
                across = V([-way[1], way[0]]) * max(cuff, 5.1 * wide + 1.6)
                slim = across * (3.9 / 5.1)
                self.poly([top - across + way * 1.4, top + across - way * 1.0, ankle + slim, ankle - slim])

    def fist_shape(self, s, size, cuff=0.0):
        """A closed glove over the fist: four knuckles in front, a rounded back; with a cuff that reaches down the forearm."""
        h, k, e = self.at["hand." + s], self.at["fist." + s], self.at["elbow." + s]
        way = (h - e) / np.linalg.norm(h - e)
        side = V([-way[1], way[0]])
        m = (h + k) / 2
        q = lambda x, y: m + (way * x + side * y) * size
        self.blob([q(-.95, -.72), q(-.95, .72), q(-.35, .98), q(.45, .96), q(.92, .72), q(.84, .47), q(1.02, .24), q(.92, 0), q(1.02, -.24), q(.84, -.47), q(.92, -.72), q(.45, -.96), q(-.35, -.98)], sharp=(5, 7, 9))
        if cuff:
            self.blob([q(-.8, -.74), q(-.8, .74), q(-1.1 - cuff * .6, 1.0), q(-1.1 - cuff, .82), q(-1.25 - cuff, 0), q(-1.1 - cuff, -.82), q(-1.1 - cuff * .6, -1.0)], sharp=(0, 1))

    def shape(self, smallest=13.0):
        """The finished shape: edges rounded by a hair, then a clear border. Specks of light smaller than 'smallest' square rows
        (between an arm and a chest) say nothing at 120 pixels, so they are closed."""
        soft = self.paper.filter(ImageFilter.GaussianBlur(FINE * .28)).point(lambda v: 255 if v > 127 else 0)
        ink = np.asarray(soft) > 127
        limit = getattr(self, "smallest", smallest) * FINE ** 2
        paper = np.array(soft)
        for hole in holes(ink):
            if sum(b - a for _, a, b in hole) < limit:
                for y, a, b in hole:
                    paper[y, a:b] = 255
        return Image.fromarray(paper)


def holes(ink):
    """The patches of light that ink encloses, each as runs (row, from, to). Runs that touch in neighbouring rows are one patch."""
    parent, runs, above = [], [], []

    def top(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    for y, row in enumerate(ink):
        edge = np.flatnonzero(np.diff(np.concatenate([[1], row.astype(np.int8), [1]])))
        now = []
        for a, b in zip(edge[::2].tolist(), edge[1::2].tolist()):
            i = len(parent)
            parent.append(i)
            runs.append((y, a, b))
            now.append(i)
            for k in above:
                if runs[k][1] < b and a < runs[k][2]:
                    parent[top(k)] = top(i)
        above = now
    patches = {}
    for i, run in enumerate(runs):
        patches.setdefault(top(i), []).append(run)
    outside = top(0)
    return [p for i, p in patches.items() if i != outside]


def curve(points, closed, sharp=(), fine=14):
    """Catmull-Rom, centripetal enough for our purposes: the line goes through every point."""
    p = np.asarray(points, float)
    n, out = len(p), []
    sharp = {i % n for i in sharp}
    for i in range(n if closed else n - 1):
        a, b = p[i], p[(i + 1) % n]
        before = p[(i - 1) % n] if closed or i else 2 * a - b
        after = p[(i + 2) % n] if closed or i + 2 < n else 2 * b - a
        long = np.linalg.norm(b - a)
        def lean(u, v, w):
            d = w - u
            size = np.linalg.norm(d)
            return d / size * long if size > 1e-9 else d
        ma, mb = lean(before, a, b), lean(a, b, after)
        if i in sharp and (i + 1) % n in sharp:
            ma = mb = b - a
        elif i in sharp:
            ma = 1.5 * (b - a) - .5 * mb
        elif (i + 1) % n in sharp:
            mb = 1.5 * (b - a) - .5 * ma
        t = np.linspace(0, 1, fine, endpoint=False)[:, None]
        out.append((2 * t**3 - 3 * t**2 + 1) * a + (t**3 - 2 * t**2 + t) * ma + (-2 * t**3 + 3 * t**2) * b + (t**3 - t**2) * mb)
    if not closed:
        out.append(p[-1:])
    return np.concatenate(out)
