#!/usr/bin/env python3
"""The folder for the people who draw, record and speak for the game, made out of the repo as it is now.

  tools/handover/make.sh                     does everything: first the facts, then this, then a zip
  python3 -I tools/handover/make.py <new folder> [--facts <folder>] [--repo <folder>] [--lists-only]

The facts come from the running code: client/Dotnet/Tests/HandOverFacts.cs writes them to client/Build/handover/facts.
"""
import argparse, csv, fnmatch, html, json, re, shutil, statistics, subprocess, sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE)); sys.dont_write_bytecode = True
import files  # ours, beside this one

NOT_HERE = "the picture is not here: git lfs pull"
LOOK = "client/Assets/Art/UiKit/Resources/Looks/Plain"
read = lambda path: json.loads(path.read_text(encoding="utf-8"))
say = lambda w, h: f"{w} x {h}"


def write(path, rows):
    """A table that Excel, Numbers and Google Sheets open as it is: with the mark that says UTF-8."""
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("w", encoding="utf-8-sig", newline="") as to:
        # A cell that begins like this would be worked out as a formula.
        safe = lambda v: "'" + v if str(v)[:1] in ("=", "+", "-", "@") and len(str(v)) > 1 else v
        table = csv.DictWriter(to, list(rows[0]), lineterminator="\n")
        table.writeheader()
        table.writerows({k: safe(v) for k, v in row.items()} for row in rows)


class Repo:
    def __init__(self, root, facts):
        self.root, self.facts = root, read(facts / "facts.json")
        self.facts_folder = facts
        self.look = read(root / LOOK / "look.json")
        self.rules, self.sounds, self.voices = (read(HERE / f"{n}.json") for n in ("pictures", "sounds", "voices"))
        names = read(root / "strings/names/units.en.json")
        self.heroes = {u["id"]: dict(u, name=names.get("unit." + u["id"], u["id"])) for u in read(root / "config/units.json")["units"]}
        # A feature may say itself what its pictures are and how much of them is free: BattleOverlay/pictures.json, Units/pictures.json.
        self.said = {}
        for file in sorted((root / "client/Assets").rglob("pictures.json")):
            for line in read(file).get("pictures", []): self.said.setdefault(line["name"], line)
        self.code = {p: p.read_text(encoding="utf-8") for p in (root / "client/Assets/Game").rglob("*") if p.suffix in (".cs", ".json") and not files.NOT_SEEN.search(p.as_posix()) and p.is_file()}

    def token(self, group, name):
        value = self.look.get(group, {}).get(name, {}).get("$value")
        while isinstance(value, str) and value.startswith("{"):
            group, name = value.strip("{}").split(".", 1)
            value = self.look.get(group, {}).get(name, {}).get("$value")
        return value

    def pixels(self, group, name):
        value = self.token(group, name)
        return None if value is None else int(value["value"] if isinstance(value, dict) else value)

    def features(self, word):
        """The parts of the game whose code or layouts name this."""
        found = {p.relative_to(self.root / "client/Assets/Game").parts[0] for p, text in self.code.items() if word in text}
        return sorted(found - {"Sound", "App"})


# Pictures

def picture_lines(repo):
    every, first = files.pictures(repo.root), set(repo.rules["first"]["pages"])
    names = {Path(p).stem for p in every}
    lines = []
    for path in every:
        name = Path(path).stem
        data = (repo.root / path).read_bytes()
        width, height = (0, 0) if files.is_pointer(data) else files.png(data)[:2]
        in_look = "/Looks/" in path
        use = repo.facts["pictures"].get(name, {}) if in_look else {}
        said = repo.said.get(name, {}) if in_look else {}
        rule = next((r for r in repo.rules["rules"] if fnmatch.fnmatchcase(path, r["fits"]) and r.get("in", "") in path), {"who": "skin" if in_look else "us"})
        pages = use.get("pages", [])
        what = said.get("what") or rule.get("what") or ("a piece that many pages use" if "/Art/UiKit/" in path else "a piece of the pages of " + files.short(path).split("/")[0]) + ": look at it in ours/"
        for hero, data in repo.heroes.items():
            if re.search(rf"(^|[_/]){hero}($|[_/.])", files.short(path)) and data["name"] not in what: what = f"{what.replace(hero, data['name'])}" if hero in what else f"{what} ({data['name']})"
        lines.append({
            "name": name,
            "what it is": what,
            "draw it in round": "never" if rule["who"] == "us" else "1, the three screens" if first & set(pages) else "2" if pages or "where" in rule or said else "ask first",
            "state": next((words for end, words in STATES if re.search(end, name)), "normal"),
            "who makes it": repo.rules["who"][rule["who"]],
            "size in pixels": say(width, height) if width else NOT_HERE,
            "how large on the glass (1080 wide)": drawn(use),
            "safe area": safe(said.get("safe"), use.get("seen"), width, height) if width else NOT_HERE,
            "corners that stretch": corners(repo, name, use) if in_look else "none, it is never stretched",
            "color": color(repo, use),
            "words stand on it": "yes, keep its middle calm (or empty, as ours)" if use.get("words") and use["most"][0] >= 200 and not name.startswith(("icon_", "element_", "edge_")) else "no",
            "pages": str(len(pages)),
            "where it is seen": where(repo, name, path, pages, rule, said),
            "belongs to": ", ".join(sorted(n for n in names if n != name and stem(n) == stem(name))[:12]),
            "give it back as": files.short(path),
            "file": path,
        })
    relatives(lines)
    for line in lines:
        if line["name"] in asked_first(repo): line["draw it in round"] = "0, the test task"
    for more in repo.rules["wanted"]:
        if more["name"] in names: continue
        lines.append({**dict.fromkeys(lines[0], ""), "name": more["name"], "what it is": more["what"], "draw it in round": "3, nothing is there yet", "who makes it": repo.rules["who"]["skin"], "size in pixels": more["size"],
                      "how large on the glass (1080 wide)": more["note"], "safe area": more["safe"], "corners that stretch": "none, it is never stretched", "color": "in full color", "words stand on it": "no", "pages": "0",
                      "where it is seen": more["where"], "give it back as": "new/" + more["name"] + ".png"})
    return lines


# At the end of a name, or before the sign that is painted in: tab_on-home.
STATES = ((r"_down$", "pressed: a finger is on it"), (r"_flat$", "cannot be used now"), (r"_on(-|$)", "chosen, or lit"), (r"_off$", "not lit"))


def asked_first(repo):
    """The parts that the test task names."""
    page = repo.root / "docs/handover/test-task.md"
    rows = [r.split("|")[2] for r in page.read_text(encoding="utf-8").splitlines() if r.startswith("| **")] if page.is_file() else []
    return {n for r in rows for n in re.findall("`([^`]+)`", r)}


def stem(name):
    """main, main_down and main_flat are one thing in three states."""
    return re.sub(r"_(down|flat|on|off)(?=-|$)", "", name)


def family(name):
    """bust_u01 and bust_u02 are the same picture of two heroes, banner_c1_1 and banner_c3_2 of two places."""
    return re.sub(r"(?<![a-z])(fire|water|earth|light|dark|nobody)(?![a-z])|(?<=_)[uc]?\d+", "*", name)


def relatives(lines):
    """A page that is measured shows no button under a finger and not every hero. Such a picture is wanted as much as its relative that is seen."""
    seen = [l for l in lines if l["draw it in round"][0] in "12"]
    for line in lines:
        # All states of one thing are drawn together, whoever said something about one of them.
        if line["draw it in round"] == "2" and any(l["draw it in round"][0] == "1" and stem(l["name"]) == stem(line["name"]) for l in seen): line["draw it in round"] = "1, the three screens"
        if line["draw it in round"] != "ask first": continue
        for same, words in ((stem, "the same thing as"), (family, "one of a family with")):
            near = [l for l in seen if same(l["name"]) == same(line["name"]) and Path(l["file"]).parent == Path(line["file"]).parent]
            if near:
                line["draw it in round"] = near[0]["draw it in round"] if same is stem else "2"
                line["where it is seen"] = f"{words} {near[0]['name']}: " + near[0]["where it is seen"]
                break


def drawn(use):
    if not use: return "not measured"
    least, most = (say(*map(int, use[k])) for k in ("least", "most"))
    return most if least == most else f"{least} to {most}"


def safe(said, seen, width, height):
    """What nobody cuts off or covers. Said by the feature itself, or worked out from every place where the picture stands, on a small phone, a tall one and a tablet."""
    if said: x, y, w, h = said
    elif seen:
        x, y = (-int(-v * size // 1) for v, size in zip(seen[:2], (width, height)))
        w, h = int(seen[2] * width) - x, int(seen[3] * height) - y
    else: return "all of it"
    if (x, y, w, h) == (0, 0, width, height): return "all of it"
    if w <= 0 or h <= 0: return f"{max(1, width // 5)} x {max(1, height // 5)}, from {width * 2 // 5} left and {height * 2 // 5} top (each page cuts another part: only the middle is sure)"
    return f"{w} x {h}, from {x} left and {y} top"


def corners(repo, name, use):
    side, down = repo.pixels("slice", name) or 0, repo.pixels("sliceDown", name)
    down = side if down is None else down
    if not side and use.get("pulled", 0) > .25: return "none: the whole picture is pulled to its place, so nothing round and no grain on it"
    if not side and use.get("pulled", 0) > .03: return f"none: the whole picture is pulled a little, up to {use['pulled']:.0%}"
    if not side: return "none, it is never stretched"
    return f"{side} px left and right" + (f", {down} px top and bottom: they keep their shape" if down else " keep their shape. Never made taller")


def color(repo, use):
    if not use: return "like ours: look at it in ours/"
    hexes = [f"{t} {repo.token('color', t)['hex']}" for t in use["tints"] if repo.token("color", t)]
    white = [t for t in use["tints"] if (repo.token("color", t) or {}).get("hex") == "#FFFFFF"]
    if use["plain"] or white:
        more = [h for h in hexes if not h.endswith("#FFFFFF")]
        return "in full color, as it will be seen" + (". At times the game lays a color over it: " + ", ".join(more[:8]) if more else "")
    gray = "gray, the game colors it: " + ", ".join(hexes[:8]) + (f" and {len(hexes) - 8} more" if len(hexes) > 8 else "")
    return gray if hexes else "in full color, as it will be seen"


def where(repo, name, path, pages, rule, said):
    if pages: return ", ".join(p.split("/")[1] for p in pages[:8]) + (f" and {len(pages) - 8} more: lists/pages.csv" if len(pages) > 8 else "")
    if "where" in rule: return rule["where"]
    if said: return "pages of " + files.short(path).split("/")[0]
    used = repo.features(f'"{name}"')
    return "no page that we measure" + (", but it is named in " + ", ".join(used[:5]) if used else ": ask before you draw it")


def page_lines(repo):
    pages = {}
    for name, use in repo.facts["pictures"].items():
        for page in use["pages"]: pages.setdefault(page, []).append(name)
    return [{"page": p.split("/")[1], "part of the game": p.split("/")[0], "how many pictures": str(len(n)), "pictures": ", ".join(sorted(n))} for p, n in sorted(pages.items())]


# Sounds

def sentences(repo):
    """The sentence above each sound in our code, so that a new one has words from the first day."""
    found = {}
    for kind, path in (("Cue", "client/Assets/Game/App/Logic/Cues.cs"), ("Sound", "client/Assets/Game/Impact/Logic/Sounds.cs")):
        text = (repo.root / path).read_text(encoding="utf-8")
        body = re.search(rf"enum {kind}\s*\{{(.*?)\n    \}}", text, re.S)
        for comment, name in re.findall(r"(?:/// <summary>(.*?)</summary>\s*)?(\b[A-Z]\w*)\s*,", body[1] if body else "", re.S):
            if comment: found[f"{kind}.{name}"] = re.sub(r"\s*///\s*|\s+", " ", comment).strip()
    return found


def sound_lines(repo):
    loud, told, measured = repo.sounds["loudness"], sentences(repo), {}
    singles = [s for s in repo.facts["sounds"] if s["kind"] != "music"]
    for s in singles:
        if s.get("standIn"): measured[s["id"]] = files.loudness(files.Wave((repo.facts_folder / s["standIn"]).read_bytes()))[0]
    middle = statistics.median(measured.values()) if measured else -24
    lines = []
    for s in repo.facts["sounds"]:
        name = re.sub(r"(?<=[a-z])(?=[A-Z0-9])", "_", s["id"].split(".")[1]).lower().replace(" ", "_")
        if s["file"]: name = s["file"].split("/")[1]
        plain = re.sub(r"_", " ", name).capitalize()
        if s["kind"] == "music":
            moment, often, length = repo.sounds["music"].get(s["id"], [plain, "not known yet: ask", "60 to 120 s"])
            lines.append({"name": name, "id": s["id"], "kind": "music", "moment": moment, "length": length, "loudness": f"about {loud['music']} LUFS over all of it, {loud['music_near']} more or less. Highest peak {loud['peak']} dBTP",
                          "how often it is heard": often, "goes round": "yes, without a gap" if s["loops"] else "no", "a file takes its place": "yes", "give it back as": name + ".wav", "our stand-in": "none"})
            continue
        places = repo.features(s["id"])
        moment, often = repo.sounds["sounds"].get(s["id"], [told.get(s["id"], plain), "not counted yet. Said by: " + (", ".join(places) or "nobody yet")])
        level = measured.get(s["id"], middle)
        lines.append({"name": name, "id": s["id"], "kind": "menus and moments" if s["kind"] == "cue" else "the fight and the portal", "moment": moment, "length": f"{s['seconds']:.2f} s, at most {s['seconds'] * loud['longer']:.2f} s",
                      "loudness": f"about {level:.0f} LUFS in its loudest 0.4 s, {loud['near']} more or less. Highest peak {loud['peak']} dBTP", "how often it is heard": often, "goes round": "no",
                      "a file takes its place": "yes" if s["file"] else "not yet: our code makes this sound. Deliver it all the same, we build the place for it", "give it back as": name + ".wav",
                      "our stand-in": "stand-ins/" + Path(s["standIn"]).name if s.get("standIn") else "none"})
    return lines


# Voices

def voice_lines(repo):
    lines = []
    for hero, data in repo.heroes.items():
        known = repo.voices["heroes"].get(hero)
        who = f"{known['who']}. Voice: {known['voice']}. {known['never']}" if known else f"TO BE WRITTEN. {data['element']}, {data['race']}, {data['role'].replace('_', ' ')}"
        for i, (moment, when, longest) in enumerate(repo.voices["moments"]):
            meaning, how = known["lines"][i] if known else ("TO BE WRITTEN: this hero is new", "TO BE WRITTEN")
            lines.append({"number": f"{len(lines) + 1:03}", "file name": f"voice_{hero}_{moment}.wav", "hero id": hero, "hero": data["name"], "name in kana (please check)": known["kana"] if known else "", "who speaks": who, "moment": moment, "when it is heard": when,
                          "what it means (English)": meaning, "how it is said": how, "longest": longest, "line in Japanese (writer)": "", "reading of hard words": "", "take chosen": "", "remarks": ""})
    return lines


# The style page

def style(repo, lines, screens):
    esc = lambda v: html.escape(str(v), quote=True)
    colors = {n: c["$value"] for n, c in repo.look["color"].items() if not n.startswith("$")}
    resolved = {n: repo.token("color", n) for n in colors}
    chip = lambda n: f'<li><b style="background:{resolved[n]["hex"]};opacity:{resolved[n].get("alpha", 1)}"></b><span>{esc(n)}</span><code>{resolved[n]["hex"]}</code></li>'
    groups = [("Ground and plates", ("night", "panel", "raised", "well", "title", "tab", "bar", "scrim", "edge", "outline", "shade", "paper", "bone", "knob", "waiting")),
              ("What a player may do, and what warns", ("main", "onMain", "button", "chosen", "onChosen", "danger", "alarm", "off", "offText", "faded", "ready", "new")),
              ("Words, values, rewards", ("text", "quiet", "gain", "low", "lost", "health", "progress", "skill", "skillText", "star", "gold", "silver", "bronze", "crystal", "energy")),
              ("Elements", tuple(n for n in resolved if n.startswith(("element_", "name_")))), ("Kinds of things a hero wears", ("physical", "magic", "defense", "heal", "support"))]
    named = {n for _, ns in groups for n in ns}
    groups.append(("All others", tuple(n for n in resolved if n not in named)))
    letters = []
    for name in ("title", "section", "main", "tab", "body", "label", "small", "number", "battle"):
        role = repo.look.get("role", {}).get(name)
        if not role: continue
        value, own = role["$value"], role["$extensions"]["game.uikit"]
        family = repo.token(*value["fontFamily"].strip("{}").split(".", 1))
        family = family[0] if isinstance(family, list) else family
        size = repo.pixels(*value["fontSize"].strip("{}").split(".", 1))
        line = repo.pixels("outline", own.get("width", "text")) if own.get("outline") else 0
        edge = f"-webkit-text-stroke:{2 * line}px {resolved[own['outline']]['hex']};paint-order:stroke fill;" if line else ""
        letters.append(f'<tr><td style="font:{value["fontWeight"]} {min(size, 72)}px \'{esc(family)}\';color:{resolved[own["color"]]["hex"]};{edge}">Hold the gate 12,480</td><td>{esc(name)}</td><td>{esc(family)} {value["fontWeight"]}</td><td>{size} px{", shown smaller" if size > 72 else ""}</td><td>{f"{line} px" if line else "none"}</td></tr>')
    have = {l["name"]: l for l in lines if "/Looks/Plain/" in l["file"]}
    shown = lambda names: "".join(f'<figure><img src="ours/{esc(have[n]["give it back as"])}" alt=""><figcaption>{esc(n)}<br>{esc(have[n]["size in pixels"])}</figcaption></figure>' for n in names if n in have and (repo.root / have[n]["file"]).is_file())
    fonts = "".join(f"@font-face{{font-family:'{f}';font-weight:{w};src:url(letters/{file})}}" for f, w, file in (("Grenze", 800, "Grenze-800.ttf"), ("Barlow Semi Condensed", 600, "BarlowSemiCondensed-600.ttf"), ("Barlow Semi Condensed", 700, "BarlowSemiCondensed-700.ttf")))
    person = [l for l in lines if l["who makes it"].startswith("a person") and l["file"]]
    fill = {
        "FONTS": fonts,
        "COLORS": "".join(f"<h3>{esc(t)}</h3><ul class=chips>{''.join(chip(n) for n in ns if n in resolved)}</ul>" for t, ns in groups if any(n in resolved for n in ns)),
        "LETTERS": "".join(letters),
        "FRAMES": shown(("main-main", "button-button", "button-danger", "panel-panel", "popup-raised", "row-panel", "title-title", "pill-title", "card-element_fire", "gauge_metal", "gauge_1", "gauge_2", "gauge_3")),
        "TABS": shown(("tab-home", "tab-units", "tab-equip", "tab-shop", "tab-summon", "tab-book")),
        "SIGNS": shown(("icon_gold", "icon_crystal", "icon_energy", "icon_gift", "icon_shield", "icon_heal", "icon_lock", "icon_target_foe", "element_fire-element_fire", "element_water-element_water", "element_earth-element_earth", "element_light-element_light", "element_dark-element_dark")),
        "SCREENS": esc(f"Drawn by the game itself on {screens['date']}, commit {screens['commit'][:9]}."),
        "FIRST": str(sum(l["draw it in round"][0] in "01" for l in person)), "ALL": str(len(person)), "ASK": str(sum(l["draw it in round"] == "ask first" for l in person)),
        "STEPS": ", ".join(str(repo.pixels("space", n)) for n in repo.look["space"] if not n.startswith("$")), "TAP": str(repo.pixels("size", "tap")), "SMALLEST": str(repo.pixels("size", "smallest")),
    }
    page = (repo.root / "docs/handover/style.html").read_text(encoding="utf-8")
    for key, value in fill.items(): page = page.replace("{{" + key + "}}", value)
    return page


def main():
    ask = argparse.ArgumentParser()
    ask.add_argument("out", type=Path); ask.add_argument("--facts", type=Path); ask.add_argument("--repo", type=Path, default=HERE.parents[1]); ask.add_argument("--lists-only", action="store_true")
    ask.add_argument("--without-large", action="store_true", help="for the check on GitHub, which fetches no large pictures. Never for a folder that is handed over")
    asked = ask.parse_args()
    facts = asked.facts or asked.repo / "client/Build/handover/facts"
    if not (facts / "facts.json").is_file(): sys.exit(f"handover: there are no facts in {facts}. Run tools/handover/make.sh, it makes them first")
    if asked.out.exists() and any(asked.out.iterdir()): sys.exit(f"handover: {asked.out} is not empty. Name a new folder: nothing is ever written over")
    repo = Repo(asked.repo.resolve(), facts)
    absent = sum(files.is_pointer((repo.root / p).read_bytes()[:40]) for p in files.pictures(repo.root))
    if absent and not asked.without_large: sys.exit(f"handover: {absent} pictures are not here, only their pointers. Run git lfs pull, then again. Nothing was made")
    lines, sounds, voices = picture_lines(repo), sound_lines(repo), voice_lines(repo)
    lines.sort(key=lambda l: (l["draw it in round"], l["give it back as"]))
    for name, rows in (("pictures", lines), ("pages", page_lines(repo)), ("sounds", sounds), ("voices", voices)): write(asked.out / "lists" / f"{name}.csv", rows)
    if not asked.lists_only:
        source = repo.root / "docs/handover"
        for file in sorted(source.glob("*.md")): shutil.copyfile(file, asked.out / file.name)
        (asked.out / "screens").mkdir()
        for file in sorted((source / "screens").glob("*.jpg")): shutil.copyfile(file, asked.out / "screens" / file.name)
        (asked.out / "style.html").write_text(style(repo, lines, read(source / "screens/screens.json")), encoding="utf-8")
        for line in lines:
            if not line["file"]: continue
            to = asked.out / "ours" / line["give it back as"]
            if to.exists(): sys.exit(f"handover: two pictures would be {line['give it back as']}")
            to.parent.mkdir(parents=True, exist_ok=True); shutil.copyfile(repo.root / line["file"], to)
        (asked.out / "letters").mkdir()
        for file in sorted((repo.root / LOOK).glob("*")):
            if file.suffix == ".ttf" or file.name.endswith("-OFL.txt"): shutil.copyfile(file, asked.out / "letters" / file.name)
        shutil.copytree(facts / "stand-ins", asked.out / "stand-ins")
        commit = subprocess.run(["git", "-C", str(repo.root), "log", "-1", "--format=%H of %cs"], capture_output=True, text=True).stdout.strip()
        (asked.out / "made-from.txt").write_text(f"Made by tools/handover/make.py from commit {commit or 'unknown'}.\n", encoding="utf-8")
    new = sorted({v["hero"] for v in voices if v["what it means (English)"].startswith("TO BE")})
    count = lambda who: sum(l["who makes it"].startswith(who) for l in lines if l["file"])
    if absent: print(f"handover: {absent} pictures were not here, so nobody looked at their size")
    print(f"handover: {count('a person')} pictures for a person, {count('us')} of ours, {len(sounds)} sounds, {len(voices)} voice lines in {asked.out}" + (f"\nhandover: still without words: {', '.join(new)} (tools/handover/voices.json)" if new else ""))


if __name__ == "__main__": main()
