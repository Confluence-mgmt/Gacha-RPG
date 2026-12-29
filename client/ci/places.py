#!/usr/bin/env python3
"""Lets tools/ui measure pages of which there is no picture: where everything lies, but nothing about colors. So it needs no Unity, no Pillow and no NumPy.

  python3 -I client/ci/places.py <look.json>     reads {"page": {"glass": "small", "layout": {...}, "exceptions": [...]}} from stdin

It is the very measure() of tools/ui/uicheck/check.py. Only the questions to a picture (measure.py there) are answered here with "nothing wrong", so what
Unity's run measures in the places is never another rule. client/Dotnet/Tests/PlacesTests.cs calls it. Exit: 0 all is well, 1 a fault, one line for each.
"""
import hashlib, json, sys, tempfile, types
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools/ui"))


class Picture:
    """As large as the glass, and not of one color."""
    def __init__(self, size): self.size, (self.width, self.height) = size, size
    def resize(self, *_): return self
    def getextrema(self): return ((0, 255),)


def no_picture(size):
    """In place of measure.py. A new question there is an AttributeError here, and not a silent yes."""
    m = types.ModuleType("uicheck.measure")
    m.OFF = m.NEAR = 0
    m.open_rgb = lambda path: Picture(size[0])
    m.surface = lambda *_: None
    m.changed_outside = lambda *_: (0, None)
    m.text_contrast = lambda *_: (21, None)
    m.ink = lambda *_: None
    return m


def main(look, pages):
    size = [None]
    sys.modules["uicheck.measure"] = no_picture(size)
    from uicheck import check, layout
    tokens, faults, blank = layout.read_tokens(Path(look)), 0, b"no picture"
    with tempfile.TemporaryDirectory() as folder:
        for name in layout.PICTURES: (Path(folder) / name).write_bytes(blank)
        for page, one in pages.items():
            what = one["layout"]
            size[0] = tuple(round(v) for v in what["canvas"])
            what["sha256"] = {name: hashlib.sha256(blank).hexdigest() for name in layout.PICTURES}
            (Path(folder) / "layout.json").write_text(json.dumps(what), encoding="utf-8")
            allowed = check.Exceptions(one.get("exceptions", []))
            for f in check.measure(Path(folder), one["glass"], tokens, lambda f: allowed.covers(f, one["glass"] + "-normal")):
                faults += 1
                print(f"{page}  {f.check}  {f.say}")
    print(f"places: {'ok' if not faults else 'FAILED'} (no colors, no pictures), {len(pages)} pages, {faults} faults")
    return 1 if faults or not pages else 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main(sys.argv[1], json.load(sys.stdin)))
