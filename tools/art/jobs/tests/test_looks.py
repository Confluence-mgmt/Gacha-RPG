"""T-262, R124: R116 opened by a reviewed change for three looks of Veska, and for nothing beside them. Through the paid door with the pretend seller behind it."""
import json
import shutil
from unittest import mock

from artjobs import JOBS, PROJECT, guard, looks

from .north import NANO, TEXT, World, git

SEED = "bytedance/seedream/v5.5/text-to-image"


class Looks(World):
    def setUp(self):
        super().setUp()
        file = self.root / looks.RULES["words"]["file"]; file.parent.mkdir(parents=True); shutil.copy(PROJECT / looks.RULES["words"]["file"], file)
        self.enterContext(mock.patch.dict(looks.RULES, {"closed": None})); self.publish(); git(self.root, "switch", "-q", "work"); git(self.root, "merge", "-q", "main")

    def one(self, name="look_a", **more): return {**looks.made(self.root, name), **more}

    def paid(self, name, usd=.06, status="done", number=1, code="x"):
        ledger = self.studio().ledger("u03"); key = ledger.reserve({"jobDir": f"still/{name}/level-0-{number}", "provider": "fal", "model": TEXT, "kind": "still", "reservedUsd": usd, "trial": "looks"})
        if status != "reserved": ledger.commit(key, status, **({"sha256": "0" * 64} if status == "done" else {"code": code}))

    def refused(self, words, job):
        before = json.dumps(self.studio().lines("u03"), sort_keys=True); self.no(words, job); self.assertEqual(json.dumps(self.studio().lines("u03"), sort_keys=True), before)

    def test_exactly_this_is_open(self):
        """Whoever adds a look, a try, a painter or a cent changes this test in the same review."""
        rules = json.loads((JOBS / "north_star.json").read_text())["looks"]; said = looks.words(PROJECT)
        self.assertEqual((rules["ruling"], rules["unit"], rules["usd"]), ("R124", "u03", 1.1)); self.assertEqual(list(said["looks"]), ["look_a", "look_b", "look_c"])
        self.assertEqual({n: (w["model"], w["size"], w["shape"], w["tries"]) for n, w in rules["ways"].items()}, {"first": (TEXT, "2K", "4:3", 3), "second": (SEED, "2K", "auto", 3)})
        self.assertEqual(guard.sha256(PROJECT / rules["words"]["file"]), rules["words"]["sha256"])

    def test_the_words_say_who_she_is_and_name_nobody(self):
        """What made four judges name somebody is in none of the three, and what is hers is in each."""
        said = looks.words(PROJECT)
        for name in looks.ways(said):
            text = looks.prompt(said, name).lower()
            with self.subTest(name):
                guard.check_sameness(text, "prompt")
                for word in ("grown woman", "three thick glowing crimson threads", "no coat, no cape", "exactly two arms", "two-handed"): self.assertIn(word, text)
                for word in (" black", " red ", "torn hem", "ragged", "buckle", "veska", "kaeda", "style of", "like in"): self.assertNotIn(word, text)

    def test_each_of_the_six_goes_through(self):
        for name in looks.ways(looks.words(PROJECT)): self.assertEqual(self.run_job(self.one(name))[1]["ledger_status"], "done")
        self.assertEqual(len(self.fal.sent), 6)

    def test_no_fourth_look_and_no_other_hero(self):
        for name in ("look_d", "look_", "look_a_second_second", "look_a2"): self.refused("none of the looks", {**self.one(), "name": name})
        self.refused("is not bought any more", {**self.one(), "name": "key_1"}); self.refused("says nothing about its drawings", {**self.one(), "unit": "u02"})
        other = looks.words(self.root); other["looks"]["look_d"] = other["looks"]["look_a"]; self.put(looks.RULES["words"]["file"], other); self.refused("not the file that was reviewed", self.one("look_a"))

    def test_a_job_has_nothing_to_choose(self):
        picture = self.picture("battle", 50, unit="u03")
        for field, value in (("prompt", self.one()["prompt"] + " And a dragon."), ("prompt", self.one("look_b")["prompt"]), ("model", NANO), ("model", SEED), ("resolution", "4K"), ("shape", "1:1"), ("trial", "items"), ("references", [picture])):
            with self.subTest(f"{field} {str(value)[:30]}"): self.refused(f"^{field}: a job for a look has nothing to choose", self.one(**{field: value}))

    def test_no_fourth_try(self):
        for n in (1, 2): self.paid("look_a", number=n)
        self.paid("look_a", number=3, status="failed"); self.refused("3 of 3 tries are used up", self.one()); self.assertEqual(self.run_job(self.one("look_a_second"))[1]["ledger_status"], "done")

    def test_the_sum_holds_for_all_looks_and_not_for_her_older_pictures(self):
        self.paid("battle", 3); self.assertEqual(looks.room(self.studio())[0], 0); self.paid("look_b", 1.05); self.refused(r"budget: the looks of Veska .* used 1.05 of 1.10", self.one())

    def test_a_lost_line_frees_nothing(self):
        cost = self.run_job(self.one())[1]["cost"]["usd"]; self.assertGreater(cost, 0)
        with mock.patch.object(type(self.studio()), "lines", lambda *_: {}): self.assertEqual(looks.room(self.studio())[0], cost)

    def test_one_on_its_way(self):
        self.paid("look_b", status="reserved"); self.refused("has not come back yet", self.one())

    def test_closed(self):
        with mock.patch.dict(looks.RULES, {"closed": "the person has picked"}): self.refused("closed: the person has picked", self.one())
