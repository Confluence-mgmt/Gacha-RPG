"""Every picture of the app that is made out of the painted items (T-261). No model: cut by cut.py, colored, and badge, crown or sign laid on by code. A sheet that is not bought yet is left out, and its signs stay as they are.
usage: app.py [folder]        writes into the app, or into a folder to look at first. Needs Git LFS, opencv, numpy and pillow: run it with the python of tools/art/post/run.sh"""
import json, sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageChops, ImageDraw

sys.path.insert(0, str(Path(__file__).parent))
from cut import ROOT, sheet  # noqa: E402

SIGNS, ITEMS = (ROOT / "client/Assets" / p / "Resources/Looks/Plain/Pictures" for p in ("Art/UiKit", "Game/BattleOverlay"))
SHEETS = {"items_1": "level-0-1"}  # the try of each sheet that has passed (north_star.json, "items", "passed")
WORN = {"spear": "clapper_spear", "storm_glass": "storm_glass", "seal": "warding_bell", "mirror": "cracked_mirror", "hammer": "yoke_hammer"}
PLAIN = {"powder": "powder", "ingots": "ingots", "rope": "rope", "acorn": "acorn", "button": "gear_brass", "nails": "nails", "ribbon": "ribbon", "hymn": "hymn", "core": "core"}
STONES, ELEMENTS = {"fragment": "shard", "shard": "gem_small", "prism": "gem_medium", "heartstone": "gem_large"}, ("fire", "water", "earth", "light", "dark")
# (dark, middle, light) for what was painted gray. Light is yellow, earth green, as the look has them.
HUE = {"fire": ((44, 4, 10), (214, 44, 30), (255, 206, 150)), "water": ((6, 16, 52), (38, 112, 220), (196, 236, 255)), "earth": ((4, 30, 18), (34, 146, 72), (206, 255, 190)), "light": ((52, 28, 2), (226, 158, 30), (255, 250, 196)), "dark": ((22, 6, 44), (126, 54, 204), (236, 200, 255)),
       "physical": ((36, 10, 8), (164, 74, 56), (240, 190, 168)), "magic": ((20, 10, 40), (112, 82, 176), (222, 206, 250)), "defense": ((8, 18, 38), (76, 110, 164), (206, 226, 248)), "heal": ((8, 30, 14), (78, 142, 86), (208, 240, 204)), "support": ((40, 24, 4), (180, 134, 58), (248, 226, 170)),
       "hp": ((4, 30, 12), (48, 158, 62), (222, 255, 190)), "atk": ((44, 4, 8), (206, 50, 40), (255, 210, 170)), "def": ((6, 14, 48), (46, 104, 208), (200, 234, 255))}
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


def tools():
    """Crown, cross, rim and the like, as Paint~/things.py draws them. It writes nothing when it is only read."""
    import importlib.util, os
    here = os.getcwd(); os.chdir(ROOT); spec = importlib.util.spec_from_file_location("things", ROOT / "client/Assets/Art/UiKit/Paint~/things.py"); kit = importlib.util.module_from_spec(spec); spec.loader.exec_module(kit); os.chdir(here); return kit


def badge(kit, element): return kit.rim(kit.scaled(Image.open(SIGNS / f"element_{element}-element_{element}.png").convert("RGBA").resize((SIZE, SIZE), Image.LANCZOS), 84, 148, 148), 3)


def crown(kit):
    """The painted crown of our own badge (icon_masters), cut off above the dagger."""
    img = Image.open(SIGNS / "icon_masters.png").convert("RGBA"); m = Image.new("L", (img.width * 4, img.height * 4)); k = img.width * 4 / 700
    ImageDraw.Draw(m).polygon([(x * k, y * k) for x, y in ((208, 88), (230, 88), (256, 54), (290, 54), (335, 10), (365, 10), (412, 54), (444, 54), (470, 86), (494, 86), (452, 190), (404, 203), (372, 194), (328, 194), (296, 203), (248, 190))], fill=255)
    img.putalpha(ImageChops.multiply(img.getchannel("A"), m.resize(img.size, Image.LANCZOS))); return kit.rim(kit.scaled(fitted(img, SIZE, SIZE), 112, 96, 40), 2)


def cross(stone):
    """A white cross cut out of the painted whetstone, so that it has a surface like all else."""
    a = np.asarray(fitted(stone, 420, 410).crop((110, 130, 302, 322))).astype("f4"); g = a[..., :3].mean(-1, keepdims=True); a[..., :3] = (150 + (g - g.mean()) * 1.3 + 70).clip(120, 255); a[..., 3] = 255
    m = Image.new("L", (SIZE * 4, SIZE * 4)); ImageDraw.Draw(m).polygon([(x * 4, y * 4) for x, y in ((74, 60), (118, 60), (118, 96), (154, 96), (154, 140), (118, 140), (118, 176), (74, 176), (74, 140), (38, 140), (38, 96), (74, 96))], fill=255)
    img = Image.fromarray(a.round().astype("u1"), "RGBA"); img.putalpha(m.resize((SIZE, SIZE), Image.LANCZOS)); return img


def button(one):
    """As it stands on its button in the fight: large, at the right, cut by the edge, and dark at its foot, where its name is."""
    wide, high = 448, 236; page = Image.new("RGBA", (wide, high)); big = fitted(one, 300, 268); page.paste(big, (190, -32), big); a = np.asarray(page).astype("f4")
    y = np.arange(high)[:, None]; fade = (((y - 140) / 96).clip(0, 1) * .78) * np.ones((1, wide)); alpha = a[..., 3] / 255; out = alpha + fade * (1 - alpha)
    a[..., :3] = (a[..., :3] * (alpha * (1 - fade))[..., None] + np.array((18, 6, 31)) * (fade)[..., None]) / np.maximum(alpha * (1 - fade) + fade, 1e-3)[..., None]; a[..., 3] = out * 255
    x = np.arange(wide)[None]; corner = np.minimum(x, wide - 1 - x) + (high - 1 - y) < 20; a[corner] = 0; return Image.fromarray(a.clip(0, 255).round().astype("u1"), "RGBA")


def made():
    """{file: picture} of all that the passed sheets give."""
    said = json.loads((ROOT / "art-src/items/words.json").read_text())["things"]; things, kit, out = {}, tools(), {}
    for name, tried in SHEETS.items(): things.update(sheet(np.asarray(Image.open(ROOT / f"art-src/units/items/still/{name}/{tried}/generated.png").convert("RGB")).astype("f8"), list(said[name]))[1])
    for thing, one in things.items():
        if thing in WORN: out[ITEMS / f"item_{WORN[thing]}.png"] = fitted(one, ITEM, 218); out[ITEMS / f"item_{WORN[thing]}_cut.png"] = button(one)
        elif thing in PLAIN: out[SIGNS / f"icon_{PLAIN[thing]}.png"] = fitted(one, SIZE, 184)
        elif thing in STONES:
            # One shard is smaller than the pair, and the pair than the cluster.
            name, room = STONES[thing], {"shard": 150, "prism": 168}.get(thing, 180); gray = fitted(one, SIZE, room); out[SIGNS / f"icon_{name}.png"] = gray
            for e in ELEMENTS: out[SIGNS / f"icon_{name}_{e}.png"] = kit.over(kit.scaled(fitted(colored(one, e), SIZE, room), 184, 88, 88), badge(kit, e))
        elif thing == "whetstone":
            for kind, sign, turn in (("physical", "blade", 0), ("magic", "staff", 0), ("defense", "shield", 0), ("heal", "potion", 0), ("support", "horn", 0)):
                slab = fitted(colored(one, kind), SIZE, 184); out[SIGNS / f"icon_stone_{kind}.png"] = kit.over(kit.scaled(slab, 192, 96, 132), kit.rim(kit.scaled(kit.load(sign), 124, 98, 66, turn), 2))
        elif thing == "seed":
            for what, mark in (("hp", None), ("atk", "blade"), ("def", "shield")):
                body = fitted(colored(one, what), SIZE, 184)
                on = kit.rim(kit.scaled(kit.load(mark), 104, 96, 118), 3) if mark else kit.rim(kit.scaled(cross(things["whetstone"]), 118, 96, 116), 3)
                out[SIGNS / f"icon_seed_{what}.png"] = kit.over(body, on)
                out[SIGNS / f"icon_seed_{what}_king.png"] = kit.over(kit.scaled(kit.over(body, on), 160, 96, 112), crown(kit))
    return out


if __name__ == "__main__":
    for file, pic in (all_ := made()).items():
        target = Path(sys.argv[1]) / file.name if len(sys.argv) > 1 else file; target.parent.mkdir(parents=True, exist_ok=True); pic.save(target, optimize=True)
    print(len(all_), "pictures")
