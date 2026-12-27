"""What a script measures by itself (step 5.1 of the north star): the hue of the eyes, and what a repair changed outside its spot."""
import numpy as np


def hue(pic, iris, least=.25):
    """The middle hue (0 to 360) of the coloured pixels in an ellipse (x, y, radius x, radius y), or None if the eye has no colour."""
    x0, y0, rx, ry = iris
    y, x = np.mgrid[:pic.shape[0], :pic.shape[1]]
    spot = pic[((x - x0) / rx) ** 2 + ((y - y0) / ry) ** 2 <= 1].astype(float) / 255
    if not len(spot):
        return None
    top, low = spot.max(axis=1), spot.min(axis=1)
    wide = top - low
    good = (wide > least * np.maximum(top, 1e-6)) & (top > .2)
    if good.sum() < max(5, .1 * len(spot)):
        return None
    r, g, b = spot[good].T
    top, wide = top[good], wide[good]
    angle = np.where(top == r, (g - b) / wide % 6, np.where(top == g, (b - r) / wide + 2, (r - g) / wide + 4)) * np.pi / 3
    # Weighted by how coloured a pixel is, on the circle: 359 and 1 are neighbours.
    return float(np.degrees(np.angle((wide * np.exp(1j * angle)).sum())) % 360)


def apart(one, other):
    """The distance of two hues on the circle, 0 to 180, or None."""
    return None if one is None or other is None else abs((one - other + 180) % 360 - 180)


def eyes(pic, left, right, card=None, limits=None):
    """"no", "look" or "fine", with the numbers. An eye without a colour that can be measured is "look", and so is
    a tiny one, whatever its hue: a person decides."""
    limits = limits or {"between_eyes": 15, "card_look": 15, "card_no": 25, "look_under": 12}
    a, b = hue(pic, left), hue(pic, right)
    out = {"left": a, "right": b, "between": apart(a, b)}
    verdict = "look" if out["between"] is None else "no" if out["between"] > limits["between_eyes"] else "fine"
    if card is not None:
        far = [d for d in (apart(a, card), apart(b, card)) if d is not None]
        out["from_card"] = max(far) if far else None
        if far and max(far) > limits["card_no"]:
            verdict = "no"
        elif far and max(far) > limits["card_look"] and verdict == "fine":
            verdict = "look"
    out["across"] = 2 * min(*left[2:], *right[2:])
    if out["across"] < limits.get("look_under", 0):
        verdict = "look"
    return {**out, "verdict": verdict}


def outside(before, after, spot):
    """What a repair changed outside its spot. spot: a box (x, y, wide, high) or a mask of the size of the picture (over 0 is inside)."""
    if before.shape != after.shape:
        return {"pixels": before.shape[0] * before.shape[1], "most": 255, "box": None, "verdict": "no", "why": "another size"}
    if isinstance(spot, np.ndarray):
        inside = (spot if spot.ndim == 2 else spot.max(axis=2)) > 0
        if inside.shape != before.shape[:2]:
            raise ValueError("the mask has another size than the picture")
    else:
        x, y, wide, high = spot
        inside = np.zeros(before.shape[:2], bool)
        inside[max(0, y):y + high, max(0, x):x + wide] = True
    step = np.abs(before.astype(int) - after.astype(int)).max(axis=2) * ~inside
    rows, columns = np.nonzero(step)
    box = [int(columns.min()), int(rows.min()), int(np.ptp(columns)) + 1, int(np.ptp(rows)) + 1] if len(rows) else None
    return {"pixels": len(rows), "most": int(step.max()), "box": box, "verdict": "no" if len(rows) else "fine"}
