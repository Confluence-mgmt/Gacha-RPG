"""Runs one job: one approved still, one action, one paid request at most.

Order matters. Everything that can say no comes before the first request, and the money is held in the ledger before
anything is sent. The Forge (../../forge, unchanged) does the sending, waiting and downloading.
"""
import json
import os
import re
import tempfile
from contextlib import contextmanager
from pathlib import Path

from . import FORGE, PROJECT, SETTINGS, Refused, guard, record, terms
import generate_media  # noqa: E402  (the Forge)
import media_config  # noqa: E402
import media_ledger  # noqa: E402
from media_providers import MediaError  # noqa: E402

from .pretend import KEY, PretendFal, only_the_pretend_key

LIMITS, ACTIONS = SETTINGS["limits"], SETTINGS["actions"]
FIELDS = {"unit": str, "action": str, "still": str, "motion": str, "seconds": int, "model": str, "resolution": str, "level": int}
# Refusals that say nothing about the action: a wrong key or an empty account does not use up a try.
NOT_A_TRY = {"auth", "quota", "rate_limit", "entitlement", "invalid_request", "not_sent", "no_key"}
SOURCE = json.loads((FORGE / "SOURCE.json").read_text(encoding="utf-8"))


def load(path):
    try: job = json.loads(Path(path).read_text(encoding="utf-8"))
    except (OSError, ValueError) as e: raise Refused(f"{path}: not a job file that can be read ({type(e).__name__})") from None
    if not isinstance(job, dict): raise Refused(f"{path}: a job is one JSON object")
    job = {"resolution": "720p", "level": 0, **job}
    odd, missing = sorted(set(job) - set(FIELDS)), sorted(set(FIELDS) - set(job))
    if odd: raise Refused(f"{path}: unknown fields: {', '.join(odd)}")
    if missing: raise Refused(f"{path}: missing fields: {', '.join(missing)}")
    wrong = [k for k, kind in FIELDS.items() if type(job[k]) is not kind or job[k] == ""]
    if wrong: raise Refused(f"{path}: wrong or empty: {', '.join(wrong)}")
    if not re.fullmatch(r"[a-z][a-z0-9_]{1,30}", job["unit"]): raise Refused(f"{path}: unit is a plain id such as u01")
    if job["action"] not in ACTIONS: raise Refused(f"{path}: action is one of {', '.join(ACTIONS)}")
    if job["level"] not in (0, 1): raise Refused(f"{path}: level is 0, or 1 for the simplified action")
    return job


def prompt_of(job):
    fixed = SETTINGS["prompt"]
    return "\n".join([job["motion"].strip(), fixed["loop" if ACTIONS[job["action"]].get("loop") else "once"], *fixed["always"]])


class Studio:
    """One project folder. A pretend run writes to artifacts/, which git ignores, and has its own ledger."""

    def __init__(self, root=PROJECT, pretend=False, fal=None, get=terms.fetch):
        self.root, self.pretend, self.get = Path(root).resolve(), pretend, get
        self.home = self.root / ("artifacts/art/pretend" if pretend else "art-src") / "units"
        self.fal = fal or (PretendFal() if pretend else generate_media.Transport())

    # ---- what was done and spent so far

    def ledger(self, unit):
        return media_ledger.Ledger(self.home / unit)

    def records(self, unit="*", kind="*"):
        return {p: record.read(p) for p in sorted(self.home.glob(f"{unit}/{kind}/**/asset.json"))}

    def spent(self, unit):
        """Ledger and records say the same. If one was lost, the higher counts, so a lost file never frees money."""
        clips = sum(r["cost"]["usd"] or 0 for r in self.records(unit, "clips").values())
        stills = sum((r.get("cost") or {}).get("usd") or 0 for r in self.records(unit, "still").values())
        return round(max(self.ledger(unit).totals()["usd"], clips) + stills, 6)

    def units(self):
        return sorted(p.name for p in self.home.glob("*") if p.is_dir())

    def _entries(self, unit, action):
        return {k: v for k, v in self.ledger(unit).entries().items() if v["jobDir"].startswith(f"clips/{action}/")}

    def tries(self, unit, action, level):
        """Counted twice as well: by ledger lines and by folders."""
        def used(name, status):
            if not name.startswith(f"level-{level}-"): return False
            if status in ("done", "reserved", "unknown"): return True
            if status != "failed": return False
            try: code = json.loads((self.home / unit / "clips" / action / name / "job.json").read_text(encoding="utf-8"))["receipt"]["outcomeCode"]
            except (OSError, ValueError, KeyError): code = None
            return code not in NOT_A_TRY
        lines = {e["jobDir"].split("/")[2] for e in self._entries(unit, action).values() if used(e["jobDir"].split("/")[2], e["status"])}
        folders = {p.parent.name for p, r in self.records(unit, f"clips/{action}").items() if used(p.parent.name, r["ledger_status"])}
        return len(lines | folders)

    @contextmanager
    def _only_one(self):
        """Two jobs at once must not both take the last dollars. Held until the money is in the ledger."""
        self.home.mkdir(parents=True, exist_ok=True)
        lock = self.root / "artifacts" / "art" / "jobs.lock"
        lock.parent.mkdir(parents=True, exist_ok=True)
        with open(lock, "a+b") as handle:
            try: media_ledger._lock_file(handle)
            except OSError: raise Refused("another art job is just starting. Try again in a moment") from None
            free = [False]

            def release():
                if not free[0]: free[0] = True; media_ledger._unlock_file(handle)
            try: yield release
            finally: release()

    # ---- everything that can say no

    def check(self, job):
        """Gives (the record of the still, the prompt, the used tries). Raises Refused with the way out."""
        unit, action, level = job["unit"], job["action"], job["level"]
        guard.check_text(unit, "unit")
        guard.check_text(job["motion"], "motion")
        still = guard.check_picture(self.root, job["still"], "still")
        if not record.approved(still): raise Refused(f"still: {job['still']} is not approved yet. run.sh review <its asset.json> --verdict approved --by founder --why \"...\"")
        if still.get("pretend") and not self.pretend: raise Refused("still: this is a pretend picture, no money is spent on it")
        waiting = [e["jobDir"] for e in self._entries(unit, action).values() if e["status"] == "reserved"]
        if waiting: raise Refused(f"{unit}/{waiting[0]} was sent and has not come back yet. First: run.sh resume <job file>, it costs nothing")
        clips = self.records(unit, f"clips/{action}")
        good = [p.parent.name for p, r in clips.items() if record.approved(r)]
        if good: raise Refused(f"{unit} {action} already has an approved clip: {good[0]}. Reject that one first if it must be made again")
        used = self.tries(unit, action, level)
        if used >= LIMITS["tries"]:
            if level == 0:
                raise Refused(f"{unit} {action}: {used} tries are used up. Simplify the action: write a simpler motion and set \"level\": 1 (spec 15.4)")
            raise Refused(f"{unit} {action}: {used} tries are used up, also for the simplified action. Use the fallback in 15.7 of the spec")
        if level == 1 and any(r["level"] == 0 and guard.words(r["motion"]) == guard.words(job["motion"]) for r in clips.values()):
            raise Refused(f"{unit} {action}: \"level\": 1 means a simpler action, but the motion is the same text as before. Simplify it")
        return still, prompt_of(job), used

    def _afford(self, job, price):
        unit = job["unit"]
        if price is None: raise Refused(f"there is no known price for {job['model']} at {job['resolution']}, so the budget cannot be kept. Take another model")
        for spent, limit, what in ((self.spent(unit), LIMITS["usd_per_unit"], unit), (sum(map(self.spent, self.units())), LIMITS["usd_total"], "all units together")):
            if spent + price > limit + 1e-9:
                raise Refused(f"budget: {what} used {spent:.2f} of {limit:.2f} USD, this clip costs {price:.2f}. Nothing was sent")

    # ---- the job

    def _arguments(self, job, prompt_file, out, send):
        still = str(self.root / job["still"])
        words = ["video", "--provider", "fal", "--model", job["model"], "--prompt-file", str(prompt_file), "--reference", still,
                 "--duration", str(job["seconds"]), "--resolution", job["resolution"], "--out-dir", str(out), "--project-dir", str(self.home / job["unit"]),
                 "--budget-usd", str(LIMITS["usd_per_unit"]), "--timeout", "1800", "--poll-interval", "5",
                 # The same words may give a better clip the next time. The three tries are the limit, not this.
                 "--allow-duplicate"]
        if ACTIONS[job["action"]].get("loop"): words += ["--last-frame", still]
        return generate_media.parser().parse_args(words + (["--execute"] if send else []))

    def plan(self, job):
        """What a paid run would do. Sends nothing, writes nothing."""
        still, prompt, used = self.check(job)
        with tempfile.TemporaryDirectory() as tmp:
            words = Path(tmp) / "prompt.txt"
            words.write_text(prompt, encoding="utf-8")
            plan, *_ = generate_media.prepare(self._arguments(job, words, Path(tmp) / "out", False))
        self._afford(job, plan["estimate"]["usd"])
        return {"unit": job["unit"], "action": job["action"], "try": used + 1, "of": LIMITS["tries"], "model": job["model"], "usd": plan["estimate"]["usd"],
                "price": plan["estimate"]["basis"], "unit_spent_usd": self.spent(job["unit"]), "unit_limit_usd": LIMITS["usd_per_unit"], "prompt": prompt}

    def run(self, job):
        with self._only_one() as release, tempfile.TemporaryDirectory() as tmp:
            plan = self.plan(job)
            if not self.pretend and not media_config.api_key("fal"): raise Refused("FAL_KEY is not set on this machine. Nothing was sent")
            paper = {"read_on": record.now()[:10], "note": "pretend run: nothing was bought, no terms apply"} if self.pretend else terms.read(self.root, job["model"], self.get)
            place = self.home / job["unit"] / "clips" / job["action"]
            number = 1 + max([int(p.name.rsplit("-", 1)[1]) for p in place.glob("level-*-*")] or [0])
            out = place / f"level-{job['level']}-{number}"
            about = {"schema": "asset.v1", "kind": "clip", "unit": job["unit"], "action": job["action"], "level": job["level"], "try": plan["try"], "file": None,
                     "tool": {"name": SOURCE["name"], "commit": SOURCE["commit"], "page": SOURCE["page"], "called_by": "tools/art/jobs"}, "provider": "fal.ai",
                     "model": job["model"], "motion": job["motion"], "prompt": plan["prompt"], "date": record.now(), "terms": paper,
                     "settings": {k: job[k] for k in ("seconds", "resolution")}, "references": [{"path": job["still"], "sha256": guard.sha256(self.root / job["still"])}],
                     "request_id": None, "outcome": "sent", "ledger_status": "reserved", "cost": {"usd": plan["usd"], "state": "held", "estimate_usd": plan["usd"], "basis": plan["price"]},
                     "review": None, "changes": [], "pretend": self.pretend}
            words = Path(tmp) / "prompt.txt"
            words.write_text(plan["prompt"], encoding="utf-8")
            args = self._arguments(job, words, out, True)

            def first_call():
                record.write(out, about)
                release()
            return self._finish(out, about, lambda door: generate_media.execute(args, door), first_call)

    def _finish(self, out, about, work, first_call=lambda: None):
        """Whatever happens in between, the record and the ledger end up saying the same."""
        problem, unit = None, about["unit"]
        try:
            if self.pretend:
                with only_the_pretend_key(): work(_Door(self.fal, first_call))
            else: work(_Door(self.fal, first_call))
        except MediaError as e: problem = e
        finally:
            if (out / "job.json").is_file(): self._write_down(out, about)
        if not (out / "asset.json").is_file(): raise problem or Refused("nothing was sent")
        self.settle(unit)
        about = record.read(out / "asset.json")
        if problem: raise JobFailed(f"{problem} (outcome: {about['outcome']}, record: {self._short(out)}/asset.json)")
        return out, about

    def _short(self, path):
        return path.relative_to(self.root).as_posix()

    def _write_down(self, out, about):
        text = (out / "job.json").read_text(encoding="utf-8")
        # The project is public: no folder names of this machine in a file that is committed.
        (out / "job.json").write_text(text.replace(json.dumps(str(self.root))[1:-1] + "/", ""), encoding="utf-8")
        sent = json.loads(text)
        name = f"clips/{about['action']}/{out.name}"
        line = next((e for e in self.ledger(about["unit"]).entries().values() if e["jobDir"] == name), None)
        status = line["status"] if line else "unknown"
        about.update(ledger_status=status, request_id=sent.get("requestId"), outcome=sent["status"])
        if status in ("done", "unknown", "reserved"): about["cost"].update(usd=about["cost"]["estimate_usd"], state="list_price" if status == "done" else "held")
        else: about["cost"].update(usd=0.0, state="not_charged")
        file = out / ((sent.get("artifact") or {}).get("path") or "-")
        if file.is_file(): about["file"] = record.file_of(file)
        if sent.get("crop"): about["crop"] = sent["crop"]
        record.write(out, about)

    def resume(self, job):
        """Fetches a clip that was sent and paid but did not come back in time. Never a new request."""
        unit, ledger = job["unit"], self.ledger(job["unit"])
        open_ones = {k: e for k, e in self._entries(unit, job["action"]).items() if e["status"] == "reserved"}
        if not open_ones: raise Refused(f"{unit} {job['action']}: nothing is waiting")
        key, line = next(iter(open_ones.items()))
        out = self.home / unit / line["jobDir"]
        try: sent = json.loads((out / "job.json").read_text(encoding="utf-8"))
        except (OSError, ValueError): sent = {}
        ended = {"done": "done", "failed": "failed", "expired": "failed", "not_sent": "not_sent"}.get(sent.get("status"))
        if not sent.get("requestId"): ended = ended or "unknown"
        if ended:
            # The machine stopped between two writes. Without a request number nobody can fetch it: it counts as paid.
            ledger.commit(key, status=ended, job_id=sent.get("requestId"), sha256=(sent.get("artifact") or {}).get("sha256"))
            if not (out / "asset.json").is_file(): raise Refused(f"{unit}/{line['jobDir']} was cut off before anything was written. It is closed as {ended} in the ledger")
            about = record.read(out / "asset.json")
            if sent: self._write_down(out, about)
            else: about.update(ledger_status=ended, outcome=ended); record.write(out, about)
            self.settle(unit)
            return out, record.read(out / "asset.json")
        args = generate_media.parser().parse_args(["resume", "--job", str(out / "job.json"), "--project-dir", str(self.home / unit), "--timeout", "1800"])
        return self._finish(out, record.read(out / "asset.json"), lambda door: generate_media.resume(args, door))

    # ---- the true cost

    def settle(self, unit="*"):
        """Asks the provider what each request was really billed and writes that down. Gives the number still open.

        fal.ai shows bills only to a key with the billing right, so FAL_BILLING_KEY may be a second, read-only key."""
        still_open, key = 0, KEY if self.pretend else os.environ.get("FAL_BILLING_KEY") or media_config.api_key("fal")
        for paper, about in self.records(unit, "clips").items():
            if about["cost"]["state"] == "billed" or not about["request_id"] or about["ledger_status"] == "reserved": continue
            usd = None
            if key:
                url = f"{SETTINGS['billing_page']}?request_id={about['request_id']}&start={about['date'][:10]}"
                try: answer = self.fal.api("GET", url, key, meta={"authScheme": "Key"})
                except MediaError: answer = {}
                lines = [e["cost_total"] for e in answer.get("billing_events") or [] if e.get("request_id") == about["request_id"]]
                if lines: usd = round(sum(lines), 6)
            if usd is None:
                still_open += about["cost"]["state"] != "not_charged"
                continue
            ledger = self.ledger(about["unit"])
            for number, line in ledger.entries().items():
                if line["jobDir"] == paper.parent.relative_to(self.home / about["unit"]).as_posix():
                    ledger.commit(number, status=line["status"], actual_usd=usd, job_id=about["request_id"], sha256=line.get("sha256"))
            about["cost"].update(usd=usd, state="billed", basis=f"billed by the provider, asked on {record.now()[:10]}")
            record.write(paper.parent, about)
        return still_open


class JobFailed(Exception):
    """Something was sent and did not end well. The record says what."""


class _Door:
    """Passes everything on, and does one thing before the first request leaves."""

    def __init__(self, fal, first_call):
        self.fal, self.first_call = fal, first_call

    def api(self, *args, **more):
        if self.first_call: self.first_call(); self.first_call = None
        return self.fal.api(*args, **more)

    def download(self, *args, **more):
        return self.fal.download(*args, **more)
