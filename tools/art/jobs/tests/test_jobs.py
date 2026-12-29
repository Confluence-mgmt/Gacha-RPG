"""Every test runs the real code against the pretend provider. A connection to anywhere fails the test."""
import hashlib
import json
import os
import io
import re
import shutil
import socket
import tempfile
import threading
import unittest
from contextlib import redirect_stderr, redirect_stdout
from datetime import date, timedelta
from http.client import IncompleteRead
from pathlib import Path
from unittest import mock
from urllib.error import HTTPError

import cv2
from PIL import Image, PngImagePlugin

from artjobs import JOBS, SETTINGS, Refused, __main__ as cli, gate, guard, models, provider, record, sheets, stills, terms
from artjobs.job import FIELDS, KINDS, LIMITS, JobFailed, Studio, code_sha256, load
from artjobs.pretend import PretendFal, draw_still

MODEL = "fal-ai/kling-video/v3/pro/image-to-video"
STILL = "art-src/units/u01/still/battle/battle.png"


class Case(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name).resolve()
        for patch in (mock.patch.object(socket.socket, "connect", side_effect=AssertionError("a test tried to reach the network")),
                      mock.patch.dict(os.environ, {"XDG_CONFIG_HOME": str(self.root / "config")}),
                      mock.patch.dict(LIMITS, {"trial_open": False}),  # These tests are about the time after the trial. That time: test_poses.py.
                      # And about how other kinds are bought once a ruling opens them. That none is open, and that only main's tool buys: test_north_star.py.
                      mock.patch.dict(gate.NORTH, {"own_way": [k for k in KINDS if k != "paint"]}), mock.patch.object(Studio, "main", lambda self: "main"),
                      mock.patch.object(sheets, "check", lambda studio, job: None),  # The door for stills has its own tests: test_sheets.py.
                      mock.patch.object(provider.time, "sleep", lambda _: None)):
            patch.start()
            self.addCleanup(patch.stop)
        os.environ.pop("FAL_KEY", None)
        os.environ.pop("FAL_BILLING_KEY", None)
        os.environ.pop("PIXELLAB_KEY", None)
        self.still()

    def still(self, unit="u01", approve=True, **more):
        drawn = self.root / "drawn.png"
        draw_still(drawn, 320)
        path = stills.add(self.root, unit, "battle", drawn, "drawn by code", "none", "a figure on flat green", "our own drawing", "2026-12-25", **{"usd": 0, "pretend": True, **more})
        if approve: record.review(path.parent / "asset.json", "approved", "founder", "good outline")
        return path

    def job(self, **more):
        return {"unit": "u01", "action": "basic_1", "still": STILL, "motion": "One quick swing from high to low.", "seconds": 3, "model": MODEL,
                "resolution": "720p", "level": 0, **more}

    def studio(self, **fal):
        return Studio(self.root, pretend=True, fal=PretendFal(**fal))

    def refused(self, words, work, *args, **more):
        with self.assertRaisesRegex(Refused, words): work(*args, **more)


class Runs(Case):
    def test_art_job_runs_offline(self):
        job = load(JOBS / "examples" / "u01-basic_1.json")
        fal = PretendFal()
        out, about = Studio(self.root, pretend=True, fal=fal).run(job)
        video = cv2.VideoCapture(str(out / about["file"]["name"]))
        self.assertEqual((int(video.get(cv2.CAP_PROP_FRAME_COUNT)), int(video.get(cv2.CAP_PROP_FRAME_WIDTH))), (72, 320))
        video.release()
        self.assertEqual(len(fal.sent), 1)
        for line in SETTINGS["prompt"]["always"]: self.assertIn(line, fal.sent[0]["prompt"])
        self.assertNotIn("end_image_url", fal.sent[0])

    def test_loops_end_where_they_start(self):
        fal = PretendFal()
        Studio(self.root, pretend=True, fal=fal).run(self.job(action="idle"))
        self.assertIn("end_image_url", fal.sent[0])

    def test_pretend_run_never_touches_a_real_key(self):
        os.environ["FAL_KEY"] = "real-looking-key:0123456789"
        self.studio().run(self.job())  # PretendFal stops at any other key than its own
        self.assertEqual(os.environ["FAL_KEY"], "real-looking-key:0123456789")

    def test_check_sends_and_writes_nothing(self):
        before = sorted(self.root.rglob("*"))
        fal = PretendFal()
        plan = Studio(self.root, pretend=True, fal=fal).plan(self.job())
        self.assertAlmostEqual(plan["usd"], 3 * 0.112)
        self.assertEqual((fal.sent, sorted(self.root.rglob("*"))), ([], before))

    def test_job_file_is_strict(self):
        path = self.root / "job.json"
        for change, words in (({"unit": "../u01"}, "plain id"), ({"action": "dance"}, "action is one of"), ({"seconds": "3"}, "wrong or empty: seconds"),
                              ({"level": 2}, "level is 0"), ({"retries": 9}, "unknown fields: retries"), ({"motion": ""}, "empty: motion")):
            path.write_text(json.dumps(self.job(**change)))
            self.refused(words, load, path)
        self.assertEqual(set(self.job()), set(FIELDS))

    def test_a_late_clip_is_fetched_without_paying_again(self):
        fal = PretendFal(stuck=True)
        studio = Studio(self.root, pretend=True, fal=fal)
        ticks = iter(range(0, 10**9, 500))
        with mock.patch.object(provider.time, "monotonic", lambda: next(ticks)), self.assertRaisesRegex(JobFailed, "pending_timeout"):
            studio.run(self.job())
        self.refused("First: run.sh resume", studio.run, self.job())
        self.assertAlmostEqual(studio.spent("u01"), 0.336)
        fal.stuck = False
        out, about = studio.resume(self.job())
        self.assertEqual((about["outcome"], len(fal.sent), studio.tries("u01", "basic_1", 0)), ("done", 1, 1))
        self.assertTrue((out / "generated.mp4").is_file())

    def test_a_cut_off_request_counts_as_paid(self):
        class PowerCut(PretendFal):
            def api(self, method, url, *a, **k):
                if method == "POST" and "queue.fal.run" in url: raise KeyboardInterrupt
                return super().api(method, url, *a, **k)
        studio = Studio(self.root, pretend=True, fal=PowerCut())
        with self.assertRaises(KeyboardInterrupt): studio.run(self.job())
        self.assertEqual((studio.tries("u01", "basic_1", 0), studio.spent("u01")), (1, 0.336))

        # Worse: the process died before the ledger was closed.
        ledger = studio.ledger("u01")
        ledger.reserve({"jobDir": "clips/basic_1/level-0-9", "fingerprint": "0" * 64, "provider": "fal", "model": MODEL, "kind": "video", "route": "rest", "reservedUsd": 0.336})
        self.refused("First: run.sh resume", studio.run, self.job())
        self.refused("closed as unknown", studio.resume, self.job())
        self.assertAlmostEqual(studio.spent("u01"), 0.672)
        self.assertEqual(studio.tries("u01", "basic_1", 0), 2)


class Records(Case):
    def test_asset_record_written(self):
        out, about = self.studio(bill=0.29).run(self.job())
        self.assertEqual(json.loads((out / "asset.json").read_text()), about)
        self.assertEqual(about["tool"], {"name": "tools/art/jobs, our own", "code_sha256": code_sha256()})
        self.assertEqual(about["model"], MODEL)
        self.assertIn("One quick swing", about["prompt"])
        self.assertRegex(about["date"], r"^\d{4}-\d\d-\d\dT")
        self.assertTrue(about["terms"]["read_on"])
        self.assertEqual((about["cost"]["usd"], about["cost"]["state"], about["cost"]["estimate_usd"]), (0.29, "billed", 0.336))
        self.assertEqual(about["file"]["sha256"], hashlib.sha256((out / "generated.mp4").read_bytes()).hexdigest())
        self.assertEqual(about["references"], [{"path": STILL, "sha256": guard.sha256(self.root / STILL)}])
        self.assertTrue(about["pretend"])

    def test_a_bill_that_comes_later_is_not_called_true(self):
        fal = PretendFal(bill=0.5, billed_later=True)
        studio = Studio(self.root, pretend=True, fal=fal)
        out, about = studio.run(self.job())
        self.assertEqual((about["cost"]["state"], about["cost"]["usd"], studio.settle()), ("list_price", 0.336, 1))
        fal.billed_later = False
        self.assertEqual(studio.settle(), 0)
        self.assertEqual((record.read(out / "asset.json")["cost"]["usd"], studio.spent("u01")), (0.5, 0.5))

    def test_a_failed_try_has_its_record_too(self):
        studio = self.studio(fail="moderation")
        with self.assertRaises(JobFailed): studio.run(self.job())
        (about,) = studio.records("u01", "clips").values()
        self.assertEqual((about["outcome"], about["file"], about["cost"]["usd"]), ("failed", None, 0.0))

    def test_no_folder_name_of_this_machine_is_kept(self):
        out, _ = self.studio().run(self.job())
        for path in self.root.rglob("*.json*"): self.assertNotIn(str(self.root), path.read_text(), path)

    def test_an_edit_is_written_down_and_ends_the_approval(self):
        paper = self.root / Path(STILL).parent / "asset.json"
        draw_still(self.root / STILL, 330)
        self.refused("changed or swapped", self.studio().run, self.job())
        self.assertEqual(record.change(paper, "smaller hand", "founder")["changes"][0]["what"], "smaller hand")
        self.refused("not approved yet", self.studio().run, self.job())
        record.review(paper, "approved", "founder", "hand is right now")
        self.studio().run(self.job())


class Money(Case):
    def test_art_budget_stops(self):
        fal = PretendFal(bill=0.3)
        studio = Studio(self.root, pretend=True, fal=fal)
        with mock.patch.dict("artjobs.job.LIMITS", {"usd_per_unit": 0.7}):
            studio.run(self.job())
            studio.run(self.job(action="skill"))
            self.refused("budget: u01 used 0.60 of 0.70", studio.run, self.job(action="arts"))
            self.assertEqual(len(fal.sent), 2)
            self.still("u02")
            studio.run(self.job(unit="u02", still=STILL.replace("u01", "u02")))  # another unit has its own

    def test_all_units_together_have_a_limit(self):
        studio = self.studio(bill=0.3)
        self.still("u02")
        with mock.patch.dict("artjobs.job.LIMITS", {"usd_total": 0.6}):
            studio.run(self.job())
            self.refused("budget: all units together", studio.run, self.job(unit="u02", still=STILL.replace("u01", "u02")))

    def test_what_is_on_its_way_and_stills_count(self):
        studio = self.studio()
        studio.ledger("u01").reserve({"jobDir": "clips/skill/level-0-1", "fingerprint": "0" * 64, "provider": "fal", "model": MODEL, "kind": "video", "route": "rest", "reservedUsd": 19.5})
        self.assertEqual(studio.spent("u01"), 19.5)
        with mock.patch.dict("artjobs.job.LIMITS", {"usd_per_unit": 20}):  # Below the purse, so that it is the limit of the unit that stops.
            studio.run(self.job())
            self.refused("budget: u01", studio.run, self.job())
        self.still("u02", usd=1.5)
        self.assertEqual(Studio(self.root).spent("u02"), 1.5)

    def test_a_lost_ledger_frees_no_money_and_no_try(self):
        studio = self.studio(bill=0.3)
        studio.run(self.job())
        studio.ledger("u01").path.unlink()
        self.assertEqual((studio.spent("u01"), studio.tries("u01", "basic_1", 0)), (0.3, 1))

    def test_no_price_means_no(self):
        with mock.patch.object(models, "estimate", return_value={"usd": None, "basis": "none"}):
            self.refused("no known price", self.studio().run, self.job())


class Tries(Case):
    def test_art_three_tries(self):
        fal = PretendFal()
        studio = Studio(self.root, pretend=True, fal=fal)
        for n in (1, 2, 3): self.assertEqual(studio.run(self.job())[1]["try"], n)
        self.refused("[Ss]implify the action", studio.run, self.job(motion="Other words do not help."))
        self.assertEqual(len(fal.sent), 3)
        self.refused("same text as before", studio.run, self.job(level=1))
        for _ in range(3): studio.run(self.job(level=1, motion="A small swing."))
        self.refused("fallback in 15.7", studio.run, self.job(level=1, motion="A smaller swing."))
        studio.run(self.job(action="skill"))

    def test_a_wrong_key_is_not_a_try_but_a_refused_picture_is(self):
        studio = self.studio(fail="auth")
        with self.assertRaises(JobFailed): studio.run(self.job())
        self.assertEqual(studio.tries("u01", "basic_1", 0), 0)
        studio.fal.fail = "moderation"
        with self.assertRaises(JobFailed): studio.run(self.job())
        self.assertEqual(studio.tries("u01", "basic_1", 0), 1)

    def test_an_approved_clip_is_not_made_again(self):
        studio = self.studio()
        out, _ = studio.run(self.job())
        record.review(out / "asset.json", "approved", "reviewer", "strong pose")
        self.refused("already has an approved clip", studio.run, self.job())


class Law7(Case):
    # The words of the banned list of the spec. In pieces, so that the later test for banned words has nothing to find here.
    GAME = "Grand " + "Summoners"

    def test_art_refuses_gs_reference(self):
        studio = self.studio()
        for motion in (f"a knight like in {self.GAME}", self.GAME.replace(" ", "").lower() + "style", "GRAND-" + "SUMMONERS look", "in the style of G" + "S",
                       "gr\u00e1nd summ\u00f6ners", "gra\u200bnd summoners", "Battle " + "Ether rises", "looks like Rag" + "sherum", "\u0421estina swings"):
            self.refused("law 7|another alphabet", studio.run, self.job(motion=motion))
        self.assertEqual(studio.fal.sent, [])

        folder = self.root / Path(STILL).parent
        self.refused("not in art-src", studio.run, self.job(still="drawn.png"))
        self.refused("not in art-src", studio.run, self.job(still="art-src/../drawn.png"))
        stray = self.root / "art-src/loose/found.png"
        draw_still(stray)
        self.refused("has no asset.json", studio.run, self.job(still="art-src/loose/found.png"))
        (folder / "other.png").write_bytes(stray.read_bytes())
        self.refused("not the file its record describes", studio.run, self.job(still=STILL.replace("battle.png", "other.png")))
        self.assertEqual(studio.fal.sent, [])

    def test_the_papers_of_a_still_are_read(self):
        paper = self.root / Path(STILL).parent / "asset.json"
        good = json.loads(paper.read_text())
        for change, words in (({"prompt": f"copy of {self.GAME}"}, "law 7"), ({"terms": None}, "does not say: terms"), ({"tool": ""}, "does not say: tool"),
                              ({"references": [{"path": "drawn.png", "sha256": "0"}]}, "not in art-src"), ({"references": [{"path": STILL, "sha256": good["file"]["sha256"]}]}, "made from itself"),
                              ({"references": ["a picture"]}, "without path")):
            paper.write_text(json.dumps({**good, **change}))
            self.refused(words, self.studio().run, self.job())

    def test_text_hidden_in_a_picture_is_read(self):
        path, note = self.root / "found.png", PngImagePlugin.PngInfo()
        note.add_text("Title", f"screenshot of {self.GAME}")
        Image.new("RGB", (64, 64)).save(path, pnginfo=note)
        with self.assertRaisesRegex(Refused, "law 7"):
            stills.add(self.root, "u03", "battle", path, "a tool", "a model", "a figure", "a page", "2026-12-25", 0)
        self.assertFalse((self.root / "art-src/units/u03").exists())

    def test_our_own_names_and_plain_words_pass(self):
        for text in ("Kaeda Voss", "Lumi Hart", "Dorrin Ashe", "a brave fire knight lifts a holy sword", "the king's guard", "skill, arena, raid, luck, limit break, evolve and energy",
                     *SETTINGS["prompt"]["always"]):
            guard.check_text(text, "test")


class Paid(Case):
    """The paid way, up to the door. Nothing here can send: the network is blocked."""
    def pages(self, **more):
        want = SETTINGS["terms"]
        pages = {"day": want["provider_page_read"], "sentence": want["licence_sentence"], "licence": "commercial", "status": "active", **more}
        model = {"models": [{"endpoint_id": MODEL, "metadata": {"license_type": pages["licence"], "status": pages["status"]}}]}
        price = SETTINGS["prices"]["texts"][MODEL] if pages.get("price") is None else pages["price"]
        page = json.dumps(json.dumps({"modelUrl": f"https://fal.run/{MODEL}", "pricingInfoOverride": price}, separators=(",", ":"))).encode()
        return lambda url: page if "/models/fal-ai" in url else json.dumps(model).encode() if "endpoint_id=" in url else f"<p>Last Updated: {pages['day']}</p>".encode() if "terms" in url else pages["sentence"].encode()

    def test_terms_are_read_on_the_day_and_a_copy_is_kept(self):
        paper = terms.read(self.root, MODEL, self.pages())
        for copy in paper["copies"].values():
            self.assertEqual(guard.sha256(self.root / copy["copy"]), copy["sha256"])
        self.refused("Take another model", terms.read, self.root, MODEL, self.pages(licence="research"))
        self.refused("deprecated", terms.read, self.root, MODEL, self.pages(status="deprecated"))
        self.refused("terms of the provider are of January 1, 2027", terms.read, self.root, MODEL, self.pages(day="January 1, 2027"))
        self.refused("no longer on", terms.read, self.root, MODEL, self.pages(sentence="Ask first."))

    def test_paid_run_needs_a_real_still_and_a_key(self):
        studio = Studio(self.root, get=self.pages())
        self.refused("pretend picture", studio.run, self.job())
        self.still("u02", pretend=False)
        self.refused("FAL_KEY is not set", studio.run, self.job(unit="u02", still=STILL.replace("u01", "u02")))

    def test_paid_run_records_the_terms(self):
        self.still("u02", pretend=False)
        fal = PretendFal()
        with mock.patch.dict(os.environ, {"FAL_KEY": "pretend-key-that-opens-nothing"}):
            out, about = Studio(self.root, fal=fal, get=self.pages()).run(self.job(unit="u02", still=STILL.replace("u01", "u02")))
        self.assertEqual((about["pretend"], about["terms"]["model_licence"]), (False, "commercial"))
        self.assertEqual(out.relative_to(self.root).as_posix(), "art-src/units/u02/clips/basic_1/level-0-1")


class Round1(Case):
    """Faults the first review found."""

    def paid(self, fal, get=None):
        """The paid way with a pretend service, so the real rules for keys and prices are in force."""
        if not (self.root / "art-src/units/u02").exists(): self.still("u02", pretend=False)
        os.environ.setdefault("FAL_KEY", "pretend-key-that-opens-nothing")
        return Studio(self.root, fal=fal, get=get or Paid.pages(self)), self.job(unit="u02", still=STILL.replace("u01", "u02"))

    def test_a_failure_after_the_number_is_paid_and_a_try(self):
        fal = PretendFal(late=422, billed_later=True)
        studio = Studio(self.root, pretend=True, fal=fal)
        for n in (1, 2, 3):
            with self.assertRaises(JobFailed): studio.run(self.job())
            self.assertEqual(studio.tries("u01", "basic_1", 0), n)
            self.assertAlmostEqual(studio.spent("u01"), 0.336 * n)
        self.refused("Simplify the action", studio.run, self.job())
        self.assertEqual(len(fal.sent), 3)
        for about in studio.records("u01", "clips").values(): self.assertEqual((about["cost"]["state"], about["cost"]["usd"]), ("held", 0.336))
        fal.billed_later, fal.bill = False, 0
        self.assertEqual((studio.settle(), studio.spent("u01"), studio.tries("u01", "basic_1", 0)), (0, 0, 3))

    def test_no_key_gets_out(self):
        key, bill = "abcdefgh-1234:SECRETsecret99", "billing-key:TOPsecret77"
        paid_still = self.paid(PretendFal())[1]
        path = self.root / "job.json"
        path.write_text(json.dumps(paid_still))

        class Quotes(PretendFal):  # what Python's own http code does with a header it does not like
            def api(self, method, url, key, *a, **k): raise ValueError(f"Invalid header value b'Key {key}'")
        for one, two, words in ((key[:14] + "\n" + key[14:], bill, "FAL_KEY holds"), (key, bill[:12] + "\r\n" + bill[12:], "FAL_BILLING_KEY holds"), (key + "\n", bill + "\n", "broke off")):
            os.environ["FAL_KEY"], os.environ["FAL_BILLING_KEY"] = one, two
            said = io.StringIO()
            with redirect_stderr(said), redirect_stdout(said), mock.patch.object(provider, "Transport", Quotes), mock.patch.object(cli, "PROJECT", self.root), \
                    mock.patch.object(cli, "Studio", lambda root, pretend: Studio(root, pretend=pretend, get=Paid.pages(self))):
                self.assertNotEqual(cli.outermost(["--root", str(self.root), "run", str(path), "--send"]), 0)
                cli.outermost(["--root", str(self.root), "settle"])
            self.assertIn(words, said.getvalue())
            files = "".join(p.read_text() for p in self.root.rglob("*.json*"))
            for part in ("SECRETsecret99", "TOPsecret77", "abcdefgh"): self.assertNotIn(part, said.getvalue() + files)

    def test_an_unknown_error_is_cleaned_at_the_last_door(self):
        os.environ["FAL_BILLING_KEY"] = "first-half\nTOPsecret77"
        said = io.StringIO()
        with redirect_stderr(said), mock.patch.object(cli, "main", side_effect=RuntimeError("bad " + repr(os.environ["FAL_BILLING_KEY"]) + os.environ["FAL_BILLING_KEY"])):
            self.assertEqual(cli.outermost([]), 3)
        self.assertIn("RuntimeError", said.getvalue())
        self.assertNotIn("TOPsecret77", said.getvalue())
        self.assertNotIn("first-half", said.getvalue())

    def test_a_key_with_a_line_end_still_bills(self):
        os.environ["FAL_BILLING_KEY"] = "pretend-key-that-opens-nothing\n"
        studio, job = self.paid(PretendFal(bill=0.31))
        self.assertEqual(studio.run(job)[1]["cost"]["state"], "billed")

    def test_a_lost_clip_can_be_closed(self):
        fal = PretendFal(late=404, billed_later=True)
        studio = Studio(self.root, pretend=True, fal=fal)
        for _ in range(2):
            with self.assertRaises(JobFailed): (studio.run if not fal.sent else studio.resume)(self.job())
            self.refused("run.sh close", studio.run, self.job())
        path = self.root / "job.json"
        path.write_text(json.dumps(self.job()))
        with redirect_stdout(io.StringIO()), mock.patch.object(cli, "Studio", lambda *a, **k: studio):
            self.assertEqual(cli.outermost(["close", str(path), "--pretend", "--why", "404 for an hour"]), 0)
        (about,) = studio.records("u01", "clips").values()
        self.assertEqual((about["outcome"], about["ledger_status"], about["cost"]["state"], about["closed_because"]), ("closed", "unknown", "held", "404 for an hour"))
        self.assertEqual((studio.tries("u01", "basic_1", 0), studio.spent("u01"), len(fal.sent)), (1, 0.336, 1))
        fal.late = None
        self.assertEqual(studio.run(self.job())[1]["try"], 2)

    def test_a_clip_still_being_made_is_not_closed(self):
        fal = PretendFal(stuck=True)
        studio = Studio(self.root, pretend=True, fal=fal)
        ticks = iter(range(0, 10**9, 500))
        with mock.patch.object(provider.time, "monotonic", lambda: next(ticks)):
            with self.assertRaises(JobFailed): studio.run(self.job())
            self.refused("not closed", studio.close, self.job(), "I am tired of waiting")
            fal.stuck = False
        self.assertEqual(studio.close(self.job(), "last look")[1]["outcome"], "done")

    def test_a_still_of_another_unit_or_kind_is_refused(self):
        self.still("u02")
        self.refused("shows u02, the job is for u01", self.studio().run, self.job(still=STILL.replace("u01", "u02")))
        paper = self.root / Path(STILL).parent / "asset.json"
        paper.write_text(json.dumps({**json.loads(paper.read_text()), "kind": "clip"}))
        self.refused("not as a still", self.studio().run, self.job())

    def test_settle_keeps_an_approval_given_meanwhile(self):
        fal = PretendFal(billed_later=True)
        studio = Studio(self.root, pretend=True, fal=fal)
        out, _ = studio.run(self.job())
        fal.billed_later, ask = False, fal.api

        def slow(*a, **k):
            record.review(out / "asset.json", "approved", "founder", "while the bill was asked for")
            return ask(*a, **k)
        fal.api = slow
        self.assertEqual(studio.settle(), 0)
        about = record.read(out / "asset.json")
        self.assertEqual((record.approved(about), about["cost"]["state"]), (True, "billed"))

    def test_the_price_is_compared_before_sending(self):
        fal = PretendFal()
        studio, job = self.paid(fal, Paid.pages(self, price="Now $9 a second"))
        self.refused("may have changed", studio.run, job)

        def gone(url):
            if "/models/fal-ai" in url: raise OSError("no answer")
            return Paid.pages(self)(url)
        studio, job = self.paid(fal, gone)
        old = {**SETTINGS["prices"], "read_on": (date.today() - timedelta(days=40)).isoformat()}
        with mock.patch.dict(SETTINGS, prices=old): self.refused("cannot be checked", studio.run, job)
        self.refused("never compared", terms.check_price, "some/other/model", gone)
        self.assertEqual(fal.sent, [])
        fresh = {**old, "read_on": (date.today() - timedelta(days=10)).isoformat()}
        with mock.patch.dict(SETTINGS, prices=fresh): studio.run(job)

    def test_the_price_list_says_what_the_pages_say(self):
        self.assertEqual(set(models.MODELS), set(SETTINGS["prices"]["texts"]))
        for model, text in SETTINGS["prices"]["texts"].items():
            asked = [float(n) for n in re.findall(r"\$(\d+(?:\.\d+)?)", text)]
            asked += [n * 2.2 for n in asked if "2.2x" in text] + [n / 5 for n in asked if text.startswith("For 5s")]
            row = models.MODELS[model]
            mine = [*row.get("usd_per_second", {}).values(), *row.get("usd_per_picture", {}).values(), *row.get("usd_per_million", {}).values(), *([row["usd_per_reference"]] if "usd_per_reference" in row else [])]
            self.assertTrue(mine, model)
            for usd in mine: self.assertTrue(any(abs(usd - n) < 1e-6 for n in asked), (model, usd))

    def test_a_broken_limit_is_a_no(self):
        for name in ("usd_per_unit", "usd_total", "usd_trial"):
            for value in (float("nan"), float("inf"), "40", None, -1, True):
                with mock.patch.dict("artjobs.job.LIMITS", {name: value}): self.refused(f"{name} must be a number", self.studio().run, self.job())
        for value in (float("nan"), "3", 3.0):
            with mock.patch.dict("artjobs.job.LIMITS", {"tries": value}): self.refused("tries must be a whole number", self.studio().run, self.job())
        paper = self.root / Path(STILL).parent / "asset.json"
        paper.write_text(json.dumps({**json.loads(paper.read_text()), "cost": {"usd": float("nan")}}))
        # A pretend run has its own home, so the still is counted on the paid way.
        self.refused("cost.usd must be a number", Studio(self.root).spent, "u01")

    def test_two_runs_at_once_cannot_both_take_the_last_money(self):
        self.still("u02")
        fals, ends, inside, plan = [PretendFal(), PretendFal()], [], threading.Event(), Studio.plan

        def slow(studio, job):
            done = plan(studio, job)
            inside.wait(0.5)  # long enough for the other one to look at the same numbers
            return done

        def run(fal, unit):
            try: ends.append(Studio(self.root, pretend=True, fal=fal).run(self.job(unit=unit, still=STILL.replace("u01", unit)))[1]["outcome"])
            except Refused as e: ends.append(str(e))
        with mock.patch.object(Studio, "plan", slow), mock.patch.dict("artjobs.job.LIMITS", {"usd_total": 0.5}):
            both = [threading.Thread(target=run, args=x) for x in zip(fals, ("u01", "u02"))]
            for t in both: t.start()
            for t in both: t.join(60)
        self.assertEqual(sum(len(f.sent) for f in fals), 1)
        self.assertEqual(sorted(e[:6] for e in ends), ["budget", "done"])

    def test_the_record_is_there_before_anything_is_sent(self):
        seen, root = [], self.root

        class Looks(PretendFal):
            def api(self, *a, **k):
                if not seen: seen.extend(json.loads(p.read_text()) for p in root.glob("artifacts/**/clips/**/asset.json"))
                return super().api(*a, **k)
        Studio(self.root, pretend=True, fal=Looks()).run(self.job())
        self.assertEqual([(r["outcome"], r["cost"]["state"], r["cost"]["usd"]) for r in seen], [("sent", "held", 0.336)])

    def test_an_unknown_outcome_is_held_not_priced(self):
        class Silent(PretendFal):
            def api(self, method, url, *a, **k):
                if method == "POST" and "queue.fal.run" in url: raise provider.ProviderError("no answer", code="submit_unknown")
                return super().api(method, url, *a, **k)
        studio = Studio(self.root, pretend=True, fal=Silent())
        with self.assertRaises(JobFailed): studio.run(self.job())
        (about,) = studio.records("u01", "clips").values()
        self.assertEqual((about["ledger_status"], about["cost"]["state"], about["cost"]["usd"]), ("unknown", "held", 0.336))

    def test_only_the_bill_of_this_request_counts(self):
        class Mixed(PretendFal):
            def api(self, method, url, *a, **k):
                answer = super().api(method, url, *a, **k)
                if "billing_events" in answer: answer["billing_events"].insert(0, {"request_id": "another-one", "cost_total": 99})
                return answer
        self.assertEqual(Studio(self.root, pretend=True, fal=Mixed(bill=0.31)).run(self.job())[1]["cost"]["usd"], 0.31)
        for bad, action in ((float("nan"), "skill"), ("0.3", "arts"), (-1, "hit"), (None, "ko")):
            class Odd(PretendFal):
                def api(self, *a, **k):
                    answer = super().api(*a, **k)
                    for line in answer.get("billing_events", []): line["cost_total"] = bad
                    return answer
            self.assertEqual(Studio(self.root, pretend=True, fal=Odd()).run(self.job(action=action))[1]["cost"]["state"], "list_price")

    def test_the_source_of_a_still_is_checked(self):
        sha = guard.sha256(self.root / STILL)
        drawn = self.root / "drawn.png"
        add = lambda name, *refs: stills.add(self.root, "u01", name, drawn, "a tool", "a model", "a figure", "a page", "2026-12-25", 0, refs, True)
        self.refused("not in art-src", add, "one", "drawn.png")
        draw_still(self.root / "art-src/loose/found.png")
        self.refused("has no asset.json", add, "one", "art-src/loose/found.png")
        self.assertFalse((self.root / "art-src/units/u01/still/one").exists())
        made = add("one", STILL)
        self.assertEqual(record.read(made.parent / "asset.json")["references"], [{"path": STILL, "sha256": sha}])
        record.review(made.parent / "asset.json", "approved", "founder", "good")
        job = self.job(still=made.relative_to(self.root).as_posix())
        self.studio().run(job)
        draw_still(self.root / STILL, 330)  # the source is swapped, and even its own record agrees
        record.change(self.root / Path(STILL).parent / "asset.json", "swapped", "agent")
        self.refused("a source of .* is not the file", self.studio().run, job)

    def test_pretend_on_the_command_line(self):
        path = self.root / "job.json"
        path.write_text(json.dumps(self.job()))
        os.environ["FAL_KEY"] = "real-looking-key:0123456789"
        said = io.StringIO()
        with redirect_stdout(said), mock.patch.object(provider, "Transport", side_effect=AssertionError("the paid door was opened")):
            self.assertEqual(cli.outermost(["--root", str(self.root), "run", str(path), "--pretend"]), 0)
            self.assertEqual(cli.outermost(["--root", str(self.root), "status", "--pretend"]), 0)
        self.assertIn("pretend", said.getvalue())
        self.assertIn("u01: 0.30 of 40.00 USD, 1 clips sent", said.getvalue())
        self.assertFalse((self.root / "art-src/units/u01/clips").exists())
        with redirect_stderr(io.StringIO()), self.assertRaises(SystemExit): cli.outermost(["run", str(path)])


class Round2(Case):
    def test_deleted_clips_free_no_money_and_no_try(self):
        fal = PretendFal(bill=0.3)
        studio, said = Studio(self.root, pretend=True, fal=fal), []
        for _ in range(6):
            try: said.append(studio.run(self.job())[0].name)
            except Refused as e: said.append(str(e))
            shutil.rmtree(studio.home / "u01/clips", ignore_errors=True)
        self.assertEqual(said[:3], ["level-0-1", "level-0-2", "level-0-3"])
        for text in said[3:]: self.assertIn("Simplify the action", text)
        self.assertEqual((len(fal.sent), studio.tries("u01", "basic_1", 0), studio.spent("u01")), (3, 3, 0.9))

    def test_two_lines_with_one_name_both_count(self):
        studio = self.studio()
        for _ in range(2):
            studio.ledger("u01").reserve({"jobDir": "clips/basic_1/level-0-1", "fingerprint": "0" * 64, "provider": "fal", "model": MODEL, "kind": "video", "route": "rest", "reservedUsd": 0.336})
        self.assertEqual((studio.spent("u01"), studio.tries("u01", "basic_1", 0)), (0.672, 2))

    def test_the_higher_of_ledger_and_record_counts(self):
        studio = self.studio(billed_later=True)
        out, _ = studio.run(self.job())
        for usd in (0.1, 0.9):
            record.update(out / "asset.json", lambda r: r["cost"].update(usd=usd))
            self.assertEqual(studio.spent("u01"), max(usd, 0.336))
        number = next(iter(studio.ledger("u01").entries()))
        studio.ledger("u01").commit(number, status="done", actual_usd=1.5)
        self.assertEqual(studio.spent("u01"), 1.5)
        record.update(out / "asset.json", lambda r: r["cost"].update(usd=0.2, state="billed"))
        self.assertEqual(studio.spent("u01"), 1.5)

    def test_a_billed_cost_stays_when_written_down_again(self):
        studio = self.studio(bill=0.29)
        out, about = studio.run(self.job())
        studio._write_down(out, about)
        cost = record.read(out / "asset.json")["cost"]
        self.assertEqual((cost["usd"], cost["state"], studio.spent("u01")), (0.29, "billed", 0.29))

    def test_resume_after_a_crash_on_a_failed_job(self):
        fal = PretendFal(late=422, billed_later=True)
        studio = Studio(self.root, pretend=True, fal=fal)
        with self.assertRaises(JobFailed): studio.run(self.job())
        # As if the machine stopped after "failed" was known and before the ledger and our record followed.
        path = studio.ledger("u01").path
        path.write_text(path.read_text().splitlines()[0] + "\n")
        (paper,) = studio.records("u01", "clips")
        record.update(paper, lambda r: r.update(outcome="sent", ledger_status="reserved"))
        self.refused("run.sh resume", studio.run, self.job())
        _, about = studio.resume(self.job())
        self.assertEqual((about["outcome"], about["ledger_status"], about["cost"]["state"], about["cost"]["usd"]), ("closed", "unknown", "held", 0.336))
        self.assertEqual((studio.spent("u01"), studio.tries("u01", "basic_1", 0), len(fal.sent)), (0.336, 1, 1))

    def test_only_a_page_that_does_not_come_gets_the_30_days(self):
        def answer(what):
            def get(url):
                if isinstance(what, Exception): raise what
                return what
            return get
        fresh = {**SETTINGS["prices"], "read_on": date.today().isoformat()}
        with mock.patch.dict(SETTINGS, prices=fresh):
            for down in (OSError("no answer"), TimeoutError(), HTTPError("a page", 503, "busy", {}, None), IncompleteRead(b"")):
                self.assertIn("could not be read", terms.check_price(MODEL, answer(down)))
            for there in (b"<html>a new design</html>", b"", HTTPError("a page", 404, "gone", {}, None)):
                self.refused("price of .* is not", terms.check_price, MODEL, answer(there))


if __name__ == "__main__":
    unittest.main()
