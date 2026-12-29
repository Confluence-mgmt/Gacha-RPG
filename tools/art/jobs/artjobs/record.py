"""asset.json: one for each asset, in the same folder as the file it describes. See ../README.md for the fields."""
import fcntl
import json
import os
import re
import time
from contextlib import contextmanager
from datetime import datetime, timezone

from . import Refused, amount, guard, keys  # noqa: F401  (amount: money is checked where it is read)

WHO = ("founder", "reviewer", "agent")


def now():
    return datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


def lock(root, wait=60):
    """One at a time, for spending and for changing a record. Others stand in line. Gives a function that lets go early."""
    return held(root / "artifacts" / "art" / "jobs.lock", wait, "another art job is just starting. Try again in a moment")


def job_lock(root, name):
    """Held by the living process for as long as it works on this job. The system lets go when the process ends, in any way."""
    return held(root / "artifacts" / "art" / "locks" / f"{name}.lock", 0, "this job is still running in another process. Let it come to its end")


@contextmanager
def held(path, wait, busy):
    path.parent.mkdir(parents=True, exist_ok=True)
    with open(path, "a+b") as handle:
        end = time.monotonic() + wait
        while True:
            try: fcntl.flock(handle, fcntl.LOCK_EX | fcntl.LOCK_NB); break
            except OSError:
                if time.monotonic() >= end: raise Refused(busy) from None
            time.sleep(0.1)
        free = [False]

        def release():
            if not free[0]: free[0] = True; fcntl.flock(handle, fcntl.LOCK_UN)
        try: yield release
        finally: release()


def home_of(paper):
    """The project a record lies in."""
    root = next((p.parent for p in reversed(paper.resolve().parents) if p.name in ("art-src", "artifacts")), None)
    if root is None: raise Refused(f"{paper} is not in art-src/ or artifacts/")
    return root


def update(paper, work):
    """Reads the record again and changes it under the lock, so nothing written meanwhile by someone else is lost."""
    paper = paper.resolve()
    with lock(home_of(paper)):
        record = read(paper)
        work(record)
        write(paper.parent, record)
    return record


def write(folder, record):
    new = folder / "asset.json.new"
    with open(new, "w", encoding="utf-8") as file:
        file.write(json.dumps(keys.clean_all(record), ensure_ascii=False, indent=2) + "\n")
        file.flush()
        os.fsync(file.fileno())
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


def names_the_faults(why, tries, where):
    """The approval of a picture that was joined from refused tries says for each of them which fault is gone. No measure can tell that (R116)."""
    told = []
    for path in tries:
        name = path.split("/still/")[-1].rsplit("/", 1)[0]
        said = re.search(rf"(?<![\w/-]){re.escape(name)}:([^;:]*)", why or "")
        told.append(" ".join(re.findall(r"[^\W\d_]{2,}", said[1].lower())) if said else "")
        if told[-1].count(" ") < 2 or told[-1] in told[:-1]:
            raise Refused(f"{where}: its approval does not say which fault of {name} is gone. For each refused try its own words: --why \"stand/level-0-1: the hands are closed now; stand_2/level-0-1: the helmet has its form again\"")


def review(paper, verdict, by, why):
    """Who chose what, and why. It counts only for exactly this file."""
    if by not in ("founder", "reviewer"): raise Refused("only the founder or a reviewer decides. The maker never approves its own work")
    if not why.strip(): raise Refused("say why, also for a rejected one: the record of choices is what can be protected (15.8)")

    def work(record):
        # Whether a painted picture is good is told by its parts, one by one, never by one word (north star, step 5).
        if record.get("kind") == "paint" and verdict == "approved": raise Refused("a painted picture is not approved by hand. What was seen decides, and the person's answer to each part: run.sh verdict, then run.sh ask and run.sh answer")
        file = _its_file(paper, record)
        guard.fetched(file)
        if not file.is_file() or guard.sha256(file) != record["file"]["sha256"]: raise Refused("the file is gone or is not the one the record describes")
        if verdict == "approved" and record.get("script"): names_the_faults(why, _refused_origins(paper, record), paper.parent.name)
        record["review"] = {"verdict": verdict, "by": by, "why": why, "date": now(), "sha256": record["file"]["sha256"]}
    after = update(paper, work)
    if verdict == "rejected":
        from .verdict import refuse  # Which needs this file itself.
        refuse(home_of(paper), paper.resolve(), ["review"])
    return after


def _refused_origins(paper, record):
    papers = {r["path"]: (home_of(paper) / r["path"]).parent / "asset.json" for r in record.get("references") or []}
    return [path for path, its in papers.items() if its.is_file() and (read(its).get("review") or {}).get("verdict") == "rejected"]


def change(paper, what, by):
    """After a hand edit: writes down what changed. The old approval ends, because it was for another file."""
    if by not in WHO: raise Refused(f"by is one of {', '.join(WHO)}. No names of people, the project is public")

    def work(record):
        if record.get("kind") == "paint": raise Refused("a painted picture is changed only by a repair (north star, step 6)")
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
