"""Honest mistakes, found by the second attacker: a word of a reviewer that nobody heard, and accidents that locked the tool for good.
Each has a way out with a name, and no way out turns a no around."""
import io
import json
import shutil
import subprocess
from contextlib import redirect_stdout
from unittest import mock

from PIL import Image, ImageCms

from artjobs import Refused, __main__ as cli, gate, record, reviewed, verdict
from artjobs.job import JobFailed, Studio
from artjobs.ledger import Ledger
from artjobs.provider import ProviderError

from .north import FAST, HERO, NANO, Painter, figure, git, hand, pages
from .test_north_star_attacks import CARD, DAY, Attack

NOTE = "version https://git-lfs.github.com/spec/v1\noid sha256:%s\nsize 12\n"


class Broken(Painter):
    """It takes the money, and the answer does not come."""
    def api(self, method, url, key, *a, **k):
        if "/requests/" in url: raise ProviderError("no answer", code="no_answer")
        return super().api(method, url, key, *a, **k)


class Mistake(Attack):
    def said(self, *words):
        out = io.StringIO()
        with redirect_stdout(out): cli.main(["--root", str(self.root), *map(str, words)])
        return out.getvalue()

    def reject(self, out): record.review(out / "asset.json", "rejected", "founder", "throw it away")


class Review(Mistake):
    """A: rejected is rejected, also for the step the picture was bought for."""
    def test_a_rejected_draft_opens_no_final(self):
        out, _ = self.buy()
        self.reject(out)
        self.no("no draft of this brief", stage="final")
        self.assertIn("refused: review", self.said("verdict", out / "asset.json"))
        # The word is not lost with the record it stands in.
        record.write(out, {**record.read(out / "asset.json"), "review": None})
        self.assertEqual(verdict.decide(self.root, out / "asset.json")["nos"], ["review"])

    def test_rejected_before_anybody_looked(self):
        out, _ = self.run_job(self.job())
        self.reject(out)
        self.assertEqual(verdict.decide(self.root, out / "asset.json")["state"], "refused")
        with self.assertRaisesRegex(Refused, "refused already"): self.look(out / "asset.json")
        self.buy()  # Nobody has to look at it, and it holds nothing up.

    def test_a_rejected_final_is_not_repaired(self):
        self.buy()
        out, about = self.buy("final", seen={"hand_left": hand(6)})
        self.reject(out)
        self.assertEqual(verdict.decide(self.root, out / "asset.json")["mend"], [])
        self.no("is not to be repaired", self.job("repair", part="hand_left", picture=self.rel(out, about)))

    def test_a_final_that_passed_and_was_rejected_frees_the_step(self):
        self.buy()
        out, _ = self.buy("final")
        self.ask(out / "asset.json")
        self.no("has its picture already", stage="final")
        self.reject(out)
        self.buy("final", model=NANO)
        for n in range(gate.NORTH["limits"]["final"] - 2): self.reject(self.run_job(self.job("final"))[0])
        self.no("finals are used up", stage="final")

    def test_a_rejected_older_one(self):
        paper = self.paper("card_b", 2)
        self.ask(paper)
        self.reject(paper.parent)
        self.assertEqual(verdict.decide(self.root, paper)["nos"], ["review"])


class Stuck(Mistake):
    """B, C, D and E: each accident has its way out."""
    def test_a_damaged_ledger_that_was_committed_once(self):
        for _ in range(2): self.buy()
        whole = self.ledger().read_bytes()
        rows = whole.splitlines(keepends=True)
        self.ledger().write_bytes(b"<<<<<<< HEAD\n" + b"".join(rows[:4]) + b"=======\n" + b"".join(rows[4:]) + b">>>>>>> other\n")
        self.save()
        self.ledger().write_bytes(whole)
        self.buy()

    def test_the_lines_of_a_damaged_version_still_count(self):
        """The only place left that knows of the two: a commit with conflict marks on a branch that is gone."""
        for _ in range(2): self.buy()
        rows = self.ledger().read_bytes().splitlines(keepends=True)
        git(self.root, "switch", "-q", "-c", "aside")
        self.ledger().write_bytes(b"<<<<<<< HEAD\n" + rows[0] + b"=======\n" + b"".join(rows[1:]) + b">>>>>>> other\n")
        self.save()
        git(self.root, "switch", "-q", "work"); git(self.root, "branch", "-q", "-D", "aside")
        shutil.rmtree(self.root / ".git/art-jobs")
        shutil.rmtree(self.root / "art-src/units/u01/paint", ignore_errors=True)
        self.ledger().unlink(missing_ok=True)
        studio = self.studio()
        self.assertEqual(len(studio.lines("u01")), 2)  # Not counted: more tries.
        self.assertAlmostEqual(studio.elsewhere(), .03)  # Not summed: more money.
        self.assertEqual(len(gate.bought(studio, "u01", "arts")), 2)

    def test_a_ledger_with_marks_in_it_now(self):
        for _ in range(2): self.buy()
        whole = self.ledger().read_bytes()
        self.ledger().write_bytes(b"<<<<<<< HEAD\n" + whole + b"=======\n>>>>>>> other\n")
        self.no("run.sh restore u01")
        self.said("restore", "u01")
        self.assertEqual(self.ledger().read_bytes(), whole)
        self.buy()

    def test_lines_come_back_in_their_order(self):
        for _ in range(2): self.buy()
        whole = self.ledger().read_bytes()
        rows = whole.splitlines(keepends=True)
        for name, left in {"the first": rows[1:], "one inside": rows[:2] + rows[3:], "the last": rows[:-1], "put at the end by an older restore": [*rows[1:], rows[0]], "all": []}.items():
            with self.subTest(name):
                self.ledger().write_bytes(b"".join(left))
                self.said("restore", "u01")
                self.assertEqual(self.ledger().read_bytes(), whole)
        self.buy()

    def test_lines_of_main_and_of_the_copy_together(self):
        """main knows one picture of another machine, the copy one of this. Each reservation comes back before what follows from it."""
        self.buy(); self.publish(); git(self.root, "fetch", "-q", "origin")
        first = self.ledger().read_bytes()
        shutil.rmtree(self.root / ".git/art-jobs")
        self.buy()
        whole = self.ledger().read_bytes()
        self.ledger().write_bytes(whole[len(first):])
        self.said("restore", "u01")
        self.assertEqual(len(self.studio().ledger("u01").entries()), 2)
        self.assertEqual(sorted(self.ledger().read_bytes().splitlines()), sorted(whole.splitlines()))

    def test_an_answer_on_an_older_verdict(self):
        paper = self.paper("card_b", 2)
        before = (paper.parent / "verdict.json").read_bytes()
        self.save()
        self.ask(paper)
        after = (paper.parent / "verdict.json").read_bytes()
        (paper.parent / "verdict.json").write_bytes(before)  # As git checkout does it.
        for call in (lambda: verdict.sheet(self.root, paper, self.home / "sheet"), lambda: verdict.answer(self.root, paper, "1 no", "no", DAY)):
            with self.assertRaisesRegex(Refused, "run.sh restore u01"): call()
        self.said("restore", "u01")
        self.assertEqual((paper.parent / "verdict.json").read_bytes(), after)
        self.buy(references=[HERO, "art-src/units/u01/still/card_b/card_b.png"])

    def test_two_answers_that_went_apart_are_joined_and_a_no_wins(self):
        for name, second, state in (("card_b", "yes", "passed"), ("card_c", "no", "refused")):
            with self.subTest(second):
                paper = self.paper(name, 20 + len(second))
                file, copy = paper.parent / "verdict.json", reviewed.copy_of(self.root, "verdicts", f"{record.read(paper)['file']['sha256']}.jsonl")
                self.save()
                self.ask(paper)
                kept = json.loads(file.read_text())
                other = {**kept, "person": [{**one, "words": "the other time", "says": second if one["question"] == "gaze" else "yes"} for one in kept["person"]]}
                reviewed.add(copy, json.dumps(other, ensure_ascii=False).encode())
                self.save()
                picture = [HERO, paper.parent.relative_to(self.root).as_posix() + f"/{name}.png"]
                self.no("run.sh restore u01|refused for gaze", references=picture)
                self.said("restore", "u01")
                now = verdict.decide(self.root, paper)
                self.assertEqual((now["state"], len(json.loads(file.read_text())["person"])), (state, 2 * len(kept["person"])))
                if state == "passed": self.buy(references=picture)
                else: self.no("refused for gaze", references=picture)

    def test_the_file_has_to_hold_what_the_copy_holds(self):
        """The reference's file is committed first, so only the copy knows that an answer is gone or was another."""
        for n, name in enumerate(("card_b", "card_c")):
            paper = self.paper(name, 2 + n)
            self.ask(paper)
            file = paper.parent / "verdict.json"
            kept = json.loads(file.read_text())
            other = {"person": [{**one, "words": "never said"} for one in kept["person"]]} if n else {"seen": {**kept["seen"], "figure": {**kept["seen"]["figure"], "note": "seen anew"}}}
            file.write_text(json.dumps({**kept, **other}))
            with self.subTest(name): self.no("something other", references=[HERO, f"art-src/units/u01/still/{name}/{name}.png"])
            file.write_text(json.dumps(kept))

    def test_a_history_that_cannot_be_read_stops(self):
        self.buy()
        real = subprocess.run
        def ill(words, *a, **k):
            if "log" in words: return subprocess.CompletedProcess(words, 128, b"", b"fatal: bad object")
            return real(words, *a, **k)
        with mock.patch.object(reviewed.subprocess, "run", ill):
            with self.assertRaisesRegex(Refused, "history of git.*git fsck"): reviewed.ever(self.root, "ledger.jsonl")
        self.assertEqual(reviewed.ever(self.home, "ledger.jsonl"), [])  # No git folder at all. main() refuses to buy there.

    def test_a_crash_between_the_copy_and_the_ledger(self):
        """The line stands in the copy only: resume knows nothing of it, restore brings it back, then resume ends it."""
        real = reviewed.add

        class Dead(BaseException): pass
        def add(path, line):
            real(path, line)
            if path.parent.name == "ledgers": raise Dead
        with mock.patch.object(reviewed, "add", add), self.assertRaises(Dead): self.run_job(self.job())
        self.no("run.sh restore u01")
        self.said("restore", "u01")
        self.no("run.sh resume")
        with self.assertRaisesRegex(Refused, "closed as unknown"): self.studio().resume(self.job())
        self.buy()
        self.assertEqual([e["status"] for e in self.studio().lines("u01").values()], ["unknown", "done"])

    def test_a_note_of_git_lfs_is_no_other_picture(self):
        out, about = self.buy()
        for paper in (out / "asset.json", self.root / HERO.replace("card_a.png", "asset.json")):
            file = paper.parent / record.read(paper)["file"]["name"]
            whole = file.read_bytes()
            self.save()
            file.write_text(NOTE % record.read(paper)["file"]["sha256"])
            with self.subTest(file.name):
                with self.assertRaisesRegex(Refused, "git lfs pull"): self.studio().run(self.job())
                with self.assertRaisesRegex(Refused, "git lfs pull"): verdict.decide(self.root, paper)
            file.write_bytes(whole)

    def test_a_rejected_clip_is_in_nobodys_way(self):
        folder = self.root / "art-src/units/u01/clips/idle/level-0-1"
        folder.mkdir(parents=True)
        (folder / "generated.mp4").write_bytes(b"no picture")
        record.write(folder, {"schema": "asset.v1", "kind": "clip", "unit": "u01", "action": "idle", "level": 0, "file": record.file_of(folder / "generated.mp4"), "ledger_status": "done", "cost": {"usd": 0}, "review": None})
        record.review(folder / "asset.json", "rejected", "reviewer", "it jumps")
        self.buy()


class Laid(Mistake):
    """F: a file laid into the folder of a request on its way is not the seller's."""
    def test_a_file_laid_by_hand_is_not_taken(self):
        self.fal = Broken()
        with self.assertRaises(JobFailed): self.run_job(self.job())
        out = self.root / "art-src/units/u01/paint/arts-draft/level-0-1"
        shutil.copy(self.root / HERO, out / "generated.png")
        self.fal.api = Painter.api.__get__(self.fal)
        with self.assertRaisesRegex(Refused, "not laid there by this tool.*run.sh resume"): self.studio().resume(self.job())
        (out / "generated.png").rename(self.home / "laid.png")
        out, about = self.studio().resume(self.job())
        self.assertNotEqual(about["file"]["sha256"], record.file_of(self.home / "laid.png")["sha256"])

    def test_a_crash_after_the_file_has_its_place(self):
        """Written down first, so the next run knows the file as the seller's and asks for nothing."""
        class Dead(BaseException): pass
        with mock.patch.object(Ledger, "commit", side_effect=Dead), self.assertRaises(Dead): self.run_job(self.job())
        paid = len(self.fal.paid)
        _, about = self.studio().resume(self.job())
        self.assertEqual((about["ledger_status"], len(self.fal.paid)), ("done", paid))


class Green(Mistake):
    """G: lines that could be taken out without a test noticing."""
    def test_a_picture_cut_out_of_a_refused_one(self):
        source = self.paper("card_b", 2)
        cut = self.picture("cut", 77, judged=False, references=["art-src/units/u01/still/card_b/card_b.png"])
        self.judge(self.root / cut.replace("cut.png", "asset.json"), CARD)
        self.buy(references=[cut])
        self.ask(source, hand_left="no")
        self.no("cut out of another picture .*was refused", references=[cut])

    def test_another_colour_profile_outside_the_spot(self):
        folder = self.root / "art-src/units/u01/x"
        folder.mkdir(parents=True)
        img = Image.new("RGB", (64, 64), (1, 2, 3))
        img.save(folder / "a.png"); img.save(folder / "b.png")
        about = {"references": [{"path": "art-src/units/u01/x/a.png", "sha256": record.file_of(folder / "a.png")["sha256"]}], "spot": [0, 0, 8, 8]}
        self.assertEqual(verdict._outside(self.root, about, folder / "b.png")[0], "fine")
        img.save(folder / "b.png", icc_profile=ImageCms.ImageCmsProfile(ImageCms.createProfile("sRGB")).tobytes())
        self.assertEqual(verdict._outside(self.root, about, folder / "b.png")[0], "no")

    def test_the_sizes_the_sellers_give(self):
        """What came so far, and what rounding to 16 or 32 pixels can make of a shape. One size less or another shape is still refused."""
        folder = self.root / "artifact"
        folder.mkdir()
        def came(size, asked, shape):
            Image.new("1", size).save(folder / "p.png")
            return verdict.not_ordered(folder / "asset.json", {"kind": "paint", "file": {"name": "p.png"}, "settings": {"resolution": asked, "shape": shape}})
        for size, asked, shape in (((2048, 2048), "2K", "1:1"), ((1776, 2368), "2K", "3:4"), ((1752, 2336), "2K", "3:4"), ((1536, 2048), "2K", "3:4"), ((2048, 2730), "2K", "3:4"), ((2048, 1152), "2K", "16:9"), ((1568, 672), "1K", "21:9"), ((672, 1568), "1K", "9:21")):
            with self.subTest(size): self.assertIsNone(came(size, asked, shape))
        for size, asked, shape in (((1024, 1024), "2K", "1:1"), ((2048, 2048), "1K", "1:1"), ((2048, 2048), "2K", "3:4"), ((1448, 1448), "2K", "3:4"), ((1600, 2240), "2K", "3:4")):
            with self.subTest(size): self.assertIn("was ordered", came(size, asked, shape))
