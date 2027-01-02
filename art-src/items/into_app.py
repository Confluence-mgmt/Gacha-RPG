"""Every picture of the app that is made out of the painted items (T-261). No model: cut by cut.py, colored, and badge, crown or sign laid on by code. A sheet that is not bought yet is left out, and its signs stay as they are.
usage: into_app.py [folder]        writes into the app, or into a folder to look at first. Needs Git LFS, opencv, numpy and pillow: run it with the python of tools/art/post/run.sh"""
import json, sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter

sys.path.insert(0, str(Path(__file__).parent))
from cut import ROOT, sheet  # noqa: E402

SIGNS, ITEMS = (ROOT / "client/Assets" / p / "Resources/Looks/Plain/Pictures" for p in ("Art/UiKit", "Game/BattleOverlay"))
SHEETS = {"items_1": "level-0-1", "items_2": "level-0-1"}  # the try of each sheet that has passed (north_star.json, "items", "passed")
WORN = {"spear": "clapper_spear", "storm_glass": "storm_glass", "seal": "warding_bell", "mirror": "cracked_mirror", "hammer": "yoke_hammer", "vial": "mending_chime", "horn": "tuning_fork"}
# Of these there is an old one with 3 stars and a polished one with 4 as well, and each looks like what it is: dull and scratched, clean with a glint, and the best in a golden light. Where the glint sits, in the picture of 240.
THREE = {"spear": (172, 60), "storm_glass": (85, 62), "seal": (112, 92), "vial": (92, 104), "horn": (66, 92)}
SHINES = {**THREE, "mirror": (104, 70), "hammer": (92, 60)}
# The sheet of 27 December 2026 that vial and horn come from, and was the measure for the two others.
FIRST, ON_IT = "art-src/units/menu/still/signs_3/level-0-1/generated.png", "blade staff bow shield vial tome lantern horn ring boots heart armour".split()
PLAIN = {"powder": "powder", "ingots": "ingots", "rope": "rope", "acorn": "acorn", "button": "gear_brass", "nails": "nails", "ribbon": "ribbon", "hymn": "hymn", "core": "core"}
STONES, ELEMENTS = {"fragment": "shard", "shard": "gem_small", "prism": "gem_medium", "heartstone": "gem_large"}, ("fire", "water", "earth", "light", "dark")
# (dark, middle, light) for what was painted gray. Light is yellow, earth green, as the look has them.
HUE = {"fire": ((44, 4, 10), (214, 44, 30), (255, 206, 150)), "water": ((6, 16, 52), (38, 112, 220), (196, 236, 255)), "earth": ((4, 30, 18), (34, 146, 72), (206, 255, 190)), "light": ((52, 28, 2), (226, 158, 30), (255, 250, 196)), "dark": ((22, 6, 44), (126, 54, 204), (236, 200, 255)),
       "physical": ((36, 10, 8), (164, 74, 56), (240, 190, 168)), "magic": ((20, 10, 40), (112, 82, 176), (222, 206, 250)), "defense": ((8, 18, 38), (76, 110, 164), (206, 226, 248)), "heal": ((8, 30, 14), (78, 142, 86), (208, 240, 204)), "support": ((40, 24, 4), (180, 134, 58), (248, 226, 170)),
       "hp": ((4, 30, 12), (48, 158, 62), (222, 255, 190)), "atk": ((44, 4, 8), (206, 50, 40), (255, 210, 170)), "def": ((10, 28, 80), (70, 142, 240), (220, 244, 255))}
# The hottest of a glowing crack: full of color, for nearly white all five were alike, blue and violet above all.
GLOW = {"fire": (255, 128, 60), "water": (70, 205, 255), "earth": (110, 255, 120), "light": (255, 226, 90), "dark": (206, 84, 255)}
SIZE, ITEM = 192, 240


def fitted(one, side, room):
    """The thing whole in the middle of a clear picture, `room` large at its longest."""
    img = Image.fromarray(one, "RGBA") if isinstance(one, np.ndarray) else one; img = img.crop(img.getchannel("A").getbbox()); k = room / max(img.size)
    a = np.asarray(img).astype("f4"); a[..., :3] *= a[..., 3:] / 255; parts = [Image.fromarray(a[..., i]).resize((round(img.width * k), round(img.height * k)), Image.LANCZOS) for i in range(4)]
    a = np.dstack([np.asarray(p) for p in parts]); alpha = a[..., 3:].clip(0, 255); a = np.dstack([(a[..., :3] * 255 / np.maximum(alpha, 1)).clip(0, 255), alpha]).round().astype("u1")
    page = Image.new("RGBA", (side, side)); page.paste(Image.fromarray(a, "RGBA"), ((side - a.shape[1]) // 2, (side - a.shape[0]) // 2)); return page


def colored(one, hue):
    """What was painted gray, in a color: dark stays dark, the middle takes it, the light shines. The violet edge light of the painter goes into it."""
    a = one.astype("f4"); g = a[..., :3] @ np.array([.35, .5, .15], "f4"); solid = a[..., 3] > 200; low, high = np.percentile(g[solid], (3, 98)); t = ((g - low) / (high - low)).clip(0, 1)[..., None] ** .8
    dark, mid, light = (np.array(c, "f4") for c in HUE[hue]); a[..., :3] = np.where(t < .55, dark + (mid - dark) * t / .55, mid + (light - mid) * (t - .55) / .45); return a.round().astype("u1")


def glowing(one, hue):
    """A piece of a giant: the rock stays gray, and its cracks burn in the color of the element. All in one color it was a prism at 48 pixels (a judge, 2 January 2027)."""
    import cv2
    a = one.astype("f4"); g = cv2.GaussianBlur(a[..., :3].mean(-1), (0, 0), 1); inside = cv2.distanceTransform(np.pad((a[..., 3] > 200).astype("u1"), 1), cv2.DIST_L2, 5)[1:-1, 1:-1]
    thin = cv2.morphologyEx(g, cv2.MORPH_BLACKHAT, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (19, 19))) * ((inside - 8) / 8).clip(0, 1)  # darker than both its sides: a crack, and no shade
    n, label, stats, _ = cv2.connectedComponentsWithStats((thin > 47).astype("u1"), connectivity=8); long = np.isin(label, [i for i in range(1, n) if np.hypot(*stats[i, 2:4]) > 70]).astype("f4")
    line = cv2.GaussianBlur(cv2.dilate(long, np.ones((3, 3))), (0, 0), 1.3).clip(0, 1); core = (line * 1.25).clip(0, 1)[..., None]; halo = (cv2.GaussianBlur(line, (0, 0), 7) * 1.5).clip(0, .85)[..., None]; far = (cv2.GaussianBlur(line, (0, 0), 22) * 1.3).clip(0, .4)[..., None]
    mid, light = np.array(HUE[hue][1], "f4"), np.array(GLOW[hue], "f4"); c = a[..., :3].mean(-1, keepdims=True) * np.array((.98, .98, 1.02)) * 1.08
    for share, much in ((far, .5), (halo, 1.1)): c = c * (1 - share) + (c * .3 + mid * much) * share
    a[..., :3] = (c * (1 - core) + light * core).clip(0, 255); return a.round().astype("u1")


def bare(one):
    """The seed without its leaf, which would look out between the points of the crown."""
    a = one.copy(); solid = a[..., 3] > 100; widths = solid.sum(1); high = np.nonzero(widths)[0]; top = high[0] + round(.2 * len(high)); a[:top] = 0
    y, x = np.mgrid[0:a.shape[0], 0:a.shape[1]]; row = np.nonzero(solid[top + 30])[0]; a[(y < top + 70) & (x > np.median(row) + 60) & (y < top + 20)] = 0; return a


def tools():
    """Crown, cross, rim and the like, as Paint~/things.py draws them. It writes nothing when it is only read."""
    import importlib.util, os
    here = os.getcwd(); os.chdir(ROOT); spec = importlib.util.spec_from_file_location("things", ROOT / "client/Assets/Art/UiKit/Paint~/things.py"); kit = importlib.util.module_from_spec(spec); spec.loader.exec_module(kit); os.chdir(here); return kit


def badge(kit, element): return kit.rim(kit.scaled(Image.open(SIGNS / f"element_{element}-element_{element}.png").convert("RGBA").resize((SIZE, SIZE), Image.LANCZOS), 84, 148, 148), 3)


def crown(kit):
    """The painted crown of our own badge (icon_masters), cut off above the dagger."""
    img = Image.open(SIGNS / "icon_masters.png").convert("RGBA"); m = Image.new("L", (img.width * 4, img.height * 4)); k = img.width * 4 / 700
    ImageDraw.Draw(m).polygon([(x * k, y * k) for x, y in ((208, 88), (230, 88), (256, 54), (290, 54), (335, 10), (365, 10), (412, 54), (444, 54), (470, 86), (494, 86), (452, 190), (404, 203), (372, 194), (328, 194), (296, 203), (248, 190))], fill=255)
    img.putalpha(ImageChops.multiply(img.getchannel("A"), m.resize(img.size, Image.LANCZOS))); return kit.rim(kit.scaled(fitted(img, SIZE, SIZE), 106, 96, 42), 2)


def cross(stone):
    """A white cross cut out of the painted whetstone, so that it has a surface like all else."""
    import cv2
    a = np.asarray(fitted(stone, 420, 410).crop((110, 130, 302, 322))).astype("f4"); g = a[..., :3].mean(-1, keepdims=True); y, x = np.mgrid[0:SIZE, 0:SIZE] / SIZE
    m = Image.new("L", (SIZE * 4, SIZE * 4)); ImageDraw.Draw(m).polygon([(x * 4, y * 4) for x, y in ((74, 60), (118, 60), (118, 96), (154, 96), (154, 140), (118, 140), (118, 176), (74, 176), (74, 140), (38, 140), (38, 96), (74, 96))], fill=255)
    m = m.resize((SIZE, SIZE), Image.LANCZOS); deep = cv2.distanceTransform((np.asarray(m) > 128).astype("u1"), cv2.DIST_L2, 5); up, left = np.gradient(cv2.GaussianBlur(np.minimum(deep, 9), (0, 0), 1.5))
    # Lit from the upper left as sword and shield are, with a beveled edge and violet in its shade.
    light = (1.06 - .42 * (x * .5 + y * .7) + (up + left) * .24)[..., None] + (g - g.mean()) / 190; a[..., :3] = np.array((250, 240, 222)) * light + np.array((26, 0, 60)) * (1 - light).clip(0, 1); a[..., 3] = 255
    img = Image.fromarray(a.clip(0, 255).round().astype("u1"), "RGBA"); img.putalpha(m); return img


def on(under, thing, strong=.6):
    """A thing lies on another one: with its shade on it, or it looks pasted there."""
    shade = Image.new("RGBA", (SIZE, SIZE), (10, 4, 24, 0)); a = ImageChops.offset(thing.getchannel("A"), 4, 7).filter(ImageFilter.GaussianBlur(5)).point(lambda v: v * strong); shade.putalpha(ImageChops.multiply(a, under.getchannel("A")))
    out = under.copy(); out.alpha_composite(shade); out.alpha_composite(thing); return out


def crowned(kit, stones):
    """The heartstone wears the crown that marks the great seeds. Three stones beside two were the same to a judge at 48 pixels, and a stand below them was half hidden by the badge (2 January 2027)."""
    return on(kit.scaled(fitted(stones, SIZE, 146), SIZE, 96, 116), crown(kit), .5)


def old(one, seed):
    """3 stars: the color has gone and the shine with it, rust or dirt in clouds, and scratches. Each of its own, and the same every time."""
    import cv2
    a = one.astype("f4"); h, w = a.shape[:2]; dice = np.random.RandomState(seed); cloud = lambda size: cv2.resize(dice.rand(h // size + 2, w // size + 2).astype("f4"), (w, h), interpolation=cv2.INTER_CUBIC)
    g = a[..., :3].mean(-1, keepdims=True); c = (g + (a[..., :3] - g) * .42) * .74 + np.array((16, 13, 10)); c = np.minimum(c, 150 + (c - 150) * .35)
    rust = ((cloud(46) * .6 + cloud(17) * .4 - .52) * 5).clip(0, 1)[..., None] * .62; c = c * (1 - rust) + (g * np.array((.62, .36, .2)) + np.array((26, 10, 2))) * rust; m = Image.new("L", (w * 2, h * 2)); pen = ImageDraw.Draw(m)
    for _ in range(13): x, y = dice.randint(0, w * 2), dice.randint(0, h * 2); turn, long = dice.normal(-.8, .35), dice.randint(50, 170); pen.line((x, y, x + long * np.cos(turn), y + long * np.sin(turn)), fill=int(dice.randint(130, 235)), width=int(dice.randint(2, 6)))
    scratch = np.asarray(m.resize((w, h), Image.LANCZOS)).astype("f4")[..., None] / 255; a[..., :3] = (c * (1 - scratch * .55) + np.array((196, 186, 170)) * scratch * .55).clip(0, 255); return a.round().astype("u1")


def glint(page, at, size):
    """A star of light on its brightest place."""
    y, x = np.mgrid[-1:1:size * 1j, -1:1:size * 1j]; ray = lambda u, v: np.exp(-(np.abs(u) * 26) ** .9) * (1 - np.abs(v)).clip(0, 1) ** 2; star = (ray(x, y) + ray(y, x) + np.exp(-(np.hypot(x, y) * 6) ** 2)).clip(0, 1)
    light = np.dstack([np.full((size, size, 3), (255, 255, 246)), star * 255]).astype("u1"); layer = Image.new("RGBA", page.size); layer.paste(Image.fromarray(light, "RGBA"), (at[0] - size // 2, at[1] - size // 2)); return Image.alpha_composite(page, layer)


def golden(page):
    """5 stars: it stands in a golden light that ends at nothing."""
    alpha = page.getchannel("A"); wide, near = (np.asarray(alpha.filter(ImageFilter.MaxFilter(grow)).filter(ImageFilter.GaussianBlur(soft))).astype("f4") for grow, soft in ((9, 7), (7, 1.2))); k = (near / 255)[..., None]
    light = np.dstack([np.array((255, 176, 40)) * (1 - k) + np.array((255, 226, 120)) * k, np.maximum(wide * .85, near)]); return Image.alpha_composite(Image.fromarray(light.clip(0, 255).astype("u1"), "RGBA"), page)


def states(thing, one):
    """{before its name: the thing, whole and large} of all that there are of it."""
    seed = list(WORN).index(thing) + 3; dull = old(one, seed); at = SHINES[thing]; best = lambda side, room: glint(golden(fitted(one, side, room)), tuple(round(v * side / ITEM) for v in at), round(70 * side / ITEM))
    clean = lambda side, room: glint(fitted(one, side, room), tuple(round(v * side / ITEM) for v in at), round(96 * side / ITEM))
    return {"": best, **({"worn_": lambda side, room: fitted(dull, side, room), "polished_": clean} if thing in THREE else {})}


def button(big):
    """As it stands on its button in the fight: large, at the right, cut by the edge, and dark at its foot, where its name is."""
    wide, high = 448, 236; page = Image.new("RGBA", (wide, high)); page.paste(big, (190, -32), big); a = np.asarray(page).astype("f4")
    y = np.arange(high)[:, None]; fade = (((y - 140) / 96).clip(0, 1) * .78) * np.ones((1, wide)); alpha = a[..., 3] / 255; out = alpha + fade * (1 - alpha)
    a[..., :3] = (a[..., :3] * (alpha * (1 - fade))[..., None] + np.array((18, 6, 31)) * (fade)[..., None]) / np.maximum(alpha * (1 - fade) + fade, 1e-3)[..., None]; a[..., 3] = out * 255
    x = np.arange(wide)[None]; corner = np.minimum(x, wide - 1 - x) + (high - 1 - y) < 20; a[corner] = 0; return Image.fromarray(a.clip(0, 255).round().astype("u1"), "RGBA")


def painted():
    """{thing: its picture} off every sheet that has passed."""
    said = json.loads((ROOT / "art-src/items/words.json").read_text())["things"]; things = {}
    for name, tried in SHEETS.items(): things.update(sheet(np.asarray(Image.open(ROOT / f"art-src/units/items/still/{name}/{tried}/generated.png").convert("RGB")).astype("f8"), list(said[name]))[1])
    first = sheet(np.asarray(Image.open(ROOT / FIRST).convert("RGB")).astype("f8"), ON_IT)[1]; return {**things, "vial": first["vial"], "horn": first["horn"]}


def made():
    """{file: picture} of all that the passed sheets give."""
    import os
    here = os.getcwd(); os.chdir(ROOT)  # things.py looks for its signs from there
    things, kit, out = painted(), tools(), {}
    for thing, one in things.items():
        if thing in WORN:
            for state, made_ in states(thing, one).items(): out[ITEMS / f"item_{state}{WORN[thing]}.png"] = made_(ITEM, 204); out[ITEMS / f"item_{state}{WORN[thing]}_cut.png"] = button(made_(300, 264))
        elif thing in PLAIN: out[SIGNS / f"icon_{PLAIN[thing]}.png"] = fitted(one, SIZE, 184)
        elif thing in STONES:
            # A shard is a splinter: much smaller than the pair, so that one seen alone is not taken for the other (a judge at 48).
            name, room = STONES[thing], {"shard": 112, "prism": 174}.get(thing, 180); whole = (lambda pic: crowned(kit, pic)) if thing == "heartstone" else (lambda pic: fitted(pic, SIZE, room)); gray = whole(one); out[SIGNS / f"icon_{name}.png"] = gray
            for e in ELEMENTS: out[SIGNS / f"icon_{name}_{e}.png"] = kit.over(kit.scaled(whole((glowing if thing == "fragment" else colored)(one, e)), 184, 88, 88), badge(kit, e))
        elif thing == "whetstone":
            for kind, sign, turn in (("physical", "blade", 0), ("magic", "staff", 0), ("defense", "shield", 0), ("heal", "potion", 0), ("support", "horn", 0)):
                slab = fitted(colored(one, kind), SIZE, 184); out[SIGNS / f"icon_stone_{kind}.png"] = on(kit.scaled(slab, 192, 96, 132), kit.rim(kit.scaled(kit.load(sign), 124, 98, 66, turn), 2))
        elif thing == "seed":
            for what, mark in (("hp", None), ("atk", "blade"), ("def", "shield")):
                body = fitted(colored(one, what), SIZE, 184)
                sign = kit.rim(kit.scaled(kit.load(mark), {"shield": 88}.get(mark, 104), 96, 120), 3) if mark else kit.rim(kit.scaled(cross(things["whetstone"]), 112, 96, 118), 2)
                out[SIGNS / f"icon_seed_{what}.png"] = on(body, sign)
                great = on(kit.scaled(fitted(bare(colored(one, what)), SIZE, 148), SIZE, 96, 118), kit.scaled(sign, 166, 96, 112)); out[SIGNS / f"icon_seed_{what}_king.png"] = on(great, crown(kit), .5)
    os.chdir(here); return out


if __name__ == "__main__":
    for file, pic in (all_ := made()).items():
        target = Path(sys.argv[1]) / file.name if len(sys.argv) > 1 else file; target.parent.mkdir(parents=True, exist_ok=True); pic.save(target, optimize=True)
    print(len(all_), "pictures")
