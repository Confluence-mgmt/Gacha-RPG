"""Our art jobs: one approved still and one action in, one clip and its asset.json out. Or words in, one still out. See ../README.md."""
import json
import math
from pathlib import Path

JOBS = Path(__file__).resolve().parent.parent
PROJECT = JOBS.parent.parent.parent
SETTINGS = json.loads((JOBS / "settings.json").read_text(encoding="utf-8"))


class Refused(Exception):
    """We said no before anything was sent or paid. The text tells the person what to do."""


def amount(value, what):
    """Money must be a real number. NaN is smaller than nothing and larger than nothing, so it would pass every limit."""
    if type(value) not in (int, float) or not math.isfinite(value) or value < 0: raise Refused(f"{what} must be a number, 0 or more. It is {value!r}")
    return value
