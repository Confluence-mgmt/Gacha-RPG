#!/usr/bin/env python3
"""Tries the folder that somebody downloads, on a Windows machine, the way a person uses it. Only for .github/workflows/playtest.yml: it ends programs by force.

  python -I tools/playtest/try_on_windows.py <folder game> <folder robot>

It packs the folder into a zip as GitHub does, and Windows unpacks it. Two days of playing in a folder with a space, an "&" and other letters. In between everything that goes wrong at home: a second Start, the computer is switched off, a program sits on the port, the window is closed.
GitHub's user is an administrator, which Postgres refuses, so that is tried too.
"""
import hashlib, os, re, shutil, signal, socket, subprocess, sys, tempfile, time
from pathlib import Path

PORT = 28211  # House.Port
NEW_WINDOW = 0x10  # CREATE_NEW_CONSOLE: each double click has a window of its own


def say(words): print(f"try: {words}", flush=True)


def need(good, words):
    if not good: raise SystemExit(f"try: RED, {words}")


def private(address):
    a, b = [int(part) for part in address.split(".")[:2]]
    return a in (127, 10) or (a, b) == (192, 168) or a == 172 and 16 <= b < 32


def listening(said, port):
    """The addresses on which somebody waits at this port, from what netstat -an says."""
    return [found[1] for line in said.splitlines() if (found := re.match(rf"\s*TCP\s+(\S+):{port}\s+\S+\s+LISTENING", line))]


def of_the_app(repo):
    """(address, port) that a test version of the app tries by itself."""
    text = (repo / "client/Assets/Game/Net/Logic/HouseServer.cs").read_text(encoding="utf-8")
    return re.search(r'Emulator = "([0-9.]+)"', text)[1], int(re.search(r"int Port = (\d+);", text)[1])


def like_an_emulator(address, port):
    """BlueStacks cannot run here. What it does for the app can: whoever calls this address reaches 127.0.0.1 of the computer.
    https://learn.microsoft.com/windows-server/networking/technologies/netsh/netsh-interface-portproxy"""
    subprocess.run(["netsh", "interface", "ipv4", "add", "address", "Loopback Pseudo-Interface 1", address, "255.255.255.255"], check=True)
    subprocess.run(["netsh", "interface", "portproxy", "add", "v4tov4", f"listenaddress={address}", f"listenport={port}", "connectaddress=127.0.0.1", f"connectport={port}"], check=True)


def hears(to, port, caller=None):
    """Does the server say anything to somebody who begins as every HTTP/2 client does? caller: the address that the call comes from. Red when the call does not even arrive."""
    with socket.socket() as line:
        line.settimeout(10)
        if caller: line.bind((caller, 0))
        line.connect((to, port))
        try:
            line.sendall(b"PRI * HTTP/2.0\r\n\r\nSM\r\n\r\n" + b"\0\0\0\4\0\0\0\0\0")
            return bool(line.recv(9))
        except ConnectionError: return False


OUTSIDE = "203.0.113.7"  # an address for examples (RFC 5737). Nobody in a house has it


def reaches(to, caller):
    """Does a call from this address really arrive there? Asked of a server that lets everybody in and says who called. "No way there" is no answer to whether ours hangs up."""
    with socket.socket() as open_to_all, socket.socket() as line:
        open_to_all.bind((to, 0))
        open_to_all.listen()
        open_to_all.settimeout(5)
        line.settimeout(5)
        try:
            line.bind((caller, 0))
            line.connect(open_to_all.getsockname())
            served, seen = open_to_all.accept()
            with served: served.sendall(b"come in")
            return seen[0] == caller and line.recv(7) == b"come in"
        except OSError: return False


def from_outside(addresses):
    """Gives this computer the address of a stranger too, and finds the one of the server that a call from there reaches. Windows by itself sends nothing from the address of one adapter over another
    one ("strong host"): https://learn.microsoft.com/powershell/module/nettcpip/set-netipinterface"""
    shell = lambda command: subprocess.run(["powershell", "-NoProfile", "-Command", command], check=True)
    add = f"New-NetIPAddress -IPAddress {OUTSIDE} -PrefixLength 32 -PolicyStore ActiveStore"
    ways = (("on the loopback adapter", f"{add} -InterfaceAlias 'Loopback Pseudo-Interface 1' | Out-Null"),
            ("from one adapter to another", "Get-NetIPInterface -AddressFamily IPv4 | Set-NetIPInterface -WeakHostSend Enabled -WeakHostReceive Enabled"))
    for name, command in ways:
        shell(command)
        for _ in range(10):  # Windows looks first whether somebody else has the address
            for to in addresses:
                if reaches(to, OUTSIDE): say(f"a call from {OUTSIDE} reaches {to} ({name}): an open server there answers it"); return to
            time.sleep(1)
    need(False, f"no call from {OUTSIDE} reaches this computer, so nobody knows whether the server hangs up")


def unzip(game, temp, place):
    """With what Windows has for it."""
    packed = shutil.make_archive(str(temp / "game-for-windows"), "zip", game)
    env = {**os.environ, "FROM": packed, "TO": str(place)}
    subprocess.run(["powershell", "-NoProfile", "-Command", "$ProgressPreference = 'SilentlyContinue'; Expand-Archive -LiteralPath $env:FROM -DestinationPath $env:TO"], env=env, check=True)
    need(sums(place) == sums(game), "the unpacked folder is another one")
    say(f"unpacked {Path(packed).stat().st_size / 1e6:.0f} MB")


def sums(folder):
    return {str(file.relative_to(folder)): hashlib.sha256(file.read_bytes()).hexdigest() for file in folder.rglob("*") if file.is_file()}


class Computer:
    def __init__(self, game, robot, home, temp):
        self.game, self.robot, self.home, self.temp, self.windows, self.said = game, robot, home, temp, [], []
        self.at = "127.0.0.1"
        self.env = {**os.environ, "PLAYTEST_HOME": str(home)} if home else dict(os.environ)

    def click(self, name, typed=None):
        """A double click. (process, file with what the window says)"""
        out, keys = self.temp / f"window-{len(self.said)}.txt", self.temp / f"typed-{len(self.said)}.txt"
        keys.write_text(typed or "", encoding="utf-8")
        self.said.append(out)
        # /s and one more pair of quotes: https://learn.microsoft.com/windows-server/administration/windows-commands/cmd
        with open(out, "wb") as to, open(keys, "rb") as typing:
            process = subprocess.Popen(f'cmd /s /c ""{self.game / (name + ".cmd")}""', stdin=typing, stdout=to, stderr=to, env=self.env, creationflags=NEW_WINDOW)
        self.windows.append(process)
        return process, out

    def text(self, out): return out.read_text(encoding="utf-8", errors="replace")

    def start(self, command=None):
        """Until READY."""
        begin = time.monotonic()
        process, out = command() if command else self.click("Start")
        while "Version " not in self.text(out):
            need(process.poll() is None and time.monotonic() - begin < 240, "Start did not get READY:\n" + self.text(out) + self.logs())
            time.sleep(0.3)
        need("READY" in self.text(out), self.text(out))
        say(f"READY after {time.monotonic() - begin:.0f} s")
        return process, out

    def does(self, name, words, typed=None, code=0):
        process, out = self.click(name, typed)
        try: ended = process.wait(120)
        except subprocess.TimeoutExpired: ended = "nothing after two minutes"
        need(ended == code and words in self.text(out), f"{name} ended with {ended}:\n{self.text(out)}{self.logs()}")
        say(f"{name}: {words}")

    def ends(self, process, out):
        try: process.wait(60)
        except subprocess.TimeoutExpired: need(False, "the window did not end:\n" + self.text(out))
        need(not (self.world() / "postmaster.pid").exists(), "the database did not end cleanly")

    def play(self, what, port=PORT, at=None):
        done = subprocess.run([str(self.robot / "Game.Playtest.Robot.exe"), what, f"http://{at or self.at}:{port}", str(self.game / "program/config"), str(self.temp / "note.json")], capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=240)
        need(done.returncode == 0, f"the player could not {what}:\n{done.stdout}{done.stderr}{self.logs()}")
        say(done.stdout.strip().replace("\n", " | "))

    def world(self): return (self.home or Path(os.environ["LOCALAPPDATA"], "GamePlaytest")) / "world"

    def database(self): return [line.strip() for line in (self.world() / "postmaster.pid").read_text().splitlines()]

    def logs(self):
        return "".join(f"\n--- {name}\n" + "\n".join((self.world().parent / name).read_text(encoding="utf-8", errors="replace").splitlines()[-40:]) for name in ("database.log", "server.log") if (self.world().parent / name).exists())


def processes():
    """{number: (number of its parent, when it began)} of everything that runs. Windows gives a number again, so the time belongs to it."""
    said = subprocess.run(["powershell", "-NoProfile", "-Command", "Get-CimInstance Win32_Process | ForEach-Object { \"$($_.ProcessId) $($_.ParentProcessId) $(if ($_.CreationDate) { $_.CreationDate.Ticks } else { 0 })\" }"],
                          capture_output=True, text=True, check=True).stdout
    return {int(own): (int(parent), int(began)) for own, parent, began in map(str.split, filter(str.strip, said.splitlines()))}


def family(all_of_them, known):
    """{(number, when it began)}: those of known that still run, and all their children. A child is younger than its parent: else its parent had the number of one that is long gone."""
    began = dict(known)
    out = {(pid, began[pid]) for pid in began if pid in all_of_them and all_of_them[pid][1] == began[pid]}
    more = True
    while more:
        found = {(pid, at) for pid, (parent, at) in all_of_them.items() if parent in began and at >= began[parent] and pid not in began}
        began.update(found)
        out |= found
        more = bool(found)
    return out


def kill(pid):
    """What it says is not asked: a child of the database that ends by itself in between makes taskkill say 128, and that is no fault."""
    subprocess.run(["taskkill", "/F", "/T", "/PID", str(pid)], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)


def force(pid, kill=kill, look=processes, seconds=30):
    """Ends a process and its children. What counts is that none of them is there afterwards."""
    pid, now = int(pid), look()
    need(pid in now, f"process {pid} was gone before anybody ended it")
    known = family(now, {(pid, now[pid][1])})
    kill(pid)
    end = time.monotonic() + seconds
    while left := family(look(), known):
        need(time.monotonic() < end, f"these processes live on: {sorted(number for number, _ in left)}")
        time.sleep(0.5)


def force_sees_who_lives_on():
    """Without this a force that ends nobody would look like one that worked. With a real process that has a child."""
    one = subprocess.Popen([sys.executable, "-I", "-c", "import subprocess,sys; subprocess.run([sys.executable, '-I', '-c', 'import time; time.sleep(120)'])"])
    end = time.monotonic() + 20
    while len(both := family(now := processes(), {(one.pid, now[one.pid][1])})) < 2: need(time.monotonic() < end, "the process for the counter test has no child")
    try: force(one.pid, kill=lambda pid: None, seconds=2)
    except SystemExit as red: need("live on" in str(red), str(red))
    else: need(False, "nobody ended the process, and it was not noticed")
    child = next(pid for pid, _ in both if pid != one.pid)
    # Only the parent: its child lives on.
    try: force(one.pid, kill=lambda pid: one.kill(), seconds=2)
    except SystemExit as red: need(f"[{child}]" in str(red), str(red))
    else: need(False, "the child lives on, and it was not noticed")
    force(child)
    say("whoever lives on is noticed")


def main(game, robot):
    temp = Path(tempfile.mkdtemp(dir="C:\\"))
    place = temp / "Ein Spiel für Жанна & Co"
    unzip(game, temp, place)
    before = sums(place)
    home = temp / "Benutzer Müller Ж" / "GamePlaytest"
    home.parent.mkdir()
    pc = Computer(place, robot, home, temp)
    pc.at, port = of_the_app(Path(__file__).resolve().parents[2])
    need(port == PORT, f"the app looks at port {port}")
    like_an_emulator(pc.at, port)
    say(f"the player calls {pc.at}:{port}, as the app does by itself")

    force_sees_who_lives_on()
    pc.does("Gifts", "Double click Start", code=1)
    window = pc.start()
    said = subprocess.run(["netstat", "-an", "-p", "TCP"], capture_output=True, text=True, check=True).stdout
    game_at, base_at = listening(said, PORT), listening(said, pc.database()[3])
    say(f"the game listens on {game_at}, the database on {base_at}")
    need("127.0.0.1" in game_at and all(map(private, game_at)) and base_at == ["127.0.0.1"], "somebody outside could reach it")
    # As if a router passed a call from the internet on.
    to = from_outside([address for address in game_at if address != pc.at])
    need(hears(to, PORT), "the server does not answer a caller in the house")
    need(not hears(to, PORT, OUTSIDE), "the server talks to a caller from outside")
    need(reaches(to, OUTSIDE), "the way of the call from outside was gone meanwhile")
    say(f"our server at {to} answers a caller in the house and hangs up on {OUTSIDE}")
    pc.play("play")
    pc.does("Gifts", "Sent to the newest player")
    pc.play("pull")
    pc.does("Start", "running already")
    pc.play("check")
    pc.does("Stop", "Everything is saved")
    pc.ends(*window)

    say("the next day")
    window = pc.start()
    pc.play("check")
    say("the program is ended by force, and the database lives on")
    force(window[0].pid)
    window = pc.start()
    pc.play("check")
    say("somebody ends the database, and the window says so")
    force(pc.database()[0])
    try: ended = window[0].wait(60)
    except subprocess.TimeoutExpired: ended = "nothing"
    need(ended == 1 and "The database has ended by itself" in pc.text(window[1]), f"it ended with {ended}:\n{pc.text(window[1])}")
    window = pc.start()
    pc.play("check")
    say("the computer is switched off")
    base = pc.database()[0]
    force(window[0].pid)
    force(base)
    time.sleep(2)

    say("another program sits on the port, and then the window is closed")
    with socket.socket() as other:
        other.bind(("127.0.0.1", PORT))
        other.listen()
        def alone():
            out = temp / "alone.txt"
            pc.said.append(out)
            with open(out, "wb") as to: return subprocess.Popen([str(place / "program/Game.Playtest.exe"), "start"], stdin=subprocess.DEVNULL, stdout=to, stderr=to, env=pc.env, creationflags=subprocess.CREATE_NEW_PROCESS_GROUP), out
        window = pc.start(alone)
        need(f"10.0.2.2:{PORT + 1}" in pc.text(window[1]), "it does not say the other port:\n" + pc.text(window[1]))
        pc.play("check", PORT + 1, "127.0.0.1")
        window[0].send_signal(signal.CTRL_BREAK_EVENT)
        pc.ends(*window)

    pc.does("Start over", "Nothing was changed", "no\n")
    pc.does("Start over", "Double click Start", "yes\n")
    window = pc.start()
    pc.play("fresh")
    pc.does("Stop", "Everything is saved")
    pc.ends(*window)

    key = (home / "database-key.txt").read_text().strip()
    need(len(key) == 64, "there is no key")
    for file in [*pc.said, home / "server.log", home / "database.log"]: need(key.lower() not in pc.text(file).lower(), f"the key of the database stands in {file.name}")
    need(sums(place) == before, "the folder of the game is not as it was")

    say("where it lies on a real computer")
    pc = Computer(place, robot, None, temp)
    window = pc.start()
    pc.does("Stop", "Everything is saved")
    pc.ends(*window)
    say("GREEN")


if __name__ == "__main__":
    if len(sys.argv) != 3: sys.exit(__doc__)
    sys.stdout.reconfigure(encoding="utf-8")
    main(Path(sys.argv[1]).resolve(), Path(sys.argv[2]).resolve())
