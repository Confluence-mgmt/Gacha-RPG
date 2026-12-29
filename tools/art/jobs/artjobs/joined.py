"""When a picture that code joined from two refused tries may go along to a sheet (R116; docs/MOTION.md, "Joining two tries").

A fault in a reference is handed on, so a refused picture never goes along. A joined one may, when somebody who did not make it approved these very bytes
and named for each try which fault is gone. Measured here, on the grid of the pixel art, is only that something of both is in it: one of the two saved anew is
found, one with a small patch of the other is not. Whether the faults are gone is told by the approval alone.
"""
import numpy as np
from PIL import Image

from . import Refused, gate, guard, record
from .brief import NORTH

RULES = NORTH["sheets"]["joined"]


def excused(studio, path, about, bought, bad):
    """Refused, or nothing: then the two origins of this picture do not speak against it. `bought`: does the ledger know this record as a purchase? `bad`: the sha256 of all that is refused."""
    root, where = studio.root, f"reference: {path}"
    script, review = about["script"], about.get("review") or {}
    file = guard.inside(root, script.get("path"), f"{where}, its script")
    if not file.is_file() or guard.sha256(file) != script.get("sha256"): raise Refused(f"{where}: {script.get('path')} is not the one that is recorded. Join it again and record that")
    if review.get("verdict") != "approved" or review.get("by") not in ("founder", "reviewer") or review.get("sha256") != about["file"]["sha256"]:
        raise Refused(f"{where} has no approval of its own. Both its origins were refused, so a reviewer looks at it first: run.sh review")
    origins = about.get("references") or []
    papers = [record.read((root / r["path"]).parent / "asset.json") for r in origins]
    if len({r["sha256"] for r in origins}) != 2 or len(origins) != 2 or not all(a.get("unit") == about.get("unit") and bought(a) for a in papers) or not _all_tries(studio, papers):
        raise Refused(f"{where}: its origins are not the two tries for one drawing of {about.get('unit')}. Only when both were bought and refused are their good parts joined (docs/MOTION.md)")
    if good := [r["path"] for r in origins if r["sha256"] not in bad]:
        raise Refused(f"{where}: {good[0]} was not refused. Take that one as it is, or have it reviewed first. Parts are joined only when both tries are refused (docs/MOTION.md)")
    record.names_the_faults(review.get("why"), [r["path"] for r in origins], where)
    gives, strange = measure(root / path, [root / r["path"] for r in origins])
    if min(gives) < RULES["gives"] or strange > RULES["strange"]:
        raise Refused(f"{where} is no joined picture: {' and '.join(f'{g:.1%}' for g in gives)} of the figure come from one origin alone, each has to give {RULES['gives']:.0%}; {strange:.1%} come from neither, at most {RULES['strange']:.0%} may. "
                      "One of the two saved anew, cropped or scaled is no joined picture")


def _all_tries(studio, papers):
    """Both sheets hold the same drawings, and none of these has a try left. One with a try left is bought again, not joined."""
    lines = studio.lines(papers[0]["unit"])
    asked = [set((lines[a["reservation"]].get("drawings") or {})) for a in papers]
    tries = NORTH["sheets"]["tries"]
    return asked[0] == asked[1] and bool(asked[0]) and all(sum(gate._counts(line) and name in (line.get("drawings") or {}) for line in lines.values()) >= tries for name in asked[0])


def measure(picture, origins):
    """([what each origin gives that the other has not], what neither has), as parts of the figure.

    Read are the cells of the grid, without their blurred rim. Each origin may lie a few cells aside; the one that has less of the picture is looked for only where the other one does not fit."""
    ours, theirs = _cells(picture), [_cells(o) for o in origins]
    if any(ours.shape != t.shape for t in theirs): return [0.0, 0.0], 1.0
    ground = np.median(ours[:4].reshape(-1, 3), axis=0)
    figure = np.abs(ours - ground).max(axis=2) > RULES["colour"]
    if not figure.any(): return [0.0, 0.0], 1.0
    far = range(-RULES["shift"], RULES["shift"] + 1)

    def fits(their, where): return max(((np.abs(ours - np.roll(their, (y, x), (0, 1))).max(axis=2) <= RULES["colour"]) & where for y in far for x in far), key=lambda m: m.sum())
    whole = [fits(t, figure) for t in theirs]
    main = int(whole[1].sum() > whole[0].sum())
    rest = figure & ~whole[main]
    other = fits(theirs[1 - main], rest)
    gives = {main: (whole[main] & ~whole[1 - main]).sum(), 1 - main: other.sum()}
    return [float(gives[i] / figure.sum()) for i in (0, 1)], float((rest & ~other).sum() / figure.sum())


def _cells(path):
    guard.fetched(path)
    size = RULES["cell"]
    with Image.open(path) as img: a = np.asarray(img.convert("RGB")).astype(int)
    high, wide = a.shape[0] // size, a.shape[1] // size
    inner = slice(size // 4, size - size // 4)
    return a[:high * size, :wide * size].reshape(high, size, wide, size, 3)[:, inner][:, :, :, inner].mean(axis=(1, 3))
