#!/usr/bin/env python3
"""Checks for the style options (T-025). Nothing but Python 3 is needed.

  style_checks.py [root]

style_contrast_check    every colour pair in tokens.json, and every text measured on the finished pictures, is 4.5 to 1 or better
asset_records_complete  every picture under docs/style and art-src/style has a full record in the asset.json beside it
"""
import hashlib, json, re, sys
from pathlib import Path

LIMIT = 4.5  # docs/tickets/T-025-style-guide.md, "Done when" 3
MAX_KB = 400
PICTURES = {".png", ".webp", ".jpg", ".jpeg", ".gif", ".svg"}
RECORD = ["tool", "model", "prompt", "date", "licence", "changed_by_a_person", "files"]


def luminance(colour):
    m = re.fullmatch(r"#([0-9a-fA-F]{6})", colour)
    if not m: raise ValueError(f"not a #rrggbb colour: {colour}")
    parts = [int(m.group(1)[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    r, g, b = [p / 12.92 if p <= 0.04045 else ((p + 0.055) / 1.055) ** 2.4 for p in parts]
    return 0.2126 * r + 0.7152 * g + 0.0722 * b


def contrast(a, b):
    """WCAG 2.2, contrast ratio."""
    hi, lo = sorted((luminance(a), luminance(b)), reverse=True)
    return (hi + 0.05) / (lo + 0.05)


def sha(path): return hashlib.sha256(path.read_bytes()).hexdigest()


def style_contrast_check(root):
    errors, pairs = [], 0
    tokens = json.loads((root / "art-src/style/tokens.json").read_text(encoding="utf-8"))
    for name, d in tokens["directions"].items():
        if not d.get("text_pairs"): errors.append(f"{name}: no text pairs")
        for fg, bg in d.get("text_pairs", []):
            if fg not in d["colors"] or bg not in d["colors"]: errors.append(f"{name}: unknown colour in {fg} on {bg}"); continue
            ratio, pairs = contrast(d["colors"][fg], d["colors"][bg]), pairs + 1
            if ratio < LIMIT: errors.append(f"{name}: {fg} on {bg} is {ratio:.2f} to 1")
    measured = json.loads((root / "docs/style/contrast.json").read_text(encoding="utf-8"))["pictures"]
    for name in tokens["directions"]:
        for screen in tokens["screens"]:
            key = f"docs/style/{name}/{screen}.webp"
            m, picture = measured.get(key), root / key
            if not m or not picture.is_file(): errors.append(f"{key}: not there, or its text was never measured"); continue
            if m["sha256"] != sha(picture): errors.append(f"{key}: changed after its text was measured. Run art-src/style/render.sh")
            if m["texts"] < 1: errors.append(f"{key}: no text was measured")
            if m["lowest"] < LIMIT: errors.append(f"{key}: text at {m['lowest']} to 1: {m['lowest_text']}")
    if not pairs: errors.append("no colour pair was checked")
    return errors, pairs


def asset_records_complete(root):
    errors, count = [], 0
    for base in ("docs/style", "art-src/style"):
        for p in sorted((root / base).rglob("*")):
            if p.name == "asset.json":
                for f in json.loads(p.read_text(encoding="utf-8")).get("files", {}):
                    if not (p.parent / f).is_file(): errors.append(f"{p.relative_to(root)}: lists {f}, which is not there")
            if p.suffix.lower() not in PICTURES: continue
            name, record = p.relative_to(root), p.parent / "asset.json"
            count += 1
            if p.stat().st_size > MAX_KB * 1024: errors.append(f"{name}: over {MAX_KB} KB")
            if not record.is_file(): errors.append(f"{name}: no asset.json beside it"); continue
            r = json.loads(record.read_text(encoding="utf-8"))
            gone = [k for k in RECORD if not r.get(k)]
            if gone: errors.append(f"{record.relative_to(root)}: empty or missing: {', '.join(gone)}")
            if (r.get("files") or {}).get(p.name) != sha(p): errors.append(f"{name}: not in asset.json, or changed since")
    if not count: errors.append("no picture was found")
    return errors, count


if __name__ == "__main__":
    root, bad = Path(sys.argv[1] if len(sys.argv) > 1 else ".").resolve(), False
    for check in (style_contrast_check, asset_records_complete):
        errors, n = check(root)
        for e in errors: print("  problem:", e)
        print(f"{check.__name__}: " + (f"ok, {n} checked" if not errors else "FAILED"))
        bad = bad or bool(errors)
    sys.exit(1 if bad else 0)
