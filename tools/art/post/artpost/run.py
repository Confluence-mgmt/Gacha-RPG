"""Steps 6 to 9 for one unit folder. See README.md for what goes in and what comes out."""
import hashlib
import json
from pathlib import Path

import numpy as np

from . import checks, pack
from .align import measure, plan
from .clip import pick, read_clip, read_image
from .cutout import cut_out, matte, place, resize, rim_width, screen_of, wears_green
from .finish import finish, palette_of
from .settings import SETTINGS, InputError, timing
from .sheet import contact_sheet

FEET = ("planted", "stride", "leap", "fall")


def sha(path):
    h = hashlib.sha256()
    for p in sorted(path.glob("*.png")) if path.is_dir() else [path]: h.update(p.read_bytes())
    return h.hexdigest()


class Unit:
    """unit.json, checked, and the approved still at the size it has in the game."""

    def __init__(self, folder):
        self.folder = Path(folder)
        try: self.job = json.loads((self.folder / "unit.json").read_text(encoding="utf-8"))
        except FileNotFoundError: raise InputError(f"{self.folder / 'unit.json'} is missing")
        except ValueError as e: raise InputError(f"{self.folder / 'unit.json'}: {e}")
        for key in ("unit", "kind", "master", "actions"):
            if not self.job.get(key): raise InputError(f"unit.json: '{key}' is missing")
        self.timing = timing(self.job["kind"])
        self.kind = SETTINGS["kinds"][self.job["kind"]]
        self.figure = self.job.get("figure", self.kind["figure"])
        self.anchors = self.job.get("anchors", {})
        for name, job in self.job["actions"].items(): self._look_at(name, job)
        still = read_image(self.file(self.job["master"]))
        self.keeps_green = wears_green(still)
        big = cut_out(still, self.keeps_green)
        tall = measure(big, big[..., 3].any(axis=1).sum())
        small = resize(big, self.figure / (tall["bottom"] - tall["top"]))
        at, pivot = measure(small, self.figure), self.kind["pivot"]
        self.master = place(small, (pivot[0] - at["middle"], pivot[1] - at["bottom"]), self.kind["frame"])
        self.marks = measure(self.master, self.figure)
        self.palette = palette_of(self.master)

    def file(self, name):
        path = (self.folder / name).resolve()
        if not path.is_relative_to(self.folder.resolve()): raise InputError(f"{name} lies outside the unit's folder")
        if not path.exists(): raise InputError(f"{path} is missing")
        return path

    def _look_at(self, name, job):
        if name not in self.timing: raise InputError(f"a {self.job['kind']} has no action '{name}'. It has: {', '.join(self.timing)}")
        if not job.get("clip"): raise InputError(f"{name}: 'clip' is missing")
        if job.get("feet", "planted") not in FEET: raise InputError(f"{name}: feet is one of {', '.join(FEET)}")
        for e in job.get("effects", []):
            if set(e) != {"frame", "id", "at"}: raise InputError(f"{name}: an effect has frame, id and at, nothing else")
            if not 0 <= e["frame"] < self.timing[name]["frames"]: raise InputError(f"{name}: effect {e['id']} is after the last frame")
            if e["at"] != "pivot" and e["at"] not in self.anchors: raise InputError(f"{name}: effect {e['id']} is at '{e['at']}', which is not in anchors")

    def action(self, name):
        """The finished frames of one action and its report."""
        job, row = self.job["actions"][name], self.timing[name]
        mode, pivot, size = job.get("feet", row["feet"]), self.kind["pivot"], self.kind["frame"]
        clip = self.file(job["clip"])
        frames = read_clip(clip)
        index, guessed = pick(frames, row, job)
        # The clip starts with the approved still, so its very first frame gives the size.
        first = cut_out(frames[0], self.keeps_green)
        tall = measure(first, first[..., 3].any(axis=1).sum())
        scale = self.figure / (tall["bottom"] - tall["top"])
        one = {i: cut_out(frames[i], self.keeps_green) for i in sorted(set(index))}
        spreads = [screen_of(frames[i])[1] for i in one]
        # The rim as it would be on a figure of 260 px, so that a boss is judged like the others.
        # Green clothes are half clear in the raw matte, so there the filled one is measured.
        rims = [scale * 260 / self.figure * rim_width(p[..., 3] if self.keeps_green else matte(frames[i])[2]) for i, p in one.items()]
        small = {i: resize(p, scale) for i, p in one.items()}
        moves = plan([measure(small[i], self.figure) for i in index], self.marks, mode, pivot)
        placed = [place(small[i], s, size) for i, s in zip(index, moves["shifts"])]
        done = finish(placed, self.palette, row["loop"] and not row["loop_from"])
        after = [measure(d.astype(np.float32) / [1, 1, 1, 255], self.figure) for d in done]
        found = [checks.feet(after, moves, mode, pivot),
                 checks.height(after, self.marks, row["height"], pivot),
                 checks.shape(placed[0], self.master),
                 *checks.colors(placed, self.master, self.palette),
                 checks.limbs(placed, self.master, row["limbs"], self.figure),
                 checks.objects(placed),
                 *checks.camera(moves["pan"], checks.zoom(placed), mode, self.figure),
                 *checks.edges(done, rims, spreads, self.palette, self.keeps_green),
                 checks.cropped(list(one.values()), placed)]
        if row["loop"]: found.append(checks.loop(placed, row["loop_from"]))
        report = dict(ok=all(c["ok"] for c in found), clip=job["clip"], clip_sha256=sha(clip), source_frames=index, guessed=guessed, checks=found)
        return done, report


def run(folder, out, only=None, partial=False):
    """Writes report.json and contact_sheet.png always, atlases and animation.json only when every check passed."""
    unit, out = Unit(folder), Path(out)
    names = [n for n in unit.timing if n in unit.job["actions"]]
    if only:
        lost = [n for n in only if n not in names]
        if lost: raise InputError(f"unit.json has no clip for {', '.join(lost)}")
        names = [n for n in names if n in only]
    missing = [n for n in unit.timing if n not in names]
    if missing and not partial: raise InputError(f"no clip for {', '.join(missing)}. To pack without them: --partial")
    if not names: raise InputError("unit.json names no clips")
    actions, reports = {}, {}
    for n in names:
        try: actions[n], reports[n] = unit.action(n)
        except InputError as e: raise InputError(f"{n}: {e}")
    ok = all(r["ok"] for r in reports.values())
    out.mkdir(parents=True, exist_ok=True)
    report = dict(unit=unit.job["unit"], ok=ok, missing=missing, master_sha256=sha(unit.file(unit.job["master"])),
                  settings_sha256=sha(Path(__file__).resolve().parent.parent / "settings.json"), actions=reports)
    still = finish([unit.master], unit.palette, False)[0]
    contact_sheet(out / "contact_sheet.png", unit.job["unit"], still, actions, unit.timing, reports, unit.kind["figure"])
    if ok:
        effects = {n: unit.job["actions"][n].get("effects", []) for n in names}
        # An earlier run may have needed more atlases. Only files with our own names go.
        for old in out.glob("atlas_[0-9]*.png"): old.unlink()
        pack.write(out, unit.job["unit"], unit.kind, unit.timing, actions, effects, unit.anchors)
    (out / "report.json").write_text(json.dumps(report, indent=1) + "\n", encoding="utf-8")
    return report
