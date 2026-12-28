"""One repair of one spot (north star, step 6): cut out with its surroundings, enlarged, painted, scaled back, pasted through the same mask.

The seller's own mask is never trusted to leave the rest alone. Every pixel outside the spot is taken from the old picture, and
that is looked at once more before the file is kept.
"""
import io
import math

import numpy as np
from PIL import Image

from . import Refused
from .brief import NORTH

SOFT = 6  # pixels inside the spot over which new and old melt together


def spot_of(size, box):
    """The part with a tenth around it, inside the picture."""
    (wide, high), (x, y, w, h) = size, box
    more = round(max(w, h) * .1)
    left, top, right, low = max(0, x - more), max(0, y - more), min(wide, x + w + more), min(high, y + h + more)
    if right <= left or low <= top: raise Refused("repair: the part lies outside the picture")
    if (right - left) * (low - top) > NORTH["repair"]["most"] * wide * high: raise Refused(f"repair: the spot is {(right - left) * (low - top) / (wide * high):.0%} of the picture, at most {NORTH['repair']['most']:.0%} may be painted again. A finished picture is never painted again as a whole")
    return [left, top, right - left, low - top]


def frame_of(size, spot):
    """A square around the spot, three times as long as it, moved until it lies inside the picture."""
    side = min(3 * max(spot[2:]), *size)
    return [min(max(0, round(at + long / 2 - side / 2)), whole - side) for at, long, whole in zip(spot[:2], spot[2:], size)] + [side, side]


def cut_out(data, spot):
    """(what is sent, its mask, how much it is enlarged). White is painted."""
    with Image.open(io.BytesIO(data)) as img: whole, colours = _plain(img), img.info.get("icc_profile")
    x, y, wide, high = frame_of(whole.size, spot)
    times = math.ceil(NORTH["repair"]["smallest"] / min(wide, high))
    part = whole.convert("RGB").crop((x, y, x + wide, y + high)).resize((wide * times, high * times), Image.Resampling.LANCZOS)
    mask = np.zeros((high * times, wide * times, 3), np.uint8)
    left, top = (spot[0] - x) * times, (spot[1] - y) * times
    mask[top:top + spot[3] * times, left:left + spot[2] * times] = 255
    return _png(part, colours), _png(Image.fromarray(mask)), times


class OtherForm(ValueError):
    """The answer has another shape than the square that was sent."""


def paste(data, painted, spot):
    """The old picture with the new spot, as PNG bytes."""
    with Image.open(io.BytesIO(data)) as img: old, colours = np.array(_plain(img)), img.info.get("icc_profile")
    x, y, wide, high = frame_of((old.shape[1], old.shape[0]), spot)
    with Image.open(io.BytesIO(painted)) as img:
        if not .97 < img.width / img.height * high / wide < 1.03: raise OtherForm("it has another form than what was sent")
        new = np.asarray(img.convert("RGB").resize((wide, high), Image.Resampling.LANCZOS)).astype(float)
    left, top, w, h = spot
    # 1 in the middle of the spot, less towards its rim, never anything outside.
    rows, columns = (np.minimum(np.arange(1, n + 1), np.arange(n, 0, -1)) for n in (h, w))
    share = np.clip(np.minimum.outer(rows, columns) / (SOFT + 1), 0, 1)[..., None]
    out = old.copy()
    was = old[top:top + h, left:left + w, :3]
    out[top:top + h, left:left + w, :3] = np.round(new[top - y:top - y + h, left - x:left - x + w] * share + was * (1 - share))
    same = (out == old).all(axis=2)
    same[top:top + h, left:left + w] = True
    if not same.all(): raise ValueError("a pixel outside the spot changed")
    return _png(Image.fromarray(out), colours)


def _plain(img):
    if img.mode not in ("RGB", "RGBA"): raise Refused(f"repair: the picture is of the kind {img.mode}, only RGB and RGBA are cut and pasted without a loss")
    img.load()
    return img.copy()


def _png(img, colours=None):
    """colours: the profile of the old picture. Without it the same numbers would show as other colours."""
    out = io.BytesIO()
    img.save(out, "PNG", icc_profile=colours)
    return out.getvalue()
