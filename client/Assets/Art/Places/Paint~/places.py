# Paints the places of the fights and cuts out the giant, out of pictures we own (art-src/units/menu/still, Git LFS). Nothing is bought or generated here.
#   python3 -I places.py [folder]      without a folder: into Resources/Places, and the measured grid for the tests
# Needs numpy and pillow. The sizes are those of BattleView/Logic/Places/Place.cs: change both. PlacesTests says so when they differ.
import json, sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[4]
STILL, OUT = ROOT / "art-src/units/menu/still", Path(sys.argv[1]) if len(sys.argv) > 1 else HERE.parent / "Resources/Places"
GRID = ROOT / "client/Assets/Game/BattleView/Tests/Logic/places.json"
FAR, MIDDLE, GROUND, GIANT = (1180, 1573), (1080, 700), (1458, 775), (1080, 1064)
FAR_HORIZON, MIDDLE_FOOT = 787, 40  # rows: where the ground begins on the far picture, and how much of the middle goes on under the ground


def still(name): return Image.open(STILL / name / "level-0-1/generated.png").convert("RGB")
def floats(image): return np.asarray(image).astype("f4") / 255
def image(a): return Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype("u1"))
def ramp(n, stops): return np.interp(np.linspace(0, 1, n), *zip(*stops)).astype("f4")
def size(a, wide, high): return floats(premultiplied(a).resize((wide, high), Image.LANCZOS).convert("RGBA"))
def premultiplied(a): return image(a).convert("RGBa")
def soft(a, r): return floats(premultiplied(a).filter(ImageFilter.GaussianBlur(r)).convert("RGBA")) if a.shape[2] == 4 else floats(image(a).filter(ImageFilter.GaussianBlur(r)))


def cut(name):
    """Away with the flat green. What is half green is half clear, and what is left there has no more green than red or blue: no edge of the key stays."""
    a = floats(still(name))
    key = np.median(np.concatenate([a[:12].reshape(-1, 3), a[-12:].reshape(-1, 3)]) if name != "field_a_ground" and name != "field_b_ground" else a[:12].reshape(-1, 3), 0)
    green = np.clip((a[..., 1] - np.maximum(a[..., 0], a[..., 2])) / (key[1] - max(key[0], key[2])), 0, 1)
    solid = 1 - np.clip((green - .06) / .6, 0, 1)
    color = (a - key * (1 - solid[..., None])) / np.maximum(solid[..., None], .25)
    color[..., 1] = np.minimum(color[..., 1], np.maximum(color[..., 0], color[..., 2]))
    # One pixel of the edge goes too: there the painter had mixed the key in already. At twice the size nobody misses it.
    alpha = Image.fromarray((solid * 255).astype("u1")).filter(ImageFilter.MinFilter(3)).filter(ImageFilter.GaussianBlur(.7))
    return np.dstack([np.clip(color, 0, 1), floats(alpha) * (solid > 0)])


def trimmed(a, least=.1):
    rows, columns = np.where((a[..., 3] > least).any(1))[0], np.where((a[..., 3] > least).any(0))[0]
    return a[rows[0]:rows[-1] + 1, columns[0]:columns[-1] + 1]


def graded(a, light=1., flat=0., around=.2, gray=0., tint=(1, 1, 1)):
    """Darker by light, less contrast by flat (toward `around`), paler by gray. Numbers or columns of rows."""
    a = a.copy()
    rows = lambda v: np.broadcast_to(np.asarray(v, "f4").reshape(-1, 1, 1), (a.shape[0], 1, 1))
    c = a[..., :3]
    lum = (c * np.array([.2126, .7152, .0722], "f4")).sum(-1, keepdims=True)
    c = c + (lum - c) * rows(gray)
    c = c * rows(light) * np.array(tint, "f4")
    c = c + (around * np.array(tint, "f4") - c) * rows(flat)
    a[..., :3] = np.clip(c, 0, 1)
    return a


SEAMS, DARKS, WIDE = .33, .85, 14  # so much is left of what is lighter and of what is darker than the stone round it, and how far "round it" reaches, in pixels


def quiet(a):
    """The stones stay, the lines between them no longer glow: what stands out from its surroundings is pulled toward them (T-265). Figures are small and full of detail, so the field behind them is calm."""
    rest = soft(a, WIDE)
    # without the glow itself, or its surroundings would keep the light of it
    rest = soft(np.minimum(a, rest), WIDE)
    d = a - rest
    lum = (d * np.array([.2126, .7152, .0722], "f4")).sum(-1, keepdims=True)
    warm = d[..., :1] - d[..., 2:]
    share = np.where((lum > 0) | (warm > .05), SEAMS, DARKS)
    share = floats(image(np.repeat(share.astype("f4"), 3, -1)).filter(ImageFilter.GaussianBlur(1)))
    return np.clip(rest + d * share, 0, 1)


def over(below, above, x, y):
    h, w = above.shape[:2]
    x0, y0, x1, y1 = max(0, x), max(0, y), min(below.shape[1], x + w), min(below.shape[0], y + h)
    if x1 <= x0 or y1 <= y0: return
    part, there = above[y0 - y:y1 - y, x0 - x:x1 - x], below[y0:y1, x0:x1]
    a = part[..., 3:] + there[..., 3:] * (1 - part[..., 3:])
    there[..., :3] = np.where(a > 0, (part[..., :3] * part[..., 3:] + there[..., :3] * there[..., 3:] * (1 - part[..., 3:])) / np.maximum(a, 1e-4), 0)
    there[..., 3:] = a


def far(name, horizon, light, flat, around, blur, gray, tint):
    """The sky, so that the row `horizon` (a share of the picture) lies where the ground begins."""
    a = floats(still(name)); h, w = a.shape[:2]
    k = max(FAR[0] / w, FAR_HORIZON / (horizon * h), (FAR[1] - FAR_HORIZON) / ((1 - horizon) * h))
    a = floats(image(a).resize((round(w * k), round(h * k)), Image.LANCZOS))
    top, left = round(horizon * a.shape[0]) - FAR_HORIZON, (a.shape[1] - FAR[0]) // 2
    a = a[top:top + FAR[1], left:left + FAR[0]]
    return graded(soft(a, blur), ramp(FAR[1], light), ramp(FAR[1], flat), around, gray, tint)


def dusk():
    sky = far("field_a_far2", .47, [(0, .9), (.3, .8), (.5, .58), (1, .45)], [(0, .05), (.35, .18), (.5, .28), (1, .5)], .16, 1.6, .05, (.95, .92, 1.08))
    ruin = cut("field_a_mid2")
    # The floor of the ruin ends in a cliff. What is below its flat part goes.
    full = np.where((ruin[..., 3] > .9).mean(1) > .97)[0]
    ruin = trimmed(ruin[:full[-1] - 3])
    k = MIDDLE[0] / ruin.shape[1]
    ruin = size(ruin, MIDDLE[0], round(ruin.shape[0] * k))
    middle = np.zeros((MIDDLE[1], MIDDLE[0], 4), "f4")
    over(middle, ruin, 0, MIDDLE[1] - ruin.shape[0])
    middle = graded(soft(middle, .9), ramp(MIDDLE[1], [(0, .8), (.45, .72), (.9, .6), (1, .45)]), ramp(MIDDLE[1], [(0, .36), (1, .44)]), .15, .2, (.92, .9, 1.1))
    floor = ground("field_a_ground", [(0, .7), (.25, .92), (.7, 1), (1, .6)], [(0, .45), (.3, .2), (1, .15)], .18, .15, (.95, .93, 1.08))
    return sky, middle, floor


def day():
    sky = far("field_b_far", .53, [(0, .6), (.3, .62), (.5, .56), (1, .5)], [(0, .1), (.35, .3), (.5, .4), (1, .5)], .42, 1.8, 0, (.86, .98, 1.16))
    middle = np.zeros((MIDDLE[1], MIDDLE[0], 4), "f4")
    # The arches of the ruin, by day of pale stone, and clouds that lie at the edge of the floor.
    ruin = trimmed(cut("field_a_mid2"))
    h, w = ruin.shape[:2]
    for part, left in ((ruin[:round(h * .43), :round(w * .185)], True), (ruin[:round(h * .5), round(w * .815):], False)):
        part = part.copy()
        # Only the stone above the crystals and the statue. It ends softly, in the clouds.
        part[..., 3] *= ramp(part.shape[0], [(0, 1), (.8, 1), (1, 0)])[:, None]
        part = graded(part, 1.55, 0, 0, .92, (1.0, 1.0, 1.06))
        k = 560 / (h * .82)
        part = size(part, round(part.shape[1] * k), round(part.shape[0] * k))
        over(middle, part, 0 if left else MIDDLE[0] - part.shape[1], 60)
    bank = trimmed(cut("cloud_bank"))
    bank = graded(bank, 1.75, 0, 0, .9, (.95, 1, 1.07))
    for x, y, wide, flip in ((-330, 335, 800, False), (610, 350, 820, True), (150, 505, 780, False), (-560, 500, 820, True), (760, 505, 820, False)):
        one = size(bank, wide, round(bank.shape[0] * wide / bank.shape[1]))
        over(middle, one[:, ::-1] if flip else one, x, y)
    mist = np.zeros_like(middle); mist[..., :3] = (.8, .88, .97); mist[..., 3] = ramp(MIDDLE[1], [(0, 0), (.78, 0), (.9, .85), (1, 1)])[:, None]
    over(middle, mist, 0, 0)
    middle = graded(soft(middle, 1.2), ramp(MIDDLE[1], [(0, .66), (.6, .64), (1, .55)]), ramp(MIDDLE[1], [(0, .38), (.6, .44), (1, .52)]), .45, 0, (.8, .97, 1.24))
    floor = ground("field_b_ground", [(0, .56), (.3, .54), (.75, .52), (1, .36)], [(0, .5), (.3, .35), (1, .3)], .36, 0, (.92, .98, 1.1), 34)
    return sky, middle, floor


def ground(name, light, flat, around, gray, tint, mist=3):
    a = cut(name)
    solid = np.where((a[..., 3] > .98).mean(1) > .995)[0]
    a = a[solid[0] + 2:, :, :3]  # from the first whole row on: nothing of the key is left
    a = floats(image(a).resize(GROUND, Image.LANCZOS))
    a = graded(quiet(soft(a, .8)), ramp(GROUND[1], light), ramp(GROUND[1], flat), around, gray, tint)
    # Its far end is soft: a hard edge would crawl when the camera moves, and by day it looks like two pictures joined, so there it goes into the clouds, here more and there less.
    # Under it the middle layer goes on for 40 rows.
    wave = np.convolve(np.random.default_rng(7).random(a.shape[1] + 180), np.hanning(181) / np.hanning(181).sum(), "valid")
    far = mist * (1 if mist < 9 else np.interp(wave, (wave.min(), wave.max()), (.45, 1)))
    share = np.clip((np.arange(a.shape[0], dtype="f4")[:, None] + 1) / (np.broadcast_to(far, a.shape[1])[None] + 1), 0, 1)
    alpha = (share * share * (3 - 2 * share)).astype("f4")
    return np.dstack([a, alpha])


def giant():
    a = cut("boss_giant2")
    # Where his fire met the green the painter made it yellow. At his edge it gets the orange back that it has inside.
    edge = floats(Image.fromarray((a[..., 3] * 255).astype("u1")).filter(ImageFilter.MinFilter(15))) < .98
    a[..., 1] = np.where(edge, np.minimum(a[..., 1], np.maximum(a[..., 0] * .52, a[..., 2])), a[..., 1])
    # The violet light at his rim is of a night that only one place has. Darkened it is the outline that every figure has, and he no longer looks cut out.
    violet = edge & (a[..., 2] > a[..., 1] * 1.12) & (a[..., 2] > a[..., 0] * .6)
    a[..., :3] = np.where(violet[..., None], a[..., :3] * np.array([.26, .24, .2], "f4"), a[..., :3])
    a = trimmed(a, .4)
    k = min((GIANT[0] - 24) / a.shape[1], (GIANT[1] - 12) / a.shape[0])
    a = size(a, round(a.shape[1] * k), round(a.shape[0] * k))
    o = np.zeros((GIANT[1], GIANT[0], 4), "f4")
    over(o, a, (GIANT[0] - a.shape[1]) // 2, GIANT[1] - 6 - a.shape[0])
    return o


def bled(a):
    """What is nearly clear goes, for its color is a guess. The right color under the clear pixels: else the filter of the graphics card draws a dark line round everything."""
    if a.shape[2] == 3: return np.dstack([a, np.ones(a.shape[:2], "f4")])
    a = a.copy(); a[a[..., 3] < 6 / 255] = 0
    a[..., 1] = np.minimum(a[..., 1], np.maximum(a[..., 0], a[..., 2]))  # making it smaller has guessed colors too
    c, w = a[..., :3] * a[..., 3:], a[..., 3:].copy()
    out = a.copy()
    out[a[..., 3] < 1 / 255, :3] = 0
    h, w0 = a.shape[:2]
    for r in (4, 16, 64):
        def spread(v):
            small = (w0 // r + 1, h // r + 1)
            return np.dstack([np.asarray(Image.fromarray(v[..., i]).resize(small, Image.BOX).resize((w0, h), Image.BILINEAR)) for i in range(v.shape[2])])
        cb, wb = spread(c), spread(w)
        need = (a[..., 3] < 1 / 255) & (wb[..., 0] > 1e-3) & (out[..., :3].sum(-1) == 0)
        out[need, :3] = np.clip(cb[need] / wb[need], 0, 1)
    return out


def grid(a, wide):
    """What the tests on a machine without Git LFS measure: means of places, RGBA in hex."""
    if a.shape[2] == 3: a = np.dstack([a, np.ones(a.shape[:2], "f4")])
    high = round(wide * a.shape[0] / a.shape[1])
    small = np.asarray(premultiplied(a).resize((wide, high), Image.BOX).convert("RGBA"))
    return {"size": [a.shape[1], a.shape[0]], "grid": [wide, high], "rows": [row.tobytes().hex() for row in small]}


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    pictures = {}
    for name, layers in (("dusk", dusk()), ("day", day())):
        for part, a in zip(("far", "middle", "ground"), layers): pictures[f"{name}_{part}"] = a
    pictures["giant"] = giant()
    for name, a in pictures.items(): image(bled(a)).save(OUT / f"{name}.png", optimize=True)
    if len(sys.argv) < 2: GRID.write_text(json.dumps({name: grid(a, 90) for name, a in pictures.items()}, indent=0) + "\n")
    print(*(f"{n} {a.shape[1]}x{a.shape[0]}" for n, a in pictures.items()), sep="\n")
