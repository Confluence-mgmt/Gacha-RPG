import argparse
import sys
import traceback

from .run import run
from .settings import InputError

p = argparse.ArgumentParser(prog="run.sh", description="Cuts out, checks and packs the clips of one unit")
p.add_argument("command", choices=["run"])
p.add_argument("folder", help="the folder with unit.json")
p.add_argument("--out", required=True, help="where the atlases, animation.json, report.json and contact_sheet.png go")
p.add_argument("--action", action="append", help="only look at this action: report and sheet, no pack. Repeat for more")
p.add_argument("--partial", action="store_true", help="pack although actions are missing")
a = p.parse_args()
try: report = run(a.folder, a.out, a.action, a.partial)
except InputError as e: print(f"art: {e}", file=sys.stderr); sys.exit(2)
except Exception:  # Our own mistake. Exit 1 would read as "retake the clip".
    traceback.print_exc()
    print("art: this is a fault in the art tools, not in the clip", file=sys.stderr); sys.exit(3)
for n in report["notes"]: print(f"look here: {n}")
for name, r in report["actions"].items():
    print(f"{name}: {'passed' if r['ok'] else 'FAILED'}" + (f" (guessed: {', '.join(r['guessed'])})" if r["guessed"] else ""))
    for n in r["notes"]: print(f"  look here: {n}")
    for c in r["checks"]:
        if not c["ok"]: print(f"  {c['check']}: {c['say']} (measured {c['value']}, allowed {c['limit']})")
sys.exit(0 if report["ok"] else 1)
