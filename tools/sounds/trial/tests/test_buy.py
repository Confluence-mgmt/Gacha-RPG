"""The buying tool against a pretend seller. A connection to anywhere fails the test."""
import copy
import io
import json
import os
import shutil
import socket
import subprocess
import tempfile
import unittest
import wave
from contextlib import redirect_stdout
from pathlib import Path
from unittest import mock

import buy
from artjobs import PROJECT, SETTINGS, Refused, provider, record
from artjobs.job import Studio
from artjobs.pretend import KEY
from artjobs.provider import QUEUE, ProviderError


def tone(seconds=1.0, channels=1, rate=48000):
    out = io.BytesIO()
    with wave.open(out, "wb") as f:
        f.setnchannels(channels); f.setsampwidth(2); f.setframerate(rate); f.writeframes(b"\x01\x02" * int(seconds * rate) * channels)
    return out.getvalue()


class Seller:
    """The two doors of provider.Transport. `fail`: what submit answers. `breaks`: the download does not come so many times."""

    def __init__(self, fail=None, breaks=0, price=None, data=None):
        self.fail, self.breaks, self.price, self.data, self.sent = fail, breaks, price, data or tone(), []

    def api(self, method, url, key, body=None, content_type="application/json", headers=None, timeout=90):
        if "/models/pricing?" in url:
            endpoint = provider.parse.parse_qs(url.split("?", 1)[1])["endpoint_id"][0]
            usd, unit = next((m["usd"][c], m["unit"]) for m in buy.LIST["models"].values() for c, e in m["model"].items() if e == endpoint)
            return {"prices": [{"endpoint_id": endpoint, "unit_price": self.price or usd, "unit": unit, "currency": "USD"}]}
        if method == "POST":
            self.sent.append((url.removeprefix(QUEUE), json.loads(body)))
            if self.fail: raise self.fail
            base = f"{QUEUE}pretend/requests/r{len(self.sent)}"
            return {"request_id": f"r{len(self.sent)}", "status_url": base + "/status", "response_url": base, "cancel_url": base + "/cancel"}
        if url.endswith("/status"): return {"status": "COMPLETED"}
        file = {"url": "https://files.example.com/a.wav"}
        return {"audio": [file], "seeds": [7]} if "mirelo" in self.sent[-1][0] else {"audio": file, "seed": 7}

    def download(self, url, timeout=300):
        if self.breaks: self.breaks -= 1; raise ProviderError("gone", code="odd_address")
        return self.data


class Case(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name).resolve()
        (self.root / "docs").mkdir()
        shutil.copy(PROJECT / "docs/RULINGS.md", self.root / "docs/RULINGS.md")
        self.what, self.gone, self.research = copy.deepcopy(buy.LIST), None, False
        for patch in (mock.patch.object(socket.socket, "connect", side_effect=AssertionError("a test tried to reach the network")), mock.patch.object(provider.time, "sleep", lambda _: None),
                      mock.patch.dict(os.environ, {"FAL_KEY": KEY})):
            patch.start()
            self.addCleanup(patch.stop)

    def page(self, url):
        want = SETTINGS["terms"]
        if url == want["provider_page"]: return f"<p>Last Updated: {want['provider_page_read']}</p>".encode()
        if url == want["licence_page"]: return want["licence_sentence"].encode()
        if url.startswith("https://api.fal.ai/v1/models?"):
            return json.dumps({"models": [{"endpoint_id": provider.parse.unquote(url.split("=", 1)[1]), "metadata": {"license_type": "research" if self.research else "commercial", "status": "active"}}]}).encode()
        return " ".join(f"<p>{one[k]}</p>" for m in buy.LIST["models"].values() for one in m["licence"] for k in ("of", "says") if one["page"] == url and one[k] != self.gone).replace("'", "&#8217;").encode()

    def trial(self, seller=None, reviewed=False):
        trial = buy.Trial(self.root, seller or Seller(), self.page, self.what)
        if not reviewed: trial.reviewed = lambda: None
        return trial

    def no(self, text, work, *args):
        with self.assertRaises((Refused, ProviderError)) as said: work(*args)
        self.assertIn(text, str(said.exception))


class Buying(Case):
    def test_one_try_is_sent_once_written_down_and_has_its_paper(self):
        seller = Seller()
        trial = self.trial(seller)
        file = trial.buy("hit_steel", "mirelo")
        self.assertEqual([("mirelo-ai/sfx2.1/text-to-audio/mono", {"prompt": self.what["cues"]["hit_steel"]["words"]["mirelo"], "num_samples": 1, "upload_audio_format": "wav", "duration": 1,
                                                                    "negative_prompt": self.what["models"]["mirelo"]["fixed"]["negative_prompt"]})], seller.sent)
        line, = trial.entries().values()
        self.assertEqual(("done", .015, "sound/hit_steel/mirelo-1"), (line["status"], line["reservedUsd"], line["jobDir"]))
        paper = record.read(file.parent / "asset.json")
        self.assertEqual((line["sha256"], 1, 1.0, 7), (paper["file"]["sha256"], paper["file"]["channels"], paper["file"]["seconds"], paper["seed"]))
        self.assertEqual(self.what["models"]["mirelo"]["licence"], paper["licence"])
        self.assertEqual(.015, self.trial().spent())
        self.assertEqual(.015, Studio(self.root).spent("sounds"), "the purse of all paid things counts it too")

    def test_every_order_is_ready(self):
        """What one take of each costs, and that nothing but words goes along."""
        whole = 0
        for cue, about in self.what["cues"].items():
            self.assertEqual(2, len(about["words"]), cue)
            for model in about["words"]:
                order = self.trial().order(cue, model)
                self.assertFalse([k for k in order["fields"] if "url" in k or k in ("audio", "image", "video")])
                self.assertIn(order["endpoint"], self.what["models"][model]["model"].values())
                whole += order["usd"]
        self.assertAlmostEqual(.2994, whole, 4)
        self.assertLessEqual(whole * self.what["limits"]["takes"], self.what["limits"]["usd"])

    def test_words_that_are_not_sent(self):
        for words in ("A great bell.", "Soft chimes of light", "No drums. A gong at the end."):
            self.what["cues"]["hit_steel"]["words"]["mirelo"] = words
            self.no("bell (R74)", self.trial().order, "hit_steel", "mirelo")
        self.what["cues"]["hit_steel"]["words"]["mirelo"] = "Drums, no bells, no voice."
        self.trial().order("hit_steel", "mirelo")
        self.what["models"]["mirelo"]["fixed"]["audio_url"] = "a.wav"
        self.no("only words", self.trial().order, "hit_steel", "mirelo")
        self.no("no cue is called", self.trial().order, "portal", "mirelo")
        self.no("is ordered from", self.trial().order, "hit_steel", "lyria")


class NotYetInTheGame(unittest.TestCase):
    def test_a_maker_for_the_trial_only_is_named_so_wherever_somebody_would_take_him(self):
        """A limit that stands in one place only is read by nobody who looks at another."""
        makers = {m["maker"].split()[0] for m in buy.LIST["models"].values() if m["sold_game"].startswith("Yes, for the trial only")}
        self.assertIn("Mirelo", makers)
        gaps = json.loads((PROJECT / "tools/sounds/gaps.json").read_text(encoding="utf-8"))["gaps"]
        for maker in makers:
            limit = f"No use in the game before a clear sentence from {maker} or fal.ai"
            named = [g for g in gaps if maker in g["model"]]
            self.assertTrue(named)
            for gap in named: self.assertIn(limit, gap.get("limit", ""), gap["file"])
            self.assertIn(limit, (PROJECT / "tools/sounds/README.md").read_text(encoding="utf-8"))
            rows = [row for row in (PROJECT / "docs/BORROWED.md").read_text(encoding="utf-8").splitlines() if row.startswith("|") and maker in row]
            self.assertTrue(rows)
            for row in rows: self.assertIn(limit, row)


class Money(Case):
    def refuses(self, text, cue="hit_steel", model="mirelo", seller=None):
        seller = seller or Seller()
        trial = self.trial(seller)
        before = trial.spent()
        self.no(text, trial.buy, cue, model)
        self.assertEqual(([], before), (seller.sent, self.trial().spent()))

    def held(self, usd, cue="arts_light", n=1, status="done"):
        ledger = self.trial().ledger
        ledger.commit(ledger.reserve({"jobDir": f"sound/{cue}/mirelo-{n}", "kind": "sound", "reservedUsd": usd}), status)

    def test_never_more_than_the_trial_may_cost(self):
        self.held(1.18)
        self.trial().buy("hit_steel", "mirelo")  # 1.195
        self.refuses("the trial has used 1.195 of 1.20 USD")

    def test_a_larger_number_in_the_list_does_not_help(self):
        self.what["limits"].update(usd=50, takes=50)
        self.held(1.19)
        self.refuses("of 1.20 USD")
        self.what["limits"]["usd"] = float("nan")
        self.refuses("must be a number")

    def test_three_takes_are_the_most(self):
        self.what["limits"]["takes"] = 50
        for _ in range(3): self.trial().buy("hit_steel", "mirelo")
        self.refuses("3 is the most")
        self.trial().buy("hit_steel", "stable_small")

    def test_what_may_have_been_taken_counts(self):
        self.no("may have been taken", self.trial(Seller(fail=ProviderError("no answer", code="no_answer"))).buy, "hit_steel", "mirelo")
        self.assertEqual(.015, self.trial().spent())
        self.assertEqual("unknown", next(iter(self.trial().entries().values()))["status"])

    def test_a_clear_no_costs_nothing(self):
        self.no("HTTP 422", self.trial(Seller(fail=ProviderError("HTTP 422", code="invalid_request", http=422))).buy, "hit_steel", "mirelo")
        self.assertEqual(0, self.trial().spent())
        self.trial().buy("hit_steel", "mirelo")

    def test_the_purse_of_all_paid_things_holds(self):
        other = self.root / "art-src/units/u01"
        ledger = buy.Studio(self.root).ledger("u01")
        ledger.commit(ledger.reserve({"jobDir": "still/a/level-0-1", "kind": "still", "reservedUsd": 38.99}), "done")
        self.assertTrue((other / "ledger.jsonl").is_file())
        self.refuses("the purse of 39 USD")

    def test_a_newer_word_on_money_stops_it(self):
        with open(self.root / "docs/RULINGS.md", "a", encoding="utf-8") as f: f.write("| R999 | Money for art | Stop buying | The person |\n")
        self.refuses("not the newest word on money")

    def test_another_price_stops_it(self): self.refuses("the price of mirelo-ai/sfx2.1/text-to-audio/mono is", seller=Seller(price=.5))

    def test_a_licence_that_changed_stops_it(self):
        for self.gone in ("Last updated: 2026-12-25", self.what["models"]["mirelo"]["licence"][0]["says"]): self.refuses("any more")
        self.gone, self.research = None, True
        self.refuses("Take another model")

    def test_a_model_without_two_yes_stops_it(self):
        self.what["models"]["mirelo"]["public_file"] = "Unclear"
        self.refuses("nobody wrote down")
        self.what["models"]["mirelo"].update(public_file="Yes", licence=[])
        self.refuses("nobody wrote down")

    def test_no_key_no_purchase(self):
        del os.environ["FAL_KEY"]
        self.refuses("FAL_KEY is not set")

    def test_the_key_is_in_no_file_and_no_text(self):
        secret = "aaaabbbb-1234:cccc9999dddd"
        out = io.StringIO()
        with mock.patch.dict(os.environ, {"FAL_KEY": secret}), redirect_stdout(out):
            self.assertEqual(1, buy.main(["buy", "hit_steel", "mirelo"], self.trial(Seller(fail=ProviderError(f"bad key {secret}", code="auth", http=401)))))
        for text in (out.getvalue(), *(p.read_text() for p in self.root.rglob("*.json*"))): self.assertNotIn("cccc9999dddd", text)


class Broken(Case):
    def test_one_try_before_the_next_and_what_was_paid_is_fetched(self):
        seller = Seller(breaks=1)
        trial = self.trial(seller)
        self.no("gone", trial.buy, "hit_steel", "mirelo")
        self.no("is not finished", trial.buy, "hit_steel", "stable_small")
        self.assertTrue(trial.resume().is_file())
        self.assertEqual((1, .015), (len(seller.sent), trial.spent()))
        self.assertIsNone(trial.resume())

    def test_stopped_before_the_number_came(self):
        self.trial().ledger.reserve({"jobDir": "sound/hit_steel/mirelo-1", "kind": "sound", "reservedUsd": .015})
        self.assertIsNone(self.trial().resume())
        self.assertEqual(.015, self.trial().spent())

    def test_what_is_no_sound_is_not_taken(self):
        for data in (b"<html>", b"RIFF\0\0\0\0WAVEfmt "):
            self.no("what came is", self.trial(Seller(data=data)).buy, "hit_steel", "mirelo")
        self.assertEqual(.03, self.trial().spent())
        self.assertEqual([], list(self.root.rglob("generated.wav")))


class OnlyTheReviewedTool(Case):
    def git(self, *words): return subprocess.run(["git", "-C", str(self.root), "-c", "user.name=t", "-c", "user.email=t@example.com", *words], check=True, capture_output=True, text=True).stdout.strip()

    def setUp(self):
        super().setUp()
        here = self.root / buy.WHERE
        shutil.copytree(buy.HERE, here, ignore=shutil.ignore_patterns("__pycache__"))
        self.git("init", "-q", "-b", "main")
        subprocess.run(["git", "init", "-q", "--bare", str(self.root / ".git/there.git")], check=True)
        self.git("remote", "add", "origin", str(self.root / ".git/there.git"))
        self.git("add", "-A"); self.git("commit", "-qm", "main"); self.main = self.git("rev-parse", "HEAD")
        self.git("switch", "-qc", "work"); self.git("push", "-q", "origin", "work")
        patch = mock.patch.object(Studio, "main", lambda _: self.main)
        patch.start(); self.addCleanup(patch.stop)

    def test_the_second_waits_until_the_first_is_pushed(self):
        self.trial(reviewed=True).buy("hit_steel", "mirelo")
        self.no("is not committed", self.trial(reviewed=True).buy, "hit_steel", "stable_small")
        self.git("add", "-A"); self.git("commit", "-qm", "bought")
        self.no("is not pushed", self.trial(reviewed=True).buy, "hit_steel", "stable_small")
        self.git("push", "-q", "origin", "work")
        self.trial(reviewed=True).buy("hit_steel", "stable_small")

    def test_changed_words_are_reviewed_first(self):
        (self.root / buy.WHERE / "trial.json").write_text("{}")
        self.git("add", "-A"); self.git("commit", "-qm", "other"); self.main = self.git("rev-parse", "HEAD")
        self.no("is not the one on main", self.trial(reviewed=True).buy, "hit_steel", "mirelo")


if __name__ == "__main__": unittest.main()
