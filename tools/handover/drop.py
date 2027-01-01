#!/usr/bin/env python3
"""Takes what an artist or a sound designer delivers. Right name and right size: it takes the place of ours, and no code changes.

  python3 -I tools/handover/drop.py check <folder>    says what is right and what is not. Changes nothing
  python3 -I tools/handover/drop.py take <folder> --maker "<who>" --licence "<which agreement>"
                                                      the same, and when nothing is wrong every file goes to its place, with a record of who made it
      --repo <folder>     the project, if it is not this one
      --facts <folder>    lengths and levels of the sounds: client/Build/handover/facts, from tools/handover/make.sh

The repo is public: --maker is the name as it will stand in the credits, and only with the yes of that person. --licence names the agreement, such as
"agreement of 1 March 2027, all rights of use", never a sum, an address or a number of an account.

Exit: 0 all is right, 1 something is wrong (then nothing was taken). What the game has no place for yet is set aside and holds nothing back.
"""
import argparse, datetime, difflib, hashlib, json, os, re, sys, uuid
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE)); sys.dont_write_bytecode = True
import files  # ours, beside this one

# Under Art, because only what lies there goes through Git LFS and the cache of the build. The game finds a sound in any folder Resources.
SOUNDS = "client/Assets/Art/Sound/Resources"
LARGEST = 200 << 20
read = lambda path: json.loads(path.read_text(encoding="utf-8"))


class Wrong(Exception):
    """Has to be put right first."""


class Later(Exception):
    """Nothing is wrong with it, and it cannot be taken."""


class Places:
    def __init__(self, repo, facts):
        self.repo = repo
        book, self.loud = read(HERE / "pictures.json"), read(HERE / "sounds.json")["loudness"]
        # What may come back, by the name under which the lists ask for it.
        self.all = {files.short(p): ("picture", p) for p in files.pictures(repo)}
        self.rules = book["rules"]
        self.all.update({f"new/{w['name']}.png": ("new", w) for w in book["wanted"]})
        self.knows = (facts / "facts.json").is_file()
        sounds = read(facts / "facts.json")["sounds"] if self.knows else []
        self.levels = files.levels(facts, sounds)
        self.all.update({files.give_back(s): ("sound", s) for s in sounds})
        self.waves, self.prints = {}, {}

    def find(self, called):
        """By folder and name. At the top of a delivery the name alone is enough, when only one thing has it."""
        whole = [n for n in self.all if called == n or called.endswith("/" + n)]
        if whole: return self.all[max(whole, key=len)]
        name = called.split("/")[-1]
        same = sorted(n for n in self.all if n.split("/")[-1] == name)
        if len(same) == 1 and "/" not in called: return self.all[same[0]]
        if same: raise Wrong(f"{called}: " + (f"its folder is none of ours. Give it back as {same[0]}" if len(same) == 1 else f"{len(same)} things have this name. Give it back as {' or '.join(same[:2])}"))
        kind, where = ("picture", "pictures") if name.lower().endswith(".png") else ("sound", "sounds")
        near = difflib.get_close_matches(name, {n.split("/")[-1] for n in self.all}, 1, .6)
        raise Wrong(f"{called}: no {kind} of the game has this name." + (f" Did you mean {near[0]}?" if near else f" The names are in lists/{where}.csv"))

    def place(self, file, called):
        """Where it goes, and what is worth saying about it."""
        if re.fullmatch(r"voice_\w+\.wav", file.name): raise Later(f"{called}: the game cannot play a voice yet. Keep the file, its place is built when the first ones are there")
        if file.suffix == ".wav" and not self.knows: raise Wrong(f"{called}: run tools/handover/make.sh first, then this knows the sounds")
        kind, what = self.find(called)
        if kind == "new": raise Later(f"{called}: nothing in the game shows it yet. Keep the file, its place has to be built first")
        return self.picture(file, called, what) if kind == "picture" else self.sound(file, called, what)

    def picture(self, file, called, path):
        if files.rule_for(path, self.rules)["who"] == "us": raise Later(f"{called}: this one is ours and stands in the list as \"never\". It stays as it is")
        data, ours = file.read_bytes(), (self.repo / path).read_bytes()
        try: width, height, _ = files.png(data)
        except files.Broken as e: raise Wrong(f"{called} {e}. Export it again")
        if files.is_pointer(ours): raise Wrong(f"{called}: our own picture is not on this computer, so its size is not known. Run git lfs pull, then again")
        want_w, want_h, _ = files.png(ours)
        if (width, height) != (want_w, want_h):
            times = width / want_w
            hint = f"It is exactly {times:g} times as large: export it at {100 / times:g}%" if times == height / want_h and times > 1 and times == int(times) else "Export it again in that size, do not stretch it"
            raise Wrong(f"{called} is {width} x {height} pixels. It must be {want_w} x {want_h}. {hint}")
        # Some of ours are plain on purpose (a line, a ground, a clear picture), and some are the same picture under two names. Only what ours are not is a mistake.
        seen = files.kind_of(data)
        if seen == "empty" and files.kind_of(ours) != "empty": raise Wrong(f"{called} is empty: nothing can be seen, or one plain color fills it. Were the layers switched off?")
        if seen == "full" and files.kind_of(ours) == "clear": raise Wrong(f"{called} has no transparent pixel, and ours has: it would stand in a box. Export it without the background")
        for twin, other in self.prints.setdefault(hashlib.sha256(data).hexdigest(), []):
            if (self.repo / other).read_bytes() != ours: raise Wrong(f"{called} is the very same picture as {twin}, and ours are two different ones. One of the two names is wrong")
        self.prints[hashlib.sha256(data).hexdigest()].append((called, path))
        return path, ""

    def sound(self, file, called, known):
        if not known["file"]: raise Later(f"{called}: the game cannot play a file here yet, our code makes this sound. Keep the file, its place has to be built first")
        try: wave = files.Wave(file.read_bytes())
        except files.Broken as e: raise Wrong(f"{called} {e}. Export it again")
        wrong, music = [], known["kind"] == "music"
        if wave.rate != files.RATE: wrong.append(f"{called} has {wave.rate} samples a second. It must have {files.RATE}")
        if not music and wave.channels != 1: wrong.append(f"{called} is stereo. A single sound has one channel: export it in mono")
        most = known.get("seconds", 0) * self.loud["longer"]
        if not music and wave.seconds > most + .05: wrong.append(f"{called} is {wave.seconds:.2f} s long. It may be at most {most:.2f} s")
        if wave.seconds > 600: raise Wrong(f"{called} is longer than ten minutes")
        channels = wave.samples()
        heard = files.loudness(wave, channels)
        if heard is None: raise Wrong("\n".join(wrong + [f"{called} is silent"]))
        peak = files.true_peak(channels)
        if peak > self.loud["peak"] + .1: wrong.append(f"{called} is too loud at its peak and may crackle: {peak:.1f} dBTP. It may reach {self.loud['peak']}")
        level, want, near = (heard[1], self.loud["music"], self.loud["music_near"]) if music else (heard[0], self.levels[known["id"]], self.loud["near"])
        if abs(level - want) > near + .5: wrong.append(f"{called} is {abs(level - want):.0f} dB too {'loud' if level > want else 'soft'}: {level:.0f} LUFS{' over all of it' if music else ' in its loudest 0.4 s'}. The list asks for about {want:.0f}")
        if wrong: raise Wrong("\n".join(wrong))
        self.waves[known["file"]] = (called, wave.length, channels)
        return f"{SOUNDS}/{known['file']}.wav", f"{level:.1f} LUFS, {peak:.1f} dBTP"

    def layers(self):
        """The two of the giant run side by side, so they have to fit each other, also when only one of them is new."""
        both = {}
        for name in ("Music/giant_boss", "Music/giant_boss_upper"):
            there = self.repo / f"{SOUNDS}/{name}.wav"
            if name in self.waves: both[name] = self.waves[name]
            elif there.is_file() and not files.is_pointer(there.read_bytes()[:40]):
                wave = files.Wave(there.read_bytes())
                both[name] = (name + ".wav, which is in the game", wave.length, wave.samples())
        if not any(n in self.waves for n in both): return
        if len(both) < 2:
            yield "note", f"{next(iter(both.values()))[0]}: its other layer is not here yet, so nobody could compare them"
            return
        (low, n, a), (high, m, b) = both.values()
        if n != m: yield "wrong", f"{low} and {high} are not equally long: {n} and {m} samples. The two layers run side by side, to the sample"
        elif len(a) != len(b): yield "wrong", f"{low} and {high}: one is mono and the other stereo"
        elif (peak := files.true_peak([list(map(float.__add__, x, y)) for x, y in zip(a, b)])) > self.loud["peak"] + .1:
            yield "wrong", f"{low} and {high} are too loud together: {peak:.1f} dBTP. Both at once may reach {self.loud['peak']}"


def meta(path):
    """Unity wants one beside every new file and folder. The rest of it Unity fills in."""
    head = f"fileFormatVersion: 2\nguid: {uuid.uuid4().hex}\n"
    return head + ("folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" if path.is_dir() else "")


def write(repo, target, data):
    """Beside its place first, then in one step: nobody ever sees half a file."""
    new = [p for p in reversed(target.parents) if (repo / "client/Assets") in p.parents and not p.exists()]
    target.parent.mkdir(parents=True, exist_ok=True)
    half = target.with_name(target.name + ".half")
    half.write_bytes(data)
    os.replace(half, target)
    for path in new + [target]:
        beside = path.with_name(path.name + ".meta")
        if not beside.exists(): beside.write_text(meta(path), encoding="utf-8", newline="\n")


def record(repo, taken, maker, licence):
    """The new records, to be written after the files. Law 8 of the spec: every picture and sound has one. It stands in the asset.json of its folder, and a fingerprint that is kept there is the new one."""
    books = {}
    for to, data in taken:
        # Of Art/Heroes/Resources/... the folder Art/Heroes, of Art/Units/u01/... the nearest that has one.
        above = [repo / p for p in Path(to).parents if len(p.parts) >= 4]
        home = next((p for p in above if (p / "asset.json").is_file()), above[-1])
        book = books.setdefault(home / "asset.json", read(home / "asset.json") if (home / "asset.json").is_file() else {"about": "One record for the whole folder (law 8)."})
        name, print_ = Path(to).stem, hashlib.sha256(data).hexdigest()
        key = (repo / to).relative_to(home).as_posix()
        book.setdefault("by_people", {})[key] = {"made_by": maker, "licence": licence, "date": datetime.datetime.now(datetime.timezone.utc).date().isoformat(), "sha256": print_}
        if name in book.get("made", {}): book["made"][name] = print_
        if book.get("changed_by_a_person") == "nothing": book["changed_by_a_person"] = "what stands in by_people. It takes the place of what is said above about that file"
    return [(path, (json.dumps(book, indent=2, ensure_ascii=False) + "\n").encode("utf-8")) for path, book in books.items()]


def main():
    ask = argparse.ArgumentParser()
    ask.add_argument("what", choices=("check", "take")); ask.add_argument("folder", type=Path); ask.add_argument("--maker", default=""); ask.add_argument("--licence", default="")
    ask.add_argument("--repo", type=Path, default=HERE.parents[1]); ask.add_argument("--facts", type=Path)
    asked = ask.parse_args()
    repo = asked.repo.resolve()
    if not asked.folder.is_dir(): sys.exit(f"drop: there is no folder {asked.folder}")
    if asked.what == "take" and not (asked.maker.strip() and asked.licence.strip()): sys.exit('drop: say who made it and under which agreement: --maker "..." --licence "...". Every file of the game has such a record')
    places = Places(repo, asked.facts or repo / "client/Build/handover/facts")
    good, wrong, notes = [], [], []
    for file in sorted(asked.folder.rglob("*")):
        called = file.relative_to(asked.folder).as_posix()
        if file.is_dir() and not file.is_symlink() or file.name.startswith(".") or "__MACOSX" in file.parts: continue
        try:
            if file.is_symlink(): raise Wrong(f"{called} is a link and no file")
            if file.stat().st_size > LARGEST: raise Wrong(f"{called} is larger than {LARGEST >> 20} MB")
            if file.suffix.lower() not in (".png", ".wav"): raise Later(f"{called}: left where it is. The game takes only PNG and WAV; keep the source files safe elsewhere")
            to, note = places.place(file, called)
            if any(to == t for t, _, _, _ in good): raise Wrong(f"{called}: another file of this folder has the same place")
            good.append((to, file, called, note))
        except Wrong as e: wrong += str(e).split("\n")
        except Later as e: notes.append(str(e))
    for kind, line in places.layers(): (wrong if kind == "wrong" else notes).append(line)
    for _, _, called, note in good: print(f"right: {called}" + (f" ({note})" if note else ""))
    for line in notes: print("aside: " + line)
    for line in wrong: print("wrong: " + line)
    if not good and not wrong and not notes:
        print(f"drop: there is no picture and no sound in {asked.folder}")
        return 1
    if wrong:
        print(f"drop: {len(wrong)} things are wrong, {len(good)} files are right. Nothing was taken")
        return 1
    if asked.what == "take":
        taken = [(to, file.read_bytes()) for to, file, _, _ in good]
        books = record(repo, taken, asked.maker.strip(), asked.licence.strip()) # before anything is moved: when this fails, all is as it was
        for path, data in [(repo / to, data) for to, data in taken] + books: write(repo, path, data)
        for to, _ in taken:
            # Another ending, or the folder of T-197, under the same name would be a second sound for the same place.
            for home in {(repo / to).parent, *(repo / f"client/Assets/Game/{of}/Resources" / Path(to).parent.name for of in ("Sound", "Impact"))}:
                for other in home.glob(Path(to).stem + ".*") if home.is_dir() else []:
                    if other.suffix != ".meta" and other != repo / to: print(f"aside: {other.relative_to(repo)} lies there too. Take it out, or Unity may play that one")
    print(f"drop: {len(good)} files {'took their places' if asked.what == 'take' else 'are right'}" + (f", {len(notes)} set aside" if notes else ""))
    return 0


if __name__ == "__main__": sys.exit(main())
