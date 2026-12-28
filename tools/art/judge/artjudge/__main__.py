"""The commands. README.md says when to use which."""
import argparse, json, pathlib, sys
from . import exam, parts, pictures, plant, script

MEASURE = "showcase_arts_2"


def boxes(args):
    if args.boxes:
        return json.loads(pathlib.Path(args.boxes).read_text(encoding="utf-8"))
    found = pictures.read("parts.json").get(args.picture)
    if not found:
        raise pictures.Wrong(f"parts.json has no boxes for {args.picture}. Give your own with --boxes (README)")
    return found


def picture(name):
    return pictures.opened(name) if name.lower().endswith((".png", ".jpg", ".webp")) else pictures.load(name)


def do_plant(args):
    faults = [f for f in pictures.read("faults.json") if not args.only or f["id"] in args.only]
    for fault in faults:
        sound = pictures.load(fault["picture"])
        pictures.save(sound, pathlib.Path(args.out) / f"{fault['id']}-sound.png")
        pictures.save(plant.make(fault, sound), pathlib.Path(args.out) / f"{fault['id']}-fault.png")
    print(f"{len(faults)} faults, each beside its sound twin, in {args.out}")


def do_prove(args):
    faults, notes = pictures.read("faults.json"), pictures.HERE / "planted.json"
    if args.write:
        notes.write_text("{\n" + ",\n".join(f' "{f["id"]}": {json.dumps(plant.record(f))}' for f in faults) + "\n}\n", encoding="utf-8")
    wrong = plant.prove(faults, json.loads(notes.read_text(encoding="utf-8")))
    print("\n".join(wrong) or f"all {len(faults)} faults are as written down in planted.json")
    return 1 if wrong else 0


def do_hue(args):
    eyes = boxes(args)["eyes"]
    out = script.look_at(picture(args.picture), eyes["left"]["iris"], eyes["right"]["iris"], args.card)
    print(json.dumps(out))
    return 1 if out["verdict"] == "no" else 0


def do_outside(args):
    spot = pictures.opened(args.mask) if args.mask else args.box
    if spot is None:
        raise pictures.Wrong("say what was the spot: --box or --mask")
    out = script.outside(picture(args.before), picture(args.after), spot)
    print(json.dumps(out))
    return 1 if out["verdict"] == "no" else 0


def do_parts(args):
    made = parts.all_of(picture(args.picture), boxes(args), pictures.load(MEASURE), pictures.read("parts.json")[MEASURE])
    for name, sheet in made.items():
        pictures.save(sheet, pathlib.Path(args.out) / f"{name}.png")
    print(f"{len(made)} sheets in {args.out}: {', '.join(made)}")


def do_exam(args):
    note = exam.build(args.out, args.key, args.seed)
    print(f"{len(note['items'])} questions, {sum(map(len, note['observers'].values()))} sheets for {len(note['observers'])} observers in {args.out}; "
          f"the key is {args.key}. Send each observer words.txt of its folder, and nothing else")


def do_score(args):
    if args.kept:
        result = exam.kept(args.kept)
    elif args.key and args.answers:
        for needed in (pathlib.Path(args.key), pathlib.Path(args.answers)):
            if not needed.exists():
                raise pictures.Wrong(f"there is no {needed}")
        replies = {p.stem: exam.reply(p.read_text(encoding="utf-8"), p.stem) for p in pathlib.Path(args.answers).iterdir() if p.is_file()}
        note = json.loads(pathlib.Path(args.key).read_text(encoding="utf-8"))
        result = exam.score(note, replies, pictures.read("faults.json"), pictures.read("parts.json"), pictures.read("rules.json"))
        if args.keep:
            exam.keep(args.keep, note, replies)
    else:
        raise pictures.Wrong("say which exam: --kept exams/1, or --key and --answers")
    if args.rows:
        for row in result["rows"]:
            print(json.dumps(row))
    print(exam.table(result))


def main():
    top = argparse.ArgumentParser(prog="tools/art/judge/run.sh", description=__doc__)
    sub = top.add_subparsers(required=True)

    def command(name, do, help):
        p = sub.add_parser(name, help=help)
        p.set_defaults(do=do)
        return p
    p = command("plant", do_plant, "writes the planted faults, each beside its sound twin")
    p.add_argument("--out", required=True)
    p.add_argument("--only", nargs="*")
    p = command("prove", do_prove, "plants all faults again and compares with planted.json")
    p.add_argument("--write", action="store_true", help="writes planted.json new, after a fault was changed on purpose")
    p = command("hue", do_hue, "the hue of the two eyes, against each other and the card")
    p.add_argument("picture")
    p.add_argument("--boxes")
    p.add_argument("--card", type=float, help="the hue on the hero's card, in degrees")
    p = command("outside", do_outside, "what a repair changed outside its spot")
    p.add_argument("before")
    p.add_argument("after")
    p.add_argument("--box", nargs=4, type=int, metavar=("X", "Y", "WIDE", "HIGH"))
    p.add_argument("--mask", help="a picture; what is not black is the spot")
    p = command("parts", do_parts, "eyes, hands and legs enlarged beside the measure")
    p.add_argument("picture")
    p.add_argument("--boxes")
    p.add_argument("--out", required=True)
    p = command("exam", do_exam, "builds a shuffled, blind exam")
    p.add_argument("--out", required=True)
    p.add_argument("--key", required=True, help="a file outside of --out")
    p.add_argument("--seed", type=int, required=True)
    p = command("score", do_score, "scores the answers, one file for each observer, by the fixed rules")
    p.add_argument("--key")
    p.add_argument("--answers", help="a folder with observer-01.txt and so on")
    p.add_argument("--keep", help="also lays the whole exam into this folder, as exams/1 is")
    p.add_argument("--kept", help="scores an exam again that lies in the repo, such as exams/1")
    p.add_argument("--rows", action="store_true", help="also every single answer")
    args = top.parse_args()
    try:
        return args.do(args) or 0
    except pictures.Wrong as e:
        print(f"judge: {e}", file=sys.stderr)
        return 2


sys.exit(main())
