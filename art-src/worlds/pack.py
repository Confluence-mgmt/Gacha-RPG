"""The drawings of the enemies, as tools/art/post read them back into pixels, become the pictures of the app (T-241). Nothing is bought or generated here.

  python3 -I art-src/worlds/pack.py [folder]     from art-src/worlds/pixels into the app and the measured numbers for the tests; with a folder: from there, and into its "out"

One picture for each body in the colors of each element: three drawings beside each other in two rows, in the order of EnemyPose. The sizes are those of
BattleView/Logic/Enemies/EnemyFigures.cs: change both. Needs numpy and pillow.
"""
import hashlib
import json
import sys
import uuid
from pathlib import Path

import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OURS = len(sys.argv) < 2
FROM = HERE / "pixels" if OURS else Path(sys.argv[1])
OUT = ROOT / "client/Assets/Art/Enemies/Resources/Enemies" if OURS else FROM / "out"
MEASURED = ROOT / "client/Assets/Game/BattleView/Tests/Logic/enemies.json" if OURS else FROM / "enemies.json"

WIDE, HIGH, ACROSS, FEET = 240, 192, 3, (120, 180)
FRAME, SOLES = 256, (128, 232)
POSES = ("stand", "breath", "wind_up", "strike", "struck", "down")
BODIES = {"hound": ("fire", "water", "earth", "light", "dark"), "shield": ("fire", "water", "earth"), "mage": ("fire", "water", "earth"), "knight": ("fire", "water", "earth")}
# Row of the frame above which the body sinks by one pixel when he breathes out: what stands on the ground stays there.
BREATHES = {"hound": 200, "shield": 190, "mage": 214, "knight": 186}
# What was bought is crimson with orange light. Of each element: hue of the cloth and steel, how strong, how light; the same of what glows. OKLCH, as in CSS.
LIGHTS = {"fire": None, "water": ((250, 1.0, 1.06), (205, .8, 1.08)), "earth": ((145, .8, 1.06), (115, 1.0, 1.06)), "light": ((85, .75, 1.45), (95, .6, 1.16)), "dark": ((300, 1.0, 1.0), (330, 1.0, 1.0))}
CLOTH, GLOW, COLORED = (0, 37), (37, 78), .055


def to_lch(rgb):
    c = rgb / 255.0
    c = np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
    lms = np.cbrt(c @ np.array([[.4122214708, .5363325363, .0514459929], [.2119034982, .6806995451, .1073969566], [.0883024619, .2817188376, .6299787005]]).T)
    lab = lms @ np.array([[.2104542553, .7936177850, -.0040720468], [1.9779984951, -2.4285922050, .4505937099], [.0259040371, .7827717662, -.8086757660]]).T
    return np.stack([lab[..., 0], np.hypot(lab[..., 1], lab[..., 2]), np.degrees(np.arctan2(lab[..., 2], lab[..., 1])) % 360], -1)


def to_rgb(lch):
    """Too strong a color for a screen loses strength, never its hue."""
    light, much, hue = lch[..., 0], lch[..., 1].copy(), np.radians(lch[..., 2])
    for _ in range(40):
        lab = np.stack([light, much * np.cos(hue), much * np.sin(hue)], -1)
        lms = (lab @ np.array([[1, .3963377774, .2158037573], [1, -.1055613458, -.0638541728], [1, -.0894841775, -1.2914855480]]).T) ** 3
        c = lms @ np.array([[4.0767416621, -3.3077115913, .2309699292], [-1.2684380046, 2.6097574011, -.3413193965], [-.0041960863, -.7034186147, 1.7076147010]]).T
        beyond = (c.min(-1) < -.0005) | (c.max(-1) > 1.0005)
        if not beyond.any(): break
        much = np.where(beyond, much * .94, much)
    c = np.clip(c, 0, 1)
    return np.round(np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055) * 255).astype(np.uint8)


def dressed(picture, element):
    """The same drawing in the lights of an element. Steel, grey cloth, gold and the outline stay."""
    if LIGHTS[element] is None: return picture
    out, lch = picture.copy(), to_lch(picture[..., :3].astype(float))
    hue, colored = lch[..., 2], (lch[..., 1] > COLORED) & (picture[..., 3] > 0)
    hue = np.where(hue > 340, 0, hue)
    for (low, high), (to, much, light) in zip((CLOTH, GLOW), LIGHTS[element]):
        mine = colored & (hue >= low) & (hue < high)
        lch[mine] = np.stack([np.minimum(.97, lch[mine][:, 0] * light), lch[mine][:, 1] * much, np.full(int(mine.sum()), float(to))], -1)
        out[mine, :3] = to_rgb(lch[mine])
    return out


def breath(stand, row):
    out = stand.copy()
    out[1:row + 1] = stand[:row]
    out[0] = 0
    return out


def read(body, pose):
    if pose == "breath": return breath(read(body, "stand"), BREATHES[body])
    picture = np.array(Image.open(FROM / f"{body}_{pose}.png").convert("RGBA"))
    assert picture.shape == (FRAME, FRAME, 4), (body, pose, picture.shape)
    assert set(np.unique(picture[..., 3])) <= {0, 255}, (body, pose, "half clear pixels")
    picture[picture[..., 3] == 0] = 0
    return picture


def crested(body_pose, picture):
    """The captain is the knight with a crest. Where it sits on his helmet in each drawing, and to which side it falls, stands in crest.json."""
    about = json.loads((HERE / "crest.json").read_text())
    out, (x, y, turn) = picture.copy(), about["at"][body_pose]
    for (dx, dy), color in crest(about):
        a = np.radians(turn)
        px, py = round(x + dx * np.cos(a) - dy * np.sin(a)), round(y + dx * np.sin(a) + dy * np.cos(a))
        for qx, qy in ((px, py), (px + 1, py)) if turn else ((px, py),):
            if 0 <= qx < FRAME and 0 <= qy < FRAME and (color[3] == 1 or out[qy, qx, 3] == 0): out[qy, qx] = (*color[:3], 255)
    return out


def crest(about):
    rows, colors = about["rows"], {k: tuple(v) for k, v in about["colors"].items()}
    foot = about["foot"]
    # The outline first: what has color lies over it.
    cells = [((c - foot[0], r - foot[1]), colors[ch]) for r, row in enumerate(rows) for c, ch in enumerate(row) if ch != "."]
    return sorted(cells, key=lambda cell: sum(cell[1][:3]))


def cell_of(picture, name):
    left, top = SOLES[0] - FEET[0], SOLES[1] - FEET[1]
    cell = picture[top:top + HIGH, left:left + WIDE]
    lost = int((picture[..., 3] > 0).sum() - (cell[..., 3] > 0).sum())
    if lost: raise SystemExit(f"{name}: {lost} pixels lie outside its cell")
    return cell


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    measured = {}
    for body, elements in BODIES.items():
        if not (FROM / f"{body}_stand.png").exists():
            print(f"{body}: not drawn yet, so he stays a plain shape and EveryEnemyHasAFigure stays red")
            continue
        drawings = {pose: read(body, pose) for pose in POSES}
        kinds = {body: drawings}
        if body == "knight" and (HERE / "crest.json").exists():
            kinds["captain"] = {pose: breath(crested("stand", drawings["stand"]), BREATHES[body]) if pose == "breath" else crested(pose, drawings[pose]) for pose in POSES}
        for kind, all_of in kinds.items():
            for element in elements:
                sheet = np.zeros((HIGH * 2, WIDE * ACROSS, 4), np.uint8)
                for i, pose in enumerate(POSES):
                    x, y = i % ACROSS * WIDE, i // ACROSS * HIGH
                    sheet[y:y + HIGH, x:x + WIDE] = dressed(cell_of(all_of[pose], f"{kind} {pose}"), element)
                file = OUT / f"{kind}_{element}.png"
                # What Unity knows a file by. It never changes once it is there.
                if OURS and not (meta := OUT / f"{file.name}.meta").exists(): meta.write_text(f"fileFormatVersion: 2\nguid: {uuid.uuid4().hex}\n", newline="\n")
                Image.fromarray(sheet).save(file, optimize=True)
                measured[file.stem] = {"sha256": hashlib.sha256(file.read_bytes()).hexdigest(), "size": [sheet.shape[1], sheet.shape[0]], "colors": len(np.unique(sheet[sheet[..., 3] > 0][:, :3], axis=0)),
                                       "drawings": {pose: bounds(sheet[i // ACROSS * HIGH:, i % ACROSS * WIDE:][:HIGH, :WIDE]) for i, pose in enumerate(POSES)}}
    MEASURED.write_text(json.dumps(measured, indent=1) + "\n")
    print(len(measured), "pictures in", OUT)


def bounds(cell):
    """left, top, right, bottom of what is drawn, the last two not in it, and how many pixels."""
    rows, columns = np.nonzero(cell[..., 3])
    return [int(columns.min()), int(rows.min()), int(columns.max()) + 1, int(rows.max()) + 1, len(rows)]


if __name__ == "__main__": main()
