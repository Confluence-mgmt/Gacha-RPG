"""Two paintings of Kaeda, True Arts and Super Arts (T-263), and nothing wider. R121. R116 keeps the kind "still" closed for a step of the north star
and lets a reviewed change open it: this is that change. Unit, names, sum, tries, models and the pictures that go along stand in north_star.json, "showcases".

A job has nothing to choose: its words are the ones brief.py makes from art-src/units/u01/brief/<step>.json, whose own rules (R95) hold as for every painting. The brief is
fixed by its fingerprint, so other words of the same hero are a change of that file, and are reviewed.
"""
from . import Refused, brief, gate, guard, reviewed
from .brief import NORTH

RULES = NORTH["showcases"]


def named(job): return job.get("kind") == "still" and job["unit"] == RULES["unit"] and job["name"] in RULES["pictures"]


def _bought(studio):
    """{number: line} of all that was sent under the two names, by the ledger and by the records. A lost one of the two frees nothing."""
    ours = lambda place: place.split("/")[:1] == ["still"] and place.split("/")[1] in RULES["pictures"]
    found = {n: line for n, line in studio.lines(RULES["unit"]).items() if ours(line["jobDir"])}
    for paper, about in studio.records(RULES["unit"], "still").items():
        place, number = paper.parent.relative_to(studio.home / RULES["unit"]).as_posix(), about.get("reservation")
        if ours(place) and number not in found: found[number or place] = {"jobDir": place, "status": about.get("ledger_status", "done"), "code": about.get("code"), "actualUsd": about["cost"]["usd"]}
    return found


def room(studio):
    """(spent, limit, whose): both pictures share the sum."""
    return round(sum(studio.cost(line, RULES["unit"]) for line in _bought(studio).values()), 6), RULES["usd"], f"the two showcases of {RULES['unit']} ({RULES['ruling']}, T-263)"


def check(studio, job):
    """Nothing, or Refused with the way out. Closed stands before all else: no job is good enough then."""
    if why := RULES.get("closed"): raise Refused(f"closed: {why}. Nothing more is bought on {RULES['ruling']}. Another painting of a hero needs a ruling of its own and a reviewed change of north_star.json, \"showcases\"")
    one, root = RULES["pictures"][job["name"]], studio.root
    if "drawings" in job: raise Refused("drawings: a painting is no sheet of drawings. Leave them out")
    if job["resolution"] not in RULES["models"].get(job["model"], ()): raise Refused(f"model: a showcase is painted by {' or '.join(f'{m} at ' + '/'.join(s) for m, s in RULES['models'].items())} ({RULES['ruling']})")
    square = "1:1" if "nano" in job["model"] else "auto"  # The other one is square by its size and takes no shape.
    if job["shape"] != square: raise Refused(f"shape: a showcase is square. For {job['model']} that is \"{square}\"")
    if job["references"] != list(one["along"]): raise Refused(f"references: to {job['name']} go, in this order, {' and '.join(one['along'])}")
    for path, sha in one["along"].items():
        if guard.sha256(guard.inside(root, path, "reference")) != sha: raise Refused(f"reference: {path} is not the picture that was reviewed. Its fingerprint is another one")
    words = brief.read(root, RULES["unit"], one["step"])
    if guard.sha256(root / brief.place(RULES["unit"], one["step"])) != one["brief"]: raise Refused(f"brief: {brief.place(RULES['unit'], one['step'])} is not the brief that was reviewed. New words need a new fingerprint in north_star.json, on main, after a review ({RULES['ruling']})")
    reviewed.committed(root, [brief.place(RULES["unit"], one["step"])])
    if job["prompt"] != brief.prompt(words, "figure", 1, False): raise Refused(f"prompt: these are not the words of {brief.place(RULES['unit'], one['step'])}. art-src/u01/showcase/job.py writes the job anew")
    before = _bought(studio)
    for line in before.values():
        if line["status"] == "reserved": raise Refused(f"{RULES['unit']}/{line['jobDir']} was sent and has not come back yet. One picture, looked at, then the next. First: run.sh resume <job file>, it costs nothing")
    used = sum(gate._counts(line) and line["jobDir"].split("/")[1] == job["name"] for line in before.values())
    if used >= RULES["tries"]: raise Refused(f"{RULES['unit']} {job['name']}: {used} of {RULES['tries']} tries are used up. Stop and say so ({RULES['ruling']})")
