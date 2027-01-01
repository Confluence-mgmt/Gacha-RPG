"""Is a drawing of his own fit for the fight? art-src/units/<unit>/poses/<pose>.png (T-260). by_code.py asks this before it writes a file.
    python3 -I art-src/units/poses.py [u04 ...]     says for each hero which drawings he has
Measured is what numbers can tell: size, ground, colors, a clean edge. Who he is, his hands and his weapon the eye decides (docs/MOTION.md)."""
import sys
from pathlib import Path
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
HOME = Path(__file__).resolve().parent     # <unit>/poses/<pose>.png and poses.json. Here alone, because by_code.py is there twice when it is the one that was started
STRUCK = "struck"           # the one drawing that is no pose of his plays: he shows it when he is hit
MOST_COLORS, CRUMB = 48, 12 # as the stills (art-src/style.md); so many pixels alone in the air are dirt
LIFTS, SINKS = 2, 2         # rows his lowest pixel may lie over and under that of the still, when he stands
IN_THE_AIR = 40             # over the ground line, when no line of his plays shows the drawing on the ground
LEAP = 20                   # a way with so high an arc is a leap, a lower one the little hop of whoever takes a step
AREA = .42, 1.6             # of the pixels of the still, only for what is quite wrong. It was .7 to 1.45 until 18 approved drawings of Maren were measured: .47 to .96, because a shorter staff and a smaller cape count too. So it says little about his size: that is the cell of 8.0 (take.py) and his head
HEAD = .85, 1.15            # the hair, as the side of a square, against the still. Maren's approved drawings have .87 to 1.02. Outside of it take.py warns and the eye decides: a head thrown back is no fault
WHITE, WHITE_EDGE = 225, .06 # a row of nearly white pixels round him is left from the cutting. The stills have at most .02


def hair(a, still, box):
    """How large his head is against the still, by the colors that only it has there. None: it has too few of them (Halden, Oriel, Sable, Pell), then only face.py and the eye tell."""
    import by_code
    x0, y0, x1, y1 = box; solid = still[..., 3] > 127; inside = np.zeros_like(solid); inside[y0:y1, x0:x1] = True
    own = [c for c in np.unique(still[solid & inside][:, :3], axis=0) if (k := (still[..., :3] == c).all(-1) & solid).sum() >= 5 and (k & inside).sum() >= .7 * k.sum()]
    def much(b):
        k = np.zeros(b.shape[:2], bool)
        for c in own: k |= (b[..., :3] == c).all(-1) & (b[..., 3] > 127)
        big = by_code.clear(); big[:b.shape[0], :b.shape[1]][k] = (1, 1, 1, 255); return int((by_code.without_crumbs(big, 30)[..., 3] > 0).sum())
    return round((much(a) / was) ** .5, 2) if len(own) >= 5 and (was := much(still)) >= 400 else None


def stands(h, pose):
    """Does some line of his plays show it on the ground?"""
    import by_code, plays
    return pose == STRUCK or any(k["pose"] == pose and not k["up"] and k["arc"] < LEAP for p in plays.plays(h.unit, by_code.SKILLS).values() for k in p.keys)


def edge(a):
    """What touches the empty canvas."""
    solid = np.pad(a[..., 3] > 0, 1); inside = solid[:-2, 1:-1] & solid[2:, 1:-1] & solid[1:-1, :-2] & solid[1:-1, 2:]; return a[(a[..., 3] > 0) & ~inside]


def white_edge(a): e = edge(a); return float((e[:, :3].min(1) >= WHITE).mean())


def fault(h, pose, a, still):
    """In words, or None."""
    import by_code
    if pose != STRUCK and pose not in by_code.used(h): return "nobody shows it: no line of his plays has this name"
    if a.shape != still.shape: return f"it is {a.shape[1]} x {a.shape[0]}, not {still.shape[1]} x {still.shape[0]} as the still"
    if set(np.unique(a[..., 3])) - {0, 255}: return "it has half clear pixels"
    solid = a[..., 3] > 0; was = still[..., 3] >= 128
    if not solid.any(): return "it is empty"
    share = solid.sum() / was.sum()
    if not AREA[0] <= share <= AREA[1]: return f"he has another size: {share:.2f} of the pixels of the still"
    if solid[:, [0, -1]].any() or solid[0].any(): return "it touches the edge of the canvas, so something is cut off"
    over = int(np.nonzero(was)[0].max() - np.nonzero(solid)[0].max()); most = LIFTS if stands(h, pose) else IN_THE_AIR
    if over > most: return f"his feet are {over} rows over the ground"
    if over < -SINKS: return f"he reaches {-over} rows below the ground"
    n = len(np.unique(a[solid], axis=0))
    if n > MOST_COLORS: return f"it has {n} colors, not {MOST_COLORS} at most"
    big = by_code.clear(); big[:a.shape[0], :a.shape[1]] = a
    left = int((big[..., 3] > 0).sum() - (by_code.without_crumbs(big, CRUMB)[..., 3] > 0).sum())
    if left: return f"{left} loose pixels lie round him"
    if (share := white_edge(a)) > WHITE_EDGE: return f"a white edge is left from the cutting: {share:.0%} of it"
    return None


def check(h):
    """The names of his drawings. Raises in words."""
    found = [*single(h)]; together(h, found); return found


def together(h, found):
    """What poses.json says fits his drawings and his plays."""
    import by_code, plays
    said, used, served = h.said(), by_code.used(h), {}
    for name, about in said.items():
        if name not in found: raise SystemExit(f"{h.unit}: poses.json speaks of {name}, and there is no drawing {name}.png")
        if odd := set(about) - {"serves", "x", "tip"}: raise SystemExit(f"{h.unit} {name}: nobody knows the word {min(odd)} in poses.json")
        for pose in about.get("serves", ()):
            if pose not in used: raise SystemExit(f"{h.unit} {name}: it serves {pose}, and no line of his plays has this name")
            if pose in found or pose in served: raise SystemExit(f"{h.unit} {pose}: two drawings want to be shown for it")
            served[pose] = name
    if plays.HEROES[h.unit].throws and (lost := [n for n in found if n in h.struck() and "tip" not in said.get(n, {})]): raise SystemExit(f"{h.unit} {lost[0]}: where does the light leave him? poses.json has no tip for it")
    # The test of the app compares the names of the poses. Two names with one drawing look the same.
    for play, p in plays.plays(h.unit, by_code.SKILLS).items():
        seen = [[k for k in p.keys if k["at"] <= t][-1] for t in p.hits]
        for a, b in zip(seen, seen[1:]):
            if (h.drawn_as(a["pose"]) or a["pose"], a["flip"]) == (h.drawn_as(b["pose"]) or b["pose"], b["flip"]): raise SystemExit(f"{h.unit} {play}: {a['pose']} and {b['pose']} are two blows in a row with the same drawing")


def single(h):
    import by_code
    still = np.asarray(Image.open(by_code.ROOT / f"art-src/units/{h.unit}/still/pixels/pixels.png").convert("RGBA")); found = []
    for file in sorted((HOME / h.unit / "poses").glob("*.png")):
        if why := fault(h, file.stem, np.asarray(Image.open(file).convert("RGBA")), still): raise SystemExit(f"{h.unit} {file.stem}: {why}")
        found.append(file.stem)
    return found


if __name__ == "__main__":
    import by_code
    for unit in sys.argv[1:] or by_code.HEROES: print(unit, ", ".join(check(by_code.HEROES[unit](unit))) or "no drawing of his own")
