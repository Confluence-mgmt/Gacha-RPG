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
# Here Unity puts the points of pictures and the sound, and never a text: those lie in the .assets files beside them. Among hundreds of MB of colors the three letters, the sign and four more that
# make a find for it come up by themselves: the first real app was stopped for that (run 53118222194), and the points of our public picture banner_c1_1.png are such a place. So this one rule, which is
# content with any four signs, says nothing there. All the others, which know the form of a key, still count, and so does the login, which is looked for byte by byte.
POINTS = re.compile(r"^[^ ]+\.(?:resS|resource), line \d+: password-value: ")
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
        said = check_app.keys(inside, env, own, unitys(files, Path(env["UNITY_ROOT"]) / "Editor/Data/PlaybackEngines/LinuxStandaloneSupport"))
        for one in said:
            if POINTS.match(one): say(f"let through, only points of pictures or sound: {one}")
        found = list(faults(files)) + [one for one in said if not POINTS.match(one)]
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
