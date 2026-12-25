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
    share = SETTINGS["kinds"][kind]["fps"] / SETTINGS["fps"]
    table = {}
    for name, row in SETTINGS["actions"].items():
        if row.get("only", kind) != kind: continue
        table[name] = dict(row, frames=half_up(row["frames"] * share), hits=[half_up(h * share) for h in row.get("hits", [])],
                           loop="loop_from" in row, loop_from=half_up(row.get("loop_from", 0) * share))
    return table
