"""Cuts a painted sheet of items off its flat green ground and apart (T-261, rulings R120 and R123). No model, and nothing is painted over.
usage: cut.py <items_1|items_2|items_1_second|...|one_...> <generated.png> <folder>        one clear picture for each thing, and its numbers"""
import json, sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
# What may be at most, in pixels of the painted sheet. ground: still green. missing: painted there, clear here. faded: solid there, a little clear here. left over: plain ground there, still seen here. edge: cut off by the border of the sheet. crumbs: loose pieces far from the thing.
# Measured on the sheet that horn and vial come from: 0 of all, and 54 faded, in the glass of the vial.
MOST = {"ground": 0, "missing": 0, "faded": 90, "left over": 0, "edge": 0, "crumbs": 0}
# Two things closer than this at 48 pixels are one thing to somebody who plays (mean difference of 255, on the card of the drops).
APART, CARD = 12, (38, 58, 104)


def ground_of(pic): return np.median(np.concatenate([pic[:30, :30], pic[:30, -30:], pic[-30:, :30], pic[-30:, -30:]]).reshape(-1, 3), axis=0)


def cut(pic):
    """(colour, how much is there 0 to 1). Nothing on the list is green (T-261), so how much greener than its other colours a pixel is says how much ground is in it."""
    ground = ground_of(pic); full = ground[1] - max(ground[0], ground[2])
    if full < 150: raise ValueError(f"the ground is not bright green: {ground.round()}")
    over = pic[..., 1] - np.maximum(pic[..., 0], pic[..., 2]); there = 1 - np.clip((over - 14) / (full * .78 - 14), 0, 1)  # .78: a soft shadow on the ground goes with the ground
    color = np.clip((pic - (1 - there[..., None]) * ground) / np.maximum(there, .06)[..., None], 0, 255)
    near = cv2.dilate((there < .98).astype("u1"), np.ones((15, 15), "u1")) > 0; most = np.maximum(color[..., 0], color[..., 2]) + 4
    color[..., 1] = np.where(near, np.minimum(color[..., 1], most), color[..., 1])  # the last shine of the ground on the outline
    return color, np.where(there < .04, 0, there)


def parts(rgba, things):
    """{thing: its box}: every piece belongs to the field of the sheet in which its middle lies. A thing that is not there, or hangs on its neighbour, leaves a field empty."""
    high, wide = rgba.shape[:2]; columns = min(4, len(things)); rows = -(-len(things) // 4); solid = (rgba[..., 3] > 60).astype("u1")
    n, label, stats, middle = cv2.connectedComponentsWithStats(solid, connectivity=8); found = {t: [] for t in things}
    for i in range(1, n):
        at = int(middle[i][1] * rows / high) * 4 + int(middle[i][0] * columns / wide)
        if at < len(things): found[things[at]].append(i)
    out = {}
    for thing, pieces in found.items():
        pieces.sort(key=lambda i: -stats[i, 4])
        if not pieces or stats[pieces[0], 4] < high * wide / (rows * columns) * .04: raise ValueError(f"{thing} is not in its field")
        x0, y0 = stats[pieces][:, 0].min(), stats[pieces][:, 1].min(); x1, y1 = (stats[pieces][:, 0] + stats[pieces][:, 2]).max(), (stats[pieces][:, 1] + stats[pieces][:, 3]).max()
        mine = cv2.dilate(np.isin(label, pieces).astype("u1"), np.ones((7, 7), "u1")); one = rgba.copy(); one[..., 3] = one[..., 3] * mine
        pad = 4; out[thing] = one[max(0, y0 - pad):y1 + pad, max(0, x0 - pad):x1 + pad]
    return out


def measured(rgba, pic):
    """Every number of MOST, by another way than cut(): by how far a pixel is from the ground in colour."""
    far = np.abs(pic - ground_of(pic)).max(-1); alpha = rgba[..., 3].astype(int); c = rgba[..., :3].astype(int); inner = cv2.erode((far > 130).astype("u1"), np.ones((7, 7), "u1")) > 0
    solid = (alpha > 60).astype("u1"); n, _, stats, _ = cv2.connectedComponentsWithStats(solid); large = [stats[i] for i in range(1, n) if stats[i, 4] > 4000]
    beside = lambda s: any(s[0] < b[0] + b[2] + 40 and b[0] < s[0] + s[2] + 40 and s[1] < b[1] + b[3] + 40 and b[1] < s[1] + s[3] + 40 for b in large)
    border = np.concatenate([alpha[0], alpha[-1], alpha[:, 0], alpha[:, -1]])
    return {"ground": int(((c[..., 1] - np.maximum(c[..., 0], c[..., 2]) > 24) & (alpha > 24)).sum()), "missing": int((inner & (alpha < 128)).sum()),
            "faded": int((inner & (alpha >= 128) & (alpha < 235)).sum()), "left over": int(((far < 30) & (alpha > 40)).sum()), "edge": int((border > 24).sum()), "crumbs": sum(1 for i in range(1, n) if stats[i, 4] <= 4000 and not beside(stats[i]))}


def faults(got): return [f"{k} {got[k]}, at most {most}" for k, most in MOST.items() if got[k] > most]


def small(rgba, side=48):
    """As a player sees it in the smallest place, whole and on the card."""
    img = Image.fromarray(rgba, "RGBA"); k = side / max(img.size); img = img.resize((max(1, round(img.width * k)), max(1, round(img.height * k))), Image.LANCZOS)
    page = Image.new("RGB", (side, side), CARD); page.paste(img, ((side - img.width) // 2, (side - img.height) // 2), img); return np.asarray(page).astype("f4")


def too_alike(pictures):
    """[(how far apart, one, the other)] of all pairs that nobody could tell apart at 48."""
    at = {n: small(p) for n, p in pictures.items()}; names = sorted(at)
    return sorted((round(float(np.abs(at[a] - at[b]).mean()), 1), a, b) for i, a in enumerate(names) for b in names[i + 1:] if np.abs(at[a] - at[b]).mean() < APART)


def sheet(pic, things):
    color, there = cut(pic); rgba = np.dstack([color, there * 255]).round().astype("u1"); return rgba, parts(rgba, things)


if __name__ == "__main__":
    name, source, folder = sys.argv[1:]; said = json.loads((ROOT / "art-src/items/words.json").read_text())["things"]
    things = [name[4:]] if name.startswith("one_") else list(said[name.removesuffix("_second")]); pic = np.asarray(Image.open(source).convert("RGB")).astype("f8")
    whole, each = sheet(pic, things); got = measured(whole, pic); print(got, "too alike at 48:", too_alike(each)); Path(folder).mkdir(parents=True, exist_ok=True)
    for thing, one in each.items(): Image.fromarray(one, "RGBA").save(Path(folder) / f"{thing}.png")
    if wrong := faults(got): sys.exit("; ".join(wrong))
