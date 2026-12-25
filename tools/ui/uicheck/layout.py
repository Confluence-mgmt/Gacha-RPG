"""The capture format and the limits. README.md describes it, tests/test_ui.py holds the two together."""
import json, math, re

VERSION = 1
SIZES = ("small", "tall", "tablet")
STATES = ("normal", "loading", "empty", "error", "locked")      # spec 14.2
PHONES = {"small": (1080, 1920), "tall": (1080, 2340)}
TABLET_WIDTH, TABLET_SHAPE = (1080, 1440), (0.6, 0.8)           # canvas units; width / height, from 10:16 to 3:4 and a bit
TALL_INSET = (100, 60)   # a tall phone has a cutout and a home bar: at least this much, top and bottom, is not safe

MIN_TEXT = 30            # design add-on 4.3
MIN_CONTRAST = 4.5       # design add-on 12, WCAG 2.2 success criterion 1.4.3
MIN_TAP = 124            # design add-on 4.3, Apple Human Interface Guidelines: 44 points
SLACK = 2                # canvas units that may touch, for rounding

KINDS = ("text", "box", "mark", "art", "scrim")
ELEMENT = {"id", "kind", "rect", "hit", "part", "color", "tokens", "clip", "scroll", "text", "size", "font", "lines", "cut"}
TEXT_ONLY = {"text", "size", "font", "lines", "cut"}
TOP = {"version", "canvas", "safe", "elements"}
# design add-on 4.4. The first group must have a hit area, also when it is disabled: a tap then says why.
PRESSED = {"main-button", "second-button", "danger-button", "icon-button", "tab"}
PARTS = PRESSED | {
    "panel", "pop-up", "bottom-bar", "top-bar", "unit-card-small", "unit-card-medium", "unit-card-battle", "item-card",
    "currency-chip", "progress-ring", "progress-bar", "star-row", "element-badge", "timer-flag", "banner-card", "list-row",
    "slider", "switch", "toast", "empty-state", "speech-box", "sticker", "number-roller"}


class Bad(Exception):
    """The files cannot be measured at all."""


def read_json(path):
    try: return json.loads(path.read_text(encoding="utf-8-sig"))
    except FileNotFoundError: raise Bad(f"{path.name} is not there") from None
    except (ValueError, UnicodeDecodeError) as e: raise Bad(f"{path.name} is not JSON: {e}") from None


def is_num(v): return isinstance(v, (int, float)) and not isinstance(v, bool) and math.isfinite(v)
def is_rect(v): return isinstance(v, list) and len(v) == 4 and all(map(is_num, v)) and v[2] > 0 and v[3] > 0
def is_word(v): return isinstance(v, str) and bool(v.strip())
def rgb(s): return tuple(int(s[i:i + 2], 16) for i in (1, 3, 5))
def is_color(v): return isinstance(v, str) and re.fullmatch(r"#[0-9A-Fa-f]{6}", v) is not None


def read_layout(path, size):
    """The checked content of a layout.json, or Bad with everything that is wrong in it."""
    d = read_json(path)
    if not isinstance(d, dict): raise Bad("layout.json is not an object")
    bad = []
    if d.get("version") != VERSION: bad.append(f"version must be {VERSION}")
    bad += [f"unknown field {k}" for k in sorted(set(d) - TOP)]
    canvas, safe, elements = d.get("canvas"), d.get("safe"), d.get("elements")
    if not (isinstance(canvas, list) and len(canvas) == 2 and all(is_num(v) and v > 0 for v in canvas)):
        bad.append("canvas must be [width, height]"); canvas = None
    elif size in PHONES and tuple(canvas) != PHONES[size]:
        bad.append(f"canvas of {size} must be {PHONES[size][0]} x {PHONES[size][1]}, is {canvas[0]:g} x {canvas[1]:g}")
    elif size == "tablet" and not (TABLET_WIDTH[0] <= canvas[0] <= TABLET_WIDTH[1] and TABLET_SHAPE[0] <= canvas[0] / canvas[1] <= TABLET_SHAPE[1]):
        bad.append(f"canvas {canvas[0]:g} x {canvas[1]:g} is no tablet: {TABLET_WIDTH[0]} to {TABLET_WIDTH[1]} wide, width / height {TABLET_SHAPE[0]} to {TABLET_SHAPE[1]}")
    if not is_rect(safe): bad.append("safe must be [x, y, width, height]")
    elif canvas:
        if safe[0] < 0 or safe[1] < 0 or safe[0] + safe[2] > canvas[0] + .01 or safe[1] + safe[3] > canvas[1] + .01: bad.append("safe is larger than the canvas")
        elif size == "tall" and (safe[1] < TALL_INSET[0] or canvas[1] - safe[1] - safe[3] < TALL_INSET[1]):
            bad.append(f"safe leaves no room for the cutout and the home bar of a tall phone: at least {TALL_INSET[0]} at the top and {TALL_INSET[1]} at the bottom")
    if not isinstance(elements, list) or not elements: bad.append("elements is empty"); elements = []
    seen = set()
    for i, e in enumerate(elements):
        if not isinstance(e, dict): bad.append(f"element {i} is not an object"); continue
        name = e.get("id")
        if not is_word(name): bad.append(f"element {i} has no id"); continue
        if name in seen: bad.append(f"{name}: two elements have this id")
        seen.add(name)
        bad += [f"{name}: {w}" for w in element_faults(e, canvas)]
    if bad: raise Bad("; ".join(bad))
    return d


def element_faults(e, canvas):
    kind = e.get("kind")
    if kind not in KINDS: return [f"kind must be one of {', '.join(KINDS)}"]
    bad = [f"unknown field {k}" for k in sorted(set(e) - ELEMENT)]
    if not is_rect(e.get("rect")): bad.append("rect must be [x, y, width, height]")
    bad += [f"{k} must be [x, y, width, height]" for k in ("hit", "clip") if k in e and not is_rect(e[k])]
    if "part" in e and e["part"] not in PARTS: bad.append(f"part {e['part']!r} is not in the list of parts")
    if e.get("part") in PRESSED and "hit" not in e: bad.append(f"a {e['part']} without a hit area")
    if "color" in e and not is_color(e["color"]): bad.append("color must be #RRGGBB")
    if "scroll" in e and ("clip" not in e or e["scroll"] not in ("x", "y", "xy")): bad.append("scroll is x, y or xy, and needs clip")
    if "tokens" in e and not (isinstance(e["tokens"], dict) and all(k in ("color", "size", "font") and is_word(v) for k, v in e["tokens"].items())):
        bad.append("tokens may name color, size and font")
    if kind != "text": return bad + [f"{k} is only for kind text" for k in sorted(TEXT_ONLY & set(e))]
    if not is_word(e.get("text")): bad.append("text is empty")
    if not (is_num(e.get("size")) and e["size"] > 0): bad.append("size is missing")
    if not is_word(e.get("font")): bad.append("font is missing")
    if "color" not in e: bad.append("color is missing")
    if not isinstance(e.get("lines"), list) or not all(map(is_rect, e["lines"])): bad.append("lines must be a list of [x, y, width, height]")
    if not isinstance(e.get("cut", False), bool): bad.append("cut must be true or false")
    return bad


def read_tokens(path):
    """W3C Design Tokens Format 2025.10, the three types a layout can name. {path: (type, value)}"""
    root, out = read_json(path), {}

    def walk(node, name, kind):
        if not isinstance(node, dict): return
        kind = node.get("$type", kind)
        if "$value" in node: out[name] = (kind, node["$value"]); return
        for k, v in node.items():
            if not k.startswith("$"): walk(v, f"{name}.{k}".lstrip("."), kind)

    def follow(name, seen=()):
        kind, v = out[name]
        m = re.fullmatch(r"\{([^{}]+)\}", v) if isinstance(v, str) else None
        if not m: return kind, v
        if m[1] not in out or m[1] in seen: raise Bad(f"{path.name}: {name} points to {m[1]}, which is not there")
        k, v = follow(m[1], (*seen, name)); return kind or k, v

    walk(root, "", None)
    tokens = {}
    for name in out:
        kind, v = follow(name)
        try:
            if kind == "color": v = "#%02x%02x%02x" % (rgb(v["hex"]) if "hex" in v else tuple(round(c * 255) for c in v["components"]))
            elif kind == "dimension":
                if v["unit"] != "px": raise ValueError
                v = float(v["value"])
            elif kind == "fontFamily": v = v if isinstance(v, str) else v[0]
            else: continue
        except (KeyError, TypeError, ValueError, IndexError): raise Bad(f"{path.name}: {name} is not a valid {kind}") from None
        tokens[name] = (kind, v)
    if not tokens: raise Bad(f"{path.name} holds no color, dimension or fontFamily")
    return tokens
