"""The text files: heroes, poses, skeletons, and the CC0 body data that is fetched once and checked by fingerprint."""
import hashlib
import json
import os
import pathlib
import subprocess
import sys

HERE = pathlib.Path(__file__).resolve().parent.parent
PINNED = HERE / "assets.json"


def read(path):
    return json.loads(pathlib.Path(path).read_text())


def hero(name):
    return {"id": name, **read(HERE / "heroes" / f"{name}.json")}


def body_mark(told):
    """The fingerprint of all that shapes the body: another number in the hero file means another skeleton."""
    shape = {"targets": told["targets"], "larger_eyes": told.get("larger_eyes", 0), "data": read(PINNED)["commit"]}
    return _mark(json.dumps(shape, sort_keys=True).encode())


def skeleton(name):
    """The bones of the hero's body at rest, kept in the repo, so that every check runs without the body itself."""
    return read(HERE / "heroes" / f"{name}.skeleton.json")


ANGLES = "turn lean side"
KNOWS = {  # every word a pose file may use. One that nobody reads would be a mistake that nobody sees.
    "": "hero step action feeling gaze camera hips chest head shoulders weapon hands legs cut face brows hair coat light",
    "camera": "look wide lens below roll turn", "hips": ANGLES, "chest": ANGLES, "head": ANGLES,
    "shoulders": "L R", "shoulders.*": "up front", "legs": "L R", "legs.*": "front out turn knee foot", "brows": "L R",
    "weapon": "at points flat looks leaves radius", "weapon.looks": "grip blade bands light grey",
    "hands": "L R", "hands.*": "job elbow",
    "hands.* shaft": "along roll near thumb", "hands.* handle": "at way radius roll near thumb", "hands.* string": "at way radius roll near thumb",
    "hands.* fist": "at fingers palm", "hands.* hip": "shift fingers palm curl together cloth thumb",
    "hair": "wind length lift wild spread locks lock wave curls parting tongues together edge seed",
    "coat": "right back left length folds waves twist tail tongues", "light": "from power rim sky"}


def _known(told, where="", rule=""):
    allowed = KNOWS[rule].split()
    if rule == "hands.*":
        allowed += KNOWS.get(f"hands.* {told.get('job')}", "").split()
    for key, value in told.items():
        if key not in allowed:
            raise ValueError(f"{where}{key}: no such word in a pose file. There is: {', '.join(allowed)}")
        inner = next((r for r in (f"{rule}.{key}".strip("."), f"{rule}.*") if r in KNOWS), None)
        if isinstance(value, dict) and inner:
            _known(value, f"{where}{key}.", inner)


def pose(path_or_told):
    """A pose with the size of its hero's weapon added."""
    told = json.loads(json.dumps(path_or_told)) if isinstance(path_or_told, dict) else read(path_or_told)
    _known(told)
    dress = hero(told["hero"])
    told["plate"] = {"worn": dress["dress"].get("plate"), "right": dress["one_side"]["plate"]}
    if told.get("weapon"):
        looks = {**hero(told["hero"])["dress"]["weapon"], **told["weapon"].get("looks", {})}
        wide, thick, long = looks["blade"]
        start = looks["grip"][1] + .5
        told["weapon"]["size"] = {"from": start, "to": start + long, "wide": wide, "thick": thick, "back": looks["grip"][0]}
    return told


def wanted():
    """Every data file that the heroes and poses in this folder need."""
    out = {"src/mpfb/data/3dobjs/base.obj", "src/mpfb/data/rigs/standard/rig.default.json",
           "src/mpfb/data/rigs/standard/weights.default.json"}
    for path in (HERE / "heroes").glob("*.json"):
        out |= {f"src/mpfb/data/targets/{t}.target.gz" for t in read(path).get("targets", {})}
    for path in (HERE / "poses").glob("*.json"):
        out |= {f"src/mpfb/data/targets/expression/units/caucasian/{t}.target.gz" for t in read(path).get("face", {})}
    return sorted(out)


def assets():
    """The folder with the body data. Fetched from one exact commit; a file with another fingerprint is refused."""
    pinned = read(PINNED)
    root = pathlib.Path(os.environ.get("MANNEQUIN_CACHE") or pathlib.Path(os.environ.get("XDG_CACHE_HOME") or pathlib.Path.home() / ".cache")
                        / "gacha-rpg-mannequin") / pinned["commit"][:12]
    unpinned = [p for p in wanted() if p not in pinned["files"]]
    if unpinned:
        sys.exit(f"mannequin: not in assets.json yet: {unpinned}. Add each with its fingerprint: run.sh pin")
    for path, mark in pinned["files"].items():
        file = root / path
        if not file.exists() or _mark(file.read_bytes()) != mark:
            data = _fetch(pinned["from"] + pinned["commit"] + "/" + path)
            if _mark(data) != mark:
                sys.exit(f"mannequin: {path} is not the file we checked. Nothing was used.")
            _put(file, data)
    return root


def pin():
    """Adds the files that heroes and poses need to assets.json, with the fingerprint of the pinned commit."""
    pinned = read(PINNED)
    for path in wanted():
        if path not in pinned["files"]:
            pinned["files"][path] = _mark(_fetch(pinned["from"] + pinned["commit"] + "/" + path))
            print("pinned", path)
    PINNED.write_text(json.dumps(pinned, indent=1, sort_keys=True) + "\n")


def _mark(data):
    return hashlib.sha256(data).hexdigest()


def _put(file, data):
    file.parent.mkdir(parents=True, exist_ok=True)
    new = file.with_name(f"{file.name}.{os.getpid()}")
    new.write_bytes(data)
    os.replace(new, file)


def _fetch(address):
    # curl and not urllib: it knows the proxy and the certificates of the machine it runs on
    done = subprocess.run(["curl", "-fsSL", "--proto", "=https", "--retry", "3", address], capture_output=True)
    if done.returncode:
        sys.exit(f"mannequin: could not fetch {address}: {done.stderr.decode(errors='replace').strip()}")
    return done.stdout
