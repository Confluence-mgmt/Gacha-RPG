"""Six layers for the places of the fights of chapter 1 (T-285), and nothing wider. R125. R116 lets a reviewed change open the kind "still": this is the one for places.

A job has nothing to choose: its words come out of art-src/places/words.json, which is fixed by its fingerprint, and no picture goes along. The first place comes first, sky, floor and
camp: the three others wait until it stood behind a real fight and its middle layer has its fingerprint under "passed", on main.
"""
import json

from . import Refused, gate, guard, reviewed
from .brief import NORTH

RULES = NORTH["places"]


def words(root): return json.loads((root / RULES["words"]["file"]).read_text(encoding="utf-8"))


def named(job): return job.get("kind") == "still" and job["unit"] == RULES["unit"]


def prompt(said, name):
    layer = said["layers"][name]; cut = said["open"] if layer["cut"] == "open" else layer["cut"]; return " ".join(t for t in (said["hand"], said["world"], layer["text"], cut, said["end"]) if t)


def made(root, name):
    """The whole job. art-src/places/job.py writes it into a file."""
    return {"kind": "still", "unit": RULES["unit"], "name": name, "trial": "places", "model": RULES["model"], "resolution": RULES["size"], "shape": RULES["shapes"].get(name, RULES["shapes"]["*"]), "level": 0, "references": [], "prompt": prompt(words(root), name)}


def _bought(studio):
    """{number: line} of all that was sent for this unit, by the ledger and by the records, whatever it is called. A lost one of the two frees nothing."""
    found = {n: line for n, line in studio.lines(RULES["unit"]).items() if "jobDir" in line}
    for paper, about in studio.records(RULES["unit"], "*").items():
        place, number = paper.parent.relative_to(studio.home / RULES["unit"]).as_posix(), about.get("reservation")
        if number and number not in found: found[number] = {"jobDir": place, "status": about.get("ledger_status", "done"), "code": about.get("code"), "actualUsd": about["cost"]["usd"], "sha256": (about.get("file") or {}).get("sha256")}
    return found


def room(studio):
    """(spent, limit, whose): all layers share the sum."""
    return round(sum(studio.cost(line, RULES["unit"]) for line in _bought(studio).values()), 6), RULES["usd"], f"the places of the fights ({RULES['ruling']}, T-285)"


def check(studio, job):
    """Nothing, or Refused with the way out."""
    root, why, file = studio.root, RULES.get("closed"), RULES["words"]["file"]
    if why: raise Refused(f"closed: {why}. Nothing more is bought on {RULES['ruling']}")
    if not (root / file).is_file() or guard.sha256(root / file) != RULES["words"]["sha256"]: raise Refused(f"words: {file} is not the file that was reviewed. New words need a new fingerprint in north_star.json, on main, after a review ({RULES['ruling']})")
    layers = words(root)["layers"]
    if job["name"] not in layers: raise Refused(f"\"{job['name']}\" is none of the layers of T-285. Nothing else is bought on {RULES['ruling']}: {', '.join(layers)}")
    right = made(root, job["name"])
    for field in sorted({*right, *job} - {"level"}):
        if job.get(field) != right.get(field): raise Refused(f"{field}: a job for a place has nothing to choose ({RULES['ruling']}). art-src/places/job.py {job['name']} writes it anew")
    reviewed.committed(root, [file]); before = list(_bought(studio).values()); name_of = lambda line: line["jobDir"].split("/")[1]
    for line in before:
        if line["status"] == "reserved": raise Refused(f"{RULES['unit']}/{line['jobDir']} was sent and has not come back yet. One picture, looked at, then the next. First: run.sh resume <job file>, it costs nothing")
    first, sha = RULES["first"], RULES["passed"]
    if sha and not any(line["status"] == "done" and line.get("sha256") == sha and name_of(line) == first[-1] for line in before): raise Refused(f"passed: what stands there is the fingerprint of no {first[-1]} that was bought. Take it from the ledger of {RULES['unit']} ({RULES['ruling']})")
    if job["name"] not in first and not sha: raise Refused(f"{job['name']}: the first place comes first ({', '.join(first)}). When it has stood behind a real fight, the fingerprint of its {first[-1]} goes into north_star.json, \"passed\", on main ({RULES['ruling']})")
    used = sum(name_of(line) == job["name"] and gate._counts(line) for line in before)
    if used >= RULES["tries"]: raise Refused(f"{job['name']}: {used} of {RULES['tries']} tries are used up. Stop and say so ({RULES['ruling']})")
