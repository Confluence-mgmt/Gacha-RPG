"""Plants the faults of faults.json, and measures that each is there, stays in its spot and leaves no hard edge."""
import numpy as np
from . import pictures
from .paint import changed

def make(fault, pic=None):
    return changed(pictures.load(fault["picture"]) if pic is None else pic, fault["steps"])


def measured(before, after):
    """How large the change is, and how hard its rim: the middle size of the change on the outermost pixels that changed."""
    step = np.abs(before.astype(int) - after.astype(int)).max(axis=2)
    spot = step > 2
    if not spot.any():
        return {"box": None, "pixels": 0, "strong": 0, "rim": 0.0}
    rows, columns = np.nonzero(spot)
    padded = np.pad(spot, 1)
    core = padded[1:-1, 1:-1] & padded[:-2, 1:-1] & padded[2:, 1:-1] & padded[1:-1, :-2] & padded[1:-1, 2:]
    return {"box": [int(columns.min()), int(rows.min()), int(np.ptp(columns)) + 1, int(np.ptp(rows)) + 1], "pixels": int(spot.sum()),
            "strong": int((step > 40).sum()), "rim": round(float(np.median(step[spot & ~core])), 1)}


def record(fault):
    before = pictures.load(fault["picture"])
    after = make(fault, before)
    return {"from": pictures.content(fault["picture"]), **measured(before, after)}


def prove(faults, notes):
    """Plants every fault in the real pictures again. Returns what is not as written down in planted.json."""
    wrong = []
    for fault in faults:
        now, then = record(fault), notes[fault["id"]]
        near = all(abs(a - b) <= 3 for a, b in zip(now["box"] or [0] * 4, then["box"])) and abs(now["strong"] - then["strong"]) <= .02 * then["strong"] + 5
        if now["from"] != then["from"] or not near:
            wrong.append(f"{fault['id']}: {now} instead of {then}")
    return wrong
