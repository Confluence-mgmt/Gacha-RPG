"""Reads clips and picks the frames an action needs."""
import re

import cv2
import numpy as np

from .settings import InputError

VIDEO = {".mp4", ".mov", ".webm", ".mkv", ".avi"}


def read_image(path):
    img = cv2.imread(str(path), cv2.IMREAD_UNCHANGED)
    if img is None: raise InputError(f"{path} is not a picture that can be read")
    if img.dtype != np.uint8: img = cv2.convertScaleAbs(img, alpha=255.0 / np.iinfo(img.dtype).max)
    if img.ndim == 2: img = cv2.cvtColor(img, cv2.COLOR_GRAY2BGR)
    return img


def natural(path):
    """2.png comes before 10.png."""
    return [int(t) if t.isdigit() else t.lower() for t in re.split(r"(\d+)", path.name)]


def read_clip(path):
    """A video, or a folder of numbered PNG files. Gives a list of BGR pictures."""
    if path.is_dir():
        frames = [read_image(p)[:, :, :3] for p in sorted(path.glob("*.png"), key=natural)]
    elif path.suffix.lower() in VIDEO and path.is_file():
        video, frames = cv2.VideoCapture(str(path), cv2.CAP_FFMPEG), []
        while True:
            ok, frame = video.read()
            if not ok: break
            frames.append(frame)
        video.release()
    else:
        raise InputError(f"{path}: no such clip. A clip is a video ({', '.join(sorted(VIDEO))}) or a folder of PNG files")
    if len(frames) < 2: raise InputError(f"{path}: holds {len(frames)} frames that can be read")
    if len({f.shape for f in frames}) > 1: raise InputError(f"{path}: the frames differ in size")
    return frames


def _thumbs(frames):
    """Small pictures of the difference to the screen, with the figure's middle in the middle: a slow drift must not count."""
    out = []
    for f in frames:
        t = cv2.resize(f, (96, max(8, 96 * f.shape[0] // f.shape[1])), interpolation=cv2.INTER_AREA).astype(np.float32)
        t = np.abs(t - np.median(np.concatenate([t[0], t[-1], t[:, 0], t[:, -1]]), axis=0))
        weight = cv2.threshold(t.max(axis=2), 40, 1, cv2.THRESH_BINARY)[1]
        m = cv2.moments(weight)
        if m["m00"]:
            to = np.float32([[1, 0, t.shape[1] / 2 - m["m10"] / m["m00"]], [0, 1, t.shape[0] / 2 - m["m01"] / m["m00"]]])
            t = cv2.warpAffine(t, to, (t.shape[1], t.shape[0]))
        out.append(t)
    return np.stack(out)


def _reach(thumbs):
    """How far the figure stretches in each frame, in thumb pixels: a first guess at the strike."""
    out = []
    for t in thumbs:
        cols = np.where((t.max(axis=2) > 40).any(axis=0))[0]
        out.append(cols[-1] - cols[0] if len(cols) else 0)
    return np.convolve(np.pad(np.array(out, float), 1, mode="edge"), [0.25, 0.5, 0.25], mode="valid")


def _glide(a, b, n):
    """n steps from a to b that get smaller towards the pose at the end ("slow in and slow out", one of the 12 principles of
    animation of Thomas and Johnston, "The Illusion of Life"). Only half of it, and with a few steps none, because then
    the first one would get as big as the strike."""
    t = np.arange(1, n + 1) / max(n, 1)
    return [a + (b - a) * p for p in ((t + np.sin(np.pi / 2 * t)) / 2 if n > 3 else t)]


def guessed_words(guessed): return f". {' and '.join(guessed)} were guessed, name them in unit.json" if guessed else ""


def stiff_end(index, row):
    """Says so when nearly nothing of the clip is left after the hit: the way back would be one or two frozen pictures."""
    hit, rest = row["hits"][0], row["timing"][-1]
    left = index[-1] - index[hit - 1]
    if left > rest / 2: return ""
    return f"after the hit only {left} frame{'s' * (left > 1)} of the clip {'are' if left > 1 else 'is'} left for {rest} frames of the way back, so it freezes. Set end later"


def pick(frames, row, job):
    """The number of the clip's frame for every frame of the action, plus what had to be guessed. Both count from 1.

    job may say start, back, hit, end and loop_start. An attack is retimed to the row's timing: from start to the furthest
    wind-up (back), which is held, one smear frame, the hit, which is held, and on to end. Held means the same number
    again. Frames are picked, never blended: a blend shows two swords.
    """
    count, last, guessed = row["frames"], len(frames), []
    if last < count / 2: raise InputError(f"the clip has {last} frames, too few for an action of {count}")

    def number(key, other=None):
        v = job.get(key)
        if v is None: return other
        if type(v) is not int or not 1 <= v <= last: raise InputError(f"{key}: {v} is not a frame of the clip (1 to {last})")
        return v
    start, end, back, hit, mid = number("start", 1), number("end"), number("back"), number("hit"), number("loop_start")

    def follow(**marks):
        if any(b <= a for a, b in zip(marks.values(), list(marks.values())[1:])):
            raise InputError(f"{', '.join(marks)} must follow each other, got {list(marks.values())}" + guessed_words(guessed))
    if row["hits"] or row["loop"]:
        thumbs = _thumbs(frames)
        step = lambda a, b: float(np.abs(thumbs[a - 1] - thumbs[b - 1]).mean())
    if row["loop"]:
        turn = row["loop_from"]

        def far(a, b):  # Same pose AND same direction: half way through a breath the pose is the same too.
            return step(a, b) + step(a + 1, b + 1) if b < last else step(a, b) + step(a - 1, b - 1) if a > 1 else 2 * step(a, b)
        if turn > 1 and mid is None: guessed.append("loop_start")
        if end is None: guessed.append("end")
        length = last - start
        mids = [start] if turn == 1 else [mid] if mid is not None else range(start + int(length * .35), start + int(length * .6) + 1)
        # The longest loop wins when several ends fit equally well.
        ends = [end] if end is not None else range(start + int(length * (.8 if turn > 1 else .6)), last + 1)
        pairs = [(round(far(m, e), 1), -(e - m), m, e) for m in mids for e in ends if e > m]
        if not pairs: raise InputError("the loop has no length: check start, loop_start and end")
        _, _, mid, end = min(pairs)
        if turn > 1: follow(start=start, loop_start=mid)
        # The frame at "end" looks like the first of the loop, so it is not played twice.
        points = ([(1, start)] if turn > 1 else []) + [(turn, mid), (count + 1, end)]
        index = np.interp(np.arange(1, count + 1), [p[0] for p in points], [p[1] for p in points])
    elif row["hits"]:
        end = last if end is None else end
        if hit is None:
            guessed.append("hit")
            reach = _reach(thumbs[start - 1:end])
            lo = max(3, len(reach) // 6)  # Room for a wind-up and a smear before it.
            reach = reach[lo:max(lo + 1, len(reach) - lo)]
            hit = start + lo + int(np.argmax(reach >= .97 * reach.max()))  # Where the arm gets there, not where it lingers.
        if back is None:  # The turning point: far from the first pose and from the strike.
            guessed.append("back")
            back = max(range(start + 1, hit - 1), key=lambda i: step(start, i) + step(i, hit), default=start)
        follow(start=start, back=back, hit=hit, end=end)
        if hit - back < 2: raise InputError(f"back {back} and hit {hit} need a frame between them for the smear")
        # Half of the movement, not of the time, so that both steps of the strike are big.
        way = np.cumsum([step(i, i + 1) for i in range(back, hit)])
        smear = back + 1 + int(np.abs(way[:-1] - way[-1] / 2).argmin())
        wind, wait, _, _, stay, rest = row["timing"]
        # With one or two frames there is no time to show the first pose too: the first step would be a jump as big as the strike.
        up = [start, *_glide(start, back, wind - 1)] if wind > 2 else _glide(start, back, wind)
        index = up + [back] * wait + [smear] + [hit] * (1 + stay) + _glide(hit, end, rest)
    else:
        end = last if end is None else end
        follow(start=start, end=end)
        index = np.linspace(start, end, count)
    return [int(i + 0.5) for i in index], guessed
