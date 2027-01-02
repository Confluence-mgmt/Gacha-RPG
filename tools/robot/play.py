"""Plays the real app and films it. tools/robot/play.sh calls this; tools/robot/README.md says how to use it and what it cannot show.

  play.sh --rescue <folder of a run that was cut off>     makes film.mp4 and report.txt of what was written until then
  play.sh <folder of game-linux> [--size 1080x1920 | --size all] [--script first_session | --by-hand] [--hand thumb | --hand mouse] [--out <folder>] [--pictures 30] [--no-film]

Exit: 0 green, 1 red: the app did not do what it should, 2 the machine was not ready, which says nothing about the app.
"""
import argparse, fcntl, importlib, json, os, re, signal, socket, subprocess, sys, time
from datetime import datetime
from pathlib import Path
from types import SimpleNamespace

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import film as films, machine as machines
import player as players
from player import Frozen, Player, Red

SIZES = ("1080x1920", "900x1600", "1080x2400", "1536x2048")  # the last one is a tablet
DOOR = Path("/tmp/gacha-rpg-robot/hand")  # where hand.sh finds the run that is played step by step
RUN, CUT = "run.json", "CUT OFF"  # what rescue() has to know of a run, and what its report says
FAULT = re.compile(r"^(?:[\w.]+\.)?\w*Exception\b.*", re.M)


def by_hand(player, door):
    """Waits for hand.sh, one order at a time, and gives back a picture of what is there then. Nothing else is told: whoever plays sees what a player sees."""
    door.parent.mkdir(exist_ok=True)
    door.unlink(missing_ok=True)
    red = None
    with socket.socket(socket.AF_UNIX) as house:
        house.bind(str(door)); house.listen(1)
        print("robot: play it with tools/robot/hand.sh, and end it with: hand.sh end", flush=True)
        try:
            while True:
                caller, _ = house.accept()
                with caller, caller.makefile("rw", encoding="utf-8") as line:
                    order, answer = line.readline().strip(), {}
                    word = order.split(" ")[0]
                    try:
                        if word not in ("tap", "hold", "swipe", "drag", "two", "wait", "look", "end"): raise ValueError("say tap, hold, swipe, drag, two, wait, look or end")
                        if word not in ("look", "end"):
                            player.do(order)
                            if word != "wait": player.wait(300)
                    except ValueError as error: answer["refused"] = str(error)
                    except Frozen:  # it answers nothing any more, so there is no picture of it either
                        line.write(json.dumps({"alarm": "the game stands still for good. This run ends here"}) + "\n"); line.flush()
                        raise
                    except Red as error: red = red or error; answer["alarm"] = "for ten seconds nothing here leads on or back"
                    if word != "end": answer |= {"picture": str(player.picture(word)[0]), "seconds": round(player.ms / 1000, 2)}
                    line.write(json.dumps(answer) + "\n"); line.flush()
                if word == "end": break
        finally: door.unlink(missing_ok=True)
    if red: raise red


def end_frozen(process):
    """QUIT: Mono writes down where each of its threads stands. Then the end, so that the film of what was before gets whole."""
    process.send_signal(signal.SIGQUIT)
    try: process.wait(8)
    except subprocess.TimeoutExpired: process.kill(); process.wait()


def first_word(line, process, out):
    """What the app says of itself with its first picture, or in words why there is none."""
    line.settimeout(players.FIRST)
    try:
        with line.makefile("r", encoding="utf-8") as first: said = first.readline()
    except TimeoutError:
        end_frozen(process)
        return f"FROZEN: the app started and made no first picture within {players.FIRST} s. Where it is stuck: the end of app.log and app-output.log"
    return json.loads(said) if said else "the app ended before its first picture: app.log says why"


def one(game, size, out, script, pictures, with_film, hand="thumb", commit=None, command=None, server=True):
    """One run. Returns (green?, folder). commit, command and server are for the tests."""
    out.mkdir(parents=True)
    out.chmod(0o755)  # the PostgreSQL of a machine where everybody is root has to get in
    with hold(out): return played(game, size, out, script, pictures, with_film, hand, commit, command, server)


def played(game, size, out, script, pictures, with_film, hand, commit, command, server):
    """The run of one(), until its report is written."""
    width, height = map(int, size.split("x"))
    why, shown, lengths, file, player, began = None, [], None, None, None, time.monotonic()
    with machines.Machine(out, width, height) as machine:
        if command is None: machine.screen(); machine.sound()
        if server: machine.server(commit or machines.commit_of(game))
        process, lines = machine.app(command or [game / "game.x86_64"], pictures, with_film)
        hello = first_word(lines[0], process, out)
        if isinstance(hello, str):
            for line in lines: line.close()
            return report(out, size, script, hand, hello, began), out
        if (hello["width"], hello["height"]) != (width, height): raise machines.Broken(f"the window has {hello['width']}x{hello['height']}, and not {size}")
        (out / RUN).write_text(json.dumps({"size": size, "script": script, "hand": hand, "hello": hello}))
        made = films.Film(out, hello, *lines[1:]) if with_film else None
        player = Player(lines[0], out, hello, hand)
        try:
            if made: player.do("clap")
            player.wait(500)
            if script: importlib.import_module(script).play(player)
            else: by_hand(player, DOOR)
        except (Red, ValueError) as error:
            why = str(error)
            if isinstance(error, Frozen): end_frozen(process)
        finally:
            # Also of a red run: a last moment, the second clap, and then the film is whole.
            try:
                if process.poll() is None:
                    player.ask("wait 1000")
                    if made: player.ask("clap"); player.ask("wait 500")
                    player.stream.write("end\n"); player.stream.flush()
                    process.wait(60)
            except (Red, OSError, ValueError, subprocess.TimeoutExpired) as error:
                why = why or (str(error) if isinstance(error, Red) else f"the app did not end: {error}")
                if process.poll() is None: end_frozen(process)
            if made:
                try:
                    file, lengths = made.finish(), made.lengths()
                    faults, shown = films.proof(file, lengths)
                    if faults: why = why or "the film is no proof: " + "; ".join(faults)
                except films.NoFilm as error: why = why or str(error)
            player.close()
            for line in lines: line.close()
    return report(out, size, script, hand, why, began, player, hello, shown, file), out


def hold(out):
    """Whoever has this file open has the folder to himself. It lets go when he closes it or ends, also when he is killed or the machine goes out."""
    lock = open(out / "running.lock", "w")
    try: fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
    except OSError:
        lock.close()
        raise machines.Broken(f"the run in {out} is still going on: nothing was touched")
    return lock


def rescue(out):
    """Film and report of a run that nobody could end: the machine went out, or somebody stopped it. What was written until then is enough for both. It is red, for nobody knows how it would have gone on."""
    try:
        run = json.loads((out / RUN).read_text())
        run["size"], run["script"], run["hand"], run["hello"]["rate"], run["hello"]["channels"]
    except (OSError, ValueError, KeyError, TypeError): raise machines.Broken(f"{out} is no run of the robot that got as far as its first picture")
    with hold(out): return rescued(out, run)


def rescued(out, run):
    """The report of rescue(), once the folder is ours."""
    before = (out / "report.txt").read_text(encoding="utf-8", errors="replace") if (out / "report.txt").exists() else ""
    if before.strip() and CUT not in before: raise machines.Broken(f"the run in {out} came to its end, and its report stays as it is")
    file, shown, why, long = None, [], [f"{CUT}: this run never came to its end, so only what stands here was looked at"], 0
    try:
        if (out / "silent.mp4").is_file(): films.join(out, run["hello"])
        if (out / "film.mp4").is_file():
            file = out / "film.mp4"
            faults, shown = films.proof(file, None, claps=1)
            long = films.length(file)
            if faults: why.append("the film is no proof: " + "; ".join(faults))
    except films.NoFilm as error: why.append(str(error))
    finds = (out / "finds.txt").read_text(encoding="utf-8", errors="replace").splitlines() if (out / "finds.txt").exists() else []
    return report(out, run["size"], run["script"], run["hand"], ". ".join(why), None, SimpleNamespace(ms=long * 1000, finds=finds), run["hello"], shown, file)


def report(out, size, script, hand, why, began, player=None, hello=None, shown=(), film=None):
    """Writes report.txt, and says whether the run is green."""
    log = (out / "app.log").read_text(errors="replace") if (out / "app.log").exists() else ""
    faults = list(dict.fromkeys(FAULT.findall(log)))
    if faults and (not why or began is None): why = (why + ". " if why else "") + f"the app reported {len(faults)} faults, the first: {faults[0][:200]}"
    finds = player.finds if player else []
    lines = [f"{'RED' if why else 'GREEN'}  {size}  {script or 'by hand'}, with a {hand}", *([why] if why else []), "",
             *([f"{player.ms / 1000:.1f} s of the game{'' if began is None else f' in {time.monotonic() - began:.0f} s'}, drawn by {hello.get('device')}"] if player else []), *shown, *(["Film: film.mp4"] if film else []),
             "Pictures: pictures/, each tap: taps.txt, the app's log: app.log", "",
             f"Faults in the log: {len(faults)}", *("  " + fault[:300] for fault in faults[:40]), "", f"What the kit tells of the pages: {len(finds)}", *("  " + find for find in finds)]
    half = out / "report.txt.half"  # it gets its name when it is whole: a report that is there is one that was finished
    half.write_text("\n".join(lines) + "\n", encoding="utf-8")
    os.replace(half, out / "report.txt")
    print("\n".join(lines[:12]) + f"\nrobot: {out}/report.txt", flush=True)
    return not why


def main():
    words = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    words.add_argument("game", type=Path); words.add_argument("--size", default=SIZES[0]); words.add_argument("--script", default="first_session"); words.add_argument("--by-hand", action="store_true"); words.add_argument("--hand", choices=("thumb", "mouse", "tap"), default="thumb")
    words.add_argument("--rescue", action="store_true"); words.add_argument("--out", type=Path); words.add_argument("--pictures", type=int, default=30); words.add_argument("--no-film", action="store_true")
    asked = words.parse_args()
    sizes = SIZES if asked.size == "all" else (asked.size,)
    if not all(re.fullmatch(r"\d{3,4}x\d{3,4}", size) for size in sizes) or not re.fullmatch(r"\w+", asked.script) or not 1 <= asked.pictures <= 120: words.error("a size is 1080x1920, a script is a name, pictures are 1 to 120 a second")
    game = asked.game.resolve()
    if asked.rescue:
        try: return 0 if rescue(game) else 1
        except machines.Broken as error: sys.exit(print(f"robot: {error}") or 2)
    out = (asked.out or Path("/tmp/gacha-rpg-robot/runs") / datetime.now().strftime("%Y-%m-%d-%H%M%S")).resolve()
    try:
        if not (game / "game.x86_64").is_file(): raise machines.Broken(f"there is no game.x86_64 in {game}")
        (game / "game.x86_64").chmod(0o755)  # GitHub's zip forgets it
        machines.install()
        green = [one(game, size, out / size, None if asked.by_hand else asked.script, asked.pictures, not asked.no_film, asked.hand)[0] for size in sizes]
    except (machines.Broken, films.NoFilm) as error: sys.exit(print(f"robot: the machine was not ready, this says nothing about the app: {error}") or 2)
    return 0 if all(green) else 1


if __name__ == "__main__": sys.exit(main())
