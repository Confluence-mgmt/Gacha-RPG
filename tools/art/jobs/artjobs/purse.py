"""The purse: how much of the person's money all paid jobs together may take, and which ruling says so.

`usd_trial` in settings.json is the sum, `usd_trial_ruling` the ruling in docs/RULINGS.md that gives it. More than the ruling
gives stops every job, so nobody raises the sum by changing one number. The row must be the newest "Money for art", and say the sum once in the
words "<number> dollars of credit". Other sums in it (per hero, what was before) do not count.
"""
import re

from . import PROJECT, Refused


def check(limits, rulings=PROJECT / "docs" / "RULINGS.md"):
    by = limits.get("usd_trial_ruling")
    if not isinstance(by, str) or not re.fullmatch(r"R\d+", by): raise Refused("settings.json: usd_trial names no ruling. Beside it stands usd_trial_ruling, such as \"R89\": the ruling in docs/RULINGS.md in which the person gave the money")
    try: rows = rulings.read_text(encoding="utf-8").splitlines()
    except OSError: raise Refused("docs/RULINGS.md cannot be read, so nobody knows how much money may be spent") from None
    row = next((r for r in rows if re.match(rf"\|\s*{by}\s*\|", r)), None)
    if row is None: raise Refused(f"settings.json: the ruling {by} is not in docs/RULINGS.md")
    if "money for art" not in row.split("|")[2].lower(): raise Refused(f"settings.json: the ruling {by} is not about money for art")
    money = [m[1] for m in (re.match(r"\|\s*R(\d+)\s*\|[^|]*money for art[^|]*\|", r, re.I) for r in rows) if m]
    newest = max(money, key=int)
    if int(newest) > int(by[1:]): raise Refused(f"settings.json: {by} is not the newest word on money, R{newest} stands too. Set usd_trial and usd_trial_ruling to what R{newest} says")
    sums = [float(n) for n in re.findall(r"(?<![\d.,])(\d+(?:\.\d+)?) dollars of credit", row)]
    if len(sums) != 1: raise Refused(f"docs/RULINGS.md: the ruling {by} must name its sum exactly once in the words \"<number> dollars of credit\", it does so {len(sums)} times")
    if limits["usd_trial"] > sums[0]: raise Refused(f"settings.json: usd_trial is {limits['usd_trial']} USD, but {by} gives {sums[0]:g} USD. More money needs a new ruling by the person")
