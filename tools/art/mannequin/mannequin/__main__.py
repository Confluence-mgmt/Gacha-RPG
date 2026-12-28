"""run.sh check|draw|body|pin   see README.md"""
import argparse
import hashlib
import json
import pathlib
import sys

import numpy as np

from . import files
from .checks import covered, judge, measure
from .pose import Pose, Skeleton
from .camera import Camera


def checked(told, size=(2048, 2048), quiet=False, skeleton=None):
    camera = Camera(told["camera"], size)
    if skeleton is None:
        stored = files.skeleton(told["hero"])
        if stored["from"] != files.body_mark(files.hero(told["hero"])):
            raise SystemExit(f"mannequin: the body of {told['hero']} was changed after its skeleton was written. First: run.sh body {told['hero']}")
        skeleton = Skeleton(stored)
    pose = Pose(skeleton, told).aim(camera.place)
    lines = judge(measure(pose, camera))
    if not quiet:
        for name, who, value, low, high, sound in lines:
            print(f"{'ok ' if sound else 'NO '} {name:24} {who:8} {value:8.2f}   {low} to {high}")
        for s, words in (("L", "her left hand"), ("R", "her right hand")):
            x, y, _ = camera.seen(pose.at(f"finger3-1.{s}"))[0]
            print(f"    {words}, in the picture {round(100 * x)}% from the left edge, {round(100 * y)}% from the top: {told['hands'][s]['job']}")
    return lines


def check(args):
    bad = 0
    for path in args.pose:
        print(path)
        bad += any(not line[-1] for line in checked(files.pose(path)))
    return 1 if bad else 0


def _named(path):
    """A file as the buying tool wants it named: its name, and the sha256 of all its bytes."""
    return {"name": path.name, "sha256": hashlib.sha256(path.read_bytes()).hexdigest()}


def arms(pose, camera):
    """Shoulder, elbow and wrist of the arm at the left and at the right of the picture, in pixels. Nothing when the arms cross
    or a joint lies outside: then nobody could say which arm is meant by 'left'."""
    ways = {s: camera.seen(np.array([pose.at(f"{n}.{s}") for n in ("upperarm01", "lowerarm01", "wrist")]))[:, :2] for s in "LR"}
    low, high = ("R", "L") if ways["R"][0, 0] < ways["L"][0, 0] else ("L", "R")
    if (ways[low][:, 0] >= ways[high][:, 0]).any() or any(w.min() < 0 or w.max() >= 1 for w in ways.values()):
        return None
    return {side: [[round(float(x * camera.size[0]), 1), round(float(y * camera.size[1]), 1)] for x, y in ways[s]] for side, s in (("left", low), ("right", high))}


def draw(args):
    from PIL import Image

    from .body import EYES  # noqa: F401  (NumPy only up to here; Blender runs in its own process)
    from .picture import Studio, draw as render
    told = files.pose(args.pose[0])
    lines = checked(told, (args.size, args.size), quiet=True)
    if args.anyway or all(line[-1] for line in lines):  # what is measured in the end is the very body that is drawn
        studio = Studio(files.hero(told["hero"]), files.assets(), told.get("face"))
        lines = checked(told, (args.size, args.size), quiet=True, skeleton=studio.skeleton)
    if args.anyway or all(line[-1] for line in lines):
        pose, camera = studio.pose(told, (args.size, args.size))
        parts = studio.parts(pose)
        lines += covered(pose, camera, parts)
    bad = sorted({name for name, *_, sound in lines if not sound})
    if bad and not args.anyway:
        print(f"mannequin: refused, no picture made: {', '.join(bad)}. See: run.sh check {args.pose[0]}", file=sys.stderr)
        return 1
    out = pathlib.Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    raw = out.with_name(out.stem + ".raw.png")
    render(args.blender, parts, camera, told, raw, args.samples)
    with Image.open(raw) as picture:
        picture.load()
    raw.unlink()
    ground = Image.new("RGBA", picture.size, (164, 168, 174, 255))
    ground.alpha_composite(picture)
    ground.convert("RGB").save(out)
    shape = Image.new("RGB", picture.size, "white")
    shape.paste("black", mask=picture.getchannel("A"))
    shape.resize((120, 120), Image.Resampling.LANCZOS).save(out.with_name(out.stem + "_shape.png"))
    copy = out.with_name(out.stem + ".pose.json")  # the pose lies beside its picture, byte for byte
    copy.write_bytes(pathlib.Path(args.pose[0]).read_bytes())
    named = {"hero": told["hero"], "step": told["step"], "picture": _named(out), "pose": _named(copy)}
    sides = arms(pose, camera)
    if sides:
        named["arms"] = sides
    out.with_suffix(".json").write_text(json.dumps(
        {**named, "sound": not bad,
         "checks": [{"check": n, "who": w, "value": round(v, 3), "from": lo, "to": hi, "sound": bool(ok)} for n, w, v, lo, hi, ok in lines]},
        indent=1) + "\n")
    print(out)
    return 0


def body(args):
    from .body import Mesh
    hero = files.hero(args.hero)
    facts = {"from": files.body_mark(hero), **Mesh(files.assets(), hero).skeleton()}
    path = files.HERE / "heroes" / f"{args.hero}.skeleton.json"
    path.write_text(json.dumps(facts, separators=(",", ":")).replace('},"', '},\n"') + "\n")
    print(path)
    return 0


def main():
    parser = argparse.ArgumentParser(prog="mannequin", description=__doc__)
    orders = parser.add_subparsers(dest="order", required=True)
    one = orders.add_parser("check", help="measure poses, no picture")
    one.add_argument("pose", nargs="+")
    one = orders.add_parser("draw", help="check, then make the grey picture and its black shape")
    one.add_argument("pose", nargs=1)
    one.add_argument("--out", required=True)
    one.add_argument("--size", type=int, default=2048)
    one.add_argument("--samples", type=int, default=128)
    one.add_argument("--anyway", action="store_true", help="also draw a pose that a check refuses, to see what is wrong")
    one.add_argument("--blender", required=True, help=argparse.SUPPRESS)
    one = orders.add_parser("body", help="after a change to a hero: write its skeleton again")
    one.add_argument("hero")
    orders.add_parser("pin", help="add new body data to assets.json")
    args = parser.parse_args()
    if args.order == "pin":
        files.pin()
        return 0
    return {"check": check, "draw": draw, "body": body}[args.order](args)


if __name__ == "__main__":
    sys.exit(main())
