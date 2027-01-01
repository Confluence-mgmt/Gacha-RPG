"""The second and last way a picture is bought (R116): sheets of pixel drawings of a body, and the shapes of an element, as a job of the kind "still".

They follow docs/MOTION.md, "Buying", not the north star. Which units, which sums and how many tries stand in north_star.json, "sheets". A job brings its
brief along: one entry for each drawing on the picture, whose words have to be in the words that are sent. What is bought here is counted from the ledger
by purse and by drawing, so another name for the job makes no new tries.
"""
import hashlib
import re

from . import Refused, gate, guard, joined, record
from .brief import NORTH, PEOPLE

RULES = NORTH["sheets"]
BODY, SHAPE = ("name", "shows", "weapon", "stands"), ("name", "shows")
# In the last sentence of a shape: "No person, no weapon, nothing else". Longer pieces may hide what they ask for.
NONE = re.compile(r"(no|nor|nothing|without)( \w+){0,3}")
# "This is not pixel art" says the words too.
AGAINST = re.compile(r"\b(not|no|never|without|nor|cannot|isnt|arent|dont|doesnt|instead|rather)( \w+){0,3}$")


def purse_of(unit):
    """(the purse, "body" or "shape"), or None: this unit buys nothing here."""
    for purse in RULES["purses"]:
        for shows, units in (("body", purse["bodies"]), ("shape", purse["shapes"])):
            if unit in units: return purse, shows
    return None


def _print(text): return hashlib.sha256("".join(guard.words(text)).encode()).hexdigest()[:16]


def facts(job):
    """Into the ledger, with the reservation: which drawings were asked for, by name and by their words."""
    return {"drawings": {gate.key(one["name"]): _print(one["shows"]) for one in job["drawings"]}}


def _bought(studio, purse):
    """[(unit, line)] of all that was sent through this door for one purse, by the ledgers and by the records. A lost one of the two frees nothing."""
    found = []
    for unit in (*purse["bodies"], *purse["shapes"]):
        lines = studio.lines(unit)
        found += [(unit, line) for line in lines.values() if line.get("kind") == "still" and line.get("drawings")]
        for paper, about in studio.records(unit, "still").items():
            if not about.get("drawings") or about.get("reservation") in lines: continue
            found.append((unit, {**facts(about), "status": about["ledger_status"], "code": about.get("code"), "jobDir": paper.parent.relative_to(studio.home / unit).as_posix(), "actualUsd": about["cost"]["usd"]}))
    return found


def room(studio, job):
    """(spent, limit, whose) for the sum that all units of this purse share."""
    purse, _ = purse_of(job["unit"])
    return round(sum(studio.cost(line, unit) for unit, line in _bought(studio, purse)), 6), purse["usd"], f"{purse['called']} ({RULES['ruling']})"


def check(studio, job):
    """Nothing, or Refused with the way out."""
    unit = job["unit"]
    here = purse_of(unit)
    if not here: raise Refused(f"a still of {unit} is not bought any more: the north star goes for it, as a job of the kind \"paint\" (R97). Sheets of pixel drawings are bought for {', '.join(u for p in RULES['purses'] for u in (*p['bodies'], *p['shapes']))} alone ({RULES['ruling']})")
    purse, shows = here
    rules, plain = RULES[shows], " ".join(guard.words(job["prompt"]))
    _brief(job, shows, rules, plain)
    _open(job, shows)
    if job["resolution"] not in rules["models"].get(job["model"], ()): raise Refused(f"model: a {shows} is drawn by {' or '.join(f'{m} at ' + '/'.join(s) for m, s in rules['models'].items())} ({RULES['ruling']})")
    if rules.get("shape") not in (None, job["shape"]): raise Refused(f"shape: a sheet of drawings is {rules['shape']} (docs/MOTION.md, Buying)")
    for said in rules["says"]:
        if f" {said} " not in f" {plain} ": raise Refused(f"prompt: it does not say \"{said}\" (docs/MOTION.md, Buying)")
        for piece in _pieces(job["prompt"], r"[.;:!?\n]"):
            if any(AGAINST.search(piece[:at.start()].strip()) for at in re.finditer(rf"\b{said}\b", piece)): raise Refused(f"prompt: it says \"{said}\" only to rule it out. A sheet is that (docs/MOTION.md, Buying)")
    if shows == "shape" and (found := PEOPLE.search(_asked(job["prompt"]))): raise Refused(f"prompt: \"{found[0]}\" speaks of a figure. {unit} holds the shapes of an element and nobody in them")
    _references(studio, job, shows)
    _tries(studio, job, purse)
    _share(studio, job, purse)


def _brief(job, shows, rules, plain):
    fields = BODY if shows == "body" else SHAPE
    drawings = job.get("drawings")
    if not drawings: raise Refused(f"brief: this job says nothing about its drawings. \"drawings\" holds one entry for each of them: {', '.join(fields)} (README, Sheets)")
    if len(drawings) > rules["most"]: raise Refused(f"brief: at most {rules['most']} on one picture, these are {len(drawings)}")
    names, prints = set(), set()
    for one in drawings:
        if not isinstance(one, dict) or set(one) != set(fields) or not all(isinstance(v, str) for v in one.values()): raise Refused(f"brief: each drawing of a {shows} says {', '.join(fields)}, nothing more and nothing less")
        if not re.fullmatch(r"[a-z][a-z0-9_]{0,30}", one["name"]): raise Refused("brief: the name of a drawing is a plain id such as wind_up")
        for field in fields[1:]:
            words = guard.words(one[field])
            if len(words) < 3: raise Refused(f"brief: {one['name']}: {field} says nothing yet. At least three words")
            if f" {' '.join(words)} " not in f" {plain} ": raise Refused(f"brief: {one['name']}: what {field} says is not in the prompt word for word, so nobody would draw it")
        names.add(gate.key(one["name"])); prints.add(_print(one["shows"]))
    if len(names) < len(drawings) or len(prints) < len(drawings): raise Refused("brief: the same drawing stands there twice")


def _closed(): return {"".join(guard.words(w)) for w in (*RULES["closed"], *NORTH["steps"])} - {"arts"}


def _names_a_step(name):
    flat = gate.key(name)
    return bool(re.fullmatch(r"arts\d*", flat)) or any(w in flat for w in _closed()) or any(name.startswith(s) for s in NORTH["finished"])


def _pieces(prompt, ends): return [" ".join(guard.words(p)) for p in re.split(ends, prompt)]


def _open(job, shows):
    """No step of the north star comes in here, whatever it is called. Told by names and words; a picture that is only described cannot be told (README)."""
    closed = _closed()
    for name in (job["name"], job.get("trial", ""), *(one["name"] for one in job["drawings"])):
        if _names_a_step(name): raise Refused(f"\"{name}\" is a step of the north star. That is painted as a job of the kind \"paint\", never as a sheet ({RULES['ruling']})")
    said = guard.words(job["prompt"])
    for size in (1, 2, 3):
        for i in range(len(said) - size + 1):
            if (flat := "".join(said[i:i + size])) in closed or flat.removesuffix("s") in closed: raise Refused(f"prompt: \"{' '.join(said[i:i + size])}\" asks for a step of the north star. That is painted as a job of the kind \"paint\", never as a sheet ({RULES['ruling']})")


def _asked(prompt):
    """The words without what is only ruled out."""
    return " , ".join(re.sub(r"\bhand (painted|drawn)\b", "", p) for p in _pieces(prompt, r"[.,;:!?\n]") if not NONE.fullmatch(p))


def _references(studio, job, shows):
    root, unit, refused = studio.root, job["unit"], gate.refused_ones(studio, job["unit"])
    bad = {one["picture"] for one in refused}
    if shows == "body" and not job["references"]: raise Refused("references: a body is drawn after a picture of it or after its size guide, never from words alone (docs/MOTION.md, Buying)")
    for name in job["references"]:
        path = gate._real(root, name, "reference")
        about = guard.check_picture(root, path, "reference")
        if about.get("unit") != unit and not (shows == "body" and path in RULES["measure"]): raise Refused(f"reference: {name} shows {about.get('unit')}. To a sheet of {unit} go its own pictures" + (f", and as the measure of the finish {' or '.join(RULES['measure'])}" if shows == "body" else ""))
        if path in RULES["measure"] and shows == "body": behind = [(path, about["file"]["sha256"], about, False)]
        else: behind = _behind(studio, path, about["file"]["sha256"], about, bad)
        for source, sha, its, is_origin in behind:
            if (step := gate.step_of(source, its)) or path not in RULES["measure"] and any(_names_a_step(part.rsplit(".", 1)[0]) for part in source.split("/")[4:]):
                raise Refused(f"reference: {name} is or was cut out of a finished picture{f' of {step}' if step else ''}: {source}. A sheet starts from the figure in pixels")
            if source not in RULES["measure"] and its.get("unit") != unit: raise Refused(f"reference: {name} was made from {source}, which shows {its.get('unit')}. To a sheet of {unit} go its own pictures")
            # The two tries behind a joined picture: what is told of them by name stays, that they were refused does not count against it. And it may look like them.
            parts = _joined_from(studio, its, bad)
            against = () if is_origin else [one for one in refused if one["picture"] not in parts]
            gate.not_refused(root, source, sha, "reference", against, _we_bought(studio, its))


def _we_bought(studio, about):
    """The ledger knows it. A number that somebody typed into the record is none."""
    line = studio.lines(about["unit"]).get(about["reservation"]) if about.get("reservation") and about.get("unit") else None
    return bool(line) and line["status"] == "done" and line.get("sha256") == (about.get("file") or {}).get("sha256")


def _joined_from(studio, about, bad):
    """The refused pictures that a script joined into this one, by their sha256. Nothing for a picture without a script, or with good origins only."""
    if not about.get("script") or _we_bought(studio, about): return set()
    return {r["sha256"] for r in about.get("references") or []} & bad


def _behind(studio, path, sha, about, bad, seen=(), is_origin=False):
    """The picture, and all that it was cut out or copied from by hand. What was drawn anew by a seller stands on its own. Last in each: is it a refused try behind a joined picture that may go along?"""
    yield path, sha, about, is_origin
    if _we_bought(studio, about): return
    parts = _joined_from(studio, about, bad)
    if parts: joined.excused(studio, path, about, lambda its: _we_bought(studio, its), bad)
    for ref in about.get("references") or []:
        if ref["path"] not in (*seen, path): yield from _behind(studio, ref["path"], ref["sha256"], record.read((studio.root / ref["path"]).parent / "asset.json"), bad, (*seen, path), ref["sha256"] in parts)


def _tries(studio, job, purse):
    before = _bought(studio, purse)
    for unit, line in before:
        if line["status"] == "reserved": raise Refused(f"{unit}/{line['jobDir']} was sent and has not come back yet. One sheet, looked at, then the next. First: run.sh resume <job file>, it costs nothing")
    for name, words in facts(job)["drawings"].items():
        used = sum(gate._counts(line) and unit == job["unit"] and (name in line["drawings"] or words in line["drawings"].values()) for unit, line in before)
        if used >= RULES["tries"]: raise Refused(f"{job['unit']} {name}: {used} of {RULES['tries']} tries for this drawing are used up, whatever the job is called. Take the better one, or another way (docs/MOTION.md, {RULES['ruling']})")


def _share(studio, job, purse):
    """What one unit may take of a sum that many share."""
    if "each" not in purse: return
    spent = round(sum(studio.cost(line, unit) for unit, line in _bought(studio, purse) if unit == job["unit"]), 6)
    if round(spent + purse["sheet"], 6) > purse["each"]: raise Refused(f"budget: {job['unit']} used {spent:.2f} of its {purse['each']:.2f} USD in {purse['called']}, and one more sheet may cost {purse['sheet']:.2f} ({RULES['ruling']})")
