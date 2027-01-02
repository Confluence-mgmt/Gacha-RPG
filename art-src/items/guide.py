"""The plans for the painted items (T-261): our own signs of today on the flat green ground, as large and in the places in which the painter shall give them back. Nothing is bought here.
Today these signs are the painted ones, so it makes other plans now: those that were sent lie in art-src/units/items/still/plan_*, and the signs they show in git before T-261 was merged.
usage: guide.py <folder>        needs pillow and the pictures of Git LFS. It writes plan_<sheet>, plan_<sheet>_second (square, for the painter who gives only squares) and plan_<thing>, and prints the list"""
import json, sys
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SIGN, ITEM = "client/Assets/Art/UiKit/Resources/Looks/Plain/Pictures/icon_{}.png", "client/Assets/Game/BattleOverlay/Resources/Looks/Plain/Pictures/item_{}.png"
# Gray is what gets its colors by code afterwards: one seed for three, one fragment for each giant, one stone for each element. Seed and whetstone are bare: the painter copies every form, and their signs are laid on by code.
LOOKS = {"spear": ITEM.format("clapper_spear"), "storm_glass": ITEM.format("storm_glass"), "powder": SIGN.format("powder"), "fragment": SIGN.format("shard"), "seal": ITEM.format("warding_bell"), "mirror": ITEM.format("cracked_mirror"),
         "hammer": ITEM.format("yoke_hammer"), "ingots": SIGN.format("ingots"), "seed": "bare seed", "whetstone": "bare whetstone", "rope": SIGN.format("rope"), "shard": SIGN.format("gem_small"), "prism": SIGN.format("gem_medium"),
         "heartstone": SIGN.format("gem_large"), "acorn": SIGN.format("acorn"), "button": SIGN.format("gear_brass"), "nails": SIGN.format("nails"), "ribbon": SIGN.format("ribbon"), "hymn": SIGN.format("hymn"), "core": SIGN.format("core")}
GREEN = (0, 255, 0)


def bare(name):
    """Out of things.py, which draws the signs of today: its seed and its stone before a sign lies on them."""
    code = (ROOT / "client/Assets/Art/UiKit/Paint~/things.py").read_text().split("\ncoin, sheet = ")[0]; kit = {"__name__": "things"}; exec(code, kit); shape, poly = kit["shape"], kit["poly"]  # its tools only, it reads and writes nothing so far
    if name == "bare seed": return kit["over"](shape(poly((96, 34), (126, 62), (146, 104), (142, 146), (120, 174), (96, 184), (72, 174), (50, 146), (46, 104), (66, 62)), (150, 150, 156), strong=.7), shape(poly((98, 40), (112, 14), (146, 10), (134, 36)), (112, 112, 118)))
    return kit["over"](shape(poly((12, 124), (56, 92), (180, 112), (140, 150)), (168, 168, 174), strong=.3), shape(poly((12, 124), (140, 150), (140, 182), (12, 156)), (122, 122, 128), strong=.2), shape(poly((140, 150), (180, 112), (180, 144), (140, 182)), (82, 82, 88), strong=.1))


def page(things, wide, high, large):
    """Four in a row, each so large at its longest."""
    out = Image.new("RGB", (wide, high), GREEN); columns = min(4, len(things)); rows = -(-len(things) // 4)
    for i, thing in enumerate(things):
        file = LOOKS[thing]; one = bare(file) if file.startswith("bare") else Image.open(ROOT / file).convert("RGBA"); one = one.crop(one.getchannel("A").getbbox())
        k = large / max(one.size); one = one.resize((round(one.width * k), round(one.height * k)), Image.LANCZOS)
        out.paste(one, (round((i % 4 + .5) * wide / columns - one.width / 2), round((i // 4 + .5) * high / rows - one.height / 2)), one)
    return out


if __name__ == "__main__":
    folder = Path(sys.argv[1]); said = json.loads((ROOT / "art-src/items/words.json").read_text())["things"]
    for sheet, things in said.items():
        todo = {sheet: (list(things), 2368, 1776, 430), sheet + "_second": (list(things), 2048, 2048, 400), **{t: ([t], 1024, 1024, 780) for t in things}}
        for name, how in todo.items(): page(*how).save(folder / f"plan_{name}.png", optimize=True); print(name)
