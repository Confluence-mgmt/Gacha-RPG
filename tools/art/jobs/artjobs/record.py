"""asset.json: one for each asset, in the same folder as the file it describes. See ../README.md for the fields."""
import json
import math
import os
from contextlib import contextmanager
from datetime import datetime, timezone

from . import Refused, guard
import media_ledger  # noqa: E402  (the Forge)

WHO = ("founder", "reviewer", "agent")


def now():
    return datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


def amount(value, what):
    """Money must be a real number. NaN is smaller than nothing and larger than nothing, so it would pass every limit."""
    if type(value) not in (int, float) or not math.isfinite(value) or value < 0: raise Refused(f"{what} must be a number, 0 or more. It is {value!r}")
    return value


@contextmanager
def lock(root):
    """One at a time, for spending and for changing a record. Gives a function that lets go early."""
    path = root / "artifacts" / "art" / "jobs.lock"
    path.parent.mkdir(parents=True, exist_ok=True)
    with open(path, "a+b") as handle:
        try: media_ledger._lock_file(handle)
        except OSError: raise Refused("another art job is just starting. Try again in a moment") from None
        free = [False]

        def release():
            if not free[0]: free[0] = True; media_ledger._unlock_file(handle)
        try: yield release
        finally: release()


def update(paper, work):
    """Reads the record again and changes it under the lock, so nothing written meanwhile by someone else is lost."""
    paper = paper.resolve()
    root = next((p.parent for p in reversed(paper.parents) if p.name in ("art-src", "artifacts")), None)
    if root is None: raise Refused(f"{paper} is not in art-src/ or artifacts/")
    with lock(root):
        record = read(paper)
        work(record)
        write(paper.parent, record)
    return record


def write(folder, record):
    new = folder / "asset.json.new"
    new.write_text(json.dumps(record, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    os.replace(new, folder / "asset.json")


def read(paper):
    try: record = json.loads(paper.read_text(encoding="utf-8"))
    except (OSError, ValueError): raise Refused(f"{paper} is not a record that can be read") from None
    if not isinstance(record, dict) or record.get("schema") != "asset.v1": raise Refused(f"{paper} is not an asset.v1 record")
    return record


def file_of(path):
    return {"name": path.name, "sha256": guard.sha256(path), "bytes": path.stat().st_size}


def _its_file(paper, record):
    return paper.parent / ((record.get("file") or {}).get("name") or "-")


def review(paper, verdict, by, why):
    """Who chose what, and why. It counts only for exactly this file."""
    if by not in ("founder", "reviewer"): raise Refused("only the founder or a reviewer decides. The maker never approves its own work")
    if not why.strip(): raise Refused("say why, also for a rejected one: the record of choices is what can be protected (15.8)")

    def work(record):
        file = _its_file(paper, record)
        if not file.is_file() or guard.sha256(file) != record["file"]["sha256"]: raise Refused("the file is gone or is not the one the record describes")
        record["review"] = {"verdict": verdict, "by": by, "why": why, "date": now(), "sha256": record["file"]["sha256"]}
    return update(paper, work)


def change(paper, what, by):
    """After a hand edit: writes down what changed. The old approval ends, because it was for another file."""
    if by not in WHO: raise Refused(f"by is one of {', '.join(WHO)}. No names of people, the project is public")

    def work(record):
        file = _its_file(paper, record)
        if not file.is_file(): raise Refused("the file of this record is gone")
        after = file_of(file)
        if after["sha256"] == record["file"]["sha256"]: raise Refused("the file is the same as before, there is nothing to record")
        record["changes"] = [*(record.get("changes") or []), {"what": what, "by": by, "date": now(), "from_sha256": record["file"]["sha256"]}]
        record["file"], record["review"] = after, None
    return update(paper, work)


def approved(record):
    seal = record.get("review") or {}
    return seal.get("verdict") == "approved" and seal.get("sha256") == (record.get("file") or {}).get("sha256")
