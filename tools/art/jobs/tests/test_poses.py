"""Key poses from both sellers (T-094). Every test runs the real code against pretend sellers, without a connection."""
import io
import json
import os
import re
import zlib
from contextlib import redirect_stderr, redirect_stdout
from datetime import datetime, timedelta
from unittest import mock
from urllib import request

import cv2
import numpy as np
from PIL import Image

from artjobs import JOBS, SETTINGS, __main__ as cli, guard, models, provider, record, stills, terms
from artjobs.job import JobFailed, Studio, load
from artjobs.pretend import KEY, PretendFal, PretendLab, pixel_figure
from artjobs.provider import LAB, HOMES, ProviderError, Transport

from . import test_jobs
from .test_client import OnTheWebLab

NANO, SUNBURST, FLARE, FLUX = "google/nano-banana-3/edit", "openai/gpt-image-2.6/sunburst/edit", "openai/gpt-image-2.6/flare/edit", "blackforestlabs/flux-3.1/edit-image"
EDIT, SKELETON, MEND, MEND_PRO, PIXELS, FIND = (f"pixellab/{n}" for n in ("edit-image-pro-flash", "animate-with-skeleton-v3", "inpaint-image-pro-flash", "inpaint-v3", "image-to-pixelart-pro-flash", "estimate-skeleton"))
STILL = "art-src/units/u01/still/pixels/pixels.png"
FIRST = {k: [0.5, round(0.4 + i / 60, 3)] for i, k in enumerate(models.JOINTS)}


def crc(chunk): return zlib.crc32(chunk).to_bytes(4, "big")


def clock_ahead(days):
    class Later(datetime):
        @classmethod
        def now(cls, tz=None): return datetime.now(tz) + timedelta(days=days)
    return Later


class Case(test_jobs.Case):
    def setUp(self):
        super().setUp()
        self.pixels()

    def pixels(self, unit="u01", approve=True, name="pixels", **more):
        drawn = self.root / "pixels-drawn.png"
        pixel_figure().save(drawn)
        path = stills.add(self.root, unit, name, drawn, "drawn by code", "none", "a small figure with one blade", "our own drawing", "2026-12-26", **{"usd": 0, "pretend": True, **more})
        if approve: record.review(path.parent / "asset.json", "approved", "founder", "one clean grid")
        return path.relative_to(self.root).as_posix()

    def pose(self, **more):
        job = {"kind": "pose", "unit": "u01", "action": "skill", "pose": "back", "trial": "a", "still": STILL, "change": "the sword arm points at 130 degrees, behind the head",
               "model": FLUX, "resolution": "2K", "level": 0, **more}
        return {k: v for k, v in job.items() if v is not None}

    def studio(self, fal=None, lab=None): return Studio(self.root, pretend=True, fal=fal or PretendFal(), lab=lab or PretendLab())

    def path_of(self, out, about): return (out / about["file"]["name"]).relative_to(self.root).as_posix()

    def in_art_src(self, made, name, kind="pose", **more):
        """A pretend result lies in artifacts/. Here it is put where a real one lies, with its record."""
        out, about = made
        folder = self.root / "art-src/units/u01/poses" / name / "level-0-1"
        folder.mkdir(parents=True)
        (folder / about["file"]["name"]).write_bytes((out / about["file"]["name"]).read_bytes())
        record.write(folder, {**about, "kind": kind, **more})
        return (folder / about["file"]["name"]).relative_to(self.root).as_posix()


class Poses(Case):
    def test_pose_starts_from_the_approved_still(self):
        fal = PretendFal()
        studio = self.studio(fal)
        out, about = studio.run(self.pose())
        self.assertEqual(out.relative_to(studio.home).as_posix(), "u01/poses/a-skill-back/level-0-1")
        said = fal.sent[0]["prompt"]
        self.assertIn("The only change: the sword arm points at 130 degrees", said)
        for line in SETTINGS["prompt"]["pose"]["always"]: self.assertIn(line, said)
        self.assertEqual((len(fal.sent[0]["image_urls"]), about["references"]), (1, [{"path": STILL, "sha256": guard.sha256(self.root / STILL)}]))
        # What is sent is the still itself, each pixel as a block of 8, on a color it does not wear.
        with Image.open(io.BytesIO(fal.uploads[fal.sent[0]["image_urls"][0]])) as img: sent = np.array(img)
        still = np.array(pixel_figure())
        self.assertEqual((sent.shape, about["sent"]), ((2048, 2048, 3), [{"enlarged": 8, "screen": "#ff00ff"}]))
        self.assertTrue((sent[4::8, 4::8][still[..., 3] > 0] == still[still[..., 3] > 0][:, :3]).all())

        # Never from anything else.
        self.refused("not in art-src", studio.run, self.pose(still="pixels-drawn.png"))
        loose = self.root / "art-src/loose/found.png"
        loose.parent.mkdir(parents=True)
        pixel_figure().save(loose)
        self.refused("has no asset.json", studio.run, self.pose(still="art-src/loose/found.png"))
        self.refused("not approved yet", studio.run, self.pose(still=self.pixels(name="fresh", approve=False)))
        before = self.in_art_src((out, about), "a-skill-back")
        record.review((self.root / before).parent / "asset.json", "approved", "founder", "a good pose")
        self.refused("recorded as a pose, not as a still", studio.run, self.pose(pose="hit", still=before))
        # Nor from a still that somebody made out of a pose.
        Image.open(self.root / before).save(self.root / "again.png")
        again = stills.add(self.root, "u01", "again", self.root / "again.png", "copied", "none", "x", "ours", "2026-12-26", 0, references=[before], pretend=True)
        record.review(again.parent / "asset.json", "approved", "founder", "looks the same")
        self.refused("was made from the pose", studio.run, self.pose(pose="hit", still=again.relative_to(self.root).as_posix()))
        self.assertEqual(len(fal.sent), 1)

    def test_a_clip_from_a_pixel_still_is_a_guide(self):
        """Way C: the small still is enlarged for the video model too."""
        fal = PretendFal()
        _, about = self.studio(fal).run(self.job(action="skill", still=STILL, trial="c"))
        with Image.open(io.BytesIO(next(iter(fal.uploads.values())))) as img: self.assertEqual((img.size, img.mode), ((1024, 1024), "RGB"))
        self.assertEqual((about["sent"][0]["enlarged"], about["trial"]), (4, "c"))

    def test_a_guide_shows_only_the_pose(self):
        out, _ = self.studio().run(self.job(action="skill"))
        guide = stills.frame(self.root, out / "asset.json", 30, "strike").relative_to(self.root).as_posix()
        self.refused("frames 1 to 72", stills.frame, self.root, out / "asset.json", 73, "late")
        fal = PretendFal()
        _, about = self.studio(fal).run(self.pose(guide=guide))
        self.assertEqual((len(fal.sent[0]["image_urls"]), about["references"][1]["path"]), (2, guide))
        self.assertIn(SETTINGS["prompt"]["pose"]["guide"], fal.sent[0]["prompt"])
        self.refused("recorded as a still", self.studio().run, self.pose(guide=STILL))
        self.refused("takes no guide", self.studio().run, self.pose(guide=guide, model=EDIT))

    def test_the_words_obey_the_same_laws(self):
        for words, change in (("law 7", {"change": "a pose of Grand " + "Summoners"}), ("look alike", {"change": "an epic swing"}), ("look alike", {"looks": "an epic hero"}), ("law 7", {"pose": "grand" + "summoners"})):
            self.refused(words, self.studio().run, self.pose(**change))
        path = self.root / "job.json"
        for change, words in (({"pose": "../x"}, "pose is a plain id"), ({"trial": "A B"}, "trial is a plain id"), ({"still": None}, "missing fields: still"), ({"kind": "poses"}, "kind is"), ({"kind": 3}, "kind is"), ({"motion": "x"}, "unknown fields")):
            path.write_text(json.dumps(self.pose(**change)))
            self.refused(words, load, path)
        path.write_text(json.dumps(self.pose(resolution=None, level=None)))
        self.assertEqual(load(path), self.pose())

    def test_the_examples_can_be_read(self):
        kinds = [load(p)["kind"] for p in sorted((JOBS / "examples").glob("u01-*.json")) if p.stem not in ("u01-basic_1", "u01-key_1")]
        self.assertEqual(sorted(kinds), ["joints", "pixels", "pose", "pose", "repair"])
        for name in ("u01-pose", "u01-pose-pixellab", "u01-joints"): self.studio().plan(load(JOBS / "examples" / f"{name}.json"))

    def test_a_repair_changes_only_its_boxes(self):
        fal = PretendFal()
        studio = self.studio(fal)
        made = studio.run(self.pose())
        picture = self.in_art_src(made, "a-skill-back")
        job = {**self.pose(kind="repair", still=None, model=NANO, change="an open left hand"), "picture": picture, "boxes": [[100, 200, 40, 30]]}
        studio.run(job)
        mask = np.array(Image.open(io.BytesIO(fal.uploads[fal.sent[1]["mask_url"]])))
        self.assertEqual((mask.shape, int((mask[..., 0] == 255).sum()), mask[200, 100, 0], mask[199, 100, 0]), ((2048, 2048, 3), 1200, 255, 0))
        self.refused("outside the picture", studio.run, {**job, "boxes": [[2040, 0, 40, 30]]})
        self.refused("makes a still, this job is for a repair", studio.run, {**job, "model": FLUX})


class Prices(Case):
    def test_token_priced_model_holds_its_ceiling(self):
        """Held before anything leaves: the most tokens one request can have, at the prices of the page."""
        for model, usd in ((NANO, (1680 * 35.294 + 65536 * 8.823 + 1120 * 1.764) / 1e6), (SUNBURST, (3568 * 30 + 12000 * 10 + 7000 * 8) / 1e6), (FLARE, (3568 * 30 + 12000 * 10 + 7000 * 8) / 1e6)):
            seen = []

            class Looks(PretendFal):
                def api(inner, method, url, *a, **k):
                    seen.append(self.studio_now.spent("u01"))
                    return super().api(method, url, *a, **k)
            self.studio_now = self.studio(Looks(billed_later=True))
            before = self.studio_now.spent("u01")
            plan = self.studio_now.plan(self.pose(model=model, pose=f"p{len(model)}"))
            self.assertTrue(usd < plan["usd"] < usd + 0.02, (model, plan["usd"], usd))
            _, about = self.studio_now.run(self.pose(model=model, pose=f"p{len(model)}"))
            self.assertAlmostEqual(seen[0] - before, plan["usd"], places=5)
            # Google's answer names its cost. Without that the ceiling stays until the bill.
            self.assertEqual((about["cost"]["state"], about["cost"]["usd"]), ("reported", 0.07) if model == NANO else ("list_price", plan["usd"]))
            self.assertAlmostEqual(self.studio_now.spent("u01") - before, about["cost"]["usd"], places=5)
        with mock.patch.dict("artjobs.job.LIMITS", {"usd_per_unit": 1.2}): self.refused("budget: u01", self.studio().run, self.pose(model=NANO, pose="last"))
        self.refused("no known price", self.studio().run, self.pose(model=NANO, resolution="8K"))

    def test_a_fault_while_asking_for_bills_never_looks_like_a_failed_job(self):
        said = io.StringIO()
        with mock.patch.object(Studio, "settle", side_effect=KeyError("reservation")), redirect_stderr(said):
            _, about = self.studio().run(self.pose())
        self.assertEqual(about["outcome"], "done")
        self.assertIn("run.sh settle", said.getvalue())

    def test_papers_without_a_request_of_their_own_have_no_bill(self):
        """A still that was read back from a paid picture, with papers as an older tool wrote them."""
        studio = self.studio(PretendFal(bill=0.05))
        out, about = studio.run({"kind": "still", "unit": "u01", "name": "big", "prompt": "A short fighter in a red coat.", "references": [], "model": "blackforestlabs/flux-3.1/text-to-image", "resolution": "1K", "shape": "auto", "level": 0})
        copy = studio.home / "u01/still/px"
        copy.mkdir()
        record.write(copy, {**{k: v for k, v in about.items() if k != "reservation"}, "cost": {"usd": 0, "state": "part of the large picture"}})
        _, about = studio.run(self.pose())
        self.assertEqual((about["outcome"], studio.settle(), studio.spent("u01")), ("done", 0, 0.1))

    def test_every_picture_that_goes_along_is_in_the_ceiling(self):
        studio = self.studio()
        out, _ = studio.run(self.job(action="skill"))
        guide = stills.frame(self.root, out / "asset.json", 30, "strike").relative_to(self.root).as_posix()
        picture = self.in_art_src(studio.run(self.pose()), "a-skill-back")
        for model, tokens, price in ((NANO, 1120, 1.764), (SUNBURST, 7000, 8), (FLARE, 7000, 8)):
            basis = lambda job: int(re.search(r"(\d+) tokens image_in", studio.plan(job)["price"]).group(1))
            alone, two = self.pose(model=model, pose="x"), self.pose(model=model, pose="x", guide=guide)
            repair = {**self.pose(kind="repair", still=None, model=model), "picture": picture, "boxes": [[0, 0, 9, 9]]}
            self.assertEqual((basis(alone), basis(two), basis(repair)), (tokens, 2 * tokens, 2 * tokens))  # The mask is a picture too.
            self.assertGreater(studio.plan(two)["usd"] - studio.plan(alone)["usd"], tokens * price / 1e6 - 1e-4)

    def test_the_bill_beats_what_the_answer_said(self):
        fal = PretendFal(bill=0.05, billed_later=True)
        studio = self.studio(fal)
        studio.run(self.pose(model=NANO))
        self.assertEqual((studio.spent("u01"), studio.settle()), (0.07, 1))
        fal.billed_later = False
        self.assertEqual((studio.settle(), studio.spent("u01")), (0, 0.05))

    def test_a_size_without_a_price_is_refused(self):
        wide = self.root / "wide.png"
        Image.new("RGB", (1200, 900), (0, 177, 64)).save(wide)
        path = stills.add(self.root, "u01", "wide", wide, "drawn", "none", "x", "ours", "2026-12-26", 0, pretend=True)
        record.review(path.parent / "asset.json", "approved", "founder", "x")
        self.refused("not square", self.studio().run, self.pose(still=path.relative_to(self.root).as_posix(), model=SUNBURST))

    def test_the_trial_has_a_limit_of_its_own(self):
        studio = self.studio(PretendFal(billed_later=True))
        with mock.patch.dict("artjobs.job.LIMITS", {"usd_trial": 0.16}):
            studio.run(self.pose())
            studio.run(self.pose(trial="b"))
            self.assertEqual(studio.spent("u01", trial=True), 0.12)
            self.refused("budget: the purse used 0.12 of 0.16", studio.run, self.pose(trial="c"))
            self.refused("budget: the purse", studio.run, self.job())  # Names no trial, but takes the same money (T-152).
            studio.ledger("u01").path.unlink()  # A lost ledger frees nothing here either.
            self.refused("budget: the purse used 0.12", studio.run, self.pose(trial="c"))
        with mock.patch.dict("artjobs.job.LIMITS", {"trial_open": True}):  # Every kind, so that all of it counts.
            picture = {"kind": "still", "unit": "u01", "name": "key_1", "prompt": "A short fighter in a red coat.", "references": [], "model": "blackforestlabs/flux-3.1/text-to-image", "resolution": "1K", "shape": "auto", "level": 0}
            for job in (self.pose(trial=None), self.job(action="ko"), picture, {"kind": "joints", "unit": "u01", "name": "j", "still": STILL, "model": FIND, "level": 0}): self.refused("name what it is for", studio.run, job)
            before = studio.spent("u01", trial=True)
            studio.run({**picture, "trial": "still"})
            studio.run(self.job(action="ko", trial="c"))
            self.assertAlmostEqual(studio.spent("u01", trial=True) - before, 0.03 + 0.336)
            for name in ("u01-basic_1", "u01-key_1"): self.assertIn("trial", load(JOBS / "examples" / f"{name}.json"))
        with mock.patch.dict("artjobs.job.LIMITS", {"trial_open": False}): studio.run(self.pose(trial=None))

    def test_the_trial_allows_four_tries(self):
        studio = self.studio()
        for n in range(1, 5): self.assertEqual(studio.run(self.pose())[1]["try"], n)
        self.refused("4 tries are used up. Simplify the picture", studio.run, self.pose())


class Lab(Case):
    def test_pixellab_job_is_held_and_recorded(self):
        held = []
        lab = PretendLab()
        studio = self.studio(lab=lab)
        ask = lab.api
        lab.api = lambda method, *a, **k: (held.append(studio.spent("u01")), ask(method, *a, **k))[1]
        out, about = studio.run(self.pose(model=EDIT, trial="b"))
        self.assertAlmostEqual(held[0], 0.123)  # three times their example price, before anything left
        self.assertEqual((about["provider"], about["outcome"], about["cost"]["usd"], about["cost"]["state"], studio.spent("u01")), ("PixelLab", "done", 0.041, "billed", 0.041))
        self.assertEqual(about["references"], [{"path": STILL, "sha256": guard.sha256(self.root / STILL)}])
        (line,) = studio.ledger("u01").entries().values()
        self.assertEqual((line["provider"], line["trial"], line["requestId"], line["actualUsd"]), ("pixellab", "b", about["request_id"], 0.041))
        self.assertEqual(json.loads((out / "asset.json").read_text()), about)
        sent = lab.sent[0]
        self.assertEqual((sent["path"], sent["no_background"], sent["use_color_palette_correction"], studio.fal.sent), ("edit-image-pro-flash", True, True, []))
        self.assertEqual(provider.base64.b64decode(sent["image"]["base64"]), (self.root / STILL).read_bytes())
        self.assertIn("The only change:", sent["description"])
        with Image.open(out / "generated.png") as img: self.assertEqual((img.size, img.mode), ((256, 256), "RGBA"))
        with mock.patch.dict("artjobs.job.LIMITS", {"usd_per_unit": 0.1}): self.refused("budget: u01 used 0.04 of 0.10", studio.run, self.pose(model=EDIT, pose="hit"))
        for path in self.root.rglob("*.json*"): self.assertNotIn(KEY, path.read_text())

    def test_a_plan_that_counts_generations_frees_no_dollars(self):
        studio = self.studio(lab=PretendLab(usage={"type": "generations", "usd": None, "generations": 6}))
        _, about = studio.run(self.pose(model=EDIT))
        self.assertEqual((about["cost"]["state"], about["cost"]["generations"], studio.spent("u01")), ("list_price", 6, 0.123))

    def test_a_bill_of_nothing_frees_nothing(self):
        for usage in ({"type": "usd", "usd": 0}, {"type": "usd", "usd": 0.0}, {"type": "usd"}, {"type": "usd", "usd": -1}):
            studio = self.studio(lab=PretendLab(usage=usage))
            before = studio.spent("u01")
            _, about = studio.run(self.pose(model=EDIT))
            self.assertEqual((about["cost"]["state"], round(studio.spent("u01") - before, 6)), ("list_price", 0.123))

    def test_nobody_asks_fal_for_a_bill_of_pixellab(self):
        fal = PretendFal()
        studio = self.studio(fal, PretendLab(usage={"type": "generations", "generations": 6}))
        studio.run(self.pose(model=EDIT))
        with mock.patch.object(fal, "api", side_effect=AssertionError("fal.ai was asked")): self.assertEqual(studio.settle(), 0)

    def test_an_answer_that_is_no_picture_is_kept_and_can_be_closed(self):
        code = lambda data: {"image": {"type": "base64", "base64": provider.base64.b64encode(data).decode()}}
        whole = io.BytesIO(); pixel_figure().save(whole, "PNG")
        huge = bytearray(whole.getvalue()); huge[16:24] = (60000).to_bytes(4, "big") * 2
        huge[29:33] = crc(bytes(huge[12:29]))
        for i, data in enumerate((b"<html>busy</html>", whole.getvalue()[:200], bytes(huge))):
            lab = PretendLab(answer=code(data))
            studio, job = self.studio(lab=lab), self.pose(model=EDIT, pose=f"p{i}")
            for work in (studio.run, studio.resume):
                with self.assertRaisesRegex(JobFailed, "do not understand"): work(job)
            self.assertEqual(len(list((self.root / "artifacts/art/answers").glob("*.json"))), i + 1)
            self.refused("less than a day", studio.close, job, "never a picture")
            later = clock_ahead(days=2)
            with mock.patch("artjobs.job.datetime", later): _, about = studio.close(job, "never a picture")
            self.assertEqual((about["outcome"], about["cost"]["usd"]), ("closed", 0.123))

    def test_a_missing_pose_or_another_size_is_said(self):
        joints = {"first": FIRST, "poses": [{}] * 4}
        code = lambda img: {"type": "base64", "base64": provider.base64.b64encode(models._png(img)).decode()}
        for n, (count, size, words) in enumerate(((3, 256, "4 poses were asked for, 3 came"), (4, 128, "the picture is 512 x 128"), (4, 256, None))):
            studio = self.studio(lab=PretendLab(answer={"images": [code(pixel_figure(arm=20 * i).resize((size, size))) for i in range(count)]}))
            out, about = studio.run(self.pose(model=SKELETON, joints=joints, looks="a woman in a blue coat", pose=f"strip{n}"))
            self.assertTrue((out / "generated.png").is_file())
            self.assertEqual([words in s for s in about.get("look_here", [])], [True] if words else [], about.get("look_here"))
        said = io.StringIO()
        with redirect_stdout(said): cli.show(out, {**about, "look_here": ["3 came"]})
        self.assertIn("look here: 3 came", said.getvalue())

    def test_poses_by_skeleton_become_one_strip(self):
        lab = PretendLab()
        studio = self.studio(lab=lab)
        joints = {"first": FIRST, "poses": [{"LEFT ARM": [0.6, y]} for y in (0.2, 0.5, 0.8)]}
        out, about = studio.run(self.pose(model=SKELETON, joints=joints, looks="a woman in a blue coat with one long blade", change="attack", pose="strip"))
        with Image.open(out / "generated.png") as img: self.assertEqual(img.size, (768, 256))
        sent = lab.sent[0]
        self.assertEqual((sent["direction"], sent["view"], sent["description"], len(sent["keypoints"]), {len(k) for k in sent["keypoints"]}, len(sent["first_frame_keypoints"])),
                         ("west", "side", "a woman in a blue coat with one long blade", 3, {18}, 18))
        self.assertEqual(next(j for j in sent["keypoints"][0] if j["label"] == "LEFT ARM"), {"label": "LEFT ARM", "x": 0.6, "y": 0.2})
        self.assertAlmostEqual(about["cost"]["estimate_usd"], 0.0436 * 3)
        self.assertAlmostEqual(studio.plan(self.pose(model=SKELETON, joints={**joints, "poses": [{}] * 9}, looks="x", pose="more"))["usd"], 0.0622 * 3)
        for bad, words in (({"first": FIRST, "poses": [{}] * 2}, "3 to 15"), ({"first": {"NOSE": [0, 0]}, "poses": [{}] * 3}, "exactly these"), ({"first": FIRST, "poses": [{"NOSE": [0, 2]}] * 3}, "from 0 to 1")):
            self.refused(words, studio.run, self.pose(model=SKELETON, joints=bad, looks="x"))
        self.refused("needs joints", studio.run, self.pose(model=SKELETON))
        self.refused("takes no joints", studio.run, self.pose(joints=joints, looks="x"))

    def test_joints_repair_and_palette(self):
        lab = PretendLab()
        studio = self.studio(lab=lab)
        out, _ = studio.run({"kind": "joints", "unit": "u01", "name": "first", "trial": "b", "still": STILL, "model": FIND, "level": 0})
        self.assertEqual({k["label"] for k in json.loads((out / "generated.json").read_text())["keypoints"]}, set(models.JOINTS))
        picture = self.in_art_src(studio.run(self.pose(model=EDIT)), "a-skill-back")
        for model, image, mask in ((MEND, lambda f: f["image"], lambda f: f["mask_image"]), (MEND_PRO, lambda f: f["inpainting_image"]["image"], lambda f: f["mask_image"]["image"])):
            studio.run({**self.pose(kind="repair", still=None, model=model), "picture": picture, "boxes": [[10, 20, 30, 40]]})
            sent = lab.sent[-1]
            white = np.array(Image.open(io.BytesIO(provider.base64.b64decode(mask(sent)["base64"]))))
            self.assertEqual((white.shape[:2], int((white[..., 0] == 255).sum()), set(np.unique(white))), ((256, 256), 1200, {0, 255}))
            self.assertEqual(provider.base64.b64decode(image(sent)["base64"]), (self.root / picture).read_bytes())
        big = self.in_art_src(self.studio().run(self.pose(pose="big")), "a-skill-big")
        studio.run({**{k: v for k, v in self.pose(kind="pixels", model=PIXELS).items() if k not in ("change", "resolution")}, "picture": big})
        self.assertEqual(len(lab.sent[-1]["target_palette"]["colors"]), len(np.unique(np.array(pixel_figure()).reshape(-1, 4), axis=0)) - 1)
        self.assertEqual(lab.sent[-1]["path"], "image-to-pixelart-pro-flash")

    def test_what_goes_wrong_means_the_same_for_the_money(self):
        for number, state, spent in ((402, "failed", 0), (429, "failed", 0), (529, "failed", 0), (500, "unknown", 0.123)):
            studio = self.studio(lab=PretendLab(fail=number))
            before = studio.spent("u01")
            with self.assertRaises(JobFailed): studio.run(self.pose(model=EDIT, pose=f"p{number}"))
            self.assertEqual(([e["status"] for e in studio.ledger("u01").entries().values()][-1], round(studio.spent("u01") - before, 6)), (state, spent), number)

    def test_an_answer_we_do_not_understand_waits_and_is_kept(self):
        lab = PretendLab(answer={"picture_of_the_day": "soon"})
        studio = self.studio(lab=lab)
        with self.assertRaisesRegex(JobFailed, "do not understand"): studio.run(self.pose(model=EDIT))
        (kept,) = (self.root / "artifacts/art/answers").glob("*.json")
        self.assertIn("picture_of_the_day", kept.read_text())
        self.assertEqual(studio.spent("u01"), 0.123)
        lab.answer = {"images": [{"type": "rgba_bytes", "width": 256, "base64": provider.base64.b64encode(pixel_figure().tobytes()).decode()}]}  # another form they use
        out, about = studio.resume(self.pose(model=EDIT))
        self.assertEqual((about["outcome"], len(lab.sent), about["cost"]["usd"]), ("done", 1, 0.041))
        self.assertEqual(Image.open(out / "generated.png").convert("RGBA").tobytes(), pixel_figure().tobytes())

    def test_a_large_still_is_refused_before_it_costs(self):
        still = self.still("u03")
        self.refused("takes sides from 32 to 256", self.studio().run, self.pose(unit="u03", still=still.relative_to(self.root).as_posix(), model=EDIT))


class Keys(Case):
    def paid(self, lab, model=EDIT):
        still = self.pixels("u05", pretend=False) if not (self.root / "art-src/units/u05").exists() else STILL.replace("u01", "u05")
        text = SETTINGS["prices"]["texts"][model].replace("$", "<b>$</b>").replace("<b>$</b>", "$")
        price = f"<h3>Edit</h3> POST /v2/ {models.MODELS[model]['path']} <a>View Docs</a> words {text} <p>Next</p> POST /v2/ other".encode()
        words = f"Terms Last Updated: {SETTINGS['pixellab']['terms_read']} {SETTINGS['pixellab']['sentence']}".encode()
        return Studio(self.root, fal=PretendFal(), lab=lab, get=lambda url: price if url == SETTINGS["pixellab"]["price_page"] else words), self.pose(unit="u05", still=still, model=model, trial="b")

    def test_key_is_never_printed(self):
        real, path = "0f3c9a7e-55aa-SECRET77-9b1d", self.root / "job.json"
        studio, job = self.paid(OnTheWebLab(PretendLab()))
        path.write_text(json.dumps(job))

        class Quotes:
            def __init__(self, *_): pass
            def api(self, method, url, key, *a, **k): raise ValueError(f"Invalid header value b'Bearer {key}'")
        said = io.StringIO()
        with mock.patch.dict(os.environ, {"PIXELLAB_KEY": real}), redirect_stderr(said), redirect_stdout(said), mock.patch.object(provider, "Transport", Quotes), mock.patch.object(cli, "PROJECT", self.root), \
                mock.patch.object(cli, "Studio", lambda root, pretend: Studio(root, pretend=pretend, get=studio.get)):
            self.assertNotEqual(cli.outermost(["--root", str(self.root), "run", str(path), "--send"]), 0)
        self.assertIn("broke off", said.getvalue())
        for text in (said.getvalue(), *(p.read_text() for p in self.root.rglob("*.json*"))): self.assertNotIn("SECRET77", text)

    def test_a_stand_in_for_the_key_works(self):
        """A proxy adds the real key on the way out, the variable holds any word."""
        for word in ("dummy", "x", "pixellab", "set-by-proxy", "added-by-the-proxy"):
            with mock.patch.dict(os.environ, {"PIXELLAB_KEY": word, "FAL_KEY": word}):
                door = OnTheWebLab(PretendLab())
                studio, job = self.paid(door)
                out, about = studio.run({**job, "pose": f"p{len(word)}"})
                self.assertEqual({h.get("Authorization") for _, _, h in door.web.seen}, {f"Bearer {word}"})
                # A plain word is no secret, so it tears no hole into the record.
                self.assertEqual((about["model"], about["provider"], about["terms"]["provider_terms_of"]), (EDIT, "PixelLab", "2026-10-30"))
                self.assertEqual(studio._key("fal.ai"), word)
        studio, job = self.paid(OnTheWebLab(PretendLab()))
        self.refused("PIXELLAB_KEY is not set", studio.run, {**job, "pose": "none"})

    def test_the_way_out_is_the_proxy_with_its_certificate(self):
        with mock.patch.dict(os.environ, {"HTTPS_PROXY": "http://127.0.0.1:9", "https_proxy": "http://127.0.0.1:9", "no_proxy": "", "NO_PROXY": ""}):
            for seller in HOMES:
                door = Transport(seller)
                for opener in (door.with_key, door.plain):
                    (proxy,) = [h for h in opener.handlers if isinstance(h, request.ProxyHandler)]
                    self.assertEqual(proxy.proxies["https"], "http://127.0.0.1:9")
        own = self.root / "proxy.pem"
        own.write_text("not a certificate")
        with mock.patch.dict(os.environ, {"REQUESTS_CA_BUNDLE": str(own)}), self.assertRaises(provider.ssl.SSLError): Transport()  # So it is read.

    def test_each_key_goes_only_to_its_own_seller(self):
        for seller, foreign in (("fal.ai", LAB + "balance"), ("PixelLab", "https://queue.fal.run/x")):
            with self.assertRaisesRegex(ProviderError, "not its own"): Transport(seller).api("GET", foreign, "key-1234567")

    def test_a_changed_price_or_term_stops(self):
        studio, job = self.paid(PretendLab())
        page = studio.get(SETTINGS["pixellab"]["price_page"])
        for new, words in ((page.replace(b"0.041", b"0.082"), "may have changed"), (page.replace(b"0.041", b"0.0415"), "may have changed")):
            self.refused(words, terms.check_price, EDIT, lambda _: new)
        self.assertIn("says the same", terms.check_price(EDIT, lambda _: page))
        self.refused("terms of PixelLab are of 2027-01-01", terms.read, self.root, EDIT, lambda _: b"Last Updated: 2027-01-01")
        self.refused("no longer on", terms.read, self.root, EDIT, lambda _: b"Last Updated: 2026-10-30 ask us first")
