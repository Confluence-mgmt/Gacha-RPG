"""The tools of make.py: read a source, shape it, put layers together, bring them to a loudness, write the file. Everything here gives the same result each time."""
import functools, pathlib, subprocess, wave

import numpy as np
from scipy.signal import butter, fftconvolve, sosfilt, sosfiltfilt

RATE = 48_000
CACHE = None  # the folder with the fetched sources, set by make.py


@functools.lru_cache(maxsize=512)
def read(name):
    """A source as two channels of numbers. `name` is the folder of its pack and a part of its file name that only one file has."""
    pack, part = name.split("/", 1)
    found = [p for p in sorted((CACHE / pack).rglob("*")) if p.suffix.lower() in (".wav", ".ogg", ".mp3", ".flac") and part in p.as_posix() and "__MACOSX" not in p.as_posix()]
    exact = [p for p in found if p.stem == part.split("/")[-1]]
    if len(exact or found) != 1:
        raise SystemExit(f"{name}: {len(exact or found)} files fit, one should")
    return decode((exact or found)[0])


def decode(path):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(path), "-ac", "2", "-ar", str(RATE), "-f", "f32le", "-"], capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.float32).reshape(-1, 2).astype(np.float64)


def strongest(x, seconds=.05):
    """The loudest stretch of this length, as one number."""
    n = min(len(x), int(seconds * RATE))
    p = np.cumsum(np.r_[0, (x ** 2).mean(1)])
    return np.sqrt(max((p[n:] - p[:-n]).max() / n, 1e-18))


def cut(x, low=None, high=None):
    """Nothing under `low` and nothing over `high`, in hertz."""
    if low: x = sosfilt(butter(4, low, "high", fs=RATE, output="sos"), x, axis=0)
    if high: x = sosfilt(butter(4, high, "low", fs=RATE, output="sos"), x, axis=0)
    return x


def pitched(x, by):
    if by == 1: return x
    at = np.arange(0, len(x) - 1, by)
    return np.stack([np.interp(at, np.arange(len(x)), x[:, c]) for c in (0, 1)], 1)


def layer(name, db=0., at=0., pitch=1., low=None, high=None, first=0., lasts=None, dies=None, comes=None, back=False, side=0.):
    """One source, ready to be laid down.
    db: beside the others, each of which is made equally strong first. at: when it begins, in seconds. first, lasts: which part of it. dies: in so many seconds it is down by 60 dB.
    comes: it swells for so long. back: from its end to its start. side: -1 left, 1 right."""
    x = read(name)
    loud = np.abs(x).max(1)
    begins = int(np.argmax(loud > .08 * loud.max()))  # the silence before a contact would make it late
    x = pitched(x[max(0, begins - 24) + int(first * RATE):], pitch)
    if back: x = x[::-1]
    if lasts: x = x[:int(lasts * RATE)]
    x = cut(x, low, high).copy()
    t = np.arange(len(x)) / RATE
    if dies: x *= (10 ** (-3 * t / dies))[:, None]
    if comes: x *= (np.minimum(1, t / comes) ** 2)[:, None]
    out = min(len(x), int(.012 * RATE))
    x[len(x) - out:] *= np.linspace(1, 0, out)[:, None]
    if side: x = x * [min(1, 1 - side), min(1, 1 + side)]
    return at, x / strongest(x) * 10 ** (db / 20)


def lay(seconds, *layers):
    out = np.zeros((int(seconds * RATE), 2))
    for at, x in layers:
        i = int(at * RATE)
        x = x[:max(0, len(out) - i)]
        out[i:i + len(x)] += x
    return out


def deep(at=0., from_=110, to=45, dies=.35, db=0.):
    """The weight under a blow, which no free recording has clean: one wave that falls. `glue` gives it the overtones by which a phone plays it."""
    t = np.arange(int(dies * RATE)) / RATE
    note = to + (from_ - to) * np.exp(-t * 18)
    x = np.sin(2 * np.pi * np.cumsum(note) / RATE) * 10 ** (-3 * t / dies) * np.minimum(1, t / .002)
    x = np.stack([x, x], 1)
    return at, x / strongest(x) * 10 ** (db / 20)


def room(x, seconds=.5, db=-16., high=6000, seed=1):
    """The place it happens in: noise that dies away, another one for each ear."""
    dice = np.random.default_rng(seed)
    n = int(seconds * RATE)
    t = np.arange(n) / RATE
    tail = cut(dice.standard_normal((n, 2)) * (10 ** (-3 * t / seconds))[:, None], 180, high)
    tail[:int(.008 * RATE)] = 0
    wet = np.stack([fftconvolve(x[:, c], tail[:, c])[:len(x)] for c in (0, 1)], 1)
    return x + wet / strongest(wet, .1) * strongest(x, .1) * 10 ** (db / 20)


def glue(x, by=2.):
    """Pressed together as one thing, and with overtones."""
    return np.tanh(x / np.abs(x).max() * by)


def round_(x, seconds, fade=.35):
    """A bed that goes round without a seam: its end lies under its start."""
    n, f = int(seconds * RATE), int(fade * RATE)
    while len(x) < n + f:  # too short for that: once more, with the same seam
        k = min(f, len(x) // 3)
        up = np.sin(np.linspace(0, np.pi / 2, k))[:, None]
        x = np.r_[x[:-k], x[-k:] * up[::-1] + x[:k] * up, x[k:]]
    x = x[:n + f].copy()
    up = np.sin(np.linspace(0, np.pi / 2, f))[:, None]
    x[:f] = x[:f] * up + x[n:] * up[::-1]
    return x[:n]


# ---- How loud. ITU-R BS.1770-4: two filters for the head and the ear, then the mean of the square. https://www.itu.int/rec/R-REC-BS.1770

def _heard(x):
    shelf = [[1.53512485958697, -2.69169618940638, 1.19839281085285, 1., -1.69065929318241, .73248077421585]]
    high = [[1., -2., 1., 1., -1.99004745483398, .99007225036621]]
    return sosfilt(high, sosfilt(shelf, x, axis=0), axis=0)


def loudest(x, seconds=.4):
    """LUFS of its loudest 400 ms, silence before and after it included."""
    n = int(seconds * RATE)
    p = np.cumsum(np.r_[np.zeros(n), (_heard(np.r_[x, np.zeros((n, 2))]) ** 2).sum(1)])
    return -.691 + 10 * np.log10(max((p[n:] - p[:-n]).max() / n, 1e-12))


def whole(x):
    """LUFS of all of it: pieces of 400 ms, without the silent ones."""
    n, s = int(.4 * RATE), int(.1 * RATE)
    p = np.cumsum(np.r_[0, (_heard(x) ** 2).sum(1)])
    z = np.array([(p[i + n] - p[i]) / n for i in range(0, len(x) - n, s)])
    def of(v): return -.691 + 10 * np.log10(np.maximum(v, 1e-12))
    z = z[of(z) > -70]
    z = z[of(z) > of(z.mean()) - 10]
    return float(of(z.mean()))


def level(x, lufs, peak=-1.5):
    """To this loudness. What stands out above the peak is pressed down, a few times, until both are right."""
    top = 10 ** (peak / 20)
    for _ in range(12):
        x = x * 10 ** ((lufs - loudest(x)) / 20)
        if np.abs(x).max() <= top: break
        x = np.where(np.abs(x) > .7 * top, np.sign(x) * top * (.7 + .3 * np.tanh((np.abs(x) / top - .7) / .3)), x)
    return x


def ends(x, out=.02):
    """Nothing clicks: it comes within a millisecond, goes softly, and does not push the speaker to one side."""
    still = np.zeros((RATE // 10, 2))
    x = sosfiltfilt(butter(2, 30, "high", fs=RATE, output="sos"), np.r_[still, x, still], axis=0)[len(still):-len(still)]
    a, b = int(.0008 * RATE), int(out * RATE)
    x[:a] *= np.linspace(0, 1, a)[:, None]
    x[-b:] *= (np.linspace(1, 0, b) ** 2)[:, None]
    return x


def write(path, x, stereo):
    path.parent.mkdir(parents=True, exist_ok=True)
    if not stereo: x = x.mean(1, keepdims=True)
    data = np.round(np.clip(x, -1, 1) * 32767).astype("<i2")
    with wave.open(str(path), "wb") as f:
        f.setnchannels(data.shape[1]); f.setsampwidth(2); f.setframerate(RATE); f.writeframes(data.tobytes())


def write_music(path, x, quality):
    path.parent.mkdir(parents=True, exist_ok=True)
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(RATE), "-ac", "2", "-i", "-", "-c:a", "libvorbis", "-q:a", str(quality), "-map_metadata", "-1", "-fflags", "+bitexact",
                    "-flags:a", "+bitexact", str(path)], input=x.astype("<f4").tobytes(), check=True)
