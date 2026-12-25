"""Our own client, our own ledger and still jobs. The network is blocked: below provider.Transport stands a pretend web."""
import ast
import email.message
import io
import json
import os
import pickle
import re
import socket
import ssl
import subprocess
import sys
from contextlib import redirect_stdout
from pathlib import Path
from unittest import mock
from urllib import error, request
from urllib.response import addinfourl

from PIL import Image

from artjobs import JOBS, SETTINGS, Refused, __main__ as cli, guard, models, provider, record
from artjobs.job import STILL_FIELDS, JobFailed, Studio, load
from artjobs.ledger import Ledger
from artjobs.pretend import KEY, PretendFal, draw_still
from artjobs.provider import ProviderError, Transport

from . import test_jobs
from .test_jobs import MODEL, STILL

FLUX, FLUX_EDIT, SEED_EDIT = "blackforestlabs/flux-3.1/text-to-image", "blackforestlabs/flux-3.1/edit-image", "bytedance/seedream/v5.5/edit"


class Case(test_jobs.Case):
    def picture(self, **more):
        return {**PICTURE, **more}


class Web(request.HTTPSHandler):
    """Answers like https would, from a pretend fal.ai. faults: {(method, part of the address): [an answer or an error, ...]}, used up one by one."""

    def __init__(self, fal, faults=None):
        super().__init__()
        self.fal, self.faults, self.seen = fal, {k: list(v) for k, v in (faults or {}).items()}, []

    def https_open(self, ask):
        method, url, body, head = ask.get_method(), ask.full_url, ask.data, dict(ask.header_items())
        self.seen.append((method, url, head))
        for (m, part), waiting in self.faults.items():
            if m == method and part in url and waiting:
                fault = waiting.pop(0)
                if callable(fault): fault = fault(lambda: self.real(method, url, head, body))
                if isinstance(fault, BaseException): raise fault
                if fault is not None: return self.say(url, *fault)
        return self.say(url, 200, self.real(method, url, head, body))

    def real(self, method, url, head, body):
        key = head.get("Authorization", "").removeprefix("Key ") or None
        if method == "GET" and url.startswith("https://v3b.fal.media/"):
            assert key is None, "the key was sent to the file store"
            return self.fal.download(url)
        return json.dumps(self.fal.api(method, url, key, body)).encode()

    @staticmethod
    def say(url, code, data, headers=None):
        head = email.message.Message()
        for k, v in {"Content-Length": str(len(data)), **(headers or {})}.items(): head[k] = v
        answer = addinfourl(io.BytesIO(data), head, url, code)
        answer.msg = "pretend"
        return answer


def on_the_web(fal, faults=None):
    door, web = Transport(), Web(fal, faults)
    door.with_key, door.plain, door.web = request.build_opener(provider._StayHere(), web), request.build_opener(web), web
    return door


class Skills(Case):
    def test_art_no_third_party_skill(self):
        self.assertFalse((JOBS.parent / "forge").exists())
        allowed = {*sys.stdlib_module_names, "artjobs", "cv2", "numpy", "PIL"}
        for path in JOBS.rglob("*.py"):
            for node in ast.walk(ast.parse(path.read_text(encoding="utf-8"))):
                names = [a.name for a in node.names] if isinstance(node, ast.Import) else [node.module or ""] if isinstance(node, ast.ImportFrom) and not node.level else []
                for name in names: self.assertIn(name.split(".")[0], allowed, path)
        for path in (JOBS / "artjobs").glob("*.py"):
            text = path.read_text(encoding="utf-8")
            self.assertNotRegex(text, r"(?i)forge|sys\.path")
            self.assertNotIn("Image" + "Math", text)  # GHSA-rr9w-vmjp-9cg9, no fix yet


class Offline(Case):
    def test_art_jobs_offline(self):
        """The whole paid way through our real client, with a pretend web below it."""
        self.still("u02", pretend=False)
        door = on_the_web(PretendFal())
        os.environ["FAL_KEY"] = KEY
        job = self.job(unit="u02", still=STILL.replace("u01", "u02"), action="idle")
        out, about = Studio(self.root, fal=door, get=test_jobs.Paid.pages(self)).run(job)
        self.assertEqual((about["outcome"], about["ledger_status"], about["cost"]), ("done", "done", {**about["cost"], "usd": 0.3, "state": "billed"}))
        steps = [(m, re.sub(r"pretend-[0-9a-f]{12}|\?.*", "*", url)) for m, url, _ in door.web.seen]
        self.assertEqual(steps, [("POST", "https://rest.fal.ai/storage/upload/initiate*"), ("PUT", "https://v3b.fal.media/pretend-upload/0-picture-1.png"),
                                 ("POST", f"https://queue.fal.run/{MODEL}"), ("GET", "https://queue.fal.run/pretend/requests/*/status"), ("GET", "https://queue.fal.run/pretend/requests/*"),
                                 ("GET", "https://v3b.fal.media/files/*.mp4"), ("GET", "https://api.fal.ai/v1/models/billing-events*")])
        for _, url, head in door.web.seen: self.assertEqual(head.get("Authorization"), None if "fal.media" in url else f"Key {KEY}", url)
        self.assertEqual(door.web.seen[2][2]["X-app-fal-disable-fallback"], "true")
        (sent,) = door.web.fal.sent
        self.assertEqual({k: sent[k] for k in ("duration", "generate_audio")}, {"duration": "3", "generate_audio": False})
        self.assertEqual(sent["start_image_url"], sent["end_image_url"])
        self.assertNotIn(KEY, "".join(p.read_text() for p in self.root.rglob("*.json*")))

    def ended(self, faults, **fal):
        """Runs one job over the web with these faults. Gives (studio, web, problem)."""
        self.n = getattr(self, "n", 0) + 1
        unit = f"t{self.n}"
        self.still(unit)
        door = on_the_web(PretendFal(billed_later=True, **fal), faults)
        studio, job = Studio(self.root, pretend=True, fal=door), self.job(unit=unit, still=STILL.replace("u01", unit))
        try: studio.run(job); problem = None
        except JobFailed as e: problem = str(e)
        (about,) = studio.records(unit, "clips").values()
        (line,) = studio.ledger(unit).entries().values()
        self.assertEqual(about["ledger_status"], line["status"])
        self.assertLessEqual(len(door.web.fal.sent), 1)
        return studio, job, about, (line["status"], studio.spent(unit), studio.tries(unit, "basic_1", 0)), problem

    def test_what_each_error_at_the_door_means_for_the_money(self):
        said = lambda code, body: [(code, json.dumps(body).encode())]
        submit = ("POST", "queue.fal.run")
        free, a_try, held = ("failed", 0, 0), ("failed", 0, 1), ("unknown", 0.336, 1)
        for faults, want in (
                (said(401, {"detail": "Invalid key", "type": "rejected_key"}), free), (said(403, {"detail": "Exhausted balance"}), free), (said(429, {"error": "queue is full"}), free),
                (said(400, {"detail": "bad header"}), free),
                (said(422, {"detail": [{"loc": ["body", "prompt"], "msg": "no", "type": "content_policy_violation"}]}), a_try),
                (said(500, {"detail": "oops"}), held), (said(502, "<html>"), held), (said(504, {"detail": "slow", "error_type": "request_timeout"}), held), (said(302, {}), held),
                ([(200, b"<html>")], held), (said(200, {"status": "IN_QUEUE"}), held), (said(200, {"request_id": "../../x"}), held),
                ([TimeoutError("timed out")], held), ([error.URLError(TimeoutError("timed out"))], held), ([ConnectionResetError()], held), ([error.URLError("odd")], held),
                ([error.URLError(socket.gaierror("no such host"))], ("not_sent", 0, 0)), ([error.URLError(ConnectionRefusedError())], ("not_sent", 0, 0)),
                ([error.URLError(ssl.SSLCertVerificationError("bad"))], ("not_sent", 0, 0)), ([OSError("Tunnel connection failed: 403 Forbidden")], ("not_sent", 0, 0))):
            with self.subTest(faults): self.assertEqual(self.ended({submit: faults})[3], want)

    def test_an_answer_that_got_lost_is_paid_and_never_sent_again(self):
        def lost(real): real(); return TimeoutError("timed out")
        studio, job, about, money, problem = self.ended({("POST", "queue.fal.run"): [lost]})
        self.assertEqual((len(studio.fal.web.fal.jobs), money), (1, ("unknown", 0.336, 1)))
        self.assertIn("counts as paid", problem)
        self.assertEqual((about["outcome"], about["cost"]["state"]), ("unknown", "held"))

    def test_a_failed_upload_costs_nothing(self):
        for faults in ({("POST", "initiate"): [(401, b"{}")]}, {("PUT", "pretend-upload"): [(403, b"")]}, {("POST", "initiate"): [(200, b'{"file_url": 1}')]}, {("PUT", "pretend-upload"): [TimeoutError()] * 9}):
            studio, *_, money, _ = self.ended(faults)
            self.assertEqual((money, studio.fal.web.fal.sent), (("not_sent", 0, 0), []))

    def test_passing_faults_are_asked_again(self):
        busy = [(503, b""), TimeoutError(), (429, b"{}"), (200, b"", {"Content-Length": "9"})]
        for step in (("POST", "initiate"), ("PUT", "pretend-upload"), ("GET", "/status"), ("GET", ".mp4")):
            faults = busy[:3] if step[0] == "PUT" else busy
            with self.subTest(step): self.assertEqual(self.ended({step: faults})[3], ("done", 0.336, 1))

    def test_a_long_fault_leaves_it_waiting(self):
        for step in (("GET", "/status"), ("GET", ".mp4")):
            studio, job, _, money, _ = self.ended({step: [(503, b"")] * 6})
            self.assertEqual(money, ("reserved", 0.336, 1))
            self.assertEqual(studio.resume(job)[1]["outcome"], "done")
            self.assertEqual(len(studio.fal.web.fal.sent), 1)

    def test_a_failure_of_the_model_is_final_and_held(self):
        def failed(real): return 200, json.dumps({**json.loads(real()), "error": "Runner died", "error_type": "runner_disconnected"}).encode()
        for faults in ({("GET", "/status"): [failed], ("GET", "requests/pretend"): [None, (503, b'{"detail": "x", "error_type": "runner_disconnected"}')]},
                       {("GET", "requests/pretend"): [None, (499, b'{"detail": "cancelled"}')]}, {("GET", "requests/pretend"): [None, (200, b'{"video": null}')]}):
            if ("GET", "/status") in faults: faults[("GET", "requests/pretend")].pop(0)  # the first fault answers the status itself
            _, _, about, money, _ = self.ended(faults)
            self.assertEqual((about["outcome"], money), ("failed", ("unknown", 0.336, 1)))

    def test_a_damaged_file_is_not_taken(self):
        studio, job, about, money, problem = self.ended({("GET", ".mp4"): [(200, b"not a film")]})
        self.assertIn("not a clip that can be read", problem)
        self.assertEqual((about["file"], money), (None, ("reserved", 0.336, 1)))
        self.assertTrue(studio.resume(job)[1]["file"])

    def test_doubled_answers_count_once(self):
        fal = PretendFal(billed_later=True)
        studio = Studio(self.root, pretend=True, fal=fal)
        studio.run(self.job())
        first = next(iter(fal.jobs))

        class Again(PretendFal):  # an old answer comes back for a new request
            def api(self, method, url, *a, **k):
                answer = super().api(method, url, *a, **k)
                return {**answer, "request_id": first} if "status_url" in answer else answer
        with self.assertRaisesRegex(JobFailed, "number of an older request"): Studio(self.root, pretend=True, fal=Again(billed_later=True)).run(self.job(action="skill"))
        self.assertAlmostEqual(studio.spent("u01"), 0.672)
        for _ in range(3): studio.settle()
        fal.billed_later = False
        for _ in range(3): studio.settle()
        self.assertAlmostEqual(studio.spent("u01"), 0.636)
        self.refused("nothing is waiting", studio.resume, self.job())

    def test_the_key_goes_nowhere_else(self):
        door = on_the_web(PretendFal())
        for url in ("https://queue.fal.run.evil.example/x", "https://evil.example/", "http://queue.fal.run/x"):
            with self.assertRaises(ProviderError): door.api("GET", url, KEY)
        self.assertEqual(door.web.seen, [])
        away = on_the_web(PretendFal(), {("GET", "queue.fal.run"): [(302, b"", {"Location": "https://evil.example/"})]})
        with self.assertRaises(ProviderError): away.api("GET", "https://queue.fal.run/x", KEY)
        self.assertEqual(len(away.web.seen), 1)

    def test_a_bill_on_more_than_one_page_is_not_believed(self):
        page = lambda more, *costs: [(200, json.dumps({"has_more": more, "billing_events": [{"request_id": "r1", "cost_total": c} for c in costs]}).encode())]
        ask = lambda faults: provider.Client(on_the_web(PretendFal(), {("GET", "billing"): faults}), KEY).bill("r1", "2026-12-25")
        self.assertEqual([ask(page(False, 0.1, 0.2)), ask(page(True, 0.1)), ask(page(False)), ask(page(False, -1))], [0.3, None, None, None])

    def test_cancel_frees_no_money(self):
        fal = PretendFal(stuck=True, billed_later=True)
        studio, ticks = Studio(self.root, pretend=True, fal=fal), iter(range(0, 10**9, 500))
        with mock.patch.object(provider.time, "monotonic", lambda: next(ticks)):
            with self.assertRaises(JobFailed): studio.run(self.job())
            fal.stuck = False
            with self.assertRaisesRegex(JobFailed, "running already"): studio.cancel(self.job())
            fal.stuck = True
            _, about = studio.cancel(self.job())
        self.assertEqual((about["outcome"], about["cost"]["state"], studio.spent("u01"), studio.tries("u01", "basic_1", 0)), ("cancelled", "held", 0.336, 1))

    def test_what_a_model_does_not_take_is_refused_first(self):
        for change, words in (({"seconds": 2}, "makes clips of 3"), ({"motion": "a step and a swing, " * 200}, "takes 2500"), ({"model": FLUX}, "makes a still"),
                              ({"model": "fal-ai/veo3.1/first-last-frame-to-video", "seconds": 4}, "only for actions that loop"), ({"model": "minimax/h3/image-to-video", "seconds": 5}, "no known price")):
            self.refused(words, self.studio().plan, self.job(**change))
        for model, row in models.MODELS.items():  # every model we list can really be asked
            if row["kind"] == "still": continue
            size = next(iter(row["usd_per_second"])).replace("*", "720p")
            job = self.job(model=model, action="idle", seconds=row["seconds"][0], resolution=size)
            self.studio().plan(job)
            fields = models.body(job, "clip", "words", ["an-address"], [self.root / STILL], True)
            self.assertEqual((fields[row["first"]], fields[row["last"]]), ("an-address", "an-address"))


PICTURE = {"kind": "still", "unit": "u01", "name": "key_1", "prompt": "A short fighter in a patched red coat, whole body, on flat green.", "references": [],
           "model": FLUX, "resolution": "1K", "shape": "3:4", "level": 0}


class Kept(PretendFal):
    """Remembers on the disk, as the real one would, when our side dies."""

    def __init__(self, path):
        super().__init__(billed_later=True)
        self.path = path
        if path.is_file(): self.uploads, self.jobs, self.sent = pickle.loads(path.read_bytes())

    def api(self, *a, **k):
        self.step()
        answer = super().api(*a, **k)
        self.path.write_bytes(pickle.dumps((self.uploads, self.jobs, self.sent)))
        self.step()
        return answer

    def download(self, *a, **k):
        self.step()
        return super().download(*a, **k)

    def step(self): pass


def die_everywhere(root):
    """Runs the same job again and again, each time killed one step later, until one comes to its end. Prints how many."""
    at = 0
    while True:
        at += 1
        home = root / f"run-{at}"
        home.mkdir()
        child = os.fork()
        if not child:
            code = 1
            try:
                left = [at]

                def step():
                    left[0] -= 1
                    if not left[0]: os._exit(9)

                def around(real):
                    def work(*a, **k):
                        step()
                        done = real(*a, **k)
                        step()
                        return done
                    return work
                fal = Kept(home / "fal.pickle")
                fal.step = step
                with mock.patch.object(os, "fsync", around(os.fsync)), mock.patch.object(os, "replace", around(os.replace)): Studio(home, pretend=True, fal=fal).run(PICTURE)
                code = 0
            finally: os._exit(code)
        ended = os.waitstatus_to_exitcode(os.waitpid(child, 0)[1])
        if ended == 0: print(at); return
        if ended != 9: sys.exit(f"step {at} ended with {ended}")


class Crash(Case):
    """The process is really killed, once at every step, and what is left on the disk is looked at."""

    def test_art_ledger_survives_crash(self):
        # In a process of its own with one thread, because a fork of a process with many can hang. The warning would end it.
        ran = subprocess.run([sys.executable, "-W", "error::DeprecationWarning", "-m", "tests.test_client", str(self.root)], cwd=JOBS, capture_output=True, text=True, timeout=120,
                             env={**os.environ, "OPENBLAS_NUM_THREADS": "1"})
        self.assertEqual(ran.returncode, 0, ran.stderr)
        steps, seen = int(ran.stdout), set()
        for at in range(1, steps + 1):
            home = self.root / f"run-{at}"
            fal = Kept(home / "fal.pickle")
            studio = Studio(home, pretend=True, fal=fal)
            taken = len(fal.jobs)
            with self.subTest(step=at):
                if taken: self.assertEqual((studio.spent("u01"), studio.tries("u01", "key_1", 0, "still")), (0.03, 1))
                if any(line["status"] == "reserved" for line in studio.ledger("u01").entries().values()):
                    self.refused("run.sh resume", studio.run, PICTURE)
                    try: seen.add(studio.resume(PICTURE)[1]["outcome"])
                    except Refused as e: self.assertIn("closed as unknown", str(e)); seen.add("no record")
                    self.assertEqual((studio.spent("u01"), studio.tries("u01", "key_1", 0, "still")), (0.03, 1))
                else: studio.settle()  # makes the record follow
                self.assertEqual(len(fal.jobs), taken)  # looking after it never pays again
                for about in studio.records("u01", "still").values():
                    self.assertEqual(about["ledger_status"], studio.ledger("u01").entries()[about["reservation"]]["status"])
                    if about["ledger_status"] == "done": self.assertEqual(about["file"]["name"], "generated.png")
        self.assertGreater(steps, 25)
        self.assertEqual(seen, {"no record", "closed", "done"})

    def test_a_ledger_cut_at_any_byte_frees_no_money(self):
        studio = self.studio(billed_later=True)
        studio.run(self.job())
        ledger = studio.ledger("u01")
        whole = ledger.path.read_bytes()
        first = whole.index(b"\n")
        for cut in range(len(whole) + 1):
            ledger.path.write_bytes(whole[:cut])
            left = ledger.entries()
            self.assertEqual(len(left), 1 if cut >= first else 0)
            for line in left.values(): self.assertIn(line["status"], ("reserved", "done"))
            new = ledger.reserve({"jobDir": "clips/skill/level-0-1", "reservedUsd": 1})
            self.assertEqual({**left, new: ledger.entries()[new]}, ledger.entries())
            self.assertTrue(ledger.path.read_bytes().startswith(whole[:cut]))  # only ever added to

    def test_a_ledger_that_was_damaged_stops_everything(self):
        studio = self.studio()
        studio.run(self.job())
        path = studio.ledger("u01").path
        whole = path.read_text()
        for bad in (whole[5:], whole.replace('"commit"', '"comit"', 1), "[]\n" + whole, whole.split("\n", 1)[1]):
            path.write_text(bad)
            self.refused("cannot be read|makes no sense", studio.run, self.job(action="skill"))
        path.write_text(whole + whole)  # two branches joined with the same lines
        self.assertEqual(studio.spent("u01"), 0.3)

    def test_what_was_taken_is_never_free_again(self):
        ledger = Ledger(self.root / "x")
        number = ledger.reserve({"jobDir": "clips/a/level-0-1", "reservedUsd": 1})
        ledger.note(number, requestId="r1")
        ledger.commit(number, "unknown")
        for end in ("failed", "not_sent"): self.refused("not free any more", ledger.commit, number, end)
        self.refused("not opened again", ledger.note, number, requestId="r2")
        self.refused("no reservation", ledger.commit, "another", "done")
        self.refused("ends as one of", ledger.commit, number, "reserved")
        for usd in (float("nan"), -1, None, "1"): self.refused("must be a number", ledger.reserve, {"jobDir": "clips/a/level-0-2", "reservedUsd": usd})
        self.refused("must be a number", ledger.commit, number, "done", float("nan"))
        with open(ledger.path, "a") as f: f.write(json.dumps({"event": "commit", "id": number, "status": "failed"}) + "\n")
        self.assertEqual(ledger.entries()[number]["status"], "unknown")
        self.assertEqual(len({ledger.reserve({"jobDir": "clips/a/level-0-2", "reservedUsd": 1}) for _ in range(20)}), 20)


class Stills(Case):
    def test_art_still_job(self):
        self.assertEqual(load(JOBS / "examples" / "u01-key_1.json")["kind"], "still")
        self.assertEqual(set(self.picture()), set(STILL_FIELDS))
        self.still("u02", pretend=False)
        fal = PretendFal(bill=0.03)
        os.environ["FAL_KEY"] = KEY
        studio = Studio(self.root, fal=on_the_web(fal), get=self.pages(FLUX))
        out, about = studio.run(self.picture())  # from words
        self.assertEqual((about["kind"], about["file"]["name"], about["cost"]["usd"], about["cost"]["state"], about["terms"]["model_licence"]), ("still", "generated.png", 0.03, "billed", "commercial"))
        self.assertEqual({k: fal.sent[0][k] for k in ("model", "resolution", "aspect_ratio", "output_format")}, {"model": FLUX, "resolution": "1k", "aspect_ratio": "3:4", "output_format": "png"})

        first = (out / "generated.png").relative_to(self.root).as_posix()
        studio.get = self.pages(SEED_EDIT)
        refs = [first, STILL.replace("u01", "u02")]
        out, about = studio.run(self.picture(name="stance", model=SEED_EDIT, references=refs, resolution="2K", shape="auto"))  # from pictures
        self.assertEqual((about["cost"]["estimate_usd"], len(fal.sent[1]["image_urls"]), fal.sent[1]["image_size"]), (0.0765, 2, "auto_2K"))
        self.assertEqual(about["references"], [{"path": p, "sha256": guard.sha256(self.root / p)} for p in refs])

        clip = self.job(still=(out / "generated.png").relative_to(self.root).as_posix())  # and on to a clip
        studio.get = test_jobs.Paid.pages(self)
        self.refused("not approved yet", studio.run, clip)
        record.review(out / "asset.json", "approved", "founder", "strong outline")
        self.assertEqual(studio.run(clip)[1]["outcome"], "done")
        self.refused("already has an approved still", studio.run, self.picture(name="stance", model=SEED_EDIT, references=refs, shape="auto"))

    def pages(self, model):
        price = json.dumps(json.dumps({"modelUrl": f"https://fal.run/{model}", "pricingInfoOverride": SETTINGS["prices"]["texts"][model]}, separators=(",", ":"), ensure_ascii=False), ensure_ascii=False).encode()
        listed = json.dumps({"models": [{"endpoint_id": model, "metadata": {"license_type": "commercial", "status": "active"}}]}).encode()
        rest = test_jobs.Paid.pages(self)
        return lambda url: price if url.endswith(f"/models/{model}") else listed if "endpoint_id=" in url else rest(url)

    def test_the_same_rules_as_for_a_clip(self):
        fal = PretendFal(billed_later=True)
        studio = Studio(self.root, pretend=True, fal=fal)
        self.refused("law 7", studio.run, self.picture(prompt="a knight of Grand " + "Summoners"))
        self.refused("not in art-src", studio.run, self.picture(model=FLUX_EDIT, references=["drawn.png"]))
        draw_still(self.root / "art-src/loose/found.png")
        self.refused("has no asset.json", studio.run, self.picture(model=FLUX_EDIT, references=["art-src/loose/found.png"]))
        self.refused("takes no references", studio.run, self.picture(references=[STILL]))
        self.refused("needs at least one reference", studio.run, self.picture(model=FLUX_EDIT))
        self.refused("10 references at most", studio.run, self.picture(model=FLUX_EDIT, references=[STILL] * 11))
        self.refused("makes these shapes", studio.run, self.picture(shape="7:1"))
        self.refused("no known price", studio.run, self.picture(resolution="8K"))
        self.refused("makes a clip", studio.run, self.picture(model=MODEL))
        self.refused("pretend picture", Studio(self.root).check, self.picture(model=FLUX_EDIT, references=[STILL]))
        with mock.patch.dict("artjobs.job.LIMITS", {"usd_per_unit": 0.05}):
            studio.run(self.picture())
            self.refused("budget: u01 used 0.03 of 0.05", studio.run, self.picture())
        self.assertEqual(studio.spent("u01"), 0.03)
        for _ in range(2): studio.run(self.picture())
        self.refused("Simplify the picture", studio.run, self.picture())
        self.refused("same text as before", studio.run, self.picture(level=1))
        self.assertEqual((len(fal.sent), studio.spent("u01")), (3, 0.09))
        studio.run(self.picture(name="key_2"))

    def test_a_still_put_there_by_hand_keeps_its_name(self):
        studio = Studio(self.root)
        self.refused("put there with run.sh still", studio.check, self.picture(name="battle"))

    def test_the_file_is_strict_and_the_command_line_works(self):
        path = self.root / "job.json"
        for change, words in (({"kind": "clip"}, 'kind is "still"'), ({"name": "../x"}, "name is a plain id"), ({"references": [3]}, "wrong or empty: references"), ({"motion": "x"}, "unknown fields: motion")):
            path.write_text(json.dumps(self.picture(**change)))
            self.refused(words, load, path)
        path.write_text(json.dumps(self.picture()))
        said = io.StringIO()
        with redirect_stdout(said):
            for words in (["check", str(path), "--pretend"], ["run", str(path), "--pretend"], ["status", "--pretend"]): self.assertEqual(cli.outermost(["--root", str(self.root), *words]), 0)
        self.assertIn("0 clips sent, 0 approved, 1 stills", said.getvalue())


class Sameness(Case):
    def test_art_refuses_sameness_words(self):
        studio = self.studio()
        for text, words in (("An epic swing.", '"epic" makes every picture look alike'), ("HIGHLY-detailed armor", "highly detailed"), ("a Master piece", "master piece"), ("trending on a site", "trending"),
                            ("a coat like Greg Rutkowski paints", "name of an artist"), ("soft light, Ghibli look", "name of an artist"), ("lines like Zdzis\u0142aw Beksi\u0144ski", "name of an artist"),
                            ("art by Somebody Unknown", "look of somebody else"), ("in the style of Jane Doe", "look of somebody else")):
            self.refused(words, studio.run, self.job(motion=text))
            self.refused(words, studio.run, self.picture(prompt=text))
        self.assertEqual(studio.fal.sent, [])
        for text in ("Moss Oda lifts the lantern", "a detailed clasp at the belt, calm cloth", "worn by Kaeda", "a brass hinge, drawn back by the left hand", *SETTINGS["prompt"]["always"]):
            guard.check_sameness(text, "test")


if __name__ == "__main__": die_everywhere(Path(sys.argv[1]))
