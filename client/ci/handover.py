#!/usr/bin/env python3
"""Copies what Unity wrote, and what belongs into the repo, to a new folder that the job then hands over. EVERYBODY can download that.

  python3 -I client/ci/handover.py <new folder>

Only the paths in TAKEN. Every file is looked through first, with what redact.py knows. One find, and nothing at all is copied: the
log names the file and the kind of find, never the value. A file that is no plain text cannot be looked through and stays here.
"""
import os, re, subprocess, sys
import xml.etree.ElementTree as ET
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import redact, serial  # both are files of ours, beside this one

TAKEN = (
    "Assets/Settings", "Assets/Settings.meta",
    # URP makes these two by itself, at these places (com.unity.render-pipelines 17.3.0: RenderPipelineGlobalSettingsUtils.cs and
    # UniversalRenderPipelineGlobalSettings.cs). The project settings point at the first one, and that one at the second.
    "Assets/UniversalRenderPipelineGlobalSettings.asset", "Assets/UniversalRenderPipelineGlobalSettings.asset.meta",
    "Assets/DefaultVolumeProfile.asset", "Assets/DefaultVolumeProfile.asset.meta",
    "Packages/packages-lock.json",
    "ProjectSettings",
    "Build/tests/EditMode.xml", "Build/tests/PlayMode.xml",
)
# Unity scrambles this one, so nobody can say what is in it. Unity makes it anew where it is missing.
NOT_TAKEN = {"ProjectSettings/PackageManager.policy"}
# An id of the account or the machine. Unity writes some of these fields into every project, empty as long as it is not linked.
ACCOUNT = re.compile(
    r"(?<![a-z0-9])(?:m_)?(?:(?:cloud|unity)?[ _-]?project[ _-]?(?:id|name)|organi[sz]ation(?:[ _-]?(?:id|name|key|fk|foreign[ _-]?keys?))?|org[ _-]?(?:id|name|key)"
    r"|(?:(?:unity|genesis)?[ _-]?user|machine|account|device)[ _-]?id|refresh[ _-]?token)"
    r"[\"']?[ \t]{0,9}(?:[:=>]|value[ \t]{0,9}=)[ \t]{0,9}(?:\[[ \t]{0,9})?[\"']?([^\s\"',;<>\]}]*)", re.I)
SPOKEN = re.compile(r"(?<![a-z0-9])(?:user|machine)[ _-]?id[ \t]{1,9}(?=\S{0,80}\d)\S", re.I)
NOTHING = {"", "0", "null", "none", "~", "{", "["}
# ACCOUNT and SPOKEN take the place of what redact.py knows about ids: that hides "userId: 0" too, and here it would stop everything.
SHAPES = [shape for shape, _ in redact.SHAPES if "userid" not in shape.pattern] + [redact.PLAIN]


PERSONAL = {"MachineID", "Binding", "SerialHash", "SerialMasked", "DeveloperData"}


def personal(licence):
    """What in the licence file belongs to one person or one machine. Its other lines are the same for everybody.
    A value like 00000000 is nobody's, and Unity's own ids are full of it."""
    if not licence.strip(): return []
    values = [e.attrib.get("Value", "") for e in ET.fromstring(licence.strip()).iter() if e.tag.split("}")[-1] in PERSONAL]
    return [value for value in values if len(value) >= 8 and len(set(value)) >= 4]


def finds(text, values):
    """The kinds of secret in a text. Unlike redact.py it lets a long random text pass: Unity's files are full of ids and commits."""
    text = re.sub(r"\r+\n?", "\n", text)
    kinds = set()
    for form in {text, redact.UNSEEN.sub("", redact.COLOUR.sub("", text))}:
        if any(value.search(form) for value in values): kinds.add("a value of the login or the licence")
        if any(shape.search(form) for shape in SHAPES): kinds.add("something that looks like a login")
        if any(redact.hides_login(run.group()) for run in redact.RUN.finditer(form)): kinds.add("a login packed as base64")
        if SPOKEN.search(form) or any(field.group(1).lower() not in NOTHING for field in ACCOUNT.finditer(form)): kinds.add("an id of the account")
    return sorted(kinds)


def files(root):
    for name in TAKEN:
        path = root / name
        if path.is_symlink(): yield path
        elif path.is_dir(): yield from sorted(p for p in path.rglob("*") if p.is_symlink() or p.is_file())
        elif path.exists(): yield path


def main(root, target, env):
    for name in ("UNITY_EMAIL", "UNITY_PASSWORD"):
        if not env.get(name, "").strip(): sys.exit(f"handover: {name} is not set, so nobody could look for it")
    number, _ = serial.masked(env, sys.stdout)
    env = {**env, "UNITY_SERIAL": number}
    own = personal(env.get("UNITY_LICENSE", ""))
    values = redact.known({**env, "UNITY_LICENSE": ""}, own)
    show = lambda text: print(redact.redact(text, env, own), flush=True)  # a file name can hold one of them too

    good, bad = {}, False
    for path in files(root):
        name = path.relative_to(root).as_posix()
        if path.is_symlink(): show(f"handover: left here, a link: {name}"); continue
        if name in NOT_TAKEN: show(f"handover: left here, scrambled: {name}"); continue
        data = path.read_bytes()
        try: text = data.decode("utf-8")
        except UnicodeDecodeError: text = "\0"
        if "\0" in text: show(f"handover: left here, no plain text: {name}"); continue
        kinds = finds(name + "\n" + text, values)
        if kinds: bad = True; show(f"handover: {name} holds {', '.join(kinds)}")
        good[name] = data
    if bad: sys.exit("handover: STOPPED, nothing is handed over")
    if not good: sys.exit("handover: Unity wrote nothing of what we want")

    target.mkdir(parents=True)  # red when it is there already: only what was looked through may lie in it
    for name, data in good.items():
        (target / name).parent.mkdir(parents=True, exist_ok=True)
        (target / name).write_bytes(data)
        show(f"handover: {name}")
    git = subprocess.run(["git", "-C", str(root), "status", "--porcelain", "-uall", "--", "."], capture_output=True, text=True)
    changed = {line: any(name in line for name in good) for line in git.stdout.splitlines()}
    show("handover: ok")
    for line in [line for line, taken in changed.items() if taken][:60]: show(f"handover: handed over, not as in the repo: {line}")
    for line in [line for line, taken in changed.items() if not taken][:60]: show(f"handover: Unity changed this too, it stays here: {line}")


if __name__ == "__main__":
    if len(sys.argv) != 2: sys.exit(__doc__)
    sys.stdout.reconfigure(encoding="utf-8")
    main(HERE.parent, Path(sys.argv[1]), os.environ)
