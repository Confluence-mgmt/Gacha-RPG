"""T-263, R121: R116 opened by a reviewed change for two paintings of Kaeda, and for nothing beside them. Through the paid door with the pretend seller behind it."""
import json
from unittest import mock

from artjobs import JOBS, PROJECT, brief, guard, showcases

from .north import NANO, SUN, World, git

TRUE, SUPER = "showcase_true_4", "showcase_super_10"


class Showcases(World):
    def setUp(self):
        super().setUp()
        along = {name: [self.picture(pose, seed, judged=False), self.picture(f"arts_{pose}", seed + 9, judged=False)] for name, pose, seed in ((TRUE, "pose_a", 21), (SUPER, "pose_b", 41))}
        for step, more in (("true_arts", {}), ("super_arts", {"transformed": {"hair": "the ends of the curls burn"}})): self.brief(step=step, **more)
        self.enterContext(mock.patch.dict(showcases.RULES, {"pictures": {name: {"step": step, "brief": self.print_of(step), "along": {p: guard.sha256(self.root / p) for p in along[name]}} for name, step in ((TRUE, "true_arts"), (SUPER, "super_arts"))}, "closed": None}))  # open again, here only: its rules are held below
        self.publish(); git(self.root, "switch", "-q", "work"); git(self.root, "merge", "-q", "main")

    def print_of(self, step): return guard.sha256(self.root / brief.place("u01", step))

    def painting(self, name=TRUE, **more):
        one = showcases.RULES["pictures"][name]
        return {"kind": "still", "unit": "u01", "name": name, "trial": "showcases", "model": SUN, "resolution": "2K", "shape": "auto", "level": 0, "references": list(one["along"]),
                "prompt": brief.prompt(brief.read(self.root, "u01", one["step"]), "figure", 1, False), **more}

    def paid(self, usd, name="still/showcase_true_4/level-0-1", status="done"):
        ledger = self.studio().ledger("u01")
        key = ledger.reserve({"jobDir": name, "provider": "fal", "model": NANO, "kind": "still", "reservedUsd": usd, "trial": "showcases"})
        if status != "reserved": ledger.commit(key, status, **({"sha256": "0" * 64} if status == "done" else {"code": "x"}))

    def test_exactly_this_is_open(self):
        """Whoever adds a hero, a picture, a try or a cent changes this test in the same review."""
        rules = json.loads((JOBS / "north_star.json").read_text())["showcases"]
        self.assertEqual((rules["ruling"], rules["unit"], rules["usd"], rules["tries"], rules["models"]), ("R121", "u01", 2, 3, {SUN: ["2K"], NANO: ["2K"]}))
        arts = "art-src/units/u01/still/showcase_arts_2/level-0-1/generated.png"
        self.assertEqual({n: (p["step"], list(p["along"])) for n, p in rules["pictures"].items()},
                         {TRUE: ("true_arts", ["art-src/units/u01/still/pose_true/pose_true.png", arts]), SUPER: ("super_arts", ["art-src/units/u01/still/pose_super_2/pose_super_2.png", arts])})
        for one in rules["pictures"].values():
            brief.read(PROJECT, "u01", one["step"])  # Our real brief holds every rule of a brief, and is the one that was reviewed.
            self.assertEqual(guard.sha256(PROJECT / brief.place("u01", one["step"])), one["brief"])
            for path, sha in one["along"].items(): self.assertEqual(json.loads((PROJECT / path).with_name("asset.json").read_text())["file"]["sha256"], sha)

    def test_it_is_closed(self):
        """Both are bought (2 January 2027). A job that held every rule while it was open is refused, with tries and dollars left, and nothing is sent."""
        why = json.loads((JOBS / "north_star.json").read_text())["showcases"]["closed"]; self.assertIn("bought", why)
        with mock.patch.dict(showcases.RULES, {"closed": why}):
            for job in (self.painting(), self.painting(SUPER), self.painting(model=NANO, shape="1:1")):
                with self.subTest(job["name"]): self.no("closed: .* Nothing more is bought on R121", job)
        self.assertEqual(self.fal.sent, [])

    def test_both_go_through_one_after_the_other(self):
        for job in (self.painting(), self.painting(SUPER, model=NANO, shape="1:1")):
            with self.subTest(job["name"]): self.assertEqual(self.run_job(job)[1]["ledger_status"], "done")
        self.assertEqual(len(self.fal.sent), 2)

    def test_nothing_beside_them(self):
        for name in ("showcase_true_5", "showcase_super_11", "showcase_arts_3", "key_9", "moves"): self.no("a still of u01 is not bought any more", {**self.painting(), "name": name})
        self.no("is a step of the north star", {**self.painting(), "unit": "u02", "drawings": [{"name": "a", "shows": "she stands like a knight", "weapon": "she stands like a knight", "stands": "she stands like a knight"}], "shape": "1:1", "model": NANO, "prompt": "pixel art. no light and no effects. she stands like a knight"})
        self.no("drawings: a painting", self.painting(drawings=[{"name": "a"}]))

    def test_the_words_are_those_of_the_brief(self):
        self.no("not the words of", self.painting(prompt=self.painting()["prompt"] + " And a dragon."))
        self.no("not the words of", self.painting(prompt=self.painting(SUPER)["prompt"]))
        job = self.painting()
        self.brief(step="true_arts", action="She leaps from far below at the lens")
        self.no("R95", job)

    def test_other_words_of_the_same_hero(self):
        """A good brief, committed, with its own right prompt: still not the one that was reviewed."""
        self.brief(step="true_arts", action="She kneels and rests her head on the sword")
        self.no("is not the brief that was reviewed", self.painting())

    def test_a_brief_that_nobody_can_read_in_git(self):
        job = self.painting()
        self.save(); self.brief(step="true_arts", light="right")
        showcases.RULES["pictures"][TRUE]["brief"] = self.print_of("true_arts")
        job["prompt"] = brief.prompt(brief.read(self.root, "u01", "true_arts"), "figure", 1, False)
        with self.assertRaisesRegex(Exception, "is not committed as it is here"): self.studio().run(job)
        self.assertEqual(self.fal.sent, [])

    def test_only_these_pictures_go_along(self):
        both = list(showcases.RULES["pictures"][TRUE]["along"])
        for refs in ([], both[:1], both[::-1], [*both, both[0]], list(showcases.RULES["pictures"][SUPER]["along"])): self.no("in this order", self.painting(references=refs))
        showcases.RULES["pictures"][TRUE]["along"][both[1]] = "0" * 64
        self.no("not the picture that was reviewed", self.painting())

    def test_model_size_and_shape(self):
        for more, words in (({"model": "blackforestlabs/flux-3.1/edit-image"}, "is painted by"), ({"resolution": "1K"}, "is painted by"), ({"shape": "1:1"}, "a showcase is square"), ({"model": NANO}, "a showcase is square")): self.no(words, self.painting(**more))

    def test_two_dollars_for_both(self):
        self.paid(1.0); self.paid(.8, "still/showcase_super_10/level-0-1")
        self.no(r"budget: the two showcases of u01 .* used 1.80 of 2.00", self.painting())

    def test_older_paintings_are_not_counted(self):
        self.paid(5, "still/showcase_true_3/level-0-1")
        self.assertEqual(showcases.room(self.studio())[0], 0)

    def test_a_lost_line_frees_nothing(self):
        out, about = self.run_job(self.painting())
        self.assertEqual(showcases.room(self.studio())[0], about["cost"]["usd"])
        lines = self.studio().lines("u01")
        with mock.patch.object(type(self.studio()), "lines", lambda *_: {}): self.assertEqual(showcases.room(self.studio())[0], about["cost"]["usd"])
        self.assertTrue(lines)

    def test_three_tries_for_each(self):
        for n in range(1, 4): self.paid(.1, f"still/showcase_true_4/level-{n % 2}-{n}", "failed" if n == 2 else "done")
        self.no("3 of 3 tries are used up", self.painting())
        self.run_job(self.painting(SUPER))

    def test_one_on_its_way(self):
        self.paid(.1, "still/showcase_super_10/level-0-1", "reserved")
        self.no("has not come back yet", self.painting())
