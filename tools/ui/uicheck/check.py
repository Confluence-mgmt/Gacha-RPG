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
    where: str = ""  # the capture, for example tall-normal


# rectangles are (left, top, right, bottom) from here on
def box(r): return (r[0], r[1], r[0] + r[2], r[1] + r[3])
def cut(a, b): return (max(a[0], b[0]), max(a[1], b[1]), min(a[2], b[2]), min(a[3], b[3]))
def there(a): return a[2] > a[0] and a[3] > a[1]
def meet(a, b): c = cut(a, b); return c[2] - c[0] > L.SLACK and c[3] - c[1] > L.SLACK
def inside(a, b, x=L.SLACK, y=L.SLACK): return a[0] >= b[0] - x and a[1] >= b[1] - y and a[2] <= b[2] + x and a[3] <= b[3] + y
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
        pics = [folder / n for n in ("picture.png", "bare.png")]
        for p in pics:
            if not p.is_file(): raise L.Bad(f"{p.name} is not there")
        try: pic, bare = map(M.open_rgb, pics)
        except OSError as e: raise L.Bad(f"a picture cannot be read: {e}") from None
        w, h = d["canvas"]; scale = pic.width / w
        if pic.size != bare.size: raise L.Bad(f"picture.png is {pic.size}, bare.png is {bare.size}")
        if scale < 1 or abs(pic.height - h * scale) > 2 or (size in L.PHONES and scale != 1):
            raise L.Bad(f"picture.png is {pic.width} x {pic.height}, that does not fit the canvas of {w:g} x {h:g}")
    except L.Bad as e: return [Fault("format", "layout.json", str(e))]

    faults = []
    if all(a == b for a, b in pic.getextrema()): return [Fault("picture", "picture.png", "the whole picture is one color: nothing was drawn")]
    all_e = [Element(raw, i) for i, raw in enumerate(d["elements"])]
    # behind a scrim nothing can be pressed or has to be read
    front = max((e.order for e in all_e if e.kind == "scrim" and inside((0, 0, w, h), e.shapes[0])), default=-1)
    live = [e for e in all_e if e.order > front and (e.seen or e.kind == "text" and not e.raw["lines"])]

    for e in all_e: faults += token_faults(e, tokens)
    for e in live:
        if e.kind == "text": faults += text_faults(e, live)
        if e.hit: faults += tap_faults(e)
        if e.kind in ("text", "box", "mark"): faults += safe_faults(e, box(d["safe"]))
    laps, unreadable = overlap_faults(live)
    faults += laps + hit_overlaps(live)
    faults = [f for f in faults if not excused(f)]
    # a text with one of these faults is red already, its contrast would be the same fault told twice
    unreadable |= {i for f in faults if f.check == "overlap" or f.check == "cut-off" and "sticks out" in f.say for i in (f.id, f.other)}
    before = len(faults)

    px = lambda r: tuple(v * scale for v in r)
    near = lambda e: e.raw["size"] * .6 + 8       # room for a shadow or a glow
    texts = [e for e in all_e if e.kind == "text"]
    n, at = M.changed_outside(pic, bare, [px((s[0] - near(e), s[1] - near(e), s[2] + near(e), s[3] + near(e))) for e in texts for s in e.seen])
    if n > 60 * scale * scale: faults.append(Fault("picture", "bare.png", f"picture.png and bare.png differ where no text is listed, somewhere in {at} (left, top, right, bottom, in pixels): a text is missing in layout.json, or the two were not taken at the same moment"))
    for e in live:
        if e.kind != "text" or e.id in unreadable or not e.seen: continue
        # a line that is half scrolled away is still measured, a sliver is not
        lines = [px((s[0], s[1], s[2] - s[0], s[3] - s[1])) for s in e.seen if s[3] - s[1] > .3 * e.raw["size"] and s[2] - s[0] > .3 * e.raw["size"] or not e.scroll]
        if not lines: continue
        r, wrong = M.text_contrast(pic, bare, lines, e.raw["size"] * scale, L.rgb(e.raw["color"]))
        if wrong == "color": faults.append(Fault("token", e.id, f"{e.name}: the letters in the picture are not in the color layout.json names, {e.raw['color']}"))
        elif wrong: faults.append(Fault("contrast", e.id, f"{e.name}: letters cannot be seen in the picture"))
        elif r < L.MIN_CONTRAST: faults.append(Fault("contrast", e.id, f"{e.name}: contrast {int(r * 100) / 100:.2f} to 1 at its weakest place, needs {L.MIN_CONTRAST}"))
    return faults[:before] + [f for f in faults[before:] if not excused(f)]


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
    return [Fault("tap", e.id, f"{e.name}: tap area {size_of(r)}, needs {L.MIN_TAP} x {L.MIN_TAP}")]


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


def overlap_faults(live):
    """Two things in one place. The second result: texts that cannot be measured because something lies on them."""
    things = sorted((e for e in live if e.kind in ("text", "box", "mark")), key=lambda e: (e.id.count("/"), e.order))
    by_id, out, told, unreadable = {e.id: e for e in live}, [], set(), set()
    for i, a in enumerate(things):
        for b in things[i + 1:]:
            if above(a.id, b.id) or above(b.id, a.id) or on_its_owner(a, b, by_id) or on_its_owner(b, a, by_id): continue
            low, top = (a, b) if a.order < b.order else (b, a)
            hits = [(x, y) for x in low.seen for y in top.seen if meet(x, y)]
            texts = low.kind == top.kind == "text"
            # drawn later and wholly on top of a larger thing: a layer, not a clash
            if not hits or not texts and low.kind != "text" and all(inside(y, x) for x, y in hits): continue
            unreadable |= {low.id, top.id} if texts else {low.id}
            up = lambda s: ["/".join(s.split("/")[:n]) for n in range(1, s.count("/") + 2)]
            if any(frozenset((x, y)) in told for x in up(a.id) for y in up(b.id)): continue
            told.add(frozenset((a.id, b.id)))
            c = cut(*hits[0])
            out.append(Fault("overlap", low.id, f"{top.name} lies on {low.name}, {size_of(c)} at {c[0]:.4g}, {c[1]:.4g}", top.id))
    return out, unreadable


def hit_overlaps(live):
    out, pressed = [], [e for e in live if e.hit and e.kind != "scrim"]
    for i, low in enumerate(pressed):
        for top in pressed[i + 1:]:        # in drawing order
            if above(low.id, top.id) or above(top.id, low.id) or not meet(low.hit, top.hit): continue
            if low.kind == "art": continue  # a figure or a background behind the buttons
            out.append(Fault("tap", low.id, f"the tap areas of {low.name} and {top.name} share {size_of(cut(low.hit, top.hit))}", top.id))
    return out


class Exceptions:
    """captures.json: which faults are allowed, and why"""
    FIELDS = {"check", "id", "with", "reason", "in"}

    def __init__(self, rows):
        if not isinstance(rows, list): raise L.Bad("captures.json: exceptions must be a list")
        for r in rows:
            if not isinstance(r, dict) or set(r) - self.FIELDS: raise L.Bad(f"captures.json: an exception has {', '.join(sorted(self.FIELDS))}, nothing else: {r}")
            if r.get("check") not in CHECKS: raise L.Bad(f"captures.json: check must be one of {', '.join(CHECKS)}: {r}")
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
            elif "with" in r or not self.fit(r["id"], f.id): continue
            self.used.add(i); return True
        return False

    def unused(self): return [r for i, r in enumerate(self.rows) if i not in self.used]


def read_screen(folder):
    d = L.read_json(folder / "captures.json")
    if not isinstance(d, dict) or set(d) - {"screen", "tokens", "exceptions"} or not L.is_word(d.get("screen")) or not L.is_word(d.get("tokens")):
        raise L.Bad("captures.json has screen and tokens, and may have exceptions. Nothing else")
    return d["screen"], L.read_tokens(folder / d["tokens"]), Exceptions(d.get("exceptions", []))


def check_capture(folder):
    """One capture alone, while a screen is being built"""
    size, _, state = folder.name.partition("-")
    if size not in L.SIZES or state not in L.STATES: return [Fault("format", folder.name, "the folder must be named size-state, for example tall-normal", where=folder.name)]
    try: _, tokens, ex = read_screen(folder.parent)
    except L.Bad as e: return [Fault("format", "captures.json", str(e), where=folder.name)]
    faults = measure(folder, size, tokens, lambda f: ex.covers(f, folder.name))
    for f in faults: f.where = folder.name
    return faults


def check_screen(folder):
    """A whole screen: every size in every state"""
    try: _, tokens, ex = read_screen(folder)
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
