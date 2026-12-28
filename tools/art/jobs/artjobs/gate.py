"""The gate before every painted picture: what docs/ART_NORTH_STAR.md forbids is refused here, before anything is sent.

There is one way in (kind "paint") and no switch around it. Hero, step and stage are all a job can say; brief, mannequin, words,
model and limits follow from them. What was bought is counted from the ledger by hero and step, so no name, word or spelling of a
job makes a new purse of tries.
"""
import io
import re
from dataclasses import dataclass, field

import numpy as np
from PIL import Image

from . import Refused, brief, guard, mannequin, mend, models, record, reviewed, verdict, yes
from .brief import NORTH

STAGES = tuple(NORTH["stages"])


@dataclass
class Way:
    """What the gate found, for one job that may go on."""
    prompt: str
    pictures: list  # (path, sha256), in the order they are sent
    shows: str
    step_usd: float  # what the person's yes and the limit of one picture leave in all
    facts: dict  # into the ledger, with the reservation
    paper: dict = field(default_factory=dict)  # into asset.json
    engine: str = "still"  # what models.py calls it: a still, or a repair with a mask
    shape: str = "auto"


look = verdict.look


def key(text): return "".join(guard.words(text))


def looks(img):
    """As it is, and mirrored."""
    return look(img), look(img.transpose(Image.Transpose.FLIP_LEFT_RIGHT))


def _alike(ours, others): return any((one != o).sum() <= NORTH["look_alike"] for one in ours for o in others)


def _signs(text): return np.unpackbits(np.frombuffer(bytes.fromhex(text), np.uint8)).astype(bool).reshape(16, 16)


def refused_ones(studio, unit):
    """Every picture that was ever refused, and those of this unit whose verdict or review says no today."""
    root, found = studio.root, verdict.refused(studio.root)
    known = {one["picture"] for one in found}
    for paper, about in studio.made(unit).items():
        file = about.get("file") or {}
        lies = paper.parent / file.get("name", "-")
        if file.get("sha256") in known or not lies.is_file() or lies.suffix in (".mp4", ".json"): continue  # A clip is no picture anybody could send along.
        no = (about.get("review") or {}).get("verdict") == "rejected" or verdict.not_ordered(paper, about)
        if not no and (paper.parent / "verdict.json").is_file(): no = verdict.decide(root, paper)["nos"]
        if no:
            guard.fetched(lies)
            with Image.open(lies) as img: signs = np.packbits(verdict.look(img)).tobytes().hex()
            found.append({"picture": file["sha256"], "look": signs, "name": paper.parent.relative_to(studio.home).as_posix(), "nos": no if isinstance(no, list) else ["review or file"],
                          "made_from": [r["sha256"] for r in about.get("references") or []] + ([about["mannequin"]["sha256"]] if about.get("mannequin") else [])})
    return found


def not_refused(root, path, sha, where, refused=(), bought_here=False):
    """Never one of the pictures the person, a judge or a review refused: not by name, not as the same bytes, not saved anew, mirrored, smaller or grey.

    By its look only a picture nobody saw us buy is told: what the seller gave us for this ledger is a new picture with a verdict of its own.
    And a refused picture that was itself made from this one says nothing against it."""
    for bad in NORTH["never"]:
        if sha == bad["sha256"] or bad["name"] in path.split("/"): raise Refused(f"{where}: {path} is {bad['name']}, which was refused ({bad['why']}). A fault in a reference is handed on, whatever the file is called")
    with Image.open(root / path) as img: signs = looks(img)
    for bad in NORTH["never"]:
        if _alike(signs, [_signs(bad["look"])]): raise Refused(f"{where}: {path} is {bad['name']} once more, only saved in another way. It was refused ({bad['why']})")
    for bad in refused:
        if sha == bad["picture"]: raise Refused(f"{where}: {path} was refused and has not passed: refused for {', '.join(bad['nos'])}, as {bad['name']}. A fault is handed on, whatever the file is called")
        if not bought_here and bad["look"] and sha not in bad["made_from"] and _alike(signs, [_signs(bad["look"])]): raise Refused(f"{where}: {path} is {bad['name']} once more, only saved in another way. That one was refused for {', '.join(bad['nos'])}")
    return signs


def _copied_from(root, about, seen=()):
    """The pictures a file was cut out or copied from by hand. A picture that was painted anew stands on its own verdict."""
    if about.get("reservation"): return
    for ref in about.get("references") or []:
        if ref["path"] in seen: continue
        yield ref["path"], ref["sha256"]
        yield from _copied_from(root, record.read((root / ref["path"]).parent / "asset.json"), (*seen, ref["path"]))


def step_of(path, about):
    if about.get("kind") == "paint": return about["step"]
    name = next((n for n in path.split("/")[4:5]), "")
    return next((step for start, step in NORTH["finished"].items() if name.startswith(start)), None)


def bought(studio, unit, step):
    """{number: line} of everything that was sent for this hero and step, by the ledger and by the records. A lost one of the two frees nothing."""
    found = {}
    for number, line in studio.lines(unit).items():
        if line.get("kind") == "paint": found[number] = {**line, "paper": studio.home / unit / line["jobDir"] / "asset.json"}
    for paper, about in studio.records(unit, "paint").items():
        number = about.get("reservation") or str(paper)
        if number not in found: found[number] = {**{k: about.get(k) for k in ("step", "stage", "idea", "code")}, "status": about.get("ledger_status"), "sha256": (about.get("file") or {}).get("sha256"), "paper": paper}
    return {n: line for n, line in found.items() if key(line.get("step")) == key(step)}


def _counts(line): return line["status"] in ("done", "reserved", "unknown") or line["status"] == "failed" and line.get("code") not in models.NOT_A_TRY


def check(studio, job):
    """The Way, or Refused with the way out."""
    root, unit, step, stage = studio.root, job["unit"], job["step"], job["stage"]
    shows = brief.shows(unit)
    if shows == "figure" and step not in NORTH["steps"]: raise Refused(f"step: a figure has {', '.join(NORTH['steps'])}")
    if shows == "thing" and step in NORTH["steps"]: raise Refused(f"step: {step} is a picture of a hero, {unit} holds things")
    if shows == "thing": guard.check_text(step, "step")  # Those of a figure are our own list.
    may = NORTH["stages"][stage][shows]
    if job["model"] not in may or job["resolution"] not in may[job["model"]]: raise Refused(f"model: a {stage} is painted by {' or '.join(f'{m} at ' + '/'.join(sizes) for m, sizes in may.items())} (north star, step 4)")
    limits = NORTH["limits"]
    words = brief.read(root, unit, step)
    body = mannequin.read(root, unit, step) if shows == "figure" else None
    idea = brief.idea(words, body and body["sha256"])
    files = [brief.place(unit, step), *([brief.card(unit)] if (root / brief.card(unit)).is_file() else []), *(body["files"] if body else [])]
    if studio.pretend: said = {p.name: p.read_bytes() for p in sorted((root / reviewed.YES).glob("*"))}
    else: said = reviewed.yes_files(root, studio.main())
    usd, seen_by_the_person = yes.to(said, unit, step, shows, limits["usd"])
    if body and body["sha256"] not in seen_by_the_person: raise Refused(f"mannequin of {unit} {step}: the person has not seen this one. Their yes was for another (north star, step 3)")
    if body: not_refused(root, body["picture"], body["sha256"], "mannequin"); _nobody_elses(studio, unit, step, body["sha256"])

    before = bought(studio, unit, step)
    judged = _judged(studio, unit, step, before, files)
    refused = refused_ones(studio, unit)
    if body: not_refused(root, body["picture"], body["sha256"], "mannequin", refused)
    _enough(before, stage, idea, limits, f"{unit} {step}")
    if stage != "repair": _twice(judged, idea, f"{unit} {step}")
    if stage == "repair": pictures, extra, prompt = _repair(studio, job, before, judged, words, files)
    else:
        if job.get("part") or job.get("picture"): raise Refused("part and picture are for a repair")
        heroes, draft = _references(studio, job, before, shows, words, files, refused)
        if stage == "final" and not any(l["idea"] == idea and l["stage"] == "draft" and n in judged and judged[n]["state"] != "refused" for n, l in before.items()):
            raise Refused(f"{unit} {step}: no draft of this brief and mannequin has stood up to the judges yet. First a draft for cents, judged, then the final (north star, step 4)")
        prompt = brief.prompt(words, shows, len(heroes), bool(draft))
        pictures, extra = [*([(body["picture"], body["sha256"])] if body else []), *heroes, *draft], {}
    if not studio.pretend:
        reviewed.committed(root, sorted(set(files)))
        for path in {p for p in files if p.endswith("/verdict.json")}: verdict.steadfast(root, (root / path).parent / "asset.json", reviewed.first(root, path))
    guard.check_text(prompt, "the words that are sent")
    guard.check_sameness(prompt, "the words that are sent")
    facts = {"step": step, "stage": stage, "idea": idea, "shows": shows, **({"mannequin": body["sha256"]} if body else {})}
    return Way(prompt, pictures, shows, usd, facts, {**facts, "brief": words, "mannequin": body and {"path": body["picture"], "sha256": body["sha256"], "arms": body["arms"]}, **extra},
               "repair" if stage == "repair" else "still", _shape(job, "1:1" if stage == "repair" else words["shape"] if shows == "thing" else root / body["picture"]))


def _shape(job, wanted):
    """The size is named, never left to the seller: wide to high as the mannequin, or as the brief of a thing says."""
    shapes = models.of(job["model"], "still").get("shapes")
    if not isinstance(wanted, str):
        with Image.open(wanted) as img: of = img.width / img.height
        ratio = lambda s: int(s.split(":")[0]) / int(s.split(":")[1])
        wanted = min(shapes or ["1:1"], key=lambda s: abs(ratio(s) / of - 1))
        if abs(ratio(wanted) / of - 1) > .02: raise Refused(f"mannequin: {img.width} x {img.height} is no shape {job['model']} makes: {', '.join(shapes or ['1:1'])}")
    if wanted not in (shapes or ["1:1"]): raise Refused(f"{job['model']} makes these shapes: {', '.join(shapes or ['1:1'])}")
    return wanted if shapes else "auto"  # Without a list the size itself is square.


def may_mend(studio, about, now):
    """What decide() would allow, as long as the one repair of this picture is not used up."""
    if not now["mend"]: return []
    used = sum(_counts(line) and line.get("stage") == "repair" for line in bought(studio, about["unit"], about["step"]).values())
    return now["mend"] if used < NORTH["limits"]["repair"] else []


def _nobody_elses(studio, unit, step, sha):
    """One body, one hero, one step. The same picture under another name would open a second set of tries."""
    for other in studio.units():
        for line in studio.lines(other).values():
            if line.get("mannequin") == sha and (other, key(line.get("step"))) != (unit, key(step)): raise Refused(f"mannequin of {unit} {step}: the same picture was used for {other} {line.get('step')}. Each picture has a body of its own")


def _judged(studio, unit, step, before, files):
    """One, judge, then the next. {number: what decide() says} of every picture that came."""
    judged, faults = {}, {}
    for number, line in before.items():
        if line["status"] == "reserved" and number not in studio.ledger(unit).entries(): raise Refused(f"{unit}/{line['jobDir']} was sent, and the ledger of this folder does not know it: another folder sent it, or the machine stopped just then. First: run.sh restore {unit}. Then: run.sh resume <job file>")
        if line["status"] == "reserved": raise Refused(f"{unit}/{line['jobDir']} was sent and has not come back yet. First: run.sh resume <job file>, it costs nothing. If the seller has lost it: run.sh close <job file>")
        if line["status"] != "done": continue
        paper = line["paper"]
        if not paper.is_file(): raise Refused(f"{unit} {step}: {paper.parent.relative_to(studio.home).as_posix()} was bought and is not in this folder, so nobody knows how it was judged. Bring it here first: run.sh restore {unit}")
        about = _as_bought(record.read(paper), line, paper.parent.relative_to(studio.home).as_posix())
        now = judged[number] = dict(LOST) if line.get("wrongFile") or line.get("sha256") not in (None, (about.get("file") or {}).get("sha256")) else verdict.decide(studio.root, paper)
        files += [p.relative_to(studio.root).as_posix() for p in (paper, *([paper.parent / "verdict.json"] if (paper.parent / "verdict.json").is_file() else []), paper.parent / record.read(paper)["file"]["name"])]
        if {"figure", "no_people"} & set(now["nos"]): raise Refused(f"{unit} {step}: a figure was seen in a picture of a thing. This step is closed. A figure needs its hero, a mannequin and the brief of a figure")
        if now["state"] == "passed" and line["stage"] != "draft": raise Refused(f"{unit} {step} has its picture already: the person said yes to {paper.parent.relative_to(studio.home).as_posix()}")
        for no in set(now["nos"]) - {"file", "review"}: faults.setdefault((line["idea"], no), []).append(number)
    judged["faults"] = faults
    return judged


# What came and is no longer the file that came, or never was what was ordered. It counts, it is no fault of the brief, and it never passes.
LOST = {"state": "refused", "rules": {}, "person": {}, "open": [], "nos": ["file"], "mend": [], "asked": {}}


def _as_bought(about, line, name):
    """The record tells the same story as the ledger. The brief is in the fingerprint of the idea."""
    body = (about.get("mannequin") or {}).get("sha256")
    if any(about.get(k) != line.get(k) for k in ("kind", "step", "stage", "idea") if k in line) or about.get("kind") != "paint" or line.get("mannequin") != body and "reservedUsd" in line or brief.idea(about["brief"], body) != about["idea"]:
        raise Refused(f"{name}: its record says something else than the ledger. Bring the record back from the git history")
    return about


def _enough(before, stage, idea, limits, what):
    used = [line for line in before.values() if _counts(line)]
    here, ideas = sum(line.get("stage") == stage for line in used), {line.get("idea") for line in used}
    if here >= limits[stage]: raise Refused(f"{what}: {here} of {limits[stage]} {stage}{'s' if limits[stage] > 1 else ''} are used up, whatever the job is called. Stop and ask the person (north star)")
    if idea not in ideas and len(ideas) >= limits["ideas"]: raise Refused(f"{what}: {len(ideas)} of {limits['ideas']} ideas are used up. Another brief or another mannequin is another idea. Stop and ask the person (north star)")


def _twice(judged, idea, what):
    for (of, no), numbers in judged["faults"].items():
        if of == idea and len(numbers) >= NORTH["same_fault_most"]: raise Refused(f"{what}: the same fault came {len(numbers)} times with this brief: {no}. Back to the brief or the mannequin (north star, step 4)")


def _references(studio, job, before, shows, words, files, refused):
    """([pictures of the hero], [the draft]). Each has passed, belongs to this hero and is no finished picture of this very step."""
    root, unit, step = studio.root, job["unit"], job["step"]
    finals = {line.get("sha256") for line in before.values() if line.get("stage") != "draft"} - {None}
    final_signs = [verdict.look(Image.open(line["paper"].parent / record.read(line["paper"])["file"]["name"])) for line in before.values() if line["status"] == "done" and line.get("stage") != "draft"]
    heroes, drafts, seen = [], [], []
    for name in job["references"]:
        name = path = _real(root, name, "reference")
        about = own(studio, name) or guard.check_picture(root, name, "reference")
        sha = about["file"]["sha256"]
        if about.get("kind") == "paint": _as_bought(about, studio.lines(unit).get(about.get("reservation")) or {"kind": "nothing that was bought"}, name)
        if about.get("pretend") and not studio.pretend: raise Refused(f"reference: {name} is a pretend picture, no money is spent on it")
        if about.get("kind") not in ("still", "paint"): raise Refused(f"reference: {name} is recorded as a {about.get('kind')}, not as a painted picture")
        whose = re.search(r"(?:^|_)(u\d\d)", path.split("/")[-3] if about.get("reservation") else path.split("/")[-2])
        if shows == "figure" and (about.get("unit") != unit or whose and whose[1] != unit): raise Refused(f"reference: {name} shows {whose[1] if whose and about.get('unit') == unit else about.get('unit')}, the job is for {unit}")
        if shows == "thing" and any(brief.shows(u) == "figure" for u in _units_behind(root, about)): raise Refused(f"reference: {name} comes from a picture of a figure. A thing is not painted after one")
        paper = (root / name).parent / "asset.json"
        if shows == "figure" and about.get("kind") != "paint" and (paper.parent / "verdict.json").is_file(): verdict.same_card(paper, words, name)
        lines = studio.lines(unit)
        bought_here = lambda a: a.get("kind") == "paint" and (line := lines.get(a.get("reservation"))) and line["status"] == "done" and line.get("sha256") == a["file"]["sha256"]
        signs = not_refused(root, path, sha, "reference")
        copies = list(_copied_from(root, about))
        for source, its_sha in copies: not_refused(root, source, its_sha, f"reference, cut out of another picture ({name})")
        if any((signs[0] == s[0]).all() for s in seen): raise Refused(f"reference: {name} goes along twice")
        seen.append(signs)
        files += [path, *(f"{path.rsplit('/', 1)[0]}/{n}" for n in ("asset.json", "verdict.json"))]
        if about.get("kind") == "paint" and about["stage"] == "draft" and about["step"] == step:
            if job["stage"] != "final": raise Refused(f"reference: {name} is a draft of this picture. It goes along to the final only, never to another draft")
            drafts.append((path, sha))
        else:
            sources = [(path, about), *((p, record.read((root / p).parent / "asset.json")) for p, _ in copies)]
            if sha in finals or _alike(signs, final_signs) or any(step_of(p, a) == step for p, a in sources): raise Refused(f"reference: {name} is a finished picture of {step}. A finished picture is never painted again as a whole (north star, step 6). Start from the mannequin and the hero's other pictures")
            heroes.append((path, sha))
        not_refused(root, path, sha, "reference", refused, bought_here(about))
        for source, its_sha in copies: not_refused(root, source, its_sha, f"reference, cut out of another picture ({name})", refused, bought_here(record.read((root / source).parent / "asset.json")))
        now = verdict.decide(root, paper)
        if now["state"] != "passed": raise Refused(f"reference: {name} has not passed: {'refused for ' + ', '.join(now['nos']) if now['nos'] else 'the person has not answered ' + ', '.join(now['open'])}. No picture with a fault goes along (north star, step 2)")
    low, high = NORTH["pictures_of_the_hero"]
    if shows == "figure" and not low <= len(heroes) <= high: raise Refused(f"references: {low} to {high} pictures of the hero go along, this job names {len(heroes)}")
    if len(heroes) > high or len(drafts) > 1: raise Refused(f"references: at most {high} pictures and one draft go along")
    return heroes, drafts


def _units_behind(root, about):
    yield about.get("unit", "")
    for ref in about.get("references") or []:
        if isinstance(ref, dict) and (root / ref["path"]).parent.joinpath("asset.json").is_file(): yield from _units_behind(root, record.read((root / ref["path"]).parent / "asset.json"))


def _real(root, name, where):
    """Where the file really lies. A link would show one picture and the verdict of another."""
    path = (root / name).resolve()
    if root not in path.parents: raise Refused(f"{where}: {name} is not in this project")
    return path.relative_to(root).as_posix()


def own(studio, name):
    """The record of a picture this tool bought in this very home, or None. A pretend one lies in artifacts/, a real one in art-src/."""
    path = (studio.root / name).resolve()
    if not studio.pretend or studio.home not in path.parents: return None
    about = record.read(path.parent / "asset.json")
    if (about.get("file") or {}).get("name") != path.name or guard.sha256(path) != about["file"]["sha256"]: raise Refused(f"{name} is not the file its record describes")
    return about


def path_of(root, name): return (root / name).parent / "asset.json"


def _repair(studio, job, before, judged, words, files):
    root, name, part = studio.root, job.get("picture"), job.get("part")
    if job["references"]: raise Refused("a repair takes no references: the picture itself is what goes along")
    if not isinstance(name, str) or not isinstance(part, str): raise Refused("a repair names its picture and the one part, such as \"hand_left\"")
    name = _real(root, name, "picture")
    about = own(studio, name) or guard.check_picture(root, name, "picture")
    number = about.get("reservation")
    if about.get("kind") != "paint" or number not in before or before[number].get("sha256") != about["file"]["sha256"]: raise Refused(f"picture: {name} was not bought for {job['unit']} {job['step']}")
    if about["stage"] != "final": raise Refused(f"picture: {name} is a {about['stage']}. Only a final is repaired, and only once")
    now = judged[number]
    if part not in now["mend"] and verdict.only_too_large(path_of(root, name), now["nos"], part):
        with Image.open(root / name) as img: mend.spot_of(img.size, verdict.spot_box(path_of(root, name), part))  # Says how large it may be.
    if part not in now["mend"]: raise Refused(f"picture: {part} of {name} is not to be repaired. {'What may be: ' + ', '.join(now['mend']) if now['mend'] else 'One hand, one eye or one ornament, all else sound. Said no: ' + (', '.join(now['nos']) or 'nothing yet')}. Anything else is thrown away (north star, step 5)")
    path = (root / name).resolve()
    with Image.open(path) as img: spot = mend.spot_of(img.size, verdict.spot_box(path.parent / "asset.json", part))
    return [(path.relative_to(root).as_posix(), about["file"]["sha256"])], {"part": part, "spot": spot}, brief.mend(words, part)


def named(job, fields, model):
    """The last look before the paid step: size, quality and PNG stand in the request by name, and one picture is asked for."""
    size = fields.get(model["size"])
    if size != model["sizes"][job["resolution"]] or not size: raise Refused(f"{job['model']}: the size is not in the request")
    if fields.get("output_format") != "png": raise Refused(f"{job['model']}: PNG is not asked for. Without it comes a JPEG, and a repair would no longer leave the rest alone")
    if "quality" in model.get("priced_at", {}) and fields.get("quality") != model["priced_at"]["quality"]: raise Refused(f"{job['model']}: the quality that is paid for is not in the request")
    if fields.get("num_images", 1) != 1: raise Refused(f"{job['model']}: one picture at a time")


def mended(root, about, data):
    """The answer to a repair, pasted into the untouched original."""
    first = about["references"][0]
    old = (root / first["path"]).read_bytes()
    if guard.sha256(root / first["path"]) != first["sha256"]: raise ValueError("the picture to be repaired is not the one that was sent")
    return mend.paste(old, data, about["spot"])
