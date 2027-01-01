#!/usr/bin/env python3
"""Does a picture that lies over others look cut out and glued on? (ruling R120, T-265)

  tools/art/post/run.sh --cutouts            measures every picture in scope and compares it with cutouts.json; exit 1 when one is at fault
  tools/art/post/run.sh --cutouts --write    the same, and writes the measures down. It refuses to write down a fault
  tools/art/post/run.sh --cutouts --looked <name> ...   somebody has looked at these pictures of heroes on green, enlarged, and every pale place belongs there

Measured in each picture:
  edge    a light or a figure that is cut off straight by the border of its picture: share of the border that is not clear
  rings   a soft light in visible steps: share of its pixels in which nothing changes round about
  halo    a line of light round a body: how much stronger the light is right at it than further away
  rim     only heroes: a pale ring round the body, 1 to 9 pixels wide: share of the outline that wears one
  pale    only heroes: each solid spot of 9 pixels or more in the color of the ground of the key picture, or of that ground mixed with a little of another color, where nobody has looked yet
  seams   only the grounds of the fights: how far the brightest lines stand out from the stone round them
The client's own test (CutOutTests) needs neither this program nor Git LFS: it holds cutouts.json against the fingerprints of ALL pictures in scope, so a new or changed one is red until it was measured here.
"""
import fnmatch, hashlib, json, sys
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[3]
BOOK = Path(__file__).resolve().parent / "cutouts.json"


def pictures(root, book):
    """Every picture that the app can load, but for the folders that have checks of their own. A new folder is in scope by itself."""
    for file in sorted((root / "client/Assets").rglob("*.png")):
        name = file.relative_to(root / "client/Assets").as_posix()
        if "/Resources/" in "/" + name and "~" not in name and "/Tests/" not in name and not skipped(name, book): yield name, file


def share(mask): return float(mask.mean()) if mask.size else 0.0


def _light(alpha):
    """Where a soft light is: neither clear nor solid, and changing slowly."""
    a = alpha.astype("f4"); soft = cv2.GaussianBlur(a, (0, 0), 3)
    slope = np.hypot(cv2.Sobel(soft, cv2.CV_32F, 1, 0) / 8, cv2.Sobel(soft, cv2.CV_32F, 0, 1) / 8)
    flat = np.abs(a - soft) < 3
    return (soft > 6) & (soft < 200) & (slope < 1.2) & (slope > .02) & (cv2.erode(flat.astype("u1"), np.ones((5, 5))) > 0)


def edge(alpha):
    """A body cut off by the border, or a light that is still there shortly before it and then falls to nothing: both end in a straight line."""
    n = max(2, round(min(alpha.shape) / 60)); soft = cv2.GaussianBlur(alpha.astype("f4"), (0, 0), 2)
    light = (soft > 4) & (soft < 200) & (np.abs(alpha - soft) < 3); cut = []
    for a, l in ((alpha, light), (alpha[::-1], light[::-1]), (alpha.T, light.T), (alpha.T[::-1], light.T[::-1])): cut.append((a[0] > 8) | (l[n:2 * n + 2].mean(0) > .6))
    return share(np.concatenate(cut))


def rings(alpha):
    light = _light(alpha)
    if light.sum() < .01 * alpha.size: return 0.0
    k = np.ones((3, 3), "u1"); return share((cv2.dilate(alpha, k) == cv2.erode(alpha, k))[light])


def halo(alpha):
    """Only where a solid body stands in its picture."""
    body = alpha > 235
    if not .03 < body.mean() < .75: return 0.0
    body = cv2.morphologyEx(body.astype("u1"), cv2.MORPH_OPEN, np.ones((5, 5))); far = cv2.distanceTransform(1 - body, cv2.DIST_L2, 5); k = min(1, min(alpha.shape) / 1050) ** .5
    near, off = alpha[(far > 4) & (far < 4 + 8 * k)], alpha[(far > 45 * k) & (far < 60 * k)]
    return 0.0 if min(near.size, off.size) < 50 else float(np.median(near) - np.median(off)) / 255


def seams(rgb):
    lum = (rgb.astype("f4") @ np.array([.2126, .7152, .0722], "f4")) / 255; d = lum - cv2.medianBlur((lum * 255).astype("u1"), 31).astype("f4") / 255
    return float(np.percentile(d[20:], 99))


def rim(rgba):
    """A ring of the old ground or of white: pale without color at the outline, and the body behind it is not pale. A white coat is pale all the way in, so it does not count."""
    c = rgba[..., :3].astype("f4"); there = (rgba[..., 3] > 90).astype("u1"); there = cv2.morphologyEx(there, cv2.MORPH_OPEN, np.ones((9, 9), "u1"))
    light = ((c.min(-1) > 165) & (c.max(-1) - c.min(-1) < 38)).astype("u1") & there; wide = cv2.morphologyEx(light, cv2.MORPH_OPEN, np.ones((11, 11), "u1"))
    deep = cv2.distanceTransform(there, cv2.DIST_L2, 5); outline = (deep > 1) & (deep < 3)
    return share((light > wide)[outline])


def spots(rgba, ground):
    """Where the ground may still stand, as x, y and how many pixels. Mixed with a little of another color it counts too: the gap between two red threads is pink."""
    d = rgba[..., :3].astype("f4") - np.array(ground, "f4"); like = (np.abs(d).max(-1) < 45) & (d.max(-1) - d.min(-1) < 40) & (rgba[..., 3] > 170)
    n, _, stats, middle = cv2.connectedComponentsWithStats(like.astype("u1"), connectivity=4)
    return [f"{round(middle[i][0])},{round(middle[i][1])},{stats[i, 4]}" for i in range(1, n) if stats[i, 4] >= 9]


def unseen(found, looked):
    """A spot was looked at when one of about that size lies in that very place. A new one beside it was not."""
    known = np.array([[float(v) for v in k.split(",")] for k in looked] or [[-99, -99, 0]])
    return [f for f in found if not ((np.hypot(known[:, 0] - (p := [float(v) for v in f.split(",")])[0], known[:, 1] - p[1]) <= 3) & (p[2] <= known[:, 2] * 1.3 + 4)).any()]


def skipped(name, book): return any(fnmatch.fnmatch(name, o["pictures"]) for o in book["not_here"])


def ground_of(name, book):
    for pattern, hero in book["heroes_in"].items():
        if fnmatch.fnmatch(name, pattern): return book["grounds"].get(Path(name).stem.rsplit("_", 1)[-1]) if hero else None
    return None


def measure(name, picture, book):
    a = np.asarray(picture.convert("RGBA")); got = {}
    if a[..., 3].min() < 255: got.update(edge=round(edge(a[..., 3]), 3), rings=round(rings(a[..., 3]), 3), halo=round(halo(a[..., 3]), 3))
    if fnmatch.fnmatch(name, "Art/Places/*_ground.png"): got["seams"] = round(seams(a[..., :3]), 3)
    ground = ground_of(name, book)
    if ground: got.update({"rim": round(rim(a), 3)} if a[..., 3].min() < 255 else {}, pale=spots(a, ground))
    return got


def allowed(name, kind, book): return next((e for e in book["excepted"] if e["fault"] == kind and fnmatch.fnmatch(name, e["picture"])), None)


def faults(name, got, looked, book):
    said = [f"{name}: {kind} {got[kind]}, at most {most}" for kind, most in book["limits"].items() if got.get(kind, 0) > most and not allowed(name, kind, book)]
    new = unseen(got.get("pale", []), looked)
    if new: said.append(f"{name}: {len(new)} spots in the color of the old ground that nobody has looked at, as x,y,pixels: {' '.join(new[:12])}")
    return said


def main(args):
    book = json.loads(BOOK.read_text()); old, now, said = book["pictures"], {}, []; write = "--write" in args or "--looked" in args
    seen = args[args.index("--looked") + 1:] if "--looked" in args else []
    for name, file in pictures(ROOT, book):
        data = file.read_bytes(); print_ = hashlib.sha256(data).hexdigest()
        if data.startswith(b"version https://git-lfs"): sys.exit(f"{name} is only a pointer: git lfs pull first")
        if old.get(name, {}).get("sha256") == print_ and not write: continue
        got = measure(name, Image.open(file), book); looked = got.get("pale", []) if Path(name).stem in seen or "all" in seen else [c for c in old.get(name, {}).get("pale", [])]
        said += faults(name, got, looked, book); now[name] = {"sha256": print_, **got}
        if old.get(name, {}).get("sha256") != print_ and not write: said.append(f"{name}: changed and not written down. Look at it, then run with --write")
    said += [f"{name}: gone, but still in the book. Run with --write" for name in old if name not in dict(pictures(ROOT, book))] if not write else []
    for line in said: print(line)
    if write and not said:
        book["pictures"] = now; BOOK.write_text(json.dumps(book, indent=1).replace('",\n    "', '", "') + "\n")
    print("cutouts:", f"{len(said)} faults" if said else "ok"); return 1 if said else 0


if __name__ == "__main__": sys.exit(main(sys.argv[1:]))
