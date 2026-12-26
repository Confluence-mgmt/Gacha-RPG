#!/usr/bin/env python3
"""The whole way of a hero made of key poses, for free: a drawn figure, pretend sellers, no key, no connection.

  python3 tools/art/demo.py <new folder>

still -> jobs of three ways -> grid reader -> unit.json with holds -> pack -> comparison. Then open compare/compare_skill.webp there."""
import json
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent


def tool(name, *words):
    done = subprocess.run([str(HERE / name / "run.sh"), *map(str, words)], capture_output=True, text=True)
    if done.returncode: sys.exit(f"demo: {name}/run.sh {words[0]} failed\n{done.stdout}{done.stderr}")
    return done.stdout


def main():
    if len(sys.argv) != 2 or sys.argv[1].startswith("-"): sys.exit(__doc__)
    root = Path(sys.argv[1]).resolve()
    if root.exists() and any(root.iterdir()): sys.exit(f"demo: {root} is not empty. Take a new folder")
    root.mkdir(parents=True, exist_ok=True)
    print(tool("jobs", "demo", root, "--poses"), end="")
    about = json.loads((root / "demo.json").read_text(encoding="utf-8"))
    still, weapon = root / about["still"], about["weapon"]
    ways = []
    for way, actions in about["ways"].items():
        unit, rows = root / "units" / way, {}
        for action, pictures in actions.items():
            for i, picture in enumerate(pictures, 1):
                name = f"poses/{action}_{i}/{action}_{i}.png"
                said = tool("post", "grid", root / picture, "--still", still, "--weapon", ",".join(str(v) for p in weapon for v in p), "--out", unit / name)
                print(f"way {way}, {action} {i}: {said.splitlines()[-1]}")
                rows.setdefault(action, {"poses": []})["poses"].append({"picture": name})
        rows["skill"]["hit"] = 2
        (unit / "still.png").write_bytes(still.read_bytes())
        (unit / "unit.json").write_text(json.dumps({"unit": "u01", "kind": "unit", "pixels": True, "master": "still.png", "weapon": weapon, "actions": rows}, indent=2) + "\n", encoding="utf-8")
        tool("post", "run", unit, "--partial", "--out", root / "packs" / way)
        ways += ["--way", f"{way.upper()}={root / 'packs' / way}"]
    print(tool("post", "compare", *ways, "--action", "skill", "--out", root / "compare"), end="")
    print("Nothing was sent, nothing was paid.")


if __name__ == "__main__": main()
