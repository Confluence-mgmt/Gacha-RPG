"""T-261, R123: R116 opened by a reviewed change for twenty painted items, and for nothing beside them. Through the paid door with the pretend seller behind it."""
import json
import shutil
from unittest import mock

from artjobs import JOBS, PROJECT, guard, items

from .north import NANO, SUN, World, git

FLUX = "blackforestlabs/flux-3.1/edit-image"
NAMES = ("items_1", "items_2", "items_1_second", "items_2_second", "seal", "spear", "rope", "acorn")


class Items(World):
    def setUp(self):
        super().setUp()
        file = self.root / items.RULES["words"]["file"]; file.parent.mkdir(parents=True); shutil.copy(PROJECT / items.RULES["words"]["file"], file)
        plans = [self.picture(f"plan_{n}", 60 + i, unit="items", judged=False) for i, n in enumerate(NAMES)]; measure = self.picture("signs_3", 90, unit="menu", judged=False)
        self.enterContext(mock.patch.dict(items.RULES, {"measure": measure, "along": {p: guard.sha256(self.root / p) for p in (*plans, measure)}, "passed": {}, "closed": None}))
        self.publish(); git(self.root, "switch", "-q", "work"); git(self.root, "merge", "-q", "main")

    def thing(self, name="items_1", **more): return {**items.made(self.root, name), **more}

    def paid(self, name, usd=.06, status="done", number=1, code="x"):
        ledger = self.studio().ledger("items")
        key = ledger.reserve({"jobDir": f"still/{name}/level-0-{number}", "provider": "fal", "model": FLUX, "kind": "still", "reservedUsd": usd, "trial": "items"})
        if status != "reserved": ledger.commit(key, status, **({"sha256": "0" * 64} if status == "done" else {"code": code}))

    def used(self, sheet="items_1"):
        for n in (1, 2, 3): self.paid(sheet, number=n)

    def refused(self, words, job):
        before = json.dumps(self.studio().lines("items"), sort_keys=True); self.no(words, job); self.assertEqual(json.dumps(self.studio().lines("items"), sort_keys=True), before)

    def test_exactly_this_is_open(self):
        """Whoever adds a thing, a try, a painter or a cent changes this test in the same review."""
        rules = json.loads((JOBS / "north_star.json").read_text())["items"]; said = items.words(PROJECT)
        self.assertEqual((rules["ruling"], rules["unit"], rules["usd"]), ("R123", "items", 1))
        self.assertEqual({n: (w["model"], w["size"], w["shape"], w["tries"], w.get("all")) for n, w in rules["ways"].items()}, {"sheet": (FLUX, "2K", "4:3", 3, None), "second": (SUN, "2K", "auto", 1, None), "single": (FLUX, "1K", "1:1", 3, 9)})
        self.assertEqual({s: " ".join(t) for s, t in said["things"].items()}, {"items_1": "spear storm_glass powder fragment seal mirror hammer ingots seed whetstone rope shard", "items_2": "prism heartstone acorn button nails ribbon hymn core"})
        self.assertEqual(guard.sha256(PROJECT / rules["words"]["file"]), rules["words"]["sha256"])
        with mock.patch.dict(items.RULES, {"measure": rules["measure"]}): every = [p for n in items.ways(said) for p in items.along(said, n)]
        self.assertEqual(set(every), set(rules["along"]))
        for path, sha in rules["along"].items(): self.assertEqual(json.loads((PROJECT / path).with_name("asset.json").read_text())["file"]["sha256"], sha)

    def test_what_stands_as_passed_was_bought(self):
        """In our real project: the fingerprint is in the ledger, as a sheet that came."""
        rows = [json.loads(line) for line in (PROJECT / "art-src/units/items/ledger.jsonl").read_text().splitlines()]; place = {r["id"]: r["jobDir"] for r in rows if "jobDir" in r}
        came = {(place[r["id"]].split("/")[1].removesuffix("_second"), r["sha256"]) for r in rows if r.get("status") == "done" and r.get("sha256")}
        for sheet, sha in json.loads((JOBS / "north_star.json").read_text())["items"]["passed"].items():
            if sha: self.assertIn((sheet, sha), came)

    def test_each_way_goes_through(self):
        about = self.run_job(self.thing())[1]; self.assertEqual(about["ledger_status"], "done")
        self.assertEqual(self.run_job(self.thing("one_seal"))[1]["ledger_status"], "done")
        with mock.patch.dict(items.RULES, {"passed": {"items_1": about["file"]["sha256"]}}): self.assertEqual(self.run_job(self.thing("items_2"))[1]["ledger_status"], "done")
        self.assertEqual(len(self.fal.sent), 3)

    def test_no_twenty_first(self):
        for name in ("items_3", "one_crown", "one_", "seal", "spear_2", "plan_items_1", "items_1_second_second"): self.refused("none of the twenty items", {**self.thing(), "name": name})
        extra = {**items.words(self.root)}; extra["things"]["items_2"]["crown"] = "a gold crown"; self.put(items.RULES["words"]["file"], extra)
        self.refused("not the file that was reviewed", self.thing("one_rope"))
        self.refused("a still of menu is not bought any more", {**self.thing(), "unit": "menu"})

    def test_a_job_has_nothing_to_choose(self):
        for field, value in (("prompt", self.thing()["prompt"] + " And a dragon."), ("prompt", self.thing("items_2")["prompt"]), ("model", NANO), ("model", SUN), ("resolution", "4K"), ("shape", "1:1"), ("trial", "menu"), ("drawings", [{"name": "a", "shows": "a gold seal of ours"}]),
                             ("references", self.thing()["references"][:1]), ("references", self.thing()["references"][::-1]), ("references", self.thing("one_seal")["references"])):
            with self.subTest(f"{field} {str(value)[:30]}"): self.refused(f"^{field}: a job for items has nothing to choose", self.thing(**{field: value}))

    def test_other_pictures_under_the_same_name(self):
        plan = self.thing()["references"][0]; items.RULES["along"][plan] = "0" * 64
        self.refused("not the picture that was reviewed", self.thing())
        self.refused("not the picture that was reviewed", self.thing("one_hammer"))  # its plan is not there at all

    def test_no_fourth_try(self):
        self.used(); self.refused("3 of 3 tries are used up", self.thing())
        for n in (1, 2, 3): self.paid("one_seal", .03, number=n)
        self.refused("3 of 3 tries are used up", self.thing("one_seal"))

    def test_a_failed_one_counts_and_one_never_taken_does_not(self):
        from artjobs import models
        self.paid("items_1"); self.paid("items_1", number=2, status="failed"); self.paid("items_1", number=3, status="failed", code=next(iter(models.NOT_A_TRY)))
        self.run_job(self.thing()); self.refused("3 of 3 tries are used up", self.thing())

    def test_no_dollar_more(self):
        self.paid("items_1", .95); self.refused(r"budget: the painted items .* used 0.95 of 1.00", self.thing())
        self.paid("one_rope", .04); self.refused(r"budget: the painted items .* used 0.99 of 1.00", self.thing("one_seal"))

    def test_what_another_name_cost_counts_too(self):
        self.paid("something_else", .99); self.assertEqual(items.room(self.studio())[0], .99); self.refused("budget: the painted items", self.thing())

    def test_a_lost_line_frees_nothing(self):
        cost = self.run_job(self.thing())[1]["cost"]["usd"]; self.assertGreater(cost, 0)
        with mock.patch.object(type(self.studio()), "lines", lambda *_: {}): self.assertEqual(items.room(self.studio())[0], cost)

    def test_the_second_sheet_waits_for_the_first(self):
        self.paid("items_1")
        for name in ("items_2", "one_acorn", "items_2_second"): self.refused("items_1 comes first and has not passed yet", self.thing(name))
        items.RULES["passed"]["items_1"] = "0" * 64
        self.refused("has passed. It is not bought again", self.thing()); self.refused("has passed. It is not bought again", self.thing("items_1_second"))

    def test_passed_is_the_fingerprint_of_a_sheet_that_was_bought(self):
        items.RULES["passed"]["items_1"] = "0" * 64
        for name in ("items_2", "items_1", "one_acorn"): self.refused("the fingerprint of no sheet that was bought", self.thing(name))
        self.paid("one_seal", .03); self.refused("the fingerprint of no sheet that was bought", self.thing("items_2"))  # the same bytes, but a single thing
        self.paid("items_1", status="failed"); self.refused("the fingerprint of no sheet that was bought", self.thing("items_2"))
        self.paid("items_1", number=2); items.RULES["passed"]["items_1"] = "1" * 64; self.refused("the fingerprint of no sheet that was bought", self.thing("items_2"))
        items.RULES["passed"]["items_1"] = "0" * 64; self.assertEqual(self.run_job(self.thing("items_2"))[1]["ledger_status"], "done")

    def test_the_dearer_sheet_can_pass_too(self):
        self.used(); sha = self.run_job(self.thing("items_1_second"))[1]["file"]["sha256"]; items.RULES["passed"]["items_1"] = sha
        self.assertEqual(self.run_job(self.thing("items_2"))[1]["ledger_status"], "done")

    def test_the_dearer_painter_comes_last_and_once(self):
        self.paid("items_1"); self.refused("only when all tries of items_1 are used", self.thing("items_1_second"))
        self.paid("items_1", number=2); self.paid("items_1", number=3); self.run_job(self.thing("items_1_second"))
        self.refused("1 of 1 tries are used up", self.thing("items_1_second"))
        items.RULES["passed"]["items_1"] = "0" * 64; self.used("items_2")
        self.refused("one sheet of the dearer painter for all, and it is used", self.thing("items_2_second"))

    def test_nine_single_things(self):
        self.refused("only when its sheet was bought", self.thing("one_seal"))
        self.paid("items_1")
        for i, name in enumerate(("one_spear", "one_rope", "one_hammer")):
            for n in (1, 2, 3): self.paid(name, .03, number=n)
        self.refused("9 of 9 single things are used up", self.thing("one_seal"))

    def test_one_on_its_way(self):
        self.paid("one_rope", .03, "reserved"); self.refused("has not come back yet", self.thing())

    def test_closed(self):
        with mock.patch.dict(items.RULES, {"closed": "all twenty are painted"}): self.refused("closed: all twenty are painted", self.thing())
