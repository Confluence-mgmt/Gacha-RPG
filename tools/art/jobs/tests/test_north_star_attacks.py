"""What two attackers found in the gate of T-170, and every line that could be taken out without a test noticing. The paid door, with the
pretend seller behind it, as in test_north_star.py."""
import io
import json
import shutil
from unittest import mock

import numpy as np
from PIL import Image, ImageCms

from artjobs import Refused, gate, guard, mend, record, reviewed, verdict
from artjobs.job import LIMITS, JobFailed, Studio, load
from artjobs.provider import ProviderError

from .north import BRIEF, FAST, HANDS, HERO, KEY, NANO, SUN, TEXT, THING, Painter, World, drawn, eye, figure, git, hand, leg, pages

CARD = {"legs": "thigh", "one_side": BRIEF["one_side"], "eye_hue": 223}
DAY = "2026-12-27"


class Attack(World):
    def paper(self, name, seed, **seen):
        """A picture from before that was looked at. Gives its asset.json."""
        paper = (self.root / self.picture(name, seed, judged=False)).parent / "asset.json"
        self.look(paper, CARD, **seen)
        return paper

    def rel(self, out, about): return (out / about["file"]["name"]).relative_to(self.root).as_posix()

    def ledger(self): return self.root / "art-src/units/u01/ledger.jsonl"


class No(Attack):
    """1: a no stays a no, for these bytes, for ever."""
    def cleaned(self, paper):
        """The same observers' answers, the person all at yes."""
        kept = json.loads((paper.parent / "verdict.json").read_text())
        kept["seen"]["figure"] = figure()
        kept["person"] = [{"question": q, "says": "yes", "said_on": DAY, "picture": kept["picture"]} for q in verdict.questions({**CARD, "not_drawn": []})]
        if "cut" in verdict.decide(self.root, paper)["asked"]: kept["person"].insert(-1, {"question": "cut", "says": "yes", "said_on": DAY, "picture": kept["picture"]})
        (paper.parent / "verdict.json").write_text(json.dumps(kept))

    def test_a_no_of_the_person_wins_before_any_commit(self):
        paper = self.paper("card_b", 2)
        self.ask(paper, hand_left="no")
        self.cleaned(paper)
        self.assertEqual((verdict.decide(self.root, paper)["state"], verdict.decide(self.root, paper)["nos"]), ("refused", ["hand_left"]))
        self.no("has not passed: refused for hand_left|other than when", references=["art-src/units/u01/still/card_b/card_b.png"])

    def test_a_no_of_a_judge_wins_too(self):
        paper = self.paper("card_b", 2, figure=figure(legs_cross=True))
        self.cleaned(paper)
        self.assertEqual(verdict.decide(self.root, paper)["nos"], ["legs"])

    def test_deleted_and_judged_again_before_the_first_commit(self):
        paper = self.paper("card_b", 2, figure=figure(legs_cross=True))
        (paper.parent / "verdict.json").unlink()
        with self.assertRaisesRegex(Refused, "judged once"): self.look(paper, CARD)
        # The same bytes in another folder are the same picture.
        with self.assertRaisesRegex(Refused, "judged once"): self.look((self.root / self.picture("card_n", 2, judged=False)).parent / "asset.json", CARD)

    def test_a_no_in_the_history_of_git_is_enough(self):
        """No copy in the folder of git, as on another machine. The no lies on a branch nobody looks at, and in no branch at all."""
        paper = self.paper("card_b", 2)
        self.ask(paper, gaze="no")
        git(self.root, "switch", "-q", "-c", "aside"); self.save()
        git(self.root, "switch", "-q", "work"); git(self.root, "checkout", "-q", "aside", "--", "art-src")
        shutil.rmtree(self.root / ".git/art-jobs")
        self.cleaned(paper)
        self.assertEqual(verdict.decide(self.root, paper)["nos"], ["gaze"])
        git(self.root, "branch", "-q", "-D", "aside")
        self.assertEqual(verdict.decide(self.root, paper)["nos"], ["gaze"])

    def test_a_later_yes_does_not_take_a_no_back(self):
        paper = self.paper("card_b", 2)
        self.ask(paper, gaze="no")
        file = paper.parent / "verdict.json"
        kept = json.loads(file.read_text())
        kept["person"] += [{**one, "says": "yes"} for one in kept["person"]]
        shutil.rmtree(self.root / ".git/art-jobs")  # Only what stands in the file itself.
        file.write_text(json.dumps(kept))
        self.assertEqual(verdict.decide(self.root, paper)["person"]["gaze"], "no")

    def test_a_shallow_clone_knows_too_little(self):
        self.publish()
        git(self.home, "clone", "-q", "--depth", "1", "--no-single-branch", f"file://{self.home}/main.git", "shallow")
        git(self.home / "shallow", "remote", "set-url", "origin", str(self.home / "main.git"))
        with self.assertRaisesRegex(Refused, "whole history"): Studio(self.home / "shallow", fal=self.fal, get=pages).run(self.job())
        self.assertEqual(self.fal.sent, [])


    def test_a_refused_picture_that_was_saved_again_is_no_new_one(self):
        """Bought, refused, one pixel changed, judged anew: the bytes are new, the picture is not what the seller gave us."""
        out, about = self.buy(seen={"figure": figure(legs_cross=True)})
        file = out / about["file"]["name"]
        with Image.open(file) as img: other = img.convert("RGB")
        other.putpixel((0, 0), (1, 2, 3)); other.save(file)
        with self.assertRaisesRegex(Refused, "only by a repair"): record.change(out / "asset.json", "a pixel", "agent")
        record.write(out, {**about, "file": record.file_of(file)})
        (out / "verdict.json").unlink()
        self.judge(out / "asset.json")
        self.no("no draft of this brief", stage="final")

    def test_a_record_that_tells_another_story(self):
        out, about = self.buy()
        for name, change in {"another brief": {"brief": {**about["brief"], "legs": "hip"}}, "a still": {"kind": "still"}, "another stage": {"stage": "final"}, "another step": {"step": "banner"}}.items():
            with self.subTest(name):
                record.write(out, {**about, **change})
                self.no("its record says something else than the ledger")
        record.write(out, about)
        self.buy()


class Books(Attack):
    """2: the ledger is what the tool wrote, line by line."""
    def test_every_changed_missing_or_added_line_is_seen(self):
        for n in range(3): self.buy()
        whole = self.ledger().read_bytes()
        rows = whole.splitlines(keepends=True)
        number = json.loads(rows[0])["id"]
        more = lambda **facts: (json.dumps({"event": "commit", "id": number, "at": "2026-12-27T00:00:00Z", **facts}) + "\n").encode()
        for name, data in {"done to not_sent": whole.replace(b'"status": "done"', b'"status": "not_sent"'), "a bill of nothing": whole + more(status="done", actualUsd=0), "a last word": whole + more(status="unknown", outcome="closed"),
                           "a line less": b"".join(rows[:-1]), "a line less in the middle": b"".join(r for i, r in enumerate(rows) if i != 1), "another price": whole.replace(b"0.015", b"0.001"), "another day": whole.replace(rows[0][:-3], rows[0][:-3] + b" ")}.items():
            with self.subTest(name):
                self.assertNotEqual(data, whole)
                self.ledger().write_bytes(data)
                self.no("something else|cannot be read|makes no sense")  # no() commits first, so it is in HEAD as well.
        self.ledger().write_bytes(whole)
        self.buy()

    def test_without_the_copy_main_has_to_know_the_lines(self):
        """Another machine: what is only on a branch may have been written by anybody."""
        self.buy()
        shutil.rmtree(self.root / ".git/art-jobs/ledgers")
        self.no("something else")
        self.publish(); git(self.root, "fetch", "-q", "origin")
        self.buy()
        self.assertEqual(len(self.fal.sent), 2)

    def test_the_copy_is_written_before_anything_is_sent(self):
        test, seen = self, []

        class Watch(Painter):
            def api(self, method, url, key, *a, **k):
                copy = test.root / ".git/art-jobs/ledgers/u01.jsonl"
                seen.append(copy.is_file() and copy.read_bytes() == test.ledger().read_bytes())
                return super().api(method, url, key, *a, **k)
        self.fal = Watch()
        self.run_job(self.job())
        self.assertTrue(seen and all(seen), seen)

    def test_a_record_does_not_lower_what_was_spent(self):
        out, about = self.buy()
        record.write(out, {**about, "cost": {"usd": 0, "state": "billed", "basis": "by hand"}})
        self.assertEqual(self.studio().spent("u01"), .015)

    def test_the_purse_knows_the_other_folders(self):
        self.brief(step="portrait"); self.body(step="portrait", seed=70); self.yes(step="portrait"); self.publish()
        git(self.root, "worktree", "add", "-q", "-b", "other", str(self.home / "other"), "HEAD")
        Studio(self.home / "other", fal=self.fal, get=pages).run(self.job(step="portrait"))
        with mock.patch.dict(LIMITS, {"usd_total": .02}): self.no("all units together used 0.0[12]")  # Alone each would fit.
        self.buy()

    def test_an_unknown_end_counts_as_a_try_and_as_paid(self):
        for n in range(8):
            class Lost(Painter):
                def api(self, method, url, key, *a, **k):
                    if method == "POST" and "queue.fal.run" in url: raise ProviderError("no answer", code="no_answer")
                    return super().api(method, url, key, *a, **k)
            self.fal = Lost()
            with self.assertRaises(JobFailed): self.run_job(self.job())
        self.fal = Painter()
        self.no("8 of 8 drafts are used up")
        self.assertAlmostEqual(self.studio().spent("u01"), .12)

    def test_a_request_on_its_way_stops_every_stage(self):
        self.buy()

        class Broken(Painter):
            def api(self, method, url, key, *a, **k):
                if "/requests/" in url: raise ProviderError("no answer", code="no_answer")
                return super().api(method, url, key, *a, **k)
        self.fal = Broken()
        with self.assertRaises(JobFailed): self.run_job(self.job())
        self.no("has not come back yet", stage="final")

    def test_all_work_folders_share_one_lock(self):
        git(self.root, "worktree", "add", "-q", "-b", "other", str(self.home / "other"), "main")
        real = record.held
        self.save()
        with reviewed.lock(self.home / "other"), mock.patch.object(record, "held", lambda path, wait, busy: real(path, 0, busy)):
            with self.assertRaisesRegex(Refused, "another work folder"): self.studio().run(self.job())
        self.assertEqual(self.fal.sent, [])

    def test_a_folder_that_is_gone_blocks_nothing_for_good(self):
        git(self.root, "worktree", "add", "-q", "-b", "other", str(self.home / "other"), "main")
        self.save()
        out, _ = Studio(self.home / "other", fal=self.fal, get=pages).run(self.job())
        ledger = (self.home / "other/art-src/units/u01/ledger.jsonl").read_bytes()
        picture = (out / "generated.png").read_bytes()
        shutil.rmtree(self.home / "other"); git(self.root, "worktree", "prune"); git(self.root, "branch", "-q", "-D", "other")
        self.no("run.sh restore u01")
        self.assertTrue(self.studio().restore("u01"))
        self.assertEqual((self.ledger().read_bytes(), (self.root / "art-src/units/u01/paint/arts-draft/level-0-1/generated.png").read_bytes()), (ledger, picture))
        self.no("nobody has looked at this picture yet")
        self.look(self.root / "art-src/units/u01/paint/arts-draft/level-0-1/asset.json")
        (self.root / "art-src/units/u01/paint/arts-draft/level-0-1/verdict.json").unlink()
        self.studio().restore("u01")  # The verdict as well.
        self.buy()
        self.assertEqual([e["status"] for e in self.studio().lines("u01").values()], ["done", "done"])


class Unclear(Attack):
    """3: every unclear point is a question of its own."""
    def test_each_unclear_point_is_asked_by_itself(self):
        for n, (part, seen) in enumerate({"hand_size": {"hand_to": None}, "at_you": {"at_you": None}, "underside": {"underside": None}, "open_hands": {"idle_open_hands": "one"}, "cut": {"sole": "not seen"}}.items()):
            with self.subTest(part):
                paper = self.paper(f"card_{n}x", 30 + n, figure=figure(**seen))
                now = verdict.decide(self.root, paper)
                self.assertIn(part, now["open"])
                self.assertGreater(len(now["asked"][part]), 15)
                for q in now["asked"]:
                    if q not in (part, "whole"): verdict.answer(self.root, paper, q, "yes", DAY)
                with self.assertRaisesRegex(Refused, "comes last"): verdict.answer(self.root, paper, "whole", "yes", DAY)
                self.assertEqual(verdict.answer(self.root, paper, part, "yes", DAY)["state"], "open")
                self.assertEqual(verdict.answer(self.root, paper, "whole", "yes", DAY)["state"], "passed")

    def test_a_thing_too(self):
        self.brief("menu", "gate", THING); self.yes("menu", "gate", shows="thing"); self.publish()
        out, _ = self.run_job(self.job(unit="menu", step="gate", references=[], model=TEXT))
        now = verdict.write(self.root, out / "asset.json", {}, {"thing": {"people": None, "faces": 0, "hands": 0, "eyes": 0}})
        self.assertEqual(set(now["open"]), {"figure", "no_people", "whole"})


class Again(Attack):
    """4: a refused picture under another name."""
    def shapes(self, img):
        return {"small": img.resize((400, 400)), "mirror": img.transpose(Image.Transpose.FLIP_LEFT_RIGHT), "grey": img.convert("L").convert("RGB"), "bright": img.point(lambda v: min(255, int(v * 1.1)))}

    def test_every_refused_picture_is_known(self):
        """A draft and a final the judges refused, an older one the person refused, one a reviewer rejected."""
        draft, about = self.buy(seen={"figure": figure(legs_cross=True)})
        self.buy()
        final, _ = self.buy("final", seen={"figure": figure(at_you=["foot"])})
        older = self.paper("card_o", 40)
        self.ask(older, forearm_left="no")
        rejected = (self.root / self.picture("card_r", 41, judged=False)).parent / "asset.json"
        record.review(rejected, "rejected", "reviewer", "the hand")
        self.brief(step="portrait"); self.body(step="portrait", seed=90); self.yes(step="portrait"); self.publish()
        for name, paper in {"draft": draft / "asset.json", "final": final / "asset.json", "older": older, "rejected": rejected}.items():
            with Image.open(paper.parent / record.read(paper)["file"]["name"]) as img: whole = img.convert("RGB")
            for way, other in self.shapes(whole).items():
                with self.subTest(name, way=way): self.no("was refused", step="portrait", references=[self.picture(f"fine_{name}_{way}", 0, img=other, judged=False)])
            copy = self.picture(f"same_{name}", 0, img=whole, judged=False)
            shutil.copy(paper.parent / record.read(paper)["file"]["name"], self.root / copy)
            record.write((self.root / copy).parent, {**record.read((self.root / copy).parent / "asset.json"), "file": record.file_of(self.root / copy)})
            with self.subTest(name, way="the same bytes"): self.no("was refused", step="portrait", references=[copy])
        # And as the grey body.
        with Image.open(final / "generated.png") as img: self.body(step="portrait", img=img.convert("L").convert("RGB"))
        self.yes(step="portrait"); self.publish()
        self.no("mannequin: .* was refused", step="portrait")

    def test_a_refused_one_that_was_deleted_is_still_known(self):
        out, _ = self.buy(seen={"figure": figure(legs_cross=True)})
        with Image.open(out / "generated.png") as img: whole = img.convert("RGB")
        shutil.rmtree(out)
        self.brief(step="portrait"); self.body(step="portrait", seed=90); self.yes(step="portrait"); self.publish()
        self.no("was refused", step="portrait", references=[self.picture("fine", 0, img=whole.resize((500, 500)), judged=False)])


class Main(Attack):
    """5"""
    def test_github_itself_says_where_main_is(self):
        with mock.patch.object(reviewed, "github", lambda: "0" * 40): self.no("GitHub says main is at")
        self.assertRegex(json.dumps(gate.NORTH["main_why"]), "github.com")

    def test_replaced_objects_do_not_count(self):
        """git replace shows another content under an old fingerprint."""
        self.save()
        said = self.root / "art-src/yes/u01-arts-2026-12-27.json"
        blob = git(self.root, "rev-parse", "HEAD:art-src/yes/u01-arts-2026-12-27.json")
        said.write_text(said.read_text().replace('"usd": 1.0', '"usd": 0.01'))
        other = git(self.root, "hash-object", "-w", str(said))
        git(self.root, "checkout", "-q", "--", "art-src/yes"); git(self.root, "replace", blob, other)
        self.assertEqual(self.studio().plan(self.job())["step_limit_usd"], 1)


class Wrong(Attack):
    """6: what came is not what was ordered."""
    def test_another_file_is_kept_paid_and_never_used(self):
        def jpeg(img): out = io.BytesIO(); img.convert("RGB").save(out, "JPEG"); return out.getvalue()
        def png(img): out = io.BytesIO(); img.save(out, "PNG", compress_level=1); return out.getvalue()
        for name, change, words in (("jpeg", jpeg, "JPEG"), ("small", lambda i: png(i.resize((512, 512))), "512 x 512"), ("wide", lambda i: png(i.resize((1366, 768))), "1366 x 768"), ("large", lambda i: png(i.resize((2048, 2048))), "2048 x 2048")):
            with self.subTest(name):
                real = Painter()
                get = real.download
                real.download = lambda url, timeout=300: change(Image.open(io.BytesIO(get(url))))
                self.fal = real
                out, about = self.run_job(self.job())
                self.assertRegex(about["wrong_file"], words)
                self.assertEqual((about["cost"]["usd"], (out / about["file"]["name"]).is_file()), (.015, True))
                now = verdict.decide(self.root, out / "asset.json")
                self.assertEqual((now["state"], now["nos"], now["mend"]), ("refused", ["file"], []))
                with self.assertRaisesRegex(Refused, "not what was ordered"): self.look(out / "asset.json")
                # The mark is worked out from the file: taking it out of the record helps nobody.
                record.write(out, {k: v for k, v in about.items() if k != "wrong_file"})
                self.assertEqual(verdict.decide(self.root, out / "asset.json")["state"], "refused")
                self.no("no draft of this brief", stage="final")
                self.no("file|has not passed|was refused", stage="final", references=[HERO, self.rel(out, about)]) if name == "jpeg" else None
        self.fal = Painter()
        self.buy()  # And it is no fault of the brief.
        self.assertEqual(len(self.studio().lines("u01")), 5)

    def test_a_repair_that_came_as_jpeg(self):
        self.buy()
        out, about = self.buy("final", seen={"hand_left": hand(6)})
        real = self.fal.download
        def jpeg(url, timeout=300): b = io.BytesIO(); Image.open(io.BytesIO(real(url))).convert("RGB").save(b, "JPEG"); return b.getvalue()
        self.fal.download = jpeg
        mended, now = self.run_job(self.job("repair", part="hand_left", picture=self.rel(out, about)))
        self.assertIn("JPEG", now["wrong_file"])
        self.assertEqual(verdict.decide(self.root, mended / "asset.json")["state"], "refused")

    def test_a_repair_of_another_form_is_kept_too(self):
        self.buy()
        out, about = self.buy("final", seen={"hand_left": hand(6)})
        def wide(url, timeout=300): b = io.BytesIO(); Image.new("RGB", (1600, 900)).save(b, "PNG"); return b.getvalue()
        self.fal.download = wide
        mended, now = self.run_job(self.job("repair", part="hand_left", picture=self.rel(out, about)))
        self.assertEqual((now["ledger_status"], verdict.decide(self.root, mended / "asset.json")["state"]), ("done", "refused"))
        self.assertIn("another form", now["wrong_file"])


class Small(Attack):
    """8, and the last lines without a test."""
    def test_a_repair_keeps_the_colour_profile_and_the_alpha(self):
        profile = ImageCms.ImageCmsProfile(ImageCms.createProfile("sRGB")).tobytes()
        old, out = Image.new("RGBA", (512, 512), (10, 20, 30, 77)), io.BytesIO()
        old.save(out, "PNG", icc_profile=profile)
        part, _, _ = mend.cut_out(out.getvalue(), [100, 100, 50, 50])
        with Image.open(io.BytesIO(part)) as img: self.assertEqual(img.info.get("icc_profile"), profile)
        with Image.open(io.BytesIO(mend.paste(out.getvalue(), part, [100, 100, 50, 50]))) as img: self.assertEqual((img.info.get("icc_profile"), img.mode, img.getpixel((0, 0))), (profile, "RGBA", (10, 20, 30, 77)))

    def test_alpha_outside_the_spot_counts(self):
        folder = self.root / "art-src/units/u01/x"
        folder.mkdir(parents=True)
        Image.new("RGBA", (64, 64), (1, 2, 3, 255)).save(folder / "a.png")
        about = {"references": [{"path": "art-src/units/u01/x/a.png", "sha256": guard.sha256(folder / "a.png")}], "spot": [0, 0, 8, 8], "file": {"name": "b.png"}}
        for alpha, word in ((255, "fine"), (0, "no")):
            after = Image.new("RGBA", (64, 64), (1, 2, 3, 255)); after.putpixel((40, 40), (1, 2, 3, alpha)); after.save(folder / "b.png")
            self.assertEqual(verdict._outside(self.root, about, folder / "b.png")[0], word)

    def test_a_whole_figure_holds_her_identity_for_a_cut_one(self):
        """The brief is cut at the thigh. A reference may show more, when its own card says so and every question of that card is answered."""
        path = self.picture("card_h", 22, judged=False)
        paper = (self.root / path).parent / "asset.json"
        now = self.look(paper, {**CARD, "legs": "whole"}, {"leg": {"left": [200, 350, 50, 150], "right": [270, 350, 50, 150]}}, leg_left=leg(), leg_right=leg(), figure=figure(sole=[250, 500]))
        self.assertLessEqual({"knee_left", "knee_right", "foot_left", "foot_right"}, set(now["open"]))
        self.no("the person has not answered", references=[path])
        for q in now["asked"]:
            if not q.startswith("foot_") and q != "whole": verdict.answer(self.root, paper, q, "yes", DAY)
        self.no("the person has not answered foot_left, foot_right, whole", references=[path])
        for q in ("foot_left", "foot_right", "whole"): verdict.answer(self.root, paper, q, "yes", DAY)
        self.assertEqual(self.run_job(self.job(references=[path]))[1]["references"][0]["path"], path)

    def test_a_whole_figure_on_a_card_that_says_thigh(self):
        """The same picture, its feet kept quiet: seen by the observers it is refused, not told by them it is a question."""
        seen = self.picture("card_h", 22, judged=False)
        self.assertEqual(self.look((self.root / seen).parent / "asset.json", CARD, figure=figure(sole=[250, 500]))["nos"], ["cut"])
        self.no("refused for cut", references=[seen])
        quiet = self.picture("card_i", 23, judged=False)
        paper = (self.root / quiet).parent / "asset.json"
        now = self.look(paper, CARD)
        self.assertIn("cut", now["open"])
        for q in now["asked"]:
            if q not in ("cut", "whole"): verdict.answer(self.root, paper, q, "yes", DAY)
        self.no("the person has not answered cut", references=[quiet])
        verdict.answer(self.root, paper, "cut", "no", DAY)
        self.no("refused for cut", references=[quiet])

    def test_a_draft_is_never_repaired(self):
        out, about = self.buy(seen={"hand_left": hand(6)})
        self.no("is a draft. Only a final is repaired", self.job("repair", part="hand_left", picture=self.rel(out, about)))

    def test_a_picture_changed_while_it_was_looked_at(self):
        """Between the look and the sending the price page is read. In that moment the file is swapped."""
        self.save()

        def swap(url):
            drawn(9).save(self.root / HERO)
            return pages(url)
        with self.assertRaisesRegex(Refused, "changed while it was looked at"): Studio(self.root, fal=self.fal, get=swap).run(self.job())
        self.assertEqual((self.fal.sent, self.fal.uploads), ([], {}))
