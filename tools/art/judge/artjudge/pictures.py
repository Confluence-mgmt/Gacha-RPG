"""Where our paid pictures are, which one was painted from which, and which ones may count in an exam."""
import hashlib, json, pathlib, re
import numpy as np
from PIL import Image

HERE = pathlib.Path(__file__).resolve().parents[1]
ROOT = HERE.parents[2]
STILL = "art-src/units/u01/still/{}/level-0-1/generated.png"


class Wrong(Exception):
    """Something the caller has to put right. Shown without a trace."""


def read(name):
    return json.loads((HERE / name).read_text(encoding="utf-8"))


def path(name):
    return ROOT / STILL.format(name)


def content(name):
    """The fingerprint of the picture. Also where Git LFS has laid only its note, because the note holds it."""
    data = path(name).read_bytes()
    note = re.search(rb"^oid sha256:([0-9a-f]{64})$", data[:200], re.M)
    return note.group(1).decode() if note else hashlib.sha256(data).hexdigest()


def opened(file):
    file = pathlib.Path(file)
    if not file.exists():
        raise Wrong(f"{file} is not there")
    if file.read_bytes()[:20].startswith(b"version https://git-"):
        raise Wrong(f"{file} is only the note of Git LFS. First: git lfs pull --include '{STILL.format('*')}'")
    return np.asarray(Image.open(file).convert("RGB"))


def load(name):
    return opened(path(name))


def save(pic, file):
    file = pathlib.Path(file)
    file.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(pic).save(file)


def parents():
    """For every picture of the unit that holds the key art, the pictures it was painted from (asset.json)."""
    out = {}
    for note in (ROOT / "art-src/units/u01/still").glob("*/level-0-1/asset.json"):
        found = re.findall(r"/still/([^/\"]+)/", json.dumps(json.loads(note.read_text(encoding="utf-8")).get("references") or []))
        out[note.parts[-3]] = set(found)
    # Made by our own scripts from a picture, so they have no asset.json that says so.
    out.setdefault("key_2b_square", set()).add("key_2b")
    out.setdefault("key_u04d_guide", set()).add("key_u04c")
    return out


def idea(name):
    """key_5 and key_5b are two tries at one idea: they count as one family, although neither was painted from the other."""
    return re.sub(r"^(key_\d+)b$", r"\1", name)


def families(links=None):
    """name -> name of its family: everything joined by "was painted from", or by one idea."""
    links = parents() if links is None else links
    names = set(links) | {p for ps in links.values() for p in ps}
    group = {n: n for n in names}

    def top(n):
        while group[n] != n:
            n = group[n]
        return n
    for name in sorted(names):
        for other in sorted(links.get(name, ())) + [n for n in sorted(names) if idea(n) == idea(name)]:
            a, b = sorted((top(name), top(other)))
            group[b] = a
    return {n: top(n) for n in names}
