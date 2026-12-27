"""The purse: the money the person gave holds for every paid job, and what is paid for is what is asked for (T-152)."""
import io
import json
import re
import subprocess
from contextlib import redirect_stderr
from unittest import mock

from artjobs import JOBS, PROJECT, SETTINGS, __main__ as cli, models, purse
from artjobs.job import LIMITS, Studio
from artjobs.ledger import Ledger
from artjobs.pretend import PretendFal, PretendLab

from . import test_poses
from .test_jobs import MODEL
from .test_poses import EDIT, FIND, STILL

TEXT = "blackforestlabs/flux-3.1/text-to-image"
# How many pixels wide a picture of each size is, on the price pages.
WIDE = {"1K": 1024, "1.5K": 1536, "2K": 2048, "4K": 4096}


class Shut(PretendFal):
    """Any word to the seller fails the test, an upload too."""
    def api(self, *a, **k): raise AssertionError("something was sent")
    download = api


class ShutLab(PretendLab):
    def api(self, *a, **k): raise AssertionError("something was sent")
    download = api


class Purse(test_poses.Case):
    def picture(self, **more):
        return {"kind": "still", "unit": "u01", "name": "key_1", "prompt": "A short fighter in a red coat.", "references": [], "model": TEXT, "resolution": "1K", "shape": "auto", "level": 0, **more}

    def test_the_purse_holds(self):
        jobs = {"clip": self.job(action="ko"), "still": self.picture(), "pose": self.pose(trial=None), "lab": self.pose(trial=None, model=EDIT), "joints": {"kind": "joints", "unit": "u01", "name": "j", "still": STILL, "model": FIND, "level": 0}}
        for name, job in jobs.items():
            for is_open in (True, False):
                with self.subTest(name, trial_open=is_open), mock.patch.dict(LIMITS, {"trial_open": is_open}):
                    told = {**job, "trial": "a"} if is_open else job  # Closed, nobody names a trial. The limit stays.
                    studio = Studio(self.root, pretend=True, fal=Shut(), lab=ShutLab())
                    files = lambda: {p: p.read_bytes() for p in self.root.rglob("*") if p.is_file() and "locks" not in p.parts and p.suffix != ".lock"}
                    # Most of it went into another unit, and by a job that names no trial.
                    ledger = studio.ledger("u09")
                    ledger.path.unlink(missing_ok=True)
                    price = studio.plan(told)["usd"]
                    ledger.reserve({"jobDir": "clips/skill/level-0-1", "provider": "fal", "model": MODEL, "kind": "clip", "reservedUsd": round(LIMITS["usd_trial"] - price + 0.0001, 6)})
                    before = files()
                    self.refused(r"budget: .* Nothing was sent", studio.run, told)
                    self.assertEqual(files(), before)
                    # Exactly what is left may be spent.
                    ledger.path.unlink()
                    ledger.reserve({"jobDir": "clips/skill/level-0-1", "provider": "fal", "model": MODEL, "kind": "clip", "reservedUsd": round(LIMITS["usd_trial"] - price, 6)})
                    self.assertEqual(studio.plan(told)["usd"], price)
                    ledger.path.unlink()

    def test_the_limit_in_the_file_has_its_ruling(self):
        """The file as it is, not as a test has patched it. Whoever raises usd_trial alone sees this red, and no job runs."""
        limits = json.loads((JOBS / "settings.json").read_text(encoding="utf-8"))["limits"]
        purse.check(limits)
        for change, words in (({"usd_trial": 100000}, "More money needs a new ruling"), ({"usd_trial_ruling": None}, "names no ruling"), ({"usd_trial_ruling": "because I say so"}, "names no ruling"),
                              ({"usd_trial_ruling": "R9999"}, "is not in docs/RULINGS.md"), ({"usd_trial_ruling": "R66"}, "is not about money for art")):
            with self.subTest(change):
                self.refused(words, purse.check, {**limits, **change})
                with mock.patch.dict(LIMITS, change): self.refused(words, Studio(self.root, pretend=True, fal=Shut()).run, self.job())
        self.refused("names no ruling", purse.check, {k: v for k, v in limits.items() if k != "usd_trial_ruling"})
        purse.check({**limits, "usd_trial": 1})  # Less is always allowed.
        rows = self.root / "RULINGS.md"
        self.refused("cannot be read", purse.check, limits, rows)
        rows.write_text("| R89 | Money for art | All of it may be spent |\n")
        self.refused("exactly once", purse.check, {**limits, "usd_trial_ruling": "R89"}, rows)
        rows.write_text("| R89 | Money for art | There are 39 dollars of credit, before it were 200 dollars, at most 2 dollars per hero |\n")
        purse.check({"usd_trial": 39, "usd_trial_ruling": "R89"}, rows)
        self.refused("R89 gives 39 USD", purse.check, {"usd_trial": 39.01, "usd_trial_ruling": "R89"}, rows)
        rows.write_text("| R89 | Money for art | There are 39 dollars of credit, or 50 dollars of credit |\n")
        self.refused("exactly once", purse.check, {"usd_trial": 39, "usd_trial_ruling": "R89"}, rows)

    def test_a_newer_ruling_on_money_counts(self):
        """Less money, or more: whoever still names the old row is stopped, for even the smallest sum."""
        rows, old = self.root / "RULINGS.md", "| R89 | Money for art | There are 39 dollars of credit |\n"
        for newer in ("| R101 | Money for art | There are 5 dollars of credit |\n", "| R90 | Money for art (R89) | stopped |\n"):
            for text in (old + newer, newer + old):
                with self.subTest(text):
                    rows.write_text(text)
                    self.refused(f"{newer[2:6].strip()} stands too", purse.check, {"usd_trial": 1, "usd_trial_ruling": "R89"}, rows)
        # Written another way it is still a word on money: refused, never passed over.
        for newer in ("  | R101 | Money for art | stopped |", "| **R101** | Money for art | stopped |", "| R101 | **Money for art** | stopped |", "| `R101` | Art budget | stopped |", "|R 101| No more dollars for pictures | stopped |",
                      "| R101 | The purse is shut | stopped |", "| R101 | Pictures | From today 5 dollars of credit |", "| R101 | Pictures | At fal.ai no more than $5 |", "R101 | Money for art | stopped", "- R101: money for art is stopped",
                      "## R101 Money for art", "\t|\u00a0R101 | Money\u00a0for art | stopped |", "| <b>R101</b> | Spending | stopped |", "| r101 | Credit | stopped |", "| [R101](x.md) | Money for art | stopped |"):
            with self.subTest(newer):
                rows.write_text(old + newer + "\n")
                self.refused("R101 stands too", purse.check, {"usd_trial": 1, "usd_trial_ruling": "R89"}, rows)
        rows.write_text(old + "| **R89** | Money for art | There are 5 dollars of credit |\n")
        self.refused("stands there 2 times", purse.check, {"usd_trial": 1, "usd_trial_ruling": "R89"}, rows)
        rows.write_text("  | **R89** | **Money for art** | There are 39 dollars of credit |\n| R101 | Artists of the shop | R89 stays |\n")
        purse.check({"usd_trial": 39, "usd_trial_ruling": "R89"}, rows)
        rows.write_text(old + "| R101 | Money for art | There are 5 dollars of credit |\n| R102 | Colors | money for art is no title here |\n")
        purse.check({"usd_trial": 5, "usd_trial_ruling": "R101"}, rows)

    def test_no_other_folder_is_a_second_purse(self):
        """Another --root has a ledger of its own, which knows nothing of what was spent here."""
        path, said = self.root / "job.json", io.StringIO()
        path.write_text(json.dumps(self.job()))
        with redirect_stderr(said), mock.patch.object(Studio, "run", side_effect=AssertionError("it ran")): self.assertEqual(cli.outermost(["--root", str(self.root), "run", str(path), "--send"]), 1)
        self.assertIn("only the ledger of the project", said.getvalue())


class Joined(test_poses.Case):
    def test_two_branches_that_both_paid(self):
        """Joined by git itself with the .gitattributes of the project: no clash, no line lost, each one counted once."""
        there = self.root / "art-src/units/u09/ledger.jsonl"
        def git(*a): return subprocess.run(["git", "-c", "user.name=t", "-c", "user.email=t@example.invalid", "-c", "commit.gpgsign=false", "-c", "core.hooksPath=/dev/null", *a], cwd=self.root, check=True, capture_output=True, text=True).stdout
        def save(): git("add", ".gitattributes", str(there)); git("commit", "-qm", "x")
        ledger = Ledger(there.parent)
        def pay(name, usd):
            key = ledger.reserve({"jobDir": f"still/{name}/level-0-1", "provider": "fal", "model": TEXT, "kind": "still", "reservedUsd": usd})
            ledger.commit(key, "done")
            return key
        git("init", "-q", "-b", "main")
        (self.root / ".gitattributes").write_bytes((PROJECT / ".gitattributes").read_bytes())
        both = [pay("before", 1)]
        save()
        git("checkout", "-qb", "ours"); both.append(pay("ours", 2)); save()
        git("checkout", "-q", "main"); both.append(pay("theirs", 4)); save()
        git("checkout", "-qb", "third", "main"); both.append(pay("third", 8)); save()
        git("checkout", "-q", "ours"); git("merge", "-q", "main", "-m", "x"); both.append(pay("later", 16)); save()
        git("checkout", "-q", "third"); git("merge", "-q", "ours", "-m", "x")
        # Main took the same lines on another way, such as a squash: they come a second time.
        git("checkout", "-q", "main"); there.write_text(there.read_text() + "".join(l + "\n" for l in git("show", "ours:art-src/units/u09/ledger.jsonl").splitlines() if l not in there.read_text())); save()
        git("checkout", "-q", "third"); git("merge", "-q", "main", "-m", "x")
        self.assertNotIn("<<<<", there.read_text())
        found = ledger.entries()
        self.assertEqual((set(both), {"done"}), (set(found), {e["status"] for e in found.values()}))
        self.assertEqual(31, Studio(self.root).spent("u09"))


class PaidIsSent(test_poses.Case):
    def test_paid_size_is_sent_size(self):
        asked = 0
        for name, model in models.MODELS.items():
            if "path" in model: continue  # PixelLab: the picture itself is the size, and nothing is named.
            sizes = next(model[k] for k in ("usd_per_second", "usd_per_picture") if k in model) if "usd_per_million" not in model else model["tokens_most"]["image_out"]
            if "*" in sizes: continue  # One price for all.
            if model["kind"] == "still": self.assertEqual(set(sizes), set(model["sizes"]), name)
            told = [sizes[s] for s in sorted(sizes, key=lambda s: WIDE.get(s) or int(re.match(r"\d+", s).group()) * (1000 if s.lower().endswith("k") else 1))]
            self.assertEqual(told, sorted(told), f"{name}: a larger picture is never cheaper")
            for size in sizes:
                with self.subTest(name, size=size):
                    if model["kind"] == "clip": job = self.job(model=name, resolution=size, seconds=model["seconds"][0], action="idle")
                    elif "references" in model: job = self.pose(model=name, resolution=size)
                    else: job = {"kind": "still", "unit": "u01", "name": "key_1", "prompt": "A short fighter.", "references": [], "model": name, "resolution": size, "shape": "auto", "level": 0}
                    pictures = [self.root / test_poses.test_jobs.STILL] if model["kind"] == "clip" else [self.root / STILL] if "references" in model else []
                    kind = job.get("kind", "clip")
                    models.check(job, kind, "x", pictures, True)
                    sent = models.body(job, kind, "x", ["u"] * len(pictures), pictures, True)
                    said = sent["resolution" if kind == "clip" else model["size"]]
                    if isinstance(said, dict): self.assertEqual(said, {"width": WIDE[size], "height": WIDE[size]})
                    else: self.assertEqual(said.lower().removeprefix("auto_"), size.lower())
                    asked += 1
        self.assertGreater(asked, 25)

    def test_the_quality_that_is_paid_is_sent(self):
        """Where the price page speaks of quality, models.json says for which quality its numbers are, and that one is sent."""
        dear = [n for n in models.MODELS if "**quality**" in SETTINGS["prices"]["texts"][n]]
        self.assertTrue(dear)
        for name in dear:
            row = models.MODELS[name]
            self.assertEqual((row["priced_at"], row["fixed"]["quality"]), ({"quality": "high"}, "high"), name)
            for low in ({**row, "fixed": {**row["fixed"], "quality": "low"}}, {**row, "fixed": {k: v for k, v in row["fixed"].items() if k != "quality"}}):
                with mock.patch.dict(models.MODELS, {name: low}): self.refused("price .* is for quality high", Studio(self.root, pretend=True, fal=Shut()).run, self.pose(model=name))
            fal = PretendFal()
            self.studio(fal).run(self.pose(model=name, pose=f"p{len(name)}"))
            self.assertEqual((fal.sent[0]["quality"], fal.sent[0]["image_size"]), ("high", {"width": 2048, "height": 2048}))
