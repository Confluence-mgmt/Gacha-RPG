#!/usr/bin/env python3
"""The .meta files Unity wants beside every file and folder. Without Unity at hand, this makes them.

  python3 -I client/ci/meta.py check [client folder]   red when one is missing, left behind, without a guid or doubled
  python3 -I client/ci/meta.py fix [client folder]     makes the missing ones. Unity fills in the rest when it opens the project
"""
import re, sys, uuid
from collections import defaultdict
from pathlib import Path

GUID = re.compile(r"^guid: ([0-9a-f]{32})\s*$", re.M)
# Made by client/ci/prepare.sh, not committed.
MADE = {"Assets/Plugins/NuGet", "Assets/Plugins/NuGet.meta"}


def skipped(root, path):
    """What Unity itself passes over (its manual, "Special folder names"), and what prepare.sh made."""
    name, where = path.name, path.relative_to(root).as_posix()
    return (name.startswith(".") or name.endswith("~") or name.lower() == "cvs" or name.endswith(".tmp")
            or where in MADE or (where.startswith("Packages/") and name in ("Linked", "Linked.meta")))


def walk(root, folder):
    for path in sorted(folder.iterdir()):
        if skipped(root, path): continue
        yield path
        if path.is_dir(): yield from walk(root, path)


def everything(root):
    if (root / "Assets").is_dir(): yield from walk(root, root / "Assets")
    if (root / "Packages").is_dir():
        for own in sorted(p for p in (root / "Packages").iterdir() if p.is_dir()): yield from walk(root, own)


def text_for(path, guid):
    head = f"fileFormatVersion: 2\nguid: {guid}\n"
    tail = "  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
    if path.is_dir(): return head + "folderAsset: yes\nDefaultImporter:\n" + tail
    kind = {".cs": "MonoImporter", ".asmdef": "AssemblyDefinitionImporter", ".unity": "DefaultImporter"}.get(path.suffix)
    if kind == "MonoImporter":
        tail = tail.replace("  userData", "  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n  userData")
    return head + (f"{kind}:\n{tail}" if kind else "")


def main(what, root):
    faults, seen = [], defaultdict(list)
    for path in list(everything(root)):
        name = path.relative_to(root).as_posix()
        if path.suffix == ".meta":
            if name == "Assets/Plugins.meta" and not path.with_suffix("").exists(): faults.append(f"{name} belongs to nothing yet: run client/ci/prepare.sh first, it makes that folder")
            elif not path.with_suffix("").exists(): faults.append(f"{name} belongs to nothing")
            found = GUID.search(path.read_text(encoding="utf-8"))
            if found: seen[found.group(1)].append(name)
            else: faults.append(f"{name} has no guid")
            continue
        meta = path.with_name(path.name + ".meta")
        if meta.exists(): continue
        if what == "fix": meta.write_text(text_for(path, uuid.uuid4().hex), encoding="utf-8")
        else: faults.append(f"{name} has no .meta")
    faults += [f"{' and '.join(names)} have the same guid" for names in seen.values() if len(names) > 1]
    for fault in faults: print("  problem:", fault)
    if faults: sys.exit("meta: FAILED. Missing ones: python3 -I client/ci/meta.py fix")
    print("meta: ok")


if __name__ == "__main__":
    if len(sys.argv) not in (2, 3) or sys.argv[1] not in ("check", "fix"): sys.exit(__doc__)
    main(sys.argv[1], Path(sys.argv[2] if len(sys.argv) == 3 else Path(__file__).parent.parent).resolve())
