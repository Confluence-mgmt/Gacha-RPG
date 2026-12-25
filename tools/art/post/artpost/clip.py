"""Reads clips and picks the frames an action needs."""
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


def read_clip(path):
    """A video, or a folder of numbered PNG files. Gives a list of BGR pictures."""
    if path.is_dir():
        frames = [read_image(p)[:, :, :3] for p in sorted(path.glob("*.png"))]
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
    small = [cv2.resize(f, (64, max(8, 64 * f.shape[0] // f.shape[1])), interpolation=cv2.INTER_AREA).astype(np.float32) for f in frames]
    return np.stack(small)


def _reach(frames):
    """How far the figure stretches in each frame, in thumb pixels: a first guess at the strike."""
    out = []
    for t in _thumbs(frames):
        back = np.median(np.concatenate([t[0], t[-1], t[:, 0], t[:, -1]]), axis=0)
        cols = np.where((np.abs(t - back).max(axis=2) > 40).sum(axis=0) > 0)[0]
        out.append(cols[-1] - cols[0] if len(cols) else 0)
    return np.convolve(np.pad(np.array(out, float), 1, mode="edge"), [0.25, 0.5, 0.25], mode="valid")


def pick(frames, row, job):
    """The source frame for every frame of the action, plus what had to be guessed.

    job may say start, end, hit and loop_start, all as frame numbers of the clip, counted from 0. The hit frame of the
    table shows exactly the frame named by hit. Frames are picked, never blended: a blend shows two swords.
    """
    count, last, guessed = row["frames"], len(frames) - 1, []
    if len(frames) < count / 2: raise InputError(f"the clip has {len(frames)} frames, too few for an action of {count}")

    def number(key):
        v = job.get(key)
        if v is None: return None
        if type(v) is not int or not 0 <= v <= last: raise InputError(f"{key}: {v} is not a frame of the clip (0 to {last})")
        return v
    start, end, hit, mid = number("start") or 0, number("end"), number("hit"), number("loop_start")
    if row["loop"]:
        thumbs, turn = _thumbs(frames), row["loop_from"]
        far = lambda a, b: float(np.abs(thumbs[a] - thumbs[b]).mean())
        if turn and mid is None: guessed.append("loop_start")
        if end is None: guessed.append("end")
        length = last - start
        mids = [start] if not turn else [mid] if mid is not None else range(start + int(length * .35), start + int(length * .6) + 1)
        # The longest loop wins when several ends fit equally well.
        ends = [end] if end is not None else range(start + int(length * (.8 if turn else .5)), last + 1)
        pairs = [(round(far(m, e), 1), -(e - m), m, e) for m in mids for e in ends if e > m]
        if not pairs: raise InputError("the loop has no length: check start, loop_start and end")
        _, _, mid, end = min(pairs)
        # The frame at "end" looks like the first of the loop, so it is not played twice.
        points = ([(0, start)] if turn else []) + [(turn, mid), (count, end)]
    else:
        end = last if end is None else end
        points = [(0, start), (count - 1, end)]
        if row["hits"]:
            at = row["hits"][0]
            if hit is None:
                guessed.append("hit")
                reach = _reach(frames[start:end + 1])
                lo = max(1, len(reach) // 6)
                hit = start + lo + int(np.argmax(reach[lo:max(lo + 1, len(reach) - lo)]))
            points.insert(1, (at, hit))
    if any(b[1] <= a[1] for a, b in zip(points, points[1:])):
        raise InputError(f"start, hit and end must follow each other, got {[p[1] for p in points]}")
    index = np.interp(np.arange(count), [p[0] for p in points], [p[1] for p in points])
    return [int(i + 0.5) for i in index], guessed
