"""Law 7: nothing of the game we learn from goes into a prompt or a reference slot.

Words: the names live in gs_names.json as fingerprints only, so the names themselves are not in the project.
Pictures: no script can recognise a drawing for sure. So a picture is let in only with papers: it lies in art-src/, has an
asset.json with the same sha256, that says where it came from, and so has every picture it was made from.
"""
import hashlib
import json
import re
import unicodedata

from PIL import Image

from . import JOBS, SETTINGS, Refused

NAMES = json.loads((JOBS / "gs_names.json").read_text(encoding="utf-8"))
KNOWN, LONGEST = set(NAMES["fingerprints"]), NAMES["longest_in_words"]
# Glued to other letters ("...style") a name is still a name. Only for long ones: short ones hide in ordinary words.
INSIDE = NAMES["lengths_searched_inside_words"]

_SAME = json.loads((JOBS / "sameness_words.json").read_text(encoding="utf-8"))
# Beside "a name" or "a word": a name we do not know, told by the words that stand before it.
BORROWED = re.compile(r"(?i:\b(?:art|artwork|painting|painted|drawn|drawing|illustration|illustrated|designed|inspired) by) +(?:the +)?[A-Z]\w+|(?i:\bin the (?:style|manner) of) +(?:the +)?[A-Z]\w+")


def words(text):
    text = unicodedata.normalize("NFKD", str(text))
    text = "".join(c for c in text if unicodedata.category(c) not in ("Mn", "Cf"))
    return re.findall(r"[^\W_]+", re.sub(r"['’`]", "", text).casefold())


SAME = {"".join(words(entry)): kind for kind in ("words", "artists") for entry in _SAME[kind]}
SAME_LONGEST = max(len(words(entry)) for kind in ("words", "artists") for entry in _SAME[kind])


def fingerprint(text):
    return hashlib.sha256(("art-guard:" + "".join(words(text))).encode()).hexdigest()[:16]


def check_text(text, where):
    odd = sorted({c for c in unicodedata.normalize("NFKC", str(text)) if c.isalpha() and "LATIN" not in unicodedata.name(c, "")})
    if odd: raise Refused(f"{where}: letters of another alphabet ({' '.join(odd[:5])}) can hide a name. Write it in plain English")
    found = words(text)
    for size in range(1, LONGEST + 1):
        for i in range(len(found) - size + 1):
            if fingerprint(" ".join(found[i:i + size])) in KNOWN:
                raise Refused(f"{where}: \"{' '.join(found[i:i + size])}\" names a thing of the game we learn from (law 7). "
                              "Describe what you want to see in your own words")
    for word in found:
        for size in INSIDE:
            if any(fingerprint(word[i:i + size]) in KNOWN for i in range(len(word) - size + 1)):
                raise Refused(f"{where}: \"{word}\" holds a name of the game we learn from (law 7)")


def check_sameness(text, where):
    """Design add-on 9.1. Only for words we send ourselves: a record of an older picture has to stay true."""
    found = words(text)
    for size in range(1, SAME_LONGEST + 1):
        for i in range(len(found) - size + 1):
            kind = SAME.get("".join(found[i:i + size]))
            if not kind: continue
            here = " ".join(found[i:i + size])
            if kind == "artists": raise Refused(f"{where}: \"{here}\" is the name of an artist or a studio. Their look is theirs. Describe shape, material, use and personality")
            raise Refused(f"{where}: \"{here}\" makes every picture look alike (design add-on 9.1). Describe shape, material, use and personality instead")
    borrowed = BORROWED.search(unicodedata.normalize("NFKC", str(text)))
    if borrowed: raise Refused(f"{where}: \"{borrowed.group(0)}\" asks for the look of somebody else (design add-on 9.1). Describe shape, material, use and personality instead")


def sha256(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def fetched(path):
    """The picture itself, not the note Git LFS leaves in its place. Without this the note looks like a file somebody swapped."""
    if path.is_file() and path.stat().st_size < 1024 and path.read_bytes().startswith(b"version https://git-lfs"): raise Refused(f"{path.parent.name}/{path.name}: only its note of Git LFS lies here, not the picture. Fetch it: git lfs pull")


def inside(root, name, where):
    """The file a record names, and never one outside art-src/."""
    if not isinstance(name, str) or not name: raise Refused(f"{where}: needs the path of a file")
    path, home = (root / name).resolve(), (root / "art-src").resolve()
    if home not in path.parents: raise Refused(f"{where}: {name} is not in art-src/. Only our own recorded pictures may be used")
    return path


def hidden_text(path):
    """Titles, comments and prompts that travel inside a picture file."""
    try:
        with Image.open(path) as img:
            img.load()
            for key, value in [*img.info.items(), *img.getexif().items()]:
                if isinstance(value, bytes): value = value.decode("utf-8", "ignore")
                if isinstance(value, str):
                    # Tools leave binary leftovers here. Only the readable part can name something.
                    yield " ".join(re.findall(r"[ -~]+", f"{key} {value}"))
    except (OSError, ValueError, SyntaxError, Image.DecompressionBombError) as e:
        raise Refused(f"{path.name}: not a picture that can be read ({type(e).__name__})") from None


def check_picture(root, name, where, sha=None, seen=()):
    """Gives the record of a picture that may go into a reference slot."""
    path = inside(root, name, where)
    rel = path.relative_to(root.resolve()).as_posix()
    if rel in seen: raise Refused(f"{where}: {rel} is made from itself")
    # The names of our own actions would trip the word check, so they are taken out of the path first.
    check_text(" / ".join(p for p in rel.split("/") if re.sub(r"-(draft|final|repair)$", "", p) not in SETTINGS["actions"]), f"{where}, the file name")
    if not path.is_file(): raise Refused(f"{where}: there is no file {rel}")
    paper = path.parent / "asset.json"
    if not paper.is_file():
        raise Refused(f"{where}: {rel} has no asset.json beside it. Without a record of where it came from it may not be used (laws 7 and 8)")
    try: record = json.loads(paper.read_text(encoding="utf-8"))
    except ValueError: raise Refused(f"{where}: the asset.json of {rel} cannot be read") from None
    fetched(path)
    real = sha256(path)
    if (record.get("file") or {}).get("name") != path.name or record["file"].get("sha256") != real or (sha and sha != real):
        raise Refused(f"{where}: {rel} is not the file its record describes. It was changed or swapped, so record it again")
    missing = [k for k in ("tool", "date", "terms") if not record.get(k)]
    if missing: raise Refused(f"{where}: the record of {rel} does not say: {', '.join(missing)}")
    check_text(json.dumps([record.get(k) for k in ("tool", "model", "prompt", "changes", "note")], ensure_ascii=False), f"{where}, the record of {rel}")
    for text in hidden_text(path): check_text(text, f"{where}, text inside {rel}")
    for ref in record.get("references") or []:
        if not isinstance(ref, dict): raise Refused(f"{where}: the record of {rel} lists a source without path and sha256")
        check_picture(root, ref.get("path"), f"{where}, a source of {rel}", ref.get("sha256") or "missing", (*seen, rel))
    return record
