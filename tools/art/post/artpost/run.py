"""Steps 6 to 9 for one unit folder. See README.md for what goes in and what comes out."""
import hashlib
import json
import shutil
import tempfile
from pathlib import Path

import numpy as np

from . import checks, pack
from .align import drift, find_feet, jump, measure, plan
from .clip import natural, pick, read_clip, read_image
from .cutout import cut_out, limit_tint, place, refuse_changed_colors, refuse_screen_color, resize, rim_width, screen_of
from .finish import finish, palette_of
from .notes import notes
from .settings import SETTINGS, InputError, timing
from .sheet import contact_sheet
from .unit import read_job


def sha(path):
    h = hashlib.sha256()
    for p in sorted(path.glob("*.png"), key=natural) if path.is_dir() else [path]: h.update(p.read_bytes())
    return h.hexdigest()


class Unit:
    """unit.json, checked, and the approved still at the size it has in the game."""

    def __init__(self, folder):
        self.folder = Path(folder)
        self.job = read_job(self.folder / "unit.json")
        self.timing, self.kind = timing(self.job["kind"]), SETTINGS["kinds"][self.job["kind"]]
        self.figure, self.screen = self.job.get("figure", self.kind["figure"]), self.job.get("screen", "green")
        self.anchors = self.job.get("anchors", {})
        still = read_image(self.file(self.job["master"]))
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

    def cut(self, img, colors): return cut_out(img, self.screen, colors, self.see_through)

    def scale_of(self, big):
        tall = measure(big, max(20, int((big[..., 3] > .5).any(axis=1).sum())))
        return self.figure / max(1.0, tall["bottom"] - tall["top"])

    def file(self, name):
        path = (self.folder / name).resolve()
        if not path.is_relative_to(self.folder.resolve()): raise InputError(f"{name} lies outside the unit's folder")
        if not path.exists(): raise InputError(f"{path} is missing")
        return path

    def action(self, name):
        """The finished frames of one action and its report."""
        job, row = self.job["actions"][name], self.timing[name]
        mode, pivot, size = job.get("feet", row["feet"]), self.kind["pivot"], self.kind["frame"]
        clip = self.file(job["clip"])
        frames = read_clip(clip)
        index, guessed = pick(frames, row, job)
        one = {i: self.cut(frames[i], self.palette) for i in sorted({0, *index})}
        # The clip starts with the approved still, so its very first frame gives the size and the first place of the feet.
        scale = self.scale_of(one[0])
        small = {i: resize(p, scale) for i, p in one.items()}
        marks = {i: measure(p, self.figure) for i, p in small.items()}
        guess = (marks[0]["middle"] - self.marks["middle"], marks[0]["bottom"] - self.marks["bottom"])
        moves = plan([small[0]] + [small[i] for i in index], [marks[i] for i in index], self.feet, guess, self.marks, mode, pivot, self.figure)
        placed = [place(small[i], s, size) for i, s in zip(index, moves["shifts"])]
        done = finish(placed, self.palette, row["loop"] and not row["loop_from"])
        seen = [d.astype(np.float32) / np.float32([1, 1, 1, 255]) for d in done]
        after = [measure(p, self.figure) for p in seen]
        used = [one[i] for i in sorted(set(index))]
        rims = [rim_width(p[..., 3]) * scale * 260 / self.figure for p in used]
        spreads = [screen_of(frames[i], self.screen)[1] for i in sorted(set(index))]
        found = [checks.feet(drift(seen, after, self.feet, moves, mode, pivot, self.figure)),
                 checks.height(after, self.marks, row["height"], pivot),
                 checks.shape(placed[0], self.master),
                 *checks.colors(placed, self.master, self.palette),
                 checks.limbs(placed, self.master, row["limbs"], self.figure),
                 checks.objects(placed),
                 *checks.camera(max(moves["pan"], jump(placed, self.figure) if mode in ("both", "planted") else 0), checks.zoom(placed, self.figure), mode, self.figure),
                 *checks.edges(done, rims, spreads, self.screen),
                 checks.cropped(used, placed)]
        if row["loop"]: found.append(checks.loop(placed, row["loop_from"]))
        said, worst = notes(self.still, done[0], [y for _, y in moves["shifts"]] if mode != "fall" else [0, 0])
        report = dict(ok=all(c["ok"] for c in found), notes=said, worst_place=worst, clip=job["clip"], clip_sha256=sha(clip), source_frames=index, guessed=guessed, checks=found)
        return done, report


def run(folder, out, only=None, partial=False):
    """Writes report.json and contact_sheet.png always. Atlases and animation.json only when every check passed, and never
    for a quick look at single actions (only): that would replace the full pack by a part of it."""
    unit, out = Unit(folder), Path(out)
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
    report = dict(unit=unit.job["unit"], ok=ok, packed=ok and not only, missing=missing, master_sha256=sha(unit.file(unit.job["master"])),
                  settings_sha256=sha(Path(__file__).resolve().parent.parent / "settings.json"), actions=reports)
    out.mkdir(parents=True, exist_ok=True)
    # Beside the target, so that the move at the end stays on one disk and is one step for each file.
    new = Path(tempfile.mkdtemp(prefix=f".{out.name}-new-", dir=out.resolve().parent))
    try:
        contact_sheet(new / "contact_sheet.png", unit.job["unit"], unit.still, actions, unit.timing, reports, unit.kind["figure"])
        (new / "report.json").write_text(json.dumps(report, indent=1) + "\n", encoding="utf-8")
        if report["packed"]:
            effects = {n: unit.job["actions"][n].get("effects", []) for n in names}
            pack.write(new, unit.job["unit"], unit.kind, unit.timing, actions, effects, unit.anchors)
        pack.swap_in(new, out, report["packed"])
    finally: shutil.rmtree(new, ignore_errors=True)
    return report
