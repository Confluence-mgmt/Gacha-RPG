"""What we read of a mannequin (tools/art/mannequin, T-171). The exact fields: ../README.md, "The mannequin"."""
import json
import math

import numpy as np
from PIL import Image

from . import Refused, guard
from .brief import NORTH


def place(unit, step): return f"art-src/units/{unit}/mannequin/{step}.json"


def _number(v): return type(v) in (int, float) and math.isfinite(v)


def read(root, unit, step):
    """{picture, sha256, arms, files} of the mannequin of this hero and step, or a no."""
    rel = place(unit, step)
    paper, rules, where = root / rel, NORTH["mannequin"], f"mannequin of {unit} {step}"
    if not paper.is_file(): raise Refused(f"{where}: there is none at {rel}. We pose the body ourselves, the model never invents one (north star, step 3)")
    try: about = json.loads(paper.read_text(encoding="utf-8"))
    except (OSError, ValueError): raise Refused(f"{where}: {rel} cannot be read") from None
    if not isinstance(about, dict): raise Refused(f"{where}: {rel} is not one JSON object")
    if about.get("hero") != unit: raise Refused(f"{where}: it is the body of {about.get('hero')}")
    if guard.words(about.get("step")) != guard.words(NORTH["steps"][step]["called"]): raise Refused(f"{where}: it is posed for {about.get('step')}")
    files = [rel]
    for part in ("picture", "pose"):
        it = about.get(part)
        if not isinstance(it, dict) or not isinstance(it.get("name"), str) or "/" in it["name"] or "\\" in it["name"]: raise Refused(f"{where}: {part} does not name its file and sha256")
        path = paper.parent / it["name"]
        guard.fetched(path)
        if not path.is_file() or guard.sha256(path) != it.get("sha256"): raise Refused(f"{where}: {it['name']} is not the file that was measured. Its fingerprint is another one")
        files.append(path.relative_to(root).as_posix())
    _sound(about, {**rules["always"], **(rules["showcase"] if NORTH["steps"][step]["showcase"] else {})}, where)
    picture = root / files[1]
    for text in guard.hidden_text(picture): guard.check_text(text, f"{where}, text inside the picture")
    with Image.open(picture) as img: whole = np.asarray(img.convert("RGB")).astype(int)
    # The body we posed is grey. A painted picture in its place would be painted again as a whole.
    if (whole.max(axis=2) - whole.min(axis=2)).max() > rules["colour_most"]: raise Refused(f"{where}: {files[1]} has colours. A mannequin is grey, this is a painted picture")
    return {"picture": files[1], "sha256": about["picture"]["sha256"], "arms": _arms(about.get("arms"), whole.shape, where), "files": files}


def _sound(about, needed, where):
    checks = about.get("checks")
    if about.get("sound") is not True or not isinstance(checks, list) or not checks: raise Refused(f"{where}: it is not sound. Pose it again until every check passes")
    seen = {}
    for one in checks:
        if not isinstance(one, dict) or not isinstance(one.get("check"), str) or not all(_number(one.get(k)) for k in ("value", "from", "to")): raise Refused(f"{where}: a check without its number")
        name, value = one["check"], one["value"]
        _, low, high = needed.get(name, (0, -math.inf, math.inf))
        # The word "sound" is worth nothing by itself: the number has to lie in its own limits, and in ours.
        if one.get("sound") is not True or not one["from"] - 1e-6 <= value <= one["to"] + 1e-6 or not low - 1e-6 <= value <= high + 1e-6: raise Refused(f"{where}: {name} {one.get('who', '')} is {value}. Pose it again")
        seen.setdefault(name, []).append(one.get("who"))
    for name, (often, _, _) in needed.items():
        if len(set(map(str, seen.get(name, ())))) < often: raise Refused(f"{where}: {name} was not measured{' on both sides' if often == 2 else ''}")


def _arms(arms, shape, where):
    """The joints of each arm in pixels of the picture, by the sides of the picture. Without them no rule can judge a forearm, so the person is asked."""
    if arms is None: return {}
    good = lambda p: isinstance(p, list) and len(p) == 2 and all(map(_number, p)) and 0 <= p[0] < shape[1] and 0 <= p[1] < shape[0]
    if not isinstance(arms, dict) or set(arms) - {"left", "right"} or not all(isinstance(a, list) and len(a) == 3 and all(map(good, a)) and a[0] != a[1] != a[2] for a in arms.values()):
        raise Refused(f"{where}: arms holds for left and right the shoulder, the elbow and the wrist, each [x, y] in the picture")
    return {"size": [shape[1], shape[0]], **arms}
