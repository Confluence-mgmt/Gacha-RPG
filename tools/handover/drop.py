#!/usr/bin/env python3
"""Takes what an artist or a sound designer delivers. Right name and right size: it takes the place of ours, and no code changes.

  python3 -I tools/handover/drop.py check <folder>    says what is right and what is not. Changes nothing
  python3 -I tools/handover/drop.py take <folder>     the same, and when nothing is wrong every file goes to its place
      --repo <folder>     the project, if it is not this one
      --facts <folder>    lengths of the sounds: client/Build/handover/facts, from tools/handover/make.sh

Exit: 0 all is right, 1 something is wrong (then nothing was taken).
"""
import argparse, difflib, json, os, re, sys, uuid
from collections import defaultdict
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE)); sys.dont_write_bytecode = True
import files  # ours, beside this one

SOUNDS = "client/Assets/Game/Sound/Resources"
LARGEST = 200 << 20


class Wrong(Exception):
    pass


class Places:
    def __init__(self, repo, facts):
        self.repo = repo
        self.by_name = defaultdict(list)
        for path in files.pictures(repo): self.by_name[Path(path).name].append(path)
        self.sounds, self.loud = {}, json.loads((HERE / "sounds.json").read_text(encoding="utf-8"))["loudness"]
        self.knows = (facts / "facts.json").is_file()
        if self.knows:
            for s in json.loads((facts / "facts.json").read_text(encoding="utf-8"))["sounds"]:
                name = s["file"].split("/")[-1] or re.sub(r"(?<=[a-z])(?=[A-Z0-9])", "_", s["id"].split(".")[1]).lower()
                self.sounds[name] = s

    def picture(self, file, called):
        found = self.by_name.get(file.name, [])
        if not found:
            near = difflib.get_close_matches(file.name, self.by_name, 1, .6)
            raise Wrong(f"{called}: no picture of the game has this name." + (f" Did you mean {near[0]}?" if near else " The names are in lists/pictures.csv"))
        if len(found) > 1:
            # Two heroes have a file of the same name: the folder says whose it is.
            fits = [p for p in found if (files.short(p) + "|").endswith("/".join(Path(called).parts[-2:]) + "|")] if "/" in called else []
            if len(fits) != 1: raise Wrong(f"{called}: {len(found)} pictures have this name. Put it in a folder, such as {'/'.join(Path(files.short(found[0])).parts[-2:])}")
            found = fits
        ours = self.repo / found[0]
        try: width, height, clear = files.png(file.read_bytes())
        except files.Broken as e: raise Wrong(f"{called} {e}. Export it again")
        if files.is_pointer(ours.read_bytes()[:40]): raise Wrong(f"{called}: our own picture is not on this computer, so its size is not known. Run git lfs pull, then again")
        want_w, want_h, was_clear = files.png(ours.read_bytes())
        if (width, height) != (want_w, want_h):
            times = width / want_w
            hint = f"It is exactly {times:g} times as large: export it at {100 / times:g}%" if times == height / want_h and times > 1 and times == int(times) else "Export it again in that size, do not stretch it"
            raise Wrong(f"{called} is {width} x {height} pixels. It must be {want_w} x {want_h}. {hint}")
        return found[0], "" if clear or not was_clear else "it cannot be transparent anywhere. Right for a full ground, wrong for everything with a free edge"

    def sound(self, file, called):
        if file.stem.startswith("voice_"): raise Wrong(f"{called}: the game cannot play a voice yet. Keep the file, its place is built when the first ones are there")
        if not self.knows: raise Wrong(f"{called}: run tools/handover/make.sh first, then this knows the sounds")
        known = self.sounds.get(file.stem)
        if not known:
            near = difflib.get_close_matches(file.stem, self.sounds, 1, .6)
            raise Wrong(f"{called}: no sound of the game has this name." + (f" Did you mean {near[0]}.wav?" if near else " The names are in lists/sounds.csv"))
        if not known["file"]: raise Wrong(f"{called}: the game cannot play a file here yet, our code makes this sound. Keep the file, its place has to be built first")
        try: wave = files.Wave(file.read_bytes())
        except files.Broken as e: raise Wrong(f"{called} {e}. Export it again")
        wrong = []
        if wave.rate != files.RATE: wrong.append(f"{called} has {wave.rate} samples a second. It must have {files.RATE}")
        most = known.get("seconds", 0) * self.loud["longer"]
        if known["kind"] != "music" and wave.seconds > most + .05: wrong.append(f"{called} is {wave.seconds:.2f} s long. It may be at most {most:.2f} s")
        level = None if wave.seconds > 600 else files.loudness(wave)
        if level is None: wrong.append(f"{called} is silent" if wave.seconds <= 600 else f"{called} is longer than ten minutes")
        elif level[2] > -.1: wrong.append(f"{called} is too loud at its peak and may crackle: {level[2]:.1f} dB. Leave {-self.loud['peak']} dB of room")
        if wrong: raise Wrong("\n".join(wrong))
        note = ""
        if known["kind"] == "music" and abs(level[1] - self.loud["music"]) > self.loud["music_near"] + .5: note = f"{level[1]:.1f} LUFS over all of it, asked were {self.loud['music']}"
        if known["kind"] != "music": note = f"{level[0]:.1f} LUFS in its loudest 0.4 s: compare with lists/sounds.csv"
        return f"{SOUNDS}/{known['file']}.wav", note


def meta(path):
    """Unity wants one beside every new file and folder. The rest of it Unity fills in."""
    head = f"fileFormatVersion: 2\nguid: {uuid.uuid4().hex}\n"
    return head + ("folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" if path.is_dir() else "")


def put(repo, file, to):
    target = repo / to
    new = [p for p in reversed(target.parents) if (repo / "client/Assets") in p.parents and not p.exists()]
    target.parent.mkdir(parents=True, exist_ok=True)
    # Beside its place first, then in one step: nobody ever sees half a file.
    half = target.with_name(target.name + ".half")
    half.write_bytes(file.read_bytes())
    os.replace(half, target)
    for path in new + [target]:
        beside = path.with_name(path.name + ".meta")
        if not beside.exists(): beside.write_text(meta(path), encoding="utf-8", newline="\n")
    # Another ending under the same name would be a second sound for the same place.
    return [p.name for p in target.parent.iterdir() if p.stem == target.stem and p.suffix != ".meta" and p != target]


def main():
    ask = argparse.ArgumentParser()
    ask.add_argument("what", choices=("check", "take")); ask.add_argument("folder", type=Path); ask.add_argument("--repo", type=Path, default=HERE.parents[1]); ask.add_argument("--facts", type=Path)
    asked = ask.parse_args()
    repo = asked.repo.resolve()
    if not asked.folder.is_dir(): sys.exit(f"drop: there is no folder {asked.folder}")
    places = Places(repo, asked.facts or repo / "client/Build/handover/facts")
    good, wrong, aside = [], [], []
    for file in sorted(asked.folder.rglob("*")):
        called = file.relative_to(asked.folder).as_posix()
        if file.is_dir() and not file.is_symlink() or file.name.startswith(".") or "__MACOSX" in file.parts: continue
        try:
            if file.is_symlink(): raise Wrong(f"{called} is a link and no file")
            if file.stat().st_size > LARGEST: raise Wrong(f"{called} is larger than {LARGEST >> 20} MB")
            kind = {".png": places.picture, ".wav": places.sound}.get(file.suffix.lower())
            if not kind:
                aside.append(f"{called}: left where it is. The game takes only PNG and WAV; keep the source files safe elsewhere")
                continue
            to, note = kind(file, called)
            if any(to == t for _, t, _, _ in good): raise Wrong(f"{called}: another file of this folder has the same place")
            good.append((file, to, called, note))
        except Wrong as e: wrong += str(e).split("\n")
    for _, to, called, note in good: print(f"right: {called}" + (f" ({note})" if note else ""))
    for line in aside: print("note:  " + line)
    for line in wrong: print("wrong: " + line)
    if not good and not wrong:
        print(f"drop: there is no picture and no sound in {asked.folder}")
        return 1
    if wrong:
        print(f"drop: {len(wrong)} things are wrong, {len(good)} files are right. Nothing was taken")
        return 1
    if asked.what == "take":
        for file, to, called, _ in good:
            for other in put(repo, file, to): print(f"note:  {other} lies there too. Take it out, or Unity may play that one")
    print(f"drop: {len(good)} files {'took their places' if asked.what == 'take' else 'are right'}")
    return 0


if __name__ == "__main__": sys.exit(main())
