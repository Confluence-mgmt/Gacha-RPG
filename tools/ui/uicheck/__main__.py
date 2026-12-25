import subprocess, sys
from pathlib import Path

from .check import check_capture, check_screen
from .judge import PROJECT, judge_folder
from .layout import Bad

USAGE = """tools/ui/run.sh check <folder>... | check --project | judge <screen folder> <new folder>
Exit: 0 all is well, 1 faults were found, 2 it could not start."""


def screens(args):
    if args == ["--project"]:
        git = subprocess.run(["git", "ls-files", "-co", "--exclude-standard", "-z", "--", "captures.json", "**/captures.json"], cwd=PROJECT, capture_output=True, text=True, check=True)
        return [(PROJECT / n).parent for n in sorted(set(git.stdout.split("\0"))) if n and (PROJECT / n).is_file()]
    out = []
    for a in map(Path, args):
        if (a / "layout.json").is_file() or (a / "captures.json").is_file(): out.append(a); continue
        below = [p.parent for p in sorted(a.rglob("captures.json"))]
        if not below: raise Bad(f"{a}: no captures.json there or below")
        out += below
    return out


def main(args):
    if args[:1] == ["check"] and len(args) > 1:
        faults = 0
        found = screens(args[1:])
        for s in found:
            s = s.resolve()
            bad = check_capture(s) if (s / "layout.json").is_file() else check_screen(s)
            print(f"{s}: {'ok' if not bad else f'{len(bad)} faults'}")
            for f in bad: print(f"  {f.where or '-'}  {f.check}  {f.say}" + ("" if f.id in f.say else f"  ({f.id})"))
            faults += len(bad)
        print(f"ui: {'ok' if not faults else 'FAILED'}, {len(found)} screens, {faults} faults")
        return 1 if faults else 0
    if args[:1] == ["judge"] and len(args) == 3:
        key = judge_folder(args[1], args[2])
        print(f"ui: {len(key)} pictures, brief.md and table.md are in {Path(args[2]).resolve()}\nThe key, not for the judge:")
        for new, old in key.items(): print(f"  {new}  {old}")
        if not any(n.startswith("clip-") for n in key): print("note: there is no clip. A judge cannot see the row Life in still pictures")
        return 0
    print(USAGE, file=sys.stderr); return 2


try: sys.exit(main(sys.argv[1:]))
except Bad as e: print(f"ui: {e}", file=sys.stderr); sys.exit(2)
