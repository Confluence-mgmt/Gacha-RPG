"""The purse: how much of the person's money all paid jobs together may take, and which ruling says so.

`usd_trial` in settings.json is the sum, `usd_trial_ruling` the ruling in docs/RULINGS.md that gives it. More than the ruling
gives stops every job, so nobody raises the sum by changing one number.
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
    sums = [float(n) for n in re.findall(r"(\d+(?:\.\d+)?) dollars", row)]
    if not sums: raise Refused(f"settings.json: the ruling {by} names no sum in dollars")
    if limits["usd_trial"] > max(sums): raise Refused(f"settings.json: usd_trial is {limits['usd_trial']} USD, but {by} gives {max(sums):g} USD. More money needs a new ruling by the person")
