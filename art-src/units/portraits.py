"""The pictures of the ten heroes for the menus, cut out of their approved key pictures (T-212). Nothing is painted, no model draws.
    UNITS_WORK=<folder> python3 art-src/units/portraits.py cut [u01 ...]    cuts the heroes off their ground. isnet.onnx must lie there: isnet-anime.onnx of github.com/danielgatis/rembg (docs/BORROWED.md)
    UNITS_WORK=<folder> python3 art-src/units/portraits.py make [u01 ...]   writes client/Assets/Game/Units/Resources/Looks/Plain/Pictures. The same files every time
Needs Pillow and numpy, for `cut` onnxruntime too, and first: git lfs pull of the key_art that each figure.json names.

Four for each hero. hero_face: a card. hero_head: the same close up, with cut corners (ruling R77). hero_bust: head and shoulders with room above, for a high card. hero_stand: all of him on 5 x 6, the shape of
every place of the menus for a whole figure. In the first three the eyes lie at the same height, in the middle, and from eyes to mouth it is equally far, so nobody is nearer than another."""
import json, math, os, sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "client/Assets/Game/Units/Resources/Looks/Plain/Pictures"
WORK = Path(os.environ.get("UNITS_WORK", "."))
# In shares of the square round the head that figure.json marks: the middle between the eyes, and how far the mouth lies under it. By eye, in that square enlarged.
EYES = dict(u01=(.45, .655, .20), u02=(.38, .65, .20), u03=(.54, .70, .24), u04=(.38, .685, .19), u05=(.31, .635, .23), u07=(.34, .48, .19), u08=(.35, .67, .17), u10=(.42, .705, .16), u14=(.42, .515, .21), u15=(.35, .55, .29))
ELEMENTS = dict(u01="fire", u02="water", u03="dark", u04="earth", u05="light", u06="fire", u07="earth", u08="fire", u10="water", u14="light", u15="dark", none="none")
COLORS = dict(fire=("#F2545B", "#8E1230"), water=("#4B9CF5", "#123A9E"), earth=("#2FB98A", "#07543F"), light=("#F6A93C", "#A8420F"), dark=("#9A66E8", "#3A1478"), none=("#8C86A2", "#3B3452"))
rgb = lambda h: np.array([int(h[i:i + 2], 16) for i in (1, 3, 5)], "f4")


def cut(units):
    import onnxruntime as ort
    few = ort.SessionOptions(); few.intra_op_num_threads = 2; net = ort.InferenceSession(str(WORK / "isnet.onnx"), few)
    for u in units:
        im = Image.open(ROOT / json.loads((ROOT / f"art-src/units/{u}/figure.json").read_text())["key_art"]).convert("RGB")
        a = np.asarray(im.resize((1024, 1024), Image.LANCZOS)).astype("f4"); a = a / a.max() - np.array([.485, .456, .406], "f4")
        m = net.run(None, {net.get_inputs()[0].name: a.transpose(2, 0, 1)[None].astype("f4")})[0][0, 0]; m = (m - m.min()) / (m.max() - m.min())
        im.putalpha(Image.fromarray((np.clip((m - .2) / .65, 0, 1) * 255).astype("u1")).resize(im.size, Image.LANCZOS)); im.save(WORK / f"{u}.png")      # what is hardly there is ground


def shadow():
    """Tamsin (u06) is not painted yet: her own outline out of art-src/outlines, dark before the light of her fire."""
    a = 255 - np.asarray(Image.open(ROOT / "art-src/outlines/shapes/u06.png").convert("L")); inside = Image.fromarray(a)
    near = np.asarray(inside.filter(ImageFilter.GaussianBlur(max(2, inside.height // 260)))).astype("f4") / 255; rim = np.clip((1 - near) * 2.2, 0, 1)[..., None] * (a[..., None] > 127)
    down = np.linspace(0, 1, a.shape[0])[:, None, None]; body = rgb("#4E1030") * (1 - down) + rgb("#220A2A") * down
    return Image.fromarray(np.dstack([(body * (1 - rim) + rgb("#FFC45C") * rim).astype("u1"), a]))


def ground(size, element, eye):
    """Rays in the color of the element, brightest behind the head."""
    top, low = map(rgb, COLORS[element]); y, x = np.mgrid[0:size * 2, 0:size * 2] / (size * 2)
    far = np.hypot(x - .5, y - eye); a = low + (top - low) * np.clip(1.15 - far * 1.5, 0, 1)[..., None]
    ray = (np.cos(np.arctan2(y - eye, x - .5) * 18) > .2)[..., None] * .27; a = a * (1 - ray) + 255 * ray
    return Image.fromarray(np.clip(a, 0, 255).astype("u1")).resize((size, size), Image.LANCZOS).convert("RGBA")


def placed(im, size, at, mouth, eye):
    """at: the eyes in im. mouth: from eyes to mouth there. Here that is a 14th of the picture times what the place asks for."""
    k = mouth[1] / mouth[0]; w = size / k; box = (at[0] - w / 2, at[1] - w * eye, at[0] + w / 2, at[1] + w * (1 - eye))
    pad = Image.new("RGBA", (im.width + 2 * int(w), im.height + 2 * int(w))); pad.paste(im, (int(w), int(w)))
    return pad.convert("RGBa").resize((size, size), Image.LANCZOS, tuple(v + int(w) for v in box), reducing_gap=3).convert("RGBA")


def with_glow(back, front, much=.55):
    light = Image.new("RGBA", front.size, (255, 255, 255, 0)); light.putalpha(front.getchannel("A").filter(ImageFilter.GaussianBlur(front.width / 64)).point(lambda v: round(v * much)))
    back.alpha_composite(light); back.alpha_composite(front); return back


def write(name, im): OUT.mkdir(parents=True, exist_ok=True); im.save(OUT / f"{name}.png", optimize=True)


def make(u):
    kind = ELEMENTS[u]
    if u == "none":                                    # whoever this app does not know yet: a hood, and nobody's face
        im = sign = Image.open(ROOT / "client/Assets/Art/UiKit/Resources/Looks/Plain/Pictures/icon_hooded.png").convert("RGBA")
    elif u == "u06": im = shadow(); im = im.crop(im.getbbox()); at, mouth = (im.width * HEAD_06[0], im.height * HEAD_06[1]), im.height * HEAD_06[2]
    else:
        im = Image.open(WORK / f"{u}.png"); say = json.loads((ROOT / f"art-src/units/{u}/figure.json").read_text())["face"]; (cx, cy), h = say["centre"], say["height"]
        ex, ey, m = EYES[u]; at, mouth = (cx + (ex - .5) * h, cy + (ey - .5) * h), m * h
    LOOK = ROOT / "client/Assets/Art/UiKit/Resources/Looks/Plain/Pictures"
    face = (lambda size, share, eye: sign.resize((size, size), Image.LANCZOS)) if u == "none" else lambda size, share, eye: with_glow(ground(size, kind, eye), placed(im, size, at, (mouth, size * share), eye))
    write("hero_face_" + u, face(512, .076, .5).convert("RGB")); write("hero_bust_" + u, face(512, .094, .56).convert("RGB"))
    head, c = face(320, .15, .5), 320 * 4 * .11; big = Image.new("L", (1280, 1280)); ImageDraw.Draw(big).polygon([(c, 0), (1280 - c, 0), (1280, c), (1280, 1280 - c), (1280 - c, 1280), (c, 1280), (0, 1280 - c), (0, c)], fill=255)
    head.putalpha(big.resize((320, 320), Image.LANCZOS)); write("hero_head_" + u, head)
    if u == "u01": im = Image.open(LOOK / "figure.png").convert("RGBA")   # her burning blade is no figure to the net: the one of Home has it, out of the same key picture
    a = np.asarray(im)[..., 3] > 100; ys, xs = np.nonzero(a.any(1))[0], np.nonzero(a.any(0))[0]; whole = im.crop((int(xs[0]), int(ys[0]), int(xs[-1]) + 1, int(ys[-1]) + 1))
    wide, high = 800, 960; k = min((wide - 16) / whole.width, (high - 24) / whole.height); size = (round(whole.width * k), round(whole.height * k)); on = Image.new("RGBA", (wide, high))
    on.paste(whole.convert("RGBa").resize(size, Image.LANCZOS).convert("RGBA"), ((wide - size[0]) // 2, high - 12 - size[1])); write("hero_stand_" + u, on)


HEAD_06 = (.42, .27, .055)

if __name__ == "__main__":
    what, units = sys.argv[1], sys.argv[2:]
    if what == "cut": cut(units or list(EYES))
    else:
        for unit in units or list(ELEMENTS): make(unit)
