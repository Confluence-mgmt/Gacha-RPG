"""Runs one job: one approved still, one action, one paid request at most.

Order matters. Everything that can say no comes before the first request, and the money is held in the ledger before
anything is sent. The Forge (../../forge, unchanged) does the sending, waiting and downloading.
"""
import json
import re
import tempfile
from datetime import datetime, timedelta, timezone
from pathlib import Path

from . import FORGE, PROJECT, SETTINGS, Refused, guard, keys, record, terms
import generate_media  # noqa: E402  (the Forge)
import media_ledger  # noqa: E402
from media_providers import MediaError  # noqa: E402

from .pretend import KEY, PretendFal, only_the_pretend_key

LIMITS, ACTIONS = SETTINGS["limits"], SETTINGS["actions"]
FIELDS = {"unit": str, "action": str, "still": str, "motion": str, "seconds": int, "model": str, "resolution": str, "level": int}
# Refusals before the provider took the request (no request number) that say nothing about the action, such as a wrong key.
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
        """Summed by reservation, whose number is never used twice, from ledger and record. A lost or deleted file never frees money."""
        lines, clips = {k: v for k, v in self.ledger(unit).entries().items() if v["status"] != "not_sent"}, {}
        for number, line in lines.items():
            usd = line.get("actualUsd")
            if usd is None: usd = 0 if line["status"] == "failed" else line.get("reservedUsd")
            clips[number] = record.amount(usd, f"ledger of {unit}: the cost of {line['jobDir']}")
        for paper, about in self.records(unit, "clips").items():
            number, usd = about.get("reservation") or str(paper), record.amount(about["cost"]["usd"], f"{paper}: cost.usd")
            # A bill beats what was only held. In every other case the higher one counts.
            only_held = about["cost"]["state"] == "billed" and lines.get(number, {}).get("actualUsd") is None
            clips[number] = usd if only_held else max(usd, clips.get(number, 0))
        stills = (record.amount((r.get("cost") or {}).get("usd", 0), f"{p}: cost.usd") for p, r in self.records(unit, "still").items())
        return round(sum(clips.values()) + sum(stills), 6)

    def units(self):
        return sorted(p.name for p in self.home.glob("*") if p.is_dir())

    def _entries(self, unit, action):
        return {k: v for k, v in self.ledger(unit).entries().items() if v["jobDir"].startswith(f"clips/{action}/")}

    def tries(self, unit, action, level):
        """Counted by reservation as well, from the ledger and from the records."""
        def used(name, status):
            if not name.startswith(f"level-{level}-"): return False
            if status in ("done", "reserved", "unknown"): return True
            if status != "failed": return False
            try: code = json.loads((self.home / unit / "clips" / action / name / "job.json").read_text(encoding="utf-8"))["receipt"]["outcomeCode"]
            except (OSError, ValueError, KeyError): code = None
            return code not in NOT_A_TRY
        lines = {k for k, e in self._entries(unit, action).items() if used(e["jobDir"].split("/")[2], e["status"])}
        folders = {r.get("reservation") or str(p) for p, r in self.records(unit, f"clips/{action}").items() if used(p.parent.name, r["ledger_status"])}
        return len(lines | folders)

    # ---- everything that can say no

    def check(self, job):
        """Gives (the record of the still, the prompt, the used tries). Raises Refused with the way out."""
        unit, action, level = job["unit"], job["action"], job["level"]
        for name in ("usd_per_unit", "usd_total"): record.amount(LIMITS[name], f"settings.json: {name}")
        if type(LIMITS["tries"]) is not int or LIMITS["tries"] < 0: raise Refused(f"settings.json: tries must be a whole number, 0 or more. It is {LIMITS['tries']!r}")
        guard.check_text(unit, "unit")
        guard.check_text(job["motion"], "motion")
        still = guard.check_picture(self.root, job["still"], "still")
        if not record.approved(still): raise Refused(f"still: {job['still']} is not approved yet. run.sh review <its asset.json> --verdict approved --by founder --why \"...\"")
        if still.get("kind") != "still": raise Refused(f"still: {job['still']} is recorded as a {still.get('kind')}, not as a still")
        if still.get("unit") != unit: raise Refused(f"still: {job['still']} shows {still.get('unit')}, the job is for {unit}")
        if still.get("pretend") and not self.pretend: raise Refused("still: this is a pretend picture, no money is spent on it")
        waiting = [e["jobDir"] for e in self._entries(unit, action).values() if e["status"] == "reserved"]
        if waiting: raise Refused(f"{unit}/{waiting[0]} was sent and has not come back yet. First: run.sh resume <job file>, it costs nothing. If the provider has lost it: run.sh close <job file>")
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
        record.amount(price, "the price")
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
        with record.lock(self.root) as release, tempfile.TemporaryDirectory() as tmp:
            plan = self.plan(job)
            self._key()
            price = "pretend" if self.pretend else terms.check_price(job["model"], self.get)
            paper = {"read_on": record.now()[:10], "note": "pretend run: nothing was bought, no terms apply"} if self.pretend else terms.read(self.root, job["model"], self.get)
            place = self.home / job["unit"] / "clips" / job["action"]
            names = [p.name for p in place.glob("level-*-*")] + [e["jobDir"] for e in self._entries(job["unit"], job["action"]).values()]
            number = 1 + max([int(n.rsplit("-", 1)[1]) for n in names] or [0])  # A deleted folder never gives its number back.
            out = place / f"level-{job['level']}-{number}"
            about = {"schema": "asset.v1", "kind": "clip", "unit": job["unit"], "action": job["action"], "level": job["level"], "try": plan["try"], "file": None,
                     "tool": {"name": SOURCE["name"], "commit": SOURCE["commit"], "page": SOURCE["page"], "called_by": "tools/art/jobs"}, "provider": "fal.ai",
                     "model": job["model"], "motion": job["motion"], "prompt": plan["prompt"], "date": record.now(), "terms": paper,
                     "settings": {k: job[k] for k in ("seconds", "resolution")}, "references": [{"path": job["still"], "sha256": guard.sha256(self.root / job["still"])}],
                     "request_id": None, "reservation": None, "outcome": "sent", "ledger_status": "reserved", "cost": {"usd": plan["usd"], "state": "held", "estimate_usd": plan["usd"], "basis": f"{plan['price']}; {price}"},
                     "review": None, "changes": [], "pretend": self.pretend}
            words = Path(tmp) / "prompt.txt"
            words.write_text(plan["prompt"], encoding="utf-8")
            args = self._arguments(job, words, out, True)

            def first_call():
                about["reservation"] = json.loads((out / "job.json").read_text(encoding="utf-8"))["ledger"]["reservationId"]
                try: record.write(out, about)
                finally: release()
            return self._finish(out, about, lambda door: generate_media.execute(args, door), first_call)

    def _key(self):
        if self.pretend: return KEY
        key, _ = keys.use("FAL_KEY"), keys.use("FAL_BILLING_KEY")  # Both are looked at before anything is sent.
        if not key: raise Refused("FAL_KEY is not set on this machine. Nothing was sent")
        return key

    def _finish(self, out, about, work, first_call=lambda: None):
        """Whatever happens in between, the record and the ledger end up saying the same."""
        problem, unit = None, about["unit"]
        try:
            if self.pretend:
                with only_the_pretend_key(): work(_Door(self.fal, first_call))
            else: work(_Door(self.fal, first_call))
        except MediaError as e: problem = e
        finally:
            if (out / "asset.json").is_file() and (out / "job.json").is_file(): self._write_down(out, about)
        if not (out / "asset.json").is_file(): raise problem or Refused("nothing was sent")
        self.settle(unit)
        about = record.read(out / "asset.json")
        if problem: raise JobFailed(f"{problem} (outcome: {about['outcome']}, record: {self._short(out)}/asset.json)", (problem.provider or {}).get("httpStatus"))
        return out, about

    def _short(self, path):
        return path.relative_to(self.root).as_posix()

    def _write_down(self, out, about):
        text = (out / "job.json").read_text(encoding="utf-8")
        # The project is public: no folder names of this machine in a file that is committed.
        (out / "job.json").write_text(text.replace(json.dumps(str(self.root))[1:-1] + "/", ""), encoding="utf-8")
        sent = json.loads(text)
        ledger, key = self.ledger(about["unit"]), about["reservation"]
        line = ledger.entries().get(key, {"status": "unknown"})
        if line["status"] == "failed" and sent.get("requestId"):
            # The provider took it, and says that a failed one may still be charged. So the money stays held until a bill.
            line = ledger.commit(key, status="unknown", job_id=sent["requestId"])
        status, file = line["status"], out / ((sent.get("artifact") or {}).get("path") or "-")

        def work(record_now):
            record_now.update(ledger_status=status, request_id=sent.get("requestId"), outcome=sent["status"])
            cost = record_now["cost"]
            if cost["state"] != "billed":
                if status in ("done", "unknown", "reserved"): cost.update(usd=cost["estimate_usd"], state="list_price" if status == "done" else "held")
                else: cost.update(usd=0.0, state="not_charged")
            if file.is_file(): record_now["file"] = record.file_of(file)
            if sent.get("crop"): record_now["crop"] = sent["crop"]
        return record.update(out / "asset.json", work)

    def _close(self, out, key, status, sent, why):
        """Ends a request nobody can fetch any more. It counts as paid and as a try."""
        unit = out.parent.parent.parent.name
        self.ledger(unit).commit(key, status=status, job_id=sent.get("requestId"), sha256=(sent.get("artifact") or {}).get("sha256"))
        if not (out / "asset.json").is_file(): raise Refused(f"{self._short(out)} was cut off before anything was written. It is closed as {status} in the ledger")
        if sent: self._write_down(out, record.read(out / "asset.json"))
        record.update(out / "asset.json", lambda r: r.update(ledger_status=status, outcome="done" if status == "done" else "closed", closed_because=why))
        self.settle(unit)
        return out, record.read(out / "asset.json")

    def close(self, job, why):
        """For a clip the provider has lost. Asks once more, and closes only on "not here" or after a day."""
        if not why.strip(): raise Refused("say why it is closed")
        try: return self.resume(job, 60)
        except JobFailed as e:
            waiting = {k: v for k, v in self._entries(job["unit"], job["action"]).items() if v["status"] == "reserved"}
            if not waiting: raise
            key, line = next(iter(waiting.items()))
            sent_at = datetime.fromisoformat(line["reservedAt"].replace("Z", "+00:00"))
            if e.http not in (404, 410) and datetime.now(timezone.utc) - sent_at < timedelta(days=1):
                raise Refused(f"not closed: {e}. The provider did not say it is gone, and it was sent less than a day ago") from None
            out = self.home / job["unit"] / line["jobDir"]
            return self._close(out, key, "unknown", json.loads((out / "job.json").read_text(encoding="utf-8")), why)

    def resume(self, job, seconds=1800):
        """Fetches a clip that was sent and paid but did not come back in time. Never a new request."""
        unit = job["unit"]
        open_ones = {k: e for k, e in self._entries(unit, job["action"]).items() if e["status"] == "reserved"}
        if not open_ones: raise Refused(f"{unit} {job['action']}: nothing is waiting")
        key, line = next(iter(open_ones.items()))
        out = self.home / unit / line["jobDir"]
        try: sent = json.loads((out / "job.json").read_text(encoding="utf-8"))
        except (OSError, ValueError): sent = {}
        ended = {"done": "done", "failed": "failed", "expired": "failed", "not_sent": "not_sent"}.get(sent.get("status"))
        if not sent.get("requestId"): ended = ended or "unknown"
        elif ended == "failed": ended = "unknown"  # Taken by the provider, so it may be charged.
        if ended:
            # The machine stopped between two writes. Without a request number nobody can fetch it: it counts as paid.
            return self._close(out, key, ended, sent, "the machine stopped before the end was written down")
        self._key()
        args = generate_media.parser().parse_args(["resume", "--job", str(out / "job.json"), "--project-dir", str(self.home / unit), "--timeout", str(seconds)])
        return self._finish(out, record.read(out / "asset.json"), lambda door: generate_media.resume(args, door))

    # ---- the true cost

    def settle(self, unit="*"):
        """Asks the provider what each request was really billed and writes that down. Gives the number still open.

        fal.ai shows bills only to a key with the billing right, so FAL_BILLING_KEY may be a second, read-only key."""
        still_open, key = 0, KEY if self.pretend else keys.use("FAL_BILLING_KEY") or keys.use("FAL_KEY")
        door = _Door(self.fal, None)
        for paper, about in self.records(unit, "clips").items():
            if about["cost"]["state"] == "billed" or not about["request_id"] or about["ledger_status"] == "reserved": continue
            answer = {}
            if key:
                try: answer = door.api("GET", f"{SETTINGS['billing_page']}?request_id={about['request_id']}&start={about['date'][:10]}", key, meta={"authScheme": "Key"})
                except MediaError: pass
            lines = [e.get("cost_total") for e in answer.get("billing_events") or [] if isinstance(e, dict) and e.get("request_id") == about["request_id"]]
            try: usd = round(sum(record.amount(v, "a bill") for v in lines), 6)
            except Refused: lines = []
            if not lines:
                still_open += 1
                continue
            ledger, number = self.ledger(about["unit"]), about["reservation"]
            line = ledger.entries().get(number)
            if line: ledger.commit(number, status=line["status"], actual_usd=usd, job_id=about["request_id"], sha256=line.get("sha256"))
            record.update(paper, lambda r: r["cost"].update(usd=usd, state="billed", basis=f"billed by the provider, asked on {record.now()[:10]}"))
        return still_open


class JobFailed(Exception):
    """Something was sent and did not end well. The record says what."""

    def __init__(self, text, http=None):
        super().__init__(text)
        self.http = http


class _Door:
    """Passes everything on, does one thing before the first request leaves, and lets no key out in an error."""

    def __init__(self, fal, first_call):
        self.fal, self.first_call = fal, first_call

    def api(self, *args, **more):
        if self.first_call: self.first_call(); self.first_call = None
        return self._safely(self.fal.api, *args, **more)

    def download(self, *args, **more):
        return self._safely(self.fal.download, *args, **more)

    def _safely(self, call, *args, **more):
        try: return call(*args, **more)
        except MediaError as e:
            e.args = (keys.clean(str(e)),)
            raise
        except Exception as e:  # An error of Python itself may quote the header with the key in it.
            raise MediaError(f"the request broke off ({type(e).__name__}: {keys.clean(str(e))})") from None
