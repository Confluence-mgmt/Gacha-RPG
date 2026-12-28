"""The purse: how much of the person's money all paid jobs together may take, and which ruling says so.

`usd_trial` in settings.json is the sum, `usd_trial_ruling` the ruling in docs/RULINGS.md that gives it. More than the ruling
gives stops every job, so nobody raises the sum by changing one number. The row must be the newest "Money for art", and say the sum once in the
words "<number> dollars of credit". Other sums in it (per hero, what was before) do not count.

What is a newer word on money is read generously: however the line is indented, set bold or titled. One too many stops the
jobs until somebody has looked; one overlooked would spend money the person took back.
"""
import re

from . import PROJECT, Refused, amount


def _plain(line):
    """Without the signs that only make it look nice."""
    return re.sub(r"\s+", " ", re.sub(r"[*_`~]|<[^>]*>|&nbsp;", " ", re.sub(r"\[([^\]]*)\]\([^)]*\)", r"\1", line)))


def odd_rows(text):
    """The rows of a table whose first cell is no ruling. Such a row may be a newer word on money that nobody would count."""
    for line in text.splitlines():
        plain = _plain(line).strip()
        if plain.count("|") < 2: continue
        first = plain.removeprefix("|").split("|")[0].strip()
        if first == "#" or re.fullmatch(r"[\s|:-]+", plain) or re.fullmatch(r"R ?\d+", first, re.I): continue
        yield plain[:80]


def rows_of(text):
    """(number, title, all of it) of each line that begins with a ruling, in a table or not."""
    for line in text.splitlines():
        plain = _plain(line)
        found = re.match(r"[\W_]*R\s?(\d+)\b(.*)", plain, re.I)
        if found: yield int(found[1]), next((c for c in found[2].split("|") if re.search(r"\w", c)), ""), plain


def is_money(title, row):
    """Is it about the money for art? A title with a word for money is enough, or a sum of credit anywhere in the row."""
    return bool(re.search(r"\b(money|budget|credits?|dollars?|usd|purse|spend\w*|costs?|funds?|fal|buy\w*|bought|purchas\w*|pay\w*|paid|pictures only)\b|\$", title, re.I) or re.search(r"\d\s?(dollars?|usd) of credit|(credit|budget|money) (at|with) fal|\bfal\.ai\b.*(\d\s?(dollars?|usd)\b|\$\s?\d)", row, re.I))


def check(limits, rulings=PROJECT / "docs" / "RULINGS.md"):
    amount(limits.get("usd_trial"), "settings.json: usd_trial")
    by = limits.get("usd_trial_ruling")
    if not isinstance(by, str) or not re.fullmatch(r"R\d+", by): raise Refused("settings.json: usd_trial names no ruling. Beside it stands usd_trial_ruling, such as \"R89\": the ruling in docs/RULINGS.md in which the person gave the money")
    try: text = rulings.read_text(encoding="utf-8")
    except (OSError, ValueError): raise Refused("docs/RULINGS.md cannot be read, so nobody knows how much money may be spent") from None
    odd = next(odd_rows(text), None)
    if odd: raise Refused(f"docs/RULINGS.md: the first cell of this row is not R<number>, so nobody knows whether it is a newer word on money: {odd}")
    rows = list(rows_of(text))
    mine = [r for r in rows if r[0] == int(by[1:])]
    if not mine: raise Refused(f"settings.json: the ruling {by} is not in docs/RULINGS.md")
    if len(mine) > 1: raise Refused(f"docs/RULINGS.md: {by} stands there {len(mine)} times. Which one counts?")
    _, title, row = mine[0]
    if "money for art" not in title.lower(): raise Refused(f"settings.json: the ruling {by} is not about money for art")
    newest = max((n for n, t, r in rows if is_money(t, r)), default=0)
    if newest > int(by[1:]): raise Refused(f"settings.json: {by} is not the newest word on money, R{newest} stands too. Set usd_trial and usd_trial_ruling to what R{newest} says. If it is about other money, its title must not name money")
    sums = [float(n) for n in re.findall(r"(?<![\d.,])(\d+(?:\.\d+)?) dollars of credit", row)]
    if len(sums) != 1: raise Refused(f"docs/RULINGS.md: the ruling {by} must name its sum exactly once in the words \"<number> dollars of credit\", it does so {len(sums)} times")
    if limits["usd_trial"] > sums[0]: raise Refused(f"settings.json: usd_trial is {limits['usd_trial']} USD, but {by} gives {sums[0]:g} USD. More money needs a new ruling by the person")
