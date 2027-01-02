"""Kaeda's bought showcases (T-263, ruling R121) as the app wants them: cut off the flat blue ground, with a light along the blade and a shape of light behind her.
No model paints here, and the painted picture itself is not changed: our light is a layer of its own over it.
usage: bought.py <true|super>        writes the pictures, their lines in showcase.json and the record in asset.json"""
import hashlib, json, sys, uuid
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).parent))
from app import ROOT, light, small, write
from heroes import aura

HOME = ROOT / "client/Assets/Art/Units/u01/Resources/Showcase/u01"
# In pixels of the painting, 2048 wide. blade: its flat below the guard. hem: where the coat flies out of the painting it ends in a drawn hem: from, over, to.
# room: (how large she stands in the picture of the app, how far from its top). Below her it is clear: the app hides that part behind the bar of the name (T-264),
# and so the blade is seen over it. face and sign as shares of the painting. sign: well down the blade, for what lies above it is never hidden (Framed in ShowcaseShow).
STEPS = {"true": dict(source="art-src/units/u01/still/showcase_true_4/level-0-1/generated.png", face=(.424, .25), sign=(.43, .84), near=1.25, room=(.72, .01),
                      sword=[(877, 718), (645, 1262), (1105, 1262), (781, 1720), (991, 1720)],
                      blade=[(783, 1320), (985, 1320), (991, 2048), (781, 2048)], hem=[(1905, 1288), (2085, 1330), (1935, 1548)]),
         # All of her burning sword is in the picture, so it has no hem; the blade is painted as light, so it needs none of ours. look: the grip, where the close look begins.
         # sword: its ends in pixels, pommel, guard and point; of the one that points down, as much of the blade as has to be seen. HeroCutInTests asks for all of them on every glass.
         # burns: round her sword, the loose hair at her brow, the ends of her hair and of her coat. Gold on her clothes looks like fire too, so only in here the glow is made light.
         "super": dict(source="art-src/units/u01/still/showcase_super_10/level-0-3/generated.png", face=(.37, .405), sign=(.55, .14), look=(.24, .36), near=1.3, room=(.74, .01), sword=[(215, 850), (487, 508), (700, 775), (1782, 30)],
                       burns=[[(530, 600), (560, 400), (1180, 0), (1840, 0), (1840, 90), (1000, 610), (700, 690)], [(480, 690), (690, 740), (660, 1010), (500, 1010)],
                              [(1130, 560), (1790, 540), (1790, 1100), (1100, 1100)], [(880, 1500), (2048, 1180), (2048, 2048), (1240, 2048), (1060, 1700)]])}
# What may be at most (ruling R120). The two pictures have 0 of blue, missing and left over; faded 35 and 0 (slim gaps between locks, with ground in the paint; a belt that the field shines through had 1690); mauve 370 and 797 (rosy shade on cloth and skin beside gold counts too, and is most of it; 25754 before shining()); 27, 33 and 30; .16, .31 and .24. Planted faults: a hard edge 70 and more, steps of 4 already .42 (test_bought_showcases.py).
MOST = {"blue": 0, "mauve": 800, "missing": 0, "faded": 60, "left over": 0, "light hardest": 45, "aura hardest": 45, "light stepped": .38, "aura stepped": .38}


def cut(pic):
    """(colour, how much is there 0 to 1). Nothing on her is blue, so how much bluer than its other colours a pixel is says how much ground is in it."""
    ground = np.median(pic[:40, :40].reshape(-1, 3), axis=0); full = ground[2] - ground[:2].max()
    over = pic[..., 2] - pic[..., :2].max(-1)
    there = 1 - np.clip((over - 14) / (full * .9 - 14), 0, 1)
    color = np.clip((pic - (1 - there[..., None]) * ground) / np.maximum(there, .06)[..., None], 0, 255)
    # The last shine of the ground: near the outline no colour is bluer than it is green. Violet hair is what one would see.
    near = cv2.dilate((there < .98).astype("u1"), np.ones((23, 23), "u1")) > 0
    color[..., 2] = np.where(near, np.minimum(color[..., 2], color[..., 1] + 6), color[..., 2])
    return color, np.where(there < .04, 0, there)


def near_fire(color, there):
    """0 to 1: how near a pixel is to painted flames. Only a whole tongue counts, no thin edge of gold."""
    hot = ((color[..., 0] > 235) & (color[..., 1] > 120) & (color[..., 2] < 150) & (color[..., 1] - color[..., 2] > 60) & (there > .6)).astype("u1")
    return cv2.GaussianBlur(cv2.dilate(cv2.morphologyEx(hot, cv2.MORPH_OPEN, np.ones((5, 5), "u1")), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (61, 61))).astype("f4"), (0, 0), 8)


def burning(side, one):
    """0 or 1: where the painting burns. Nowhere without a word about it."""
    m = np.zeros((side, side), "u1")
    for part in one.get("burns", ()): cv2.fillPoly(m, [np.array(part, "i4")], 1)
    return m


def shining(pic, color, there, one):
    """The glow round her flames is light that was added to the blue. Cut off like a solid thing it stays behind as mauve smoke. So near a flame, what is violet in the
    bought file becomes light again: as strong as it is red there, and in the colour of fire. Light on the ground is at least as green as the ground is, the dark lining of her coat is not.
    Light only adds: whatever is darker than any glow over the ground is cloth or leather, and stays solid."""
    red, green, blue = (pic[..., i] for i in range(3)); violet = np.clip((blue - green - 6) / 20, 0, 1) * np.clip((red - 8) / 30, 0, 1) * np.clip((green - 38) / 12, 0, 1) * np.clip(near_fire(color, there) * 1.6, 0, 1)
    # Where the glow is thick it has eaten nearly all of the blue: dusky rose, in the pockets between the tongues and nowhere else so close to the ground.
    beside = cv2.distanceTransform((there > .5).astype("u1"), cv2.DIST_L2, 5) < 34
    rose = np.clip((blue - .62 * green - 4) / 12, 0, 1) * np.clip((red - green - 38) / 14, 0, 1) * np.clip((green - 48) / 10, 0, 1) * np.clip((138 - green) / 14, 0, 1) * np.clip((240 - red) / 14, 0, 1) * beside
    violet = np.maximum(violet, rose * np.clip(near_fire(color, there) * 1.6, 0, 1))
    violet = violet * np.clip((pic.max(-1) - 130) / 25, 0, 1) * cv2.GaussianBlur(burning(len(pic), one).astype("f4"), (0, 0), 6)
    strong = np.clip(red / 255, 0, 1) ** 1.15; lit = np.dstack([np.full(red.shape, 255.), np.clip(70 + 110 * strong, 0, 200), np.full(red.shape, 22.)])
    w = violet[..., None]; return color * (1 - w) + lit * w, there * (1 - violet) + strong * violet


def mauve_left(rgba):
    """How many pixels at the edge of her flames are mauve or a rosy grey: the ground that shone through their glow. Fire there has far less blue than green."""
    c, a = rgba[..., :3].astype("f4"), rgba[..., 3] / 255.; near = cv2.resize(near_fire(cv2.resize(c, None, fx=2, fy=2), cv2.resize(a.astype("f4"), None, fx=2, fy=2)), rgba.shape[1::-1]) > .5
    beside = cv2.distanceTransform((a > .5).astype("u1"), cv2.DIST_L2, 5) < 12; red, green, blue = (c[..., i] for i in range(3))
    return int(((blue > .8 * green) & (green > 55) & (green < 135) & (red - green > 30) & (red > 110) & (a > .1) & near & beside).sum())


def blue_left(rgba):
    """How many pixels anywhere in her still show the blue ground: on the outline, in a gap of the hair, or a patch. She wears no blue; black cloth is bluer than it is red by 12 at most."""
    c = rgba[..., :3].astype(int); return int(((c[..., 2] - c[..., :2].max(-1) > 24) & (rgba[..., 3] > 24)).sum())


def beside_the_bought(rgba, pic, one):
    """Her shape against the bought file, by another way than cut(): by how far a pixel is from the ground in colour. (missing, faded, left over), in pixels of the picture of the app.
    missing: painted there and clear here, such as a hole or hair cut off straight. faded: solid there and a little clear here, so that the field shines through cloth; flames may be. left over: plain ground there and still seen here. Beyond the hem nothing is asked."""
    far = np.abs(pic - np.median(pic[:40, :40].reshape(-1, 3), axis=0)).max(-1); painted, plain = (far > 190).astype("f4"), (far < 30).astype("f4")
    # Dark leather is as near to the ground as the soft rim of anything is, so here the rim is taken off instead.
    solid = cv2.erode((far > 130).astype("f4"), np.ones((7, 7))) * ((burning(len(pic), one) == 0) | (pic.max(-1) < 130))
    if "hem" in one: (x0, y0), _, (_, y1) = one["hem"]; painted[y0 - 130:y1 + 30, x0 - 20:] = solid[y0 - 130:y1 + 30, x0 - 20:] = 0
    there, solid, clear = (roomy(np.dstack([pic * 0, m * 255]), one["room"])[..., 3] for m in (painted, solid, plain)); size = rgba.shape[1::-1]
    clear = np.maximum(clear, 255 - roomy(np.dstack([pic * 0, np.full(far.shape, 255.)]), one["room"])[..., 3])  # round the painting there is nothing at all
    there, solid, clear = (cv2.resize(m, size, interpolation=cv2.INTER_AREA) for m in (there, solid, clear)); alpha = rgba[..., 3]
    return int(((there > 250) & (alpha < 128)).sum()), int(((solid > 250) & (alpha < 235) & (alpha >= 128)).sum()), int(((clear > 250) & (alpha > 40)).sum())


def hardest(alpha, leave=None):
    """The largest step of a light from one pixel to the next. A light that begins, ends or is cut off hard has one; leave marks where a hard line belongs."""
    a = np.pad(alpha.astype(int), 1); free = np.ones(a.shape, bool) if leave is None else ~np.pad(leave, 1)
    return int(max((np.abs(np.diff(a, axis=0)) * (free[1:] & free[:-1])).max(), (np.abs(np.diff(a, axis=1)) * (free[:, 1:] & free[:, :-1])).max()))


def stepped(alpha, leave=None):
    """Share of a soft light that holds its twelve commonest strengths. A smooth one uses all of them about as often, one in steps only a few."""
    soft = (alpha > 12) & (alpha < 200) & (True if leave is None else ~leave); counts = np.bincount(alpha[soft].ravel(), minlength=256)
    return float(np.sort(counts)[-12:].sum() / max(counts.sum(), 1))


def blade_in(one, side):
    """Where the blade lies in the picture of the app, a little wider, and the row at which the painting ends: the bar of the name covers that one (KaedaEndsBehindTheBar)."""
    large, top = one["room"]; k = side * large / 2048; off = np.array([(1 - large) / 2 * side, top * side]); m = np.zeros((side, side), "u1")
    cv2.fillPoly(m, [np.round(np.array(one["blade"]) * k + off).astype("i4")], 1); m = cv2.dilate(m, np.ones((9, 9), "u1")) > 0
    m[round(sum(one["room"]) * side) - 4:] = True; return m


def hemmed(color, there, hem):
    """The coat flies out of the painting. Neither a knife's cut nor a blur: a rounded hem with the same dark line as the rest of her."""
    a, over, b = (np.array(p, float) for p in hem); t = np.linspace(0, 1, 80)[:, None]; curve = (1 - t) ** 2 * a + 2 * t * (1 - t) * over + t ** 2 * b
    side = there.shape[1]; beyond = np.vstack([curve, [[side + 9, b[1]], [side + 9, a[1] - 90], [a[0], a[1] - 90]]]); fine = 4
    gone = np.zeros((side, side), "u1"); cv2.fillPoly(gone, [np.round(beyond * 2 ** fine).astype("i4")], 255, cv2.LINE_AA, fine)
    line = np.zeros((side, side), "u1"); cv2.polylines(line, [np.round(curve * 2 ** fine).astype("i4")], False, 255, 3, cv2.LINE_AA, fine)
    ink = (line / 255. * (there > .5))[..., None]; color = color * (1 - ink) + np.array((38, 24, 30.)) * ink
    return color, there * np.maximum(1 - gone / 255., ink[..., 0])


def roomy(pic, room):
    """She in a clear picture of the same size, smaller, with room below her."""
    side = pic.shape[0]; large, top = (round(v * side) for v in room); a = pic[..., 3:] / 255
    parts = cv2.resize(np.dstack([pic[..., :3] * a, a]).astype("f4"), (large, large), interpolation=cv2.INTER_AREA); out = np.zeros((side, side, 4), "f8"); left = (side - large) // 2
    out[top:top + large, left:left + large] = np.dstack([parts[..., :3] / np.maximum(parts[..., 3:], 1e-3), parts[..., 3:] * 255]); return out


def inside(at, room): return [round((1 - room[0]) / 2 + at[0] * room[0], 3), round(room[1] + at[1] * room[0], 3)]


def along(color, there, blade):
    """Our own light: the blade glows evenly through its shell, hottest in the cracks and at its two edges, and she is in shade beside it. So the sword is seen before the coat is (R121).
    All of it ends at nothing, and above the guard there is none."""
    side = there.shape[0]; flat = np.zeros(there.shape, "u1"); cv2.fillPoly(flat, [np.array(blade, "i4")], 1); on = flat > 0
    soft = lambda m, r: cv2.GaussianBlur(m.astype("f4"), (0, 0), r, borderType=cv2.BORDER_REPLICATE)
    cracks = soft((color[..., 0] - color[..., 2] > 95) & (color[..., 0] > 205) & on, 4)
    deep = cv2.distanceTransform(cv2.copyMakeBorder(flat, 0, 200, 0, 0, cv2.BORDER_REPLICATE), cv2.DIST_L2, 5)[:side]; far = cv2.distanceTransform(1 - flat, cv2.DIST_L2, 5)
    hot = np.clip(np.maximum(cracks * 1.6, np.exp(-(deep / 9) ** 2)), 0, 1) * on
    gold, white, ember, shade = (np.array(c, "f4") for c in ((255, 196, 74), (255, 250, 214), (255, 132, 24), (34, 8, 14)))
    lit, strong = gold * (1 - hot[..., None]) + white * hot[..., None], .6 + .35 * hot
    glow, dark = np.exp(-(far / 16) ** 2) * .85, np.exp(-(far / 95) ** 2) * .62; beside = glow + dark * (1 - glow)
    out = (ember * glow[..., None] + shade * (dark * (1 - glow))[..., None]) / np.maximum(beside, 1e-3)[..., None]
    alpha = np.where(on, strong, beside) * np.clip((np.arange(side) - blade[0][1]) / 40, 0, 1)[:, None] * (there > .5)
    # The guard stays as it is painted: gold, and brighter than the shade would leave it.
    return np.dstack([np.where(on[..., None], lit, out), alpha * 255])


def measured(one, figure=None, glow=None, shape=None, pic=None):
    """Every number of R120 for one step, of the pictures that are given. The same is written into the record and held by the test."""
    got = {}
    if figure is not None: got["blue"] = blue_left(figure); got["mauve"] = mauve_left(figure); got["missing"], got["faded"], got["left over"] = beside_the_bought(figure, pic, one)
    if glow is not None: belongs = blade_in(one, glow.shape[0]); got.update({"light hardest": hardest(glow[..., 3], belongs), "light stepped": round(stepped(glow[..., 3], belongs), 3)})
    if shape is not None: got.update({"aura hardest": hardest(shape[..., 3]), "aura stepped": round(stepped(shape[..., 3]), 3)})
    return got


def faults(got): return [f"{k} {got[k]}, at most {most}" for k, most in MOST.items() if k in got and got[k] > most]


def record(step, one, names, got):
    file = ROOT / "client/Assets/Art/Units/u01/asset.json"; all_ = json.loads(file.read_text()); hers = all_["showcases"]
    sums = hers["sha256"] if isinstance(hers["sha256"], dict) else {"showcase_arts_figure": hers["sha256"]}
    sums.update({n: hashlib.sha256((HOME / f"{n}.png").read_bytes()).hexdigest() for n in names}); hers["sha256"] = sums
    hers[step] = {"where": ", ".join(names), "tool": f"art-src/u01/showcase/bought.py {step}", "source": one["source"] + ", asset.json there: model, prompt, date, terms, cost (R121)",
                  "foot": round(sum(one["room"]), 3), "sword": [inside((x / 2048, y / 2048), one["room"]) for x, y in one["sword"]], "measured": {"of": {n: sums[n] for n in names}, **got}}
    hers["where"] = f"Resources/Showcase/u01/: {', '.join(sums)}, their lines in showcase.json"
    hers["tool"] = hers["tool"].split(", and ")[0] + ", and art-src/u01/showcase/bought.py for the two others"
    hers["sources"] = hers["sources"].split(". For ")[0] + "".join(f". For {s}Arts {STEPS[s]['source']}" for s in STEPS if s in hers)
    file.write_text(json.dumps(all_, indent=2 if '\n  "' in file.read_text() else 1, ensure_ascii=False) + "\n")


def solid_and_shining(pic, one):
    """(colour, how much is there) of all of her, as large as she was bought."""
    color, there = cut(pic)
    if "hem" in one: color, there = hemmed(color, there, one["hem"])
    return shining(pic, color, there, one) if one.get("burns") else (color, there)


def figure_of(color, there, one):
    figure = small(roomy(np.dstack([color, there * 255]), one["room"])); edge = figure[..., 3] < 250
    figure[..., 2] = np.where(edge, np.minimum(figure[..., 2], figure[..., 1].astype(int) + 6), figure[..., 2])  # making it smaller brings a little violet back on the thinnest hair
    return figure


def layers(pic, one):
    """Figure, light and aura as the app gets them, out of the bought picture. No light where the painting brings its own."""
    color, there = solid_and_shining(pic, one); figure = figure_of(color, there, one)
    return figure, small(roomy(along(color, there, one["blade"]), one["room"])) if "blade" in one else None, aura(figure)


def main(step):
    one = STEPS[step]; bought = np.asarray(Image.open(ROOT / one["source"]).convert("RGB")).astype("f8"); figure, glow, shape = layers(bought, one)
    got = measured(one, figure, glow, shape, bought)
    if wrong := faults(got): sys.exit("; ".join(wrong))
    made = {f"showcase_{step}_{part}": pic for part, pic in (("figure", figure), ("light", glow), ("aura", shape)) if pic is not None}
    for name, pic in made.items():
        Image.fromarray(pic, "RGBA").save(HOME / f"{name}.png", optimize=True); meta = HOME / f"{name}.png.meta"
        if not meta.exists(): meta.write_text(f"fileFormatVersion: 2\nguid: {uuid.uuid4().hex}\n")
    line = lambda name, **more: {"file": name, "from": one["source"], **more, "light": light(made[name].astype(float))}
    file = HOME / "showcase.json"; book = json.loads(file.read_text())
    book[step] = {"face": inside(one["face"], one["room"]), "near": one["near"], "sign": inside(one["sign"], one["room"]), **({"look": inside(one["look"], one["room"])} if "look" in one else {}),
                  "aura": line(f"showcase_{step}_aura"), "layers": [line(f"showcase_{step}_figure"), *([line(f"showcase_{step}_light", moves=0)] if glow is not None else [])]}
    write(file, "u01", book); record(step, one, list(made), got); print(step, got)


if __name__ == "__main__": main(*sys.argv[1:])
