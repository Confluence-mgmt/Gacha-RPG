#!/usr/bin/env python3
"""Puts the one source of /sim and /shared into Unity's sight, and tells Unity how to treat the NuGet files.

Unity only compiles what lies inside its project. So each assembly of Packages/com.game.shared gets a folder "Linked" with a
link to every file of the real source. Nothing is copied, except on Windows without the right to make links.
"""
import hashlib, os, shutil, sys
from pathlib import Path

CLIENT = Path(__file__).resolve().parent.parent
SOURCES = {"Game.Sim": "sim", "Game.Sim.FromConfig": "sim", "Game.Config": "shared", "Game.Contracts": "shared", "Game.Strings": "shared"}

PLUGIN = """fileFormatVersion: 2
guid: {guid}
{labels}PluginImporter:
  externalObjects: {{}}
  serializedVersion: 2
  iconMap: {{}}
  executionOrder: {{}}
  defineConstraints: []
  isPreloaded: 0
  isOverridable: 0
  isExplicitlyReferenced: 0
  validateReferences: 0
  platformData:
  - first:
      Any: 
    second:
      enabled: {on}
      settings: {{}}
  - first:
      Editor: Editor
    second:
      enabled: {on}
      settings:
        DefaultValueInitialized: true
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def link(client, repo):
    count = 0
    for name, home in SOURCES.items():
        source, target = repo / home / name, client / "Packages/com.game.shared" / name / "Linked"
        wanted = {p.relative_to(source): p for p in sorted(source.rglob("*.cs")) if not {"bin", "obj"} & set(p.relative_to(source).parts)}
        if not wanted: sys.exit(f"link_shared: there is no code in {source}")
        # Built from nothing each time, so that a file that is gone in the source is gone here.
        if target.exists(): shutil.rmtree(target)
        for where, file in wanted.items():
            place = target / where
            place.parent.mkdir(parents=True, exist_ok=True)
            try: place.symlink_to(os.path.relpath(file, place.parent))
            except OSError: shutil.copyfile(file, place)
        count += len(wanted)
    return count


def describe_plugins(client):
    folder, count = client / "Assets/Plugins/NuGet", 0
    for dll in sorted(folder.rglob("*.dll")):
        generator = dll.parent.name == "Generators"
        # Always the same guid for the same name: the files are not committed, but something may point at them.
        guid = hashlib.md5(dll.name.encode()).hexdigest()
        text = PLUGIN.format(guid=guid, on=0 if generator else 1, labels="labels:\n- RoslynAnalyzer\n" if generator else "")
        dll.with_name(dll.name + ".meta").write_text(text, encoding="utf-8")
        count += 1
    return count


if __name__ == "__main__":
    client = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else CLIENT
    print(f"link_shared: {link(client, client.parent)} source files, {describe_plugins(client)} libraries")
