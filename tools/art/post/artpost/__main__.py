import argparse
import sys
import traceback
from pathlib import Path

from . import grid, motion, papers, parts
from .clip import read_image
from .compare import compare
from .look import NOTHING, Still, family
from .run import run
from .settings import InputError


def points(words):
    """x,y,x,y: two points."""
    v = [float(n) for n in words.split(",")]
    if len(v) != 4: raise ValueError
    return [v[:2], v[2:]]


def way(words):
    name, _, folder = words.partition("=")
    if not name.strip() or not folder: raise ValueError
    return name.strip(), folder


p = argparse.ArgumentParser(prog="run.sh", description="Clips or key poses of one unit: cut out, read back into pixels, look over, pack, compare")
sub = p.add_subparsers(dest="command", required=True)
c = sub.add_parser("run", help="checks and packs a unit folder")
c.add_argument("folder", help="the folder with unit.json")
c.add_argument("--out", required=True, help="where the atlases, animation.json, report.json and contact_sheet.png go")
c.add_argument("--action", action="append", help="only look at this action: report and sheet, no pack. Repeat for more")
c.add_argument("--partial", action="store_true", help="pack although actions are missing")
c = sub.add_parser("grid", help="reads a large picture of pixel art back into its pixels")
c.add_argument("picture", type=Path)
c.add_argument("--out", type=Path, required=True, help="the small picture, a .png in a new folder")
c.add_argument("--still", type=Path, help="the finished pixel still: a pose gets its colors, its ground line and a look over")
c.add_argument("--weapon", type=points, help="x,y,x,y: grip and tip of the weapon in the still")
c.add_argument("--lift", type=int, default=0, help="so many pixels the soles are off the ground, for a leap")
c.add_argument("--part", type=int, help="which picture of a strip, from 1")
c = sub.add_parser("compare", help="several ways beside each other, moving, at phone size")
c.add_argument("--way", type=way, action="append", required=True, help='"A=folder with a pack". Repeat for each way')
c.add_argument("--action", action="append", required=True)
c.add_argument("--out", required=True)
c = sub.add_parser("motion", help="the score sheets of the film as motion.json for the app")
c.add_argument("unit", help="such as u01: a folder in tools/motion/scores")
c.add_argument("--out", type=Path, required=True, help="the folder for motion.json")
c.add_argument("--parts", type=Path, help="also pack every picture it names: the home folder of tools/motion with the prepared parts")
c.add_argument("--drawings", action="store_true", help="with --parts: only the drawings of the hero, without effects, showcases and enemy")
a = p.parse_args()


def do_grid():
    img, still = read_image(a.picture), None
    if a.still:
        still = read_image(a.still)
        if still.shape[2] != 4 or still.shape[0] != still.shape[1] or str(len(still)) not in grid.PIXELS["frames"]: raise InputError(f"{a.still} is not a finished pixel still of {' or '.join(f'{n} x {n}' for n in grid.PIXELS['frames'])}. Read the still first, without --still")
    if a.part is not None:
        count = img.shape[1] // img.shape[0]
        if count * img.shape[0] != img.shape[1] or not 1 <= a.part <= count: raise InputError(f"this is no strip of squares with a part {a.part}")
        img = img[:, (a.part - 1) * img.shape[0]:a.part * img.shape[0]]
    unit = papers.figure_of(a.out)
    figure = grid.read(img, still, a.lift, unit.get("frame"))
    look = figure.about.pop("look")
    known = papers.save(figure.picture, a.picture, a.out, {**figure.about, **({"part": a.part} if a.part else {})})
    found = figure.about
    print(f"{a.out}: cells of {found['cell'][0]} x {found['cell'][1]} px, {found['colors']} colors" + ("" if known else ". No asset.json beside the source, so none was written"))
    said = Still(still, a.weapon).notes(figure.picture, limbs=2, leap=a.lift > 0) if still is not None else family(figure.picture, unit.get("rows"), unit["feet"][1] - unit["crown"][1] if "crown" in unit else None)
    said += look
    if found.get("moved_down"): said.append(f"the feet were {abs(found['moved_down'])} px {'above' if found['moved_down'] > 0 else 'below'} the ground line and were moved onto it. For a leap: --lift")
    if found["foreign"] > grid.PIXELS["color_far_share"]: said.append(f"{found['foreign']:.0%} of the figure had colors that the still does not have. They became the nearest of its own")
    for n in said or [NOTHING]: print(f"look here: {n}")


def do_run():
    report = run(a.folder, a.out, a.action, a.partial)
    for n in report["notes"]: print(f"look here: {n}")
    for name, r in report["actions"].items():
        poses = r.get("shows") == "pose"
        print(f"{name}: {'poses held for ' + ', '.join(map(str, r['holds'])) + ' frames' if poses else 'passed' if r['ok'] else 'FAILED'}" + (f" (guessed: {', '.join(r['guessed'])})" if r["guessed"] else ""))
        for n in r["notes"]: print(f"  look here: {n}")
        for c in r["checks"]:
            if not c["ok"]: print(f"  {c['check']}: {c['say']} (measured {c['value']}, allowed {c['limit']})")
    return 0 if report["ok"] else 1


def do_motion():
    if a.drawings and not a.parts: raise InputError("--drawings needs --parts: the drawings lie there")
    for said in motion.warnings(a.unit): print(f"  look here: {said}", file=sys.stderr)
    if a.parts:
        mb = (parts.write_drawings if a.drawings else parts.write)(a.unit, a.out, a.parts)
        print(f"{a.out}: " + ", ".join(f"{n} {v} MB" for n, v in mb.items()) + " on the phone")
        return
    text = motion.write(a.unit)
    parts.put(a.out, {}, {"motion.json": text})
    print(f"{a.out / 'motion.json'}: {len(text) // 1024} KB")


def do_compare():
    for action in a.action: print(*compare(a.way, action, a.out), sep="\n")


try: sys.exit({"run": do_run, "grid": do_grid, "compare": do_compare, "motion": do_motion}[a.command]() or 0)
except InputError as e: print(f"art: {e}", file=sys.stderr); sys.exit(2)
except Exception:  # Our own mistake. Exit 1 would read as "retake the clip".
    traceback.print_exc()
    print("art: this is a fault in the art tools, not in the clip or the picture", file=sys.stderr); sys.exit(3)
