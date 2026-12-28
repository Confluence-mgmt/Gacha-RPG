"""The rules of the app's reader (client/Assets/Game/Motion/Logic/MotionSheets.cs), asked here before anything is written: a motion.json that the
app would refuse never leaves the packer. The same words, too. Whoever changes a rule changes it on both sides and adds a line to tests/broken.json here."""
import re

from .settings import SETTINGS, InputError

ABILITIES = ("basic", "skill", "arts", "true_arts", "super_arts")
ACTIONS = (*ABILITIES, "hit", "victory", "ko")
EFFECTS = ("slash_a", "slash_b", "burst", "pillar", "comet", "crack", "aura", "gather", "glint", "ring", "rays", "embers", "rocks", "dust", "cone", "crater", "towers", "cut")
ENEMY = ("stand", "struck", "sink", "hurt", "knee")
ORIGINS, LAYERS, STATES = ("enemy", "hero", "weapon", "field"), ("back", "floor", "under", "mid", "over"), ("whole", "breaking", "freed")
SHOWCASES = dict(arts="arts", true="true_arts", super="super_arts")
LEAD = .07  # so long before its moment a line may begin (LEAD in tools/motion/links.py)
MOST = 100_000  # longer or farther than anything on a field
KEYS = dict(
    file="unit pixel drawings actions", drawing="pictures fps breaking breaking_fps freed freed_fps guard tip",
    action="for length start tail hits gives showcase body effects enemy lean camera dark flood weapon", showcase="kind layers",
    body="at pose way up go ease look ghosts smear mirror rot punch stiff swings shade behind",
    effect="at hit gives what from layer x y x1 y1 w for rot flip tone color hot alpha thin slim flat thick tall size grow n seed reach up wide spread ang g",
    enemy="at hit pose for", lean="at hit rot x sink for", camera="at hit zoom from x y go for back", veil="at hit much color in for out", weapon="at state")
KEYS = {k: tuple(v.split()) for k, v in KEYS.items()}


def say(v): return f"{v:.3f}".rstrip("0").rstrip(".")


def is_number(v): return type(v) in (int, float) and abs(v) <= MOST  # neither NaN nor endless


class Row:
    """One object of the file, and where it stands."""
    def __init__(self, value, where):
        self.where = where
        if not isinstance(value, dict): raise InputError(f"{where}: must be an object")
        self.row = value

    def fault(self, what): return InputError(f"{self.where}: {what}")

    def __contains__(self, name): return name in self.row

    def knows(self, keys):
        for k in self.row:
            if k not in keys: raise self.fault(f"nobody knows '{k}'. Known: {', '.join(keys)}")

    def get(self, name):
        if name not in self.row: raise self.fault(f"'{name}' is missing")
        return self.row[name]

    def object(self, name): return Row(self.get(name), f"{self.where}, {name}")

    def items(self, name):
        found = self.get(name)
        if not isinstance(found, list): raise self.fault(f"'{name}' must be a list")
        return found

    def list(self, name): return [Row(v, f"{self.where}, {name} {i}") for i, v in enumerate(self.items(name), 1)] if name in self else []

    def text(self, name):
        found = self.get(name)
        if not isinstance(found, str) or not found: raise self.fault(f"'{name}' must be a text")
        return found

    def texts(self, name):
        found = self.items(name)
        if not found or not all(isinstance(t, str) and t for t in found): raise self.fault(f"'{name}' must be a list of texts, with one at least")
        return found

    def word(self, name, known):
        found = self.get(name)
        if not isinstance(found, str): raise self.fault(f"'{name}' must be a text")
        if found not in known: raise self.fault(f"nobody knows the {name} '{found}'. Known: {', '.join(known)}")
        return found

    def flag(self, name):
        if name in self and type(self.row[name]) is not bool: raise self.fault(f"'{name}' must be true or false")
        return self.row.get(name, False)

    def number(self, name, least=None):
        found = self.get(name)
        if not is_number(found): raise self.fault(f"'{name}' must be a number")
        if least is not None and found < least: raise self.fault(f"'{name}' is {say(found)}, and must be {say(least)} or more")
        return found

    def numbers(self, name):
        found = self.items(name)
        if not all(is_number(v) for v in found): raise self.fault(f"'{name}' must be a list of numbers")
        return found

    def maybe(self, *names):
        for n in names:
            if n in self: self.number(n)

    def whole(self, name, least, most):
        found = self.number(name)
        if found != int(found) or not least <= found <= most: raise self.fault(f"'{name}' must be a whole number from {least} to {most}")

    def color(self):
        found = self.text("color")
        if not re.fullmatch(r"#[0-9a-fA-F]{6}", found): raise self.fault(f"'{found}' is no color. It must look like #ff8a2c")


def check(doc, name):
    """Raises InputError with the place and the reason. doc: what json.loads made of the file."""
    file = Row(doc, f"{name}/motion.json")
    file.knows(KEYS["file"])
    drawings = file.object("drawings")
    states = {n: drawing(drawings.object(n)) for n in drawings.row}
    actions = file.object("actions")
    for word in actions.row:
        if word not in ACTIONS: raise file.fault(f"nobody knows the action '{word}'. Known: {', '.join(ACTIONS)}")
        action(word, actions.object(word), states)
    if not actions.row: raise file.fault("there is no action in it")
    if file.number("pixel") <= 0: raise file.fault("'pixel' must be more than 0")
    file.text("unit")


def drawing(row):
    """The states it has pictures for, and whether it says where the tip is."""
    row.knows(KEYS["drawing"])
    has = set()
    for state, pictures, fps in (("whole", "pictures", "fps"), ("breaking", "breaking", "breaking_fps"), ("freed", "freed", "freed_fps")):
        if state != "whole" and pictures not in row: continue
        row.texts(pictures)
        if fps in row: row.number(fps, 0)
        has.add(state)
    for point in ("guard", "tip"):
        if point in row and len(row.numbers(point)) != 2: raise row.fault(f"'{point}' must be 2 numbers")
    return has | ({"tip"} if "tip" in row else set())


def rising(rows, what, whom):
    ats = [r.number("at", 0) for r in rows]
    if any(b <= a for a, b in zip(ats, ats[1:])): raise whom.fault(f"the lines of '{what}' must follow one another")
    return ats


def action(word, row, drawings):
    row.knows(KEYS["action"])
    for k in ("hits", "body", "effects", "enemy", "lean", "camera", "dark", "flood", "weapon"):
        most = SETTINGS["motion"]["most_lines"]
        if k in row and len(row.items(k)) > most: raise row.fault(f"'{k}' has {len(row.items(k))} lines, {most} are the most")
    is_ability = word in ABILITIES
    if is_ability != ("for" in row): raise row.fault("'for' is missing" if is_ability else "only an ability has a 'for'")
    if is_ability: row.text("for")
    start, length, tail, hits = row.number("start", 0), row.number("length"), row.number("tail"), row.numbers("hits")
    if hits and not is_ability: raise row.fault("only an ability has hits")
    for i, h in enumerate(hits):
        if h < start if i == 0 else h <= hits[i - 1]: raise row.fault(f"the hits must follow one another from 'start' on, and hit {i} does not")
    gives = None
    if "gives" in row:
        if hits or not is_ability: raise row.fault("only an ability without hits says when it 'gives'")
        gives = row.number("gives", start)
    elif is_ability and not hits: raise row.fault("it has no hits, so 'gives' must say when it brings what it brings")
    last = hits[-1] if hits else start if gives is None else gives
    if tail < last or tail > length or length <= start: raise row.fault("first comes 'start', then the last hit, then 'tail', then 'length'")

    lines = row.list("body")
    if not lines or lines[0].number("at", 0) > start: raise row.fault("no line of 'body' says what is to be seen at 'start'")
    ats = rising(lines, "body", row)
    for b in lines:
        b.knows(KEYS["body"])
        if b.text("pose") not in drawings and b.row["pose"] != "none": raise b.fault(f"there is no drawing '{b.row['pose']}'")
        b.maybe("way", "up", "rot", "punch", "shade")
        if "go" in b: b.number("go", 0)
        if "ease" in b: b.word("ease", ("in", "out"))
        if "look" in b: b.word("look", ("plain", "tense", "fire"))
        if "ghosts" in b: b.whole("ghosts", 0, 16)
        for k in ("smear", "mirror", "stiff", "swings", "behind"): b.flag(k)
    changes = row.list("weapon")
    for w in changes:
        w.knows(KEYS["weapon"])
        w.word("state", STATES)
    turns = rising(changes, "weapon", row)
    state_at = lambda t: next((w.row["state"] for w, a in zip(changes[::-1], turns[::-1]) if a <= t), "whole")
    for i, b in enumerate(lines):
        end = ats[i + 1] if i + 1 < len(ats) else MOST
        for t in [ats[i], *(a for a in turns if ats[i] < a < end)]:
            if b.row["pose"] != "none" and state_at(t) not in drawings[b.row["pose"]]:
                raise row.fault(f"at {say(t)} the weapon is {state_at(t)}, and the drawing '{b.row['pose']}' has no such pictures")

    if "showcase" in row:
        s = row.object("showcase")
        s.knows(KEYS["showcase"])
        if SHOWCASES[s.word("kind", tuple(SHOWCASES))] != word: raise s.fault(f"a showcase '{s.row['kind']}' does not belong to this action (R88)")
        s.texts("layers")

    def time(r, must=False):
        at = r.number("at", start)
        if at > length: raise r.fault(f"'at' is {say(at)}, and the sheet ends at {say(length)}")
        if "hit" in r:
            h = r.number("hit")
            if h != int(h) or not 0 <= h < len(hits): raise r.fault(f"it waits for hit {say(h)}, and there are {len(hits)}. The first one is called 0, as in the sim")
            return at, int(h)
        if must: raise r.fault("the enemy does nothing without a hit, so 'hit' must say which")
        return at, None

    def seen(r, at, waits_for, lasts, what):
        if waits_for is not None and at + lasts <= waits_for:
            raise row.fault(f"the line at {say(at)} waits for {what} at {say(waits_for)} and is over before it, so nobody would see it")

    for e in row.list("effects"):
        e.knows(KEYS["effect"])
        at, hit = time(e)
        given = e.flag("gives")
        if given and hits and hit != len(hits) - 1 or given and not is_ability: raise e.fault("what an ability brings besides damage lands with its last hit (R92), so 'gives' needs that 'hit'")
        lasts = e.number("for", 0) if "for" in e else max(0, length - at)
        e.word("what", EFFECTS); e.word("from", ORIGINS); e.word("layer", LAYERS)
        e.maybe("x", "y", "x1", "y1", "w", "rot", "hot", "alpha", "thin", "slim", "flat", "thick", "tall", "size", "grow", "reach", "up", "wide", "spread", "ang", "g")
        if "flip" in e: e.word("flip", ("", "h"))
        if "tone" in e: e.word("tone", ("", "storm", "deep"))
        if "color" in e: e.color()
        if "n" in e: e.whole("n", 0, 1000)
        if "seed" in e: e.whole("seed", 0, 2 ** 31 - 1)
        if ("x1" in e) != ("y1" in e) or (e.row["what"] == "comet" and "x1" not in e): raise e.fault("where it flies to needs both, 'x1' and 'y1'")
        pose = lines[max(i for i, a in enumerate(ats) if i == 0 or a <= at)].row["pose"]
        if e.row["from"] == "weapon" and "tip" not in drawings.get(pose, ()): raise e.fault(f"it comes from the weapon, and the drawing '{pose}' does not say where its 'tip' is")
        seen(e, at, None if hit is None else hits[hit], lasts, f"hit {hit}")
        if given and not hits and at < gives - LEAD - 1e-6: raise e.fault(f"it begins more than {LEAD} s before the ability gives")
        if given and not hits: seen(e, at, gives, lasts, "what the ability gives")
    for name in ("enemy", "lean"):
        for g in row.list(name):
            g.knows(KEYS[name])
            at, hit = time(g, True)
            lasts = g.number("for", 0)
            if name == "enemy": g.word("pose", ENEMY)
            else: g.maybe("rot", "x", "sink")
            seen(g, at, hits[hit], lasts, f"hit {hit}")
    for c in row.list("camera"):
        c.knows(KEYS["camera"])
        at, hit = time(c)
        if c.number("zoom") <= 0: raise c.fault("'zoom' must be more than 0")
        c.word("from", ORIGINS); c.maybe("x", "y"); c.number("go", 0)
        seen(c, at, None if hit is None else hits[hit], c.number("for", 0) + c.number("back", 0), f"hit {hit}")
    for name in ("dark", "flood"):
        for v in row.list(name):
            v.knows(KEYS["veil"])
            at, hit = time(v)
            if v.number("much", 0) > 1: raise v.fault("'much' is at most 1")
            v.color(); v.number("in", 0)
            seen(v, at, None if hit is None else hits[hit], v.number("for", 0) + v.number("out", 0), f"hit {hit}")
