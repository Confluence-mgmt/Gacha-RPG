"""Lays the words over the pictures of HeroCutInPictures, in the letters and places of the app, and saves them as .png beside them.
usage: words.py <folder>"""
import json, sys
from multiprocessing import Pool
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[3]; LOOK = ROOT / "client/Assets/Art/UiKit/Resources/Looks/Plain"
NAMES = json.loads((ROOT / "strings/names/units.en.json").read_text()); TERMS = json.loads((ROOT / "strings/names.en.json").read_text()); LEVELS = {"Arts": TERMS["arts"], "TrueArts": TERMS["true_arts"], "SuperArts": TERMS["super_arts"]}


def put(pic, text, font, size, x, y, scale, alpha, k, edge):
    if alpha <= 0: return
    f = ImageFont.truetype(str(LOOK / font), max(1, round(size * scale * k))); layer = Image.new("RGBA", pic.size); d = ImageDraw.Draw(layer)
    top, foot = f.getbbox("H")[1], f.getbbox("H")[3]  # Capline: the middle of a capital
    d.text((x * k - f.getlength(text) / 2, y * k - (top + foot) / 2), text, font=f, fill=(255, 246, 226, round(255 * alpha)), stroke_width=round(edge * scale * k), stroke_fill=(26, 13, 58, round(255 * alpha)))
    pic.alpha_composite(layer)


def one(file):
    line, skill, level = file.with_name(file.name + ".txt").read_text().split("\n")[:3]; k, x, y, s, a, lx, ly, ls, la = map(float, line.split()); pic = Image.open(file).convert("RGBA")
    put(pic, NAMES["skill." + skill], "Grenze-800.ttf", 64, x, y, s, a, k, 3); put(pic, LEVELS[level], "BarlowSemiCondensed-700.ttf", 34, lx, ly, ls, la, k, 3)
    pic.convert("RGB").save(file.with_suffix(".png")); file.unlink()


if __name__ == "__main__":
    with Pool(4) as pool: pool.map(one, sorted(Path(sys.argv[1]).glob("*.ppm")))
