"""Eight moments of a hero out of the very files of the app, before and after, for judges who know nothing (T-260).
    python3 -I art-src/units/strip.py u04 <folder from before> <new folder> [folder from after]      a folder holds <unit>/animation.json and atlas_0.png; after: client/Assets/Art/Units
    python3 -I art-src/units/strip.py --film u04 <folder from before> <new folder>     all seven moves and the blow he takes, before at the left, after at the right: ffmpeg -framerate 30 -i %04d.png film.mp4
Writes 1.png and 2.png, which is which stands in key.json (never shown to a judge). Both show the same moments, places and turns: only the drawings differ. The enemy is a plain shape."""
import hashlib, json, math, sys
from pathlib import Path
from PIL import Image, ImageDraw

sys.path.insert(0, str(Path(__file__).resolve().parent))
import by_code, film, plays
WIDE, HIGH, K = 760, 790, 2     # of one moment
FAR = ("u05", "u08", "u14", "u15", "u02")        # they strike from where they stand


ART = {}


def moments(unit):
    """(what, play or None, tick). The same for both sides."""
    p = plays.plays(unit, by_code.SKILLS); last = lambda name: p[name].hits[-1] if p[name].hits else p[name].lasts * .55
    def winds(name): t = p[name].hits[0]; return max(0, [k for k in p[name].keys if k["at"] < t][-1]["at"] - .1)
    highest = max((k for k in p["arts"].keys if not k.get("out")), key=lambda k: (k["up"], k["arc"]))
    top = highest["at"] + (highest["go"] if highest["up"] else highest["go"] / 2)
    middle = p["super_arts"].hits[len(p["super_arts"].hits) // 2]
    return [("basic, winds up", "basic_1", winds("basic_1")), ("basic, strikes", "basic_1", last("basic_1") + 1), ("second basic, strikes", "basic_2", last("basic_2") + 1), ("Skill, strikes", "skill", last("skill") + 1),
            ("Arts, highest", "arts", top), ("Arts, last", "arts", last("arts") + 1), ("Super, in the middle", "super_arts", middle + 1), ("is struck", None, 2)]


def shown(unit, home, play, tick):
    """One moment."""
    film.UNITS = Path(home); file = (Path(home) / unit / "atlas_0.png").stat(); film.ART = ART.setdefault((str(home), file.st_mtime_ns, file.st_size), {}); say, atlas = film.art(unit); near, deep = (300 if unit in FAR else 40), 60
    x, y = (WIDE - 200, HIGH - 40) if unit in FAR else (WIDE - 300, HIGH - 40); im = Image.new("RGBA", (WIDE, HIGH), (74, 79, 87, 255)); d = ImageDraw.Draw(im); d.rectangle((0, 0, WIDE, y - 70), fill=(59, 69, 92))
    near = min(near, (x - 130) // K - deep); left = x - (near + deep) * K; d.rounded_rectangle((left, y - 220, left + deep * K, y), 24, fill=(150, 90, 84))
    if play is None: s, path = say["actions"]["hit"]["sprites"][tick], say["actions"]["hit"]["path"][tick]; at = dict(x=0, up=0, rot=0, flip=0, wide=1, high=1)      # its way lies in the offset already
    else:
        sprites = say["actions"]["play"]["sprites"]; keys = [{**plays.WHOLE, **line} for line in say["plays"][play]["lines"]]      # the lines of the file itself, as the app reads them
        at = plays.at(keys, tick, near, deep, x // K - 4, (WIDE - x) // K - 4, y // K - 4, (lambda pose: (-50, 50, 110))); s = sprites[at["pose"] - 1]
    rx, ry, w, h = s["rect"]; cut = atlas.crop((rx, ry, rx + w, ry + h))
    # The app leans him about a point as high as he is in the air, his middle at most (FighterShow); film.lay about his soles: so he is moved by the difference.
    turn = -at["rot"] if at["flip"] else at["rot"]; middle, r = min(55, at["up"]) * K, math.radians(turn)
    film.lay(im, cut, s["offset"], say["pivot"], x + at["x"] * K + middle * math.sin(r), y - at["up"] * K - middle * (1 - math.cos(r)), K, False, turn, at["flip"], at["wide"], at["high"]); return im.convert("RGB")


def strip(unit, home):
    im = Image.new("RGB", (WIDE * 4 + 15, HIGH * 2 + 5), (255, 255, 255))
    for i, (_, play, tick) in enumerate(moments(unit)): im.paste(shown(unit, home, play, tick), (i % 4 * (WIDE + 5), i // 4 * (HIGH + 5)))
    return im


def whole(unit, before, out, after=by_code.ROOT / "client/Assets/Art/Units"):
    """Each tick of the fight one picture."""
    out = Path(out); out.mkdir(parents=True, exist_ok=True); n = 0
    for name, p in plays.plays(unit, by_code.SKILLS).items():
        for tick in range(p.lasts + 8): both(unit, before, after, name, min(tick, p.lasts)).save(out / f"{n:04d}.png", compress_level=1); n += 1
    for tick in range(20): both(unit, before, after, None, min(5, tick * 24 // 30)).save(out / f"{n:04d}.png", compress_level=1); n += 1
    print(n, "pictures")


def both(unit, before, after, play, tick):
    im = Image.new("RGB", (WIDE * 2 + 4, HIGH), (255, 255, 255)); im.paste(shown(unit, before, play, tick), (0, 0)); im.paste(shown(unit, after, play, tick), (WIDE + 4, 0)); return im


def main(unit, before, out, after=by_code.ROOT / "client/Assets/Art/Units"):
    out = Path(out); out.mkdir(parents=True, exist_ok=True); turned = hashlib.sha256((Path(after) / unit / "atlas_0.png").read_bytes()).digest()[0] % 2      # by the picture itself: nobody chooses, and it comes out the same again
    homes = dict(before=before, after=after); order = ["after", "before"] if turned else ["before", "after"]
    for n, which in enumerate(order, 1): strip(unit, homes[which]).save(out / f"{n}.png")
    (out / "key.json").write_text(json.dumps({**{str(n): w for n, w in enumerate(order, 1)}, "moments": [m[0] for m in moments(unit)]}) + "\n")


if __name__ == "__main__": whole(*sys.argv[2:]) if sys.argv[1] == "--film" else main(*sys.argv[1:])
