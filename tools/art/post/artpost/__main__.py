import argparse
import sys

from .run import run
from .settings import InputError

p = argparse.ArgumentParser(prog="run.sh", description="Cuts out, checks and packs the clips of one unit")
p.add_argument("command", choices=["run"])
p.add_argument("folder", help="the folder with unit.json")
p.add_argument("--out", required=True, help="where the atlases, animation.json, report.json and contact_sheet.png go")
p.add_argument("--action", action="append", help="only this action, for a quick look at one new clip. Repeat for more")
p.add_argument("--partial", action="store_true", help="pack although actions are missing")
a = p.parse_args()
try: report = run(a.folder, a.out, a.action, a.partial or bool(a.action))
except InputError as e: print(f"art: {e}", file=sys.stderr); sys.exit(2)
for name, r in report["actions"].items():
    print(f"{name}: {'passed' if r['ok'] else 'FAILED'}" + (f" (guessed: {', '.join(r['guessed'])})" if r["guessed"] else ""))
    for c in r["checks"]:
        if not c["ok"]: print(f"  {c['check']}: {c['say']} (measured {c['value']}, allowed {c['limit']})")
sys.exit(0 if report["ok"] else 1)
