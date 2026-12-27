"""One pose file becomes one grey picture: body, clothes, camera, light, then Blender in a process of its own."""
import json
import pathlib
import subprocess
import sys
import tempfile

import numpy as np

from . import files
from .body import Mesh
from .camera import Camera
from .dress import Dress
from .pose import Pose, Skeleton
from .turns import skin

HERE = pathlib.Path(__file__).resolve().parent


class Studio:
    """The body of one hero, dressed, ready to be posed."""

    def __init__(self, hero, assets, face=None):
        self.hero = hero
        self.mesh = Mesh(assets, hero, face)
        stored = files.skeleton(hero["id"])  # the balls take a minute to find: kept, as long as they were made from this very body
        self.skeleton = Skeleton(self.mesh.skeleton(stored["balls"] if stored["from"] == files.body_mark(hero) else None))
        self.dress = Dress(self.mesh, hero)

    def parts(self, pose):
        mesh = self.mesh
        turns, moves = [], []
        for name in mesh.names:
            while name not in pose.turn:  # small bones of face and foot go with the bigger one
                name = mesh.bones[name]["parent"]
            turns.append(pose.turn[name])
            moves.append(pose.move[name])
        turns, moves = np.array(turns), np.array(moves)
        return self.dress.parts(pose, lambda points, weights: skin(points, weights, turns, moves))

    def pose(self, told, size):
        pose, camera = Pose(self.skeleton, told), Camera(told["camera"], size)
        return pose.aim(camera.place), camera


def scene(parts, camera, told, samples, threads=4):
    data = {}
    for i, part in enumerate(parts):
        faces = part["faces"]
        data[f"p{i}"] = np.asarray(part["points"], float)
        data[f"c{i}"] = np.concatenate([np.asarray(f, np.int32) for f in faces])
        data[f"s{i}"] = np.array([len(f) for f in faces], np.int32)
    light = told.get("light", {})
    key = np.array(light.get("from", [-.85, .6, 1.2]), float)
    world = lambda v: (camera.right * v[0] + camera.up * v[1] + camera.back * v[2]).tolist()  # noqa: E731
    lamps = [{"from": world(key), "power": light.get("power", 2.6), "soft": .25},
             {"from": world(np.array([-key[0] * 1.1, .5, -1.3])), "power": light.get("rim", 2.0), "soft": .2}]
    data["told"] = json.dumps({
        "parts": [{k: v for k, v in p.items() if k not in ("points", "faces")} for p in parts],
        "camera": camera.scene(), "size": list(camera.size), "samples": samples, "lamps": lamps, "sky": light.get("sky", .36),
        "threads": threads})
    return data


def draw(python, parts, camera, told, target, samples=96):
    """python: the one that has Blender."""
    with tempfile.TemporaryDirectory() as folder:
        file = pathlib.Path(folder) / "scene.npz"
        np.savez(file, **scene(parts, camera, told, samples))
        done = subprocess.run([str(python), "-I", str(HERE / "blender_picture.py"), str(file), str(target)],
                              capture_output=True, text=True)
    if done.returncode or not pathlib.Path(target).exists():
        sys.exit(f"mannequin: Blender made no picture\n{done.stdout[-1500:]}\n{done.stderr[-1500:]}")
