#!/usr/bin/env python3
"""Copies what Unity wrote, and what belongs into the repo, to a new folder that the job then hands over. EVERYBODY can download that.

  python3 -I client/ci/handover.py <new folder> [new folder for the pictures of the screens]

Only the paths in TAKEN, and the captures. Every file is looked through first, with what redact.py knows. One find, and nothing at all is copied: the
log names the file, the kind of find, its line and the test it belongs to, never the value. A file that is no plain text cannot be looked through and stays here.
A picture goes only when it is a picture and nothing else (png.py), and the words in it lie beside it in a file that is looked through.
"""
import os, re, subprocess, sys
import xml.etree.ElementTree as ET
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import png, redact, serial  # files of ours, beside this one

TAKEN = (
    "Assets/Settings", "Assets/Settings.meta",
    # URP makes these two by itself, at these places (com.unity.render-pipelines 17.3.0: RenderPipelineGlobalSettingsUtils.cs and
    # UniversalRenderPipelineGlobalSettings.cs). The project settings point at the first one, and that one at the second.
    "Assets/UniversalRenderPipelineGlobalSettings.asset", "Assets/UniversalRenderPipelineGlobalSettings.asset.meta",
    "Assets/DefaultVolumeProfile.asset", "Assets/DefaultVolumeProfile.asset.meta",
    # How Unity took in the pictures of a look: ours hold only a guid.
    "Assets/Art/UiKit/Resources/Looks/*/Pictures/*.meta",
    "Packages/packages-lock.json",
    "ProjectSettings",
    # One for each call of Unity: PlayMode-Game.App.Tests.xml, and EditMode-again1.xml after a test that hung.
    "Build/tests/EditMode*.xml", "Build/tests/PlayMode*.xml",
)
# The screens, as Tests/CaptureFolder.cs of the UiKit and pictures.py write them. They go into a folder of their own.
CAPTURES = "Build/captures/"
CAPTURE = re.compile(r"(?:check\.txt|index\.html|[a-z0-9-]+/(?:captures\.json|tokens\.json|[a-z]+-[a-z]+/(?:words\.txt|layout\.json|(?:picture|bare)\.png)))")
# Unity scrambles this one, so nobody can say what is in it. Unity makes it anew where it is missing.
NOT_TAKEN = {"ProjectSettings/PackageManager.policy"}
# An id of the account or the machine. Unity writes some of these fields into every project, empty as long as it is not linked.
ACCOUNT = re.compile(
    r"(?<![a-z0-9])(?:m_)?(?:(?:cloud|unity)?[ _-]?project[ _-]?(?:id|name)|organi[sz]ation(?:[ _-]?(?:id|name|key|fk|foreign[ _-]?keys?))?|org[ _-]?(?:id|name|key)"
    r"|(?:(?:unity|genesis)?[ _-]?user|machine|account|device)[ _-]?id|refresh[ _-]?token)"
    r"[\"']?[ \t]{0,9}(?:[:=>]|value[ \t]{0,9}=)[ \t]{0,9}", re.I)
FIELD = re.compile(r"[\"']?[\w .-]{1,99}[\"']?[ \t]{0,9}(?::(?:\s|$)|=)|[\"'][^\"'\n]{1,99}[\"'][ \t]{0,9}:")  # the next line is a field of its own
SPOKEN = re.compile(r"(?<![a-z0-9])(?:user|machine)[ _-]?id[ \t]{1,9}(?=\S{0,80}\d)\S", re.I)
NOTHING = {"", "0", "null", "none", "~", "{", "["}
# ACCOUNT and SPOKEN take the place of what redact.py knows about ids: that hides "userId: 0" too, and here it would stop everything.
SHAPES = dict(zip([shape for shape, _ in redact.SHAPES if "userid" not in shape.pattern] + [redact.PLAIN], (
    "a serial", "a mail address, or a name before @", "a session token", "a value for an access token", "an access token", "what follows Bearer",
    "a login on a command line", "a serial without dashes"), strict=True))


PERSONAL = {"MachineID", "Binding", "SerialHash", "SerialMasked", "DeveloperData"}


def personal(licence):
    """What in the licence file belongs to one person or one machine. Its other lines are the same for everybody.
    A value like 00000000 is nobody's, and Unity's own ids are full of it."""
    if not licence.strip(): return []
    values = [e.attrib.get("Value", "") for e in ET.fromstring(licence.strip()).iter() if e.tag.split("}")[-1] in PERSONAL]
    return [value for value in values if len(value) >= 8 and len(set(value)) >= 4]


def parts(text):
    return {part.strip("\"'") for part in re.split(r"[\s,;]+", text)}


def field_values(text, field):
    """What a field of ACCOUNT holds, as far as it can be read: beside it, in the next line, or a list in JSON or YAML."""
    rest = text[field.end():field.end() + 4000]
    if rest.lstrip().startswith("["): return parts(rest.lstrip()[1:].split("]")[0])
    line, _, below = rest.partition("\n")
    if line[:1] in ("\"", "'"): beside = parts(line[1:].split(line[0])[0])
    else: beside = parts(re.match(r"[^\s\"'<>\]}]*", line).group())
    if beside - NOTHING or line.strip("\"' \t"): return beside
    column = len(re.match(r"[ \t]*(?:-[ \t]+)*", text[text.rfind("\n", 0, field.end()) + 1:field.end()]).group())
    found, first = set(), True
    for line in below.split("\n"):
        if not line.strip(): continue
        item = re.match(r"([ \t]*)-(?:[ \t]+(.*)|$)", line)
        # A list stands at least as far to the right as its field. Further to the left it is the next entry of a list around it.
        if item and len(item[1]) >= column: found |= parts(item[2] or "")
        elif first and not item and not FIELD.match(line.strip()) and not re.match(r"\s*(?:[}\]<%#,]|---)", line): return parts(re.split("[<>}\\]]", line)[0])
        else: break
        first = False
    return found


def matches(form, values):
    """Kind and match of every secret in a text."""
    for value in values: yield from (("a value of the login or the licence", m) for m in value.finditer(form))
    for shape, kind in SHAPES.items(): yield from ((f"something that looks like a login ({kind})", m) for m in shape.finditer(form))
    yield from (("a login packed as base64", m) for m in redact.RUN.finditer(form) if redact.hides_login(m.group()))
    yield from (("an id of the account", m) for m in SPOKEN.finditer(form))
    yield from (("an id of the account", m) for m in ACCOUNT.finditer(form) if {value.lower() for value in field_values(form, m)} - NOTHING)


def test_at(form, place, values):
    """The test whose entry in a report this place is in. Without its arguments: the find can be one of them."""
    start = form.rfind("<test-case", 0, place + 1)
    if start < 0 or form.find("</test-case>", start, place) >= 0: return ""
    tag = re.match(r"[^>]*", form[start:]).group()
    if tag.endswith("/") and start + len(tag) < place: return ""
    names = [re.search(rf'\s{field}="([\w.+]{{1,300}})"', tag) for field in ("classname", "methodname")]
    name = ".".join(m[1] for m in names if m)
    return "" if not all(names) or any(matches(name, values)) else f" in {name}"


def finds(text, values):
    """What is secret in a text, and where: line 0 is the name of the file. Unlike redact.py it lets a long random text pass:
    Unity's files are full of ids and commits."""
    text = re.sub(r"\r+\n?", "\n", text)
    found = {}  # in order, each once. Neither form has other lines than the text itself
    for form in (text, redact.UNSEEN.sub("", redact.COLOUR.sub("", text))):
        for kind, match in matches(form, values):
            found[form.count("\n", 0, match.start()), kind, test_at(form, match.start(), values)] = True
    return [f"{kind}, {f'line {line}' if line else 'its name'}{test}" for line, kind, test in sorted(found)]


def files(root):
    for path in (path for name in TAKEN for path in (sorted(root.glob(name)) if "*" in name else [root / name])):
        if path.is_symlink(): yield path
        elif path.is_dir(): yield from sorted(p for p in path.rglob("*") if p.is_symlink() or p.is_file())
        elif path.exists(): yield path
    captures = root / CAPTURES
    if captures.is_symlink(): yield captures
    elif captures.is_dir(): yield from (p for p in sorted(captures.rglob("*")) if p.is_symlink() or p.is_file())


def not_a_picture(path, data):
    """Why a picture of a screen stays here, or ""."""
    return png.fault(data) or ("" if (path.parent / "words.txt").is_file() else "nobody wrote down what it says")


def main(root, target, pictures, env):
    for name in ("UNITY_EMAIL", "UNITY_PASSWORD"):
        if not env.get(name, "").strip(): sys.exit(f"handover: {name} is not set, so nobody could look for it")
    number, _ = serial.masked(env, sys.stdout)
    env = {**env, "UNITY_SERIAL": number}
    own = personal(env.get("UNITY_LICENSE", ""))
    values = redact.known({**env, "UNITY_LICENSE": ""}, own)
    show = lambda text: print(redact.redact(text, env, own), flush=True)  # a file name can hold one of them too

    good, shots, bad = {}, {}, False
    for path in files(root):
        name = path.relative_to(root).as_posix()
        if path.is_symlink(): show(f"handover: left here, a link: {name}"); continue
        if name in NOT_TAKEN: show(f"handover: left here, scrambled: {name}"); continue
        data, capture = path.read_bytes(), name.startswith(CAPTURES)
        if capture and not CAPTURE.fullmatch(name[len(CAPTURES):]): show(f"handover: left here, no capture: {name}"); continue
        if capture and path.suffix == ".png":
            wrong = not_a_picture(path, data)
            if wrong: show(f"handover: left here, {wrong}: {name}"); continue
            text = ""  # its name is looked through all the same
        else:
            try: text = data.decode("utf-8")
            except UnicodeDecodeError: text = "\0"
        if "\0" in text: show(f"handover: left here, no plain text: {name}"); continue
        places = finds(name + "\n" + text, values)
        if places: bad = True
        for place in places[:20]: show(f"handover: {name} holds {place}")
        if len(places) > 20: show(f"handover: {name} holds {len(places) - 20} more")
        if capture: shots[name[len(CAPTURES):]] = data
        else: good[name] = data
    if bad: sys.exit("handover: STOPPED, nothing is handed over")
    if not good: sys.exit("handover: Unity wrote nothing of what we want")

    for folder, taken in ((target, good), (pictures, shots)):
        if not folder or not taken: continue
        folder.mkdir(parents=True)  # red when it is there already: only what was looked through may lie in it
        for name, data in taken.items():
            (folder / name).parent.mkdir(parents=True, exist_ok=True)
            (folder / name).write_bytes(data)
            if taken is good: show(f"handover: {name}")
    if pictures: show(f"handover: {sum(name.endswith('/picture.png') for name in shots)} pictures of screens")
    git = subprocess.run(["git", "-C", str(root), "status", "--porcelain", "-uall", "--", "."], capture_output=True, text=True)
    changed = {line: any(name in line for name in good) for line in git.stdout.splitlines()}
    show("handover: ok")
    for line in [line for line, taken in changed.items() if taken][:60]: show(f"handover: handed over, not as in the repo: {line}")
    for line in [line for line, taken in changed.items() if not taken][:60]: show(f"handover: Unity changed this too, it stays here: {line}")


if __name__ == "__main__":
    if len(sys.argv) not in (2, 3): sys.exit(__doc__)
    sys.stdout.reconfigure(encoding="utf-8")
    main(HERE.parent, Path(sys.argv[1]), Path(sys.argv[2]) if len(sys.argv) == 3 else None, os.environ)
