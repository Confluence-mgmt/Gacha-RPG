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
SHAPES = ROOT / "client/Assets/Game/BattleView/Tests/Logic/enemy_silhouettes.json" if OURS else FROM / "enemy_silhouettes.json"
MEASURED = ROOT / "client/Assets/Game/BattleView/Tests/Logic/enemies.json" if OURS else FROM / "enemies.json"

WIDE, HIGH, ACROSS, FEET = 240, 192, 3, (120, 180)
FRAME, SOLES = 256, (128, 232)
POSES = ("stand", "breath", "wind_up", "strike", "struck", "down")
BODIES = {"hound": ("fire", "water", "earth", "light", "dark"), "shield": ("fire", "water", "earth"), "mage": ("fire", "water", "earth"), "knight": ("fire", "water", "earth")}
# Row of the frame above which the body sinks by one pixel when he breathes out: what stands on the ground stays there.
BREATHES = {"hound": 200, "shield": 190, "mage": 212, "knight": 186}
# tools/art/post centres a whole drawing, weapon and all. So many pixels aside, and up, that the body keeps its place: forward in a blow, back when struck, the weapon still inside the cell.
MOVED = {"knight_wind_up": (-6, 0), "knight_strike": (24, 0), "knight_struck": (-16, 0), "knight_down": (8, 0), "shield_strike": (8, 0), "mage_stand": (0, -8), "mage_wind_up": (-34, 0), "mage_strike": (6, 0)}
# The beaten knight knelt nearly as high as he stands. Left of the blade so many rows are taken out of his thigh, and all above sinks; the arm goes behind the blade there, so sword, fist and guard stay.
SINKS = {"knight_down": {"row": 220, "rows": 5, "left_of": 158, "guard": (slice(135, 142), slice(154, 158))}}
# A column of a drawing belongs to the body when so many of its pixels are drawn. The mace and a slanted blade have fewer, chest and tower shield many more. Who lies is counted whole, and the hound, who has no weapon.
BODY = 34
# A color with so many pixels is a plain area that gets more tones.
PLAIN = 350
# The guard of the sword is 23 wide, blade, grip and staff less.
UPRIGHT = 25
# The captain is the knight with a stiff comb over his helmet, ivory in a gold band (docs/CAMPAIGN.md, the Empire). For each drawing: the middle of his neck, and how far the head is turned.
HEADS = {"stand": (128, 144, 0), "wind_up": (133, 142, -4), "strike": (87, 155, 10), "struck": (154, 155, -22), "down": (122, 170, 26)}
# What was bought is crimson with orange light. Of each element: hue of the cloth and steel, how strong, how light; the same of what glows. OKLCH, as in CSS.
LIGHTS = {"fire": None, "water": ((250, 1.0, 1.06), (205, .8, 1.08)), "earth": ((145, .8, 1.06), (115, 1.0, 1.06)), "light": ((85, .75, 1.45), (95, .6, 1.16)), "dark": ((300, 1.0, 1.0), (330, 1.0, 1.0))}
CLOTH, GLOW, COLORED = (0, 37), (37, 78), .055
# The mage has no gold, and the lightest face of his crystal is nearly yellow. The gold of the knight's sword is weaker than his ember, and stays.
WIDER, GOLD = {"mage": (37, 95)}, {"knight": (55, .145)}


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


def dressed(picture, element, body):
    """The same drawing in the lights of an element. Steel, grey cloth, gold and the outline stay."""
    if LIGHTS[element] is None: return picture
    out, lch = picture.copy(), to_lch(picture[..., :3].astype(float))
    hue, colored = lch[..., 2], (lch[..., 1] > COLORED) & (picture[..., 3] > 0)
    hue = np.where(hue > 340, 0, hue)
    if body in GOLD: colored &= (hue < GOLD[body][0]) | (lch[..., 1] > GOLD[body][1])
    for (low, high), (to, much, light) in zip((CLOTH, WIDER.get(body, GLOW)), LIGHTS[element]):
        mine = colored & (hue >= low) & (hue < high)
        lch[mine] = np.stack([np.minimum(.97, lch[mine][:, 0] * light), lch[mine][:, 1] * much, np.full(int(mine.sum()), float(to))], -1)
        out[mine, :3] = to_rgb(lch[mine])
    return out


def finished(picture):
    """
    As the heroes are drawn (two blind judges of T-241: black lines and flat cloth made another game of them). The lines take the color of what they go round, darker at the outer edge. And each large plain area
    gets a lighter tone under the edge that the light meets, from above and before him, and a darker one over the other, each with a row of single pixels where it ends. No pixel is added or taken away.
    """
    out, there, rgb = picture.copy(), picture[..., 3] > 0, picture[..., :3].astype(float)
    dark = there & (rgb.max(-1) < 46)
    clear = ~there

    def seen(mask, down, right):
        """Is there one of these so far from here?"""
        moved = np.zeros_like(mask)
        rows, columns = mask.shape
        moved[max(0, -down):rows - max(0, down), max(0, -right):columns - max(0, right)] = mask[max(0, down):rows + min(0, down), max(0, right):columns + min(0, right)]
        return moved

    near = [(i, j) for i in (-1, 0, 1) for j in (-1, 0, 1) if (i, j) != (0, 0)]
    total, many, outer = np.zeros_like(rgb), np.zeros(dark.shape), np.zeros_like(dark)
    for i, j in near:
        beside = seen(there & ~dark, i, j)
        total += np.where(beside[..., None], np.roll(rgb, (-i, -j), (0, 1)), 0)
        many += beside
        outer |= seen(clear, i, j)
    line = dark & (many > 0)
    mixed = to_lch(total[line] / many[line][:, None])
    mixed[:, 0] = np.where(outer[line], .24, .30)
    mixed[:, 1] = np.minimum(mixed[:, 1] * .55, .085)
    mixed = np.stack([mixed[:, 0], np.round(mixed[:, 1] / .0425) * .0425, np.round(mixed[:, 2] / 30) * 30 % 360], -1)   # few colors
    out[line, :3] = to_rgb(mixed)

    edge = dark | clear
    checker = np.indices(dark.shape).sum(0) % 2 == 0
    colors, sizes = np.unique(picture[there & ~dark][:, :3], axis=0, return_counts=True)
    for color, size in zip(colors, sizes):
        if size < PLAIN: continue
        mine = there & (picture[..., :3] == color).all(-1)
        lit, soft = [np.any([seen(edge, -k, j) for k in range(1, far + 1) for j in (0, k // 2)], 0) for far in (2, 4)]
        deep, dim = [np.any([seen(edge, k, -j) for k in range(1, far + 1) for j in (0, k // 2, k)], 0) for far in (3, 5)]
        tone = to_lch(color[None].astype(float))[0]
        for where, light in ((mine & (deep | (dim & checker)), .86), (mine & ~deep & (lit | (soft & checker)), 1.13)):
            out[where, :3] = to_rgb(np.array([[tone[0] * light, tone[1], tone[2]]]))[0]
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
    if sinks := SINKS.get(f"{body}_{pose}"):
        row, rows, side = sinks["row"], sinks["rows"], sinks["left_of"]
        whole = picture.copy()
        picture[rows:row + rows, :side], picture[:rows, :side] = whole[:row, :side], 0
        guard = whole[sinks["guard"]]
        picture[sinks["guard"]] = np.where(guard[..., 3:] > 0, guard, picture[sinks["guard"]])
        above = (slice(sinks["guard"][0].stop, sinks["guard"][0].stop + rows), sinks["guard"][1])      # what the guard was drawn on went down with him
        picture[above] = whole[above]
    dx, dy = MOVED.get(f"{body}_{pose}", (0, 0))
    moved = np.zeros_like(picture)
    moved[max(0, dy):FRAME + min(0, dy), max(0, dx):FRAME + min(0, dx)] = picture[max(0, -dy):FRAME - max(0, dy), max(0, -dx):FRAME - max(0, dx)]
    if (moved[..., 3] > 0).sum() != (picture[..., 3] > 0).sum(): raise SystemExit(f"{body} {pose}: MOVED pushes a part of him out")
    return moved


def crested(pose, picture):
    """
    The comb sits on the helmet: each of its pixels asks how far it is from the steel of his dome, so the gold band follows that in every drawing, and the tufts stand on the band. The short black crest he was
    drawn with goes first, or it would show under the comb. Blade, hands and arms stay before it.
    """
    x, y, turn = HEADS[pose]
    dx, dy = MOVED.get(f"knight_{pose}", (0, 0))
    rows, columns = np.mgrid[:FRAME, :FRAME]
    a = np.radians(turn)
    right, down = columns - x - dx, rows - y - dy
    u, v = right * np.cos(a) + down * np.sin(a) + 2, -right * np.sin(a) + down * np.cos(a) + 17
    far, angle = np.hypot(u, v), np.degrees(np.arctan2(u, -v))                                        # 0 is up, less than 0 is behind
    there, rgb = picture[..., 3] > 0, picture[..., :3].astype(int)
    cloth = there & (to_lch(rgb.astype(float))[..., 1] > COLORED) & (rgb.max(-1) >= 100)
    dome = cloth & (far < 21) & (v < 12)
    dome_rows, dome_columns = np.nonzero(dome)
    near = np.hypot(rows[..., None] - dome_rows, columns[..., None] - dome_columns).min(-1) if len(dome_rows) else far
    inside = (angle > -116) & (angle < 40) & (far > 15)
    old = there & inside & (near > 1.5) & (far < 36) & (rgb.max(-1) < 90) & ~held(rgb, there, near)
    out = picture.copy()
    out[old] = 0
    free = out[..., 3] == 0
    ends = 15.5 - np.clip(-angle - 60, 0, 60) * .07
    band, tufts = inside & (near >= 1.5) & (near < 5), inside & (near >= 5) & (near < ends)
    shape = band | tufts
    edge = np.zeros_like(shape)
    for i, j in ((0, 1), (0, -1), (1, 0), (-1, 0)): edge |= np.roll(shape, (i, j), (0, 1))
    line = np.abs(angle / 12 - np.round(angle / 12)) * 12 * np.pi / 180 * far < .6                       # between two tufts
    for where, color in ((edge & ~shape, (32, 26, 32)), (tufts, (238, 230, 212)), (tufts & ((near < 7.5) | (angle < -70)), (196, 184, 170)), (tufts & line, (146, 132, 128)),
                         (band, (240, 184, 64)), (band & (near < 2.9), (176, 112, 36))):
        out[where & free] = (*color, 255)
    return out


def held(rgb, there, near):
    """Dark pixels of blade, gloves and grip: they hang together with light steel or gold, and the old crest does not."""
    light = there & (rgb.max(-1) >= 90)
    light &= near > 3
    around = light.copy()
    for i in range(-2, 3):
        for j in range(-2, 3): around |= np.roll(light, (i, j), (0, 1))
    return around


def cell_of(picture, name):
    left, top = SOLES[0] - FEET[0], SOLES[1] - FEET[1]
    cell = picture[top:top + HIGH, left:left + WIDE]
    lost = int((picture[..., 3] > 0).sum() - (cell[..., 3] > 0).sum())
    if lost: raise SystemExit(f"{name}: {lost} pixels lie outside its cell")
    return cell


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    measured, shapes = {}, {}
    for body, elements in BODIES.items():
        if not (FROM / f"{body}_stand.png").exists():
            print(f"{body}: not drawn yet, so he stays a plain shape and EveryEnemyHasAFigure stays red")
            continue
        drawings = {pose: read(body, pose) for pose in POSES}
        kinds = {body: drawings}
        if body == "knight":
            kinds["captain"] = drawings
        for kind, plain in kinds.items():
            for element in elements:
                all_of = {pose: dressed(finished(drawing), element, body) for pose, drawing in plain.items()}
                # The comb comes last: ivory and gold are the same in every element.
                if kind == "captain": all_of = {pose: breath(crested("stand", all_of["stand"]), BREATHES[body]) if pose == "breath" else crested(pose, all_of[pose]) for pose in POSES}
                sheet = np.zeros((HIGH * 2, WIDE * ACROSS, 4), np.uint8)
                for i, pose in enumerate(POSES):
                    x, y = i % ACROSS * WIDE, i // ACROSS * HIGH
                    sheet[y:y + HIGH, x:x + WIDE] = cell_of(all_of[pose], f"{kind} {pose}")
                shapes[kind] = {pose: shape(cell_of(all_of[pose], pose)) for pose in POSES}
                file = OUT / f"{kind}_{element}.png"
                # What Unity knows a file by. It never changes once it is there.
                if OURS and not (meta := OUT / f"{file.name}.meta").exists(): meta.write_text(f"fileFormatVersion: 2\nguid: {uuid.uuid4().hex}\n", newline="\n")
                Image.fromarray(sheet).save(file, optimize=True)
                measured[file.stem] = {"sha256": hashlib.sha256(file.read_bytes()).hexdigest(), "size": [sheet.shape[1], sheet.shape[0]], "colors": len(np.unique(sheet[sheet[..., 3] > 0][:, :3], axis=0)),
                                       "drawings": {pose: bounds(sheet[i // ACROSS * HIGH:, i % ACROSS * WIDE:][:HIGH, :WIDE]) for i, pose in enumerate(POSES)},
                                       "head": {pose: head(cell_of(all_of[pose], pose)) for pose in POSES},
                                       "reach": {pose: reach(cell_of(drawings["stand" if pose == "breath" else pose], pose), body == "hound" or pose == "down") for pose in POSES}}
    MEASURED.write_text(json.dumps(measured, indent=1) + "\n")
    SHAPES.write_text("{\n" + ",\n".join(f' "{kind}": {{\n' + ",\n".join(f'  "{pose}": {json.dumps(one)}' for pose, one in of.items()) + "\n }" for kind, of in shapes.items()) + "\n}\n")
    print(len(measured), "pictures in", OUT)


def bounds(cell):
    """left, top, right, bottom of what is drawn, the last two not in it, and how many pixels."""
    rows, columns = np.nonzero(cell[..., 3])
    return [int(columns.min()), int(rows.min()), int(columns.max()) + 1, int(rows.max()) + 1, len(rows)]


def shape(cell):
    """What is solid, as BattleView/Tests/silhouettes.py says it for the heroes, and turned to the left like them: cells of 4 x 4 pixels, x and y seen from the feet."""
    turned = cell[:, ::-1, 3] > 0
    left, top, right, bottom, _ = bounds(cell[:, ::-1])
    wide, rows = -(-(right - left) // 16) * 4, []
    for y in range(top, bottom, 4):
        bits = 0
        for x in range(wide): bits = bits * 2 + int(turned[y:y + 4, left + x * 4:left + x * 4 + 4].sum() >= 8)
        rows.append(f"{bits:0{wide // 4}x}")
    return {"x": left - (WIDE - FEET[0]), "y": top - FEET[1], "right": right - (WIDE - FEET[0]), "cells": rows}


def head(cell):
    """The highest row of the cell with more in it than an upright blade, grip or staff: there the body begins."""
    return int(np.flatnonzero((cell[..., 3] > 0).sum(1) >= UPRIGHT)[0])


def reach(cell, whole):
    """How far the body goes behind and before the middle of his feet, without the weapon."""
    columns = np.flatnonzero((cell[..., 3] > 0).sum(0) >= (1 if whole else BODY))
    return [int(FEET[0] - columns.min()), int(columns.max()) + 1 - FEET[0]]


if __name__ == "__main__": main()
