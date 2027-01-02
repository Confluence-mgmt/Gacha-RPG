"""Twenty painted items (T-261), and nothing wider. R123. R116 lets a reviewed change open the kind "still": this is the one for items. Names, sum, tries, models and the
pictures that go along stand in north_star.json, "items".

A job has nothing to choose: its words are put together here out of art-src/items/words.json, which is fixed by its fingerprint, and the plan and the measure for the hand go along
by theirs. Three ways, in this order: a sheet of several things, one sheet of the dearer painter when all tries of a sheet are used, and one thing alone when its sheet was bought.
The second sheet waits until the first has passed: its fingerprint under "passed", on main.
"""
import json

from . import Refused, gate, guard, reviewed
from .brief import NORTH

RULES = NORTH["items"]
SINGLE = "one_"


def words(root): return json.loads((root / RULES["words"]["file"]).read_text(encoding="utf-8"))


def ways(said):
    """{name of a job: (its way, its sheet, its things)}: all that can be bought here."""
    found = {}
    for sheet, things in said["things"].items():
        found[sheet] = ("sheet", sheet, list(things)); found[sheet + "_second"] = ("second", sheet, list(things))
        for thing in things: found[SINGLE + thing] = ("single", sheet, [thing])
    return found


def named(job): return job.get("kind") == "still" and job["unit"] == RULES["unit"]


def prompt(said, name):
    way, sheet, things = ways(said)[name]; text = said["things"][sheet]
    if way == "single": return " ".join([said["single"], said["plan"], said["hand"], f"It is {text[things[0]]}.", said["end"]])
    rows = [things[i:i + 4] for i in range(0, len(things), 4)]
    return " ".join([said["sheet"].format(count={12: "twelve", 8: "eight"}[len(things)], rows={3: "three", 2: "two"}[len(rows)]), said["plan"], said["hand"], *(f"{said['rows'][i]}: {'; '.join(text[t] for t in row)}." for i, row in enumerate(rows)), said["end"]])


def along(said, name):
    """[path]: the plan of this job, then the sheet that horn and vial come from."""
    way, sheet, things = ways(said)[name]; plan = f"plan_{things[0] if way == 'single' else name}"
    return [f"art-src/units/{RULES['unit']}/still/{plan}/{plan}.png", RULES["measure"]]


def made(root, name):
    """The whole job. art-src/items/job.py writes it into a file."""
    said = words(root); how = RULES["ways"][ways(said)[name][0]]
    return {"kind": "still", "unit": RULES["unit"], "name": name, "trial": "items", "model": how["model"], "resolution": how["size"], "shape": how["shape"], "level": 0, "references": along(said, name), "prompt": prompt(said, name)}


def _bought(studio):
    """{number: line} of all that was sent for this unit, by the ledger and by the records, whatever it is called. A lost one of the two frees nothing."""
    found = {n: line for n, line in studio.lines(RULES["unit"]).items() if "jobDir" in line}
    for paper, about in studio.records(RULES["unit"], "*").items():
        place, number = paper.parent.relative_to(studio.home / RULES["unit"]).as_posix(), about.get("reservation")
        if number and number not in found: found[number] = {"jobDir": place, "status": about.get("ledger_status", "done"), "code": about.get("code"), "actualUsd": about["cost"]["usd"], "sha256": (about.get("file") or {}).get("sha256")}
    return found


def _passed(sheet, before):
    """Has this sheet passed? A fingerprint under "passed" counts only when it is that of a picture that was really bought for this sheet."""
    sha = RULES["passed"].get(sheet)
    if sha and not any(line["status"] == "done" and line.get("sha256") == sha and line["jobDir"].split("/")[1] in (sheet, sheet + "_second") for line in before): raise Refused(f"passed: what stands there for {sheet} is the fingerprint of no sheet that was bought for it. Take it from the ledger of {RULES['unit']} ({RULES['ruling']})")
    return bool(sha)


def room(studio):
    """(spent, limit, whose): all twenty share the sum."""
    return round(sum(studio.cost(line, RULES["unit"]) for line in _bought(studio).values()), 6), RULES["usd"], f"the painted items ({RULES['ruling']}, T-261)"


def check(studio, job):
    """Nothing, or Refused with the way out."""
    root, why = studio.root, RULES.get("closed")
    if why: raise Refused(f"closed: {why}. Nothing more is bought on {RULES['ruling']}")
    file = RULES["words"]["file"]
    if not (root / file).is_file() or guard.sha256(root / file) != RULES["words"]["sha256"]: raise Refused(f"words: {file} is not the file that was reviewed. New words need a new fingerprint in north_star.json, on main, after a review ({RULES['ruling']})")
    said = words(root); all_ = ways(said)
    if job["name"] not in all_: raise Refused(f"\"{job['name']}\" is none of the twenty items of T-261 and none of their sheets. Nothing else is bought on {RULES['ruling']}: {', '.join(n for n, w in all_.items() if w[0] == 'sheet')}, or {SINGLE}<thing>")
    right = made(root, job["name"])
    for field in sorted({*right, *job} - {"level"}):
        if job.get(field) != right.get(field): raise Refused(f"{field}: a job for items has nothing to choose ({RULES['ruling']}). art-src/items/job.py {job['name']} writes it anew")
    for path in job["references"]:
        if not (picture := guard.inside(root, path, "reference")).is_file() or guard.sha256(picture) != RULES["along"].get(path): raise Refused(f"reference: {path} is not the picture that was reviewed. Its fingerprint is another one")
    reviewed.committed(root, [file])
    way, sheet, _ = all_[job["name"]]; before = list(_bought(studio).values())
    for line in before:
        if line["status"] == "reserved": raise Refused(f"{RULES['unit']}/{line['jobDir']} was sent and has not come back yet. One picture, looked at, then the next. First: run.sh resume <job file>, it costs nothing")
    name_of = lambda line: line["jobDir"].split("/")[1]; counted = [name_of(line) for line in before if gate._counts(line)]; came = {name_of(line) for line in before if line["status"] == "done"}
    first = next(iter(said["things"]))
    passed = {s: _passed(s, before) for s in said["things"]}
    if sheet != first and not passed[first]: raise Refused(f"{job['name']}: {first} comes first and has not passed yet. When a judge held it beside horn and vial, its fingerprint goes into north_star.json, \"passed\", on main ({RULES['ruling']})")
    if way != "single" and passed[sheet]: raise Refused(f"{job['name']}: {sheet} has passed. It is not bought again")
    tries = RULES["ways"][way]["tries"]
    if counted.count(job["name"]) >= tries: raise Refused(f"{job['name']}: {counted.count(job['name'])} of {tries} tries are used up. Stop and say so ({RULES['ruling']})")
    if way == "second":
        if counted.count(sheet) < RULES["ways"]["sheet"]["tries"]: raise Refused(f"{job['name']}: the dearer painter comes only when all tries of {sheet} are used ({RULES['ruling']})")
        if any(all_.get(n, [""])[0] == "second" for n in counted): raise Refused(f"{job['name']}: one sheet of the dearer painter for all, and it is used ({RULES['ruling']})")
    if way == "single":
        if not came & {sheet, sheet + "_second"}: raise Refused(f"{job['name']}: a thing is painted alone only when its sheet was bought and it failed there ({RULES['ruling']})")
        if (used := sum(n.startswith(SINGLE) for n in counted)) >= RULES["ways"]["single"]["all"]: raise Refused(f"{job['name']}: {used} of {RULES['ways']['single']['all']} single things are used up. Stop and say so ({RULES['ruling']})")
