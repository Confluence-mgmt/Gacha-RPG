"""T-285, R125: R116 opened by a reviewed change for six layers of the places of chapter 1, and for nothing beside them. Through the paid door with the pretend seller behind it."""
import json
import shutil
from unittest import mock

from artjobs import JOBS, PROJECT, guard, places

from .north import NANO, TEXT, World, git


class Places(World):
    def setUp(self):
        super().setUp()
        file = self.root / places.RULES["words"]["file"]; file.parent.mkdir(parents=True); shutil.copy(PROJECT / places.RULES["words"]["file"], file)
        self.enterContext(mock.patch.dict(places.RULES, {"closed": None, "passed": None})); self.publish(); git(self.root, "switch", "-q", "work"); git(self.root, "merge", "-q", "main")

    def layer(self, name="camp", **more): return {**places.made(self.root, name), **more}

    def paid(self, name, usd=.06, status="done", number=1):
        ledger = self.studio().ledger("places"); key = ledger.reserve({"jobDir": f"still/{name}/level-0-{number}", "provider": "fal", "model": TEXT, "kind": "still", "reservedUsd": usd, "trial": "places"})
        if status != "reserved": ledger.commit(key, status, **({"sha256": "0" * 64} if status == "done" else {"code": "x"}))

    def refused(self, words, job):
        before = json.dumps(self.studio().lines("places"), sort_keys=True); self.no(words, job); self.assertEqual(json.dumps(self.studio().lines("places"), sort_keys=True), before)

    def test_exactly_this_is_open(self):
        """Whoever adds a layer, a try, a painter or a cent changes this test in the same review."""
        rules = json.loads((JOBS / "north_star.json").read_text())["places"]; said = places.words(PROJECT)
        self.assertEqual((rules["ruling"], rules["unit"], rules["usd"], rules["tries"], rules["model"], rules["size"]), ("R125", "places", 1, 3, TEXT, "2K"))
        self.assertEqual(rules["shapes"], {"sky_1": "3:4", "floor_1": "5:4", "*": "4:3"}); self.assertEqual(rules["first"], ["sky_1", "floor_1", "camp"])
        self.assertEqual(list(said["layers"]), ["sky_1", "floor_1", "camp", "gate", "street", "stairs"]); self.assertEqual(guard.sha256(PROJECT / rules["words"]["file"]), rules["words"]["sha256"])

    def test_the_words_name_nobody_and_keep_the_middle_free(self):
        said = places.words(PROJECT)
        for name in said["layers"]:
            text = places.prompt(said, name)
            with self.subTest(name):
                guard.check_sameness(text, "prompt"); self.assertIn("No people", text); self.assertNotIn("bell", text.lower())
                self.assertEqual("middle half is low and open" in text, name in ("camp", "gate", "street", "stairs")); self.assertEqual("#00FF00" in text, name != "sky_1")

    def test_each_of_the_six_goes_through(self):
        for name in ("sky_1", "floor_1"): self.assertEqual(self.run_job(self.layer(name))[1]["ledger_status"], "done")
        sha = self.run_job(self.layer())[1]["file"]["sha256"]
        with mock.patch.dict(places.RULES, {"passed": sha}):
            for name in ("gate", "street", "stairs"): self.assertEqual(self.run_job(self.layer(name))[1]["ledger_status"], "done")
        self.assertEqual(len(self.fal.sent), 6)

    def test_the_first_place_comes_first(self):
        self.paid("camp")
        for name in ("gate", "street", "stairs"): self.refused("the first place comes first", self.layer(name))
        places.RULES["passed"] = "1" * 64; self.refused("the fingerprint of no camp that was bought", self.layer("gate"))
        self.paid("sky_1", number=1); places.RULES["passed"] = "0" * 64; self.assertEqual(self.run_job(self.layer("gate"))[1]["ledger_status"], "done")

    def test_passed_is_the_camp_and_no_sky(self):
        self.paid("sky_1"); places.RULES["passed"] = "0" * 64; self.refused("the fingerprint of no camp that was bought", self.layer("gate"))

    def test_nothing_beside_them(self):
        for name in ("harbor", "sky_2", "camp_2", "floor"): self.refused("none of the layers", {**self.layer(), "name": name})
        other = places.words(self.root); other["layers"]["harbor"] = other["layers"]["camp"]; self.put(places.RULES["words"]["file"], other); self.refused("not the file that was reviewed", self.layer())

    def test_a_job_has_nothing_to_choose(self):
        picture = self.picture("field", 50, unit="places", judged=False)
        for field, value in (("prompt", self.layer()["prompt"] + " And a dragon."), ("prompt", self.layer("gate")["prompt"]), ("model", NANO), ("resolution", "4K"), ("shape", "1:1"), ("trial", "items"), ("references", [picture])):
            with self.subTest(f"{field} {str(value)[:30]}"): self.refused(f"^{field}: a job for a place has nothing to choose", self.layer(**{field: value}))

    def test_no_fourth_try(self):
        for n in (1, 2): self.paid("camp", number=n)
        self.paid("camp", number=3, status="failed"); self.refused("3 of 3 tries are used up", self.layer())

    def test_no_dollar_more(self):
        self.paid("whatever", .95); self.refused(r"budget: the places of the fights .* used 0.95 of 1.00", self.layer())

    def test_a_lost_line_frees_nothing(self):
        cost = self.run_job(self.layer())[1]["cost"]["usd"]; self.assertGreater(cost, 0)
        with mock.patch.object(type(self.studio()), "lines", lambda *_: {}): self.assertEqual(places.room(self.studio())[0], cost)

    def test_one_on_its_way(self):
        self.paid("sky_1", status="reserved"); self.refused("has not come back yet", self.layer())

    def test_closed(self):
        with mock.patch.dict(places.RULES, {"closed": "all are painted"}): self.refused("closed: all are painted", self.layer())
