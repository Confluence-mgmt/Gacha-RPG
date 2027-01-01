"""From a bought picture into the fight (T-260): read into pixels, laid on his feet, cleaned, checked, and written down. Costs nothing. One drawing at a time: they share a file.
    tools/motion/run.sh ../../art-src/units/take.py u04 jab [--picture <file>] [--x 6] [--tip -60,90] [--home <folder in place of art-src/units>] [--look <file.png>]
Then: python3 -I art-src/units/by_code.py u04

picture   usual: the last try of art-src/units/<unit>/still/motion_<pose>/
x         so many pixels he goes aside. Usual: his boots come where those of the still are
tip       where a bolt leaves him, from his soles, left is below 0. Needed for a blow of who throws light (Halden, Oriel)
look      the still and the drawing side by side, large. Look at it before the next is bought: who he is, hands, weapon, side of the light"""
import argparse, hashlib, json, re, subprocess, sys, tempfile
from pathlib import Path
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import by_code, poses
ROOT = by_code.ROOT
CELL_OFF = .24      # three in a hundred of a square of 8, as far as both directions of a grid may differ (grid_apart in tools/art/post): at most three or four rows of him. More is another size (docs/MOTION.md)
SURE = .08          # so near his hair has to come when the cells have another size


HEADS = dict(u07=(150, 149, 215, 200))      # where by_code.py names no head


def summed(file): return hashlib.sha256(Path(file).read_bytes()).hexdigest()


def boots(a, still):
    """The middle of his boots, by the colors that in the still only they have."""
    solid = still[..., 3] > 0; ys = np.nonzero(solid)[0]; low = np.zeros_like(solid); low[ys.max() - np.ptp(ys) // 8:] = True
    own = [c for c in np.unique(still[solid & low][:, :3], axis=0) if (k := (still[..., :3] == c).all(-1) & solid).sum() >= 3 and (k & low).sum() >= .6 * k.sum()]
    def middle(b):
        k = np.zeros(b.shape[:2], bool)
        for c in own: k |= (b[..., :3] == c).all(-1) & (b[..., 3] > 0)
        k &= k.sum(0) >= 2      # one pixel alone is none
        xs = np.nonzero(k)[1]; return None if len(xs) < 20 else (np.percentile(xs, 3) + np.percentile(xs, 97)) / 2
    was, now = middle(still), middle(a); return None if was is None or now is None else round(was - now)


def on_the_line(a, still):
    """What hangs lowest lies as low as the soles of the still: in a leap it may be a blade."""
    low = lambda b: int(np.nonzero(b[..., 3])[0].max()); return np.roll(a, low(still) - low(a), 0)


def soles(a):
    """The middle of what lies in the lowest rows."""
    ys, xs = np.nonzero(a[..., 3]); low = xs[ys > ys.max() - 5]; return round((int(low.min()) + int(low.max())) / 2)


def without_crumbs(a):
    big = by_code.clear(); big[:a.shape[0], :a.shape[1]] = a; return by_code.without_crumbs(big, poses.CRUMB)[:a.shape[0], :a.shape[1]]


def take(unit, pose, picture, lift=0, x=None):
    """The drawing on the canvas of the still, how far aside it goes, and what was found."""
    file = ROOT / f"art-src/units/{unit}/still/pixels/pixels.png"; still = np.asarray(Image.open(file).convert("RGBA")).copy(); still[still[..., 3] < 128] = 0
    with tempfile.TemporaryDirectory() as t:
        out = Path(t) / "new" / f"{pose}.png"
        for up in (lift, *range(12, 145, 12)):      # a blade that hangs far below his boots would fall off the canvas: read higher up, then on_the_line lays it down
            ran = subprocess.run([ROOT / "tools/art/post/run.sh", "grid", picture, "--still", file, "--lift", str(up), "--out", out], capture_output=True, text=True)
            if "does not fit" not in ran.stderr + ran.stdout: break
        if ran.returncode: raise SystemExit(f"{unit} {pose}: {(ran.stderr or ran.stdout).strip()[-700:]}")
        a = np.asarray(Image.open(out).convert("RGBA")).copy()
    said = re.search(r"cells of ([\d.]+) x ([\d.]+) px", ran.stdout); cell, want = [float(v) for v in said.groups()], 2048 / still.shape[0]
    if max(abs(c - want) for c in cell) > CELL_OFF:       # how large a square was painted says nothing by itself: so many squares he is tall, that is his size (R75)
        size = poses.hair(a, still, by_code.HEROES[unit].head or HEADS[unit]) if by_code.HEROES[unit].head or unit in HEADS else None
        if (size is None or abs(size - 1) > SURE) and not brief(unit, pose).get("seen"): raise SystemExit(f"{unit} {pose}: cells of {cell[0]} x {cell[1]}, not {want}, and his hair is {size} of that in the still. He was drawn in another size: throw it away")
    clean = without_crumbs(a); gone = int((a[..., 3] > 0).sum() - (clean[..., 3] > 0).sum())
    how = "said in the brief"
    if x is None: x, how = boots(clean, still), "by the colors of his boots"
    if x is None: x, how = soles(still) - soles(clean), "by what touches the ground: LOOK, a weapon on the ground counts too, then say x in the brief"
    return on_the_line(clean, still), x, dict(cell=cell, crumbs=gone, aside=how, grid=[l.partition("look here: ")[2] for l in ran.stdout.splitlines() if "look here: " in l])


def shorter(a, first, last, rows):
    """Legs or a trunk that came out too long: so many whole rows go between first and last, spread evenly, each where it differs least from its neighbours. No pixel is changed or made; all above comes down."""
    if not 0 < rows * 2 <= last - first: raise SystemExit(f"{rows} rows out of {last - first} are too many")
    b = a.astype(int); cost = {y: int(np.abs(b[y] - b[y - 1]).sum() + np.abs(b[y] - b[y + 1]).sum()) for y in range(first, last)}; gone = set(); at = np.linspace(first, last, rows + 1).astype(int)
    for p, q in zip(at, at[1:]): gone.add(min((y for y in range(p, q) if y - 1 not in gone), key=cost.get))
    out = np.zeros_like(a); out[rows:] = a[[y for y in range(len(a)) if y not in gone]]; return out


def with_weapon_turned(a, shaft, head, fist, hand, degrees):
    """A straight thing that he holds upright beside him is cut out, turned about his hand against the clock, and his fist is laid over it again. shaft, head, fist: boxes; hand: the point it turns about. Nothing may cross it but the fist."""
    a = a.copy(); cut = lambda box: (slice(box[1], box[3]), slice(box[0], box[2])); big = by_code.clear(); by = (128, 48)
    piece = np.zeros_like(a)
    for box in (shaft, head): s = cut(box); piece[s] = a[s]
    f = cut(fist); grip = a[f].copy(); rows = fist[3] - fist[1]; x0, x1 = shaft[0], shaft[2]
    piece[fist[1]:fist[3]] = 0; piece[fist[1]:fist[3], x0:x1] = a[fist[3] + 1:fist[3] + 1 + rows, x0:x1]      # what the fist hides of the shaft: as it goes on below
    for box in (shaft, head): a[cut(box)] = 0
    by_code.put(big, piece, *by); big = by_code.turned(big, degrees, (hand[0] + by[0], hand[1] + by[1])); back = big[by[1]:by[1] + a.shape[0], by[0]:by[0] + a.shape[1]]
    if (big[..., 3] > 0).sum() != (back[..., 3] > 0).sum(): raise SystemExit("turned so far his weapon leaves the canvas")
    a = np.where(back[..., 3:] > 0, back, a); a[f] = np.where(grip[..., 3:] > 0, grip, a[f]); return a


def last_try(unit, pose):
    tries = sorted((ROOT / f"art-src/units/{unit}/still/motion_{pose}").glob("level-*/generated.png"))
    if not tries: raise SystemExit(f"{unit} {pose}: no picture yet")
    return tries[-1]


def brief(unit, pose):
    file = ROOT / f"tools/motion/drawings_{unit}.json"
    return next((d for sheet in json.loads(file.read_text())["sheets"].values() for d in sheet if isinstance(d, dict) and d["name"] == pose), {}) if file.exists() else {}


def side_by_side(unit, a, out):
    still = Image.open(ROOT / f"art-src/units/{unit}/still/pixels/pixels.png").convert("RGBA"); k = 4; w, h = still.size; im = Image.new("RGBA", (w * k * 2, h * k), (118, 122, 130, 255))
    for i, b in enumerate((still, Image.fromarray(a))): b = b.resize((w * k, h * k), Image.NEAREST); im.alpha_composite(b, (i * w * k, 0))
    im.convert("RGB").save(out)


def keep(unit, pose, a, x, tip, about, picture):
    """The drawing, its line in poses.json, and its papers."""
    folder = poses.HOME / unit / "poses"; folder.mkdir(parents=True, exist_ok=True)
    def doc(name, usual): return json.loads((folder / name).read_text()) if (folder / name).exists() else usual
    Image.fromarray(a).save(folder / f"{pose}.png", optimize=True)
    said = doc("poses.json", {}); said[pose] = {**({"serves": s} if (s := brief(unit, pose).get("serves")) else {}), **({"x": x} if x else {}), **({"tip": tip} if tip else {})}
    (folder / "poses.json").write_text(json.dumps(dict(sorted(said.items())), indent=1) + "\n")
    papers = doc("asset.json", {"schema": "asset.v1", "kind": "drawings", "unit": unit, "name": "poses", "about": "Drawings of his own for poses of his plays (T-260). Read into pixels by art-src/units/take.py.", "tool": {"name": "art-src/units/take.py and tools/art/post grid, our own"},
                                "prompt": "that of each large picture, in the asset.json beside it", "licence": "ours, under the terms named in the asset.json of each large picture", "cost": {"usd": 0, "state": "part of the large pictures"}, "drawings": {}})
    near = Path(picture).resolve(); near = near.relative_to(ROOT).as_posix() if near.is_relative_to(ROOT) else near.name
    papers["drawings"][pose] = {"from": near, "sha256": summed(picture), "file_sha256": summed(folder / f"{pose}.png"), **about}
    (folder / "asset.json").write_text(json.dumps(papers, indent=1) + "\n")


def main(words):
    p = argparse.ArgumentParser(usage=__doc__); p.add_argument("unit"); p.add_argument("pose"); p.add_argument("--picture"); p.add_argument("--x", type=int); p.add_argument("--tip"); p.add_argument("--home"); p.add_argument("--look"); o = p.parse_args(words)
    if o.home: poses.HOME = Path(o.home)
    picture = Path(o.picture).resolve() if o.picture else last_try(o.unit, o.pose); tip = [int(v) for v in o.tip.split(",")] if o.tip else brief(o.unit, o.pose).get("tip")
    a, x, about = take(o.unit, o.pose, picture, 0, brief(o.unit, o.pose).get("x") if o.x is None else o.x)
    steps = brief(o.unit, o.pose).get("shorter", []); wiped = brief(o.unit, o.pose).get("erase", [])
    for x0, y0, x1, y1 in wiped: a[y0:y1, x0:x1] = 0
    if wiped: about["erased"] = f"{wiped}, boxes in the drawing: {brief(o.unit, o.pose)['erase_why']}"
    for step in steps: a = shorter(a, *step)
    if steps: about["mended"] = "he came out too long, so whole rows were taken out (shorter in take.py): " + ", ".join(f"{n} between row {y0} and {y1}" for y0, y1, n in steps)
    if swing := brief(o.unit, o.pose).get("turn"): a = with_weapon_turned(a, **swing); about["turned"] = f"his weapon by {swing['degrees']} degrees about his hand: no pixel drawn, by_code.turned"
    if o.look: side_by_side(o.unit, a, o.look)          # also of one that is refused below
    h = by_code.HEROES[o.unit](o.unit); still = np.asarray(Image.open(ROOT / f"art-src/units/{o.unit}/still/pixels/pixels.png").convert("RGBA"))
    if why := poses.fault(h, o.pose, a, still): raise SystemExit(f"{o.unit} {o.pose}: {why}")
    if seen := brief(o.unit, o.pose).get("seen"): about["size"] = seen      # somebody held it against the still: in words, why the numbers do not count here
    keep(o.unit, o.pose, a, x, tip, about, picture)
    box = h.head or HEADS.get(o.unit); size = poses.hair(a, np.where(still[..., 3:] > 127, still, 0), box) if box else None
    if size is None: print("his head has too few colors of its own: hold its size against the still by eye, and by tools/motion/face.py")
    elif not poses.HEAD[0] <= size <= poses.HEAD[1]: print(f"LOOK: his hair is {size} of that in the still, usual is {poses.HEAD[0]} to {poses.HEAD[1]}. Is he drawn in another size?")
    solid = a[..., 3] > 0; print(f"{o.unit} {o.pose}: cells {about['cell'][0]}, {solid.sum() / (still[..., 3] > 127).sum():.2f} of the pixels of the still, {x} aside {about['aside']}, {about['crumbs']} crumbs gone", *about["grid"], sep="\n  ")


if __name__ == "__main__": main(sys.argv[1:])
