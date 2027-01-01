"""Joins the two stands of the knight: the helmet with visor plate and cheek from the first try, all else and the swept crest from the second.

    python art-src/worlds/join.py <out folder>    writes knight.png there, 2048 x 2048 in cells of 8, and touches neither source

Nothing is painted but the outline where they meet. The result goes into art-src/units/en_knight/still/ by tools/art/jobs/run.sh still, with a --reference for each of the two (README.md)."""
import pathlib
import sys

import cv2
import numpy as np

STILLS = pathlib.Path(__file__).resolve().parents[1] / "units" / "en_knight" / "still"
CELL, UP = 8, 2  # The helmet stands two cells higher than in its own picture: there it hid the neck.

# In cells, each along the outside of its outline.
HELMET = [(106, 121), (106, 139), (108, 141), (111, 143), (115, 144), (120, 145), (123, 147), (142, 147), (145, 144), (147, 142), (149, 140), (150, 138), (150, 136), (149, 134), (149, 128), (146, 127), (143, 123), (141, 119),
          (139, 115), (136, 113), (133, 111), (114, 112), (110, 117)]
OLD_HELMET = [(106, 125), (106, 136), (113, 144), (142, 144), (152, 137), (152, 126), (146, 126), (142, 118), (141, 112), (130, 106), (114, 110)]
CREST = [(92, 131), (92, 128), (113, 107), (130, 107), (140, 115), (140, 118), (138, 118), (135, 115), (130, 113), (119, 113), (115, 115), (108, 121), (105, 125), (100, 127), (94, 131)]


def cells(name):
    a = cv2.imread(str(STILLS / name / "level-0-1" / "generated.png"))
    n = a.shape[0] // CELL
    inner = a.reshape(n, CELL, n, CELL, 3)[:, 2:6, :, 2:6].transpose(0, 2, 1, 3, 4).reshape(n, n, -1, 3)  # the rim of a cell is blurred
    return np.median(inner, axis=2).astype(np.uint8)


def mask(points, like): return cv2.fillPoly(np.zeros(like.shape[:2], np.uint8), np.int32([points]), 1).astype(bool)


def main(out):
    first, second = cells("stand"), cells("stand_2")
    ground, line = np.median(second[:60, :60].reshape(-1, 3), axis=0), np.uint8([32, 28, 33])
    made = second.copy()
    head = mask(HELMET, first)
    part = first.copy()
    part[head & (first[..., 1] > 90) & (np.arange(256)[:, None] > 138)] = line  # the trim of the shoulder that touched the chin
    rim = head & (cv2.erode(head.astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_CROSS, (3, 3))) == 0)
    part[rim] = line
    crest = mask(CREST, second) & ((second.max(axis=2).astype(int) - second.min(axis=2)) < 40)  # it is grey, the helmet and the ground are not
    made[mask(OLD_HELMET, second)] = ground
    head, part = np.roll(head, -UP, axis=0), np.roll(part, -UP, axis=0)
    made[head] = part[head]
    made[crest] = second[crest]
    out.mkdir(parents=True, exist_ok=True)
    cv2.imwrite(str(out / "knight.png"), np.kron(made, np.ones((CELL, CELL, 1), np.uint8)))


if __name__ == "__main__": main(pathlib.Path(sys.argv[1]))
