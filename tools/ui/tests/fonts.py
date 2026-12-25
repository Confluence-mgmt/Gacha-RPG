"""1,000 honest texts in the two candidates for our text font (design add-on 4.3): none may be red. Not part of the fast check:
tools/ui/run.sh --fonts. The fonts are fetched, never committed. SIL Open Font License 1.1, read on the makers' own pages:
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
# name: (ground, color of the letters, further arguments of Shot.text)
LOOKS = {"plain": ("night", "chalk", {}), "second": ("enamel", "mist", {}), "light": ("chalk", "night", {}), "button": ("molten", "night", {}), "dim": ("night", "chalk", {"alpha": .8}),
         "outline": ("mist", "chalk", {"outline": True}), "outline-same": ("chalk", "chalk", {"outline": True}), "outline-dark": ("night", "chalk", {"outline": True}),
         "shadow": ("enamel", "chalk", {}), "glow": ("enamel", "chalk", {}), "photo": ("night", "chalk", {}), "tablet": ("night", "chalk", {})}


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
    if "outline" in more: more = {"outline": (3 if size in ("small", "body", "button") else 6, "#101B26")}
    s.text("T", 100, 400, words, size, color, **more)
    return s


def one(job):
    (name, data), words, size, look = job
    draw.font = lambda px: draw.FONTS.setdefault((name, px), ImageFont.truetype(io.BytesIO(data), px))
    s = shot(words, size, look)
    with tempfile.TemporaryDirectory() as tmp:
        folder = Path(tmp) / ("tablet-normal" if look == "tablet" else "tall-normal"); folder.mkdir()
        (Path(tmp) / "tokens.json").write_text(json.dumps(draw.TOKENS)); (Path(tmp) / "captures.json").write_text(json.dumps({"screen": "fonts", "tokens": "tokens.json"}))
        for n in ("picture.png", "bare.png"): (folder / n).write_bytes(b"in memory: " + n.encode())
        draw.write_layout(s, folder)
        with mock.patch.object(M, "open_rgb", lambda p: s.pic if p.name == "picture.png" else s.bare): return [f"{name}, {size}, {look}: {f.check}  {f.say}" for f in check.check_capture(folder)]


def main(count, cache):
    cache.mkdir(parents=True, exist_ok=True)
    fonts = [f for name in PACKAGES for f in fetch(name, cache).items()]
    fits = lambda words, size: size != "battle" or len(words) <= 10       # longer ones leave the screen
    every = [j for j in itertools.product(fonts, WORDS, SIZES, LOOKS) if fits(j[1], j[2])]
    random.Random(54).shuffle(every); jobs = every[:count]
    with ProcessPoolExecutor(min(4, os.cpu_count() or 1)) as pool: results = list(pool.map(one, jobs, chunksize=20))
    for r in results:
        for line in r: print(" ", line)
    red = sum(map(bool, results)); print(f"ui: {'ok' if not red else 'FAILED'}, {len(jobs)} honest texts of {len(every)}, {red} red")
    return 1 if red or not jobs else 0


if __name__ == "__main__": sys.exit(main(int(sys.argv[2]) if len(sys.argv) > 2 else 1000, Path(sys.argv[1])))
