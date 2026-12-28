"""The seed of a paid picture or clip stays in its record. Made-up answers in the form of the makers' pages, no connection.

https://fal.ai/models/alibaba/wan-3.0/image-to-video/llms.txt, "Output Schema", read on 2026-12-27: `seed`, a whole number,
beside `video`. The pages of the FLUX, Nano Banana and GPT Image models we use name no seed in the answer that day.
"""
import json

from artjobs import record
from artjobs.job import JobFailed
from artjobs.pretend import PretendFal, PretendLab
from artjobs.provider import ProviderError

from . import test_poses

WAN, NONE = "alibaba/wan-3.0/image-to-video", object()


class Seeded(PretendFal):
    """Puts a seed beside the file, as the page shows it."""
    def __init__(self, seed=NONE, lost=False):
        super().__init__()
        self.seed, self.lost = seed, lost

    def api(self, *a, **k):
        answer = super().api(*a, **k)
        return {**answer, "seed": self.seed} if self.seed is not NONE and ("video" in answer or "images" in answer) else answer

    def download(self, *a, **k):
        if self.lost: raise ProviderError("the line broke", code="no_answer")
        return super().download(*a, **k)


class Seeds(test_poses.Case):
    def test_a_seed_that_came_is_kept_exactly(self):
        for action, seed in (("basic_1", 746406749), ("skill", 0), ("arts", 2 ** 64 - 1)):
            out, _ = self.studio(Seeded(seed)).run(self.job(action=action, model=WAN))
            about = record.read(out / "asset.json")
            self.assertEqual((about["seed"], type(about["seed"])), (seed, int))
            self.assertNotIn("seed_note", about)

    def test_also_for_a_picture(self):
        about = self.studio(Seeded(11)).run(self.pose())[1]
        self.assertEqual(about["seed"], 11)

    def test_no_seed_is_said_plainly(self):
        for made, seller in ((self.studio(Seeded()).run(self.pose()), "fal.ai"), (self.studio(Seeded(None)).run(self.pose(trial="b")), "fal.ai"),
                             (self.studio(lab=PretendLab()).run(self.pose(model=test_poses.EDIT, resolution=None, trial="c")), "PixelLab")):
            about = record.read(made[0] / "asset.json")
            self.assertIsNone(about["seed"])
            self.assertEqual(about["seed_note"], f"{seller} returned no seed")

    def test_an_odd_seed_is_not_taken_for_one(self):
        for trial, odd in zip("abc", (True, "746406749", 1.5)):
            about = self.studio(Seeded(odd)).run(self.pose(trial=trial))[1]
            self.assertIsNone(about["seed"])
            self.assertEqual(about["seed_note"], "fal.ai returned a seed that is not a whole number")

    def test_the_seed_survives_a_lost_download(self):
        fal = Seeded(77, lost=True)
        with self.assertRaises(JobFailed): self.studio(fal).run(self.pose())
        fal.lost, fal.seed = False, NONE  # Even when the second answer no longer has it.
        self.assertEqual(self.studio(fal).resume(self.pose())[1]["seed"], 77)
        self.assertEqual(len(fal.sent), 1)

    def test_a_seed_that_comes_later_takes_the_place_of_none(self):
        """The other way round: first an answer without a seed and a lost download, then one with it."""
        fal = Seeded(lost=True)
        with self.assertRaises(JobFailed): self.studio(fal).run(self.pose())
        paper = next(iter(self.studio().records("u01", "poses")))
        self.assertEqual((record.read(paper)["seed"], record.read(paper)["seed_note"]), (None, "fal.ai returned no seed"))
        fal.lost, fal.seed = False, 78
        about = self.studio(fal).resume(self.pose())[1]
        self.assertEqual((about["seed"], "seed_note" in about, len(fal.sent)), (78, False, 1))

    def test_an_old_record_stays_as_it_is(self):
        studio = self.studio(Seeded(5))
        out, about = studio.run(self.pose())
        old = {k: v for k, v in about.items() if k != "seed"}
        record.write(out, old)
        ledger = studio.ledger("u01")
        kept = [json.loads(line) for line in ledger.path.read_text().splitlines()]
        ledger.path.write_text("".join(json.dumps({k: v for k, v in line.items() if k != "seed"}) + "\n" for line in kept))
        studio._write_down(out, old)
        self.assertEqual(record.read(out / "asset.json"), old)
