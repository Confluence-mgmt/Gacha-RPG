"""What was changed on purpose or lost on the way, said in words. A note does not fail a clip, it tells the reviewer where to look."""
import cv2
import numpy as np

from .finish import to_lab
from .settings import SETTINGS

NOTES = SETTINGS["notes"]


def _thin(pic):
    """How much of each pixel belongs to thin parts: hair, threads, straps."""
    thick = cv2.morphologyEx((pic[..., 3] > 127).astype(np.uint8), cv2.MORPH_OPEN, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (7, 7)))
    return np.where(cv2.dilate(thick, np.ones((5, 5), np.uint8)) > 0, 0, pic[..., 3] / 255.0)


def _off(still, first):
    """Difference in colour where both are solid. Softened, because the noise of the two differs."""
    lab = [to_lab(cv2.GaussianBlur(p[..., :3], (5, 5), 0).astype(np.float32)) for p in (still, first)]
    both = cv2.erode(((still[..., 3] > 250) & (first[..., 3] > 250)).astype(np.uint8), np.ones((7, 7), np.uint8)) > 0
    return np.where(both, np.linalg.norm(lab[0] - lab[1], axis=2), 0), both


def notes(still, first, removed):
    """still: the finished approved still. first: the finished first frame, which shows the same pose. removed: how far
    down each frame was moved. Gives the sentences and the middle of the place that changed most."""
    out, removed = [], np.asarray(removed, float)
    line = np.linspace(removed[0], removed[-1], len(removed))
    hop = float((removed - line).max())
    if hop > NOTES["hop_px"]:
        out.append(f"a rise of {hop:.0f} px in the middle of the clip was taken out as slow drift. If the figure should hop, set feet to leap")
    thin, kept = _thin(still), _thin(first)
    near = cv2.dilate((thin > .2).astype(np.uint8), np.ones((7, 7), np.uint8)) > 0
    if thin.sum() > NOTES["thin_px"]:
        share = float(kept[near].sum() / thin[near].sum())
        if share < NOTES["thin_kept"]: out.append(f"thin parts such as hair kept only {share:.0%} of their strength")
        # The mean colour of both, because a hair moves by a pixel.
        mean = [np.average(p[near][:, :3], axis=0, weights=t[near] + 1e-6) for p, t in ((still, thin), (first, kept))]
        shift = float(np.linalg.norm(np.subtract(*to_lab(np.float32(mean)))))
        if shift > NOTES["thin_shift"]: out.append("thin parts such as hair look different in colour, probably from screen light")
    off, both = _off(still, first)
    b, g, r = (still[..., k].astype(int) for k in range(3))
    warm = both & (r > g + 12) & (r > b + 12)
    if warm.sum() > 50:
        moved = float((off[warm] > NOTES["warm_shift"]).mean())
        if moved > NOTES["warm_share"]: out.append(f"{moved:.0%} of the brown and red parts look different from the approved still, probably from screen light")
    worst = cv2.blur(off + 40 * np.where(near, np.maximum(thin - kept, 0), 0), (15, 15))
    y, x = np.unravel_index(worst.argmax(), worst.shape)
    return out, [int(x), int(y)]
