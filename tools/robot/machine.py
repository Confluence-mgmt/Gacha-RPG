"""What the real app needs around it on a plain Linux machine without a graphics card, a sound card or a phone: a screen in memory, a sound card in memory, our real server with its PostgreSQL.
Everything listens on this machine alone and ends with the run. The server is made from the very commit that the app was made from.
"""
import os, re, shutil, signal, socket, subprocess, time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
KEPT = Path("/tmp/gacha-rpg-robot")  # servers that were made before, one for each commit
PORT = 28211  # House.Port of tools/playtest, and what ClientBuild.Linux tells the app
PROGRAMS = Path(os.environ.get("PG_BIN", "/usr/lib/postgresql/16/bin"))
PACKAGES = {"Xvfb": "xvfb", "pulseaudio": "pulseaudio", "ffmpeg": "ffmpeg", "glxinfo": "mesa-utils"}


class Broken(Exception):
    """The machine is not ready: this says nothing about the app."""


def install():
    """Only Ubuntu's own packages, and PostgreSQL from its makers (server/install-postgres.sh). Only what is missing."""
    missing = [package for program, package in PACKAGES.items() if not shutil.which(program)]
    root = [] if os.geteuid() == 0 else ["sudo", "-n"]
    if missing:
        print("robot: installing", *missing, flush=True)
        for command in (["apt-get", "update", "-q"], ["apt-get", "install", "-yq", "--no-install-recommends", *missing, "libgl1-mesa-dri", "libglu1-mesa"]):
            if subprocess.run([*root, "env", "DEBIAN_FRONTEND=noninteractive", *command], stdout=subprocess.DEVNULL).returncode and "install" in command: raise Broken(f"Ubuntu's packages could not be installed: {', '.join(missing)}")
    if not (PROGRAMS / "initdb").exists():
        print("robot: installing PostgreSQL 16", flush=True)
        if subprocess.run(["bash", str(ROOT / "server/install-postgres.sh")], stdout=subprocess.DEVNULL).returncode: raise Broken("PostgreSQL 16 could not be installed")


class Machine:
    """Use it with "with": whatever it has started ends with it, the last one first."""
    def __init__(self, folder, width, height):
        self.folder, self.size, self.running, self.env = Path(folder), (width, height), [], dict(os.environ)
        self.home = self.folder / "home"  # of the app: always an empty one, so each run is a fresh install

    def __enter__(self): return self

    def __exit__(self, *_):
        for name, process, how in reversed(self.running):
            if process.poll() is None:
                process.send_signal(how)
                try: process.wait(40)
                except subprocess.TimeoutExpired: process.kill(); process.wait()

    def start(self, name, command, how=signal.SIGTERM, env=None, **more):
        with open(self.folder / f"{name}.log", "ab") as log:
            process = subprocess.Popen([str(part) for part in command], stdin=subprocess.DEVNULL, stdout=log, stderr=subprocess.STDOUT, env=env or self.env, start_new_session=True, **more)
        self.running.append((name, process, how))
        return process

    def wait_for(self, name, process, seconds, ready):
        end = time.monotonic() + seconds
        while time.monotonic() < end:
            if (found := ready()): return found
            if process.poll() is not None: break
            time.sleep(0.1)
        raise Broken(f"{name} did not start within {seconds} s. It said: {self.log(name)[-600:]}")

    def log(self, name):
        file = self.folder / f"{name}.log"
        return file.read_text(errors="replace") if file.exists() else ""

    def screen(self):
        """Mesa draws with the processor into a screen that lies in memory: as client/ci/unity-tests.sh does for the pictures of every run."""
        read, write = os.pipe()
        process = self.start("screen", ["Xvfb", "-displayfd", write, "-screen", "0", f"{self.size[0]}x{self.size[1]}x24", "-nolisten", "tcp", "-noreset"], pass_fds=[write])
        os.close(write)
        with os.fdopen(read) as said: number = said.readline().strip()  # it takes the first free one and says it, or ends
        if not number: raise Broken(f"Xvfb did not start: {self.log('screen')[-400:]}")
        self.env |= {"DISPLAY": f":{number}", "LIBGL_ALWAYS_SOFTWARE": "true", "GALLIUM_DRIVER": "llvmpipe"}
        said = subprocess.run(["glxinfo", "-B"], env=self.env, capture_output=True, text=True, timeout=60).stdout
        if not re.search(r"core profile version string: 4\.[5-9]", said): raise Broken(f"Mesa gives no OpenGL 4.5: {said[-300:]}")

    def sound(self):
        """A sound card that nobody hears. While a film is made Unity gives its sound to us and not to the card, but without any card it would start in another way than on a phone."""
        place = self.folder / "pulse"
        place.mkdir(mode=0o700)
        self.env |= {"XDG_RUNTIME_DIR": str(place), "PULSE_SERVER": f"unix:{place}/native"}
        process = self.start("sound", ["pulseaudio", "-n", "--daemonize=no", "--exit-idle-time=-1", "--use-pid-file=no", "-L", "module-null-sink sink_name=robot rate=48000 channels=2", "-L", f"module-native-protocol-unix auth-anonymous=1 socket={place}/native"])
        self.wait_for("sound", process, 20, lambda: (place / "native").exists())

    def server(self, commit):
        """Our real server on a new and empty world, by the program that the person runs on a Windows computer (tools/playtest)."""
        with socket.socket() as look:
            look.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
            try: look.bind(("127.0.0.1", PORT))
            except OSError: raise Broken(f"somebody uses port {PORT} already: another run of the robot? One at a time")
        made, world = publish(commit), self.folder / "world"
        world.mkdir()
        env = {**self.env, "PLAYTEST_HOME": str(world), "PG_BIN": str(self.programs())}
        process = self.start("server", [made / "Game.Playtest", "start"], signal.SIGINT, env)
        self.wait_for("server", process, 180, lambda: "READY" in self.log("server"))
        if "Another program uses the usual door" in self.log("server"): raise Broken(f"port {PORT} was taken in the last moment")

    def programs(self):
        """PostgreSQL refuses to run as root, and in a cloud container everybody is root: then its programs run as "postgres", as in tools/playtest/Game.Playtest.Tests/Computer.cs."""
        if os.geteuid(): return PROGRAMS
        folder = self.folder / "programs"
        folder.mkdir()
        for name in ("initdb", "pg_ctl"):
            (folder / name).write_text(f'#!/bin/sh\nchown -R postgres "$PLAYTEST_HOME"\nexec runuser -u postgres -- {PROGRAMS}/{name} "$@"\n')
            (folder / name).chmod(0o755)
        return folder

    def app(self, game, pictures, film):
        """Starts it, and gives its lines: the one for orders, and for a film the one for pictures and the one for sound."""
        self.home.mkdir()
        # Mono names these folders and does not make them, and then the app has nowhere to keep its key.
        for place in ("config", "data", "cache", ".local/share", ".config"): (self.home / place).mkdir(parents=True)
        env = {**self.env, "HOME": str(self.home), "XDG_CONFIG_HOME": str(self.home / "config"), "XDG_DATA_HOME": str(self.home / "data"), "XDG_CACHE_HOME": str(self.home / "cache")}
        with socket.create_server(("127.0.0.1", 0)) as door:
            door.settimeout(0.5)
            width, height = self.size
            process = self.start("app-output", [*game, "-screen-width", width, "-screen-height", height, "-screen-fullscreen", 0, "-force-glcore", "-logFile", self.folder / "app.log", "-robot", door.getsockname()[1], "-robot-pictures", pictures,
                                                *(["-robot-film"] if film else [])], env=env, cwd=self.folder)
            lines = []
            def call():
                try: lines.append(door.accept()[0])
                except TimeoutError: pass
                return len(lines) == (3 if film else 1)
            self.wait_for("app", process, 240, call)
        for line in lines: line.settimeout(None)
        return process, lines


def commit_of(game):
    """Of the finished app: Game.BuildInfo's GitCommit.File."""
    for file in Path(game).glob("*_Data/StreamingAssets/**/*commit*"):
        if re.fullmatch("[0-9a-f]{40}", text := file.read_text().strip()): return text
    raise Broken(f"{game} does not say from which commit it was made")


def publish(commit):
    """The server of this commit, made once and then kept."""
    made = KEPT / f"server-{commit[:12]}"
    if (made / "Game.Playtest").exists(): return made
    git = lambda *words: subprocess.run(["git", "-C", str(ROOT), *words], capture_output=True, text=True)
    if git("cat-file", "-e", commit).returncode and git("fetch", "-q", "--depth=1", "origin", commit).returncode: raise Broken(f"nobody knows the commit {commit} of the app")
    source, half = KEPT / f"source-{commit[:12]}-{os.getpid()}", KEPT / f"half-{commit[:12]}-{os.getpid()}"
    KEPT.mkdir(exist_ok=True)
    print(f"robot: making the server of {commit[:8]}, once", flush=True)
    if (done := git("worktree", "add", "--detach", str(source), commit)).returncode: raise Broken(done.stderr)
    try:
        env = {**os.environ, "GIT_LFS_SKIP_SMUDGE": "1", "DOTNET_CLI_TELEMETRY_OPTOUT": "1", "DOTNET_NOLOGO": "1"}
        dotnet = shutil.which("dotnet") or str(Path.home() / ".dotnet/dotnet")
        done = subprocess.run([dotnet, "publish", "tools/playtest/Game.Playtest", "-c", "Release", "-o", str(half)], cwd=source, env=env, capture_output=True, text=True)
        if done.returncode: raise Broken(f"the server could not be made: {done.stdout[-1500:]}")
        half.rename(made)
    finally: git("worktree", "remove", "--force", str(source))
    return made
