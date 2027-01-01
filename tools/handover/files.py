"""What make.py and drop.py both need: our pictures, and what a PNG or a WAV file is. Plain Python, nothing to install."""
import math, re, struct, zlib
from pathlib import Path

# Never on the glass of a player. HandOverListTests has the same rule once more.
NOT_SEEN = re.compile(r"/(Tests|Editor|ArtLab)/|~/")
RATE = 48000


def pictures(repo):
    """Every picture of the app, by its path in the repo."""
    found = (p.relative_to(repo).as_posix() for p in (repo / "client/Assets").rglob("*.png"))
    return sorted(p for p in found if not NOT_SEEN.search(p))


def is_pointer(data):
    """Git LFS has not brought the picture: its file is three lines of text (README.md, "Without the large pictures")."""
    return data.startswith(b"version https://git-lfs")


class Broken(Exception):
    """The words are for the artist."""


def png(data):
    """Width, height and whether it can be transparent. Every part and every pixel row has to be there."""
    if data[:8] != b"\x89PNG\r\n\x1a\n": raise Broken("is no PNG file, whatever its name says")
    at, packed, head, ended = 8, [], None, False
    while at + 12 <= len(data) and not ended:
        size, kind = struct.unpack(">I4s", data[at:at + 8])
        body = data[at + 8:at + 8 + size]
        if len(body) != size or data[at + 8 + size:at + 12 + size] != struct.pack(">I", zlib.crc32(kind + body)): raise Broken("is broken or cut off")
        if kind == b"IHDR": head = struct.unpack(">IIBBBBB", body)
        if kind == b"IDAT": packed.append(body)
        at, ended = at + 12 + size, kind == b"IEND"
    if not head or not ended: raise Broken("is broken or cut off")
    width, height, depth, color, _, _, laced = head
    if not (0 < width <= 8192 and 0 < height <= 8192): raise Broken("is larger than any picture of the game")
    if depth != 8 or color not in (2, 6) or laced: raise Broken("is not saved as we need it: PNG, 8 bits a channel, RGB with transparency (RGBA), not interlaced")
    want = height * (1 + width * (3 if color == 2 else 4))
    unpack = zlib.decompressobj()
    try: got = len(unpack.decompress(b"".join(packed), want + 1))
    except zlib.error: raise Broken("is broken or cut off")
    if got != want: raise Broken("is broken or cut off")
    return width, height, color == 6


class Wave:
    def __init__(self, data):
        if data[:4] != b"RIFF" or data[8:12] != b"WAVE": raise Broken("is no WAV file, whatever its name says")
        at, form, body = 12, None, None
        while at + 8 <= len(data):
            kind, size = struct.unpack("<4sI", data[at:at + 8])
            part = data[at + 8:at + 8 + size]
            if len(part) != size: raise Broken("is broken or cut off")
            if kind == b"fmt " and size >= 16: form = part
            if kind == b"data": body = part
            at += 8 + size + size % 2
        if form is None or body is None: raise Broken("is broken or cut off")
        code, self.channels, self.rate, _, _, self.bits = struct.unpack("<HHIIHH", form[:16])
        if code == 0xFFFE and len(form) >= 26: code = struct.unpack("<H", form[24:26])[0]  # "extensible": the real kind stands later
        if code != 1 or self.bits not in (16, 24) or self.channels not in (1, 2) or self.rate == 0:
            raise Broken("is not saved as we need it: WAV, PCM, 24 bits (16 is fine), one or two channels")
        self._body, width = body, self.bits // 8
        self.length = len(body) // (width * self.channels)
        self.seconds = self.length / self.rate

    def samples(self):
        """One list for each channel, -1 to 1."""
        n = self.length * self.channels
        if self.bits == 16: all_ = [v / 32768 for v in struct.unpack(f"<{n}h", self._body[:n * 2])]
        else:
            wide = bytearray(n * 4)  # the three bytes go to the top of four, so that the sign is right
            for k in range(3): wide[k + 1::4] = self._body[k:n * 3:3]
            all_ = [v / 2147483648 for v in struct.unpack(f"<{n}i", wide)]
        return [all_[c::self.channels] for c in range(self.channels)]


def loudness(wave):
    """
    ITU-R BS.1770: the loudest 0.4 s, the loudness of all of it (both LUFS), and the highest sample in dB. None: it is silent.
    The two filters are worked out for any rate from the analog values that BS.1770 gives for 48 kHz. A sound shorter than 0.4 s is measured with silence behind it.
    """
    step = max(1, wave.rate // 10)
    blocks, peak = None, 0.0
    for channel in wave.samples():
        if channel: peak = max(peak, max(channel), -min(channel))
        power = _power(_filter(channel, _shelf(wave.rate)), _high(wave.rate), step)
        blocks = power if blocks is None else [a + b for a, b in zip(blocks, power)]
    if peak < 1e-5: return None
    blocks += [0.0] * max(0, 4 - len(blocks))
    means = [sum(blocks[i:i + 4]) / (4 * step) for i in range(len(blocks) - 3)]
    lufs = lambda p: -0.691 + 10 * math.log10(max(p, 1e-12))
    loud = [m for m in means if lufs(m) > -70]
    gate = lufs(sum(loud) / len(loud)) - 10 if loud else -70
    kept = [m for m in loud if lufs(m) > gate]
    return lufs(max(means)), lufs(sum(kept) / len(kept)) if kept else -70.0, 20 * math.log10(peak)


def _shelf(rate):
    gain, q, f = 3.999843853973347, 0.7071752369554196, 1681.974450955533
    k, vh = math.tan(math.pi * f / rate), 10 ** (gain / 20)
    vb, a0 = vh ** 0.4996667741545416, 1 + k / q + k * k
    return (vh + vb * k / q + k * k) / a0, 2 * (k * k - vh) / a0, (vh - vb * k / q + k * k) / a0, 2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0


def _high(rate):
    q, f = 0.5003270373238773, 38.13547087602444
    k = math.tan(math.pi * f / rate)
    a0 = 1 + k / q + k * k
    return 1.0, -2.0, 1.0, 2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0


def _filter(samples, by):
    b0, b1, b2, a1, a2 = by
    one = two = 0.0
    out = []
    for x in samples:
        y = b0 * x + one
        one, two = b1 * x - a1 * y + two, b2 * x - a2 * y
        out.append(y)
    return out


def _power(samples, by, step):
    """The sum of the squares after the filter, for every tenth of a second. The rest at the end counts as one too."""
    out = _filter(samples, by)
    return [sum(v * v for v in out[i:i + step]) for i in range(0, len(out), step)] or [0.0]


def short(path):
    """Where a picture lies in the folder ours, such as UiKit/main.png. An artist gives it back under the same name."""
    path = re.sub(r"^client/Assets/(Art|Game)/", "", path)
    return re.sub(r"(Resources/)?(Looks/[^/]+/Pictures/|Resources/)", "", path)
