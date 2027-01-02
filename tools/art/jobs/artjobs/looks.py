"""Three looks for Veska to choose from (T-262), and nothing wider. R124. R116 lets a reviewed change open the kind "still": this is the one for these proposals.

A job has nothing to choose: its words come out of art-src/looks/words.json, which is fixed by its fingerprint, and no picture goes along, so nobody's look can come in by one.
Two painters, each with its own tries. Nothing that is bought here goes into the app: it is shown to the person, who picks.
"""
import json

from . import Refused, gate, guard, reviewed
from .brief import NORTH

RULES = NORTH["looks"]
START, SECOND = "look_", "_second"


def words(root): return json.loads((root / RULES["words"]["file"]).read_text(encoding="utf-8"))


def ways(said): return {look + end: (way, look) for look in said["looks"] for way, end in (("first", ""), ("second", SECOND))}


def named(job): return job.get("kind") == "still" and job["unit"] == RULES["unit"] and str(job.get("name")).startswith(START)


def prompt(said, name):
    look = said["looks"][ways(said)[name][1]]; return " ".join([said["sheet"], said["hand"], said["body"], look["text"], look["sword"], said["tie"], said["end"]])


def made(root, name):
    """The whole job. art-src/looks/job.py writes it into a file."""
    said = words(root); how = RULES["ways"][ways(said)[name][0]]
    return {"kind": "still", "unit": RULES["unit"], "name": name, "trial": "looks", "model": how["model"], "resolution": how["size"], "shape": how["shape"], "level": 0, "references": [], "prompt": prompt(said, name)}


def _bought(studio):
    """{number: line} of every look that was sent, by the ledger and by the records. A lost one of the two frees nothing. The older pictures of this hero have other names."""
    found = {n: line for n, line in studio.lines(RULES["unit"]).items() if line.get("jobDir", "").startswith(f"still/{START}")}
    for paper, about in studio.records(RULES["unit"], "*").items():
        place, number = paper.parent.relative_to(studio.home / RULES["unit"]).as_posix(), about.get("reservation")
        if number and number not in found and place.startswith(f"still/{START}"): found[number] = {"jobDir": place, "status": about.get("ledger_status", "done"), "code": about.get("code"), "actualUsd": about["cost"]["usd"]}
    return found


def room(studio):
    """(spent, limit, whose): all looks share the sum."""
    return round(sum(studio.cost(line, RULES["unit"]) for line in _bought(studio).values()), 6), RULES["usd"], f"the looks of Veska ({RULES['ruling']}, T-262)"


def check(studio, job):
    """Nothing, or Refused with the way out."""
    root, why, file = studio.root, RULES.get("closed"), RULES["words"]["file"]
    if why: raise Refused(f"closed: {why}. Nothing more is bought on {RULES['ruling']}")
    if not (root / file).is_file() or guard.sha256(root / file) != RULES["words"]["sha256"]: raise Refused(f"words: {file} is not the file that was reviewed. New words need a new fingerprint in north_star.json, on main, after a review ({RULES['ruling']})")
    all_ = ways(words(root))
    if job["name"] not in all_: raise Refused(f"\"{job['name']}\" is none of the looks of T-262. Nothing else is bought on {RULES['ruling']}: {', '.join(all_)}")
    right = made(root, job["name"])
    for field in sorted({*right, *job} - {"level"}):
        if job.get(field) != right.get(field): raise Refused(f"{field}: a job for a look has nothing to choose ({RULES['ruling']}). art-src/looks/job.py {job['name']} writes it anew")
    reviewed.committed(root, [file]); before = list(_bought(studio).values())
    for line in before:
        if line["status"] == "reserved": raise Refused(f"{RULES['unit']}/{line['jobDir']} was sent and has not come back yet. One picture, looked at, then the next. First: run.sh resume <job file>, it costs nothing")
    used, tries = sum(line["jobDir"].split("/")[1] == job["name"] and gate._counts(line) for line in before), RULES["ways"][all_[job["name"]][0]]["tries"]
    if used >= tries: raise Refused(f"{job['name']}: {used} of {tries} tries are used up. Stop and say so ({RULES['ruling']})")
