#!/usr/bin/env python3
"""Does a picture that lies over others look cut out and glued on? (ruling R120, T-265)

  tools/art/post/run.sh --cutouts            measures every picture in scope and compares it with cutouts.json; exit 1 when one is at fault
  tools/art/post/run.sh --cutouts --write    the same, and writes the measures down. It refuses to write down a fault
  tools/art/post/run.sh --cutouts --looked <name> ...   somebody has looked at these pictures of heroes on green, enlarged, and every pale place belongs there

Measured in each picture:
  edge    a light or a figure that is cut off straight by the border of its picture: share of the border that is not clear
  rings   a soft light in visible steps: share of its pixels in which nothing changes round about
  halo    a line of light round a body: how much stronger the light is right at it than further away
  pale    only heroes: solid places in the color of the ground that the key picture was painted on, where nobody has looked yet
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
CELL = 32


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


def pale(rgba, ground):
    """The cells of 32 pixels that hold a solid place in the color of the ground. What is thinner than three pixels is a light on a line."""
    d = rgba[..., :3].astype("f4") - np.array(ground, "f4"); like = (np.abs(d).max(-1) < 24) & (d.max(-1) - d.min(-1) < 13) & (rgba[..., 3] > 200)
    like = cv2.morphologyEx(like.astype("u1"), cv2.MORPH_OPEN, np.ones((3, 3), "u1")); n, label, stats, _ = cv2.connectedComponentsWithStats(like)
    keep = np.isin(label, [i for i in range(1, n) if stats[i, 4] >= 14]); y, x = np.where(keep)
    return sorted({f"{a // CELL},{b // CELL}" for a, b in zip(x, y)}, key=lambda c: tuple(map(int, c.split(","))))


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
    if ground: got["pale"] = pale(a, ground)
    return got


def allowed(name, kind, book): return next((e for e in book["excepted"] if e["fault"] == kind and fnmatch.fnmatch(name, e["picture"])), None)


def faults(name, got, looked, book):
    said = [f"{name}: {kind} {got[kind]}, at most {most}" for kind, most in book["limits"].items() if got.get(kind, 0) > most and not allowed(name, kind, book)]
    new = [c for c in got.get("pale", []) if c not in looked]
    if new: said.append(f"{name}: pale places in the color of the old ground that nobody has looked at, in the cells of {CELL} pixels {' '.join(new[:12])}")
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
