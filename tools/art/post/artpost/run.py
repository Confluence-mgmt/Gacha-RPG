"""Steps 6 to 9 for one unit folder. See README.md for what goes in and what comes out."""
import hashlib
import json
import shutil
import tempfile
from itertools import groupby
from pathlib import Path

import cv2
import numpy as np

from . import checks, pack
from .align import drift, find_feet, jump, measure, plan
from .clip import guessed_words, natural, pick, read_clip, read_image, stiff_end
from .cutout import cut_out, limit_tint, place, refuse_changed_colors, refuse_screen_color, resize, rim_width, screen_of
from .holds import PoseUnit
from .finish import finish, palette_of, to_lab
from .notes import notes
from .review import held_poses, quarter_speed
from .settings import LIMITS, SETTINGS, InputError, timing
from .sheet import contact_sheet
from .unit import read_job


def sha(path):
    h = hashlib.sha256()
    for p in sorted(path.glob("*.png"), key=natural) if path.is_dir() else [path]: h.update(p.read_bytes())
    return h.hexdigest()


def lay_over(under, layer):
    """One picture over the other, both with clear parts."""
    a, b = (p[..., 3:].astype(np.float32) / 255 for p in (layer, under))
    alpha = a + b * (1 - a)
    color = (layer[..., :3] * a + under[..., :3] * b * (1 - a)) / np.maximum(alpha, 1e-6)
    return np.round(np.dstack([np.where(alpha > 0, color, under[..., :3]), alpha * 255])).astype(np.uint8)


class Unit:
    """unit.json, checked, and the approved still at the size it has in the game."""

    def __init__(self, folder, job=None):
        self.folder = Path(folder)
        self.job = job or read_job(self.folder / "unit.json")
        self.timing, self.kind = timing(self.job["kind"]), SETTINGS["kinds"][self.job["kind"]]
        self.figure, self.screen = self.job.get("figure", self.kind["figure"]), self.job.get("screen", "green")
        self.anchors = self.job.get("anchors", {})
        # The one switch for a figure that was made facing right: still and clips are turned as they are read.
        self.turn = (lambda img: cv2.flip(img, 1)) if self.job.get("mirror") else lambda img: img
        still = self.turn(read_image(self.file(self.job["master"])))
        refuse_screen_color(still, self.screen, self.job.get("see_through", False))
        self.see_through = self.job.get("see_through", False)
        first = self.cut(still, None)
        refuse_changed_colors(still, first)
        self.palette = np.round(limit_tint(palette_of(first), self.screen))
        big = self.cut(still, self.palette)
        refuse_changed_colors(still, big)
        small = resize(big, self.scale_of(big))
        at, pivot = measure(small, self.figure), self.kind["pivot"]
        self.master = place(small, (pivot[0] - at["middle"], pivot[1] - at["bottom"]), self.kind["frame"])
        self.marks = measure(self.master, self.figure)
        self.still = finish([self.master], self.palette, False)[0]
        self.feet = find_feet(self.master, self.figure)
        self.palette = palette_of(self.master)
        self.first = {}  # For each action the finished picture that shows the pose of the still.

    def cut(self, img, colors): return cut_out(img, self.screen, colors, self.see_through)

    def scale_of(self, big):
        tall = measure(big, max(20, int((big[..., 3] > .5).any(axis=1).sum())))
        return self.figure / max(1.0, tall["bottom"] - tall["top"])

    def file(self, name):
        path = (self.folder / name).resolve()
        if not path.is_relative_to(self.folder.resolve()): raise InputError(f"{name} lies outside the unit's folder")
        if not path.exists(): raise InputError(f"{path} is missing")
        return path

    def smear(self, name):
        """The arc that was drawn by hand or script for the smear frame, or None: a picture of the canvas with a clear background."""
        if "smear" not in self.job["actions"][name]: return None
        layer, size = read_image(self.file(self.job["actions"][name]["smear"])), self.kind["frame"]
        if layer.shape != (size, size, 4) or not (layer[..., 3] == 0).any(): raise InputError(f"smear must be a picture of {size} x {size} with a clear background")
        shown = layer[..., 3] > 25
        if not shown.any(): raise InputError("smear is empty")
        want = np.float32([int(self.job["color"][i:i + 2], 16) for i in (5, 3, 1)])
        far = np.linalg.norm(to_lab(layer[shown][:, :3]) - to_lab(want), axis=1) > LIMITS["smear_far"]
        if far.mean() > LIMITS["smear_far_share"]: raise InputError(f"smear is not drawn in the unit's colour {self.job['color']}")
        return layer

    def action(self, name):
        """The finished frames of one action and its report."""
        job, row = self.job["actions"][name], self.timing[name]
        mode, pivot, size = job.get("feet", row["feet"]), self.kind["pivot"], self.kind["frame"]
        clip = self.file(job["clip"])
        arc = self.smear(name)
        frames = dict(enumerate(map(self.turn, read_clip(clip)), 1))
        index, guessed = pick(list(frames.values()), row, job)
        start = job.get("start", 1)
        # A short wind-up of a boss may begin in the wound pose. Then the first pose is still looked at, but not shown.
        lead = int(index[0] != start)
        shown = [start] * lead + index
        times = [i for i, _ in groupby(shown)]  # Each picture is made once, so that a held pose is the very same picture.
        again = lambda row: [row[times.index(i)] for i in shown]
        one = {i: self.cut(frames[i], self.palette) for i in sorted({1, *times})}
        # The clip starts with the approved still, so its very first frame gives the size and the first place of the feet.
        scale = self.scale_of(one[1])
        small = {i: resize(p, scale) for i, p in one.items()}
        marks = {i: measure(p, self.figure) for i, p in small.items()}
        guess = (marks[1]["middle"] - self.marks["middle"], marks[1]["bottom"] - self.marks["bottom"])
        moves = plan([small[1]] + [small[i] for i in times], [marks[i] for i in times], times, self.feet, guess, self.marks, mode, pivot, self.figure)
        afresh = [times.index(index[row["hits"][0] - k]) for k in (3, 1)] if row["hits"] else []
        placed = [place(small[i], s, size) for i, s in zip(times, moves["shifts"])]
        done = finish(placed, self.palette, row["loop"] and row["loop_from"] == 1, afresh)
        seen = [d.astype(np.float32) / np.float32([1, 1, 1, 255]) for d in done]
        after = [measure(p, self.figure) for p in seen]
        placed, done, seen, after = map(again, (placed, done, seen, after))
        used = [one[i] for i in times]
        rims = [rim_width(p[..., 3]) * scale * 260 / self.figure for p in used]
        spreads = [screen_of(frames[i], self.screen)[1] for i in times]
        found = [checks.feet(drift(seen, after, self.feet, moves, mode, pivot, self.figure)),
                 checks.height(after, self.marks, row["height"], pivot),
                 checks.shape(placed[0], self.master),
                 checks.turned(placed[0], self.master),
                 *checks.colors(placed, self.master, self.palette),
                 checks.limbs(placed, self.master, row["limbs"], self.figure),
                 checks.objects(placed),
                 *checks.camera(max(moves["pan"], jump(placed, self.figure) if mode in ("both", "planted") else 0), checks.zoom(placed, self.figure), mode, self.figure),
                 *checks.edges(done, rims, spreads, self.screen),
                 checks.cropped(used, placed)]
        if row["loop"]: found.append(checks.loop(placed, row["loop_from"] - 1))
        first, done = done[0], done[lead:]
        self.first[name] = first
        if row["hits"]:
            hit = row["hits"][0]
            side = checks.strikes_left(done[hit - 3], done[hit - 1], self.figure, self.job.get("mirror", False))
            looked = not side["ok"] and self.job.get("mirror") is False
            if looked: side.update(ok=True, say="")  # A person has looked at the still and says that it faces left.
            found += [side, checks.windup(first, done[hit - 3], self.palette, self.figure), *checks.motion(done, row, self.palette, self.figure)]
        said, worst = notes(self.still, first, [y for _, y in moves["shifts"]] if mode != "fall" else [0, 0])
        if row["hits"]:
            told = {c["check"]: c for c in found}
            if guessed and not all(told[k]["ok"] for k in ("faces_left", "windup", "strike", "strike_fastest")): said.append("refused, but" + guessed_words(guessed)[1:])
            if looked: said.append("the strike goes to the right, and unit.json says that a person has seen the figure face left. Does it?")
            if told["strike_fastest"]["ok"] and told["strike_fastest"]["value"] >= SETTINGS["notes"]["calm_share"]:
                said.append(f"close to floating: outside the strike a step moves {told['strike_fastest']['value']:.0%} as much as the strike. Does the hit still feel hard?")
            if stiff_end(index, row): said.append(stiff_end(index, row))
            lean = checks.leans(first, done[hit - 3])
            if lean < SETTINGS["notes"]["lean_px"]: said.append(f"the wind-up does not lean away from the enemy, to the right: the figure moves {lean:.0f} px that way")
            if arc is None: said.append(f"frame {row['smear']} still waits for its smear, a stretched arc of the weapon in {self.job['color']}")
        report = dict(ok=all(c["ok"] for c in found), notes=said, worst_place=worst, clip=job["clip"], clip_sha256=sha(clip), source_frames=index, **({"smear_frame": row["smear"]} if row["hits"] else {}), guessed=guessed, checks=found)
        if arc is not None:
            done[row["smear"] - 1] = lay_over(done[row["smear"] - 1], arc)
        return done, report


def open_unit(folder):
    job = read_job(Path(folder) / "unit.json")
    return PoseUnit(folder, job) if job.get("pixels") else Unit(folder, job)


def run(folder, out, only=None, partial=False):
    """Writes report.json and the pictures for the reviewer always. Atlases and animation.json only when every check passed, and never
    for a quick look at single actions (only): that would replace the full pack by a part of it."""
    unit, out = open_unit(folder), Path(out)
    names = [n for n in unit.timing if n in unit.job["actions"]]
    if only:
        lost = [n for n in only if n not in names]
        if lost: raise InputError(f"unit.json has no clip for {', '.join(lost)}")
        names = [n for n in names if n in only]
    missing = [n for n in unit.timing if n not in names]
    if missing and not (partial or only): raise InputError(f"no clip for {', '.join(missing)}. To pack without them: --partial")
    actions, reports = {}, {}
    for n in names:
        try: actions[n], reports[n] = unit.action(n)
        except InputError as e: raise InputError(f"{n}: {e}")
    ok = all(r["ok"] for r in reports.values())
    unseen = [] if any(unit.timing[n]["hits"] for n in names) else ["no attack here, so no script could tell which way the figure faces. It must look to the left"]
    report = dict(unit=unit.job["unit"], ok=ok, notes=unseen, packed=ok and not only, missing=missing, master_sha256=sha(unit.file(unit.job["master"])),
                  settings_sha256=sha(Path(__file__).resolve().parent.parent / "settings.json"), actions=reports)
    out.mkdir(parents=True, exist_ok=True)
    # Beside the target, so that the move at the end stays on one disk and is one step for each file.
    new = Path(tempfile.mkdtemp(prefix=f".{out.name}-new-", dir=out.resolve().parent))
    try:
        contact_sheet(new / "contact_sheet.png", unit.job["unit"], unit.still, actions, unit.timing, reports, unit.kind["figure"], unit.first, unit.job.get("color"), report["notes"])
        quarter_speed(new / "quarter_speed.webp", actions, unit.timing, unit.kind)
        attacks = {n: actions[n] for n in names if unit.timing[n]["hits"]}
        if attacks: held_poses(new / "held_poses.png", unit.job["unit"], unit.still, attacks, unit.timing, unit.kind["fps"])
        for n, frames in ({} if unit.job.get("pixels") else attacks).items():  # To draw the arc on. It comes back as "smear". Pixels carry no light (R66).
            if not cv2.imwrite(str(new / f"smear_{n}.png"), frames[unit.timing[n]["smear"] - 1]): raise RuntimeError("could not write a smear frame")
        (new / "report.json").write_text(json.dumps(report, indent=1) + "\n", encoding="utf-8")
        if report["packed"]:
            effects = {n: unit.job["actions"][n].get("effects", []) for n in names}
            pack.write(new, unit.job["unit"], unit.kind, unit.timing, actions, effects, unit.anchors, unit.job.get("color"))
        pack.swap_in(new, out, report["packed"])
    finally: shutil.rmtree(new, ignore_errors=True)
    return report
