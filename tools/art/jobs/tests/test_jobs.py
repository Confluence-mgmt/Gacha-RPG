"""Every test runs the real code and the unchanged Forge against the pretend provider. A connection to anywhere fails the test."""
import hashlib
import json
import os
import socket
import tempfile
import unittest
from pathlib import Path
from unittest import mock

import cv2
from PIL import Image, PngImagePlugin

from artjobs import FORGE, JOBS, SETTINGS, Refused, guard, record, stills, terms
from artjobs.job import FIELDS, JobFailed, Studio, load
from artjobs.pretend import PretendFal, draw_still
import generate_media
import media_ledger

MODEL = "fal-ai/kling-video/v3/pro/image-to-video"
STILL = "art-src/units/u01/still/battle/battle.png"


class Case(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name).resolve()
        for patch in (mock.patch.object(socket.socket, "connect", side_effect=AssertionError("a test tried to reach the network")),
                      mock.patch.dict(os.environ, {"XDG_CONFIG_HOME": str(self.root / "config")}),
                      mock.patch.object(generate_media.time, "sleep", lambda _: None)):
            patch.start()
            self.addCleanup(patch.stop)
        os.environ.pop("FAL_KEY", None)
        os.environ.pop("FAL_BILLING_KEY", None)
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
        with mock.patch.object(generate_media.time, "monotonic", lambda: next(ticks)), self.assertRaisesRegex(JobFailed, "pending_timeout"):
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
        self.assertEqual(about["tool"]["commit"], json.loads((FORGE / "SOURCE.json").read_text())["commit"])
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

    def test_the_forge_is_unchanged(self):
        source = json.loads((FORGE / "SOURCE.json").read_text())
        for name, sha in source["files"].items(): self.assertEqual(guard.sha256(FORGE / name), sha, name)
        there = {p.relative_to(FORGE).as_posix() for p in FORGE.rglob("*") if p.is_file() and "__pycache__" not in p.parts}
        self.assertEqual(there, {*source["files"], "SOURCE.json", "README.md"})
        self.assertRegex(source["commit"], r"^[0-9a-f]{40}$")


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
        studio.ledger("u01").reserve({"jobDir": "clips/skill/level-0-1", "fingerprint": "0" * 64, "provider": "fal", "model": MODEL, "kind": "video", "route": "rest", "reservedUsd": 39.5})
        self.assertEqual(studio.spent("u01"), 39.5)
        studio.run(self.job())
        self.refused("budget", studio.run, self.job())
        self.still("u02", usd=1.5)
        self.assertEqual(Studio(self.root).spent("u02"), 1.5)

    def test_a_lost_ledger_frees_no_money_and_no_try(self):
        studio = self.studio(bill=0.3)
        studio.run(self.job())
        studio.ledger("u01").path.unlink()
        self.assertEqual((studio.spent("u01"), studio.tries("u01", "basic_1", 0)), (0.3, 1))

    def test_no_price_means_no(self):
        with mock.patch.object(media_ledger, "estimate", return_value={"usd": None, "basis": "none"}):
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
        return lambda url: json.dumps(model).encode() if "endpoint_id=" in url else f"<p>Last Updated: {pages['day']}</p>".encode() if "terms" in url else pages["sentence"].encode()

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


if __name__ == "__main__":
    unittest.main()
