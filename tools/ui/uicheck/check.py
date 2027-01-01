"""Measures one capture, or a screen with all its captures."""
import hashlib, os, re
from concurrent.futures import ThreadPoolExecutor
from dataclasses import dataclass

from . import layout as L
from . import measure as M

CHECKS = ("missing", "text-size", "contrast", "tap", "safe-area", "overlap", "cut-off", "token")    # what an exception can name


@dataclass
class Fault:
    check: str       # one of CHECKS, or "format" / "picture": these two have no exceptions
    id: str
    say: str
    other: str = ""  # the second element of an overlap
    value: float = 0 # what was measured, for tap and contrast
    where: str = ""  # the capture, for example tall-normal


# rectangles are (left, top, right, bottom) from here on
def box(r): return (r[0], r[1], r[0] + r[2], r[1] + r[3])
def cut(a, b): return (max(a[0], b[0]), max(a[1], b[1]), min(a[2], b[2]), min(a[3], b[3]))
def there(a): return a[2] > a[0] and a[3] > a[1]
def meet(a, b): c = cut(a, b); return c[2] - c[0] > L.SLACK and c[3] - c[1] > L.SLACK
def inside(a, b, x=L.SLACK, y=L.SLACK): return a[0] >= b[0] - x and a[1] >= b[1] - y and a[2] <= b[2] + x and a[3] <= b[3] + y
def equal(a, b): return a.kind != "text" != b.kind and inside(a.shapes[0], b.shapes[0]) and inside(b.shapes[0], a.shapes[0])
def area(r): return (r[2] - r[0]) * (r[3] - r[1])
def above(a, b): return b.startswith(a + "/")          # is a the parent of b, or its parent
def size_of(r): return f"{r[2] - r[0]:.4g} x {r[3] - r[1]:.4g}"


class Element:
    def __init__(self, raw, order):
        self.raw, self.order, self.id, self.kind = raw, order, raw["id"], raw["kind"]
        self.clip, self.scroll = box(raw["clip"]) if "clip" in raw else None, raw.get("scroll", "")
        self.shapes = [box(r) for r in (raw["lines"] if self.kind == "text" else [raw["rect"]])]
        self.seen = [s for s in map(self.visible, self.shapes) if there(s)]
        self.hit = self.visible(box(raw["hit"])) if "hit" in raw else None
        if self.hit and not there(self.hit): self.hit = None
        # where scrolling does not bring it back, a text behind a mask is lost, not away
        self.lost = self.kind == "text" and (not raw["lines"] or bool(self.clip) and not all(there(cut(s, self.scroll_free(s, self.clip))) for s in self.shapes))
        self.name = self.id + (f' "{raw["text"][:40]}"' if self.kind == "text" else "")

    def visible(self, r): return cut(r, self.clip) if self.clip else r

    def scroll_free(self, r, frame):
        """frame made endless in the direction this element scrolls"""
        far = 1e9
        return (-far if "x" in self.scroll else frame[0], -far if "y" in self.scroll else frame[1],
                far if "x" in self.scroll else frame[2], far if "y" in self.scroll else frame[3])


def measure(folder, size, tokens, excused):
    """All faults of one capture folder. excused(fault) is asked for each, so that it can count what was used."""
    try:
        d = L.read_layout(folder / "layout.json", size)
        for n in L.PICTURES:
            try: data = (folder / n).read_bytes()
            except FileNotFoundError: raise L.Bad(f"{n} is not there") from None
            except OSError as e: raise L.Bad(f"{n} cannot be read: {e.strerror}") from None
            if hashlib.sha256(data).hexdigest() != d["sha256"][n]: raise L.Bad(f"{n} is not the picture this layout.json was written for: its SHA-256 is another one")
        try: pic, bare = (M.open_rgb(folder / n) for n in L.PICTURES)
        except Exception as e: raise L.Bad(f"a picture cannot be read: {type(e).__name__} {e}") from None      # Pillow raises many kinds
        w, h = d["canvas"]; scale = pic.width / w
        if pic.size != bare.size: raise L.Bad(f"picture.png is {pic.width} x {pic.height}, bare.png is {bare.width} x {bare.height}")
        if scale < 1 or abs(pic.height - h * scale) > 2 or (size in L.PHONES and scale != 1):
            raise L.Bad(f"picture.png is {pic.width} x {pic.height}, that does not fit the canvas of {w:g} x {h:g}")
        all_e = [Element(raw, i) for i, raw in enumerate(d["elements"])]
        # behind a scrim nothing can be pressed or has to be read
        front = max((e.order for e in all_e if e.kind == "scrim"), default=-1)
        live = [e for e in all_e if e.order > front and (e.seen or e.lost)]
        if not any(e.kind in ("text", "box", "mark") for e in live): raise L.Bad("nothing is left to check: no text, box or mark" + (" after the scrim" if front >= 0 else ""))
    except L.Bad as e: return [Fault("format", "layout.json", str(e))]

    faults = []
    flat = lambda im: all(a == b for a, b in im.getextrema())        # a few pixels first: mostly they are the answer already
    if flat(pic.resize((60, 120), 0)) and flat(pic): return [Fault("picture", "picture.png", "the whole picture is one color: nothing was drawn")]
    for e in all_e: faults += token_faults(e, tokens)
    for e in live:
        if e.kind == "text": faults += text_faults(e, live)
        if e.hit: faults += tap_faults(e)
        if e.kind in ("text", "box", "mark"): faults += safe_faults(e, box(d["safe"]))
    faults = [f for f in faults + hit_overlaps(live) if not excused(f)]
    faults += [f for f in box_faults(live, bare, scale, tokens) if not excused(f)]
    laps, unreadable = overlap_faults(live, excused)
    faults += laps
    # a text with one of these faults is red already, its contrast would be the same fault told twice
    unreadable |= {i for f in faults if f.check == "overlap" or f.check == "cut-off" and "sticks out" in f.say for i in (f.id, f.other)}

    px = lambda r: tuple(v * scale for v in r)
    near = lambda e: e.raw["size"] * .6 + 8       # room for a shadow or a glow
    texts = [e for e in all_e if e.kind == "text"]
    n, at = M.changed_outside(pic, bare, [px((s[0] - near(e), s[1] - near(e), s[2] + near(e), s[3] + near(e))) for e in texts for s in e.seen])
    if n > 60 * scale * scale: faults.append(Fault("picture", "bare.png", f"picture.png and bare.png differ where no text is listed, somewhere in {at} (left, top, right, bottom, in pixels): a text is missing in layout.json, or the two were not taken at the same moment"))
    all_lines = [(px(r), e.raw["size"] * scale) for e in texts for r in e.seen]
    for e in live:
        if e.kind != "text" or e.id in unreadable or not e.seen: continue
        f = contrast_fault(e, pic, bare, scale)
        if f and not excused(f): faults.append(f)
        elif not f or f.value: faults += ink_faults(e, pic, bare, scale, all_lines)
    return faults


def contrast_fault(e, pic, bare, scale):
    size, color = e.raw["size"], L.rgb(e.raw["color"])
    # a line that is half scrolled away is still measured, a sliver is not
    lines = [[v * scale for v in (s[0], s[1], s[2] - s[0], s[3] - s[1])] for s in e.seen if not e.scroll or s[3] - s[1] > .3 * size and s[2] - s[0] > .3 * size]
    if not lines: return None
    r, wrong = M.text_contrast(pic, bare, lines, size * scale, color, e.raw["text"])
    if wrong == "color": return Fault("token", e.id, f"{e.name}: the letters in the picture are not in the color layout.json names, {e.raw['color']}")
    if wrong: return Fault("contrast", e.id, f"{e.name}: letters cannot be seen in the picture")
    if r < L.MIN_CONTRAST: return Fault("contrast", e.id, f"{e.name}: contrast {int(r * 100) / 100:.2f} to 1 at its weakest place, needs {L.MIN_CONTRAST}", value=r)


def ink_faults(e, pic, bare, scale, all_lines):
    """The file against the picture: are the letters where lines says, and as large as size says?"""
    size, slack = e.raw["size"], max(4, .06 * e.raw["size"])
    show = lambda r: ", ".join(f"{v:.4g}" for v in r)
    if any(c.isupper() or c.isdigit() for c in e.raw["text"]):
        rows = e.raw["text"].split("\n")
        tall = [s for s, row in zip(e.shapes, rows) if any(c.isupper() or c.isdigit() for c in row)] if len(rows) == len(e.shapes) else [max(e.shapes, key=lambda s: s[3] - s[1])]
        for s in tall:
            if s[3] - s[1] < .55 * size: return [Fault("picture", e.id, f"{e.name}: a line {s[3] - s[1]:.3g} high is too low for a size of {size:.4g}: capitals and digits are more than half as high as their size")]
    for whole in e.shapes:
        line = e.visible(whole)
        if not there(line) or min(line[2] - line[0], line[3] - line[1]) < min(size * .3, whole[3] - whole[1]): continue
        px = tuple(v * scale for v in line)
        found = M.ink(pic, bare, px, [o for o in all_lines if o[0] != px], size * scale, L.rgb(e.raw["color"]), slack * scale)
        if not found: continue
        r, more = [v / scale for v in found[0]], found[1] / scale
        out = [line[0] - r[0], line[1] - r[1], r[2] - line[2], r[3] - line[3]]       # how far the letters go over the line, on each side
        whole_seen = all(abs(a - b) <= 1 for a, b in zip(line, whole)) and line[0] >= 0 and line[1] >= 0 and line[2] * scale <= pic.width and line[3] * scale <= pic.height
        if max(out) > slack + more or whole_seen and min(out) < -slack:
            return [Fault("picture", e.id, f"{e.name}: layout.json has a line at {show(line)}, but the letters fill {show(r)} (left, top, right, bottom). Something lies on them, or the layout is wrong")]
    return []


def token_faults(e, tokens):
    raw, out = e.raw, []
    for what, kind in (("color", "color"), ("size", "dimension"), ("font", "fontFamily")):
        if what not in raw: continue
        value, name = raw[what], raw.get("tokens", {}).get(what)
        shown = f"{what} {value:g} px" if what == "size" else f"{what} {value}"
        if name is None: out.append(f"{shown} is no token"); continue
        if tokens.get(name, ("",))[0] != kind: out.append(f"{shown} names {name}, which is no {what} token"); continue
        want = tokens[name][1]
        same = (max(abs(a - b) for a, b in zip(L.rgb(value), L.rgb(want))) <= 1 if what == "color"     # 1: rounding of a float color
                else abs(value - want) <= .05 if what == "size" else value == want)
        if not same: out.append(f"{shown} is not {name}, which is {want if what != 'size' else f'{want:g} px'}")
    return [Fault("token", e.id, f"{e.name}: {s}") for s in out]


def box_faults(live, bare, scale, tokens):
    """The color of a box against the picture. Art says nothing about its color, letters are not in bare.png"""
    out, by_id = [], {e.id: e for e in live}
    px = lambda r: tuple(v * scale for v in r)
    colors = {L.rgb(v) for kind, v in tokens.values() if kind == "color"}
    for e in live:
        if e.kind not in ("box", "mark"): continue
        # a veil: art much larger than the box and all over it, such as a dark rim of the screen. It hides nothing, but it changes the colors a bit
        later = [o for o in live if o.order > e.order and o.seen and o.kind != "text"]
        veil = [o for o in later if o.kind == "art" and not above(e.id, o.id) and inside(e.seen[0], o.seen[0]) and area(o.seen[0]) > 1.5 * area(e.seen[0])]
        over = [px(o.seen[0]) for o in later if o not in veil]
        up = [by_id.get(e.id[:i]) for i, c in enumerate(e.id) if c == "/"]
        color = L.rgb(e.raw["color"]) if "color" in e.raw else None
        # the last bit of a row at the end of its list: what is painted on it lies further down, and the player pushes it in. With a third of it there, it has to look painted
        if color is None and e.scroll and area(e.seen[0]) < .3 * area(e.shapes[0]): continue
        # art that reaches out over the edge of the plate may be a light or a shadow. A picture on a card lies within it, or is its own
        soft = [px(o.seen[0]) for o in later if o.kind == "art" and o not in veil and not above(e.id, o.id) and not inside(o.seen[0], e.seen[0])]
        wrong = M.surface(bare, px(e.seen[0]), over, [L.rgb(o.raw["color"]) for o in up if o and "color" in o.raw and o.kind != "text"], color, colors - {color}, M.OFF if veil else M.NEAR, soft)
        if wrong: out.append(Fault("token", e.id, f"{e.name} {wrong}"))
    return out


def text_faults(e, live):
    raw, out, size = e.raw, [], e.raw["size"]
    if size < L.MIN_TEXT - .05: out.append(Fault("text-size", e.id, f"{e.name}: {size:.4g} px, needs {L.MIN_TEXT}"))
    # a tail of a g below its box is still drawn, half a line is not
    down = max(L.SLACK, size * .25)
    holder = max((o for o in live if o.kind in ("box", "mark") and above(o.id, e.id)), key=lambda o: len(o.id), default=None)
    why = None
    if raw.get("cut") or not raw["lines"]: why = "is cut short"
    elif not all(inside(s, box(raw["rect"]), y=down) for s in e.shapes): why = "is larger than its own box"
    elif e.clip and not all(inside(s, e.scroll_free(s, e.clip), y=down) for s in e.shapes): why = "is cut off by the mask around it"
    elif holder and any(meet(s, h) and not inside(s, h, y=down) for s in e.seen for h in holder.shapes): why = f"sticks out of {holder.id}"
    if why: out.append(Fault("cut-off", e.id, f"{e.name} {why}"))
    return out


def tap_faults(e):
    r = box(e.raw["hit"])
    if e.clip: r = cut(r, e.scroll_free(r, e.clip))      # scrolled half away is fine, masked is smaller
    if min(r[2] - r[0], r[3] - r[1]) >= L.MIN_TAP - .5: return []
    return [Fault("tap", e.id, f"{e.name}: tap area {size_of(r)}, needs {L.MIN_TAP} x {L.MIN_TAP}", value=min(r[2] - r[0], r[3] - r[1]))]


def safe_faults(e, safe):
    for r in [*e.seen, *([e.hit] if e.hit else [])]:
        if not inside(r, e.scroll_free(r, safe)):
            return [Fault("safe-area", e.id, f"{e.name}: {', '.join(f'{v:.4g}' for v in r)} (left, top, right, bottom) leaves the safe area {', '.join(f'{v:.4g}' for v in safe)}")]
    return []


def on_its_owner(m, o, by_id):
    """m belongs to a mark, and o is a box of what the mark sits on"""
    if o.kind != "box": return False
    parts = m.id.split("/")
    for i in range(2, len(parts) + 1):
        e = by_id.get("/".join(parts[:i]))
        if e and e.kind == "mark": return above("/".join(parts[:i - 1]), o.id)
    return False


def floats(low, top):
    """A button that stands over the end of a list: the player pushes the row out from under it. Only in the lowest fifth of what is seen of the list."""
    return "y" in low.scroll and not top.scroll and low.order < top.order and all(s[1] >= low.clip[3] - .2 * (low.clip[3] - low.clip[1]) for s in top.seen)


def overlap_faults(live, excused):
    """Two things in one place, without what is allowed. The second result: texts that cannot be measured because something lies on them.
    When two parents are told, their children are not told again. An allowed overlap of parents says nothing about the children."""
    things = sorted((e for e in live if e.kind in ("text", "box", "mark")), key=lambda e: (e.id.count("/"), e.order))
    by_id, out, told, unreadable = {e.id: e for e in live}, [], set(), set()
    for i, a in enumerate(things):
        for b in things[i + 1:]:
            if above(a.id, b.id) or above(b.id, a.id) or on_its_owner(a, b, by_id) or on_its_owner(b, a, by_id): continue
            low, top = (a, b) if a.order < b.order else (b, a)
            hits = [(x, y) for x in low.seen for y in top.seen if meet(x, y)]
            texts = low.kind == top.kind == "text"
            # drawn later and wholly on top of a larger thing: a layer, not a clash. Two of one size are a clash: the lower one is never seen
            if not hits or not texts and low.kind != "text" and all(inside(y, x) for x, y in hits) and not equal(low, top): continue
            unreadable.add(low.id)
            if floats(low, top): continue
            up = lambda s: ["/".join(s.split("/")[:n]) for n in range(1, s.count("/") + 2)]
            if not texts and any(frozenset((x, y)) in told for x in up(a.id) for y in up(b.id)): continue
            c = cut(*hits[0])
            f = Fault("overlap", low.id, f"{top.name} lies on {low.name}, {size_of(c)} at {c[0]:.4g}, {c[1]:.4g}", top.id)
            if excused(f): continue
            told.add(frozenset((a.id, b.id))); out.append(f)
    return out, unreadable


def hit_overlaps(live):
    out, pressed = [], [e for e in live if e.hit and e.kind != "scrim"]
    for i, low in enumerate(pressed):
        for top in pressed[i + 1:]:        # in drawing order
            if above(low.id, top.id) or above(top.id, low.id) or not meet(low.hit, top.hit): continue
            if low.kind == "art" or floats(low, top): continue  # a figure or a background behind the buttons
            out.append(Fault("tap", low.id, f"the tap areas of {low.name} and {top.name} share {size_of(cut(low.hit, top.hit))}", top.id))
    return out


class Exceptions:
    """captures.json: which faults are allowed, and why"""
    FIELDS = {"check", "id", "with", "reason", "in", "least"}
    LIMIT = {"tap": L.MIN_TAP, "contrast": L.MIN_CONTRAST}

    def __init__(self, rows):
        if not isinstance(rows, list): raise L.Bad("captures.json: exceptions must be a list")
        for r in rows:
            if not isinstance(r, dict) or set(r) - self.FIELDS: raise L.Bad(f"captures.json: an exception has {', '.join(sorted(self.FIELDS))}, nothing else: {r}")
            if r.get("check") not in CHECKS: raise L.Bad(f"captures.json: check must be one of {', '.join(CHECKS)}: {r}")
            check, two = r["check"], "with" in r
            if two != (check == "overlap") and not (two and check == "tap"): raise L.Bad(f"captures.json: with names the second element of an overlap or of two tap areas, and is needed there: {r}")
            if check in self.LIMIT and not two:
                low = 1 if check == "contrast" else 0
                if not L.is_num(r.get("least")) or not low < r["least"] < self.LIMIT[check]: raise L.Bad(f"captures.json: least must say the lowest value that is allowed, over {low} and under {self.LIMIT[check]}: {r}")
            elif "least" in r: raise L.Bad(f"captures.json: least is only for the size of a tap area and for contrast: {r}")
            if check == "missing" and not re.fullmatch(rf"(\*|{'|'.join(L.SIZES)})-({'|'.join(s for s in L.STATES if s != 'normal')})", str(r.get("id"))):
                raise L.Bad(f"captures.json: missing names one state (*-locked) or one capture (tall-locked), and never normal: {r}")
            if not L.is_word(r.get("id")) or not r["id"].strip("*/ "): raise L.Bad(f"captures.json: an exception must name an element: {r}")
            if "with" in r and not L.is_word(r["with"]) or "in" in r and not L.is_word(r["in"]): raise L.Bad(f"captures.json: with and in are names: {r}")
            if not isinstance(r.get("reason"), str) or len(r["reason"].split()) < 3: raise L.Bad(f"captures.json: an exception needs a reason, at least three words: {r}")
        self.rows, self.used = rows, set()

    @staticmethod
    def fit(pattern, name): return re.fullmatch(".*".join(map(re.escape, pattern.split("*"))), name) is not None

    def covers(self, f, where):
        for i, r in enumerate(self.rows):
            if r["check"] != f.check or not self.fit(r.get("in", "*"), where): continue
            if f.other:     # two elements: both must be named, in any order
                if "with" not in r or not any(self.fit(r["id"], a) and self.fit(r["with"], b) for a, b in ((f.id, f.other), (f.other, f.id))): continue
            elif "with" in r or not self.fit(r["id"], f.id) or f.value < r.get("least", 0) - .005: continue
            self.used.add(i); return True
        return False

    def unused(self): return [r for i, r in enumerate(self.rows) if i not in self.used]


def read_screen(folder):
    d = L.read_json(folder / "captures.json")
    if not isinstance(d, dict) or set(d) - {"screen", "tokens", "exceptions"} or not L.is_word(d.get("screen")) or not L.is_word(d.get("tokens")):
        raise L.Bad("captures.json has screen and tokens, and may have exceptions. Nothing else")
    try: tokens = L.read_tokens(folder / d["tokens"])
    except ValueError as e: raise L.Bad(f"captures.json: tokens is no path: {e}") from None
    return tokens, Exceptions(d.get("exceptions", []))


def check_capture(folder):
    """One capture alone, while a screen is being built"""
    size, _, state = folder.name.partition("-")
    if size not in L.SIZES or state not in L.STATES: return [Fault("format", folder.name, "the folder must be named size-state, for example tall-normal", where=folder.name)]
    try: tokens, ex = read_screen(folder.parent)
    except L.Bad as e: return [Fault("format", "captures.json", str(e), where=folder.name)]
    faults = measure(folder, size, tokens, lambda f: ex.covers(f, folder.name))
    for f in faults: f.where = folder.name
    return faults


def check_screen(folder):
    """A whole screen: every size in every state"""
    try: tokens, ex = read_screen(folder)
    except L.Bad as e: return [Fault("format", "captures.json", str(e))]
    faults, same = [], {}
    wanted = [f"{z}-{s}" for z in L.SIZES for s in L.STATES]
    one = lambda name: measure(folder / name, name.partition("-")[0], tokens, lambda f: ex.covers(f, name)) if (folder / name).is_dir() else []
    with ThreadPoolExecutor(min(4, os.cpu_count() or 1)) as pool: results = list(pool.map(one, wanted))
    for name, found in zip(wanted, results):
        sub = folder / name
        if not sub.is_dir():
            f = Fault("missing", name, "this capture is missing", where=name)
            if not ex.covers(f, name): faults.append(f)
            continue
        for f in found: f.where = name
        faults += found
        if (sub / "picture.png").is_file():
            key = hashlib.sha256((sub / "picture.png").read_bytes()).hexdigest()
            if key in same: faults.append(Fault("picture", "picture.png", f"the very same picture as {same[key]}: this state was not captured", where=name))
            same.setdefault(key, name)
    for sub in sorted(folder.iterdir()):
        if sub.is_dir() and sub.name not in (*wanted, "clip"): faults.append(Fault("format", sub.name, "not a size-state folder", where=sub.name))
    if not any(f.check in ("format", "missing") for f in faults):
        faults += [Fault("format", "captures.json", f"this exception is not needed, take it out: {r['check']} {r['id']}") for r in ex.unused()]
    return faults
