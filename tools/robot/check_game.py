"""Looks through the finished app for Linux before anybody gets it: a login, a licence or a key in any file stops everything. .github/workflows/robot.yml

  python3 -I tools/robot/check_game.py <folder that Unity made> <new folder for what may be handed over>

The search is the one of the app for phones, tools/phone/check_app.py: its README says what it finds and what it cannot see.
"""
import os, re, shutil, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "tools/phone"), str(ROOT / "client/ci")]
import check_app, handover, redact, serial  # files of ours

GAME, DATA = "game.x86_64", "game_Data"
NATIVE = "libCysharp.Net.Http.YetAnotherHttpHandler.Native.so"  # without it the app talks to nobody
# Unity itself says so in their names: what Burst and the symbols leave beside the app is for whoever builds it.
LEFT = re.compile(r"DoNotShip|ButDontShipItWithYourGame")
# "Each serialized file in the build can be accompanied by a .resS file which contains texture or mesh data", and a .resource has the sound and the films. Never a text: those lie in the files beside them.
# https://docs.unity.com/en-us/engine/6000.3/manual/building-and-publishing/build-content-output
RAW = re.compile(r"\.(resS|resource)$")
# These rules know no form of a key. They guess: a word, a sign, and then anything. Among the colors of pictures that comes up by itself. Measured on 1 January 2027 with the same search: 500 MB of random
# bytes have none, but the points of our own public pictures, 588 MB, have two to three of password-value and password-in-address (banner_c1_1.png), and the first real app was stopped for one (run 53118222194).
# So they say nothing in those files. Every other rule does, and the login is looked for in every form and every byte there too.
GUESSES = ("password-value", "password-quoted", "password-in-address", "generic-api-key")
# A file is not raw because of its name alone, and what lies near a find does not tell: about one place in five of our own pictures looks like text there, up to 100% readable. All of the file does.
# Our pictures together are 46% readable (1 January 2027), a text is all of it. One picture alone, sea.png, has 97%: if it ever lay alone in a file, a guess in it would stop the hand-over, which is the safe side.
MOST_READABLE = 0.9
READABLE = bytes(range(32, 127)) + b"\t\n\r"
FOUND = re.compile(r"^(\S+), line \d+: ([\w-]+): ")
X86_64 = 62  # e_machine of ELF


def faults(files):
    """What is wrong with [(name, bytes)] beside keys."""
    names = {name for name, _ in files}
    for wanted in (GAME, "UnityPlayer.so", f"{DATA}/globalgamemanagers", f"{DATA}/Managed/Game.App.dll"):
        if wanted not in names: yield f"{wanted} is missing"
    if not any(Path(name).name == NATIVE for name in names): yield f"{NATIVE} is missing, so it could reach no server"
    for name, data in files:
        if name == GAME and not (data[:5] == b"\x7fELF\2" and int.from_bytes(data[18:20], "little") == X86_64): yield f"{name} is no program for 64-bit Linux"
    code = b"\0".join(data for name, data in files if name.startswith(f"{DATA}/Managed/Game."))
    for word in (check_app.FIGHT, check_app.HOUSE, check_app.ROBOT):
        if word not in code: yield f"{word.decode()} is missing: this is no app for the robot"


def read(folder):
    """[(name, bytes)] of everything that would be handed over. A link could bring in a file from elsewhere."""
    found = []
    for file in sorted(folder.rglob("*")):
        name = file.relative_to(folder).as_posix()
        if LEFT.search(name): continue
        if file.is_symlink(): raise check_app.Fault(f"{name} is a link")
        if file.is_file(): found.append((name, file.read_bytes()))
    return found


def unitys(files, folder):
    """{name of a file: its texts}, for each of ours that is byte for byte one that Unity ships to everybody. Only gitleaks passes over them, the login is looked for in them all the same."""
    ours, out = {}, {}
    for name, data in files: ours.setdefault(Path(name).name, set()).add(data)
    for file in folder.rglob("*"):
        if file.name in ours and file.is_file() and (data := file.read_bytes()) in ours[file.name]: out.setdefault(file.name, set()).update(check_app.words(data))
    return out


def is_raw(name, data):
    """Only pictures, meshes, sound or films: by its name, and by all that is in it."""
    if not RAW.search(name): return False
    bytes_there = data.translate(None, b"\0")  # what is clear in a picture is zero, and so is every second byte of a text with two bytes for a letter
    return len(bytes_there.translate(None, READABLE)) > (1 - MOST_READABLE) * len(bytes_there)


def around(data, find):
    """What kind of bytes lie around a find, so that the log tells at once whether somebody wrote it there. Never the find itself, nor anything of its surroundings but shares."""
    # The search reads the pieces of text one below the other, so a find can go over several of them: the longest one leads to its place.
    piece = max((find["Match"] or find["Secret"]).split("\n"), key=len).encode()
    at = next((at for way in (piece, b"\0".join(bytes([b]) for b in piece)) if len(piece) > 3 and (at := data.find(way)) >= 0), -1)
    if at < 0: return "its place in the file is not known"
    near = data[max(0, at - 512):at] + data[at + len(piece):at + len(piece) + 512]
    if not near: return "it is all there is in the file"
    text = sum(32 <= b < 127 or b in (9, 10, 13) for b in near) / len(near)
    zero = near.count(0) / len(near)
    kind = "text" if text > 0.9 else "text with two bytes for a letter" if 0.4 < zero < 0.6 and text > 0.35 else "names or texts of a program" if text + zero > 0.9 else "raw data"
    return f"at {at / max(1, len(data)):.0%} of the file, around it {kind}: {text:.0%} readable, {len(set(near))} different values in {len(near)} bytes"


def main(folder, target, env):
    for name in ("UNITY_EMAIL", "UNITY_PASSWORD"):
        if not env.get(name, "").strip(): sys.exit(f"check_game: {name} is not set, so nobody could look for it")
    masked, _ = serial.masked(env, sys.stdout)
    env = {**env, "UNITY_SERIAL": masked}
    own = handover.personal(env.get("UNITY_LICENSE", ""))
    say = lambda text: print("check_game: " + redact.redact(text, env, own), flush=True)
    try:
        files = read(folder)
        inside = [one for name, data in files for one in check_app.contents(name, data)]
        # What is unknown about a find is said like in the other check. Nothing is let through here but Unity's own files.
        said = check_app.keys(inside, env, own, unitys(files, Path(env["UNITY_ROOT"]) / "Editor/Data/PlaybackEngines/LinuxStandaloneSupport"), near=lambda name, find: around(dict(inside).get(name, b""), find))
        raw = {name for name, data in inside if is_raw(name, data)}
        guessed = [one for one in said if (m := FOUND.match(one)) and m[1] in raw and m[2] in GUESSES]
        for one in guessed: say(f"let through, a guess among raw pictures, meshes or sound: {one}")
        found = list(faults(files)) + [one for one in said if one not in guessed]
    except check_app.Fault as fault: files, found = [], [str(fault)]
    for fault in found[:40]: say(fault)
    if len(found) > 40: say(f"{len(found) - 40} more")
    if found: sys.exit("check_game: STOPPED, nothing is handed over")
    target.mkdir(parents=True)  # red when it is there already: only what was looked through may lie in it
    for name, data in files:
        (target / name).parent.mkdir(parents=True, exist_ok=True)
        (target / name).write_bytes(data)  # exactly the bytes that were looked through
    shutil.copymode(folder / GAME, target / GAME)
    say(f"ok, {len(files)} files, {sum(len(data) for _, data in files) / 1e6:.0f} MB looked through")


if __name__ == "__main__":
    if len(sys.argv) != 3: sys.exit(__doc__)
    sys.stdout.reconfigure(encoding="utf-8")
    main(Path(sys.argv[1]), Path(sys.argv[2]), os.environ)
