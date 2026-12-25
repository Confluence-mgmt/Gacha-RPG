"""Runs one job: one approved still and one action, or one still from words and references. One paid request at most.

Order matters. Everything that can say no comes before the first request. The money is held in the ledger before anything
is sent, and every later step is written into the ledger before our record follows. So the ledger is right after a crash at
any point, and the record is made to follow it (_sync).
"""
import hashlib
import io
import json
import os
import re
from datetime import datetime, timedelta, timezone
from pathlib import Path

import cv2
from PIL import Image

from . import JOBS, PROJECT, SETTINGS, Refused, guard, keys, models, provider, record, terms
from .ledger import Ledger
from .pretend import KEY, PretendFal
from .provider import Client, ProviderError

LIMITS, ACTIONS = SETTINGS["limits"], SETTINGS["actions"]
FIELDS = {"unit": str, "action": str, "still": str, "motion": str, "seconds": int, "model": str, "resolution": str, "level": int}
STILL_FIELDS = {"kind": str, "unit": str, "name": str, "prompt": str, "references": list, "model": str, "resolution": str, "shape": str, "level": int}
# Refusals before the provider took the request (no request number) that say nothing about the action, such as a wrong key.
NOT_A_TRY = {"auth", "quota", "rate_limit", "entitlement", "invalid_request", "not_sent", "no_key"}
KINDS = {"PNG": ".png", "JPEG": ".jpg", "WEBP": ".webp"}


def code_sha256():
    """Which version of our tool made an asset: one number for its code and its lists."""
    whole = hashlib.sha256()
    for path in sorted([*(JOBS / "artjobs").glob("*.py"), *JOBS.glob("*.json")]): whole.update(path.name.encode() + b"\0" + path.read_bytes())
    return whole.hexdigest()


def load(path):
    try: job = json.loads(Path(path).read_text(encoding="utf-8"))
    except (OSError, ValueError) as e: raise Refused(f"{path}: not a job file that can be read ({type(e).__name__})") from None
    if not isinstance(job, dict): raise Refused(f"{path}: a job is one JSON object")
    still = "kind" in job
    if still and job["kind"] != "still": raise Refused(f"{path}: kind is \"still\", or left out for a clip")
    fields = STILL_FIELDS if still else FIELDS
    job = {**({"resolution": "1K", "shape": "auto", "references": []} if still else {"resolution": "720p"}), "level": 0, **job}
    odd, missing = sorted(set(job) - set(fields)), sorted(set(fields) - set(job))
    if odd: raise Refused(f"{path}: unknown fields: {', '.join(odd)}")
    if missing: raise Refused(f"{path}: missing fields: {', '.join(missing)}")
    wrong = [k for k, kind in fields.items() if type(job[k]) is not kind or job[k] == ""]
    if still and any(not isinstance(r, str) or not r for r in job["references"]): wrong.append("references")
    if wrong: raise Refused(f"{path}: wrong or empty: {', '.join(wrong)}")
    if not re.fullmatch(r"[a-z][a-z0-9_]{1,30}", job["unit"]): raise Refused(f"{path}: unit is a plain id such as u01")
    if still and not re.fullmatch(r"[a-z][a-z0-9_]{0,30}", job["name"]): raise Refused(f"{path}: name is a plain id such as battle")
    if not still and job["action"] not in ACTIONS: raise Refused(f"{path}: action is one of {', '.join(ACTIONS)}")
    if job["level"] not in (0, 1): raise Refused(f"{path}: level is 0, or 1 for the simplified {'picture' if still else 'action'}")
    return job


def kind_of(job): return job.get("kind", "clip")
def what_of(job): return job["name"] if kind_of(job) == "still" else job["action"]
def place_of(job): return ("still/" if kind_of(job) == "still" else "clips/") + what_of(job)
def words_of(job): return job["prompt"] if kind_of(job) == "still" else job["motion"]
def loops(job): return bool(kind_of(job) == "clip" and ACTIONS[job["action"]].get("loop"))


def prompt_of(job):
    if kind_of(job) == "still": return job["prompt"].strip()
    fixed = SETTINGS["prompt"]
    return "\n".join([job["motion"].strip(), fixed["loop" if loops(job) else "once"], *fixed["always"]])


class Studio:
    """One project folder. A pretend run writes to artifacts/, which git ignores, and has its own ledger."""

    def __init__(self, root=PROJECT, pretend=False, fal=None, get=terms.fetch):
        self.root, self.pretend, self.get = Path(root).resolve(), pretend, get
        self.home = self.root / ("artifacts/art/pretend" if pretend else "art-src") / "units"
        self.fal = fal or (PretendFal() if pretend else provider.Transport())

    # ---- what was done and spent so far

    def ledger(self, unit):
        return Ledger(self.home / unit)

    def records(self, unit="*", kind="*"):
        return {p: record.read(p) for p in sorted(self.home.glob(f"{unit}/{kind}/**/asset.json"))}

    def spent(self, unit):
        """Summed by reservation, whose number is never used twice, from ledger and record. A lost or deleted file never frees money."""
        lines, clips = {k: v for k, v in self.ledger(unit).entries().items() if v["status"] != "not_sent"}, {}
        for number, line in lines.items():
            usd = line.get("actualUsd")
            if usd is None: usd = 0 if line["status"] == "failed" else line.get("reservedUsd")
            clips[number] = record.amount(usd, f"ledger of {unit}: the cost of {line['jobDir']}")
        by_hand = 0
        for paper, about in self.made(unit).items():
            usd = record.amount((about.get("cost") or {}).get("usd", 0), f"{paper}: cost.usd")
            if about.get("kind") == "still" and not about.get("reservation"): by_hand += usd; continue  # put there with run.sh still
            number = about.get("reservation") or str(paper)
            # A bill beats what was only held. In every other case the higher one counts.
            only_held = about["cost"]["state"] == "billed" and lines.get(number, {}).get("actualUsd") is None
            clips[number] = usd if only_held else max(usd, clips.get(number, 0))
        return round(sum(clips.values()) + by_hand, 6)

    def made(self, unit):
        return {**self.records(unit, "clips"), **self.records(unit, "still")}

    def units(self):
        return sorted(p.name for p in self.home.glob("*") if p.is_dir())

    def _entries(self, unit, place):
        return {k: v for k, v in self.ledger(unit).entries().items() if v["jobDir"].startswith(f"{place}/")}

    def tries(self, unit, what, level, kind="clip"):
        """Counted by reservation as well, from the ledger and from the records."""
        place = ("still/" if kind == "still" else "clips/") + what

        def used(name, status, code):
            if not name.startswith(f"level-{level}-"): return False
            return status in ("done", "reserved", "unknown") or status == "failed" and code not in NOT_A_TRY
        lines = {k for k, e in self._entries(unit, place).items() if used(e["jobDir"].split("/")[2], e["status"], e.get("code"))}
        folders = {r.get("reservation") or str(p) for p, r in self.records(unit, place).items() if used(p.parent.name, r.get("ledger_status"), r.get("code"))}
        return len(lines | folders)

    # ---- everything that can say no

    def check(self, job):
        """Gives (the pictures that go along, the prompt, the used tries). Raises Refused with the way out."""
        unit, what, place, level, kind = job["unit"], what_of(job), place_of(job), job["level"], kind_of(job)
        for name in ("usd_per_unit", "usd_total"): record.amount(LIMITS[name], f"settings.json: {name}")
        if type(LIMITS["tries"]) is not int or LIMITS["tries"] < 0: raise Refused(f"settings.json: tries must be a whole number, 0 or more. It is {LIMITS['tries']!r}")
        guard.check_text(unit, "unit")
        said = "prompt" if kind == "still" else "motion"
        guard.check_text(words_of(job), said)
        guard.check_sameness(words_of(job), said)
        if kind == "still":
            guard.check_text(what, "name")
            for name in job["references"]:
                paper = guard.check_picture(self.root, name, "reference")
                if paper.get("pretend") and not self.pretend: raise Refused(f"reference: {name} is a pretend picture, no money is spent on it")
            pictures = job["references"]
            if (self.home / unit / place / "asset.json").exists(): raise Refused(f"{unit}/{place} holds a picture that was put there with run.sh still. Take another name")
        else:
            still = guard.check_picture(self.root, job["still"], "still")
            if not record.approved(still): raise Refused(f"still: {job['still']} is not approved yet. run.sh review <its asset.json> --verdict approved --by founder --why \"...\"")
            if still.get("kind") != "still": raise Refused(f"still: {job['still']} is recorded as a {still.get('kind')}, not as a still")
            if still.get("unit") != unit: raise Refused(f"still: {job['still']} shows {still.get('unit')}, the job is for {unit}")
            if still.get("pretend") and not self.pretend: raise Refused("still: this is a pretend picture, no money is spent on it")
            pictures = [job["still"]]
        waiting = [e["jobDir"] for e in self._entries(unit, place).values() if e["status"] == "reserved"]
        if waiting: raise Refused(f"{unit}/{waiting[0]} was sent and has not come back yet. First: run.sh resume <job file>, it costs nothing. If the provider has lost it: run.sh close <job file>")
        made = self.records(unit, place)
        good = [p.parent.name for p, r in made.items() if record.approved(r)]
        if good: raise Refused(f"{unit} {what} already has an approved {kind}: {good[0]}. Reject that one first if it must be made again")
        used = self.tries(unit, what, level, kind)
        if used >= LIMITS["tries"]:
            if kind == "still": raise Refused(f"{unit} {what}: {used} tries are used up. Simplify the picture: write a simpler prompt" + (" and set \"level\": 1" if level == 0 else " under a new name, or draw it over by hand"))
            if level == 0:
                raise Refused(f"{unit} {what}: {used} tries are used up. Simplify the action: write a simpler motion and set \"level\": 1 (spec 15.4)")
            raise Refused(f"{unit} {what}: {used} tries are used up, also for the simplified action. Use the fallback in 15.7 of the spec")
        if level == 1 and any(r.get("level") == 0 and guard.words(r[said]) == guard.words(words_of(job)) for r in made.values()):
            raise Refused(f"{unit} {what}: \"level\": 1 means a simpler {'picture' if kind == 'still' else 'action'}, but the {said} is the same text as before. Simplify it")
        prompt = prompt_of(job)
        models.check(job, kind, prompt, [self.root / p for p in pictures], loops(job))
        return pictures, prompt, used

    def _afford(self, job, price):
        unit = job["unit"]
        if price is None: raise Refused(f"there is no known price for {job['model']} at {job['resolution']}, so the budget cannot be kept. Take another model")
        record.amount(price, "the price")
        for spent, limit, what in ((self.spent(unit), LIMITS["usd_per_unit"], unit), (sum(map(self.spent, self.units())), LIMITS["usd_total"], "all units together")):
            if spent + price > limit + 1e-9:
                raise Refused(f"budget: {what} used {spent:.2f} of {limit:.2f} USD, this {kind_of(job)} costs {price:.2f}. Nothing was sent")

    # ---- the job

    def plan(self, job):
        """What a paid run would do. Sends nothing, writes nothing."""
        _, prompt, used = self.check(job)
        price = models.estimate(job, kind_of(job))
        self._afford(job, price["usd"])
        return {"unit": job["unit"], "action" if kind_of(job) == "clip" else "still": what_of(job), "try": used + 1, "of": LIMITS["tries"], "model": job["model"], "usd": price["usd"],
                "price": price["basis"], "unit_spent_usd": self.spent(job["unit"]), "unit_limit_usd": LIMITS["usd_per_unit"], "prompt": prompt}

    def _alone(self, job):
        """run, resume, close and cancel: one living process for each job. A job on its way is never taken for a dead one."""
        return record.job_lock(self.root, "-".join(["pretend" if self.pretend else "paid", job["unit"], *place_of(job).split("/")]))

    def run(self, job):
        with self._alone(job): return self._run(job)

    def _run(self, job):
        with record.lock(self.root) as release:
            plan = self.plan(job)
            key, kind, unit = self._key(), kind_of(job), job["unit"]
            price = "pretend" if self.pretend else terms.check_price(job["model"], self.get)
            paper = {"read_on": record.now()[:10], "note": "pretend run: nothing was bought, no terms apply"} if self.pretend else terms.read(self.root, job["model"], self.get)
            names = [p.name for p in (self.home / unit / place_of(job)).glob("level-*-*")] + [e["jobDir"] for e in self._entries(unit, place_of(job)).values()]
            number = 1 + max([int(n.rsplit("-", 1)[1]) for n in names] or [0])  # A deleted folder never gives its number back.
            out = self.home / unit / place_of(job) / f"level-{job['level']}-{number}"
            pictures = job["references"] if kind == "still" else [job["still"]]
            # Read once: what is recorded here and what is sent below are the same bytes.
            sent = [(self.root / p, (self.root / p).read_bytes()) for p in pictures]
            about = {"schema": "asset.v1", "kind": kind, "unit": unit, **({"name": job["name"]} if kind == "still" else {"action": job["action"]}), "level": job["level"], "try": plan["try"], "file": None,
                     "tool": {"name": "tools/art/jobs, our own", "code_sha256": code_sha256()}, "provider": "fal.ai", "model": job["model"],
                     **({} if kind == "still" else {"motion": job["motion"]}), "prompt": plan["prompt"], "date": record.now(), "terms": paper,
                     "settings": {k: job[k] for k in (("resolution", "shape") if kind == "still" else ("seconds", "resolution"))},
                     "references": [{"path": p, "sha256": hashlib.sha256(data).hexdigest()} for p, (_, data) in zip(pictures, sent)],
                     "request_id": None, "reservation": None, "outcome": "sent", "ledger_status": "reserved", "cost": {"usd": plan["usd"], "state": "held", "estimate_usd": plan["usd"], "basis": f"{plan['price']}; {price}"},
                     "review": None, "changes": [], "pretend": self.pretend}
            about["reservation"] = self.ledger(unit).reserve({"jobDir": out.relative_to(self.home / unit).as_posix(), "provider": "fal", "model": job["model"], "kind": kind, "reservedUsd": plan["usd"]})
            try:
                out.mkdir(parents=True)
                record.write(out, about)
            except BaseException:
                self.ledger(unit).commit(about["reservation"], "not_sent", why="our own disk said no")
                raise
            finally: release()
        return self._finish(out, about, lambda: self._send(out, about, job, sent, self._client(key)))

    def _key(self):
        if self.pretend: return KEY
        key, _ = keys.use("FAL_KEY"), keys.use("FAL_BILLING_KEY")  # Both are looked at before anything is sent.
        if not key: raise Refused("FAL_KEY is not set on this machine. Nothing was sent")
        return key

    def _client(self, key):
        return Client(_Door(self.fal), key)

    def _send(self, out, about, job, sent, client):
        """The steps with the money. `end` is what a stop at this very moment would mean."""
        ledger, number, kind, end = self.ledger(about["unit"]), about["reservation"], kind_of(job), "not_sent"
        kept = {}
        try:
            urls = []
            for path, data in sent:
                with Image.open(io.BytesIO(data)) as img: mime = Image.MIME[img.format]
                # Its place in the list, never its name: nothing of ours is told that need not be.
                urls.append(client.upload(f"picture-{len(urls) + 1}{path.suffix.lower()}", data, mime))
            fields = models.body(job, kind, about["prompt"], urls, [p for p, _ in sent], loops(job))
            end = "unknown"
            ticket = client.submit(job["model"], fields)
            if any(e.get("requestId") == ticket["requestId"] for unit in self.units() for e in self.ledger(unit).entries().values()):
                raise ProviderError("fal.ai answered with the number of an older request. Whether this one was taken is not known, so it counts as paid", code="double_answer")
            kept = {"requestId": ticket["requestId"]}  # Whatever stops us now, the number goes along.
            try: ledger.note(number, **ticket)
            except (OSError, Refused) as e:
                raise ProviderError(f"fal.ai took this as request {ticket['requestId']}, but our ledger could not be written ({type(e).__name__}: {e}). "
                                    "Write the number down: the request history of fal.ai still has the file", code="not_written") from None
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
        file = self._made_file(out)
        if not file:
            try: answer = client.result(ticket, seconds)
            except ProviderError as e:
                # The provider took it and may charge for it. So the money stays held until a bill.
                if e.final: ledger.commit(number, "unknown", outcome="failed", code=e.code, why=str(e))
                raise
            files = [answer.get("video")] if about["kind"] == "clip" else answer.get("images")
            place = files[0] if isinstance(files, list) and files else None
            url = place.get("url") if isinstance(place, dict) else None
            if not isinstance(url, str):
                ledger.commit(number, "unknown", outcome="failed", code="no_file", why="the answer names no file")
                raise ProviderError("the request is done, but the answer names no file", code="no_file", final=True)
            data = client.download(url)
            new = out / ".generated.new"
            with open(new, "wb") as f: f.write(data); f.flush(); os.fsync(f.fileno())
            file = out / f"generated{_ending(new, about['kind'])}"
            os.replace(new, file)
        ledger.commit(number, "done", sha256=guard.sha256(file))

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
            self.settle(about["unit"])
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
                if status in ("done", "unknown", "reserved"): cost.update(usd=cost["estimate_usd"], state="list_price" if status == "done" else "held")
                else: cost.update(usd=0.0, state="not_charged")
            if status == "done" and file and not now.get("file"): now["file"] = record.file_of(file)
        return record.update(out / "asset.json", work)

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
        self.settle(unit)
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
        client = self._client(self._key())
        return self._finish(out, about, lambda: self._collect(out, about, line, client, seconds))

    def cancel(self, job):
        """Asks the provider to stop a request. It stays counted as paid and as a try until a bill says otherwise."""
        with self._alone(job): return self._cancel(job)

    def _cancel(self, job):
        self._sync(job["unit"])
        waiting = self._waiting(job)
        if not waiting: raise Refused(f"{job['unit']} {what_of(job)}: nothing is waiting")
        number, line, out = waiting
        try: gone = self._client(self._key()).cancel(line)
        except ProviderError as e: raise JobFailed(f"not cancelled: {e}. It may be done already: run.sh resume <job file>", e.http) from None
        if gone: return self._close(out, number, "cancelled while it stood in the queue", "cancelled")
        raise JobFailed("it is running already and was asked to stop. How it ended: run.sh resume <job file>")

    # ---- the true cost

    def settle(self, unit="*"):
        """Asks the provider what each request was really billed and writes that down. Gives the number still open.

        fal.ai shows bills only to a key with the billing right, so FAL_BILLING_KEY may be a second, read-only key."""
        self._sync(unit)
        still_open, key = 0, KEY if self.pretend else keys.use("FAL_BILLING_KEY") or keys.use("FAL_KEY")
        client = self._client(key)
        for paper, about in self.made(unit).items():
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
    else:
        try:
            with Image.open(path) as img:
                img.load()
                if img.format in KINDS: return KINDS[img.format]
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
