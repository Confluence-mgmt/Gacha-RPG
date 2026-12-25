"""The folder a fresh judge gets: the pictures under neutral names, the brief, the table of design add-on 12.1. Nothing else."""
import random, re
from pathlib import Path

from . import layout as L
from .check import check_screen
from .measure import open_rgb

PROJECT = Path(__file__).resolve().parents[3]


def score_table(text):
    m = re.search(r"^#+ 12\.1 [^\n]*\n+((?:\|[^\n]*\n)+)", text, re.M)
    if not m: raise L.Bad("docs/DESIGN_ADDON.md has no table under 12.1")
    return "# Score, 0 to 2 for each row\n\n" + m[1]


def judge_folder(screen, out):
    """Returns the key, {new name: old name}. It is for the orchestrator and never goes into the folder."""
    screen, out = Path(screen).resolve(), Path(out).resolve()
    if out == PROJECT or PROJECT in out.parents or out == screen or screen in out.parents: raise L.Bad("the judge's folder must be outside the project")
    if out.exists() and (not out.is_dir() or any(out.iterdir())): raise L.Bad(f"{out} is not empty")
    brief = screen / "brief.md"
    if not brief.is_file() or not brief.read_text(encoding="utf-8").strip(): raise L.Bad("brief.md is missing. Design add-on 12, step 1")
    faults = check_screen(screen)
    if faults: raise L.Bad(f"{len(faults)} faults are open. First: tools/ui/run.sh check {screen}")
    table = score_table((PROJECT / "docs" / "DESIGN_ADDON.md").read_text(encoding="utf-8"))

    pictures = sorted(p for p in screen.glob("*-*/picture.png"))
    if not pictures: raise L.Bad(f"{screen} has no pictures")
    random.SystemRandom().shuffle(pictures)
    frames = sorted((screen / "clip").glob("*.png"))
    plan = {f"{chr(97 + i)}.png": p for i, p in enumerate(pictures)}
    plan |= {f"clip-{i:03}.png": p for i, p in enumerate(frames, 1)}
    out.mkdir(parents=True, exist_ok=True)
    for name, p in plan.items():
        im = open_rgb(p); im.info.clear(); im.save(out / name, compress_level=1)      # drawn new: no notes hidden inside
    (out / "brief.md").write_text(brief.read_text(encoding="utf-8"), encoding="utf-8")
    (out / "table.md").write_text(table, encoding="utf-8")
    return {name: p.relative_to(screen).as_posix() for name, p in plan.items()}
