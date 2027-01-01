#!/usr/bin/env python3
"""Looks at the pictures that Unity made of the screens, says what is missing, and lets tools/ui measure them. Changes no picture.

  python3 -I client/ci/pictures.py     reads client/Build/captures, and writes check.txt and index.html there

Exit: 0 all is well, 1 something is missing or tools/ui found a fault. What lies there: client/Assets/Game/UiKit/Tests/CaptureFolder.cs.
"""
import html, os, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE)); sys.dont_write_bytecode = True
import png, redact  # both are files of ours, beside this one

GLASSES = ("small", "tall", "tablet")
STYLE = """body{font:16px sans-serif;background:#eee;color:#111;margin:24px}h2{margin:32px 0 8px}figure{display:inline-block;margin:0 12px 12px 0;vertical-align:top}
img{width:270px;border:1px solid #888}li{margin:2px 0}.bad{color:#a00}"""


def look(screen):
    """The faults that need no measuring."""
    captures = sorted(p for p in screen.iterdir() if p.is_dir())
    for glass in GLASSES:
        if not (screen / f"{glass}-normal").is_dir(): yield f"{glass}-normal  missing  this capture is not there"
    for capture in captures:
        wanted = ("picture.png", "words.txt") + (("bare.png", "layout.json") if (screen / "captures.json").exists() else ())
        for name in wanted:
            if not (capture / name).is_file(): yield f"{capture.name}  missing  no {name}"
            elif name.endswith(".png") and (bad := png.fault((capture / name).read_bytes())): yield f"{capture.name}  picture  {name}: {bad}"


def lost(root):
    """The screens of the list beside this file that left no picture at all: whoever is not there cannot look wrong."""
    for name in (HERE / "screens.txt").read_text(encoding="utf-8").split():
        if not any((root / name).glob("*/picture.png")): yield name


def page(screens, faults):
    out = [f"<!doctype html><meta charset=utf-8><title>The app</title><style>{STYLE}</style><h1>The app, drawn by Unity</h1>"]
    for screen in screens:
        checked = (screen / "captures.json").exists()
        out.append(f"<h2>{html.escape(screen.name)}</h2>" + ("" if checked else "<p>Not measured: this scene has no list of its parts.</p>"))
        if faults[screen.name]: out.append("<ul class=bad>" + "".join(f"<li>{html.escape(f)}</li>" for f in faults[screen.name]) + "</ul>")
        for picture in sorted(screen.glob("*/picture.png")):
            src = html.escape(picture.relative_to(screen.parent).as_posix())
            out.append(f'<figure><a href="{src}"><img src="{src}" loading=lazy></a><figcaption>{html.escape(picture.parent.name)}</figcaption></figure>')
    return "\n".join(out) + "\n"


def measure(root, screens, faults, say):
    """tools/ui says one line for each screen, and under it one for each fault, two spaces further in. One call for each processor, as soon as it has eight screens to measure."""
    calls = max(1, min(4, os.cpu_count() or 1, len(screens) // 8))
    parts = [screens[len(screens) * i // calls:len(screens) * (i + 1) // calls] for i in range(calls)]
    check = lambda part: subprocess.run(["bash", str(HERE.parent.parent / "tools/ui/run.sh"), "check", *map(str, part)], capture_output=True, text=True)
    with ThreadPoolExecutor(calls) as beside: runs = list(beside.map(check, parts))
    # The folder goes first: the filter takes a long path with a strange name in it for a login, and hides the screen behind it too.
    text = redact.redact("".join(run.stdout + run.stderr for run in runs).replace(f"{root}/", ""), os.environ)
    say(text.rstrip("\n"))
    if any(run.returncode not in (0, 1) for run in runs): say("pictures: tools/ui could not start, so nothing was measured")
    at = ""
    for line in text.splitlines():
        if not line.startswith("  "): at = line.partition(": ")[0]
        elif at in faults: faults[at].append(line.strip())
    return all(run.returncode == 0 for run in runs)


def suites():
    """What ci/unity-tests.sh found out: which suites did not run to their end, and how many tests passed. This is the last step that says something."""
    said = HERE.parent / "Library/suites.txt"
    if said.is_file(): print(said.read_text(encoding="utf-8"), end="", flush=True)


def main(root):
    lines = []
    def say(text): print(text, flush=True); lines.append(text)
    if not any(root.glob("*/*/picture.png")): sys.exit("pictures: NONE were made. The step before says why: no screen, no OpenGL, a red test, or Unity did not start")
    screens = sorted(p for p in root.iterdir() if p.is_dir())
    # Nearly all of it is unpacking, which does not hold up the other threads.
    with ThreadPoolExecutor(min(4, os.cpu_count() or 1)) as beside: looked = list(beside.map(lambda screen: list(look(screen)), screens))
    faults = {screen.name: found for screen, found in zip(screens, looked)}
    for name, found in faults.items():
        for fault in found: say(f"pictures: {name}  {fault}")
    good = not any(faults.values())
    for name in lost(root):
        good = False
        say(f"pictures: {name}  missing  no picture of this screen, and it is in client/ci/screens.txt")
    kit = [screen for screen in screens if (screen / "captures.json").exists()]
    if kit: good = measure(root, kit, faults, say) and good
    for screen in screens:
        if screen not in kit: say(f"pictures: {screen.name} was not measured, only looked at: no part of the kit is in it")
    # They are for the download only. What Git would take is something that somebody could commit by accident.
    git = subprocess.run(["git", "-C", str(root), "status", "--porcelain", "-uall", "--", "."], capture_output=True, text=True)
    if git.returncode or git.stdout:
        good = False
        say("pictures: Git sees the captures, or says nothing about them. They must never be committed: client/Build belongs into .gitignore")
    say(f"pictures: {'ok' if good else 'RED'}, {len(screens)} screens, {len(list(root.glob('*/*/picture.png')))} pictures")
    (root / "check.txt").write_text("\n".join(lines) + "\n", encoding="utf-8")
    (root / "index.html").write_text(page(screens, faults), encoding="utf-8")
    return 0 if good else 1


if __name__ == "__main__":
    if len(sys.argv) != 1: sys.exit(__doc__)
    sys.stdout.reconfigure(encoding="utf-8")
    try: code = main(HERE.parent / "Build/captures")
    finally: suites()
    sys.exit(code)
