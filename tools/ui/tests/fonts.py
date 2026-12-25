"""1,000 honest texts in the two candidates for our text font (design add-on 4.3), none may be red, and as many that nobody can
read well, each must be red. Not part of the fast check: tools/ui/run.sh --fonts [how many] [seed]. The fonts are fetched, never committed. SIL Open Font License 1.1, read on the makers' own pages:
github.com/jpt/barlow and github.com/Omnibus-Type/Saira, OFL.txt."""
import hashlib, io, itertools, json, os, random, sys, tarfile, tempfile, urllib.request
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path
from unittest import mock

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from PIL import ImageFilter, ImageFont
from tests import draw
from tests.draw import Shot, photo
from uicheck import check, measure as M

# one version of the package, and its SHA-256: a changed file is refused
PACKAGES = {"barlow-semi-condensed": ("5.3.1", "0e5baabc1fbdc10cbb5b1ff32eb6f1fee7f38d05fc51f28b2d46d33de9ddc806"),
            "saira-condensed": ("5.3.1", "e35a998934ceedd89749f24644d7fcaf54828d882cc483045188f47fe22da236")}
WEIGHTS = (400, 500, 600, 700)
WORDS = ["I", ".", "!", "Il", "l", "1", "7", "-", ":", "II", "IV", "W", "x99", "+12%", "Lv. 1", "LV 1", "T1", "000", "fff", "jjj", "Illi 1,234.5", "HOME", "3 200 / 5 000", "fjord gypsy", '"No" - a',
         "AVATAR 11", "Größe Ängström", "ÉÇÀ 111", "Rank 214", "mmmnnn", "HP        3 200", "Clear stage 1-4 first", "Maximiliana of the Far Bell", "Two lines of words\nshort"]
SIZES = ("small", "body", "button", "section", "title", "battle")
INK = ("chalk", "mist", "molten", "alarm")
EDGE = ("night", "enamel")
# name: (ground, color of the letters, further arguments of Shot.text)
LOOKS = {"plain": ("night", "chalk", {}), "second": ("enamel", "mist", {}), "light": ("chalk", "night", {}), "button": ("molten", "night", {}), "dim": ("night", "chalk", {"alpha": .8}),
         "outline": ("mist", "chalk", {"outline": True}), "outline-same": ("chalk", "chalk", {"outline": True}), "outline-dark": ("night", "chalk", {"outline": True}),
         "shadow": ("enamel", "chalk", {}), "glow": ("enamel", "chalk", {}), "photo": ("night", "chalk", {}), "tablet": ("night", "chalk", {})}
# letters of each light color with a dark outline of each width, on a ground of any color. Molten on Enamel is 5.3 to 1, the closest pair
LOOKS |= {f"{ink} {edge} {wide} {ground}": (ground, ink, {"outline": (wide, draw.COLORS[edge])}) for ink in INK for edge in EDGE for wide in (2, 3, 4, 6) for ground in draw.COLORS}


def fetch(name, cache):
    """The four weights of a font, as files in the cache"""
    version, sha = PACKAGES[name]; packed = cache / f"{name}-{version}.tgz"
    if not packed.is_file():
        with urllib.request.urlopen(f"https://registry.npmjs.org/@fontsource/{name}/-/{name}-{version}.tgz", timeout=60) as r: data = r.read()
        new = Path(tempfile.mkdtemp(dir=cache)) / "new"; new.write_bytes(data); os.replace(new, packed); new.parent.rmdir()
    data = packed.read_bytes()
    if hashlib.sha256(data).hexdigest() != sha: sys.exit(f"ui: {packed} is not the file we know: its SHA-256 is another one")
    with tarfile.open(fileobj=io.BytesIO(data)) as t: return {f"{name} {w}": t.extractfile(f"package/files/{name}-latin-{w}-normal.woff").read() for w in WEIGHTS}


def shot(words, size, look):
    ground, color, more = LOOKS[look]; tablet = look == "tablet"
    s = Shot("tablet" if tablet else "tall", ground, 1.5 if tablet else 1); s.box("Panel", 100, 1100, 200, 200, "alarm")
    if look == "photo": photo(s, 0, 300, 1080, 500, ["#101B26", "#33475A", "#24404A", "#402A30"], 17); s.add("Art", "art", (0, 300, 1080, 500))
    if look == "shadow": s.text("T", 104, 404, words, size, "night", alpha=.6); s.elements.pop()
    if look == "glow":
        s.text("T", 100, 400, words, size, "mist"); s.elements.pop(); q = (60, 360, 1080, 800); s.pic.paste(s.pic.crop(q).filter(ImageFilter.GaussianBlur(6)), q[:2])
    if more.get("outline") is True: more = {"outline": (3 if size in ("small", "body", "button") else 6, "#101B26")}
    s.text("T", 100, 400, words, size, color, **more)
    return s


def faint(words, size, dice):
    """A text in random colors, less than 4.2 to 1 from its ground and from its outline, if it has one. Or with help on one side only"""
    while True:
        ink, ground, edge = (dice.choice([*draw.COLORS.values(), "#%06X" % dice.randrange(1 << 24)]) for _ in range(3))
        how = dice.choice(("plain", "outline", "dim", "shadow"))
        if how == "shadow" and (size in ("small", "body") or words == "jjj"): continue        # so close together, the shadow of one letter is the edge of the next
        near = lambda a, b: 1.15 < M.contrast(draw.rgb(a), draw.rgb(b)) < 4.2
        if how == "dim": ink, ground = "#EEF2EC", dice.choice(("#101B26", "#1B2C3A"))
        elif not near(ink, ground) or how == "outline" and not near(ink, edge): continue
        s = Shot(ground=ground); s.box("Panel", 100, 1100, 200, 200, "alarm" if ground != draw.COLORS["alarm"] else "night"); more = {}
        if how == "shadow":       # a strong shadow, but only to the right and below
            s.text("T", 103, 403, words, size, "#101B26" if M.luminance(M.np.array(draw.rgb(ink))) > .2 else "#EEF2EC"); s.elements.pop()
        if how == "outline": more = {"outline": (dice.choice((2, 3, 4, 6)), edge)}
        s.text("T", 100, 400, words, size, ink, alpha=dice.uniform(.15, .42) if how == "dim" else 1, tokens={"color": "color.ink", "size": f"size.{size}", "font": "font.text"}, **more)
        return s, ink, f"{how} {ink} on {ground}" + (f" outline {more['outline']}" if more else "")


def one(job):
    (name, data), words, size, look = job; bad = isinstance(look, int); tokens = json.loads(json.dumps(draw.TOKENS))
    draw.font = lambda px: draw.FONTS.setdefault((name, px), ImageFont.truetype(io.BytesIO(data), px))
    if bad: s, ink, look = faint(words, size, random.Random(look)); tokens["color"]["ink"] = {"$value": {"hex": ink}}
    else: s = shot(words, size, look)
    with tempfile.TemporaryDirectory() as tmp:
        folder = Path(tmp) / ("tablet-normal" if look == "tablet" else "tall-normal"); folder.mkdir()
        (Path(tmp) / "tokens.json").write_text(json.dumps(tokens)); (Path(tmp) / "captures.json").write_text(json.dumps({"screen": "fonts", "tokens": "tokens.json"}))
        for n in ("picture.png", "bare.png"): (folder / n).write_bytes(b"in memory: " + n.encode())
        draw.write_layout(s, folder)
        with mock.patch.object(M, "open_rgb", lambda p: s.pic if p.name == "picture.png" else s.bare): found = check.check_capture(folder)
    if bad: return [] if any(f.id == "T" and f.check in ("contrast", "token") for f in found) else [f"{name}, {size}, {look}: not caught, {words!r}"]
    return [f"{name}, {size}, {look}: {f.check}  {f.say}" for f in found]


def main(count, seed, cache):
    cache.mkdir(parents=True, exist_ok=True)
    fonts = [f for name in PACKAGES for f in fetch(name, cache).items()]
    fits = lambda words, size: size != "battle" or len(words) <= 10       # longer ones leave the screen
    every = [j for j in itertools.product(fonts, WORDS, SIZES, LOOKS) if fits(j[1], j[2])]
    dice = random.Random(seed); dice.shuffle(every); jobs = every[:count]
    jobs += [(*dice.choice(every)[:3], dice.randrange(1 << 30)) for _ in range(count)]
    with ProcessPoolExecutor(min(4, os.cpu_count() or 1)) as pool: results = list(pool.map(one, jobs, chunksize=20))
    for r in results:
        for line in r: print(" ", line)
    good = len(jobs) - count; red, missed = sum(map(bool, results[:good])), sum(map(bool, results[good:]))
    print(f"ui: {'ok' if not red + missed else 'FAILED'}, seed {seed}: {good} honest texts, {red} red. {count} faint texts, {missed} not caught")
    return 1 if red or missed or not good else 0


if __name__ == "__main__": sys.exit(main(int(sys.argv[2]), int(sys.argv[3]), Path(sys.argv[1])))
