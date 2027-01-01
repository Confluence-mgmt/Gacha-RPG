"""The way and the rhythm of each hero who moves by code (T-259): what he shows when, where he is then, how he leans. by_code.py draws the pictures and writes it all into animation.json.

One hero is one class at the end of this file. Has he got drawings of his own, his class goes, and nothing else changes: then by_code.py does not write him any more.

Ticks are those of the fight, 30 a second. Pixels are those of the art, 540 for the width of the glass. x below 0 is to the enemy. way: 0 is his place, 1 the near edge of whom he strikes, 2 the
far edge; x is added to it. So he lands on a hound and on a giant. The app lays it all on the place that the fight gives him, and keeps him inside the glass.

Grammar of a blow (docs/ABILITIES.md, docs/MOTION.md): a held wind-up, one quick way with after-images, the picture of the blow in the tick of the hit, one picture too far, back a little, and a hold.
Two blows in a row never look the same: another picture, another side, another lean."""
import math
OFF, STEP, WIDE = ((-2, 2), (2, 1)), ((-3, 0), (2, 0)), ((-4, 0), (3, 0))
A_STEP = (((-4, 0), (3, 0)), ((0, 4), (0, 0)), ((3, 0), (-4, 0)), ((0, 0), (0, 4)))
SLOTS = dict(basic_1="basic", basic_2="basic", basic_3="basic", skill="skill", arts="arts", true_arts="true", super_arts="super")
GLASS = 540


class Play:
    """The lines of one ability. Each: from tick `at` he shows `pose` and goes to (way, x, up) in `go` ticks."""
    def __init__(self, hero, hits, lasts, holds=False): self.holds = holds; self.hero, self.hits, self.lasts, self.keys, self.bolts, self.struck = hero, list(hits), lasts, [], [], set()

    def key(self, at, pose, hangs=False, **to):
        while self.keys and self.keys[-1].get("hangs") and self.keys[-1]["at"] > at: self.keys.pop()        # he was to rest, but there is something to do
        last = self.keys[-1] if self.keys else {}
        line = dict(at=round(at, 2), pose=pose, way=last.get("way", 0), x=last.get("x", 0), up=last.get("up", 0), flip=last.get("flip", 0), rot=0, go=0, ghosts=0, arc=0, ease="out", wide=1, high=1)
        line.update(to)
        if last and line["at"] < last["at"]: raise SystemExit(f"{self.hero}: a line at {line['at']} after one at {last['at']}")
        if last and last["at"] + last["go"] > line["at"]: last["go"] = round(line["at"] - last["at"], 2)      # the next one takes over where he is meant to be
        far = (line["way"], line["x"]) != (last.get("way", 0), last.get("x", 0))
        if far and line["up"] == last.get("up", 0) == 0 and not line["arc"] and not to.get("run") and line["go"] > 0: line["arc"] = 8       # whoever stands does not slide: he hops
        self.keys.append({**{k: v for k, v in line.items() if k not in ("run", "hangs")}, **({"hangs": 1} if hangs else {})})
        return self

    def run(self, at, go, **to):
        """Heavy ones never hop: steps, as many as the way is long."""
        start = {k: (self.keys[-1] if self.keys else {}).get(k, 0) for k in ("way", "x")}; end = {**start, **{k: v for k, v in to.items() if k in start}}; n = max(2, round(go / 2)); rest = {k: v for k, v in to.items() if k not in start}
        for i in range(n): self.key(at + go * i / n, f"step_{i % 4}", go=go / n, ease="even", run=1, **{k: round(start[k] + (end[k] - start[k]) * (i + 1) / n, 3) for k in start}, **rest)
        return self

    def throw(self, at, go, pose, to="enemy"):
        """Something of light leaves him, out of this pose, and is there after `go` ticks. to: "enemy", or "up": over all of them."""
        self.bolts.append(dict(at=round(at, 2), go=go, pose=pose, to=to)); return self

    def blow(self, i, wind, mid, hit, before, there, over=(-7, 0), hold=None, ghosts=4, quick=4, wind_up=None, still=0):
        """Blow i. before: where he gathers; there: where it lands. over: one picture too far. hold: what he shows when he hangs there, until the next one."""
        there = {"up": 0, **there}; t, prev = self.hits[i], self.hits[i - 1] if i else 0; gap = t - prev
        # Who runs through the enemy strikes in the middle of him and comes out behind: a blow that lands past him would hit the air.
        through = None
        if (there.get("way"), bool(there.get("flip", before.get("flip", self.keys[-1]["flip"] if self.keys else 0)))) in ((2, False), (1, True)): through, there = dict(way=there["way"], x=there["x"]), {**there, "way": 1.5, "x": 0}
        s = min(quick, max(1.5, gap * .3)); w = wind_up if wind_up is not None else min(9, max(2, gap * .38)); begin = max(prev + 1.5 if i else 0, t - s - w, min(t - s - 1, self.keys[-1]["at"] + 1) if self.keys and not self.keys[-1].get("hangs") else 0)
        self.struck |= {mid, hit}
        if wind: self.key(begin, wind, **{"go": (t - s - begin) * .8, **before})
        self.key(t - s, mid, go=s, ghosts=ghosts, **{"wide": 1.08, "high": .95, **there})
        self.key(t, hit, go=0, **{**there, "arc": 0, "wide": 1.05, "high": .96})
        x, up = there.get("x", 0), there.get("up", 0); there = {k: v for k, v in there.items() if k not in ("arc", "wide", "high", "ease", "run")}
        ahead = -1 if there.get("flip") else 1
        rests = (self.hits[i + 1] if i + 1 < len(self.hits) else self.lasts) - t
        if through:
            self.key(t + 1, hit, go=2.5, run=1, ghosts=ghosts, **{**there, **through})
            if rests >= 12 and hold: self.key(t + 5, hold, hangs=True, **{**there, **through, "rot": there.get("rot", 0) * .5})
            return self
        self.key(t + 1, hit, go=1, run=1, **{**there, "x": x + over[0] * ahead, "up": max(0, up + over[1])})
        self.key(t + 2, hit, hangs=True, go=min(3, rests * .3), run=1, **{**there, "x": x + over[0] * ahead * .3, "up": max(0, up + over[1] * .3)})
        if rests >= 12 and hold: self.key(t + 5, hold, hangs=True, go=min(8, rests * .4), run=1, **{**there, "x": x - over[0] * ahead * .2, "up": max(0, up - 4 if up else 0), "rot": there.get("rot", 0) * .5, "ease": "even"})
        return self

    def home(self, pose="hop", land="land", arc=26, hold=.34, ease="both"):
        t = self.hits[-1] if self.hits else self.keys[-1]["at"]; rest = self.lasts - t; go = rest * .46
        if self.holds and rest > 3: go = rest * .32; hold = max(hold, min(hold + .18, (rest - max(1, rest * .1) - go) / rest - .06))       # a real drawing of the blow stands longer, and he is home as soon as before
        self.key(t + rest * hold, pose, way=0, x=0, up=0, flip=0, go=go, arc=arc, ease=ease)
        self.key(t + rest * hold + go, land, way=0, x=0, up=0, wide=1.05, high=.94); self.key(self.lasts - max(1, rest * .1), "still")
        return self


class Hero:
    final_as = None     # which drawing the last blow of the Super shows as long as "final" is not drawn
    throws = False      # a thing of light flies to whom he strikes, and is there with the hit
    """poses: what by_code.py draws. arts(), ...: fill a Play."""
    poses = {}
    common = dict(still={}, land=dict(dip=5, lean=1, feet=WIDE), hop=dict(feet=OFF, lean=1), coil=dict(dip=5, lean=6))

    @classmethod
    def all_poses(cls): return {**cls.common, **cls.poses}


class Rusk(Hero):
    """A brawler: two gauntlets and a mane. Rushes, uppercuts, throws himself over the enemy and comes down with all his weight."""
    final_as = "deep"
    poses = dict(wind=dict(fist=20, lean=4, dip=3), coil=dict(fist=24, lean=8, dip=6, feet=STEP), air=dict(fist=16, lean=3, feet=OFF), rush=dict(fist=8, lean=-6, feet=OFF), jab=dict(fist=-9, lean=-5, dip=3, feet=STEP),
                 deep=dict(fist=-9, lean=-8, dip=6, feet=WIDE), up=dict(fist=-7, lean=-1, feet=OFF), dive=dict(fist=-9, lean=-6, feet=OFF), roar=dict(fist=12, lean=-3, dip=2), low=dict(fist=-4, lean=-6, dip=5, feet=WIDE), final=dict(fist=-9, lean=-8, dip=6, feet=WIDE))

    def basic_1(p): p.blow(0, "wind", "rush", "jab", dict(x=10), dict(way=1, x=26)).home(arc=12)
    def basic_2(p): p.blow(0, "coil", "rush", "up", dict(x=6), dict(way=1, x=22, up=20, rot=-14), (-3, 8)).home(arc=6)
    def basic_3(p): p.blow(0, "air", "dive", "jab", dict(x=14, up=34, rot=-8, go=5), dict(way=1, x=20, rot=4), (-9, 0)).home(arc=14)

    def skill(p):
        p.key(0, "wind", x=24, go=5).key(6, "coil", x=44, go=6, rot=-4, wide=1.05, high=.93).key(14, "air", x=30, up=104, go=6, rot=-10, ghosts=3).key(21, "air", x=18, up=112, go=5, rot=-16, ease="even")
        p.blow(0, None, "dive", "deep", {}, dict(way=1, x=12, rot=8), (-14, 0), "deep", quick=4).home()

    def arts(p):
        p.key(0, "coil", x=18, go=3).key(4, "air", x=60, go=7, arc=34).key(11, "coil", x=64, wide=1.05, high=.93).key(13, "roar", rot=-6).key(18, "coil", x=72, go=5, rot=6)
        p.blow(0, None, "rush", "jab", {}, dict(way=1, x=20, rot=8), (-12, 0), "low", quick=5)
        p.blow(1, "coil", "rush", "up", dict(way=2, x=-26, flip=1, go=5, arc=40), dict(way=1.6, x=-20, up=74, flip=1, rot=-18), (-4, 14), "air")
        p.blow(2, "air", "dive", "deep", dict(way=1, x=30, up=128, flip=0, rot=-24, go=7), dict(way=1, x=6, rot=10), (-12, 0), "low", quick=4).home(arc=40)

    def true_arts(p):
        p.key(0, "coil", x=20, go=4).key(5, "roar", rot=-8, high=1.06).key(12, "coil", x=34, go=4, rot=5).key(17, "air", x=10, up=120, go=8, rot=-12, ghosts=3).key(26, "air", x=0, up=128, go=9, rot=-22, ease="even")
        p.blow(0, None, "dive", "deep", {}, dict(way=2, x=-10, rot=16), (-16, 0), "low", quick=5)
        p.key(46, "air", way=2, x=-40, up=150, go=7, flip=1, rot=-4, ghosts=3, arc=20)
        p.blow(1, "air", "dive", "jab", dict(way=1.6, x=0, up=176, flip=1, rot=-30, go=6), dict(way=1, x=24, flip=1, rot=14), (-12, 0), "roar", wind_up=7).home(arc=46)

    def super_arts(p):
        p.key(0, "roar", x=14, go=3, rot=-8, high=1.06).key(8, "coil", x=70, go=6, rot=6).key(14, "coil", x=80, go=5, ease="even", rot=8)
        p.blow(0, None, "rush", "jab", {}, dict(way=2, x=-16, rot=10), (-12, 0), "low", quick=5)
        p.blow(1, "coil", "rush", "deep", dict(way=2, x=-50, flip=1, go=5), dict(way=1, x=16, flip=1, rot=8), (-12, 0), "low", quick=5)
        p.blow(2, "coil", "rush", "up", dict(way=1, x=40, flip=0, go=5), dict(way=1, x=10, up=84, rot=-18), (-4, 14), "air")
        p.blow(3, "air", "dive", "deep", dict(way=1.5, x=0, up=140, flip=0, rot=-26), dict(way=2, x=-20, rot=14), (-10, 0), "low")
        p.blow(4, "coil", "rush", "up", dict(way=2, x=-34, flip=1), dict(way=1.5, x=0, up=96, flip=1, rot=-18), (-4, 16))
        p.key(112, "air", up=110, go=2, flip=1, rot=-6).key(114, "air", way=1.3, x=0, out="up", go=5, ghosts=4, high=1.1, wide=.95, ease="in").key(122, "air", way=1, x=6, out="up", flip=0)
        p.blow(5, None, "dive", "final", {}, dict(way=1, x=6, rot=12), (-10, 0), "final", quick=5).home(arc=50)


class Oriel(Hero):
    """A healer with a staff of light. She never strikes with her hands: she floats, sways, and the light obeys the staff. Under her robe only the tips of her shoes are seen in the air."""
    final_as = "raised"
    throws = True
    poses = dict(raised={"raise": 18, "turn": 0, "feet": OFF, "dip": 5}, back=dict(turn=-22, feet=OFF, dip=5, lean=2), lean=dict(turn=-10, feet=OFF, dip=5, lean=-2), over=dict(turn=32, feet=OFF, dip=5, **{"raise": 10}), point=dict(turn=38, feet=OFF, dip=5, **{"raise": 12}), far=dict(turn=46, lean=-4, feet=OFF, dip=5, **{"raise": 6}),
                 half=dict(turn=18, feet=OFF, dip=5), high={"raise": 30, "turn": 14, "feet": OFF, "dip": 5, "lean": -1}, bow=dict(turn=-14, dip=5, lean=3), float=dict(feet=OFF, dip=5, head=(0, 1)), final={"raise": 18, "turn": 0, "feet": OFF, "dip": 5})

    def basic_1(p): p.blow(0, "back", "half", "point", dict(x=4, up=14), dict(x=-16, up=27, rot=4), (-5, 0), ghosts=2).home("float", arc=0)
    def basic_2(p): p.blow(0, "back", "half", "far", dict(x=16, up=6, rot=-6), dict(x=-14, up=34, rot=-3), (-4, 3), ghosts=2).home("float", arc=0)
    def basic_3(p): p.blow(0, "raised", "half", "far", dict(x=8, up=32, rot=-5), dict(x=-30, up=22, rot=8), (-6, 0), ghosts=2).home("float", arc=0)

    def skill(p):       # a gift, in the middle of the time
        p.key(0, "bow", x=2, go=3).key(5, "back", x=4, up=58, go=8, ghosts=3, rot=-4).key(13, "raised", x=-6, up=66, go=7, ease="even", rot=3).key(20, "high", x=-10, up=78, go=3, wide=.96, high=1.06)
        p.throw(20.5, 5, "high", "up").key(24, "high", up=72, go=9, ease="even").key(33, "float", x=0, up=0, go=9, ease="both").key(42, "land").key(44, "still")

    def arts(p):        # a gift for all: up over the heads, a slow turn of the staff, the light opens in the middle, and she glides along above them
        p.key(0, "bow", x=4, go=4).key(6, "back", x=14, up=84, go=7, ghosts=4, rot=-6).key(13, "float", x=20, up=92, go=6, ease="even", rot=-3).key(19, "lean", x=-20, up=112, go=7, ease="both", rot=6).key(27, "over", x=-50, up=104, go=6, ease="both", rot=3)
        p.key(34, "raised", x=-56, up=92, go=4, rot=-3).key(38.5, "raised", x=-56, up=124, go=1.5, ghosts=3).key(40, "high", x=-56, up=132, go=3, high=1.07, wide=.95).key(44, "high", x=-60, up=124, go=8, ease="even")
        p.throw(38.5, 4, "raised", "up").throw(42.5, 4, "high", "up").throw(46.5, 4, "high", "up").key(52, "lean", x=-10, up=112, go=9, ease="both", rot=-5).key(61, "float", x=8, up=70, go=6, ease="both", rot=-3).key(67, "float", x=0, up=0, go=9, ease="both").key(76, "land").key(79, "still")

    def true_arts(p):
        p.key(0, "bow", x=4, go=4).key(6, "back", x=20, up=110, go=8, ghosts=4, rot=-8).key(15, "raised", x=30, up=126, go=8, ease="even", rot=-4)
        p.blow(0, "back", "half", "point", dict(x=36, up=122, rot=-8), dict(x=-50, up=112, rot=7), (-8, 0), ghosts=3)
        p.blow(1, "raised", "over", "high", dict(x=-80, up=100, rot=-4), dict(x=-130, up=150, rot=-8), (0, 10), ghosts=3)
        p.blow(2, "back", "half", "far", dict(x=-150, up=140, rot=8), dict(x=-70, up=96, flip=0, rot=9), (-9, 0), ghosts=3)
        p.blow(3, "raised", "over", "high", dict(x=-20, up=120, rot=5), dict(x=-10, up=164, rot=-5), (0, 12), "raised", ghosts=4).home("float", arc=0)

    def super_arts(p):  # circles over the field, each round higher, then she is light, and comes down with it
        p.key(0, "bow", x=4, go=5).key(8, "back", x=16, up=90, go=8, ghosts=4, rot=-7).key(17, "raised", x=24, up=104, go=10, ease="even", rot=-3)
        way = (("back", "half", "point", -60, 92, 8), ("raised", "over", "high", -130, 134, -7), ("back", "half", "far", -170, 104, 9), ("lean", "over", "raised", -110, 150, 5), ("back", "half", "point", -30, 124, 7), ("raised", "over", "high", 10, 164, -8), ("lean", "half", "far", -50, 140, 9))
        for i, (w, m, s, x, up, rot) in enumerate(way): p.blow(i, w, m, s, dict(x=x + 24, up=up + 12, rot=-rot), dict(x=x, up=up, rot=rot), (-7, 0) if s != "high" else (0, 9), ghosts=3)
        p.key(112, "raised", x=-60, up=150, go=2, rot=0).key(114, "high", x=-60, out="up", go=5, ghosts=4, ease="in", high=1.1, wide=.94).key(122, "high", x=-80, out="up")
        p.blow(7, None, "high", "final", {}, dict(x=-80, up=70), (0, -10), "final", quick=5).home("float", arc=0)


class Maren(Hero):
    """Water: she rises on a wave that lifts and drops her, the lantern swings out in arcs, and the last blow is a jet. Goes as soon as her own drawings are in (T-240, T-253)."""
    poses = dict(back=dict(turn=-30, lean=2, feet=OFF), up=dict(turn=-10, feet=OFF, **{"raise": 16}), over=dict(turn=18, feet=OFF, **{"raise": 10}), swing=dict(turn=52, feet=OFF, lean=-2), jet=dict(turn=78, lean=-4, feet=OFF, **{"raise": 20}), low=dict(turn=64, lean=-3, feet=OFF),
                 high={"raise": 26, "turn": 4, "feet": OFF}, bow=dict(turn=-16, dip=5, lean=3), float=dict(feet=OFF), coil=dict(turn=-34, dip=4, lean=5))

    def basic_1(p): p.blow(0, "coil", "over", "swing", dict(x=14), dict(x=-30, up=20, rot=5), ghosts=3).home("float", arc=6)
    def basic_2(p): p.blow(0, "low", "over", "high", dict(x=12, up=4), dict(x=-26, up=38, rot=-7), (0, 7), ghosts=3).home("float", arc=0)
    def basic_3(p): p.blow(0, "up", "swing", "jet", dict(x=12, up=14, rot=-6), dict(x=-26, up=6, rot=7), ghosts=3).home("float", arc=4)

    def skill(p):
        p.key(0, "bow", x=6, go=4).key(5, "up", x=10, up=56, go=5, ghosts=3, rot=-5)
        p.blow(0, "back", "over", "swing", dict(x=14, up=62, rot=-7), dict(x=-26, up=44, rot=7), ghosts=3)
        p.blow(1, "low", "over", "high", dict(x=-34, up=40, rot=6), dict(x=-50, up=82, rot=-8), (0, 8), ghosts=3)
        p.blow(2, "back", "swing", "jet", dict(x=-20, up=70, rot=-7), dict(x=-62, up=52, rot=9), ghosts=3).home("float", arc=10)

    def arts(p):
        p.key(0, "bow", x=8, go=4).key(5, "up", x=18, up=92, go=6, ghosts=4, rot=-7).key(12, "back", x=24, up=80, go=6, ease="both", rot=-9)
        p.blow(0, None, "over", "swing", {}, dict(x=-40, up=64, rot=8), ghosts=3)
        p.blow(1, "low", "over", "high", dict(x=-50, up=58, rot=7), dict(x=-76, up=116, rot=-9), (0, 9), ghosts=3)
        p.blow(2, "back", "over", "low", dict(x=-56, up=104, rot=-9), dict(x=-110, up=72, rot=10), ghosts=3)
        p.blow(3, "low", "over", "up", dict(x=-100, up=66, rot=8), dict(x=-70, up=124, rot=-7), (0, 9), ghosts=3)
        p.blow(4, "back", "swing", "jet", dict(x=-30, up=112, rot=-10), dict(x=-96, up=78, rot=10), (-12, 0), "low", ghosts=4).home("float", arc=16)

    def true_arts(p):
        p.key(0, "bow", x=8, go=4).key(5, "up", x=24, up=124, go=8, ghosts=4, rot=-8).key(14, "back", x=34, up=112, go=7, ease="both", rot=-10)
        p.blow(0, None, "over", "swing", {}, dict(x=-90, up=80, rot=11), ghosts=4)
        p.blow(1, "low", "over", "high", dict(x=-130, up=74, rot=8), dict(x=-170, up=150, rot=-9), (0, 10), ghosts=3)
        p.blow(2, "back", "over", "low", dict(x=-150, up=150, rot=7), dict(x=-60, up=96, rot=-10), (9, 0), ghosts=4)
        p.blow(3, "low", "over", "up", dict(x=-20, up=90, rot=-6), dict(x=10, up=156, rot=8), (0, 9), ghosts=3)
        p.blow(4, "back", "swing", "jet", dict(x=30, up=150, rot=-12), dict(x=-70, up=92, rot=12), (-14, 0), "low", ghosts=4).home("float", arc=16)

    def super_arts(p):
        p.key(0, "bow", x=8, go=5).key(7, "up", x=20, up=96, go=8, ghosts=4, rot=-7).key(16, "back", x=30, up=84, go=8, ease="both", rot=-10)
        way = (("swing", -50, 66, 9), ("high", -96, 120, -9), ("low", -150, 76, 11), ("up", -176, 138, -8), ("jet", -120, 90, 11), ("high", -60, 148, -9), ("swing", -16, 96, 10))
        for i, (s, x, up, rot) in enumerate(way): p.blow(i, None if not i else "low" if rot < 0 else "back", "over", s, dict(x=x + 20, up=up + (-10 if rot < 0 else 14), rot=-rot * .8), dict(x=x, up=up, rot=rot), (-8, 0) if rot > 0 else (0, 9), ghosts=3)
        p.blow(7, "low", "over", "high", dict(x=-30, up=90, rot=8), dict(x=-50, up=150, rot=0), (0, 12), ghosts=3)
        p.key(116, "high", x=-60, out="up", go=4, ghosts=4, ease="in", high=1.1, wide=.94).key(122, "high", x=-90, out="up")
        p.blow(8, None, "swing", "jet", {}, dict(x=-90, up=58, rot=12), (-12, 0), "low", quick=5).home("float", arc=12)


class Veska(Hero):
    """Short, hard, single cuts with a sword as long as she is. She is gone and stands on the other side: no bow, no flourish, every way is a straight line."""
    poses = dict(draw=dict(turn=-6, lean=5, dip=4), high=dict(turn=58, lean=3, feet=OFF), top=dict(turn=100, feet=OFF, lean=1), cut=dict(turn=168, lean=-5, dip=3, feet=STEP), low=dict(turn=186, lean=-7, dip=6, feet=WIDE), rise=dict(turn=128, lean=-1, feet=OFF), dash=dict(turn=14, lean=-6, feet=OFF),
                 thrust=dict(turn=180, lean=-7, dip=3, feet=WIDE), back=dict(turn=30, lean=-3, dip=3, feet=STEP), fall=dict(turn=180, feet=OFF, lean=-3))

    def basic_1(p): p.blow(0, "draw", "top", "cut", dict(x=8), dict(way=1, x=44)).home(arc=10)
    def basic_2(p): p.blow(0, "low", "cut", "rise", dict(x=5), dict(way=1, x=38, up=12, rot=-7), (-2, 7)).home(arc=6)
    def basic_3(p): p.blow(0, "high", "dash", "thrust", dict(x=18), dict(way=1, x=46, rot=4), (-10, 0)).home(arc=10)

    def skill(p):
        p.key(0, "draw", x=16, go=5)
        p.blow(0, None, "dash", "cut", {}, dict(way=2, x=-34, rot=6), (-10, 0), "back", quick=3)
        p.blow(1, "draw", "top", "low", dict(way=2, x=-52, flip=1, go=4), dict(way=1, x=30, flip=1, rot=8), (-12, 0), "back", quick=3).home(arc=16)

    def arts(p):
        p.key(0, "draw", x=12, go=4).key(8, "draw", x=54, go=5).key(13, "draw", x=60, go=6, ease="even", rot=4)
        p.blow(0, None, "dash", "thrust", {}, dict(way=2, x=-40, rot=7), (-12, 0), quick=3)
        p.blow(1, "low", "cut", "rise", dict(way=2, x=-46, flip=1, go=2), dict(way=1.5, x=0, up=60, flip=1, rot=-10), (-3, 9), quick=3)
        p.blow(2, "high", "top", "cut", dict(way=1, x=40, up=52, flip=0, rot=-8), dict(way=2, x=-36, up=0, rot=8), (-10, 0), quick=3)
        p.blow(3, "draw", "dash", "thrust", dict(way=2, x=-52, flip=1, go=2), dict(way=1, x=44, flip=1, rot=7), (-12, 0), quick=3)
        p.blow(4, "high", "top", "low", dict(way=1, x=60, up=96, flip=0, rot=-14, go=4), dict(way=1, x=22, rot=10), (-9, 0), "low", quick=3).home(arc=24)

    def true_arts(p):
        p.key(0, "draw", x=14, go=4).key(8, "draw", x=72, go=6).key(15, "draw", x=78, go=7, ease="even", rot=5)
        p.blow(0, None, "dash", "cut", {}, dict(way=2, x=-50, rot=8), (-14, 0), quick=3)
        p.blow(1, "low", "cut", "rise", dict(way=2, x=-40, flip=1, go=3), dict(way=1, x=20, up=90, flip=1, rot=-12), (-4, 10), quick=3)
        p.blow(2, "high", "dash", "thrust", dict(way=1, x=50, up=120, flip=0, rot=16), dict(way=2, x=-30, up=12, rot=20), (-10, -4), quick=3)
        p.key(50, "draw", way=2, x=-44, up=0, flip=1, go=3).key(54, "top", way=1.5, x=0, up=168, go=5, ghosts=4, flip=1)
        p.blow(3, "fall", "fall", "low", dict(way=1, x=36, up=182, flip=0, rot=-30, go=3), dict(way=1, x=26, rot=6), (-8, 0), "low", quick=3, wind_up=3).home(arc=30)

    def super_arts(p):
        p.key(0, "draw", x=60, go=6).key(8, "draw", x=70, go=8, ease="even", rot=5)
        way = (("dash", "thrust", 2, -40, 0, 0, 7), ("cut", "rise", 1.5, 0, 66, 1, -12), ("top", "cut", 1, 34, 0, 1, 7), ("dash", "thrust", 2, -30, 0, 0, 8), ("cut", "rise", 1, 30, 84, 1, -12), ("top", "low", 2, -34, 0, 0, 12),
               ("dash", "thrust", 1, 40, 0, 1, 8), ("cut", "rise", 1.5, 0, 92, 0, -12), ("top", "cut", 2, -36, 0, 0, 10), ("dash", "thrust", 1, 44, 0, 1, 9))
        for i, (m, s, w, x, up, flip, rot) in enumerate(way): p.blow(i, None if not i else "low" if s == "rise" else "high" if s in ("cut", "low") else "draw", m, s, dict(flip=flip, go=2), dict(way=w, x=x, up=up, flip=flip, rot=rot), (-10, 0) if not up else (-3, 8), quick=3)
        p.key(114, "draw", flip=0, go=2).key(117, "top", way=1.3, x=0, out="up", go=4, ghosts=4, high=1.08, wide=.95, ease="in").key(123, "fall", way=1, x=24, out="up", rot=-20)
        p.blow(10, None, "fall", "low", {}, dict(way=1, x=24, rot=8), (-6, 0), "low", quick=5).home(arc=34)


class Dorrin(Hero):
    """Huge and heavy, behind a wall of stone. He never hops: he stamps, gathers, and runs through them. The ground gives way, not he."""
    final_as = "slam"
    poses = dict(brace=dict(shield=(12, -8), lean=5, dip=4), wall=dict(shield=(4, -4), lean=-3, dip=5, feet=WIDE), bash=dict(shield=(0, -6), lean=-7, dip=5, feet=WIDE), lift=dict(shield=(4, -24), lean=4, dip=2), high=dict(shield=(4, -26), lean=-2), slam=dict(shield=(1, 2), lean=-7, dip=7, feet=WIDE), push=dict(shield=(0, -14), lean=-5, dip=3, feet=STEP), final=dict(shield=(1, 2), lean=-7, dip=7, feet=WIDE),
                 rest=dict(shield=(2, 0), lean=-2, dip=4, feet=STEP), land=dict(shield=(4, 0), lean=1, dip=4, feet=STEP), **{f"step_{i}": dict(shield=(0, -6 - i % 2 * 2), lean=-5, dip=2 - i % 2, feet=f) for i, f in enumerate(A_STEP)}, **{f"away_{i}": dict(shield=(4, -5), lean=2, dip=2 - i % 2, feet=f) for i, f in enumerate(A_STEP)})

    def back(p, hold=.3, go=.5):
        t, rest = p.hits[-1], p.lasts - p.hits[-1]; start = {k: p.keys[-1][k] for k in ("way", "x")}; n = max(2, round(rest * go / 2))
        for i in range(n): p.key(t + rest * hold + rest * go * i / n, f"away_{i % 4}", go=rest * go / n, ease="even", run=1, flip=0, **{k: round(start[k] * (1 - (i + 1) / n), 3) for k in start})
        p.key(t + rest * (hold + go), "land", way=0, x=0).key(p.lasts - 1, "still")

    def basic_1(p): p.key(0, "brace", x=20, go=1, run=1, rot=-3).run(2, 4, way=.6, x=8, rot=4); p.blow(0, None, "push", "bash", {}, dict(way=1, x=26, run=1), ghosts=2, quick=2.5); Dorrin.back(p)
    def basic_2(p): p.key(0, "brace").key(2, "lift", x=22, go=2, run=1, rot=-6, high=1.03).run(5, 2, way=.7, x=10); p.blow(0, None, "wall", "bash", {}, dict(way=1, x=24, rot=5, run=1), (-3, 0), ghosts=2, quick=2); Dorrin.back(p)
    def basic_3(p): p.key(0, "wall", x=16, go=1, run=1, rot=3).run(2, 4, way=.7, x=10, rot=6); p.blow(0, None, "wall", "push", {}, dict(way=1, x=18, rot=-5, run=1), ghosts=2, quick=2.5); Dorrin.back(p)

    def skill(p):
        p.key(0, "brace", rot=-4).run(1, 4, x=52, rot=-3).key(13, "wall").key(18, "brace", rot=-5).run(21, 7, way=.7, x=20, rot=7, ghosts=2)
        p.blow(0, None, "push", "slam", {}, dict(way=1, x=18, rot=9, run=1), (-14, 0), "rest", quick=3); Dorrin.back(p)

    def arts(p):
        p.key(0, "brace", rot=-3).run(3, 7, x=88, rot=-3).key(10, "lift", rot=-10, high=1.04).key(14, "slam", rot=4, wide=1.06, high=.93).key(17, "wall", rot=6)
        p.run(19, 5, way=.6, x=40, rot=9, ghosts=3).blow(0, None, "high", "slam", {}, dict(way=1, x=40, rot=11, run=1), (-14, 0), "rest", quick=3)
        p.key(33, "brace", rot=-4).run(36, 4, way=1.5, x=20, rot=6, ghosts=2).blow(1, None, "wall", "bash", {}, dict(way=2, x=-10, rot=7, run=1), (-6, 0), "rest", quick=3)
        p.key(49, "brace", flip=1, rot=-4).key(53, "wall", flip=1, rot=7).run(54, 5, way=1.5, x=0, flip=1, rot=10, ghosts=3).blow(2, None, "high", "slam", {}, dict(way=1, x=26, flip=1, rot=12, run=1), (-12, 0), "rest", quick=3); Dorrin.back(p)

    def true_arts(p):
        p.key(0, "brace", rot=-3).run(3, 8, x=112, rot=-3).key(12, "lift", rot=-12, high=1.05).key(18, "slam", rot=4, wide=1.07, high=.92).key(22, "lift", rot=-12, high=1.05).key(28, "slam", rot=4, wide=1.07, high=.92).key(31, "wall", rot=8)
        p.run(33, 8, way=1.4, x=10, rot=12, ghosts=4).blow(0, None, "wall", "bash", {}, dict(way=2, x=-40, rot=13, run=1), (-16, 0), "rest", quick=3)
        p.key(50, "brace", flip=1, rot=-5).key(54, "wall", flip=1, rot=8).run(55, 5, way=1.5, x=0, flip=1, rot=12, ghosts=4).blow(1, None, "high", "slam", {}, dict(way=1, x=30, flip=1, rot=7, run=1), (-6, 0), "rest", quick=4); Dorrin.back(p)

    def super_arts(p):  # an avalanche: through them, out of the glass on the far side, and in again from behind his own people
        p.key(0, "lift", rot=-10, high=1.05).key(6, "slam", rot=4, wide=1.07, high=.92).run(10, 7, x=104, rot=-2).key(17, "wall", rot=8)
        p.run(20, 5, way=.6, x=40, rot=11, ghosts=3).blow(0, None, "wall", "bash", {}, dict(way=1, x=40, rot=12, run=1), (-14, 0), "rest", quick=3)
        p.key(36, "lift", rot=-10, high=1.04).run(41, 7, way=1.5, x=10, rot=6, ghosts=2).blow(1, None, "high", "slam", {}, dict(way=2, x=-20, rot=7, run=1), (-6, 0), "rest", quick=4)
        p.key(58, "wall", flip=1, rot=7).run(61, 6, way=1.5, x=0, flip=1, rot=11, ghosts=3).blow(2, None, "wall", "push", {}, dict(way=1, x=30, flip=1, rot=12, run=1), (-14, 0), "rest", quick=3)
        p.key(78, "lift", flip=0, rot=-10, high=1.04).run(82, 6, way=1.3, x=10, rot=6, ghosts=2).blow(3, None, "high", "slam", {}, dict(way=1.5, x=0, rot=8, run=1), (-4, 0), "rest", quick=4)
        p.key(98, "wall", rot=8).run(101, 7, way=2, x=-10, rot=12, ghosts=4).blow(4, None, "wall", "bash", {}, dict(way=2, x=-50, rot=13, run=1), (-10, 0), quick=4)
        p.key(115, "step_0", way=2, x=-60, out="left", go=3, ghosts=4, rot=12, run=1, ease="in").key(119, "wall", way=0, x=100, out="right", rot=8).run(120, 6, way=.5, x=60, rot=12, ghosts=4)
        p.blow(5, None, "high", "final", {}, dict(way=1, x=34, rot=9, run=1), (-14, 0), "final", quick=3); Dorrin.back(p)


class Pell(Hero):
    """A spiked ball on a chain. He whirls it round himself, lets it fly, is pulled after it, and falls with it."""
    final_as = "smash"
    poses = dict(w0=dict(ball=(-20, -60), feet=OFF), w1=dict(ball=(40, -108), feet=OFF, lean=1), w2=dict(ball=(108, -26), feet=OFF, lean=2), w3=dict(ball=(84, 4), feet=OFF, lean=1), w4=dict(ball=(4, 2), feet=OFF, lean=-1), gather=dict(ball=(56, -6), lean=5, dip=5, feet=STEP), over=dict(ball=(10, -112), feet=OFF, lean=2), fly=dict(ball=(-60, -58), feet=OFF, lean=-3),
                 throw=dict(ball=(-112, -24), lean=-6, dip=3, feet=WIDE), smash=dict(ball=(-64, 0), lean=-7, dip=5, feet=WIDE), hook=dict(ball=(-50, -84), lean=-2, feet=OFF), air=dict(ball=(-96, -2), lean=-4, feet=OFF), drag=dict(ball=(-88, 0), lean=-3, dip=3, feet=STEP), final=dict(ball=(-64, 0), lean=-7, dip=5, feet=WIDE))

    def whirl(p, at, turns, each=1.6, **to):
        """The ball once round him for each turn. He hangs in the middle of it."""
        n = round(turns * 5)
        for i in range(n): p.key(at + i * each, f"w{i % 5}", **(dict(go=n * each, ease="both", **to) if not i else {}))
        # one long way under many pictures
        first = p.keys[-n]; a = p.keys[-n - 1] if len(p.keys) > n else dict(way=0, x=0, up=0)
        for i, k in enumerate(p.keys[-n:]):
            s = (i + 1) / n; s = s * s * (3 - 2 * s)
            k.update({c: round(a[c] + (to.get(c, a[c]) - a[c]) * s, 2) for c in ("way", "x", "up")}, go=each, ease="even", flip=to.get("flip", a.get("flip", 0)), rot=round(to.get("rot", 0) * s, 2), ghosts=to.get("ghosts", 2), arc=0)
            if k["up"] < 3 and (k["x"] != a["x"] or k["way"] != a["way"]): k["arc"] = 4
        return p

    def basic_1(p): p.blow(0, "gather", "fly", "throw", dict(x=10), dict(x=-46, rot=3), (-5, 0), ghosts=2).home(arc=8)
    def basic_2(p): p.blow(0, "w1", "over", "throw", dict(x=6, up=18, rot=-6), dict(x=-58, rot=5), (-4, 0), ghosts=2).home(arc=10)
    def basic_3(p): p.blow(0, "gather", "fly", "throw", dict(x=24, up=10), dict(x=-52, up=8, rot=-3), (-8, 2), ghosts=2).home(arc=6)

    def skill(p):
        p.key(0, "gather", x=14, go=3); Pell.whirl(p, 3, 1, 1.2, x=20, up=22)
        p.blow(0, None, "fly", "throw", {}, dict(x=-34, rot=5), (-8, 0), "drag", ghosts=3)
        Pell.whirl(p, 18, 2, 1, x=-10, up=86, rot=-10); p.blow(1, None, "over", "smash", {}, dict(x=-84, rot=8), (-7, 0), "drag", quick=4).home(arc=22)

    def arts(p):
        p.key(0, "gather", x=16, go=3); Pell.whirl(p, 4, 3, 1.1, x=34, up=40, rot=-4)
        p.blow(0, None, "fly", "throw", {}, dict(x=-50, up=0, rot=6), (-9, 0), quick=3.5)
        p.blow(1, "w3", "over", "smash", dict(x=-56, up=30, go=2), dict(x=-74, rot=6), (-6, 0), ghosts=3)
        p.blow(2, "gather", "fly", "throw", dict(x=-50, up=86, rot=-8), dict(x=-104, up=62, rot=9), ghosts=3)
        p.blow(3, "w2", "w3", "hook", dict(x=-112, up=72, rot=8), dict(x=-76, up=104, rot=-12), (-3, 9), ghosts=3)
        p.blow(4, "over", "over", "smash", dict(x=-70, up=142, rot=-16, go=5), dict(x=-130, rot=9), (-8, 0), "drag", quick=4).home(arc=40)

    def true_arts(p):
        p.key(0, "gather", x=18, go=4); Pell.whirl(p, 5, 3, 1.3, x=30, up=136, rot=-8, ghosts=3)
        p.blow(0, "over", "over", "smash", dict(x=0, up=150, rot=-16), dict(x=-140, rot=10), (-9, 0), "drag", quick=4, wind_up=3)
        p.blow(1, "gather", "fly", "throw", dict(x=-150, go=3), dict(x=-120, up=96, rot=-6), (-9, 4), ghosts=3)
        p.blow(2, "w1", "over", "smash", dict(x=-70, up=128, rot=-10), dict(x=-10, rot=8), (8, 0), ghosts=4)
        p.blow(3, "over", "over", "throw", dict(x=-20, up=172, rot=-20, go=4), dict(x=-120, rot=10), (-10, 0), "drag", quick=4).home(arc=46)

    def super_arts(p):
        p.key(0, "gather", x=20, go=4); Pell.whirl(p, 5, 3, 1.2, x=40, up=70, rot=-5, ghosts=3)
        way = (("gather", "fly", "throw", -40, 0, 7), ("w1", "over", "smash", -90, 0, 9), ("gather", "fly", "throw", -150, 60, 6), ("w1", "over", "smash", -120, 0, 9), ("gather", "fly", "throw", -60, 96, -6), ("w1", "over", "smash", 0, 0, 9), ("gather", "fly", "throw", -50, 110, -6))
        for i, (w, m, s, x, up, rot) in enumerate(way): p.blow(i, w if i else None, m, s, dict(x=x + 26, up=up + 22 if up else (60 if s == "smash" else 0), rot=-rot), dict(x=x, up=up, rot=rot), (-8, 0) if s != "hook" else (-3, 9), ghosts=3)
        p.key(115, "over", x=-80, out="up", go=4, ghosts=4, high=1.1, wide=.95, ease="in").key(122, "over", x=-150, out="up")
        p.blow(7, None, "over", "final", {}, dict(x=-150, rot=8), (-5, 0), "final", quick=5).home(arc=54)


class Garrick(Hero):
    """A harpooner. He is in the air more than on the ground: turns over, throws himself from above, and the glaive points where he goes."""
    final_as = "lunge"
    poses = dict(draw=dict(slide=16, lean=5, dip=4, feet=STEP), air=dict(slide=14, feet=OFF, lean=2), stab=dict(slide=-8, lean=-6, dip=4, feet=WIDE), tuck=dict(slide=4, feet=OFF, dip=2, lean=3), dive=dict(slide=-6, feet=OFF, lean=-4), lunge=dict(slide=-10, lean=-7, dip=6, feet=WIDE), sweep=dict(slide=2, lean=-4, dip=2, feet=OFF), held=dict(slide=6, lean=-4, dip=5, feet=WIDE), final=dict(slide=-10, lean=-7, dip=6, feet=WIDE))

    def turn(p, at, go, n=6, back=0, **to):
        """Once over in the air: whole turns only, so he comes out of it as he went in."""
        a = dict(p.keys[-1]) if p.keys else dict(way=0, x=0, up=0)
        for i in range(n):
            s = (i + 1) / n
            p.key(at + go * i / n, "tuck", go=go / n, ease="even", ghosts=2, rot=(-1 if back else 1) * 360 * s, flip=to.get("flip", a.get("flip", 0)), **{c: round(a[c] + (to.get(c, a[c]) - a[c]) * s, 2) for c in ("way", "x")}, up=round(a["up"] + (to["up"] - a["up"]) * (1 - (1 - s) ** 2), 2))
        return p

    def basic_1(p): p.blow(0, "draw", "sweep", "stab", dict(x=18, up=16, rot=-6), dict(way=1, x=42, rot=-7)).home(arc=16)
    def basic_2(p): p.blow(0, "air", "dive", "stab", dict(x=8, up=34, rot=14, go=3.5), dict(way=1, x=40, rot=-7)).home(arc=12)
    def basic_3(p): p.blow(0, "draw", "sweep", "dive", dict(x=5), dict(way=1, x=40, up=20, rot=-24), (-3, 7)).home(arc=6)

    def skill(p):
        p.key(0, "draw", x=12, go=3).key(4, "air", x=20, up=72, go=5, ghosts=3, rot=-8)
        p.blow(0, None, "dive", "stab", {}, dict(way=1, x=34, rot=-7), (-10, 0), ghosts=3, quick=3)
        p.blow(1, "draw", "sweep", "dive", dict(way=1, x=30, go=2), dict(way=1, x=10, up=70, rot=-20), (-3, 9), quick=3)
        Garrick.turn(p, 22.5, 5.5, 5, way=1, x=36, up=108); p.blow(2, None, "dive", "lunge", {}, dict(way=1, x=24, rot=-7), (-9, 0), "held", quick=3).home(arc=26)

    def arts(p):
        p.key(0, "draw", x=14, go=3); Garrick.turn(p, 5, 9, 7, 1, x=40, up=112); p.key(14, "air", x=44, up=118, go=4, rot=20, ease="even")
        p.blow(0, None, "dive", "stab", {}, dict(way=1, x=30, rot=-7), (-9, 0), quick=3)
        p.blow(1, "draw", "sweep", "dive", dict(go=1.5), dict(way=1.5, x=0, up=66, rot=-22), (-3, 8), quick=2)
        p.blow(2, "air", "dive", "lunge", dict(way=1.8, x=0, up=84, flip=1, rot=18, go=1.5), dict(way=1, x=36, flip=1, rot=-7), (-9, 0), quick=2)
        p.blow(3, "draw", "sweep", "dive", dict(flip=0, go=1.5), dict(way=1.4, x=0, up=78, rot=-20), (-3, 8), quick=2)
        p.blow(4, "air", "dive", "stab", dict(way=1.7, x=0, up=96, flip=1, rot=20, go=1.5), dict(way=1, x=44, up=0, flip=1, rot=-7), (-9, 0), quick=2)
        p.blow(5, "draw", "sweep", "dive", dict(flip=0, go=1.5), dict(way=1, x=20, up=84, rot=-22), (-3, 8), quick=2)
        Garrick.turn(p, 54, 6, 5, way=1, x=44, up=140); p.blow(6, None, "dive", "lunge", {}, dict(way=1, x=20, rot=-7), (-7, 0), "held", quick=3).home(arc=34)

    def true_arts(p):
        p.key(0, "draw", x=16, go=3); Garrick.turn(p, 4, 10, 7, 1, x=40, up=140); p.key(14, "air", x=46, up=150, go=5, rot=24, ease="even")
        p.blow(0, None, "dive", "stab", {}, dict(way=2, x=-10, rot=-7), (-12, 0), quick=3)
        p.blow(1, "draw", "sweep", "dive", dict(way=2, x=-30, flip=1, go=2), dict(way=1.5, x=0, up=90, flip=1, rot=-22), (-4, 9), quick=2.5)
        p.blow(2, "air", "dive", "lunge", dict(way=1, x=50, up=110, flip=0, rot=24), dict(way=2, x=-24, rot=-7), (-10, 0), quick=2.5)
        p.blow(3, "draw", "sweep", "dive", dict(flip=1, go=2), dict(way=1, x=20, up=104, flip=1, rot=-22), (-4, 9), quick=2.5)
        p.blow(4, "air", "dive", "stab", dict(way=1, x=54, up=124, flip=0, rot=-10), dict(way=1, x=30, up=40, rot=4), (-8, -6), quick=2.5)
        Garrick.turn(p, 56, 5.5, 5, way=1, x=46, up=184); p.blow(5, None, "dive", "lunge", {}, dict(way=1, x=18, rot=-7), (-7, 0), "held", quick=3).home(arc=44)

    def super_arts(p):
        p.key(0, "draw", x=16, go=4); Garrick.turn(p, 5, 10, 7, 1, x=44, up=130); p.key(15, "air", x=50, up=140, go=5, rot=22, ease="even")
        way = (("stab", 2, -14, 0, 0, -7), ("dive", 1.5, 0, 92, 1, -22), ("lunge", 1, 34, 0, 1, -7), ("dive", 1.5, 0, 100, 0, -22), ("stab", 2, -20, 0, 0, -7), ("dive", 1, 20, 108, 1, -22), ("lunge", 2, -24, 0, 0, -7), ("dive", 1.5, 0, 116, 1, -22))
        for i, (s, w, x, up, flip, rot) in enumerate(way): p.blow(i, None if not i else "draw" if s == "dive" else "air", "sweep" if s == "dive" else "dive", s, dict(flip=flip, go=3) if s == "dive" else dict(up=112, flip=flip, rot=14), dict(way=w, x=x, up=up, flip=flip, rot=rot), (-4, 9) if s == "dive" else (-10, 0), quick=3)
        p.key(116, "air", way=1.3, x=0, out="up", go=4, ghosts=4, high=1.08, wide=.95, ease="in", flip=0, rot=-20).key(123, "dive", way=1, x=18, out="up", rot=26)
        p.blow(8, None, "dive", "final", {}, dict(way=1, x=18, rot=-7), (-6, 0), "final", quick=5).home(arc=50)


class Halden(Hero):
    """A commander in white. He does not fight, he gives orders: bolt upright in the air, he is here, then there, and each throw is a spear of light. He points, his own spear stays upright in the other hand: it has only one hand on it, so it never lies level."""
    final_as = "throw"
    throws = True
    poses = dict(raised={"raise": 18, "turn": -6, "lean": 1, "feet": OFF}, draw=dict(turn=-12, lean=2, dip=1), aim=dict(turn=12, feet=OFF, lean=-2), throw=dict(turn=26, lean=-5, dip=3, feet=STEP, **{"raise": 8}), down=dict(turn=34, feet=OFF, lean=-4), high={"raise": 24, "turn": 6, "feet": OFF}, bow=dict(turn=-12, dip=2), final=dict(turn=26, lean=-5, dip=3, feet=STEP, **{"raise": 8}))

    def basic_1(p): p.blow(0, "draw", "aim", "throw", dict(x=8, up=6), dict(x=-16, up=8), (-6, 0), ghosts=2).home("still", arc=0)
    def basic_2(p): p.blow(0, "draw", "aim", "throw", dict(x=20, up=12), dict(x=-4, up=26), (-4, 4), ghosts=2).home("still", arc=0)
    def basic_3(p): p.blow(0, "draw", "aim", "throw", dict(x=6, up=30), dict(x=-26, up=14), (-7, -3), ghosts=2).home("still", arc=0)

    def skill(p):
        p.key(0, "bow", go=0).key(4, "raised", x=10, up=47, go=4, ghosts=4).key(9, "high", x=10, up=52, go=8, ease="even").key(18, "raised", x=10, up=49, go=2)
        p.blow(0, "raised", "aim", "high", dict(x=26, up=52), dict(x=-34, up=60), (-12, 0), "high").home("still", arc=0)

    def arts(p):
        p.key(0, "bow").key(4, "raised", x=14, up=71, go=5, ghosts=4).key(10, "high", x=14, up=77, go=6, ease="even").key(17, "raised", x=14, up=74, go=2)
        p.blow(0, "draw", "aim", "throw", dict(x=34, up=74), dict(x=-30, up=68), (-11, 0), "throw")
        p.key(33, "raised", x=-120, up=89, go=3, ghosts=4).blow(1, "raised", "aim", "high", dict(x=-124, up=96), dict(x=-136, up=83), (-7, -6), "high", wind_up=5)
        p.key(49, "raised", x=-20, up=101, go=3, ghosts=4).blow(2, "draw", "aim", "throw", dict(x=-10, up=92), dict(x=-10, up=111), (0, 12), "throw", wind_up=6).home("still", arc=0)

    def true_arts(p):
        p.key(0, "bow").key(5, "raised", x=20, up=96, go=5, ghosts=4).key(11, "high", x=20, up=104, go=9, ease="even").key(21, "raised", x=20, up=99, go=2)
        p.blow(0, "draw", "aim", "throw", dict(x=40, up=101), dict(x=-150, up=89), (-12, 0), "still", quick=4)
        p.key(38, "raised", x=-160, up=117, go=3, ghosts=3).blow(1, "raised", "aim", "high", dict(x=-170, up=123), dict(x=10, up=89), (10, -4), "still", quick=4, wind_up=5)
        p.key(53, "raised", x=-60, up=126, go=3, ghosts=4).blow(2, "draw", "aim", "throw", dict(x=-60, up=118), dict(x=-60, up=139), (0, 12), "throw", wind_up=6).home("still", arc=0)

    def super_arts(p):
        p.key(0, "bow").key(6, "raised", x=18, up=81, go=5, ghosts=4).key(12, "high", x=18, up=87, go=9, ease="even").key(22, "raised", up=83, go=2)
        way = (("throw", -40, 74), ("high", -140, 96), ("throw", -90, 118), ("high", -170, 80), ("throw", -20, 104), ("high", 20, 126))
        for i, (s, x, up) in enumerate(way):
            if i: p.key(p.hits[i - 1] + 5, "raised", x=x + 20, up=up + 8, go=3, ghosts=4)
            p.blow(i, "raised" if s == "high" else "draw", "aim", s, dict(x=x + 26, up=up + 6), dict(x=x, up=up), (0, 10) if s == "high" else (-10, 0), wind_up=4)
        p.key(117, "raised", x=-70, out="up", go=3, ghosts=4, ease="in", high=1.08, wide=.95).key(122, "down", x=-90, out="up")
        p.blow(6, None, "down", "final", {}, dict(x=-90, up=54), (-6, -8), "final", quick=5).home("still", arc=0)


class Sable(Hero):
    """A witch with a scythe. She drifts sideways like smoke, turns her back in the air, and reaps in wide, slow rounds that end fast."""
    final_as = "deep"
    poses = dict(back=dict(turn=-30, feet=OFF, lean=3), up=dict(turn=-12, feet=OFF, **{"raise": 14}), reap=dict(turn=40, feet=OFF, lean=-3), wide=dict(turn=66, feet=OFF, lean=-4), deep=dict(turn=84, feet=OFF, lean=-5, **{"raise": 10}), high={"raise": 22, "turn": 10, "feet": OFF}, drift=dict(feet=OFF, lean=-2), sink=dict(feet=OFF, lean=3), bow=dict(turn=-14, dip=5, lean=4), final=dict(turn=84, feet=OFF, lean=-5, **{"raise": 10}))

    def basic_1(p): p.blow(0, "back", "reap", "wide", dict(x=8, up=5, rot=-4), dict(x=-20, up=10, rot=6), ghosts=3).home("drift", arc=3)
    def basic_2(p): p.blow(0, "up", "reap", "wide", dict(x=18, up=12, rot=7), dict(x=-34, up=12, rot=-9), (-3, 7), ghosts=3).home("drift", arc=0)
    def basic_3(p): p.blow(0, "back", "reap", "wide", dict(x=22, up=34, rot=-9), dict(x=-44, up=8, rot=9), ghosts=3).home("drift", arc=3)

    def skill(p):
        p.key(0, "bow", x=5, go=3)
        p.blow(0, "back", "reap", "wide", dict(x=16, up=54, rot=-8), dict(x=-30, up=60, rot=9), (-9, 0), "sink", ghosts=3, wind_up=6)
        p.blow(1, "up", "reap", "deep", dict(x=-70, up=86, flip=1, rot=-8, go=5), dict(x=-20, up=56, flip=0, rot=9), (-9, 0), "deep", ghosts=4).home("drift", arc=8)

    def arts(p):
        p.key(0, "bow", x=6, go=3).key(4, "sink", x=30, up=64, go=8, ghosts=3, rot=-8, ease="both").key(12, "back", x=10, up=94, go=7, rot=-10, ease="both")
        p.blow(0, None, "reap", "deep", {}, dict(x=-56, up=80, rot=10), (-10, 0), ghosts=4)
        p.blow(1, "wide", "reap", "wide", dict(x=-80, up=70, rot=6), dict(x=-120, up=108, rot=-10), (-3, 9), ghosts=3)
        p.blow(2, "back", "reap", "deep", dict(x=-140, up=112, flip=1, rot=-9), dict(x=-80, up=76, flip=0, rot=10), (-10, 0), ghosts=4)
        p.blow(3, "wide", "reap", "wide", dict(x=-50, up=70, flip=1, rot=6), dict(x=-20, up=114, flip=0, rot=-10), (-3, 9), ghosts=3)
        p.blow(4, "up", "reap", "deep", dict(x=10, up=136, flip=0, rot=-14, go=5), dict(x=-84, up=70, rot=12), (-13, 0), "drift", ghosts=4).home("drift", arc=14)

    def true_arts(p):
        p.key(0, "bow", x=6, go=3).key(4, "sink", x=36, up=90, go=8, ghosts=3, rot=-9, ease="both").key(12, "up", x=10, up=136, go=7, rot=-12, ease="both")
        p.blow(0, None, "reap", "deep", {}, dict(x=-130, up=88, rot=12), (-12, 0), ghosts=4, quick=5)
        p.blow(1, "wide", "reap", "wide", dict(x=-170, up=90, flip=1, rot=5), dict(x=-150, up=140, flip=0, rot=-10), (-3, 9), ghosts=3)
        p.blow(2, "back", "reap", "deep", dict(x=-160, up=146, flip=1, rot=-12), dict(x=-30, up=100, flip=0, rot=11), (-12, 0), ghosts=4)
        p.blow(3, "wide", "reap", "wide", dict(x=0, up=96, flip=0, rot=5), dict(x=-20, up=158, rot=-11), (-3, 9), ghosts=3)
        p.blow(4, "up", "reap", "deep", dict(x=16, up=166, rot=-16), dict(x=-90, up=84, rot=13), (-13, 0), "drift", ghosts=4).home("drift", arc=14)

    def super_arts(p):
        p.key(0, "bow", x=6, go=4).key(5, "sink", x=34, up=80, go=8, ghosts=3, rot=-9, ease="both").key(13, "back", x=14, up=112, go=6, rot=-11, ease="both")
        way = (("wide", -60, 88, 0, 10), ("deep", -120, 126, 0, -10), ("wide", -176, 90, 0, 11), ("deep", -150, 140, 1, -10), ("wide", -80, 96, 1, 11), ("deep", -30, 146, 1, -10), ("wide", 10, 100, 1, 10), ("deep", -20, 156, 0, -10), ("wide", -90, 110, 0, 11))
        for i, (s, x, up, flip, rot) in enumerate(way): p.blow(i, None if not i else "up" if s == "deep" else "back", "reap", s, dict(x=x + 22, up=up + (-14 if rot < 0 else 16), flip=flip, rot=-rot * .7), dict(x=x, up=up, flip=0, rot=rot), (-3, 9) if rot < 0 else (-10, 0), ghosts=3)
        p.key(117, "high", x=-90, out="up", go=4, ghosts=4, ease="in", high=1.08, wide=.95).key(123, "up", x=-110, out="up", rot=-12)
        p.blow(9, None, "reap", "final", {}, dict(x=-110, up=52, rot=12), (-9, 0), "final", quick=5).home("drift", arc=10)


HEROES = dict(u02=Maren, u03=Veska, u04=Rusk, u05=Oriel, u07=Dorrin, u08=Pell, u10=Garrick, u14=Halden, u15=Sable)
WHOLE = dict(way=0, x=0, up=0, rot=0, go=0, ghosts=0, arc=0, wide=1, high=1, flip=0, ease="out")


def plays(unit, skills, holds=False):
    """For each ability its lines, by the ticks of the config. skills: id to its row in config/skills.json. holds: he has drawings of his own, and his blows are held longer."""
    out = {}
    for name, slot in SLOTS.items():
        row = skills[f"{unit}_{slot}"]; p = Play(f"{unit} {name}", [h["atTick"] for h in row.get("hits", [])], row["durationTicks"], holds)
        HEROES[unit].__dict__[name](p); first = min(p.keys, key=lambda k: k["at"])
        first["go"], first["at"] = first["go"] + first["at"], 0  # the wind-up begins with the action
        hero, last = HEROES[unit], first
        for k in sorted(p.keys, key=lambda k: k["at"]):     # who only rises has no after-images: under a robe they look like a fault of the picture
            if k["ghosts"] and k["pose"] not in p.struck and not k.get("out") and k["up"] > last["up"] and abs(k["x"] - last["x"]) < 40 and k["way"] == last["way"]: k["ghosts"] = 0
            last = k
        if hero.throws:
            for t in p.hits: k = [k for k in p.keys if k["at"] < t and k["pose"] in p.struck][-1]; go = min(3, t - k["at"]); p.throw(t - go, go, k["pose"])
        out[name] = p
    return out


EASE = dict(out=lambda s: 1 - (1 - s) ** 2, even=lambda s: s, both=lambda s: s * s * (3 - 2 * s), **{"in": lambda s: s * s})
SQUASH = 4


def at(keys, tick, near=40, deep=60, ahead=300, behind=120, over=420, size=lambda pose: (-50, 50, 110)):
    """Where he is in this tick: the same steps as FramePlayer/Logic/PlaySheet.cs, for a quick look. near: pixels to the edge of the enemy. ahead, behind, over: room on the glass."""
    def target(j):
        k = keys[j]; follows = keys[j + 1] if j + 1 < len(keys) and not keys[j + 1]["go"] else k
        left, right, top = size(k["pose"]); r = math.radians(k["rot"]); c, s = math.cos(r), math.sin(r); middle = min(55, k["up"])
        across, high = [c * x - s * (y - middle) for x in (left, right) for y in (0, top)], [s * x + c * (y - middle) + middle for x in (left, right) for y in (0, top)]; left, right, top = min(across), max(across), max(high)
        if k["flip"]: left, right = -right, -left
        way = k["way"]; x = -(near * min(1, way) + deep * max(0, way - 1)) + k["x"]; x = max(min(0, -ahead - left), min(max(0, behind - right), x))
        l, r, _ = size(follows["pose"]); l, r = (-r, -l) if follows["flip"] else (l, r); x = max(min(0, -ahead - l), min(max(0, behind - r), x)); up = min(k["up"], max(0, over - top))
        return {"up": (x, over + 60), "left": (-ahead - right - 10, 0), "right": (behind - left + 10, 0)}.get(k.get("out"), (x, up))
    i = max([j for j, k in enumerate(keys) if k["at"] <= tick] or [0]); k = keys[i]; x0, up0, r0 = (*target(i - 1), math.fmod(keys[i - 1]["rot"], 360)) if i else (0, 0, 0); x1, up1 = target(i)
    s = min(1, (tick - k["at"]) / k["go"]) if k["go"] else 1; e = EASE[k["ease"]](s); squash = max(0, 1 - (tick - k["at"]) / SQUASH)
    return dict(pose=k["pose"], x=x0 + (x1 - x0) * e, up=up0 + (up1 - up0) * e + 4 * s * (1 - s) * k["arc"], rot=r0 + (k["rot"] - r0) * e, flip=k["flip"], wide=1 + (k["wide"] - 1) * squash, high=1 + (k["high"] - 1) * squash, ghosts=k["ghosts"] if s < 1 else 0)


def words(p, number, tip=None):
    """As it stands in animation.json: only what is not the usual. The pose by its number in the pictures of "play". tip: where a bolt leaves him in a pose, from his soles."""
    def tidy(v): return int(v) if isinstance(v, float) and v == int(v) else round(v, 2) if isinstance(v, float) else v
    rows = []
    for k in p.keys: rows.append({"at": tidy(k["at"]), "pose": number[k["pose"]], **{c: True if c == "flip" else tidy(v) for c, v in k.items() if c not in ("at", "pose", "hangs") and v != WHOLE.get(c)}})
    return {"hits": p.hits, "lasts": p.lasts, "lines": rows, **({"bolts": [{"at": tidy(b["at"]), "go": tidy(b["go"]), "from": list(tip(b["pose"])), "to": b["to"]} for b in p.bolts]} if p.bolts else {})}
