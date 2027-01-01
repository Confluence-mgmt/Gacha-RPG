"""Is a drawing of his own fit for the fight? art-src/units/<unit>/poses/<pose>.png (T-260). by_code.py asks this before it writes a file.
    python3 -I art-src/units/poses.py [u04 ...]     says for each hero which drawings he has
Measured is what numbers can tell: size, ground, colors, a clean edge. Who he is, his hands and his weapon the eye decides (docs/MOTION.md)."""
import sys
from pathlib import Path
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
STRUCK = "struck"           # the one drawing that is no pose of his plays: he shows it when he is hit
MOST_COLORS, CRUMB = 48, 12 # as the stills (art-src/style.md); so many pixels alone in the air are dirt
LIFTS, SINKS = 2, 2         # rows his lowest pixel may lie over and under that of the still, when he stands
IN_THE_AIR = 40             # over the ground line, when no line of his plays shows the drawing on the ground
LEAP = 20                   # a way with so high an arc is a leap, a lower one the little hop of whoever takes a step
AREA = .7, 1.45             # of the still: twelve of a hundred smaller or larger all over is out, an arm more or less is not
WHITE, WHITE_EDGE = 225, .06 # a row of nearly white pixels round him is left from the cutting. The stills have at most .02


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
    import by_code
    still = np.asarray(Image.open(by_code.ROOT / f"art-src/units/{h.unit}/still/pixels/pixels.png").convert("RGBA")); found = []
    for file in sorted((by_code.POSES / h.unit / "poses").glob("*.png")):
        if why := fault(h, file.stem, np.asarray(Image.open(file).convert("RGBA")), still): raise SystemExit(f"{h.unit} {file.stem}: {why}")
        found.append(file.stem)
    return found


if __name__ == "__main__":
    import by_code
    for unit in sys.argv[1:] or by_code.HEROES: print(unit, ", ".join(check(by_code.HEROES[unit](unit))) or "no drawing of his own")
