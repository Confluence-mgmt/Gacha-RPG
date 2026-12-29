"""Art jobs: a job file in, one picture or clip and its asset.json out. The kinds of jobs are in README.md.
Bought is only by docs/ART_NORTH_STAR.md: a job of the kind "paint". Every other kind runs with --pretend.

  check  <job.json>             what a paid run would do and cost. Sends nothing
  run    <job.json> --pretend   the whole way with a pretend provider. Free, needs no key
  run    <job.json> --send      the paid run. Needs FAL_KEY or PIXELLAB_KEY
  resume <job.json>             fetches a clip that was paid but did not come back in time
  close  <job.json> --why ...   ends a request the provider has lost. It stays counted as paid and as a try
  cancel <job.json>             asks the provider to stop. It stays counted as paid until a bill says otherwise
  sheets <asset.json> ...       the enlarged parts and the words for the observers, from the boxes. Measures the eyes
  verdict <asset.json>          what follows from what was seen. With --seen <file>: a trial that writes nothing; with --keep too: writes it down, once
  ask    <asset.json> --into .. ONE page for the person: the picture and each open point, enlarged, with its number
  answer <asset.json> ...       writes down the person's answers: a word for every number of that page
  still  ...                    takes a picture into art-src/ with its papers
  frame  <clip's asset.json>    takes one frame out of a clip, as a guide for a pose
  review <asset.json> ...       approves or rejects, by the founder or a reviewer
  change <asset.json> ...       writes down an edit made by hand
  restore <unit>                brings back what the tool kept in the folder of git: lines, pictures, papers, verdicts
  settle                        asks for the true cost of what was sent
  status                        tries and money for each unit
  demo   <folder>               draws a stand-in still and runs a pretend job there
  fingerprint "<name>"          for gs_names.json
"""
import argparse
import json
import sys
import traceback
from pathlib import Path

from . import JOBS, PROJECT, SETTINGS, Refused, gate, guard, keys, record, stills, verdict
from .brief import NORTH
from .demo import poses
from .job import JobFailed, Studio, load
from .pretend import draw_still
from .provider import ProviderError


def demo(root):
    still = root / "art-src/units/u01/still/battle/battle.png"
    if not still.is_file():
        drawn = root / "artifacts" / "drawn.png"
        draw_still(drawn)
        stills.add(root, "u01", "battle", drawn, "drawn by code", "none", "a stand-in figure on flat green", "none needed, our own drawing", record.now()[:10], 0, pretend=True)
        record.review(still.parent / "asset.json", "approved", "reviewer", "stand-in for a pretend run")
    return Studio(root, pretend=True).run(load(JOBS / "examples" / "u01-basic_1.json"))


def show(out, about):
    cost, paint = about["cost"], about["kind"] == "paint"
    most = NORTH["limits"][about["stage"]] if paint else SETTINGS["limits"]["tries_trial" if "trial" in about else "tries"]
    print(f"done: {out / about['file']['name']}\ntry {about['try']} of {most}, {cost['usd']:.3f} USD ({cost['state']}){', pretend' if about['pretend'] else ''}\nnext: run.sh {'sheets' if paint else 'review'} {out / 'asset.json'}{' --boxes boxes.json --into <folder> (README: Seen, asked, decided)' if paint else ''}")


    for words in [*about.get("look_here", ()), *([f"{about['wrong_file']}. It is paid, it can never pass or go along"] if about.get("wrong_file") else [])]: print(f"look here: {words}")


def told(now, asked, mend):
    """What decide() says, for a person."""
    print(f"{now['state']}{': ' + ', '.join(now['nos']) if now['nos'] else ''}")
    for part, (word, why) in now["rules"].items(): print(f"  {part}: {word} ({why})")
    for part, says in now["person"].items(): print(f"  {part}: the person says {says}")
    for part in now["open"]: print(f"  open: {part}: {asked.get(part, part)}")
    if mend: print(f"may be repaired, once: {', '.join(mend)}")


def told_file(path, needed, more):
    try: seen = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, ValueError): raise Refused(f"{path} cannot be read") from None
    if not isinstance(seen, dict) or not needed <= set(seen) <= needed | more: raise Refused(f"{path} holds {' and '.join(sorted(needed))}, and shows for a picture without a brief. Nothing else: a verdict is not typed in")
    return seen


def main(words):
    p = argparse.ArgumentParser(prog="run.sh", description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--root", type=Path, default=PROJECT, help=argparse.SUPPRESS)
    sub = p.add_subparsers(dest="what", required=True)
    for name in ("check", "run", "resume", "close", "cancel"):
        c = sub.add_parser(name)
        c.add_argument("job")
        if name == "run":
            how = c.add_mutually_exclusive_group(required=True)
            how.add_argument("--pretend", action="store_true")
            how.add_argument("--send", action="store_true")
        else: c.add_argument("--pretend", action="store_true")
        if name == "close": c.add_argument("--why", required=True)
    c = sub.add_parser("verdict")
    c.add_argument("paper", type=Path)
    c.add_argument("--seen", type=Path, help="a file with boxes and seen, and shows for a picture without a brief (README)")
    c.add_argument("--keep", action="store_true", help="write it down. Each picture is judged once")
    c = sub.add_parser("sheets")
    c.add_argument("paper", type=Path)
    c.add_argument("--boxes", type=Path, required=True, help="a file with boxes, and shows for a picture without a brief (README)")
    c.add_argument("--into", type=Path, required=True)
    c = sub.add_parser("ask")
    c.add_argument("paper", type=Path)
    c.add_argument("--into", type=Path, required=True)
    c = sub.add_parser("answer")
    c.add_argument("paper", type=Path)
    c.add_argument("--says", required=True, help='a word for every number of the page: "1 fine 2 fine 3 no"')
    c.add_argument("--words", required=True, help="what the person really said")
    c.add_argument("--on", required=True, help="the day of the answer, 2026-12-31")
    c = sub.add_parser("still")
    for name in ("unit", "name", "file", "tool", "model", "prompt-file", "terms-page", "terms-read-on"): c.add_argument("--" + name, required=True)
    c.add_argument("--usd", type=float, required=True)
    c.add_argument("--reference", action="append", default=[], help="a recorded picture in art-src/ it was made from")
    c.add_argument("--script", help="the .py file below art-src/ that made it. A picture joined from two refused tries goes along only with it (README, Sheets)")
    c = sub.add_parser("frame")
    c.add_argument("paper", type=Path)
    c.add_argument("--number", type=int, required=True, help="counted from 1")
    c.add_argument("--name", required=True)
    c = sub.add_parser("review")
    c.add_argument("paper", type=Path)
    c.add_argument("--verdict", choices=("approved", "rejected"), required=True)
    c.add_argument("--by", choices=("founder", "reviewer"), required=True)
    c.add_argument("--why", required=True)
    c = sub.add_parser("change")
    c.add_argument("paper", type=Path)
    c.add_argument("--what", dest="edit", required=True)
    c.add_argument("--by", choices=record.WHO, required=True)
    for name in ("settle", "status"): sub.add_parser(name).add_argument("--pretend", action="store_true")
    sub.add_parser("restore").add_argument("unit")
    c = sub.add_parser("demo")
    c.add_argument("folder", type=Path)
    c.add_argument("--poses", action="store_true", help="key poses in the three ways of the trial, instead of a clip")
    sub.add_parser("fingerprint").add_argument("name")
    a = p.parse_args(words)
    root = a.root.resolve()
    if a.what == "run" and not a.pretend and root != PROJECT: raise Refused("a paid run counts on only the ledger of the project. Another folder would know nothing of what was spent")
    studio = Studio(root, pretend=getattr(a, "pretend", False))
    if a.what == "check": print(json.dumps(studio.plan(load(a.job)), indent=2, ensure_ascii=False))
    elif a.what == "run": show(*studio.run(load(a.job)))
    elif a.what in ("resume", "close", "cancel"):
        job = load(a.job)
        out, about = studio.close(job, a.why) if a.what == "close" else getattr(studio, a.what)(job)
        if about["file"]: show(out, about)
        else: print(f"closed as {about['outcome']}: {out / 'asset.json'}")
    elif a.what in ("verdict", "sheets", "ask", "answer"):
        paper = a.paper.resolve()
        if a.what == "ask":
            for one in verdict.sheet(root, paper, a.into): print(f"{one['number']}: {one['text']}")
            print(f"show the person this page, and these numbers: {a.into / 'sheet.png'}")
            return
        if a.what == "sheets":
            seen = told_file(a.boxes, {"boxes"}, {"shows", "seen"})
            print(verdict.eyes(root, paper, seen["boxes"], seen.get("shows")))
            for one in verdict.observers(root, paper, seen["boxes"], seen.get("shows"), a.into): print(f"{one['part']}: {one['folder'] / 'words.txt'}, {one['observers']} fresh judge{'s' if one['observers'] > 1 else ''}")
            return
        if a.what == "answer": verdict.answer(root, paper, a.says, a.words, a.on)
        elif a.seen:
            seen = told_file(a.seen, {"boxes", "seen"}, {"shows"})
            print(verdict.trial(root, paper, seen["boxes"], seen["seen"], seen.get("shows")))
            if not a.keep: print("complete, and nothing was written. The same with --keep writes it down, once"); return
            verdict.write(root, paper, seen["boxes"], seen["seen"], seen.get("shows"))
        now = verdict.decide(root, paper)
        about = record.read(paper)
        told(now, now["asked"], gate.may_mend(Studio(root, pretend=(root / "artifacts") in paper.parents), about, now))
    elif a.what == "still":
        print(stills.add(root, a.unit, a.name, Path(a.file), a.tool, a.model, Path(a.prompt_file).read_text(encoding="utf-8").strip(), a.terms_page, a.terms_read_on, a.usd, a.reference, script=a.script))
    elif a.what == "frame": print(stills.frame(root, a.paper.resolve(), a.number, a.name))
    elif a.what == "review": print(record.review(a.paper, a.verdict, a.by, a.why)["review"])
    elif a.what == "change": print(record.change(a.paper, a.edit, a.by)["changes"][-1])
    elif a.what == "restore":
        for file in studio.restore(a.unit): print(f"back: {file}")
    elif a.what == "settle": print(f"requests without a bill yet: {studio.settle()}")
    elif a.what == "status":
        for unit in studio.units():
            clips = studio.records(unit, "clips").values()
            designs = studio.records(unit, "still").values()
            print(f"{unit}: {studio.spent(unit):.2f} of {SETTINGS['limits']['usd_per_unit']:.2f} USD, {len(clips)} clips sent, {sum(map(record.approved, clips))} approved, {len(designs)} stills, {sum(map(record.approved, designs))} approved, {len(studio.records(unit, 'poses'))} poses")
        print(f"all: {sum(map(studio.spent, studio.units())):.2f} of {SETTINGS['limits']['usd_total']:.2f} USD")
        print(f"trial: {sum(studio.spent(u, trial=True) for u in studio.units()):.2f} USD")
        print(f"purse: {sum(map(studio.spent, studio.units())):.2f} of {SETTINGS['limits']['usd_trial']:.2f} USD ({SETTINGS['limits']['usd_trial_ruling']})")
    elif a.what == "demo" and a.poses:
        about = poses(a.folder.resolve())
        print(f"{sum(len(p) for way in about['ways'].values() for p in way.values())} poses in {len(about['ways'])} ways, pretend. The pretend ledger counts {about['pretend_usd']:.2f} USD")
    elif a.what == "demo": show(*demo(a.folder.resolve()))
    elif a.what == "fingerprint": print(guard.fingerprint(a.name))


def outermost(words):
    """The last door: whatever goes wrong, no text leaves with a key in it."""
    out, err = sys.stdout, sys.stderr
    sys.stdout, sys.stderr = keys.Clean(out), keys.Clean(err)
    try:
        main(words)
        return 0
    except (Refused, ProviderError) as e: print(f"refused: {e}", file=sys.stderr); return 1
    except JobFailed as e: print(f"failed: {e}", file=sys.stderr); return 2
    except KeyboardInterrupt: print("stopped. What was sent is in the ledger: run.sh status", file=sys.stderr); return 130
    except Exception: sys.stderr.write(traceback.format_exc()); return 3
    finally: sys.stdout, sys.stderr = out, err


if __name__ == "__main__":
    sys.exit(outermost(sys.argv[1:]))
