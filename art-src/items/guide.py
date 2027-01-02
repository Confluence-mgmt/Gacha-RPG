"""The guide for a sheet of painted items (T-261): our own signs of today on the flat green ground, four in a row, as large and in the places in which the painter shall give them back. Nothing is bought here.
usage: guide.py <folder>        needs pillow and the pictures of Git LFS"""
import sys
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SIGN, ITEM = "client/Assets/Art/UiKit/Resources/Looks/Plain/Pictures/icon_{}.png", "client/Assets/Game/BattleOverlay/Resources/Looks/Plain/Pictures/item_{}.png"
# Gray is what gets its colors by code afterwards: one seed for three, one fragment for each giant, one stone for each element. Seed and whetstone are bare: the painter copies every form, and their signs are laid on by code.
SHEETS = {"items_1": [ITEM.format("clapper_spear"), ITEM.format("storm_glass"), SIGN.format("powder"), SIGN.format("shard"), ITEM.format("warding_bell"), ITEM.format("cracked_mirror"), ITEM.format("yoke_hammer"), SIGN.format("ingots"),
                      "bare seed", "bare whetstone", SIGN.format("rope"), SIGN.format("gem_small")],
          "items_2": [SIGN.format(n) for n in ("gem_medium", "gem_large", "acorn", "gear_brass", "nails", "ribbon", "hymn", "core")]}
WIDE, HIGH, LARGE, GREEN = 2368, 1776, 430, (0, 255, 0)


def bare(name):
    """Out of things.py, which draws the signs of today: its seed and its stone before a sign lies on them."""
    code = (ROOT / "client/Assets/Art/UiKit/Paint~/things.py").read_text().split("\ncoin, sheet = ")[0]; kit = {"__name__": "things"}; exec(code, kit); shape, poly = kit["shape"], kit["poly"]  # its tools only, it reads and writes nothing so far
    if name == "bare seed": return kit["over"](shape(poly((96, 34), (126, 62), (146, 104), (142, 146), (120, 174), (96, 184), (72, 174), (50, 146), (46, 104), (66, 62)), (150, 150, 156), strong=.7), shape(poly((98, 40), (112, 14), (146, 10), (134, 36)), (112, 112, 118)))
    return kit["over"](shape(poly((12, 124), (56, 92), (180, 112), (140, 150)), (168, 168, 174), strong=.3), shape(poly((12, 124), (140, 150), (140, 182), (12, 156)), (122, 122, 128), strong=.2), shape(poly((140, 150), (180, 112), (180, 144), (140, 182)), (82, 82, 88), strong=.1))


def sheet(files):
    page = Image.new("RGB", (WIDE, HIGH), GREEN); rows = (len(files) + 3) // 4
    for i, file in enumerate(files):
        one = bare(file) if file.startswith("bare") else Image.open(ROOT / file).convert("RGBA"); one = one.crop(one.getchannel("A").getbbox())
        k = LARGE / max(one.size); one = one.resize((round(one.width * k), round(one.height * k)), Image.LANCZOS)
        page.paste(one, (round((i % 4 + .5) * WIDE / 4 - one.width / 2), round((i // 4 + .5) * HIGH / rows - one.height / 2)), one)
    return page


if __name__ == "__main__":
    for name, files in SHEETS.items(): sheet(files).save(Path(sys.argv[1]) / f"{name}.png")
