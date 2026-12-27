"""Cuts the parts out of a picture, enlarges them and lays each beside the same part of the measure (step 5.3 of the north star)."""
import numpy as np
from PIL import Image, ImageDraw
from . import pictures

SIDE = 720       # one half of a sheet. Wider sheets would be made smaller again before a judge sees them.
WHOLE = 1500     # the longest side of a whole figure
GAP = 24
GROUND = (128, 128, 128)
VIEWS = ("eyes", "hand", "leg", "arm", "figure")


def cut(pic, box, side=SIDE):
    """The box of the picture, as large as fits. What lies outside the picture is grey."""
    x, y, wide, high = box
    whole = Image.new("RGB", (wide, high), GROUND)
    whole.paste(Image.fromarray(pic), (-x, -y))
    more = side / max(wide, high)
    return whole.resize((round(wide * more), round(high * more)), Image.Resampling.LANCZOS)


def sheet(part, measure=None):
    """A at the left is what is judged, B at the right is the measure. A letter over each, nothing else."""
    halves = [part] + ([measure] if measure is not None else [])
    out = Image.new("RGB", (SIDE * len(halves) + GAP * (len(halves) + 1), max(h.height for h in halves) + 40 + GAP), GROUND)
    pen = ImageDraw.Draw(out)
    for i, half in enumerate(halves):
        x = GAP + i * (SIDE + GAP)
        out.paste(half, (x, 40))
        pen.text((x, 6), "AB"[i], fill=(255, 255, 255), font_size=28)
    return np.asarray(out)


def box_of(places, view, where):
    try:
        found = places[view][where]
    except KeyError:
        raise pictures.Wrong(f"no box for {view} {where}. Write one into the file of the boxes: x, y, wide, high") from None
    return found["box"] if view == "eyes" else found


def arm_frame(joints):
    """The box round an arm, from the joints of the mannequin, and how much it is enlarged. It is the same whatever the painted arm does."""
    xs, ys = zip(*joints)
    side = round(max(max(xs) - min(xs), max(ys) - min(ys)) * 1.9)
    return [round((max(xs) + min(xs) - side) / 2), round((max(ys) + min(ys) - side) / 2), side, side], 1000 / side


def view(pic, places, name, where, measure_pic, measure_places):
    """One sheet. A leg has no measure: the measure is cut at the thigh."""
    if name == "figure":
        whole = Image.fromarray(pic)
        whole.thumbnail((WHOLE, WHOLE), Image.Resampling.LANCZOS)
        return np.asarray(whole)
    if name == "arm":
        return np.asarray(cut(pic, arm_frame(box_of(places, name, where))[0], 1000))
    part = cut(pic, box_of(places, name, where), 1000 if name == "leg" else SIDE)
    if name == "leg":
        return np.asarray(part)
    return sheet(part, cut(measure_pic, box_of(measure_places, name, where)))


def all_of(pic, places, measure_pic, measure_places):
    """Every sheet that the boxes allow: name -> picture."""
    out = {"figure": view(pic, places, "figure", None, measure_pic, measure_places)}
    for name in ("eyes", "hand", "leg", "arm"):
        for where in places.get(name, {}):
            out[f"{name}_{where}"] = view(pic, places, name, where, measure_pic, measure_places)
    return out
