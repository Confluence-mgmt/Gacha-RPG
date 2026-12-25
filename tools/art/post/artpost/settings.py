"""The timing table and limits of settings.json, and the one kind of error that means "your input is wrong"."""
import json
from pathlib import Path

SETTINGS = json.loads((Path(__file__).resolve().parent.parent / "settings.json").read_text(encoding="utf-8"))
LIMITS = SETTINGS["limits"]


class InputError(Exception):
    """The files handed in cannot be used. Not a quality fault: a retake would not help."""


def half_up(x):
    return int(x + 0.5)


def timing(kind):
    """The actions a unit of this kind needs. Bosses play fewer frames in a second, so the same action keeps its length."""
    if kind not in SETTINGS["kinds"]: raise InputError(f"unknown kind '{kind}'. Known: {', '.join(SETTINGS['kinds'])}")
    share, table = SETTINGS["kinds"][kind]["fps"] / SETTINGS["fps"], {}
    when = lambda n: half_up((n - 1) * share + 1)  # Frame 1 starts at once, whatever the speed.
    for name, row in SETTINGS["actions"].items():
        if row.get("only", kind) != kind: continue
        row = dict(row, loop="loop_from" in row, loop_from=when(row.get("loop_from", 1)), hits=[])
        if "timing" in row:
            wind, wait, _, _, stay, _ = row["timing"]
            hit, count = when(wind + wait + 2), half_up(sum(row["timing"]) * share)
            wait, stay = half_up(wait * share), half_up(stay * share)
            row.update(frames=count, hits=[hit], smear=hit - 1, timing=[hit - 2 - wait, wait, 1, 1, stay, count - hit - stay])
        else: row["frames"] = half_up(row["frames"] * share)
        table[name] = row
    return table


def phases(row):
    """What each frame is, in words, as (word, first frame, last frame). Only for actions that hit."""
    out, first = [], 1
    for word, n in zip(("wind up", "held", "smear", "HIT", "held", "recover"), row.get("timing", ())):
        if n: out.append((word, first, first + n - 1))
        first += n
    return out
