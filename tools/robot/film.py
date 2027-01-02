"""The film of a game: pictures and sound as the app gives them, one picture for each step of the game's own time. So the film does not depend on how fast the machine is.

Proof that the two stay together, on the finished file: at the start and at the end the app shows a white picture and plays a beep of 1000 Hz (the "clap" of film makers).
proof() finds both in the mp4 and compares when they come. Limits: people notice sound that comes 45 ms too early or 125 ms too late (ITU-R BT.1359-1). Ours are narrower.
"""
import array, math, re, subprocess, threading
from pathlib import Path

EARLY, LATE = 0.045, 0.080
BEEP = 1000  # Hz, RobotRunner.cs
LISTEN = 8000  # samples a second are enough to hear it
PIECE = 2  # seconds: the pictures are written in whole pieces, so a run that is cut off loses no more than the last ones, and every piece before can be read


class NoFilm(Exception): pass


def run(*command, **more):
    done = subprocess.run([str(part) for part in command], capture_output=True, **more)
    if done.returncode: raise NoFilm(f"{command[0]}: {done.stderr.decode(errors='replace').strip()[-400:]}")
    return done


def join(folder, hello):
    """Puts pictures and sound together. Returns the file."""
    sound = ["-f", "f32le", "-ar", str(hello["rate"]), "-ac", str(hello["channels"]), "-i", folder / "sound.raw"]
    run("ffmpeg", "-y", "-loglevel", "error", "-i", folder / "silent.mp4", *sound, "-map", "0:v", "-map", "1:a", "-c:v", "copy", "-c:a", "aac", "-b:a", "192k", "-movflags", "+faststart", folder / "film.mp4")
    (folder / "silent.mp4").unlink(); (folder / "sound.raw").unlink()
    return folder / "film.mp4"


def length(film):
    """Of its pictures, in seconds."""
    return float(run("ffprobe", "-v", "error", "-select_streams", "v", "-show_entries", "stream=duration", "-of", "csv=p=0", film).stdout)


class Film:
    """Takes what comes through the two lines of the app until they close."""
    def __init__(self, folder, hello, pictures, sounds):
        self.folder, self.hello = Path(folder), hello
        self.count, self.bytes, self.fault = 0, 0, None
        size = hello["width"] * hello["height"] * 3
        command = ["ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{hello['width']}x{hello['height']}", "-r", f"{hello['pictures']:g}", "-i", "-",
                   "-vf", "vflip,pad=ceil(iw/2)*2:ceil(ih/2)*2", "-c:v", "libx264", "-preset", "veryfast", "-crf", "20", "-pix_fmt", "yuv420p",
                   "-g", str(round(hello["pictures"] * PIECE)), "-movflags", "+frag_keyframe+empty_moov+default_base_moof", "-flush_packets", "1", str(self.folder / "silent.mp4")]
        self.encoder = subprocess.Popen(command, stdin=subprocess.PIPE, stderr=subprocess.PIPE)
        self.threads = [threading.Thread(target=self.take, args=(what, line, size), daemon=True) for what, line in (("pictures", pictures), ("sound", sounds))]
        for thread in self.threads: thread.start()

    def take(self, what, line, size):
        try:
            if what == "pictures":
                with line.makefile("rb") as stream:
                    while len(picture := stream.read(size)) == size:
                        self.encoder.stdin.write(picture)
                        self.count += 1
            else:
                with line.makefile("rb") as stream, open(self.folder / "sound.raw", "wb") as out:
                    while data := stream.read(65536):
                        out.write(data)
                        self.bytes += len(data)
        except OSError as error: self.fault = f"{what}: {error}"  # what has come so far is still a film

    def finish(self):
        """Puts both together. Returns the file."""
        for thread in self.threads: thread.join(120)
        self.encoder.stdin.close()
        said = self.encoder.stderr.read().decode(errors="replace").strip()
        self.encoder.stderr.close()
        if self.encoder.wait(600) or not self.count: raise NoFilm(f"ffmpeg made no film of {self.count} pictures. {said[-400:]}")
        return join(self.folder, self.hello)

    def lengths(self):
        """(seconds of pictures, seconds of sound) that the app gave."""
        return self.count / self.hello["pictures"], self.bytes / 4 / self.hello["channels"] / self.hello["rate"]


def whites(film):
    """When a white picture begins, in seconds of the film."""
    done = run("ffmpeg", "-loglevel", "info", "-i", film, "-vf", "scale=32:32:flags=area,format=gray,signalstats,metadata=print:key=lavfi.signalstats.YLOW", "-an", "-f", "null", "-")
    found, before = [], False
    for at, low in re.findall(r"pts_time:([\d.]+).*?YLOW=([\d.]+)", done.stderr.decode(errors="replace"), re.S):
        white = float(low) >= 250
        if white and not before: found.append(float(at))
        before = white
    return found


def beep(film, near, reach=0.4):
    """When the beep begins that comes near this second. None: there is none."""
    begin = max(0, near - reach)
    data = run("ffmpeg", "-loglevel", "error", "-ss", f"{begin:.6f}", "-t", f"{2 * reach:.6f}", "-i", film, "-vn", "-ac", "1", "-ar", str(LISTEN), "-f", "f32le", "-").stdout
    sound = array.array("f", data[:len(data) // 4 * 4])
    window, hop, turn = LISTEN // 100, LISTEN // 500, 2 * math.pi * BEEP / LISTEN  # 10 ms long, every 2 ms
    def strength(at):
        part = sound[at:at + window]
        return math.hypot(sum(v * math.cos(turn * i) for i, v in enumerate(part)), sum(v * math.sin(turn * i) for i, v in enumerate(part))) * 2 / window
    heard = [strength(at) for at in range(0, max(0, len(sound) - window), hop)]
    most = max(heard, default=0)
    if most < 0.1: return None
    # Half as strong as it gets: then the window lies half over its beginning.
    return begin + (next(i for i, v in enumerate(heard) if v >= most / 2) * hop + window / 2) / LISTEN


QUIET = 0.003  # of full loudness, about -50 dB: nobody hears that
ENOUGH = 5  # seconds between the claps, or the film is too short to say anything about the game


def heard(film, begin, end):
    """(half seconds in which one hears something, all half seconds) of the game itself, between these two seconds."""
    data = run("ffmpeg", "-loglevel", "error", "-ss", f"{begin:.3f}", "-t", f"{end - begin:.3f}", "-i", film, "-vn", "-ac", "1", "-ar", str(LISTEN), "-f", "f32le", "-").stdout
    sound, half = array.array("f", data[:len(data) // 4 * 4]), LISTEN // 2
    parts = [sound[at:at + half] for at in range(0, len(sound) - half + 1, half)]
    return sum(math.sqrt(sum(v * v for v in part) / half) >= QUIET for part in parts), len(parts)


def proof(film, lengths, claps=2):
    """(faults, what was measured) of a finished film. Of one that was cut off there are no lengths, and only the first clap."""
    faults, said = [], []
    if lengths:
        pictures, sound = lengths
        said.append(f"{pictures:.2f} s of pictures, {sound:.2f} s of sound")
        if abs(pictures - sound) > 0.05: faults.append(f"{pictures:.3f} s of pictures have {sound:.3f} s of sound")
    seen = whites(film)
    if len(seen) < claps: faults.append(f"{len(seen)} white pictures of the clap are in the film, and not {claps}")
    for at in ([seen[0], seen[-1]] if len(seen) > 1 else seen):
        beeps = beep(film, at)
        if beeps is None: faults.append(f"no beep at the white picture of second {at:.2f}: the film has no sound there"); continue
        said.append(f"clap at {at:.2f} s: the sound comes {(beeps - at) * 1000:+.0f} ms after the picture")
        if not -EARLY <= beeps - at <= LATE: faults.append(said[-1])
    # The beep is ours. What counts is whether the game makes a sound.
    end = seen[-1] - 0.1 if len(seen) > 1 else length(film) if seen and claps == 1 else 0
    if seen and end - seen[0] >= ENOUGH:
        loud, all_parts = heard(film, seen[0] + 0.3, end)
        said.append(f"the game itself is heard in {loud / 2:g} of {all_parts / 2:g} s")
        if not loud: faults.append("the game is silent: nothing is heard but our own beep")
    return faults, said
