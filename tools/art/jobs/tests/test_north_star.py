"""What docs/ART_NORTH_STAR.md forbids is refused by the tool itself (T-170). Every test goes through the paid door, with the pretend
seller behind it: the real rules for keys, prices, terms, git and money are in force, and nothing can leave this machine."""
import io
import json
import multiprocessing
import os
import shutil
from unittest import mock

import numpy as np
from PIL import Image

from artjobs import JOBS, Refused, guard, models, purse, record
from artjobs.job import KINDS, JobFailed, Studio, load
from artjobs.pretend import PretendFal
from artjobs.provider import ProviderError

from .north import BRIEF, FAST, HANDS, HERO, NANO, SUN, TEXT, THING, Painter, World, checks, drawn, eye, figure, git, hand, leg, pages


class Star(World):
    # ---- 1

    def test_no_brief_no_picture(self):
        papers = self.root / "art-src/units/u01"
        whole = {p: p.read_bytes() for p in (papers / "brief/arts.json", papers / "mannequin/arts.json", papers / "mannequin/arts.png", papers / "mannequin/arts_pose.json")}

        def as_before():
            for p, data in whole.items(): p.write_bytes(data)
        # The brief: there, whole, and for this picture.
        (papers / "brief/arts.json").rename(self.home / "away"); self.no("brief: there is none"); as_before()
        for field in set(BRIEF) - {"unit", "step"}:
            self.brief(**{field: None}); self.no("not filled in: " + field)
        for change, words in (({"feeling": " "}, "feeling is empty"), ({"gaze": "us and the sword"}, "one point for both eyes"), ({"hands": {"left": "open and empty", "right": "holds the grip"}}, "open hand without a job"),
                              ({"legs": "whole"}, "a showcase is cut there"), ({"action": "She falls with a kick"}, "falling at the lens"), ({"action": "Her boot comes at the camera"}, "comes at the lens"), ({"who": "A fencer with crossed legs"}, "lets limbs cross"),
                              ({"camera": {"height": "far below", "tilt": 5}}, "camera has height"), ({"camera": {"height": "level", "tilt": 40}}, "camera has height"), ({"note": "x"}, "unknown: note"), ({"transformed": {"hair": "white"}}, "empty for every other picture")):
            self.brief(**change); self.no(words)
        self.brief(); self.put("art-src/units/u01/brief/arts.json", (papers / "brief/arts.json").read_text().replace('"step": "arts"', '"step": "true_arts"')); self.no("it is for u01 true_arts"); as_before()
        # The mannequin: there, sound by its numbers, of this hero and step, and grey.
        (papers / "mannequin/arts.json").rename(self.home / "away2"); self.no("mannequin of u01 arts: there is none"); as_before()
        long = [{**c, "value": 1.4, "to": 2} if c["check"] == "forearm to upper arm" else c for c in checks()]
        for more, words in (({"sound": False}, "not sound"), ({"checks": []}, "not sound"), ({"checks": long}, "forearm to upper arm L is 1.4"), ({"checks": [c for c in checks() if c["check"] != "hand to face"]}, "hand to face was not measured"),
                            ({"checks": [{**c, "who": "L"} for c in checks()]}, "on both sides"), ({"hero": "u02"}, "body of u02"), ({"called": "True Arts"}, "posed for True Arts"), ({"img": drawn(1)}, "has colours")):
            self.body(**more); self.no(words)
        as_before(); drawn(51, grey=True).save(papers / "mannequin/arts.png"); self.no("not the file that was measured")
        as_before(); (papers / "mannequin/arts_pose.json").write_text("{}"); self.no("not the file that was measured")
        # A new one that is sound, but the person never saw it.
        self.body(seed=52); self.no("the person has not seen this one"); as_before()
        # The yes: on main and nowhere else. No job brings its own.
        said = self.root / "art-src/yes/u01-arts-2026-12-27.json"
        git(self.root, "rm", "-q", said.relative_to(self.root).as_posix()); self.publish()
        self.no("has not said yes")
        self.yes(); self.no("has not said yes")  # Written here and committed here, but not on main.
        for field in ("yes", "usd", "limits", "own_way", "pretend"): self.no("unknown fields", self.job(**{field: 1}))
        self.publish()
        self.buy()
        self.assertEqual(len(self.fal.sent), 1)
        # Used up by the ledger. Another yes of the same day is no second one.
        git(self.root, "switch", "-q", "work"); self.yes(usd=.02); self.publish()
        self.no(r"the person's yes.*0.02 USD")

    def test_no_job_goes_around_the_way(self):
        """Any other kind of job is a picture without a brief. It opens only by a change in north_star.json, on main."""
        self.assertEqual(json.loads((JOBS / "north_star.json").read_text())["own_way"], ["still"])  # R116, and that only for what test_sheets.py holds.
        examples = {json.loads(p.read_text()).get("kind", "clip"): p for p in sorted((JOBS / "examples").glob("*.json"))}
        still = {"kind": "still", "unit": "u01", "name": "key_9", "prompt": "A fencer", "model": TEXT, "resolution": "1K", "trial": "a"}
        jobs = {"clip": json.loads(examples["clip"].read_text()), "still": still,
                "pose": {"kind": "pose", "unit": "u01", "action": "arts", "pose": "p", "still": HERO, "change": "x", "model": NANO, "trial": "a"},
                "repair": {"kind": "repair", "unit": "u01", "action": "arts", "pose": "p", "picture": HERO, "boxes": [[0, 0, 512, 512]], "change": "x", "model": NANO, "trial": "a"},
                "pixels": {"kind": "pixels", "unit": "u01", "action": "arts", "pose": "p", "picture": HERO, "still": HERO, "model": "pixellab/image-to-pixelart-pro-flash", "trial": "a"},
                "joints": {"kind": "joints", "unit": "u01", "name": "j", "still": HERO, "model": "pixellab/estimate-skeleton", "trial": "a"}}
        self.assertEqual(set(jobs) | {"paint"}, set(KINDS))
        for kind, job in jobs.items():
            with self.subTest(kind): self.no("is not bought any more", job)

    def test_only_the_reviewed_tool_buys(self):
        for path in ("tools/art/jobs/north_star.json", "tools/art/jobs/artjobs/gate.py", "tools/art/judge/rules.json", "docs/RULINGS.md"):
            git(self.root, "switch", "-q", "work")
            file = self.root / path
            old = file.read_bytes()
            file.write_bytes(old + b" ")
            if path != "docs/RULINGS.md": self.publish()  # Now main holds another one than the tool that runs.
            self.no("the one on main")
            file.write_bytes(old); self.publish()
        (self.home / "main.git").rename(self.home / "gone.git")
        self.no("main could not be read")

    def test_main_is_the_one_on_github(self):
        """A main of one's own, with a yes in it, is one line in a file git never shows to anybody."""
        with open(JOBS / "north_star.json") as f: known = json.load(f)["main"]
        for good in ("https://github.com/Confluence-mgmt/Gacha-RPG", "https://github.com/Confluence-mgmt/Gacha-RPG.git", "git@github.com:Confluence-mgmt/Gacha-RPG.git", "ssh://git@github.com/Confluence-mgmt/Gacha-RPG"): self.assertRegex(good, f"^(?:{known})$")
        for bad in ("/tmp/Confluence-mgmt/Gacha-RPG", "file:///tmp/Confluence-mgmt/Gacha-RPG", "https://github.com/somebody/Gacha-RPG", "http://local_proxy@127.0.0.1:41000/git/Confluence-mgmt/Gacha-RPG", "https://github.com.example.com/Confluence-mgmt/Gacha-RPG", "http://github.com/Confluence-mgmt/Gacha-RPG", "../Confluence-mgmt/Gacha-RPG"): self.assertNotRegex(bad, f"^(?:{known})$")
        shutil.copytree(self.home / "main.git", self.home / "mine.git")
        git(self.root, "remote", "set-url", "origin", str(self.home / "mine.git"))
        self.no("origin is not our project")
        git(self.root, "remote", "set-url", "origin", str(self.home / "main.git"))
        git(self.root, "config", f"url.{self.home}/mine.git.insteadOf", str(self.home / "main.git"))
        self.no("origin is not our project")

    def test_what_decided_is_committed(self):
        self.assertTrue(self.root.joinpath("art-src/units/u01/brief/arts.json").exists())
        self.save()
        self.brief(who="A tall fencer in a long red coat")
        with self.assertRaisesRegex(Refused, "not committed as it is here"): self.studio().run(self.job())
        self.assertEqual(self.fal.sent, [])

    # ---- 2

    def test_the_limit_of_one_picture(self):
        for n in range(8): self.buy()
        self.no("8 of 8 drafts are used up")
        for more in ({"step": "ARTS"}, {"step": "arts "}, {"step": "Arts"}, {"unit": "U01"}, {"step": "art_s"}, {"step": "arts_2"}): self.no("", self.job(**more))
        self.no("unknown fields: name", self.job(name="another"))
        self.brief(who="Quite another fencer in a green coat"); self.no("8 of 8 drafts")  # Other words, the same purse.
        self.brief()
        for n in range(4): self.buy("final", seen={"figure": figure(largest_hand=("left", "right")[n % 2], at_you=["foot"]) if n < 1 else figure(legs_cross=True) if n < 2 else figure(underside=True) if n < 3 else figure(idle_open_hands=1)})
        self.no("4 of 4 finals are used up", stage="final")
        self.assertEqual(len(self.fal.sent), 12)

    def test_two_ideas(self):
        self.buy()
        self.brief(who="  a TALL fencer, in a short red coat!"); self.buy()  # Spelling makes no new idea.
        self.brief(who="A small fencer in a blue coat"); self.buy()
        self.brief(who="An old fencer in a white coat"); self.no("2 of 2 ideas are used up")
        self.brief(); self.buy()
        self.body(seed=77); self.yes(seen=[guard.sha256(self.root / "art-src/units/u01/mannequin/arts.png")]); self.publish()
        self.no("2 of 2 ideas are used up")  # Another body is another idea too.

    def test_the_dollar_holds(self):
        self.yes(usd=1000); self.publish(); git(self.root, "switch", "-q", "work")
        self.buy()
        ledger = self.studio().ledger("u01")
        ledger.reserve({"jobDir": "paint/arts-draft/level-0-2", "model": FAST, "kind": "paint", "step": "arts", "stage": "draft", "idea": "x", "reservedUsd": .98})
        number = [k for k, v in ledger.entries().items() if v["status"] == "reserved"][0]
        ledger.commit(number, "unknown", outcome="closed", why="lost")
        self.no(r"used 1.00 of 1.00 USD|used 0.9\d+ of 1.00 USD|used 1.\d+ of 1.00")

    def test_a_deleted_ledger_frees_nothing(self):
        self.buy(judged=False)
        self.save()
        (self.root / "art-src/units/u01/ledger.jsonl").unlink()
        shutil.rmtree(self.root / "art-src/units/u01/paint")
        with self.assertRaisesRegex(Refused, "was bought and is not in this folder"): self.studio().run(self.job())

    def test_a_line_taken_out_before_the_commit_frees_nothing(self):
        """Bought, disliked, and every trace in the folder removed before anything was committed."""
        self.save()
        out, _ = self.studio().run(self.job())
        (self.root / "art-src/units/u01/ledger.jsonl").unlink()
        shutil.rmtree(self.root / "art-src/units/u01/paint")
        with self.assertRaisesRegex(Refused, "was bought and is not in this folder"): self.studio().run(self.job())
        self.assertGreater(self.studio().elsewhere(), 0)  # The purse knows it too.
        self.assertEqual(len(self.fal.sent), 1)

    def test_a_changed_line_is_seen(self):
        self.buy()
        ledger = self.root / "art-src/units/u01/ledger.jsonl"
        whole = ledger.read_text()
        for old, new in (('"step": "arts"', '"step": "banner"'), ('"reservedUsd": 0.015', '"reservedUsd": 0'), ('"stage": "draft"', '"stage": "final"')):
            self.assertIn(old, whole)
            ledger.write_text(whole.replace(old, new)); self.no("another folder or the history of git says something else")

    def test_another_work_folder_is_no_second_purse(self):
        self.buy(judged=False)
        git(self.root, "worktree", "add", "-q", "-b", "other", str(self.home / "other"), "main")
        studio = Studio(self.home / "other", fal=self.fal, get=pages)
        with self.assertRaisesRegex(Refused, "was bought and is not in this folder"): studio.run(self.job())
        self.assertEqual(len(self.fal.sent), 1)

    def test_two_at_once_are_one_too_many(self):
        """Seven drafts are there. Two processes ask for the eighth at the same moment."""
        for n in range(7): self.buy()
        self.save()
        gate, said = multiprocessing.get_context("fork").Barrier(2), multiprocessing.get_context("fork").Queue()

        def one():
            fal = Painter()
            gate.wait()
            try: Studio(self.root, fal=fal, get=pages).run(self.job()); said.put(("bought", len(fal.sent)))
            except Refused as e: said.put((str(e)[:80], len(fal.sent)))
        both = [multiprocessing.get_context("fork").Process(target=one) for _ in range(2)]
        for p in both: p.start()
        got = [said.get(timeout=60) for _ in both]
        for p in both: p.join()
        self.assertEqual(sorted(n for _, n in got), [0, 1], got)
        self.assertEqual(len(self.studio().ledger("u01").entries()), 8)

    def test_one_at_a_time_and_judged(self):
        self.buy(judged=False)
        self.no("nobody has looked at this picture yet")

    def test_the_same_fault_twice_goes_back_to_the_brief(self):
        for n in range(2): self.buy(seen={"figure": figure(legs_cross=True)})
        self.no("the same fault came 2 times with this brief: legs")

    def test_a_final_needs_a_draft_that_stood_up(self):
        self.no("no draft of this brief", stage="final")
        self.buy(seen={"figure": figure(legs_cross=True)})
        self.no("no draft of this brief", stage="final")
        self.buy(); self.buy("final")

    def test_a_picture_that_passed_is_the_end(self):
        self.buy()
        out, _ = self.buy("final")
        self.ask(out / "asset.json")
        self.no("has its picture already", stage="final")

    # ---- 3

    def test_no_fault_is_handed_on(self):
        self.no("nobody has looked at this picture yet", references=[self.picture("card_b", 2, judged=False)])
        record.review(self.root / "art-src/units/u01/still/card_b/asset.json", "approved", "founder", "good")  # One word for all is no verdict.
        self.no("nobody has looked at this picture yet", references=["art-src/units/u01/still/card_b/card_b.png"])
        self.look(self.root / "art-src/units/u01/still/card_b/asset.json", shows={"legs": "thigh", "one_side": BRIEF["one_side"], "eye_hue": 223})
        self.no("has not passed: the person has not answered", references=["art-src/units/u01/still/card_b/card_b.png"])
        self.ask(self.root / "art-src/units/u01/still/card_b/asset.json", hand_left="no")
        self.no("has not passed: refused for hand_left", references=["art-src/units/u01/still/card_b/card_b.png"])
        self.no("1 to 3 pictures of the hero", references=[])
        self.no("goes along twice", references=[HERO, HERO])
        # Another hero, also under this one's name.
        self.no("shows u02", references=[self.picture("card_c", 3, unit="u02")])
        self.no("shows u10", references=[self.picture("key_u10", 4)])
        # A finished picture of this very step is never painted again as a whole, also not one from before.
        self.no("never painted again as a whole", references=[self.picture("showcase_arts_7", 5)])
        self.buy()
        out, about = self.buy("final", seen={"hand_left": hand(6)})
        mine = (out / about["file"]["name"]).relative_to(self.root).as_posix()
        self.no("never painted again as a whole", stage="final", references=[mine])
        with Image.open(out / about["file"]["name"]) as img: smaller = img.resize((400, 400))
        self.no("never painted again as a whole", stage="final", references=[self.picture("card_d", 0, img=smaller, judged=False)])

    def test_never_the_refused_pictures(self):
        """The list of the ticket, by bytes, by name, and saved in another way."""
        listed = {n["name"] for n in json.loads((JOBS / "north_star.json").read_text())["never"]}
        self.assertLessEqual({"fall_nano", "sheet_b", "fall_flux", "sheet_d", "key_2b", "showcase_super_3", "showcase_super_7", "showcase_super_8", "showcase_super_9", "showcase_true_3"}, listed)
        from artjobs import gate
        bad = drawn(9)
        entry = {"name": "showcase_super_9", "look": np.packbits(gate.look(bad)).tobytes().hex(), "why": "legs", "sha256": "0" * 64}
        with mock.patch.dict(gate.NORTH, {"never": [entry]}):
            for name, img in (("card_same", bad), ("card_small", bad.resize((300, 300))), ("card_mirror", bad.transpose(Image.Transpose.FLIP_LEFT_RIGHT)), ("card_bright", bad.point(lambda v: min(255, int(v * 1.1))))):
                with self.subTest(name): self.no("is showcase_super_9 once more", references=[self.picture(name, 0, img=img, judged=False)])
            self.no("is showcase_super_9, which was refused", references=[self.picture("showcase_super_9", 10, judged=False)])
            # Cut out of it by a script of ours: the record says so.
            source = self.picture("card_e", 0, img=bad, judged=False)
            self.no("cut out of another picture", references=[self.picture("card_f", 0, img=drawn(11), references=[source])])
            # And not as the grey body either.
            self.body(img=bad.convert("L").convert("RGB")); self.yes(); self.publish()
            self.no("mannequin: .* once more")
        for sha in (n["sha256"] for n in gate.NORTH["never"]): self.assertRegex(sha, r"^[0-9a-f]{64}$")

    def test_every_step_of_a_hero_can_be_bought(self):
        """Also the two whose names are names of abilities, and each of their pictures may go along to another step."""
        whole = self.picture("card_w", 77, judged=False)  # An older one with its whole figure, by its own card.
        self.look((self.root / whole).parent / "asset.json", {"legs": "whole", "one_side": BRIEF["one_side"], "eye_hue": 223}, {"leg": {"left": [200, 350, 50, 150], "right": [270, 350, 50, 150]}}, leg_left=leg(), leg_right=leg())
        self.ask((self.root / whole).parent / "asset.json")
        for n, step in enumerate(("true_arts", "super_arts", "key_art", "portrait", "banner")):
            self.brief(step=step, **({"transformed": {"hair": "white flames"}} if step == "super_arts" else {"legs": "whole"} if step == "key_art" else {})); self.body(step=step, seed=60 + n); self.yes(step=step); self.publish()
            out, about = self.run_job(self.job(step=step, **({"references": [whole]} if step == "key_art" else {})))
            self.assertEqual((about["step"], about["idea"] != "", len(about["references"])), (step, True, 1))
            if step == "true_arts":
                self.look(out / "asset.json"); self.ask(out / "asset.json")
                mine = (out / about["file"]["name"]).relative_to(self.root).as_posix()
            elif step == "super_arts":
                self.assertIn("but: hair: white flames", about["prompt"])
                self.look(out / "asset.json")
                self.run_job(self.job(step=step, references=[HERO, mine]))

    def test_one_body_for_one_picture(self):
        self.buy()
        self.brief(step="portrait"); self.body(step="portrait"); self.yes(step="portrait"); self.publish()
        self.no("the same picture was used for u01 arts", step="portrait")

    def test_a_link_brings_no_foreign_verdict(self):
        bad = self.root / self.picture("card_x", 5, judged=False)
        link = (self.root / HERO).parent / "x.png"
        link.symlink_to(bad)
        self.no("nobody has looked at this picture yet", references=[link.relative_to(self.root).as_posix()])
        shutil.rmtree(link.parent.parent / "card_y", ignore_errors=True)
        (link.parent.parent / "card_y").symlink_to(bad.parent)
        self.no("nobody has looked at this picture yet", references=["art-src/units/u01/still/card_y/card_x.png"])

    def test_a_draft_goes_along_only_when_it_passed(self):
        out, about = self.buy()
        mine = (out / about["file"]["name"]).relative_to(self.root).as_posix()
        self.no("has not passed", stage="final", references=[HERO, mine])
        self.ask(out / "asset.json")
        self.no("never to another draft", references=[HERO, mine])
        self.buy("final", references=[HERO, mine])
        self.assertEqual(len(self.fal.sent[-1]["image_urls"]), 3)
        self.assertIn("Picture 3 is the draft", self.fal.sent[-1]["prompt"])

    # ---- 4

    def test_nothing_outside_the_mask(self):
        self.buy()
        out, about = self.buy("final", seen={"hand_left": hand(6)})
        file = out / about["file"]["name"]
        mine, old = file.relative_to(self.root).as_posix(), np.asarray(Image.open(file).convert("RGB")).copy()
        for more, words in (({"part": "hand_right", "picture": mine}, "is not to be repaired"), ({"part": "figure", "picture": mine}, "is not to be repaired"), ({"picture": mine}, "names its picture and the one part"), ({"part": "hand_left", "picture": HERO}, "was not bought for u01 arts"),
                            ({"part": "hand_left", "picture": mine, "boxes": [[0, 0, 2048, 2048]]}, "unknown fields: boxes"), ({"part": "hand_left", "picture": mine, "references": [HERO]}, "takes no references")):
            self.no(words, self.job("repair", **more))
        mended, now = self.buy("repair", part="hand_left", picture=mine)
        new = np.asarray(Image.open(mended / now["file"]["name"]).convert("RGB"))
        x, y, w, h = now["spot"]
        inside = np.zeros(old.shape[:2], bool); inside[y:y + h, x:x + w] = True
        self.assertTrue((new[~inside] == old[~inside]).all())
        from artjobs import mend
        fx, fy, fw, fh = mend.frame_of((2048, 2048), now["spot"])
        with Image.open(mended / "painted-patch.png") as img: patch = np.asarray(img.convert("RGB").resize((fw, fh), Image.Resampling.LANCZOS))
        middle = (slice(y + 8, y + h - 8), slice(x + 8, x + w - 8))
        self.assertTrue((new[middle] == patch[middle[0].start - fy:middle[0].stop - fy, middle[1].start - fx:middle[1].stop - fx]).all())  # Inside it is what was painted.
        self.assertTrue((new[inside] != old[inside]).any())
        self.assertEqual(now["file"]["name"], "generated.png")
        hx, hy, hw, hh = (4 * n for n in HANDS["left"])
        self.assertTrue(x <= hx and y <= hy and x + w >= hx + hw and y + h >= hy + hh and w * h < .08 * 2048 * 2048)
        # What went out: the spot with its surroundings, enlarged, and a mask of the same size. Never the whole picture.
        sent = self.fal.sent[-1]
        part, mask = (Image.open(io.BytesIO(self.fal.uploads[u])) for u in (sent["image_urls"][0], sent["mask_url"]))
        self.assertEqual((len(sent["image_urls"]), part.size, min(part.size) >= 1024), (1, mask.size, True))
        self.assertLess(np.asarray(mask.convert("L")).mean() / 255, .5)
        self.assertTrue((mended / "painted-patch.png").is_file())  # What the seller really sent is kept.
        # Somebody changes one pixel elsewhere afterwards: the look at it says no.
        from artjobs import verdict
        self.assertEqual(verdict.decide(self.root, mended / "asset.json")["rules"]["outside"][0], "fine")
        # One repair, once.
        self.no("1 of 1 repair are used up|1 of 1 repair ", self.job("repair", part="hand_left", picture=mine))

    def test_a_wrong_limb_is_thrown_away(self):
        self.buy()
        out, about = self.buy("final", seen={"figure": figure(legs_cross=True), "hand_left": hand(6)})
        mine = (out / about["file"]["name"]).relative_to(self.root).as_posix()
        self.no("Anything else is thrown away", self.job("repair", part="hand_left", picture=mine))

    def test_a_box_over_everything_is_no_spot(self):
        self.buy()
        out, about = self.run_job(self.job("final"))
        with self.assertRaisesRegex(Refused, "more than a quarter"): self.look(out / "asset.json", boxes={"hand": {**HANDS, "left": [0, 0, 512, 512]}})
        self.look(out / "asset.json", boxes={"hand": {**HANDS, "left": [100, 200, 200, 200]}}, hand_left=hand(6))
        self.no("of the picture, at most 8%", self.job("repair", part="hand_left", picture=(out / about["file"]["name"]).relative_to(self.root).as_posix()))

    # ---- 5

    def test_what_is_sent(self):
        self.assertIn(FAST, models.MODELS)
        seen = []
        test = self

        class Watch(Painter):
            """Looks at the ledger on the disk at every word to the seller after the paid one."""
            def api(self, method, url, key, body=None, headers=None, **more):
                if method == "POST" and "queue.fal.run" in url: seen.append(("sent", headers, [e.get("requestId") for e in test.lines()]))
                elif "/requests/" in url: seen.append(("asked", None, [e.get("requestId") for e in test.lines()]))
                return super().api(method, url, key, body, headers=headers, **more)
        self.fal = Watch()
        self.buy()
        self.buy("final"); self.buy("final", model=SUN, seen={"hand_left": hand(5)})
        draft, nano, sun = self.fal.sent
        self.assertEqual((draft["model"], draft["resolution"], draft["output_format"], draft["aspect_ratio"], draft["enable_prompt_expansion"]), (FAST, "1k", "png", "1:1", False))
        self.assertEqual((nano["resolution"], nano["output_format"], nano["aspect_ratio"], nano["num_images"]), ("2K", "png", "1:1", 1))
        self.assertEqual((sun["image_size"], sun["quality"], sun["output_format"], sun["num_images"]), ({"width": 2048, "height": 2048}, "high", "png", 1))
        for n, (what, headers, numbers) in enumerate(seen):
            if what == "sent": self.assertEqual(headers["x-app-fal-disable-fallback"], "true")
            else: self.assertNotIn(None, numbers, n)  # The number stands on the disk before anything else is said.
        # The mannequin first, then the hero. The words come from the brief, whole.
        self.assertEqual(self.fal.uploads[draft["image_urls"][0]], (self.root / "art-src/units/u01/mannequin/arts.png").read_bytes())
        self.assertEqual(self.fal.uploads[draft["image_urls"][1]], (self.root / HERO).read_bytes())
        for words in ("Picture 1 shows pose, framing and proportions only: copy them exactly.", "Picture 2 shows who this is: same face, same body, same clothes and weapon.", "Cut at the middle of the thighs.",
                      "The hand at the left of the picture rests on her hip.", "Both eyes look at us. Blue eyes, the same in both.", "one light from the left", "Flat warm red background, nothing else."): self.assertIn(words, draft["prompt"])
        # Other models and sizes are not for this step.
        for more in ({"model": NANO, "resolution": "2K"}, {"resolution": "4K"}, {"model": "openai/gpt-image-2.6/flare/edit"}, {"model": "blackforestlabs/flux-3.1/edit-image"}): self.no("a draft is painted by", self.job(**more))

    def test_what_is_sent_is_named_or_not_sent(self):
        """A list of models that forgot size, quality or PNG sends nothing."""
        self.buy()
        for model, field in ((SUN, "output_format"), (SUN, "quality"), (NANO, "output_format")):
            with mock.patch.dict(models.MODELS[model], {"fixed": {k: v for k, v in models.MODELS[model]["fixed"].items() if k != field}}): self.no("PNG is not asked for|quality|price of", stage="final", model=model)

    def lines(self): return self.studio().ledger("u01").entries().values()

    def test_a_break_never_pays_twice(self):
        """After the paid word the line breaks. The number is on the disk, the next run is refused, resume fetches it for nothing."""
        class Broken(Painter):
            broken = True
            def api(self, method, url, key, *a, **k):
                if self.broken and "/requests/" in url: raise ProviderError("no answer", code="no_answer")
                return super().api(method, url, key, *a, **k)
        self.fal = Broken()
        with self.assertRaises(JobFailed): self.run_job(self.job())
        self.assertIn(list(self.lines())[0]["requestId"], self.fal.jobs)
        self.no("has not come back yet")
        self.fal.broken = False
        self.studio().resume(self.job())
        self.assertEqual(([e["status"] for e in self.lines()], len(self.fal.sent)), (["done"], 1))

    # ---- 6

    def test_the_rule_decides(self):
        from artjobs import verdict
        out, about = self.buy(judged=False)
        paper, file = out / "asset.json", out / "verdict.json"
        # What the observers say never holds a judgement, and a file with one is not read.
        for words in ("good", {"result": "good"}, [], {}):
            with self.assertRaises(Refused): self.look(paper, eyes_left=words) if words != {"result": "good"} else self.look(paper, result="good")
        now = self.look(paper)
        self.assertEqual((now["state"], "gaze" in now["open"], "whole" in now["open"]), ("open", True, True))  # All fine releases nothing.
        kept = json.loads(file.read_text())
        for more in ({"result": "good"}, {"state": "passed"}, {"verdict": "fine"}):
            file.write_text(json.dumps({**kept, **more}))
            with self.assertRaisesRegex(Refused, "never written down by hand"): verdict.decide(self.root, paper)
        file.write_text(json.dumps(kept))
        with self.assertRaisesRegex(Refused, "not approved by hand"): record.review(paper, "approved", "founder", "good")
        with self.assertRaisesRegex(Refused, "judged once"): self.look(paper)
        # Each thing that can be seen, and what follows.
        for n, (seen, part) in enumerate((({"eyes_left": eye(20)}, "gaze"), ({"hand_left": hand(6)}, "hand_left"), ({"hand_right": hand(3)}, "hand_right"), ({"figure": figure(hand_to=[130, 500])}, "hand_size"), ({"figure": figure(legs_cross=True)}, "legs"), ({"figure": figure(at_you=["left foot"])}, "at_you"),
                           ({"figure": figure(underside=True)}, "underside"), ({"figure": figure(idle_open_hands=1)}, "open_hands"), ({"figure": figure(sole=[250, 500])}, "cut"), ({"figure": figure(things={"plate": "left"})}, "side_plate"))):
            with self.subTest(part):
                other = (self.root / self.picture(f"seen_{part}", 200 + n, judged=False)).parent / "asset.json"
                now = self.look(other, {"legs": "thigh", "one_side": BRIEF["one_side"], "eye_hue": 223}, **seen)
                self.assertEqual((now["state"], now["nos"]), ("refused", [part]))
                with self.assertRaisesRegex(Refused, "refused already"): verdict.answer(self.root, other, "1 fine", "good", "2026-12-27")  # Nobody says yes over a no.
        # The person: one part after the other, the whole picture last, and one no is enough.
        with self.assertRaisesRegex(Refused, "no sheet"): verdict.answer(self.root, paper, "1 fine", "good", "2026-12-27")
        asked = list(verdict.decide(self.root, paper)["asked"])
        self.assertEqual(asked, ["gaze", "eye_colour", "hand_left", "forearm_left", "hand_right", "forearm_right", "side_plate", "legs", "whole"])
        self.assertEqual([n["question"] for n in verdict.sheet(self.root, paper, self.home / "sheet")], asked)
        for says in ("all fine", "fine", "1 fine 2 fine", " ".join(f"{n} fine" for n in range(1, 9))):
            with self.assertRaisesRegex(Refused, "a word for every number"): verdict.answer(self.root, paper, says, "good", "2026-12-27")
        self.assertEqual(verdict.decide(self.root, paper)["person"], {})  # Not one of them was written down.
        self.assertEqual(verdict.answer(self.root, paper, " ".join(f"{n} fine" for n in range(1, 10)), "good", "2026-12-27")["state"], "passed")
        # It holds for these bytes only.
        (out / about["file"]["name"]).write_bytes((self.root / HERO).read_bytes())
        with self.assertRaisesRegex(Refused, "another picture"): verdict.decide(self.root, paper)

    def test_the_rule_decides_once(self):
        """The observers' answers thrown away, and asked again until they fit."""
        out, _ = self.buy(seen={"figure": figure(legs_cross=True)})
        self.save()
        kept = json.loads((out / "verdict.json").read_text())
        (out / "verdict.json").unlink()
        with self.assertRaisesRegex(Refused, "judged once"): self.look(out / "asset.json")
        kept["seen"]["figure"]["legs_cross"] = False
        (out / "verdict.json").write_text(json.dumps(kept))
        self.no("other than when it was first written")

    def test_no_question_is_left_out(self):
        """An older picture says itself what is on it. The parts the brief names cannot be left out there."""
        for name, seed, shows in (("card_g", 21, {"legs": "thigh", "one_side": {}, "eye_hue": 223}), ("card_h", 22, {"legs": "thigh", "one_side": BRIEF["one_side"], "eye_hue": 100})):
            path = self.picture(name, seed, judged=False)
            self.look(self.root / path.replace(f"{name}.png", "asset.json"), shows, {} if shows["one_side"] else {"thing": {}})
            self.no("was judged by another card", references=[path])

    def test_the_script_measures_the_eyes_itself(self):
        self.fal = Painter(hue="green")
        out, _ = self.run_job(self.job())
        self.assertEqual(self.look(out / "asset.json")["nos"], ["eye_colour"])

    # ---- a picture without a figure

    def thing(self, **more): return self.job(**{"unit": "menu", "step": "gate", "references": [], "model": TEXT, **more})

    def test_a_thing_is_no_way_around(self):
        self.brief("menu", "gate", THING); self.no("has not said yes", self.thing())
        self.yes("menu", "gate", shows="thing"); self.publish(); git(self.root, "switch", "-q", "work")
        # A hero does not become a thing by a word in the job, and a thing with a figure in its brief is none.
        self.no("unknown fields: figure", self.job(figure=False))
        self.no("the brief", self.job(step="gate")) if False else self.no("a figure has arts", self.job(step="gate"))
        for change in ({"what": "A knight in a bronze gate"}, {"what": "A bronze w o m a n"}, {"what": "The statue of a goddess"}, {"form": "A duellist, cast in bronze"}, {"form": "Two hands hold a ring"}, {"use": "Kaeda stands before it"}): self.brief("menu", "gate", THING, **change); self.no("speaks of a figure|single letters", self.thing())
        self.brief("menu", "gate", THING)
        self.no("comes from a picture of a figure", self.thing(references=[HERO], model=FAST))
        self.no("neither a hero", self.thing(unit="people"))
        out, about = self.run_job(self.thing())
        self.assertNotIn("Picture 1 shows pose", about["prompt"])
        # And then somebody looks whether a person is in it after all. That closes the step for good.
        from artjobs import verdict
        with self.assertRaisesRegex(Refused, "name exactly: thing"): verdict.write(self.root, out / "asset.json", {}, {"figure": figure()})
        now = verdict.write(self.root, out / "asset.json", {}, {"thing": {"people": 1, "faces": 0, "hands": 0, "eyes": 0}})
        self.assertEqual(now["state"], "refused")
        self.no("a figure was seen in a picture of a thing", self.thing())
        # The person said yes to a figure: a thing is not bought with it, and the other way round.
        self.yes("menu", "gate", shows="figure", seen=["0" * 64]); self.publish()
        self.no("yes to a figure", self.thing())


class Purses(World):
    def test_an_odd_row_in_the_rulings_stops_everything(self):
        head = "| # | About | Ruling and reason | From |\n|---|---|---|---|\n| R89 | Money for art | 39 dollars of credit | founder |\n"
        limits = {"usd_trial": 39, "usd_trial_ruling": "R89"}
        path = self.home / "rulings.md"

        def of(more): path.write_text(head + more); return lambda: purse.check(limits, path)
        of("| R90 | Artists of the shop | R89 stays | x |\n")()
        for row in ("| R-101 | Pictures only | x | y |", "| 101 | No more | x | y |", "| | Stop | x | y |", "| R101a | Stop | x | y |", "| Ruling 101 | Stop | x | y |", "| R 1O1 | Stop | x | y |"):
            with self.subTest(row), self.assertRaisesRegex(Refused, "not R<number>|stands too"): of(row + "\n")()
        for title in ("Pictures only", "What we buy", "Nothing is bought", "One purchase", "Who may pay", "Paid work"):
            with self.subTest(title), self.assertRaisesRegex(Refused, "R101 stands too"): of(f"| R101 | {title} | x | y |\n")()
        for odd in ("39", float("nan"), None, True, -1):
            with self.subTest(odd), self.assertRaisesRegex(Refused, "must be a number"): purse.check({**limits, "usd_trial": odd}, path if of("") else path)
