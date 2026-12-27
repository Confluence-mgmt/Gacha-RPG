"""Key poses instead of clips (ruling R66): an action is a few pictures, each held for its own time. No picture is made in between."""
from pathlib import Path

import cv2
import numpy as np

from .clip import read_image
from .grid import feet_of
from .look import NOTHING, Still
from .settings import SETTINGS, InputError, timing

PIXELS = SETTINGS["pixels"]


def _split(frames, count):
    """Evenly, and what is left over goes to the later ones."""
    return [(frames * (i + 1)) // count - (frames * i) // count for i in range(count)]


def lengths(name, row, poses, hit=None):
    """How many frames each pose is held. What unit.json does not say comes from the timing table 9.2: the strike stands on the
    hit frame, the last pose before it is held longest."""
    given, frames = [p.get("hold") for p in poses], row["frames"]
    if len(poses) > frames: raise InputError(f"{len(poses)} poses, but only {frames} frames")
    if any(given) and not all(given): raise InputError("give every pose a hold, or none")
    if not row["hits"]:
        if hit is not None: raise InputError("'hit' is only for attacks")
        if any(given) and sum(given) != frames: raise InputError(f"the holds add up to {sum(given)} frames, the action has {frames}")
        return given if any(given) else _split(frames, len(poses))
    if hit is None or hit > len(poses): raise InputError(f"'hit' must say which pose is the strike, from 1 to {len(poses)}")
    before, after, strike = hit - 1, len(poses) - hit, row["hits"][0]
    wind, wait, smear, _, stay, back = row["timing"]
    if any(given):
        if sum(given) != frames: raise InputError(f"the holds add up to {sum(given)} frames, the action has {frames}")
        if sum(given[:before]) != strike - 1: raise InputError(f"the strike must begin on frame {strike}, so the poses before it must add up to {strike - 1} frames. They add up to {sum(given[:before])}")
        return given
    if not before: raise InputError(f"the strike begins on frame {strike}, so at least one pose must come before it")
    if before > strike - 1 or after > back: raise InputError(f"too many poses: there are {strike - 1} frames before the strike and {back} after it")
    first = _split(wind, before) if wind >= before else [1] * before
    first[-1] = strike - 1 - sum(first[:-1])
    return first + [1 + stay + (0 if after else back)] + (_split(back, after) if after else [])


def bleed(pic):
    """Clear pixels beside the figure take its color, so that a screen that blends pulls in no black."""
    clear = (pic[..., 3] == 0).astype(np.uint8)
    far, label = cv2.distanceTransformWithLabels(clear, cv2.DIST_L2, 5, labelType=cv2.DIST_LABEL_PIXEL)
    own = np.zeros((label.max() + 1, 3), np.uint8)
    own[label[clear == 0]] = pic[clear == 0][:, :3]
    return np.dstack([np.where((far <= SETTINGS["finish"]["bleed_px"])[..., None], own[label], 0), pic[..., 3]]).astype(np.uint8)


class PoseUnit:
    """A unit.json with "pixels": true. The same to its callers as run.Unit, for clips."""

    def __init__(self, folder, job):
        self.folder, self.job = Path(folder), job
        self.timing = timing(job["kind"])
        self.anchors, self.first = job.get("anchors", {}), {}
        self.size = len(read_image(self.file(job["master"])))  # The master says how large the canvas of this unit is.
        feet = feet_of(self.size)
        self.still = self.picture(job["master"])
        self.look = Still(self.still, job.get("weapon"))
        self.kind = {**PIXELS, "frame": self.size, "pivot": feet, "figure": self.look.height}

    def file(self, name):
        path = (self.folder / name).resolve()
        if not path.is_relative_to(self.folder.resolve()): raise InputError(f"{name} lies outside the unit's folder")
        if not path.is_file(): raise InputError(f"{path} is missing")
        return path

    def picture(self, name):
        pic, size = read_image(self.file(name)), self.size
        if pic.shape != (size, size, 4) or not (pic[..., 3] == 0).any() or ((pic[..., 3] > 0) & (pic[..., 3] < 255)).any():
            raise InputError(f"{name} must be {size} x {size} true pixels on a clear background, with hard edges. Make it so first: run.sh grid")
        if not pic[..., 3].any(): raise InputError(f"{name} is empty")
        return bleed(pic)

    def action(self, name):
        job, row = self.job["actions"][name], self.timing[name]
        poses, hit = job["poses"], job.get("hit")
        held = lengths(name, row, poses, hit)
        pictures = [self.picture(p["picture"]) for p in poses]
        said = []
        for i, (pose, pic) in enumerate(zip(poses, pictures), 1):
            said += [f"pose {i}, {pose['picture']}: {n}" for n in self.look.notes(pic, pose.get("weapon"), row["limbs"], row["feet"] == "fall" or job.get("feet") in ("leap", "fall"))]
        if len({p.tobytes() for p in pictures}) < len(pictures): said.append("two poses are the very same picture")
        if row["hits"]:  # What really stands still, for the words on the sheets.
            wound, strike = held[hit - 2], row["hits"][0]
            begins = strike - wound if wound > 1 else strike - 2
            self.timing[name] = {**row, "timing": [begins, strike - 2 - begins, 1, 1, held[hit - 1] - 1, row["frames"] - strike - held[hit - 1] + 1]}
        source = [i for i, n in enumerate(held, 1) for _ in range(n)]
        self.first[name] = pictures[0]
        middle = [int(np.median(v)) for v in np.nonzero(self.still[..., 3])[::-1]]
        # ok says only that nothing stops the pack. Whether a pose is any good is for the one who looks.
        return [pictures[i - 1] for i in source], dict(ok=True, notes=said or [NOTHING], worst_place=middle, shows="pose", source_frames=source, holds=held, guessed=[], checks=[])
