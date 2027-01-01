"""Draws the film of a fight out of the very atlases of the app: what stands where comes from HeroesInTheFightTests.Film (HERO_FILM=<file> dotnet test ...).
    python3 -I art-src/units/film.py <that file> <new folder> [first picture] [pictures]     numbered PNG files, 1080 x 1474, 60 a second: ffmpeg -framerate 60 -i %04d.png film.mp4
Needs Pillow. The enemies are plain shapes, as in the app while they have no art, and there is no effect in it."""
import json, os, sys
from pathlib import Path
from PIL import Image, ImageDraw
UNITS = Path(os.environ.get("HERO_ART") or Path(__file__).resolve().parents[2] / "client/Assets/Art/Units")     # HERO_ART: another folder with the same files, for a film from before
ART = {}


def art(unit):
    if unit not in ART: ART[unit] = (json.loads((UNITS / unit / "animation.json").read_text()), Image.open(UNITS / unit / "atlas_0.png").convert("RGBA"))
    return ART[unit]


def lay(im, cut, offset, pivot, x, y, scale, flip, turn, back, wide, high, up, color=None, alpha=1):
    """One picture of a play, leaning about his soles or his middle as in FrameLooks.Lay. color: an after-image."""
    k = round(scale); side = 520 * k; layer = Image.new("RGBA", (side, side)); cx, cy = side // 2, side * 2 // 3; cut = cut.resize((cut.width * k, cut.height * k), Image.NEAREST)
    layer.paste(cut, (cx + (offset[0] - pivot[0]) * k, cy + (offset[1] - pivot[1]) * k))
    if back: layer = layer.transpose(Image.FLIP_LEFT_RIGHT)
    if (wide, high) != (1, 1): layer = layer.transform(layer.size, Image.AFFINE, (1 / wide, 0, cx - cx / wide, 0, 1 / high, cy - cy / high), Image.NEAREST)
    if turn: layer = layer.rotate(-turn if back else turn, Image.NEAREST, center=(cx, cy - min(55, up) * k))
    if color: r, g, b, a = layer.split(); layer = Image.merge("RGBA", [c.point(lambda v, t=t: int(v * .35 + t * .65)) for c, t in zip((r, g, b), color)] + [a.point(lambda v: int(v * alpha))])
    if flip: layer = layer.transpose(Image.FLIP_LEFT_RIGHT)
    left, top = round(x - cx), round(y - cy); whole = Image.new("RGBA", im.size); whole.paste(layer, (left, top)); im.alpha_composite(whole)


TINT = dict(fire=(230, 102, 71), water=(77, 148, 235), earth=(102, 184, 97), light=(235, 204, 107), dark=(158, 107, 214))
ELEMENT = dict(u02="water", u03="dark", u04="earth", u05="light", u07="earth", u08="fire", u10="water", u14="light", u15="dark")


def picture(line, size=(1080, 1474)):
    im = Image.new("RGBA", size, (43, 54, 79, 255)); d = ImageDraw.Draw(im); d.rectangle((0, 330, 1080, 600), fill=(59, 69, 92)); d.rectangle((0, 600, 1080, size[1]), fill=(74, 79, 87))
    rows = [r.split(" ") for r in line.split("|")]; who = sorted((r for r in rows if r[0] != "*"), key=lambda r: int(r[5])); hit = {int(r[1]) for r in rows if r[0] == "*"}
    for unit, x, y, scale, flip, order, wide, high, health, action, frame, down, aside, *play in who:
        x, y, scale, flip, wide, high = float(x), float(y), float(scale), flip == "1", float(wide), float(high); shade, _, aside = aside.partition("~"); shade, aside = float(shade), float(aside or 0); side = (shade - aside) * scale * (-1 if flip else 1)
        if action != "-": x += aside * scale * (-1 if flip else 1)
        dark = Image.new("RGBA", size); ImageDraw.Draw(dark).ellipse((x + side - wide * .55, y - wide * .15, x + side + wide * .55, y + wide * .15), fill=(0, 0, 0, 90)); im.alpha_composite(dark)
        if action == "-": d.rounded_rectangle((x - wide * .4, y - high, x + wide * .4, y), 40, fill=(150, 90, 84))
        elif play:
            say, atlas = art(unit); s = say["actions"][action]["sprites"][int(frame) - 1]; rx, ry, w, h = s["rect"]; cut = atlas.crop((rx, ry, rx + w, ry + h)); wx, up, turn, back, across, tall = (float(v) for v in play[:6]); way = -1 if flip else 1; ghosts = play[6:]
            for i in range(len(ghosts), 0, -1):
                gx, gy = (float(v) for v in ghosts[i - 1].split(","))
                if abs(gx - wx) + abs(gy - up) > 5: lay(im, cut, s["offset"], say["pivot"], x + gx * scale * way, y - gy * scale, scale, flip, turn, back, across, tall, up, TINT[ELEMENT[unit]], .4 * (1 - i / (len(ghosts) + 1)))
            lay(im, cut, s["offset"], say["pivot"], x + wx * scale * way, y - up * scale, scale, flip, turn, back, across, tall, up); x += wx * scale * way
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
