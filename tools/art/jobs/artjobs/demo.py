"""A free run of the three ways of the trial T-030, with a figure drawn by code: a = a general model changes the still, b = PixelLab
does, c = a cheap clip is the guide for the strike. Nothing is sent and nothing costs. ../../demo.py takes it from here to the comparison."""
import json

from . import record, stills
from .job import Studio
from .pretend import pixel_ends, pixel_figure

STILL = "art-src/units/u01/still/pixels/pixels.png"
WAYS = {"a": "google/nano-banana-3/edit", "b": "pixellab/edit-image-pro-flash", "c": "blackforestlabs/flux-3.1/edit-image"}
POSES = {"idle": ("the sword arm points at 40 degrees", "the sword arm points at 44 degrees, the body leans 1 back"),
         "skill": ("the sword arm points at 160 degrees, the body leans 6 back", "the sword arm points at 95 degrees, the body leans 8 ahead", "the sword arm points at 50 degrees, the body leans 6 ahead")}


def pose_job(way, action, number, change):
    return {"kind": "pose", "unit": "u01", "action": action, "pose": f"p{number}", "trial": way, "still": STILL, "change": change, "model": WAYS[way], "resolution": "2K", "level": 0}


def poses(root):
    """Makes the still and the pictures, and writes demo.json: which picture is which pose of which way."""
    drawn = root / "artifacts" / "pixels.png"
    drawn.parent.mkdir(parents=True)
    pixel_figure().save(drawn)
    still = stills.add(root, "u01", "pixels", drawn, "drawn by code", "none", "a stand-in figure in pixels", "none needed, our own drawing", record.now()[:10], 0, pretend=True)
    record.review(still.parent / "asset.json", "approved", "reviewer", "stand-in for a pretend run")
    studio, made = Studio(root, pretend=True), {}
    clip, _ = studio.run({"unit": "u01", "action": "skill", "trial": "c", "still": STILL, "motion": "The figure swings its blade once from high to low.", "seconds": 3, "model": "fal-ai/kling-video/v3/standard/image-to-video", "resolution": "720p", "level": 0})
    guide = stills.frame(root, clip / "asset.json", 40, "strike").relative_to(root).as_posix()
    for way in WAYS:
        for action, changes in POSES.items():
            if action == "idle" and way != "a": continue
            for n, change in enumerate(changes, 1):
                out, about = studio.run({**pose_job(way, action, n, change), **({"guide": guide} if way == "c" and n == 2 else {})})
                made.setdefault(way, {}).setdefault(action, []).append((out / about["file"]["name"]).relative_to(root).as_posix())
    about = {"still": STILL, "weapon": pixel_ends(), "ways": made, "pretend_usd": studio.spent("u01")}
    (root / "demo.json").write_text(json.dumps(about, indent=2) + "\n", encoding="utf-8")
    return about
