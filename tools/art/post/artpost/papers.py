"""Law 8: the picture read back from a large one keeps the papers of the large one, with what was changed."""
import hashlib
import json
import re
from datetime import datetime, timezone

import cv2
import numpy as np

from .look import Still
from .settings import SETTINGS, InputError


def figure_of(out):
    """What figure.json says about the unit this picture belongs to (art-src/units/<unit>): rows, frame, feet, crown. Empty without one."""
    for folder in out.resolve().parents:
        paper = folder / "figure.json"
        if not paper.is_file(): continue
        try: told = dict(json.loads(paper.read_text(encoding="utf-8")))
        except (ValueError, TypeError): raise InputError(f"{paper} cannot be read") from None
        if type(told.get("rows")) is not int or told["rows"] < 1: raise InputError(f"{paper}: rows must be a whole number, the height of the unit from head to foot")
        # Without a frame it is the usual one. The feet stand where that frame has them, whether they are named or not.
        frames, size = SETTINGS["pixels"]["frames"], told.get("frame", SETTINGS["pixels"]["frame"])
        if type(size) is not int or str(size) not in frames: raise InputError(f"{paper}: frame must be one of {', '.join(frames)}, it is {size!r}")
        crown, feet = told.get("crown"), told.setdefault("feet", frames[str(size)])
        if feet != frames[str(size)]: raise InputError(f"{paper}: feet must be {frames[str(size)]} on a frame of {size}, they are {feet!r}")
        if crown is not None and not (isinstance(crown, list) and len(crown) == 2 and all(type(v) is int for v in crown) and 0 <= crown[0] < size and 0 <= crown[1] < feet[1]):
            raise InputError(f"{paper}: crown must be [x, y], the top of the hair in the still, above the feet")
        if crown is None: told.pop("crown", None)  # Named but empty is the same as not marked.
        return told
    return {}


def faults(still):
    """What is wrong with a finished pixel still and its papers (law 8), as a list of words. Without Git LFS the picture is only a
    pointer that names its sum: then the picture itself is not looked at."""
    try: about, data = json.loads((still.parent / "asset.json").read_text(encoding="utf-8")), still.read_bytes()
    except (OSError, ValueError) as e: return [f"cannot be read ({type(e).__name__})"]
    text = lambda v: isinstance(v, str) and bool(v.strip())
    part = lambda name: about.get(name) if isinstance(about.get(name), dict) else {}
    said = [f"the papers have no {name}" for name, good in (
        ("prompt", text(about.get("prompt"))), ("model", text(about.get("model"))),
        ("date", text(about.get("date")) and bool(re.fullmatch(r"\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ", about["date"]))),
        ("terms", text(part("terms").get("read_on")) and any(text(part("terms").get(k)) for k in ("sentence", "page"))),
        ("cost", type(part("cost").get("usd")) in (int, float) and part("cost")["usd"] >= 0 and text(part("cost").get("state")))) if not good]
    pointer = data.startswith(b"version https://git-lfs")
    if part("file").get("sha256") != (data.split(b"sha256:")[1][:64].decode() if pointer else hashlib.sha256(data).hexdigest()): said.append("the papers describe another picture")
    if pointer: return said
    picture, told = cv2.imdecode(np.frombuffer(data, np.uint8), cv2.IMREAD_UNCHANGED), figure_of(still)
    size, most = told.get("frame", SETTINGS["pixels"]["frame"]), SETTINGS["pixels"]["colors"]
    if picture is None or picture.shape != (size, size, 4): return [*said, f"the canvas is not {size} x {size} with a clear background"]
    seen = picture[..., 3] > 0
    if not seen.any(): return [*said, "the picture is empty"]
    colors = len(np.unique(picture[seen][:, :3], axis=0))
    if colors > most: said.append(f"{colors} colors, {most} are the most")
    tall = told["feet"][1] - told["crown"][1] if "crown" in told else Still(picture).height
    if abs(tall - told["rows"]) > SETTINGS["pixels"]["height_off"]: said.append(f"{tall} rows high, its figure.json says {told['rows']}")
    return said


def save(picture, source, out, about):
    """Writes the picture, and beside it its asset.json when the source has one. Never over a picture that is there."""
    if out.suffix.lower() != ".png": raise InputError("--out must be a .png")
    papers = source.parent / "asset.json"
    if out.exists() or (papers.is_file() and (out.parent / "asset.json").exists()): raise InputError(f"{out.parent} holds a picture already. Take a new folder")
    ok, data = cv2.imencode(".png", picture)
    data = data.tobytes()
    was = hashlib.sha256(source.read_bytes()).hexdigest()
    record = None
    if papers.is_file():
        try: record = json.loads(papers.read_text(encoding="utf-8"))
        except ValueError: raise InputError(f"{papers} cannot be read") from None
        if (record.get("file") or {}).get("sha256") != was: raise InputError(f"{papers} describes another picture than {source.name}")
        now = datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")
        # The money stays with the large picture, and so does the approval: this one is looked at anew.
        # What names the paid request goes under "from", so that nobody asks for its bill twice.
        source_of = {key: record.pop(key) for key in ("reservation", "request_id", "ledger_status", "trial", "outcome", "try") if key in record}
        record["from"] = {**source_of, "sha256": was}
        record.update(cost={"usd": 0, "state": "part of the large picture"}, review=None, file={"name": out.name, "sha256": hashlib.sha256(data).hexdigest(), "bytes": len(data)})
        record["changes"] = [*(record.get("changes") or []), {"what": f"read back into its pixels by tools/art/post: {json.dumps(about)}", "by": "agent", "date": now, "from_sha256": was}]
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_bytes(data)
    if record: (out.parent / "asset.json").write_text(json.dumps(record, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    return bool(record)
