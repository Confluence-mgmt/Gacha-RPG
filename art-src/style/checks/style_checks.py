#!/usr/bin/env python3
"""Checks for the style options (T-025). Nothing but Python 3 is needed.

  style_checks.py [root]

style_contrast_check    every color pair, and every text measured on the finished pictures, is 4.5 to 1 or better,
                        every tap area is 44 points or more, and no picture is older than what it was drawn from
asset_records_complete  every picture under docs/style and art-src/style has a full record in the asset.json beside it,
                        and no other kind of file lies there
style_tokens_check      a token file follows the W3C format and holds what the screens need
"""
import hashlib, json, re, sys
from pathlib import Path

LIMIT = 4.5  # docs/tickets/T-025-style-guide.md, "Done when" 3
TAP = 44     # points, Apple Human Interface Guidelines
MAX_KB = 400
REDRAW = "Run: scripts/turn.sh node art-src/style/render.js all"
EXCEPTIONS = {"equipment"}  # T-021 tries these on a phone
PICTURES = {".png", ".webp"}
ALLOWED = {"docs/style": PICTURES | {".md", ".json"},
           "art-src/style": PICTURES | {".js", ".css", ".html", ".json", ".py", ".ttf", ".txt"}}
RECORD = ["tool", "model", "prompt", "date", "licence", "changed_by_a_person", "files"]
SOURCES = {".js", ".css", ".html", ".json", ".ttf"}
TOKENS = ["button.height", "button.padding", "button.radius", "button.label", "icon.small", "icon.medium", "icon.large",
          "tap.minimum", "type.hero", "type.title", "type.heading", "type.body", "type.small", "overlay.card-width",
          "overlay.card-height", "easing.settle", "motion.press", "color.ink"] + [
          f"frame.rarity.{r}.{k}" for r in ("r3", "r4", "r5", "r6", "r7") for k in ("width", "height", "mid", "light", "shade")]


def read(path): return json.loads(path.read_text(encoding="utf-8"))
def sha(path): return hashlib.sha256(path.read_bytes()).hexdigest()


def luminance(color):
    m = re.fullmatch(r"#([0-9a-fA-F]{6})", color)
    if not m: raise ValueError(f"not a #rrggbb color: {color}")
    parts = [int(m.group(1)[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    r, g, b = [p / 12.92 if p <= 0.04045 else ((p + 0.055) / 1.055) ** 2.4 for p in parts]
    return 0.2126 * r + 0.7152 * g + 0.0722 * b


def contrast(a, b):
    """WCAG 2.2, contrast ratio."""
    hi, lo = sorted((luminance(a), luminance(b)), reverse=True)
    return (hi + 0.05) / (lo + 0.05)


def source_hash(root, direction):
    """What a picture is drawn from: all shared files and those of its own direction. render.js counts the same way."""
    base, h = root / "art-src/style", hashlib.sha256()
    names = sorted(p.relative_to(base).as_posix() for p in base.rglob("*") if p.is_file() and p.suffix in SOURCES)
    for n in names:
        own = re.fullmatch(r"([a-z])\.(css|js|tokens\.json)", n)
        if n.startswith("checks/") or n == "tokens.js" or (own and direction not in ("all", own.group(1))): continue
        h.update(f"{n}:{sha(base / n)}\n".encode())
    return h.hexdigest()


def tokens_of(tree, path="", kind=None):
    """All tokens of a W3C file as (path, type, value). A type comes from the nearest group above."""
    kind = tree.get("$type", kind)
    if "$value" in tree: yield path, kind, tree["$value"]; return
    for k, v in tree.items():
        if not k.startswith("$"): yield from tokens_of(v, f"{path}.{k}".strip("."), kind)


def number(v): return isinstance(v, (int, float)) and not isinstance(v, bool)


def good_token(kind, v):
    if kind == "color":
        c = v.get("components") if isinstance(v, dict) else None
        return bool(c) and v.get("colorSpace") == "srgb" and len(c) == 3 and all(number(x) and 0 <= x <= 1 for x in c) \
            and "#" + "".join(f"{round(x * 255):02x}" for x in c) == v.get("hex")
    if kind in ("dimension", "duration"):
        return isinstance(v, dict) and number(v.get("value")) and v.get("unit") in (("px", "rem") if kind == "dimension" else ("ms", "s"))
    if kind == "cubicBezier": return isinstance(v, list) and len(v) == 4 and all(map(number, v)) and 0 <= v[0] <= 1 and 0 <= v[2] <= 1
    if kind == "fontFamily": return bool(v) and all(isinstance(x, str) for x in ([v] if isinstance(v, str) else v))
    return False


def style_tokens_check(root):
    errors, count = [], 0
    for name, d in read(root / "art-src/style/tokens.json")["directions"].items():
        if "tokens" not in d: continue
        have = {p: (k, v) for p, k, v in tokens_of(read(root / "art-src/style" / d["tokens"]))}
        for p, (kind, v) in have.items():
            count += 1
            if isinstance(v, str) and re.fullmatch(r"\{[^{}]+\}", v):
                if v[1:-1] not in have: errors.append(f"{name}: {p} points to {v}, which is not there")
            elif not good_token(kind, v): errors.append(f"{name}: {p} is not a valid {kind}: {v}")
        errors += [f"{name}: {p} is missing" for p in TOKENS if p not in have]
    if not count: errors.append("no token file was found")
    return errors, count


def colors_of(root, d):
    if "tokens" not in d: return d["colors"]
    return {p[6:]: v["hex"] for p, _, v in tokens_of(read(root / "art-src/style" / d["tokens"])) if p.startswith("color.")}


def style_contrast_check(root):
    errors, pairs = [], 0
    tokens = read(root / "art-src/style/tokens.json")
    for name, d in tokens["directions"].items():
        colors = colors_of(root, d)
        if not d.get("text_pairs"): errors.append(f"{name}: no text pairs")
        for fg, bg in d.get("text_pairs", []):
            if fg not in colors or bg not in colors: errors.append(f"{name}: unknown color in {fg} on {bg}"); continue
            ratio, pairs = contrast(colors[fg], colors[bg]), pairs + 1
            if ratio < LIMIT: errors.append(f"{name}: {fg} on {bg} is {ratio:.2f} to 1")
    measured = read(root / "docs/style/contrast.json")["pictures"]
    want = {f"docs/style/{n}/{s}.webp" for n in tokens["directions"] for s in tokens["screens"]}
    want |= {p.relative_to(root).as_posix() for p in (root / "docs/style").rglob("*") if p.suffix.lower() in PICTURES}
    for key in sorted(want | set(measured)):
        m, picture = measured.get(key), root / key
        if not picture.is_file(): errors.append(f"{key}: the picture is not there. {REDRAW}"); continue
        if not m: errors.append(f"{key}: its text was never measured. {REDRAW}"); continue
        direction = picture.parent.name if picture.parent.name in tokens["directions"] else "all"
        if m["sha256"] != sha(picture): errors.append(f"{key}: changed after its text was measured. {REDRAW}")
        if m.get("drawn_from") != source_hash(root, direction): errors.append(f"{key}: older than what it is drawn from. {REDRAW}")
        if m["texts"] < 1: errors.append(f"{key}: no text was measured")
        if m["lowest"] < LIMIT: errors.append(f"{key}: text at {m['lowest']} to 1: {m['lowest_text']}")
        if picture.stem in tokens.get("tap_screens", []):
            t = m.get("taps") or {"count": 0, "smallest": 0, "exceptions": []}
            if t["count"] < 1: errors.append(f"{key}: no tap area was measured")
            if t["smallest"] < TAP: errors.append(f"{key}: a tap area of {t['smallest']} points, {TAP} is the least")
            odd = {e.rsplit(" ", 1)[0] for e in t["exceptions"]} - EXCEPTIONS
            if odd: errors.append(f"{key}: exceptions that nobody allowed: {', '.join(sorted(odd))}")
    if not pairs: errors.append("no color pair was checked")
    return errors, pairs


def asset_records_complete(root):
    errors, count = [], 0
    for base, allowed in ALLOWED.items():
        for p in sorted((root / base).rglob("*")):
            name = p.relative_to(root).as_posix()
            if p.is_dir() or "__pycache__" in p.parts: continue
            if p.suffix.lower() not in allowed and p.name != "LICENSE": errors.append(f"{name}: this kind of file does not belong here"); continue
            if p.name == "asset.json":
                for f in read(p).get("files", {}):
                    if not (p.parent / f).is_file(): errors.append(f"{name}: lists {f}, which is not there")
            if p.suffix.lower() not in PICTURES: continue
            record = p.parent / "asset.json"
            count += 1
            if p.stat().st_size > MAX_KB * 1024: errors.append(f"{name}: over {MAX_KB} KB")
            if not record.is_file(): errors.append(f"{name}: no asset.json beside it"); continue
            r = read(record)
            gone = [k for k in RECORD if not r.get(k)]
            if gone: errors.append(f"{record.relative_to(root)}: empty or missing: {', '.join(gone)}")
            if (r.get("files") or {}).get(p.name) != sha(p): errors.append(f"{name}: not in asset.json, or changed since. {REDRAW}")
    if not count: errors.append("no picture was found")
    return errors, count


if __name__ == "__main__":
    root, bad = Path(sys.argv[1] if len(sys.argv) > 1 else ".").resolve(), False
    for check in (style_tokens_check, style_contrast_check, asset_records_complete):
        errors, n = check(root)
        for e in errors: print("  problem:", e)
        print(f"{check.__name__}: " + (f"ok, {n} checked" if not errors else "FAILED"))
        bad = bad or bool(errors)
    sys.exit(1 if bad else 0)
