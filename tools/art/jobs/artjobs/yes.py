"""The person's yes to a sum, one small file for each: art-src/yes/<unit>-<step>-<day>.json.

  {"schema": "yes.v1", "unit": "u01", "step": "true_arts", "shows": "figure", "usd": 1.0, "said_on": "2026-12-31",
   "words": "what the person said", "mannequins": ["<sha256 of the grey picture the person saw>"]}

The orchestrator writes it after the person said it, and it counts from the day it stands on main. Nothing in this tool writes
one. It is used up by the ledger alone: what was bought for hero and step is taken off the sum, by whatever job.
"""
import json
import re
from datetime import datetime, timezone

from . import Refused, amount, reviewed

FIELDS = {"schema", "unit", "step", "shows", "usd", "said_on", "words", "mannequins"}
SHA = re.compile(r"[0-9a-f]{64}")


def read(name, data):
    where = f"{reviewed.YES}/{name}"
    try: said = json.loads(data)
    except ValueError: raise Refused(f"{where} cannot be read") from None
    if not isinstance(said, dict) or set(said) != FIELDS or said["schema"] != "yes.v1": raise Refused(f"{where} has other fields than a yes: {', '.join(sorted(FIELDS))}")
    if name != f"{said['unit']}-{said['step']}-{said['said_on']}.json": raise Refused(f"{where}: its name is <unit>-<step>-<day>.json, as in the file. So one day holds one yes for one picture")
    amount(said["usd"], f"{where}: usd")
    try: day = datetime.strptime(said["said_on"], "%Y-%m-%d").date()
    except (ValueError, TypeError): raise Refused(f"{where}: said_on is a day such as 2026-12-31") from None
    if day > datetime.now(timezone.utc).date(): raise Refused(f"{where}: said_on lies in the future")
    if not isinstance(said["words"], str) or not said["words"].strip(): raise Refused(f"{where}: words holds what the person said")
    if said["shows"] not in ("figure", "thing"): raise Refused(f"{where}: shows is \"figure\" or \"thing\"")
    seen = said["mannequins"]
    if not isinstance(seen, list) or not all(isinstance(s, str) and SHA.fullmatch(s) for s in seen) or bool(seen) != (said["shows"] == "figure"):
        raise Refused(f"{where}: mannequins lists the sha256 of each grey picture the person saw, and is empty for a thing")
    return said


def to(files, unit, step, shows, most):
    """(the sum the person gave for this picture, the mannequins they saw). No yes, no purchase."""
    mine = [said for name, data in sorted(files.items()) if (said := read(name, data))["unit"] == unit and said["step"] == step]
    if not mine: raise Refused(f"the person has not said yes to a sum for {unit} {step}. Ask first. The orchestrator then writes it into {reviewed.YES}/, on main (R95, R97)")
    if any(said["shows"] != shows for said in mine): raise Refused(f"the person said yes to a {mine[0]['shows']} for {unit} {step}, this job makes a {shows}")
    return min(most, sum(said["usd"] for said in mine)), {s for said in mine for s in said["mannequins"]}
