"""Draws the film of a fight out of the very atlases of the app: what stands where comes from HeroesInTheFightTests.Film (HERO_FILM=<file> dotnet test ...).
    python3 -I art-src/units/film.py <that file> <new folder> [first picture] [pictures]     numbered PNG files, 1080 x 1474, 30 a second: ffmpeg -framerate 30 -i %04d.png film.mp4
Needs Pillow. The enemies are plain shapes, as in the app while they have no art, and there is no effect in it."""
import json, sys
from pathlib import Path
from PIL import Image, ImageDraw
UNITS = Path(__file__).resolve().parents[2] / "client/Assets/Art/Units"
ART = {}


def art(unit):
    if unit not in ART: ART[unit] = (json.loads((UNITS / unit / "animation.json").read_text()), Image.open(UNITS / unit / "atlas_0.png").convert("RGBA"))
    return ART[unit]


def picture(line, size=(1080, 1474)):
    im = Image.new("RGBA", size, (43, 54, 79, 255)); d = ImageDraw.Draw(im); d.rectangle((0, 330, 1080, 600), fill=(59, 69, 92)); d.rectangle((0, 600, 1080, size[1]), fill=(74, 79, 87))
    rows = [r.split(" ") for r in line.split("|")]; who = sorted((r for r in rows if r[0] != "*"), key=lambda r: int(r[5])); hit = {int(r[1]) for r in rows if r[0] == "*"}
    for unit, x, y, scale, flip, order, wide, high, health, action, frame, down, aside in who:
        x, y, scale, flip, wide, high = float(x), float(y), float(scale), flip == "1", float(wide), float(high); shade, _, aside = aside.partition("~"); shade, aside = float(shade), float(aside or 0); side = (shade - aside) * scale * (-1 if flip else 1)
        if action != "-": x += aside * scale * (-1 if flip else 1)
        dark = Image.new("RGBA", size); ImageDraw.Draw(dark).ellipse((x + side - wide * .55, y - wide * .15, x + side + wide * .55, y + wide * .15), fill=(0, 0, 0, 90)); im.alpha_composite(dark)
        if action == "-": d.rounded_rectangle((x - wide * .4, y - high, x + wide * .4, y), 40, fill=(150, 90, 84))
        else:
            say, atlas = art(unit); s = say["actions"][action]["sprites"][int(frame) - 1]; rx, ry, w, h = s["rect"]; ox, oy = s["offset"]; cut = atlas.crop((rx, ry, rx + w, ry + h)); k = round(scale)
            if down == "1": r, g, b, a = cut.split(); cut = Image.merge("RGBA", (r.point(lambda v: v * .62), g.point(lambda v: v * .6), b.point(lambda v: v * .7), a))
            cut = cut.resize((w * k, h * k), Image.NEAREST); dx = (ox - say["pivot"][0] - aside * 1) * k
            if flip: cut = cut.transpose(Image.FLIP_LEFT_RIGHT); dx = -dx - w * k
            im.paste(cut, (round(x + dx), round(y + (oy - say["pivot"][1]) * k)), cut)
        d.rectangle((x - 70, y - high - 30, x + 70, y - high - 18), fill=(13, 15, 23)); d.rectangle((x - 70, y - high - 30, x - 70 + 140 * float(health), y - high - 18), fill=(115, 219, 117) if action != "-" else (237, 92, 82))
    return im.convert("RGB")


if __name__ == "__main__":
    lines = Path(sys.argv[1]).read_text().splitlines(); out = Path(sys.argv[2]); out.mkdir(parents=True, exist_ok=True); first = int(sys.argv[3]) if len(sys.argv) > 3 else 0; many = int(sys.argv[4]) if len(sys.argv) > 4 else len(lines)
    for i, line in enumerate(lines[first:first + many]): picture(line).save(out / f"{i:04d}.png", compress_level=1)
