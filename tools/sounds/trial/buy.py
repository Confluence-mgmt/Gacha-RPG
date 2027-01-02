"""Buys one try of a sound for the trial of T-277, and not one more. README.md says how.

    tools/sounds/trial/run.sh list                     what was ordered, bought and spent. Free
    tools/sounds/trial/run.sh look                     reads licences and prices again. Free
    tools/sounds/trial/run.sh buy <cue> <model>        one try. COSTS MONEY
    tools/sounds/trial/run.sh resume                   fetches what was paid and did not arrive. Free

Ledger, purse, key and the client of fal.ai are those of tools/art/jobs: it is the same money, so it is counted in one place.
Only words are sent, never a file, so no recording of anybody can go along.
"""
import hashlib
import html
import json
import os
import re
import sys
from http.client import HTTPException
from pathlib import Path
from urllib import parse

from artjobs import PROJECT, Refused, amount, guard, keys, provider, purse, record, reviewed, terms
from artjobs.job import LIMITS, Studio, _Door
from artjobs.provider import API, Client, ProviderError

HERE = Path(__file__).resolve().parent
WHERE = "tools/sounds/trial"
LIST = json.loads((HERE / "trial.json").read_text(encoding="utf-8"))
UNIT = "sounds"  # its ledger lies beside those of the heroes, so the purse of R89 and R115 counts it
# The hard end. trial.json may say less, never more.
MOST_USD, MOST_TAKES = 1.20, 3
RINGS = re.compile(r"\b(bells?|chimes?|gongs?|tubular|glockenspiel|jingl\w*)\b", re.I)  # R74
NOT = re.compile(r"\bno (?:[\w ]+, )*[\w ]+", re.I)


def plain(page):
    """The words of a page, without what is only for the browser."""
    page = re.sub(r"(?is)<(script|style)\b.*?</\1>", " ", page.decode("utf-8", "replace"))
    text = html.unescape(re.sub(r"<[^>]+>", " ", page)).replace("\u2019", "'")
    return re.sub(r"\s+", " ", re.sub("[\u200b\u200c\u200d\ufeff]", "", text))


class Trial:
    def __init__(self, root=PROJECT, door=None, get=terms.fetch, what=None):
        self.root, self.get, self.what = Path(root).resolve(), get, what or LIST
        self.door = door or provider.Transport()
        self.studio = Studio(self.root, fal=self.door, get=get)
        self.home = self.studio.home / UNIT
        self.ledger = self.studio.ledger(UNIT)

    # ---- what can say no

    def order(self, cue, model):
        """{endpoint, fields, usd}: what is sent, all of it out of trial.json."""
        if cue not in self.what["cues"]: raise Refused(f"no cue is called {cue}. There are {', '.join(self.what['cues'])}")
        about = self.what["cues"][cue]
        if model not in about["words"]: raise Refused(f"{cue} is ordered from {' or '.join(about['words'])}")
        words, seller, channels = about["words"][model], self.what["models"][model], str(about["channels"])
        guard.check_text(words, f"{cue}, {model}")
        if RINGS.search(NOT.sub("", words)): raise Refused(f"{cue}, {model}: the words ask for a bell (R74)")
        fields = {"prompt": words, **seller["fixed"]}
        if seller["length"]: fields[seller["length"]] = about["seconds"]
        if any("url" in key or "http" in str(value) for key, value in fields.items()): raise Refused(f"{cue}, {model}: only words are sent, no file and no address")
        usd = amount(seller["usd"][channels], f"trial.json: the price of {model}") * (about["seconds"] if seller["unit"] == "seconds" else 1)
        if not usd: raise Refused(f"trial.json: {model} has no price")
        return {"endpoint": seller["model"][channels], "fields": fields, "usd": round(usd, 6)}

    def licence(self, model):
        """The sentences that allow our use stand there today, on the maker's own pages. What was read goes into the paper of the file."""
        seller = self.what["models"][model]
        if not seller["licence"] or not all(seller[k].startswith("Yes") for k in ("sold_game", "public_file")): raise Refused(f"{model}: nobody wrote down that it may be sold in a game and lie in a public repository")
        for one in seller["licence"]:
            try: text = plain(self.get(one["page"]))
            except (OSError, HTTPException) as e: raise Refused(f"{one['page']} cannot be read today ({type(e).__name__}), so nothing is bought") from None
            for part in (one["of"], one["says"]):
                if part not in text: raise Refused(f"{one['page']} does not say \"{part}\" any more. Read it again before anything is bought")
        return seller["licence"]

    def price(self, model, endpoint, channels, key):
        """What fal.ai asks today is what we count with."""
        seller = self.what["models"][model]
        try: rows = self.door.api("GET", f"{API}v1/models/pricing?{parse.urlencode({'endpoint_id': endpoint})}", key).get("prices")
        except ProviderError as e: raise Refused(f"the price of {endpoint} cannot be read today ({e}), so nothing is bought") from None
        now = [(r.get("unit_price"), r.get("unit"), r.get("currency")) for r in rows or [] if isinstance(r, dict) and r.get("endpoint_id") == endpoint]
        if now != [(seller["usd"][channels], seller["unit"], "USD")]: raise Refused(f"the price of {endpoint} is {now} today, trial.json says {seller['usd'][channels]} USD for each of {seller['unit']}. Nothing was sent")

    def entries(self):
        """All that was ever reserved here, also in another folder, on main, or in a commit that is gone."""
        return self.studio.lines(UNIT)

    def spent(self): return round(sum(Studio.cost(line, UNIT) for line in self.entries().values()), 6)

    def afford(self, cue, model, usd):
        limits, lines = self.what["limits"], self.entries()
        most, takes = min(amount(limits["usd"], "trial.json: usd"), MOST_USD), min(amount(limits["takes"], "trial.json: takes"), MOST_TAKES)
        waiting = [line["jobDir"] for line in lines.values() if line["status"] == "reserved"]
        if waiting: raise Refused(f"{waiting[0]} is not finished. One try before the next: run.sh resume")
        before = [line for line in lines.values() if line["jobDir"].startswith(f"sound/{cue}/{model}-") and line["status"] not in ("not_sent", "failed")]
        if len(before) >= takes: raise Refused(f"{cue} was bought {len(before)} times from {model}, {takes} is the most")
        if self.spent() + usd > most + 1e-9: raise Refused(f"the trial has used {self.spent():.3f} of {most:.2f} USD, this try costs {usd:.3f}. Nothing was sent")
        purse.check(LIMITS, self.root / "docs" / "RULINGS.md")
        whole = sum(map(self.studio.spent, self.studio.units())) + self.studio.elsewhere()
        if whole + usd > LIMITS["usd_trial"] + 1e-9: raise Refused(f"the purse of {LIMITS['usd_trial']} USD has used {whole:.2f}, this try costs {usd:.3f}. Nothing was sent")
        return 1 + max((int(line["jobDir"].rsplit("-", 1)[1]) for line in lines.values() if line["jobDir"].startswith(f"sound/{cue}/{model}-")), default=0)

    def reviewed(self):
        """Only the tool, the words and the limits that lie on main spend money, and the purchase before this one is pushed."""
        main = self.studio.main()
        ours = {f"{WHERE}/{p.relative_to(HERE).as_posix()}": reviewed._blob(p.read_bytes()) for p in HERE.rglob("*") if p.is_file() and "__pycache__" not in p.parts}
        if ours != reviewed._tree(self.root, main, WHERE): raise Refused(f"{WHERE} is not the one on main. Money is spent only by the reviewed tool")
        place = f"art-src/units/{UNIT}"
        if reviewed._git(self.root, "status", "--porcelain", "--untracked-files=all", "--", place).strip(): raise Refused(f"{place} holds something that is not committed. Commit and push the last purchase first: scripts/save-work.sh")
        branch = reviewed._git(self.root, "branch", "--show-current").decode().strip()
        there = reviewed._git(self.root, "ls-remote", "origin", f"refs/heads/{branch}").decode().split() if branch else []
        if not there or there[0] != reviewed._git(self.root, "rev-parse", "HEAD").decode().strip(): raise Refused("the last purchase is not pushed. Push this branch first: scripts/save-work.sh")

    # ---- the one step that costs money

    def buy(self, cue, model):
        order = self.order(cue, model)
        key = keys.use("FAL_KEY")
        if not key: raise Refused("FAL_KEY is not set on this machine. Where a proxy adds the real key, any word will do. Nothing was sent")
        channels = str(self.what["cues"][cue]["channels"])
        with reviewed.lock(self.root), record.lock(self.root):
            self.reviewed()
            licence = self.licence(model)
            terms.read(self.root, order["endpoint"], self.get)  # fal.ai: still for commercial use, and its own terms are those we read
            self.price(model, order["endpoint"], channels, key)
            take = self.afford(cue, model, order["usd"])
            place = f"sound/{cue}/{model}-{take}"
            number = self.ledger.reserve({"jobDir": place, "provider": "fal", "model": order["endpoint"], "kind": "sound", "reservedUsd": order["usd"], "trial": "T-277"})
            # The paper lies there before anything is sent, so what arrives later always has one.
            out = self.home / place
            out.mkdir(parents=True)
            record.write(out, {"schema": "asset.v1", "unit": UNIT, "kind": "sound", "cue": cue, "file": None, "provider": "fal.ai", "model": order["endpoint"], "maker": self.what["models"][model]["maker"],
                               "sent": order["fields"], "bought_on": record.now(), "licence": licence, "reservation": number, "cost": {"usd": order["usd"], "state": "list_price"}, "trial": "T-277",
                               "about": "Made by a model, for the trial of T-277. Not in the app"})
            client, end = Client(_Door(self.door), key), "unknown"
            try:
                ticket = client.submit(order["endpoint"], order["fields"])
                self.ledger.note(number, **ticket)
                end = None  # From here on the ledger knows how to fetch it.
            except ProviderError as e:
                end = None
                self.ledger.commit(number, "failed" if getattr(e, "refused", False) else "not_sent" if e.code == "not_sent" else "unknown", code=e.code or "unknown", why=str(e))
                raise
            finally:
                if end: self.ledger.commit(number, end, code=end, why="stopped in the middle")
        return self.fetch(number, client)

    def resume(self):
        """Fetches what was taken and did not arrive. Sends nothing that costs."""
        waiting = [n for n, line in self.entries().items() if line["status"] == "reserved"]
        if not waiting: return None
        number, line = waiting[0], self.entries()[waiting[0]]
        if not line.get("requestId"):
            self.ledger.commit(number, "unknown", code="unknown", why="stopped before the seller gave a number. It counts as paid")
            return None
        return self.fetch(number, Client(_Door(self.door), keys.use("FAL_KEY")))

    def fetch(self, number, client, seconds=900):
        line = self.entries()[number]
        out = self.home / line["jobDir"]
        try:
            answer = client.result(line, seconds)
            files = answer.get("audio")
            url = (files[0] if isinstance(files, list) and files else files or {}).get("url")
            if not isinstance(url, str): raise ProviderError("the request is done, but the answer names no sound", code="no_file", final=True)
            data = client.download(url)
            about = sound(data)
        except ProviderError as e:
            if e.final: self.ledger.commit(number, "unknown", outcome="failed", code=e.code, why=str(e))
            raise
        new = out / ".new"
        with open(new, "wb") as file: file.write(data); file.flush(); os.fsync(file.fileno())
        os.replace(new, out / "generated.wav")
        seeds = answer.get("seeds")
        seed = answer.get("seed", seeds[0] if isinstance(seeds, list) and seeds else None)
        paper = record.read(out / "asset.json")
        record.write(out, {**paper, "file": {**record.file_of(out / "generated.wav"), **about}, "seed": seed if type(seed) is int else None})
        self.ledger.commit(number, "done", sha256=hashlib.sha256(data).hexdigest())
        return out / "generated.wav"


def sound(data):
    """Is it the .wav we ordered? Its length and form. Some write a .wav as floating point, which Python's own reader does not know: then only the head is read."""
    if data[:4] != b"RIFF" or data[8:12] != b"WAVE": raise ProviderError("what came is no .wav file", code="odd_file", final=True)
    at, form = 12, None
    while at + 8 <= len(data):
        name, size = data[at:at + 4], int.from_bytes(data[at + 4:at + 8], "little")
        if name == b"fmt " and at + 24 <= len(data): form = (int.from_bytes(data[at + 10:at + 12], "little"), int.from_bytes(data[at + 12:at + 16], "little"), int.from_bytes(data[at + 16:at + 20], "little"), int.from_bytes(data[at + 22:at + 24], "little"))
        if name == b"data" and form and form[2]: return {"channels": form[0], "rate": form[1], "bits": form[3], "seconds": round(min(size, len(data) - at - 8) / form[2], 3)}
        at += 8 + size + size % 2
    raise ProviderError("what came is a .wav file without sound", code="odd_file", final=True)


def main(words, trial=None):
    trial = trial or Trial()
    try:
        if words == ["list"]:
            for cue, about in trial.what["cues"].items():
                for model in about["words"]: print(f"{cue} {model}: {trial.order(cue, model)['usd']:.4f} USD a try")
            for line in trial.entries().values(): print(f"{line['jobDir']}: {line['status']}, {Studio.cost(line, UNIT):.4f} USD")
            print(f"spent {trial.spent():.4f} of {min(trial.what['limits']['usd'], MOST_USD):.2f} USD")
        elif words == ["look"]:
            for model in trial.what["models"]: trial.licence(model)
            for cue, about in trial.what["cues"].items():
                for model in about["words"]:
                    endpoint = trial.order(cue, model)["endpoint"]
                    terms.read(trial.root, endpoint, trial.get)
                    trial.price(model, endpoint, str(about["channels"]), keys.use("FAL_KEY") or "none")
                    print(f"{cue} {model}: licence and price are as written down")
        elif words == ["resume"]: print(trial.resume() or "nothing is waiting")
        elif len(words) == 3 and words[0] == "buy":
            print(trial.buy(*words[1:]))
            print("Now: scripts/save-work.sh \"T-277: bought ...\", then listen and measure, then the next")
        else: print(__doc__); return 2
    except (Refused, ProviderError) as e: print(f"no: {keys.clean(str(e))}"); return 1
    return 0


if __name__ == "__main__":
    sys.stdout, sys.stderr = keys.Clean(sys.stdout), keys.Clean(sys.stderr)
    sys.exit(main(sys.argv[1:]))
