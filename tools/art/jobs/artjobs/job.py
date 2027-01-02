"""Runs one job of one of the kinds in KINDS, such as one still, one clip or one pose. One paid request at most.

Order matters. Everything that can say no comes before the first request. The money is held in the ledger before anything
is sent, and every later step is written into the ledger before our record follows. So the ledger is right after a crash at
any point, and the record is made to follow it (_sync).
"""
import hashlib
import json
import os
import re
import sys
from contextlib import nullcontext
from datetime import datetime, timedelta, timezone
from pathlib import Path

import cv2
from PIL import Image

from . import JOBS, PROJECT, SETTINGS, Refused, gate, guard, items, keys, looks, mend, models, places, provider, purse, record, reviewed, sheets, showcases, terms, verdict
from .ledger import Ledger
from .pretend import KEY, PretendFal, PretendLab
from .mend import cut_out
from .provider import Client, LabClient, ProviderError

LIMITS, ACTIONS = SETTINGS["limits"], SETTINGS["actions"]
FIELDS = {"unit": str, "action": str, "still": str, "motion": str, "seconds": int, "model": str, "resolution": str, "level": int}
STILL_FIELDS = {"kind": str, "unit": str, "name": str, "prompt": str, "references": list, "model": str, "resolution": str, "shape": str, "level": int}
PLACE = {"kind": str, "unit": str, "action": str, "pose": str}
# Each kind of job: the folder of its results, its fields, and the field with its words, if it has any.
#   pose     one change to the approved still. Always from the still, never from the pose before
#   repair   one change under a mask, to a pose that was made
#   paint    a painted picture by docs/ART_NORTH_STAR.md: a draft, a final or a repair (gate.py)
#   still    bought only as a sheet of pixel drawings or a shape of an element (sheets.py), as one of two paintings of Kaeda (showcases.py), as the twenty items of T-261 (items.py), as the three looks of T-262 (looks.py), and as the layers of places of T-285 (places.py). No other kind may be bought
#   pixels   a large picture turned into pixels with the colors of the still
#   joints   where the joints of the still are, for poses by skeleton
KINDS = {
    "clip": ("clips", FIELDS, "motion"),
    "still": ("still", STILL_FIELDS, "prompt"),
    "pose": ("poses", {**PLACE, "still": str, "change": str, "model": str, "resolution": str, "level": int}, "change"),
    "repair": ("repairs", {**PLACE, "picture": str, "boxes": list, "change": str, "model": str, "resolution": str, "level": int}, "change"),
    "pixels": ("pixels", {**PLACE, "picture": str, "still": str, "model": str, "level": int}, None),
    "joints": ("joints", {"kind": str, "unit": str, "name": str, "still": str, "model": str, "level": int}, None),
    "paint": ("paint", {"kind": str, "unit": str, "step": str, "stage": str, "references": list, "model": str, "resolution": str, "level": int}, None),
}
# May be left out. trial: a short name of the way that is tried. guide: a recorded picture that shows only where the limbs are.
# joints and looks: for poses by skeleton.
MORE = {**dict.fromkeys(KINDS, {"trial": str}), "pose": {"trial": str, "guide": str, "joints": dict, "looks": str}, "paint": {"picture": str, "part": str}, "still": {"trial": str, "drawings": list}}
STARTS = {"clip": {"resolution": "720p"}, "still": {"resolution": "1K", "shape": "auto", "references": []}, "pose": {"resolution": "2K"}, "repair": {"resolution": "2K"}, "paint": {"references": []}}
KEYS = {"fal.ai": "FAL_KEY", "PixelLab": "PIXELLAB_KEY"}
FORMATS = {"PNG": ".png", "JPEG": ".jpg", "WEBP": ".webp"}
ENDINGS = {"image/png": ".png", "image/jpeg": ".jpg", "image/webp": ".webp"}


def code_sha256():
    """Which version of our tool made an asset: one number for its code and its lists."""
    whole = hashlib.sha256()
    for path in sorted([*(JOBS / "artjobs").glob("*.py"), *JOBS.glob("*.json")]): whole.update(path.name.encode() + b"\0" + path.read_bytes())
    return whole.hexdigest()


def load(path):
    try: job = json.loads(Path(path).read_text(encoding="utf-8"))
    except (OSError, ValueError) as e: raise Refused(f"{path}: not a job file that can be read ({type(e).__name__})") from None
    if not isinstance(job, dict): raise Refused(f"{path}: a job is one JSON object")
    return _whole(job, path)


def _whole(job, path):
    kind = job.get("kind", "clip")
    if not isinstance(kind, str) or kind not in KINDS or "kind" in job and kind == "clip":
        raise Refused(f"{path}: kind is \"still\", {', '.join(k for k in KINDS if k not in ('clip', 'still'))}, or left out for a clip")
    fields, more = KINDS[kind][1], MORE[kind]
    job = {**STARTS.get(kind, {}), "level": 0, **job}
    odd, missing = sorted(set(job) - set(fields) - set(more)), sorted(set(fields) - set(job))
    if odd: raise Refused(f"{path}: unknown fields: {', '.join(odd)}")
    if missing: raise Refused(f"{path}: missing fields: {', '.join(missing)}")
    wrong = [k for k, what in {**fields, **more}.items() if k in job and (type(job[k]) is not what or job[k] == "")]
    if "references" in fields and type(job["references"]) is list and any(not isinstance(r, str) or not r for r in job["references"]): wrong.append("references")
    if wrong: raise Refused(f"{path}: wrong or empty: {', '.join(wrong)}")
    if not re.fullmatch(r"[a-z][a-z0-9_]{1,30}", job["unit"]): raise Refused(f"{path}: unit is a plain id such as u01")
    for name, such in (("name", "battle"), ("pose", "wind_up"), ("trial", "a"), ("step", "true_arts")):
        if name in job and not re.fullmatch(r"[a-z][a-z0-9_]{0,30}", job[name]): raise Refused(f"{path}: {name} is a plain id such as {such}")
    if kind == "paint" and (job["stage"] not in gate.STAGES or job["level"]): raise Refused(f"{path}: stage is one of {', '.join(gate.STAGES)}, and level is for the other kinds")
    if kind == "repair" and not (job["boxes"] and all(isinstance(b, list) and len(b) == 4 and all(type(n) is int and n >= 0 for n in b) and b[2] and b[3] for b in job["boxes"])):
        raise Refused(f"{path}: boxes is a list of [x, y, width, height] in pixels of the picture, the parts that may change")
    if "action" in job and job["action"] not in ACTIONS: raise Refused(f"{path}: action is one of {', '.join(ACTIONS)}")
    if job["level"] not in (0, 1): raise Refused(f"{path}: level is 0, or 1 for the simplified {'action' if kind == 'clip' else 'picture'}")
    return job


def kind_of(job): return job.get("kind", "clip")
def what_of(job): return job["action"] if kind_of(job) == "clip" else job["name"] if "name" in job else f"{job['step']}-{job['stage']}" if "step" in job else "-".join([*([job["trial"]] if "trial" in job else []), job["action"], job["pose"]])
def place_of(job): return f"{KINDS[kind_of(job)][0]}/{what_of(job)}"
def words_of(job): return job.get(KINDS[kind_of(job)][2] or "-", "")
def loops(job): return bool(kind_of(job) == "clip" and ACTIONS[job["action"]].get("loop"))


def prompt_of(job):
    if kind_of(job) == "still": return job["prompt"].strip()
    fixed = SETTINGS["prompt"]
    if kind_of(job) == "pose":
        if "joints" in job: return ""  # Skeletons speak for themselves. looks and change go along as fields of their own.
        return "\n".join([fixed["pose"]["start"] + job["change"].strip(), *([fixed["pose"]["guide"]] if "guide" in job else []), *fixed["pose"]["always"]])
    if kind_of(job) == "repair": return "\n".join([fixed["pose"]["repair"] + job["change"].strip(), fixed["pose"]["always"][-1]])
    if kind_of(job) in ("pixels", "joints"): return ""
    return "\n".join([job["motion"].strip(), fixed["loop" if loops(job) else "once"], *fixed["always"]])


class Studio:
    """One project folder. A pretend run writes to artifacts/, which git ignores, and has its own ledger."""

    def __init__(self, root=PROJECT, pretend=False, fal=None, get=terms.fetch, lab=None):
        self.root, self.pretend, self.get = Path(root).resolve(), pretend, get
        self.home = self.root / ("artifacts/art/pretend" if pretend else "art-src") / "units"
        self.fal = fal or (PretendFal() if pretend else provider.Transport())
        self.lab = lab or (PretendLab() if pretend else provider.Transport("PixelLab"))

    # ---- what was done and spent so far

    def ledger(self, unit):
        """A paid one writes each line first into the folder of git, where no work folder can lose or change it unseen."""
        return Ledger(self.home / unit, copy=None if self.pretend else reviewed.copy_of(self.root, "ledgers", f"{unit}.jsonl"))

    def lines(self, unit):
        """The ledger of this folder, and what the others know beyond it: main, what is committed here, the other work folders."""
        mine = self.ledger(unit).entries()
        if self.pretend: return mine
        for data in reviewed.elsewhere(self.root).get(unit, ()):
            for number, line in Ledger(self.home / unit, data).entries().items():
                if any(mine.setdefault(number, line).get(k) != line.get(k) for k in ("jobDir", "kind", "step", "stage", "idea", "mannequin", "drawings", "reservedUsd")):
                    raise Refused(f"ledger of {unit}: {line['jobDir']} was changed by hand, another folder or the history of git says something else. Bring the line back as it was")
        for number, line in self._past(unit).items(): mine.setdefault(number, line)
        return mine

    def _past(self, unit):
        """Reservations that lie in any commit this clone knows, also of a branch that is gone. They were paid."""
        found = {}
        for path, data in reviewed.ever(self.root, "ledger.jsonl"):
            if path.split("/")[:2] != ["art-src", "units"] or path.split("/")[2] != unit: continue
            for number, line in Ledger(self.home / unit, data).entries().items():
                if number not in found or self.cost(line, unit) >= self.cost(found[number], unit): found[number] = line
        return found

    def elsewhere(self):
        """USD that were spent or are held in lines this folder does not have."""
        if self.pretend: return 0
        found, all_units = {}, reviewed.elsewhere(self.root)
        for unit in {path.split("/")[2] for path, _ in reviewed.ever(self.root, "ledger.jsonl") if path.startswith("art-src/units/")}: all_units.setdefault(unit, [])
        for unit, all_of in all_units.items():
            mine = {*self.ledger(unit).entries(), *(r.get("reservation") for r in self.made(unit).values())}
            for data in all_of:
                for number, line in Ledger(self.home / unit, data).entries().items():
                    if number not in mine: found[number] = max(found.get(number, 0), self.cost(line, unit))
            for number, line in self._past(unit).items():
                if number not in mine: found[number] = max(found.get(number, 0), self.cost(line, unit))
        return round(sum(found.values()), 6)

    def main(self):
        """Only the reviewed tool spends money. Gives the commit main is at."""
        commit = reviewed.main(self.root)
        reviewed.tool(self.root, commit)
        reviewed.books(self.root, self.units())
        return commit

    def restore(self, unit):
        """Brings back what the tool kept of this unit in the folder of git: lines, pictures, papers and verdicts. Gives the files it wrote."""
        if self.pretend: raise Refused("a pretend run keeps no second copy")
        with reviewed.lock(self.root), record.lock(self.root):
            made = reviewed.restore(self.root, unit)
            for paper, about in self.made(unit).items():
                if verdict.restore(self.root, paper, about): made.append(paper.parent / "verdict.json")
        return made

    @staticmethod
    def cost(line, unit):
        usd = line.get("actualUsd")
        if line["status"] == "not_sent": usd = 0
        elif usd is None: usd = 0 if line["status"] == "failed" else line.get("reportedUsd", line.get("reservedUsd")) if line["status"] == "done" else line.get("reservedUsd")
        return record.amount(usd, f"ledger of {unit}: the cost of {line['jobDir']}")

    def records(self, unit="*", kind="*"):
        return {p: record.read(p) for p in sorted(self.home.glob(f"{unit}/{kind}/**/asset.json"))}

    def spent(self, unit, trial=False):
        """trial: only what belongs to the trial. Summed by reservation, whose number is never used twice, from ledger and record. A lost or deleted file never frees money."""
        lines, clips, of_trial = {k: v for k, v in self.ledger(unit).entries().items() if v["status"] != "not_sent"}, {}, set()
        for number, line in lines.items():
            if line.get("trial"): of_trial.add(number)
            clips[number] = self.cost(line, unit)
        by_hand = 0
        for paper, about in self.made(unit).items():
            usd = record.amount((about.get("cost") or {}).get("usd", 0), f"{paper}: cost.usd")
            if about.get("kind") == "still" and not about.get("reservation"): by_hand += usd; continue  # put there with run.sh still
            number = about.get("reservation") or str(paper)
            if about.get("trial"): of_trial.add(number)
            # The higher one counts. A bill stands in the ledger too: a record alone says nothing down.
            clips[number] = max(usd, clips.get(number, 0))
        if trial: return round(sum(usd for number, usd in clips.items() if number in of_trial), 6)
        return round(sum(clips.values()) + by_hand, 6)

    def made(self, unit):
        return {p: r for folder, _, _ in KINDS.values() for p, r in self.records(unit, folder).items()}

    def units(self):
        return sorted(p.name for p in self.home.glob("*") if p.is_dir())

    def _entries(self, unit, place):
        return {k: v for k, v in self.ledger(unit).entries().items() if v["jobDir"].startswith(f"{place}/")}

    def tries(self, unit, what, level, kind="clip"):
        """Counted by reservation as well, from the ledger and from the records."""
        place = f"{KINDS[kind][0]}/{what}"

        def used(name, status, code):
            if not name.startswith(f"level-{level}-"): return False
            return status in ("done", "reserved", "unknown") or status == "failed" and code not in models.NOT_A_TRY
        lines = {k for k, e in self._entries(unit, place).items() if used(e["jobDir"].split("/")[2], e["status"], e.get("code"))}
        folders = {r.get("reservation") or str(p) for p, r in self.records(unit, place).items() if used(p.parent.name, r.get("ledger_status"), r.get("code"))}
        return len(lines | folders)

    # ---- everything that can say no

    def _approved_still(self, name, unit):
        still = guard.check_picture(self.root, name, "still")
        if not record.approved(still): raise Refused(f"still: {name} is not approved yet. run.sh review <its asset.json> --verdict approved --by founder --why \"...\"")
        if still.get("kind") != "still": raise Refused(f"still: {name} is recorded as a {still.get('kind')}, not as a still")
        if still.get("unit") != unit: raise Refused(f"still: {name} shows {still.get('unit')}, the job is for {unit}")
        if still.get("pretend") and not self.pretend: raise Refused("still: this is a pretend picture, no money is spent on it")
        return still

    def _no_pose_inside(self, about, name):
        """A still that was itself made from a pose would bring back the drift, one step later."""
        for ref in about.get("references") or []:
            source = record.read((self.root / ref["path"]).parent / "asset.json")
            if source.get("kind") in ("pose", "repair", "pixels"): raise Refused(f"still: {name} was made from the pose {ref['path']}. Every pose starts from the first still, or the figure drifts")
            self._no_pose_inside(source, name)

    def _own_picture(self, name, unit, slot, kinds):
        about = guard.check_picture(self.root, name, slot)
        if about.get("kind") not in kinds: raise Refused(f"{slot}: {name} is recorded as a {about.get('kind')}. This takes: {', '.join(kinds)}")
        if about.get("unit") != unit: raise Refused(f"{slot}: {name} shows {about.get('unit')}, the job is for {unit}")
        if about.get("pretend") and not self.pretend: raise Refused(f"{slot}: {name} is a pretend picture, no money is spent on it")

    def _pictures(self, job):
        """The recorded pictures of a pose, a repair and the like."""
        kind, unit = kind_of(job), job["unit"]
        if "still" in job: self._no_pose_inside(self._approved_still(job["still"], unit), job["still"])
        if "picture" in job: self._own_picture(job["picture"], unit, "picture", ("pose", "repair", "pixels") if kind == "repair" else ("pose", "repair", "still"))
        if "guide" in job: self._own_picture(job["guide"], unit, "guide", ("guide",))
        if kind == "repair":
            with Image.open(self.root / job["picture"]) as img: wide, high = img.size
            if any(x + w > wide or y + h > high for x, y, w, h in job["boxes"]): raise Refused(f"boxes: one lies outside the picture of {wide} x {high}")
        return [job[k] for k in ("picture", "still", "guide") if k in job]

    def _paint(self, job):
        """A painted picture. gate.py says whether it may be made at all. What is left here are money and model."""
        way = gate.check(self, job)
        self._still_free(job)
        ask = _ask(job, way)
        models.check(ask, way.engine, way.prompt, [self.root / p for p, _ in way.pictures])
        price = models.estimate(ask, way.engine, way.prompt, way.pictures)
        self._afford(job, price["usd"], (spent := sum(self.cost(line, job["unit"]) for line in gate.bought(self, job["unit"], job["step"]).values()), way.step_usd))
        gate.named(job, models.body(ask, way.engine, way.prompt, ["-"] * (len(way.pictures) + (way.engine == "repair")), [self.root / p for p, _ in way.pictures]), models.of(job["model"], way.engine))
        return way, price, spent

    def _still_free(self, job):
        waiting = [e["jobDir"] for e in self._entries(job["unit"], place_of(job)).values() if e["status"] == "reserved"]
        if waiting: raise Refused(f"{job['unit']}/{waiting[0]} was sent and has not come back yet. First: run.sh resume <job file>, it costs nothing. If the provider has lost it: run.sh close <job file>")

    def _money(self):
        for name in ("usd_per_unit", "usd_total", "usd_trial"): record.amount(LIMITS[name], f"settings.json: {name}")
        purse.check(LIMITS)

    def check(self, job):
        """Gives (the pictures that go along, the prompt, the used tries). Raises Refused with the way out."""
        unit, what, place, level, kind = job["unit"], what_of(job), place_of(job), job["level"], kind_of(job)
        self._money()
        if not self.pretend and kind not in gate.NORTH["own_way"]:
            raise Refused(f"a {kind} is not bought any more: every paid picture goes the way of docs/ART_NORTH_STAR.md, as a job of the kind \"paint\" (R97). Another kind is opened in north_star.json, on main, after a ruling")
        if not self.pretend:
            self.main()
            if kind == "still": (showcases if showcases.named(job) else items if items.named(job) else looks if looks.named(job) else places if places.named(job) else sheets).check(self, job)
        for name in ("tries", "tries_trial"):
            if type(LIMITS[name]) is not int or LIMITS[name] < 0: raise Refused(f"settings.json: {name} must be a whole number, 0 or more. It is {LIMITS[name]!r}")
        if "trial" not in job and LIMITS["trial_open"]: raise Refused('the trial of the ways is still open and everything counts against its limit: name what it is for, as "trial": "a"')
        guard.check_text(unit, "unit")
        said = KINDS[kind][2]
        for field in (said, "looks"):
            if field in job: guard.check_text(job[field], field); guard.check_sameness(job[field], field)
        for field in ("pose", "name", "trial"):
            if field in job: guard.check_text(job[field], field)
        if kind == "still":
            for name in job["references"]:
                paper = guard.check_picture(self.root, name, "reference")
                if paper.get("pretend") and not self.pretend: raise Refused(f"reference: {name} is a pretend picture, no money is spent on it")
            pictures = job["references"]
            if (self.home / unit / place / "asset.json").exists(): raise Refused(f"{unit}/{place} holds a picture that was put there with run.sh still. Take another name")
        elif kind == "clip":
            self._approved_still(job["still"], unit)
            pictures = [job["still"]]
        else: pictures = self._pictures(job)
        self._still_free(job)
        made = self.records(unit, place)
        good = [p.parent.name for p, r in made.items() if record.approved(r)]
        if good: raise Refused(f"{unit} {what} already has an approved {kind}: {good[0]}. Reject that one first if it must be made again")
        used = self.tries(unit, what, level, kind)
        if used >= self._most(job):
            if kind != "clip": raise Refused(f"{unit} {what}: {used} tries are used up. Simplify the picture: write a simpler prompt" + (" and set \"level\": 1" if level == 0 else " under a new name, or draw it over by hand"))
            if level == 0:
                raise Refused(f"{unit} {what}: {used} tries are used up. Simplify the action: write a simpler motion and set \"level\": 1 (spec 15.4)")
            raise Refused(f"{unit} {what}: {used} tries are used up, also for the simplified action. Use the fallback in 15.7 of the spec")
        if level == 1 and said and any(r.get("level") == 0 and guard.words(r[said]) == guard.words(words_of(job)) for r in made.values()):
            raise Refused(f"{unit} {what}: \"level\": 1 means a simpler {'action' if kind == 'clip' else 'picture'}, but the {said} is the same text as before. Simplify it")
        prompt = prompt_of(job)
        models.check(job, kind, prompt, [self.root / p for p in pictures], loops(job))
        return pictures, prompt, used

    @staticmethod
    def _most(job): return LIMITS["tries_trial" if "trial" in job else "tries"]

    def _afford(self, job, price, step=None):
        unit = job["unit"]
        if price is None: raise Refused(f"there is no known price for {job['model']} at {job.get('resolution', 'this size')}, so the budget cannot be kept. Take another model")
        record.amount(price, "the price")
        whole = sum(map(self.spent, self.units())) + self.elsewhere()
        # The purse holds for every job, also when the trial is closed and nothing names one: it is the same money.
        rows = [(self.spent(unit), LIMITS["usd_per_unit"], unit), (whole, LIMITS["usd_total"], "all units together"), (whole, LIMITS["usd_trial"], "the purse")]
        held = sum(self.cost(line, unit) for line in gate.bought(self, unit, job["step"]).values() if line.get("actualUsd") is None and line.get("reportedUsd") is None and line["status"] != "not_sent" and "jobDir" in line) if step else 0
        if step: rows.append((*step, f"the person's yes for {unit} {job['step']}"))
        if not self.pretend and kind_of(job) == "still" and "drawings" in job: rows.append(sheets.room(self, job))
        if not self.pretend and showcases.named(job): rows.append(showcases.room(self))
        if not self.pretend and items.named(job): rows.append(items.room(self))
        if not self.pretend and looks.named(job): rows.append(looks.room(self))
        if not self.pretend and places.named(job): rows.append(places.room(self))
        for spent, limit, what in rows:
            if spent + price > limit + 1e-9:
                order = f". {held:.2f} USD of it are only held, the most those requests can have cost, until their bills are read: run.sh settle. The order that fits one dollar: nano first, then sunburst, then run.sh settle, then the next" if step and what == rows[-1][2] else ""
                raise Refused(f"budget: {what} used {spent:.2f} of {limit:.2f} USD, this {kind_of(job)} {'may cost up to' if step else 'costs'} {price:.2f}. Nothing was sent{order}")

    # ---- the job

    def plan(self, job):
        """What a paid run would do. Sends nothing, writes nothing."""
        return self._plan(_whole(job, "the job") if kind_of(job) == "paint" else job)[0]

    def _plan(self, job):
        """(the plan, and for a painted picture the way the gate found)"""
        if kind_of(job) == "paint":
            self._money()
            way, price, spent = self._paint(job)
            stage, unit = job["stage"], job["unit"]
            used = sum(gate._counts(line) and line["stage"] == stage for line in gate.bought(self, unit, job["step"]).values())
            return {"unit": unit, "paint": what_of(job), "try": used + 1, "of": gate.NORTH["limits"][stage], "model": job["model"], "usd": price["usd"], "price": price["basis"], "step_spent_usd": round(spent, 6), "step_limit_usd": way.step_usd,
                    "unit_spent_usd": self.spent(unit), "unit_limit_usd": LIMITS["usd_per_unit"], "prompt": way.prompt, "pictures": [p for p, _ in way.pictures]}, way
        pictures, prompt, used = self.check(job)
        price = models.estimate(job, kind_of(job), prompt, [self.root / p for p in pictures])
        self._afford(job, price["usd"])
        return {"unit": job["unit"], "action" if kind_of(job) == "clip" else kind_of(job): what_of(job), "try": used + 1, "of": self._most(job), "model": job["model"], "usd": price["usd"],
                "price": price["basis"], "unit_spent_usd": self.spent(job["unit"]), "unit_limit_usd": LIMITS["usd_per_unit"], "prompt": prompt, "pictures": pictures}, None

    def _alone(self, job):
        """run, resume, close and cancel: one living process for each job. A job on its way is never taken for a dead one."""
        return record.job_lock(self.root, "-".join(["pretend" if self.pretend else "paid", job["unit"], *place_of(job).split("/")]))

    def run(self, job):
        if kind_of(job) == "paint": job = _whole(job, "the job")  # Also for whoever calls without a file.
        with self._alone(job): return self._run(job)

    def _run(self, job):
        with nullcontext(lambda: None) if self.pretend else reviewed.lock(self.root) as all_folders, record.lock(self.root) as this_folder:
            def release(): this_folder(); all_folders()
            plan, way = self._plan(job)
            kind, unit, seller = kind_of(job), job["unit"], models.seller(job["model"])
            key = self._key(seller)
            price = "pretend" if self.pretend else terms.check_price(job["model"], self.get)
            paper = {"read_on": record.now()[:10], "note": "pretend run: nothing was bought, no terms apply"} if self.pretend else terms.read(self.root, job["model"], self.get)
            names = [p.name for p in (self.home / unit / place_of(job)).glob("level-*-*")] + [e["jobDir"] for e in self.lines(unit).values() if e["jobDir"].startswith(f"{place_of(job)}/")]
            number = 1 + max([int(n.rsplit("-", 1)[1]) for n in names] or [0])  # A deleted folder never gives its number back.
            out = self.home / unit / place_of(job) / f"level-{job['level']}-{number}"
            pictures = plan["pictures"]
            # Read once: what is recorded here and what is sent below are the same bytes.
            sent = [(self.root / p, (self.root / p).read_bytes()) for p in pictures]
            if way and [hashlib.sha256(data).hexdigest() for _, data in sent] != [sha for _, sha in way.pictures]: raise Refused("a picture changed while it was looked at. Nothing was sent")
            views = _spot(sent, way.paper["spot"]) if way and way.engine == "repair" else models.views(job, "still" if way else kind, sent)
            body = way.facts.get("mannequin") if way else None  # The body is no source of the look: it stands in the record by itself.
            about = {"schema": "asset.v1", "kind": kind, "unit": unit, **{k: job[k] for k in ("name", "action", "pose", "trial") if k in job}, "level": job["level"], "try": plan["try"], "file": None,
                     "tool": {"name": "tools/art/jobs, our own", "code_sha256": code_sha256()}, "provider": seller, "model": job["model"],
                     **({KINDS[kind][2]: words_of(job)} if kind not in ("still", "pixels", "joints", "paint") else {}), **(way.paper if way else {}), **({"drawings": job["drawings"]} if "drawings" in job else {}), "prompt": plan["prompt"], "date": record.now(), "terms": paper,
                     "settings": {k: job[k] for k in ("seconds", "resolution", "shape", "looks", "joints") if k in job} | ({"shape": way.shape if way.shape != "auto" else "1:1"} if way else {}), "sent": [did for _, _, did in views],
                     "references": [{"path": p, "sha256": hashlib.sha256(data).hexdigest()} for p, (_, data) in zip(pictures, sent) if not body or hashlib.sha256(data).hexdigest() != body],
                     "request_id": None, "reservation": None, "outcome": "sent", "ledger_status": "reserved", "cost": {"usd": plan["usd"], "state": "held", "estimate_usd": plan["usd"], "basis": f"{plan['price']}; {price}"},
                     "review": None, "changes": [], "pretend": self.pretend}
            about["reservation"] = self.ledger(unit).reserve({"jobDir": out.relative_to(self.home / unit).as_posix(), "provider": {"fal.ai": "fal"}.get(seller, "pixellab"), "model": job["model"], "kind": kind, "reservedUsd": plan["usd"], **({"trial": job["trial"]} if "trial" in job else {}), **(way.facts if way else {}), **(sheets.facts(job) if "drawings" in job and not self.pretend else {})})
            try:
                out.mkdir(parents=True)
                record.write(out, about)
            except BaseException:
                self.ledger(unit).commit(about["reservation"], "not_sent", why="our own disk said no")
                raise
            finally: release()
        return self._finish(out, about, lambda: self._send(out, about, job, sent, views, self._client(key, seller), way))

    def _key(self, seller):
        if self.pretend: return KEY
        name = KEYS[seller]
        key, _ = keys.use(name), keys.use("FAL_BILLING_KEY") if seller == "fal.ai" else None  # Both are looked at before anything is sent.
        if not key: raise Refused(f"{name} is not set on this machine. Nothing was sent. Where a proxy adds the real key, any word will do")
        return key

    def _client(self, key, seller):
        return LabClient(_Door(self.lab), key) if seller == "PixelLab" else Client(_Door(self.fal), key)

    def _send(self, out, about, job, sent, views, client, way=None):
        """The steps with the money. `end` is what a stop at this very moment would mean."""
        ledger, number, kind, end = self.ledger(about["unit"]), about["reservation"], kind_of(job), "not_sent"
        kept = {}
        try:
            urls = []
            for data, mime, _ in views:
                # Its place in the list, never its name: nothing of ours is told that need not be.
                urls.append(client.upload(f"picture-{len(urls) + 1}{ENDINGS.get(mime, '.png')}", data, mime))
            ask, engine = (_ask(job, way), way.engine) if way else (job, kind)
            fields = models.body(ask, engine, about["prompt"], urls, [p for p, _ in sent], loops(job))
            if way: gate.named(job, fields, models.of(job["model"], engine))
            end = "unknown"
            ticket = client.submit(models.address(job, engine), fields)
            if any(e.get("requestId") == ticket["requestId"] for unit in self.units() for e in self.ledger(unit).entries().values()):
                raise ProviderError("the seller answered with the number of an older request. Whether this one was taken is not known, so it counts as paid", code="double_answer")
            kept = {"requestId": ticket["requestId"]}  # Whatever stops us now, the number goes along.
            try: ledger.note(number, **ticket)
            except (OSError, Refused) as e:
                raise ProviderError(f"{about['provider']} took this as request {ticket['requestId']}, but our ledger could not be written ({type(e).__name__}: {e}). "
                                    "Write the number down: the seller still has the file for a while", code="not_written") from None
            end = None  # From here on the ledger knows how to fetch it.
        except ProviderError as e:
            status = "failed" if getattr(e, "refused", False) else "not_sent" if end == "not_sent" or e.code == "not_sent" else "unknown"
            try: ledger.commit(number, status, code="not_sent" if status == "not_sent" else e.code or "unknown", why=str(e), **kept)
            except (OSError, Refused): pass  # It stays reserved, so the money stays held. What happened is still said below.
            raise
        except BaseException:
            if end: ledger.commit(number, end, code=end, why="stopped in the middle", **kept)
            raise
        self._collect(out, about, ticket, client, 1800)

    def _collect(self, out, about, ticket, client, seconds):
        """Waits for the file and puts it in its place. Whole and checked, or not at all."""
        ledger, number = self.ledger(about["unit"]), about["reservation"]
        file, cost = self._made_file(out), {}
        if file and ledger.entries()[number].get("arrived") != guard.sha256(file):
            guard.fetched(file)
            raise Refused(f"{self._short(file)} was not laid there by this tool, so it is not taken for the seller's. Move it out of this folder, then: run.sh resume <job file>. It costs nothing")
        if not file:
            try:
                answer = client.result(ticket, seconds)
                cost = client.cost(answer)
                seed = client.seed(answer)
                # Before the download, which may break. A later answer without a seed does not wipe out an earlier one.
                if seed["seed"] is not None or "seed" not in ledger.entries()[number]: ledger.note(number, **seed)
                data = client.file(answer, about["kind"])
                if about.get("stage") == "repair": data = self._pasted(out, about, data)
            except ProviderError as e:
                # The provider took it and may charge for it. So the money stays held until a bill.
                if e.final: ledger.commit(number, "unknown", outcome="failed", code=e.code, why=str(e), **cost)
                elif hasattr(e, "answer"): self._keep_answer(ticket["requestId"], e.answer)
                raise
            new = out / ".generated.new"
            with open(new, "wb") as f: f.write(data); f.flush(); os.fsync(f.fileno())
            file = out / f"generated{_ending(new, about['kind'])}"
            ledger.note(number, arrived=guard.sha256(new))  # Before it has its place: a file that lies there and is not this one came from somewhere else.
            os.replace(new, file)
        wrong = verdict.not_ordered(out / "asset.json", {**about, "file": {"name": file.name}})
        ledger.commit(number, "done", sha256=guard.sha256(file), **({"wrongFile": wrong} if wrong else {}), **cost)

    def _pasted(self, out, about, data):
        """What the seller painted is kept as it came. The picture is the old one with the new spot in it."""
        (out / "painted-patch.png").write_bytes(data)
        try: return gate.mended(self.root, about, data)
        except mend.OtherForm: return data  # Paid and kept. not_ordered() refuses it from here on.
        except (OSError, ValueError, SyntaxError, Refused, Image.DecompressionBombError) as e: raise ProviderError(f"the painted spot cannot be pasted ({e}). It is still there: run.sh resume <job file>", code="bad_file") from None

    def _keep_answer(self, number, answer):
        folder = self.root / "artifacts" / "art" / "answers"
        folder.mkdir(parents=True, exist_ok=True)
        (folder / f"{number}.json").write_text(json.dumps(keys.clean_all(answer), indent=1), encoding="utf-8")

    @staticmethod
    def _made_file(out):
        return next(iter(sorted(out.glob("generated.*"))), None)

    def _finish(self, out, about, work):
        """Whatever happens in between, the record ends up saying what the ledger says."""
        problem = None
        try: work()
        except ProviderError as e: problem = e
        except BaseException:
            try: self._write_down(out, about)
            except (OSError, Refused): pass  # The first fault is the one to tell. _sync makes the record follow later.
            raise
        try:
            self._write_down(out, about)
            if not self.pretend:
                try: reviewed.keep_papers(self.root, about["unit"], out)
                except OSError as e: print(f"the job is done, but the second copy of its files could not be written ({type(e).__name__}). Commit them now", file=sys.stderr)
            self._ask_bills(about["unit"])
            about = record.read(out / "asset.json")
        except (OSError, Refused) as e:
            if not problem: raise
            raise JobFailed(f"{problem} (and the record could not be written: {type(e).__name__}: {e})", problem.http) from None
        if problem: raise JobFailed(f"{problem} (outcome: {about['outcome']}, record: {self._short(out)}/asset.json)", problem.http) from None
        return out, about

    def _short(self, path):
        return path.relative_to(self.root).as_posix()

    def _write_down(self, out, about):
        line = self.ledger(about["unit"]).entries().get(about["reservation"], {"status": "unknown"})
        status, file = line["status"], self._made_file(out)

        def work(now):
            now.update(ledger_status=status, request_id=line.get("requestId") or now.get("request_id"), outcome=line.get("outcome") or {"reserved": "sent"}.get(status, status))
            for ours, theirs in (("code", "code"), ("closed_because" if now["outcome"] == "closed" else "problem", "why")):
                if status != "done" and line.get(theirs): now[ours] = keys.clean(line[theirs])
            if status == "done":
                for left in ("code", "problem"): now.pop(left, None)
            cost = now["cost"]
            if cost["state"] != "billed":
                if line.get("actualUsd") is not None and about.get("provider") == "PixelLab": cost.update(usd=line["actualUsd"], state="billed", basis="what PixelLab's own answer says it took")
                elif status == "done" and line.get("reportedUsd") is not None: cost.update(usd=line["reportedUsd"], state="reported")
                elif status in ("done", "unknown", "reserved"): cost.update(usd=cost["estimate_usd"], state="list_price" if status == "done" else "held")
                else: cost.update(usd=0.0, state="not_charged")
            if "seed" in line:  # Not in the lines of before 2026-12-27: their records stay as they are.
                now["seed"] = line["seed"]
                if line["seed"] is None: now["seed_note"] = line["seedNote"]
                else: now.pop("seed_note", None)
            if line.get("generations") is not None: cost["generations"] = line["generations"]
            if status == "done" and file and not now.get("file"):
                now["file"] = record.file_of(file)
                odd = self._unlike(now, file)
                if odd: now["look_here"] = odd
                wrong = verdict.not_ordered(out / "asset.json", now)
                if wrong: now["wrong_file"] = wrong
        after = record.update(out / "asset.json", work)
        if after.get("wrong_file"): verdict.refuse(self.root, out / "asset.json", ["file"])
        return after

    def _unlike(self, about, file):
        """PixelLab gives back pictures of the still's size, and one for each pose. Said when it is otherwise. The file stays: it is paid."""
        if about.get("provider") != "PixelLab" or about["kind"] not in ("pose", "repair"): return []
        source = self.root / about["references"][0]["path"]
        if not source.is_file(): return []
        with Image.open(source) as img: wide, high = img.size
        with Image.open(file) as img: got = img.size
        poses = len(about["settings"].get("joints", {}).get("poses", ())) or 1
        if got == (wide * poses, high): return []
        if got[1] == high and not got[0] % wide: return [f"{poses} poses were asked for, {got[0] // wide} came"]
        return [f"the picture is {got[0]} x {got[1]}, not {wide * poses} x {high}: {poses} of {wide} x {high}. Is a pose missing, or is the size another?"]

    def _sync(self, unit="*"):
        """After a crash between ledger and record: the record follows."""
        for paper, about in self.made(unit).items():
            line = self.ledger(about["unit"]).entries().get(about.get("reservation"))
            if line and line["status"] != about["ledger_status"]: self._write_down(paper.parent, about)

    def _close(self, out, number, why, outcome="closed"):
        """Ends a request nobody can fetch any more. It counts as paid and as a try."""
        unit = out.parent.parent.parent.name
        self.ledger(unit).commit(number, "unknown", outcome=outcome, why=why)
        if not (out / "asset.json").is_file(): raise Refused(f"{self._short(out)} was cut off before anything was written. It is closed as unknown in the ledger and counts as paid")
        self._write_down(out, record.read(out / "asset.json"))
        self._ask_bills(unit)
        return out, record.read(out / "asset.json")

    def _waiting(self, job):
        """(number, line, folder) of what was sent and has not ended."""
        for number, line in self._entries(job["unit"], place_of(job)).items():
            if line["status"] == "reserved": return number, line, self.home / job["unit"] / line["jobDir"]
        return None

    def close(self, job, why):
        """For a file the provider has lost. Asks once more, and closes only on "not here" or after a day."""
        if not why.strip(): raise Refused("say why it is closed")
        with self._alone(job): return self._close_lost(job, why)

    def _close_lost(self, job, why):
        try: return self._resume(job, 60)
        except JobFailed as e:
            waiting = self._waiting(job)
            if not waiting: raise
            number, line, out = waiting
            sent_at = datetime.fromisoformat(line["reservedAt"].replace("Z", "+00:00"))
            if e.http not in (404, 410) and datetime.now(timezone.utc) - sent_at < timedelta(days=1):
                raise Refused(f"not closed: {e}. The provider did not say it is gone, and it was sent less than a day ago") from None
            return self._close(out, number, keys.clean(why))

    def resume(self, job, seconds=1800):
        """Fetches a file that was sent and paid but did not come back in time. Never a new request."""
        with self._alone(job): return self._resume(job, seconds)

    def _resume(self, job, seconds):
        self._sync(job["unit"])
        waiting = self._waiting(job)
        if not waiting: raise Refused(f"{job['unit']} {what_of(job)}: nothing is waiting")
        number, line, out = waiting
        # The machine stopped between two steps. Without a request number nobody can fetch it: it counts as paid.
        if not line.get("requestId"): return self._close(out, number, "the machine stopped before the request number was written down")
        # Deleted by hand. The ledger still holds the money, and there is no record to put the file beside.
        if not (out / "asset.json").is_file(): return self._close(out, number, "its record is gone")
        about = record.read(out / "asset.json")
        client = self._client(self._key(about["provider"]), about["provider"])
        return self._finish(out, about, lambda: self._collect(out, about, line, client, seconds))

    def cancel(self, job):
        """Asks the provider to stop a request. It stays counted as paid and as a try until a bill says otherwise."""
        with self._alone(job): return self._cancel(job)

    def _cancel(self, job):
        self._sync(job["unit"])
        waiting = self._waiting(job)
        if not waiting: raise Refused(f"{job['unit']} {what_of(job)}: nothing is waiting")
        number, line, out = waiting
        seller = models.seller(line["model"])
        try: gone = self._client(self._key(seller), seller).cancel(line)
        except ProviderError as e: raise JobFailed(f"not cancelled: {e}. It may be done already: run.sh resume <job file>", e.http) from None
        if gone: return self._close(out, number, "cancelled", "cancelled")
        raise JobFailed("it is running already and was asked to stop. How it ended: run.sh resume <job file>")

    # ---- the true cost

    def _ask_bills(self, unit):
        """After a job that is paid and whole. A fault here must not look like a failed job, or somebody pays for it again."""
        try: self.settle(unit)
        except Exception as e: print(f"the job is done, but its bill could not be asked for ({type(e).__name__}: {keys.clean(str(e))}). The money stays held. Later: run.sh settle", file=sys.stderr)

    def settle(self, unit="*"):
        """Asks the provider what each request was really billed and writes that down. Gives the number still open.

        fal.ai shows bills only to a key with the billing right, so FAL_BILLING_KEY may be a second, read-only key."""
        self._sync(unit)
        still_open, key = 0, KEY if self.pretend else keys.use("FAL_BILLING_KEY") or keys.use("FAL_KEY")
        client = self._client(key, "fal.ai")
        for paper, about in self.made(unit).items():
            if not about.get("reservation"): continue  # Read back from a large picture, or put there by hand: never a request of its own.
            if about.get("provider") == "PixelLab": continue  # PixelLab says it in its answer and has no list of bills.
            if not about.get("request_id") or about["ledger_status"] == "reserved" or about["cost"]["state"] == "billed": continue
            usd = None
            if key:
                try: usd = client.bill(about["request_id"], about["date"][:10])
                except ProviderError: pass
            if usd is None:
                still_open += 1
                continue
            ledger, number = self.ledger(about["unit"]), about["reservation"]
            line = ledger.entries().get(number)
            if line: ledger.commit(number, line["status"], actual_usd=usd)
            record.update(paper, lambda r: r["cost"].update(usd=usd, state="billed", basis=f"billed by the provider, asked on {record.now()[:10]}"))
        return still_open


def _ask(job, way):
    """The job as models.py reads it, with the shape named and the spot of a repair."""
    return {**job, "shape": way.shape, **({"boxes": [way.paper["spot"]]} if way.engine == "repair" else {})}


def _spot(sent, spot):
    part, mask, times = cut_out(sent[0][1], spot)
    return [(part, "image/png", {"cut_out": spot, "enlarged": times}), (mask, "image/png", {"mask": [spot]})]


def _ending(path, kind):
    """The right ending for a file that came, after a look inside. A damaged or foreign file is not taken."""
    if kind == "clip":
        # An mp4 says ftyp right after its first four bytes. Anything else, such as a list of addresses, never reaches the player.
        with open(path, "rb") as f: mp4 = f.read(8)[4:] == b"ftyp"
        if mp4:
            video = cv2.VideoCapture(str(path))
            good = video.isOpened() and video.read()[0]
            video.release()
            if good: return ".mp4"
    elif kind == "joints": return ".json"  # Written by our own client.
    else:
        try:
            with Image.open(path) as img:
                img.load()
                if img.format in FORMATS: return FORMATS[img.format]
        except (OSError, ValueError, SyntaxError, Image.DecompressionBombError): pass
    raise ProviderError(f"the file that came is not a {kind} that can be read. It is still there: run.sh resume <job file>", code="bad_file")


class JobFailed(Exception):
    """Something was sent and did not end well. The record says what."""

    def __init__(self, text, http=None):
        super().__init__(text)
        self.http = http


class _Door:
    """Passes everything on and lets no key out in an error."""

    def __init__(self, fal): self.fal = fal
    def api(self, *args, **more): return self._safely(self.fal.api, *args, **more)
    def download(self, *args, **more): return self._safely(self.fal.download, *args, **more)

    def _safely(self, call, *args, **more):
        try: return call(*args, **more)
        except ProviderError as e:
            e.args = (keys.clean(str(e)),)
            raise
        except Exception as e:  # An error of Python itself may quote the header with the key in it.
            raise ProviderError(f"the request broke off ({type(e).__name__}: {keys.clean(str(e))})", code="broke_off") from None
