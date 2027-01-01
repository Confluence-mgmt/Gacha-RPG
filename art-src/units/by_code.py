"""Nine heroes move by code alone, until their own drawings are bought (T-212). Nothing is painted here: every pixel comes from the approved still.
    python3 -I art-src/units/by_code.py [u02 ...] [--look <folder>]     writes client/Assets/Art/Units/<unit>/ (animation.json, atlas_0.png); --look: a sheet of all poses. For a trial: --home <folder with <unit>/poses/>, --into <folder for the files>
Needs Pillow and numpy, and first: git lfs pull --include "art-src/units/*/still/pixels/pixels.png". The same files every time.

How. The still is cut into pieces that move as they are, by whole pixels: two boots, the body, the head, and what the hero fights with. The boots slip behind the hem, so a crouch and
a step need no new pixel. Only what is a straight thing (staff, sword, spear) is turned freely, by the way of RotSprite: enlarged eight times by Scale2x, turned, read back. Never a face, never a
hand, but for the fall, where all of him is turned by a quarter, which changes no pixel: check() looks for the face and the hands of the still in every pose, pixel by pixel. Whoever stands does not slide: he hops, or he stays."""
import hashlib, json, math, sys
from pathlib import Path
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(Path(__file__).resolve().parent))
import plays, poses
SKILLS = {s["id"]: s for s in json.loads((ROOT / "config/skills.json").read_text())["skills"]}
WIDE, HIGH, FOOT = 512, 352, (256, 312)   # the canvas of all frames and the ground between the feet in it
EDGE = 1                                  # clear pixels round each picture in the atlas
clear = lambda: np.zeros((HIGH, WIDE, 4), "u1")


def put(on, what, dx=0, dy=0):
    """What is solid covers. Whole pixels."""
    h, w = what.shape[:2]
    y0, y1, x0, x1 = max(0, -dy), min(h, HIGH - dy), max(0, -dx), min(w, WIDE - dx)
    cut, there = what[y0:y1, x0:x1], on[y0 + dy:y1 + dy, x0 + dx:x1 + dx]
    there[cut[..., 3] > 0] = cut[cut[..., 3] > 0]


def twice(a):
    """Scale2x (AdvanceMAME): edges stay sharp and no new color comes."""
    v = a.astype("u4"); v = v[..., 0] | v[..., 1] << 8 | v[..., 2] << 16 | v[..., 3] << 24
    p = np.pad(v, 1, mode="edge"); up, down, left, right = p[:-2, 1:-1], p[2:, 1:-1], p[1:-1, :-2], p[1:-1, 2:]
    o = np.repeat(np.repeat(v, 2, 0), 2, 1); plain = (up == down) | (left == right)
    for dy, dx, one, two in ((0, 0, up, left), (0, 1, up, right), (1, 0, down, left), (1, 1, down, right)):
        o[dy::2, dx::2] = np.where((one == two) & ~plain, one, v)
    return np.stack([o >> s & 255 for s in (0, 8, 16, 24)], -1).astype("u1")


def turned(a, degrees, at):
    """Turned about a point, against the clock: the top goes to the left, to the enemy."""
    if degrees % 360 == 0: return a.copy()
    ys, xs = np.nonzero(a[..., 3]); y0, y1, x0, x1 = ys.min() - 2, ys.max() + 3, xs.min() - 2, xs.max() + 3
    big = twice(twice(twice(a[y0:y1, x0:x1]))); r = math.radians(degrees); c, s = math.cos(r), math.sin(r)
    y, x = np.mgrid[0:HIGH, 0:WIDE]; dx, dy = x - at[0], y - at[1]
    fx = np.floor((c * dx - s * dy + at[0] - x0 + .5) * 8).astype(int); fy = np.floor((s * dx + c * dy + at[1] - y0 + .5) * 8).astype(int)
    inside = (fx >= 0) & (fy >= 0) & (fx < big.shape[1]) & (fy < big.shape[0]); o = clear()
    o[inside] = big[fy[inside], fx[inside]]
    return o


def without_crumbs(a, least=12):
    """What is left alone in the air when a piece was cut out."""
    solid, seen, a = a[..., 3] > 0, np.zeros(a.shape[:2], bool), a.copy()
    for start in zip(*np.nonzero(solid)):
        if seen[start]: continue
        found, i = [start], 0; seen[start] = True
        while i < len(found):
            y, x = found[i]; i += 1
            for v in range(max(0, y - 1), min(HIGH, y + 2)):
                for u in range(max(0, x - 1), min(WIDE, x + 2)):
                    if solid[v, u] and not seen[v, u]: seen[v, u] = True; found.append((v, u))
        if len(found) < least: a[tuple(np.array(found).T)] = 0
    return a


class Hero:
    """boots: for each foot its boxes in the still. head: box. waist: above it all leans as one. hold: the hand on the weapon. keep: boxes that no pose may change (face, hands)."""
    boots, head, waist, hem, hold, keep, bow, element = (), None, 0, 0, None, (), 2, ""

    def __init__(self, unit):
        self.unit = unit
        still = np.asarray(Image.open(ROOT / f"art-src/units/{unit}/still/pixels/pixels.png").convert("RGBA")).copy()
        feet = json.loads((ROOT / f"art-src/units/{unit}/figure.json").read_text())["feet"]
        self.feet_at = feet; self.by = (FOOT[0] - feet[0], FOOT[1] - feet[1]); self.still = clear(); put(self.still, still, *self.by)
        self.still[self.still[..., 3] < 128] = 0
        self.body = self.still.copy(); self.cut()
        self.body = without_crumbs(self.body); self.feet = [self.take(*boxes) for boxes in self.boots]
        self.hands = self.skin(*self.keep[1:])

    def box(self, x0, y0, x1, y1): return (slice(y0 + self.by[1], y1 + self.by[1]), slice(x0 + self.by[0], x1 + self.by[0]))

    def take(self, *boxes):
        """Out of the body, into a piece of its own."""
        o = clear()
        for b in boxes: s = self.box(*b); o[s] = np.where(self.body[s][..., 3:] > 0, self.body[s], o[s]); self.body[s] = 0
        return o

    def copy(self, *boxes):
        o = clear()
        for b in boxes: s = self.box(*b); o[s] = self.body[s]
        return o

    def skin(self, *boxes):
        o = self.copy(*boxes); o[o[..., 0].astype(int) - o[..., 2] < 18] = 0
        return o

    def under_him(self, action, i):
        """Where his shadow lies, from the ground between the feet of the canvas: under his boots, and under all of him when he lies."""
        if action == "ko" and i > 1: return 0
        seen = [np.nonzero(f[..., 3].any(0))[0] for f in self.feet]; return int(round((min(s.min() for s in seen) + max(s.max() for s in seen)) / 2)) - FOOT[0]

    def at(self, x, y): return x + self.by[0], y + self.by[1]
    def cut(self): pass
    def weapon(self, on, p, dx, dy, front): pass

    def upper(self, p):
        """Head, trunk and arms as one: the lean grows from the hem to the waist, a pixel a row at most."""
        o, lean, hem, waist = clear(), p.get("lean", 0), self.hem + self.by[1], self.waist + self.by[1]
        body = self.body
        if p.get("head") and self.head:
            nod = (0, min(self.bow, p["head"][1])); body = body.copy(); s = self.box(*self.head); piece = clear(); piece[s] = body[s]; body[s] = 0; put(body, piece, *nod)
        if not lean: return body
        for y in range(HIGH):
            by = lean if y <= waist else 0 if y >= hem else round(lean * (hem - y) / (hem - waist))
            o[y] = np.roll(body[y], by, 0)
        return o

    def draw(self, p):
        """dip: the body sinks over the boots. feet: where each boot goes. All about the place where he stands; x, up: the way of all of him, laid on by the frame."""
        if not p: return self.still.copy()
        if p.get("lies"): return self.lying(p)
        o, dip, lean = clear(), p.get("dip", 0), p.get("lean", 0)
        for boot, (dx, dy) in zip(self.feet, p.get("feet", ((0, 0), (0, 0)))): put(o, boot, dx, -dy)
        self.weapon(o, p, lean, dip, False)
        put(o, self.upper(p), 0, dip)
        self.weapon(o, p, lean, dip, True)
        ground = FOOT[1] + (2 if self.still[FOOT[1] + 1].any() else 1 if self.still[FOOT[1]].any() else 0)
        if o[ground:].any():
            last = o[ground - 1]; line = (o[ground:, :, 3] > 0).any(0) & (last[:, 3] > 0); last[line] = (34, 28, 34, 255); o[ground:] = 0
        return o


    def drawing(self, pose):
        """His own drawing for a pose, when it is there: art-src/units/<unit>/poses/<pose>.png, true pixels, as large as the still and with its feet where the still has them. Nothing else has to change."""
        name = self.drawn_as(pose); file = poses.HOME / f"{self.unit}/poses/{name}.png"
        if not name or not file.exists(): return None
        o = clear(); put(o, np.asarray(Image.open(file).convert("RGBA")), self.by[0] + self.said().get(name, {}).get("x", 0), self.by[1]); o[o[..., 3] < 128] = 0; return o

    def said(self):
        """poses/poses.json, for each drawing what its pixels do not say. serves: other poses of his plays that show it too; x: so far it is moved, when he was drawn beside the middle; tip: where a bolt leaves him, from his soles."""
        file = poses.HOME / f"{self.unit}/poses/poses.json"; return json.loads(file.read_text()) if file.exists() else {}

    def drawn_as(self, pose):
        """The name of the drawing that a pose shows. None: he is moved by code there."""
        if (poses.HOME / f"{self.unit}/poses/{pose}.png").exists(): return pose
        found = next((name for name, about in self.said().items() if pose in about.get("serves", ())), None); other = plays.HEROES[self.unit].final_as
        return self.drawn_as(other) if not found and pose == "final" and other else found

    def plays(self):
        """His plays. A drawing leans by itself: where he stands it is not turned as well, or one foot would hang in the air."""
        found = plays.plays(self.unit, SKILLS, bool(list((poses.HOME / self.unit / "poses").glob("*.png"))))
        for p in found.values():
            for k in p.keys:
                if not k["up"] and k["arc"] < poses.LEAP and self.drawing(k["pose"]) is not None: k["rot"] = 0
        return found

    def bolt_from(self, pose):
        about = self.said().get(self.drawn_as(pose) or "", {}); return tuple(about["tip"]) if "tip" in about else self.tip(plays.HEROES[self.unit].all_poses()[pose])

    def struck(self): return set().union(*(p.struck for p in plays.plays(self.unit, SKILLS).values()))

    def rimmed(self, p, drawn):
        """In a blow what he strikes with has a line of light round it, in the colour of his element: a dark blade is seen before a dark enemy."""
        o, mine = drawn.copy(), clear()
        for front in (False, True): self.weapon(mine, p, p.get("lean", 0), p.get("dip", 0), front)
        m = mine[..., 3] > 0; near = np.zeros_like(m); m[FOOT[1] - 1:] = False; near[1:] |= m[:-1]; near[:-1] |= m[1:]; near[:, 1:] |= m[:, :-1]; near[:, :-1] |= m[:, 1:]; o[near & (o[..., 3] == 0)] = (*RIM[self.element], 255); return o

    def tip(self, pose): return 0, 60
    def bolt(self): raise SystemExit(f"{self.unit} throws nothing")

    def lay_down(self, piece):
        """For a bolt: its middle over the place where he stands, its lowest row on the line."""
        o = clear(); ys, xs = np.nonzero(piece[..., 3]); put(o, piece[ys.min():ys.max() + 1, xs.min():xs.max() + 1], FOOT[0] - (xs.max() - xs.min()) // 2, FOOT[1] - 1 - (ys.max() - ys.min())); return o

    # ---- on his back: all of him a quarter turned, so every pixel is his own.

    def lying(self, p):
        """His weapon falls beside him, flat on the ground."""
        o, all_of_him = clear(), clear()
        for boot in self.feet: put(all_of_him, boot)
        put(all_of_him, self.body); self.in_his_hands(all_of_him); ys, xs = np.nonzero(all_of_him[..., 3]); y0, x0 = ys.min(), xs.min(); down = np.rot90(all_of_him[y0:ys.max() + 1, x0:xs.max() + 1], -1)
        top, left = FOOT[1] - down.shape[0], FOOT[0] - down.shape[1] // 2
        self.lain = lambda x, y: (left + down.shape[1] - 1 - (y - y0), top + x - x0)      # where a pixel of him is now
        self.beside(o, p["lies"])
        o[top:top + down.shape[0], left:left + down.shape[1]] = np.where(down[..., 3:] > 0, down, o[top:top + down.shape[0], left:left + down.shape[1]])
        self.over(o); return o

    def flat_on_the_ground(self, o, what, degrees, aside):
        a = turned(what, degrees, (FOOT[0], FOOT[1] - 60)); ys, xs = np.nonzero(a[..., 3]); put(o, a, FOOT[0] + aside - (xs.min() + xs.max()) // 2, FOOT[1] - 1 - ys.max())

    def in_his_hands(self, on): pass
    def beside(self, o, share): pass
    def over(self, o): pass


class Shaft(Hero):
    """Who holds something long upright: it turns about his hand, slides up through it, and lies on the ground when he falls."""
    straight, tops, hand, fist, behind, hangs = None, (), None, None, False, None

    def cut(self):
        self.fists = self.copy(self.fist)
        s = self.box(*self.fist); hold = self.fists[s]; hold[self.under_the_hand(hold)] = 0
        x0, y0, x1, y1 = self.straight; f = self.fist
        self.long = clear(); o = self.long
        b = self.box(*self.straight); o[b] = self.body[b]
        inner = self.box(x0, f[1], x1, f[3]); rows = f[3] - f[1]; o[inner] = self.body[self.box(x0, f[1] - rows - 3, x1, f[1] - 3)]
        self.body[b] = 0; put(self.body, self.fists)
        for t in self.tops: s = self.box(*t); o[s] = np.where(self.body[s][..., 3:] > 0, self.body[s], o[s]); self.body[s] = 0
        self.lamp = None
        if self.hangs: s = self.box(*self.hangs[0]); self.lamp = clear(); self.lamp[s] = o[s]; o[s] = 0
        self.fill()

    def under_the_hand(self, hold):
        """In the box of the fist: what is wood and not skin or glove."""
        return np.zeros(hold.shape[:2], bool)

    def fill(self): pass

    def weapon(self, on, p, dx, dy, front):
        turn, up = p.get("turn", 0), p.get("raise", 0); hand = self.at(*self.hand)
        back = self.behind and 6 < abs(turn) < 60     # behind his head on the way, before his chest in the blow
        if front == back: return self.fists_on(on, dx, dy) if front else None
        o = turned(self.long, turn, hand)
        if self.lamp is not None: put(o, *self.lamps(turn, hand))
        r = math.radians(turn); sx, sy = round(-math.sin(r) * up), round(-math.cos(r) * up)
        # Upright and not raised, its foot stays on the ground while he breathes and crouches.
        put(on, o, dx + sx, (dy if turn or up else 0) + sy); self.fists_on(on, dx, dy) if front else None

    lies, flat = 0, 90          # how it lies: so far aside, and turned so far that both its ends are on the ground

    def beside(self, o, share):
        a = self.long.copy()
        if self.lamp is not None: put(a, self.lamp)
        self.flat_on_the_ground(o, a, self.flat * share, self.lies)

    def fists_on(self, on, dx, dy): put(on, self.fists, dx, dy)

    def lamps(self, turn, hand):
        """A lantern hangs down however the staff is held."""
        x, y = self.at(*self.hangs[1]); r = math.radians(turn); c, s = math.cos(r), math.sin(r); dx, dy = x - hand[0], y - hand[1]
        return self.lamp, round(c * dx + s * dy + hand[0] - x), round(-s * dx + c * dy + hand[1] - y)


class Maren(Shaft):
    element = "water"
    boots = (((127, 210, 142, 233), (122, 224, 127, 233)), ((146, 210, 164, 233),))
    head, waist, hem = (118, 126, 174, 164), 188, 210
    straight, tops, hand, fist = (92, 128, 100, 233), ((55, 76, 108, 136),), (95, 171), (92, 166, 104, 177)
    hangs = ((55, 88, 85, 136), (70, 86))
    keep, lies, flat = ((130, 140, 149, 163), (92, 167, 99, 175)), 6, 71


class Oriel(Shaft):
    def tip(self, pose):
        r = math.radians(pose.get("turn", 0)); up = 82 + pose.get("raise", 0); return round(157 - math.sin(r) * up) - self.feet_at[0], round(self.feet_at[1] - 177 + math.cos(r) * up)

    def bolt(self):
        """The crystal of her staff."""
        ys, xs = np.nonzero(self.crystal[..., 3]); o = clear(); put(o, np.rot90(self.crystal[ys.min():ys.max() + 1, xs.min():xs.max() + 1]), 9, 9); return self.lay_down(o)

    element, behind = "light", True
    boots = (((96, 221, 117, 233),), ((123, 221, 143, 233),))
    head, waist, hem = (100, 126, 141, 164), 190, 219
    straight, tops, hand, fist = (153, 118, 161, 233), ((124, 69, 190, 119),), (157, 177), (151, 171, 164, 183)
    keep, flat, lies = ((106, 140, 125, 164), (74, 177, 88, 188), (152, 172, 163, 182)), 80, -20

    def fill(self):
        self.crystal = clear(); s = self.box(149, 70, 165, 102); y, x = np.mgrid[70:102, 149:165]; self.crystal[s] = np.where(((y < 97) | (abs(x - 156.5) < (102.5 - y) * 1.3))[..., None], self.long[s], 0)
        self.long[self.long[..., 2] > self.long[..., 0].astype(int) + 8] = 0
        for y in range(183, 226):                      # the cape that the staff hides: as its neighbour to the left, up to its own edge
            x = 153 if y < 187 else min(161, 153 + round((y - 187) * 8 / 19)); row = self.at(0, y)[1]
            for i in range(153, x): self.body[row, self.at(i, 0)[0]] = self.body[row, self.at(150, 0)[0]]
            if 187 <= y and x < 161: self.body[row, self.at(x - 1, 0)[0]] = (184, 120, 48, 255); self.body[row, self.at(x, 0)[0]] = (34, 28, 34, 255)


class Halden(Shaft):
    def tip(self, pose): return 38 - self.feet_at[0] + pose.get("lean", 0), self.feet_at[1] - 160 - pose.get("dip", 0)
    def bolt(self): return self.lay_down(turned(self.long, 90, self.at(*self.hand)))

    element, behind = "light", True
    boots = (((79, 217, 101, 233),), ((110, 217, 125, 233),))
    head, waist, hem = (78, 121, 131, 159), 190, 217
    straight, tops, hand, fist = (167, 97, 177, 234), ((154, 32, 190, 98),), (171, 172), (163, 166, 177, 179)
    keep, flat, lies = ((86, 134, 108, 159), (36, 153, 53, 167), (165, 167, 176, 177)), 86, -40


class Sable(Shaft):
    element = "dark"
    boots = (((113, 219, 136, 233),), ((140, 219, 164, 233),))
    head, waist, hem = (101, 95, 183, 165), 190, 215
    straight, tops, hand, fist = (92, 92, 101, 234), ((30, 69, 106, 93), (30, 69, 92, 143), (100, 90, 123, 119)), (96, 178), (91, 173, 105, 185)
    hangs = ((105, 96, 123, 119), (113, 95))
    keep, flat, lies = ((125, 144, 142, 163), (91, 174, 100, 184)), 62, 8


class Veska(Hero):
    element = "dark"
    boots = (((103, 221, 115, 233),), ((139, 221, 154, 233),))
    head, waist, hem, hold = (104, 125, 170, 163), 192, 218, (132, 192)
    def beside(self, o, share): self.flat_on_the_ground(o, self.sword, 170 + 10 * share, -40)

    keep = ((115, 139, 132, 162), (122, 194, 127, 199), (136, 185, 143, 192))

    def cut(self):
        """Guard and blade go, the grip stays in both hands. Behind them is her coat."""
        s = self.box(148, 168, 256, 220); y, x = np.mgrid[168:220, 148:256]
        guard = (x >= np.interp(y, (171, 176, 184, 190, 197, 212), (158, 155, 153, 150, 151, 152))) & (x <= np.interp(y, (171, 176, 186, 196, 212), (166, 164, 161, 158, 157))) & (y >= 171) & (y <= 212)
        blade = (x >= 156) & (y >= 182) & (y <= np.where(x < 165, 200, np.where(x < 172, 205, 219)))
        self.sword = clear(); m = (guard | blade)[..., None]; self.sword[s] = np.where(m, self.body[s], 0); self.body[s] = np.where(m, 0, self.body[s])
        for row in range(178, 213):
            edge = round(155 + (row - 178) * .2)
            for i in range(149, edge + 1):
                at = self.at(i, row)[::-1]
                if self.body[at][3] == 0: self.body[at] = (26, 23, 26, 255) if i == edge and row < 206 else (39, 37, 41, 255) if (i + row // 5) % 7 else (60, 58, 63, 255)

    def weapon(self, on, p, dx, dy, front):
        """From the guard behind her to the blow before her it goes over her head, and there it is behind her."""
        turn = p.get("turn", 0)
        if front == (30 < turn < 150): return
        o = turned(self.sword, turn, self.at(*self.hold)); put(on, o, dx, dy + p.get("lift", 0))
        if front and turn: put(on, self.hands, dx, dy)


class Rusk(Hero):
    def in_his_hands(self, on): self.weapon(on, dict(fist=20), 0, 0, True)

    element = "earth"
    boots = (((87, 214, 115, 233),), ((141, 214, 169, 233),))
    head, waist, hem = (90, 92, 161, 146), 186, 212
    keep = ((107, 121, 133, 146), (41, 155, 66, 181), (162, 125, 187, 150))

    def cut(self): self.fist = self.take((40, 154, 80, 189)); self.arm = self.copy((80, 168, 97, 189))

    def weapon(self, on, p, dx, dy, front):
        """The fist with its bracer goes back over the upper arm, and out again."""
        if not front: return
        out = p.get("fist", 0)
        if out: ys, xs = self.box(80, 166, 80 + out, 190); on[ys.start + dy:ys.stop + dy, xs.start + dx:xs.stop + dx] = 0
        if out < 0: put(on, self.arm, dx + out, dy)      # the whole arm goes out from under the shoulder plate, what is left of it lies below
        put(on, self.fist, dx + out, dy)


class Dorrin(Hero):
    def over(self, o):
        """The shield has fallen on him, up to his chest."""
        ys, xs = np.nonzero(self.shield[..., 3]); y0, x0 = ys.min(), xs.min(); a = np.rot90(self.shield[y0:ys.max() + 1, x0:xs.max() + 1], -1); x, y = self.lain(x0, ys.max())
        put(o, a, x - 46, y + 52)

    element = "earth"
    boots = (((139, 273, 164, 298), (124, 280, 164, 298)), ((184, 273, 220, 298), (206, 267, 220, 273)))
    head, waist, hem = None, 236, 270      # the braids of his beard lie on his chest: his head does not nod alone
    keep = ((160, 160, 189, 180), (218, 243, 246, 263))

    def cut(self):
        self.shield = self.take((70, 166, 139, 299)); x, y = np.meshgrid(np.arange(70, 139), np.arange(166, 299)); s = self.box(70, 166, 139, 299)
        toe = (y > 271 + (139 - x) * 26 / 33 + 1) & (x > 107); self.body[s][toe] = self.shield[s][toe]; self.shield[s][toe] = 0; self.under_the_shield()

    def weapon(self, on, p, dx, dy, front):
        if front: sx, sy = p.get("shield", (0, 0)); put(on, self.shield, dx + sx, sy)

    def under_the_shield(self):
        """When he lifts it: his trousers behind it, dark as beside it."""
        s = self.box(128, 252, 139, 276); y, x = np.mgrid[252:276, 128:139]; self.body[s] = np.where(((x - 126) * 2 > (y - 262))[..., None], np.where((x < 130)[..., None], (30, 26, 30, 255), (38, 34, 38, 255)), self.body[s])


class Pell(Hero):
    element = "fire"
    boots = (((125, 223, 145, 233),), ((169, 223, 189, 233),))
    head, waist, hem = (129, 128, 178, 171), 196, 221
    keep = ((141, 149, 164, 171), (110, 174, 121, 185), (199, 150, 210, 162))
    middle, hand = (77, 208), (109, 184)

    def cut(self):
        self.chain = self.take((79, 183, 108, 196)); self.ball = self.take((52, 184, 103, 233))
        s = self.box(79, 184, 103, 190); self.chain[s] = np.where(self.ball[s][..., 3:] > 0, self.ball[s], self.chain[s])      # the first links lie before the ball
        for y in range(184, 197):                       # and hide its upper right: the same as its upper left
            for x in range(78, 103): self.ball[self.at(x, y)[::-1]] = self.ball[self.at(155 - x, y)[::-1]] if x < 101 else 0

    def weapon(self, on, p, dx, dy, front):
        if not front: return
        bx, by = p.get("ball", (0, 0)); a, b = np.array(self.at(*self.hand)) + (dx, dy), np.array(self.at(*self.middle)) + (bx, by)
        if (bx, by) == (0, 0) and max(abs(dx), abs(dy)) < 3: put(on, self.ball); put(on, self.chain); return
        self.links(on, a, b + (a - b) * 15 / np.hypot(*(a - b))); put(on, self.ball, bx, by)

    def beside(self, o, share):
        self.flat_on_the_ground(o, self.ball, 0, -96)

    def over(self, o):
        ys, xs = np.nonzero(self.ball[..., 3]); self.links(o, np.array(self.lain(*self.at(*self.hand))), np.array((FOOT[0] - 80, FOOT[1] - 30)))

    def links(self, on, a, b):
        """The same links as in the still: a ring seen from the front, one seen from its side, and so on."""
        far = float(np.hypot(*(b - a))); n = max(1, round(far / 5)); ink, dark, light = (30, 27, 30, 255), (74, 74, 78, 255), (128, 128, 132, 255)
        flat = abs(b - a)[0] >= abs(b - a)[1]
        for i in range(n + 1):
            x, y = np.round(a + (b - a) * i / n).astype(int); sag = 0 if far > 44 else round(3 * math.sin(math.pi * i / n)); y += sag
            wide, high = ((4, 3) if flat else (3, 4)) if i % 2 == 0 else ((3, 1) if flat else (1, 3))
            for v in range(-high, high + 1):
                for u in range(-wide, wide + 1):
                    if abs(u) == wide and abs(v) == high: continue
                    rim = abs(u) == wide or abs(v) == high; hole = i % 2 == 0 and abs(u) < (2 if flat else 1) and abs(v) < (1 if flat else 2)
                    on[y + v, x + u] = ink if rim or hole else light if v < 0 or u < 0 else dark


class Garrick(Hero):
    element, bow = "water", 1      # more, and his chin is behind the shaft
    boots = (((92, 220, 115, 235),), ((145, 220, 163, 235),))
    head, waist, hem = (99, 117, 155, 166), 200, 217
    def beside(self, o, share): self.flat_on_the_ground(o, self.glaive, -26 * share, -20)

    keep = ((110, 144, 133, 162), (99, 180, 108, 188), (162, 150, 170, 158))

    def cut(self):
        """The glaive lies on a line that falls one row in two columns, so it slides along itself, through both fists, in whole pixels."""
        fists = self.skin((93, 176, 112, 192), (158, 147, 174, 161)); y, x = np.mgrid[0:HIGH, 0:WIDE]; x, y = x - self.by[0], y - self.by[1]
        line = 237 - .5 * x; head = (x < 84) & (y > 190)
        band = (abs(y - line) < np.where((x > 109) & (x < 159), 5.6, 7.6)) & (x >= 84) & (fists[..., 3] == 0) & ((x < 97) | (x > 170) | (x > 109) & (x < 162))
        self.glaive = np.where((head | (band & (x > 184)))[..., None], self.body, 0).astype("u1"); self.body[band | head] = 0
        for i in range(84, 185):                       # the shaft as it is where nothing touches it, nine rows, all along the line: so no splinter of him comes along
            other = 190 + i % 2; down = (other - i) // 2; middle = 142 if other == 190 else 142
            for j in range(middle - 4, middle + 5): self.glaive[self.at(i, j + down)[::-1]] = self.still[self.at(other, j)[::-1]]
        for i in range(108, 164):                      # what the shaft hides of him: his clothes
            column, at = self.body[:, self.at(i, 0)[0]], [self.at(0, j)[1] for j in range(round(237 - .5 * i) - 7, round(237 - .5 * i) + 9)]
            full = [r for r in at if column[r, 3]]; hole = [r for r in at if not column[r, 3]]
            if not full or not hole or min(full) > min(hole) or max(full) < max(hole): continue
            low = max(hole) + 1
            for r in hole: column[r] = column[2 * low - r]      # his clothes below it, mirrored: a texture, where the nearest pixel alone would be stripes
        self.fists = fists

    def weapon(self, on, p, dx, dy, front):
        if not front: return
        k = p.get("slide", 0); put(on, self.glaive, dx + 2 * k, dy - k); put(on, self.fists, dx, dy)


HEROES = dict(u02=Maren, u03=Veska, u04=Rusk, u05=Oriel, u07=Dorrin, u08=Pell, u10=Garrick, u14=Halden, u15=Sable)


# ---- the moves, 24 pictures a second. A line: how many pictures, the pose, how far he is from his place (x, less is nearer to the enemy) and how high. The numbers of pictures and
# the picture of the blow are those of 9.2 of the design add-on, as in tools/art/post/settings.json: the effects count on them.
NEAR, FAR = 18, 26      # a step for a usual blow and for an Arts, in pixels of the still
STEP, WIDE_STEP, ONE, OTHER = ((-3, 0), (2, 0)), ((-4, 0), (3, 0)), ((0, 4), (0, 0)), ((0, 0), (0, 4))
OFF = ((-2, 2), (2, 1))  # both feet in the air


def moves(h):
    w = WEAPONS[h.unit]; near, far = NEAR + w.get("step", 0), FAR + w.get("step", 0); back, up, mid, hit, high = (w[k] for k in ("back", "up", "mid", "hit", "high"))
    low, deep = dict(lean=3, dip=2), dict(lean=5, dip=4)
    def blow(before, over, step): return [(1, {**mid, "lean": -2, "feet": OFF, **over}, -step // 2, 5), (3, {**hit, "lean": -5, "dip": 3, "feet": STEP}, -step, 0)]
    def home(step, first, *rest): return [(first, {**hit, "lean": -3, "dip": 2, "feet": STEP}, -step, 0), (1, {"lean": 1, "dip": 1, "feet": OFF, "still": 1}, -step // 2, 4), *rest]
    basic = lambda first, step: [(1, {**first, "lean": 2, "dip": 1}, 0, 0), (2, {**first, **low}, 0, 0), *blow({}, {}, step), *home(step, 2, (1, {"dip": 2}, 0, 0), (1, {}, 0, 0))]
    leap = [(2, {**back, "lean": 2, "dip": 2}, 0, 0), (4, {**back, **deep}, 0, 0), (1, {**up, "lean": 1, "feet": OFF}, -4, 16), (2, {**up, "lean": 2, "feet": OFF}, -8, 28), (7, {**up, "lean": 3, "feet": OFF}, -12, 34),
            (1, {**mid, "lean": -2, "feet": OFF}, -far + 4, 18), (1, {**hit, "lean": -6, "dip": 6, "feet": WIDE_STEP}, -far, 0), (6, {**hit, "lean": -6, "dip": 6, "feet": WIDE_STEP}, -far, 0),
            (3, {**hit, "lean": -4, "dip": 4, "feet": STEP}, -far, 0), (2, {"dip": 3, "lean": -1, "feet": STEP}, -far, 0), (1, {"feet": OFF, "still": 1}, -far // 2, 7), (2, {"dip": 3, "lean": 1}, 0, 0), (1, {"dip": 1}, 0, 0), (3, {}, 0, 0)]
    return dict(
        idle=[(14, {}, 0, 0), (4, {"dip": 1}, 0, 0), (18, {"dip": 1, "head": (0, 1)}, 0, 0), (4, {"dip": 1}, 0, 0), (8, {}, 0, 0)],
        move=[(4, {"lean": -2, "dip": 1, "feet": ((-4, 0), (3, 0))}, 0, 0), (4, {"lean": -2, "feet": ONE}, 0, 1), (4, {"lean": -2, "dip": 1, "feet": ((3, 0), (-4, 0))}, 0, 0), (4, {"lean": -2, "feet": OTHER}, 0, 1)],
        basic_1=basic(back, near), basic_2=basic(up, near), basic_3=basic(back, near + 4),
        skill=[(1, {**back, "lean": 2, "dip": 1}, 0, 0), (6, {**back, **deep}, 0, 0), *blow({}, {}, near + 4), (1, {**hit, "lean": -5, "dip": 3, "feet": STEP}, -near - 4, 0), *home(near + 4, 3, (2, {"dip": 2, "lean": 1}, 0, 0), (2, {}, 0, 0))],
        arts=[(2, {**up, "lean": 1, "dip": 1}, 0, 0), (7, {**up, **low}, 0, 0), (3, {**back, **deep}, 0, 0), (1, {**mid, "lean": -2, "feet": OFF}, -far // 2, 8), (1, {**hit, "lean": -6, "dip": 5, "feet": WIDE_STEP}, -far, 0),
              (5, {**hit, "lean": -6, "dip": 5, "feet": WIDE_STEP}, -far, 0), (3, {**hit, "lean": -4, "dip": 3, "feet": STEP}, -far, 0), (1, {"feet": OFF, "still": 1}, -far // 2, 6), (2, {"dip": 3, "lean": 1}, 0, 0), (1, {"dip": 1}, 0, 0), (4, {}, 0, 0)],
        true_arts=leap, super_arts=leap,
        cast=[(2, {"dip": 2, **back}, 0, 0), (5, {**back, "dip": 3, "lean": 2}, 0, 0), (1, {**up}, 0, 2), (12, {**high, "lean": -1}, 0, 0), (4, {**high, "dip": 1}, 0, 0), (1, {"dip": 2}, 0, 0), (5, {}, 0, 0)],
        hit=[(1, {"lean": 5, "dip": 1, "feet": OFF}, 5, 3), (3, {"lean": 5, "dip": 4, "feet": ((-2, 0), (2, 0))}, 9, 0), (1, {"lean": 2, "dip": 1, "feet": OFF}, 4, 2), (1, {"dip": 1}, 0, 0)],
        guard=[(1, {**back, "lean": 2, "dip": 2}, 0, 0), (7, {**back, "lean": 3, "dip": 4}, 0, 0)],
        victory=[(3, {"dip": 3}, 0, 0), (2, {**high, "feet": OFF}, 0, 9), (4, {**high, "feet": OFF}, 0, 14), (2, {**high, "feet": OFF}, 0, 7), (1, {**high, "dip": 4}, 0, 0),
                 (2, {**high, "dip": 2}, 0, 0), (4, {**high}, 0, 0), (6, {**high, "dip": 1}, 0, 0)],
        ko=[(1, {"lean": 5, "dip": 1, "feet": OFF}, 5, 5), (1, {"lean": 6, "feet": OFF}, 9, 12), (1, {"lies": .6}, 12, 22), (2, {"lies": .8}, 15, 9), (2, {"lies": 1}, 18, 0), (1, {"lies": 1}, 18, 4), (8, {"lies": 1}, 18, 0)],
        dazed=[(12, {"lean": 3, "dip": 4, "head": (0, 1)}, 0, 0), (12, {"lean": 3, "dip": 5, "head": (0, 2)}, 0, 0)])


staff = lambda back, hit, up=18: dict(back=dict(turn=-back), up=dict(turn=-back // 2, **{"raise": up}), mid=dict(turn=hit // 3), hit=dict(turn=hit), high={"raise": up, "turn": 0})
thrust = lambda back, hit, out: {**staff(back, hit), "mid": dict(turn=20), "hit": dict(turn=hit, **{"raise": out})}
WEAPONS = dict(u02=staff(14, 42), u05=thrust(14, 88, 26), u14=thrust(12, 88, 34), u15=staff(10, 44),
               u03=dict(back=dict(turn=-6), up=dict(turn=8), mid=dict(turn=180), hit=dict(turn=180), high=dict(turn=14)),
               u04=dict(step=10, back=dict(fist=20), up=dict(fist=10), mid=dict(fist=4), hit=dict(fist=-9), high=dict(fist=-6)),
               u07=dict(step=8, back=dict(shield=(12, -12)), up=dict(shield=(6, -12)), mid=dict(shield=(0, -10)), hit={}, high=dict(shield=(4, -12))),
               u08=dict(back=dict(ball=(10, -56)), up=dict(ball=(-6, -70)), mid=dict(ball=(-22, -48)), hit=dict(ball=(-42, -4)), high=dict(ball=(4, -72))),
               u10=dict(back=dict(slide=12), up=dict(slide=8), mid=dict(slide=4), hit=dict(slide=-3), high=dict(slide=10)))
LOOPS, HITS = dict(idle=1, move=1, victory=13, dazed=1), dict(basic_1=5, basic_2=5, basic_3=5, skill=9, arts=14, true_arts=18, super_arts=18)
STANDINS = ROOT / "client/Assets/Art/Effects/Resources/StandInEffects"


BOLT = "bolt"       # what flies from him to whom he strikes, of his own pixels. It points to the enemy, and its lowest row lies on the ground line
RIM = dict(light=(255, 240, 176), dark=(206, 160, 255), water=(160, 222, 255), fire=(255, 196, 120), earth=(206, 240, 160))
STRUCK_FOR = 4      # so many pictures of "hit" show his own drawing "struck", then he gets up
PLAY = "play"       # an action that nobody plays from its first picture to its last: the poses that the lines of "plays" name by their number


def frames(h):
    """For each action its pictures: the drawing, and the way of the feet."""
    drawn = {}
    def one(pose):
        pose = {k: v for k, v in pose.items() if k != "still"}; key = json.dumps(pose, sort_keys=True)
        if key not in drawn: drawn[key] = h.draw(pose)
        return drawn[key]
    by_name = {name: [(one(pose), x, up) for n, pose, x, up in rows for _ in range(n)] for name, rows in moves(h).items()}
    if (mine := h.drawing(poses.STRUCK)) is not None: by_name["hit"] = [(mine, x, up) if i < STRUCK_FOR else (a, x, up) for i, (a, x, up) in enumerate(by_name["hit"])]
    return {**by_name, PLAY: [(h.drawing(name) if h.drawing(name) is not None else h.rimmed(pose, one(pose)) if name in h.struck() else one(pose), 0, 0) for name, pose in used(h).items()], **({BOLT: [(h.bolt(), 0, 0)]} if plays.HEROES[h.unit].throws else {})}


def used(h):
    """The poses of his plays that some line shows, in their order."""
    shown = {k["pose"] for p in plays.plays(h.unit, SKILLS).values() for k in p.keys}; return {n: p for n, p in plays.HEROES[h.unit].all_poses().items() if n in shown}


def check(h, all_of_it):
    """The laws of this file. Raises in words."""
    marks = [(h.still[h.box(*b)], h.box(*b)) for b in h.keep]
    for name, rows in all_of_it.items():
        want = {"basic": 12, "skill": 20, "arts": 30, "true": 36, "super": 36, "hit": 6, "ko": 16, "idle": 48, "move": 16, "victory": 24}.get(name if name == "arts" else name.split("_")[0])
        if want and len(rows) != want: raise SystemExit(f"{h.unit} {name}: {len(rows)} pictures, not {want}")
        for i, (a, x, up) in enumerate(rows):
            if name == BOLT or name == PLAY and h.drawing(list(used(h))[i]) is not None or name == "hit" and i < STRUCK_FOR and h.drawing(poses.STRUCK) is not None: continue     # drawn anew: poses.py looks at those
            lies = name == "ko" and i > 1
            if not (find_lying(a, h, *marks[0]) if lies else find(a, *marks[0])): raise SystemExit(f"{h.unit} {name} {i + 1}: the face is another one")
            before = rows[i - 1] if i else None
            if name != PLAY and before and before[2] == up == 0 and before[1] != x: raise SystemExit(f"{h.unit} {name} {i + 1}: he slides from {before[1]} to {x}")


def find_lying(a, h, face, box):
    x, y = h.lain(box[1].start, box[0].stop - 1); f = np.rot90(face, -1); solid = f[..., 3] > 0
    return (a[y:y + f.shape[0], x:x + f.shape[1]][solid] == f[solid]).all()


def find(a, face, box):
    """The face of the still, whole, somewhere near its place."""
    h, w = face.shape[:2]; solid = face[..., 3] > 0; y, x = box[0].start, box[1].start
    return any((a[y + dy:y + dy + h, x + dx:x + dx + w][solid] == face[solid]).all() for dy in range(0, 24) for dx in range(-8, 9))


def pack(h, all_of_it, out):
    """As tools/art/post/artpost/pack.py does it: trimmed, each picture once, in rows; and the file that the frame player reads."""
    cuts, seen, sprites = [], {}, {}
    for name, rows in all_of_it.items():
        sprites[name] = []
        for a, x, up in rows:
            ys, xs = np.nonzero(a[..., 3]); y0, y1, x0, x1 = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1; cut = a[y0:y1, x0:x1]; key = (cut.shape, cut.tobytes())
            if key not in seen: seen[key] = len(cuts); cuts.append(cut)
            sprites[name].append((seen[key], int(x0 + x), int(y0 - up)))
    place, rows, width = {}, [], 1020                    # each goes into the first row that has room for it, the tall ones first
    for i in sorted(range(len(cuts)), key=lambda i: (-cuts[i].shape[0], -cuts[i].shape[1], i)):
        hh, ww = cuts[i].shape[0] + 2 * EDGE, cuts[i].shape[1] + 2 * EDGE
        row = next((r for r in rows if r[0] + ww <= width), None)
        if row is None: row = [0, sum(r[2] for r in rows), hh]; rows.append(row)
        place[i] = (row[0] + EDGE, row[1] + EDGE); row[0] += ww
    high = sum(r[2] for r in rows)
    sheet = np.zeros((-(-high // 12) * 12, width, 4), "u1")
    for i, (px, py) in place.items(): sheet[py:py + cuts[i].shape[0], px:px + cuts[i].shape[1]] = cuts[i]
    if sheet.shape[0] > 2040: raise SystemExit(f"{h.unit}: the atlas is {sheet.shape[0]} high")
    out.mkdir(parents=True, exist_ok=True); Image.fromarray(sheet).save(out / "atlas_0.png", optimize=True)
    lent = json.loads((STANDINS / h.element / "animation.json").read_text()); tip = tips(h)
    doc = {"unit": h.unit, "fps": 24, "pixels": True, "pivot": list(FOOT), "frame_size": [WIDE, HIGH], "atlases": [{"file": "atlas_0.png", "size": [width, sheet.shape[0]]}], "anchors": {"weapon": tip}, "actions": {}}
    for name, rows in all_of_it.items():
        doc["actions"][name] = {"frames": len(rows), "loop": name in LOOPS, **({"loop_from": LOOPS[name]} if LOOPS.get(name, 1) > 1 else {}), "hits": [HITS[name]] if name in HITS else [],
                                "effects": lent["actions"].get(name, {}).get("effects", []), "path": [[x, up] for _, x, up in rows], "shade": [h.under_him(name, i) for i in range(len(rows))],
                                "sprites": [dict(atlas=0, rect=[*place[i], cuts[i].shape[1], cuts[i].shape[0]], offset=[x, y]) for i, x, y in sprites[name]]}
    number = {n: i + 1 for i, n in enumerate(used(h))}; doc["plays"] = {name: plays.words(p, number, h.bolt_from) for name, p in h.plays().items()}
    doc["shapes"] = [{"outline": outline(a)} for a, _, _ in all_of_it[PLAY]]
    text = json.dumps(doc, separators=(",", ":")); (out / "animation.json").write_text(text.replace('"actions":{', '"actions":{\n').replace("]},\"", "]},\n\"").replace('"plays":{', '"plays":{\n') + "\n")
    papers = out / "asset.json"; before = json.loads(papers.read_text()) if papers.exists() else {}; bought = [f for f in sorted((poses.HOME / h.unit / "poses").glob("*.png"))]
    ours = {"about": "One record for the folder (law 8). He moves by code until his own drawings are bought (T-212).", "tool": "art-src/units/by_code.py " + h.unit,
        "sources": f"art-src/units/{h.unit}/still/pixels/pixels.png, asset.json there: model, prompt, date, terms, cost. The figure the founder approved. No model and no paid picture here", "still": summed(ROOT / f"art-src/units/{h.unit}/still/pixels/pixels.png"),
        "licence": "ours", "changed_by_a_person": "nothing", "animation": summed(out / "animation.json"), "atlas": summed(out / "atlas_0.png")}
    if bought: ours.update(about="One record for the folder (law 8). He moves by code, with drawings of his own in some poses (T-212, T-260).", sources=ours["sources"].replace(" No model and no paid picture here", f" The drawings: art-src/units/{h.unit}/poses, bought, with their papers in asset.json there"), drawings={f.stem: summed(f) for f in bought})
    # What others wrote down for this folder stays: the showcases of T-217.
    papers.write_text(json.dumps({**ours, **{k: v for k, v in before.items() if k not in ours and k != "drawings"}}, indent=2) + "\n")
    return len(cuts), sheet.shape


def outline(a):
    """The points of a pose that lie outermost, x and y from his soles, y up: how low he reaches when he leans (PlaySheet.LiftOf)."""
    points = set()
    for y in np.nonzero(a[..., 3].any(1))[0]:
        xs = np.nonzero(a[y, :, 3])[0]
        for x in (int(xs[0]), int(xs[-1]) + 1): points |= {(x - FOOT[0], FOOT[1] - int(y)), (x - FOOT[0], FOOT[1] - int(y) - 1)}
    def half(row):
        kept = []
        for p in row:
            while len(kept) > 1 and (kept[-1][0] - kept[-2][0]) * (p[1] - kept[-2][1]) - (kept[-1][1] - kept[-2][1]) * (p[0] - kept[-2][0]) <= 0: kept.pop()
            kept.append(p)
        return kept[:-1]
    row = sorted(points); return [list(p) for p in half(row) + half(row[::-1])]


def summed(file): return hashlib.sha256(file.read_bytes()).hexdigest()


def tips(h):
    """Where the light of a spell begins: the foremost of what he fights with, in the still."""
    a = h.still[..., 3] > 0; x = int(np.nonzero(a.any(0))[0].min()) + 6; return [x, int(np.nonzero(a[:, x])[0].mean())]


def on_ground(a, x, up, wide=300, high=300, ground=(112, 122, 116, 255)):
    im = Image.new("RGBA", (wide, high), ground); layer = Image.new("RGBA", (wide, high))
    layer.paste(Image.fromarray(a), (wide // 2 + 20 - FOOT[0] + x, high - 30 - FOOT[1] - up)); im.alpha_composite(layer); return im


if __name__ == "__main__":
    words = sys.argv[1:]; look, into, home = (Path(words.pop(words.index(w) + 1)) if w in words else None for w in ("--look", "--into", "--home")); units = [w for w in words if w in HEROES] or list(HEROES)
    if home: poses.HOME = home
    for unit in units:
        h = HEROES[unit](unit); poses.check(h); all_of_it = frames(h); check(h, all_of_it); n, size = pack(h, all_of_it, (into or ROOT / "client/Assets/Art/Units") / unit)
        print(f"{unit}: {n} drawings, atlas {size[1]} x {size[0]}, {size[0] * size[1] * 4 / 1048576:.1f} MB")
        if look:
            look.mkdir(parents=True, exist_ok=True); sheet = Image.new("RGB", (300 * 8, 0 + 300 * 9)); k = 0
            for name in ("idle", "basic_1", "basic_2", "arts", "true_arts", "cast", "hit", "victory", "ko", "move", "dazed"):
                last = None
                for a, x, up in all_of_it[name]:
                    if last is not None and a is last[0] and (x, up) == last[1:]: continue
                    last = (a, x, up)
                    if k < 72: sheet.paste(on_ground(a, x, up).convert("RGB"), (k % 8 * 300, k // 8 * 300)); k += 1
            sheet.save(look / f"{unit}.png")
