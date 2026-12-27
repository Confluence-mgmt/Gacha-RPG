"""Law 8: the picture read back from a large one keeps the papers of the large one, with what was changed."""
import hashlib
import json
from datetime import datetime, timezone

import cv2

from .settings import SETTINGS, InputError


def figure_of(out):
    """What figure.json says about the unit this picture belongs to (art-src/units/<unit>): rows, frame, feet, crown. Empty without one."""
    for folder in out.resolve().parents:
        paper = folder / "figure.json"
        if not paper.is_file(): continue
        try: told = dict(json.loads(paper.read_text(encoding="utf-8")))
        except (ValueError, TypeError): raise InputError(f"{paper} cannot be read") from None
        if type(told.get("rows")) is not int or told["rows"] < 1: raise InputError(f"{paper}: rows must be a whole number, the height of the unit from head to foot")
        frames = SETTINGS["pixels"]["frames"]
        if "frame" in told and frames.get(str(told["frame"])) != told.get("feet"): raise InputError(f"{paper}: frame and feet must be one of {frames}")
        crown, feet = told.get("crown"), told.setdefault("feet", [128, 232])
        if crown is not None and not (isinstance(crown, list) and len(crown) == 2 and all(type(v) is int for v in crown) and 0 <= crown[0] < told.get("frame", 256) and 0 <= crown[1] < feet[1]):
            raise InputError(f"{paper}: crown must be [x, y], the top of the hair in the still, above the feet")
        return told
    return {}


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
