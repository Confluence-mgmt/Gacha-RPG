"""Our art jobs: one approved still and one action in, one clip and its asset.json out. See ../README.md."""
import json
import sys
from pathlib import Path

JOBS = Path(__file__).resolve().parent.parent
PROJECT = JOBS.parent.parent.parent
FORGE = JOBS.parent / "forge"
SETTINGS = json.loads((JOBS / "settings.json").read_text(encoding="utf-8"))
sys.path.insert(0, str(FORGE / "scripts"))


class Refused(Exception):
    """We said no before anything was sent or paid. The text tells the person what to do."""
