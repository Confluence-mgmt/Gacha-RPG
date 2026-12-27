"""Reads a large picture of pixel art back into its pixels: one color a cell, clear background, the colors of the still, feet on the ground.

A picture model draws "pixels" of about 8 screen pixels, a little soft, noisy, and not quite on one grid. Shrinking such a
picture mixes neighbours into mud. So first the grid is found, then every cell is asked for its middle.

How the grid is found: where two cells of different color meet there is an edge. Added up along all rows, the edges of a
drawn grid stand at even distances. The distance at which they are most in step is the one with the longest sum of
waves, the usual test for a hidden period (a periodogram, or Rayleigh's test, see "Rayleigh test" in N. I. Fisher,
"Statistical Analysis of Circular Data", 1993). Half the true distance is in step too, but less, and double is not.
"""
from dataclasses import dataclass

import cv2
import numpy as np

from .finish import nearest, to_lab
from .settings import SETTINGS, InputError

PIXELS = SETTINGS["pixels"]
FAR = ((255, 0, 255), (0, 177, 64), (255, 71, 0))  # Blue, green, red. Behind a picture that is clear already.


@dataclass
class Figure:
    """picture: 8 bit blue, green, red, alpha on the canvas, alpha 0 or 255. palette: its colors. About: what was found out."""
    picture: np.ndarray
    palette: np.ndarray
    about: dict


def _edges(img, axis):
    """How much changes from each column (axis 1) or row (axis 0) to the next, without the noise that is everywhere."""
    step = np.abs(np.diff(cv2.GaussianBlur(img, (0, 0), 0.8).astype(np.float32), axis=axis)).max(axis=2)
    # Most places are flat, so the middle value is the noise. Five times that is a real edge, and so is no gentle shading.
    step = np.maximum(step - max(8.0, 5 * float(np.median(step))), 0).sum(axis=1 - axis)
    return np.maximum(step - np.median(step), 0)


def _in_step(edges, size):
    """How far the edges lie on lines that are `size` apart, 0 to 1."""
    at = np.arange(1, len(edges) + 1)  # Edge i lies between pixel i and i + 1, so on the line i + 1.
    wave = (edges * np.exp(2j * np.pi * at / size)).sum() / max(edges.sum(), 1e-6)
    return abs(wave)


def _pitch(edges):
    """The size of a cell along one direction, and how sure (0 to 1)."""
    low, high = PIXELS["cell_px"]
    sizes, n = [low], len(edges)
    while sizes[-1] < high: sizes.append(sizes[-1] + 0.12 * sizes[-1] ** 2 / n)  # Fine enough that the last line is not missed.
    kept = np.flatnonzero(edges > edges.max() * 0.002)
    if len(kept) < 6: return 0.0, 0.0
    at, weight, sizes = (kept + 1).astype(np.float32), edges[kept].astype(np.float32), np.float32(sizes)
    power = np.concatenate([np.abs((weight * np.exp(2j * np.pi * at / part[:, None])).sum(axis=1)) for part in np.array_split(sizes, 40)]) / weight.sum()
    best = float(sizes[power.argmax()])
    fine = np.linspace(best * (1 - .3 * best / n), best * (1 + .3 * best / n), 41)
    best = max(fine, key=lambda s: _in_step(edges, s))
    return best, _in_step(edges, best)


def _lines(edges, size):
    """The lines between the cells, from border to border. The grid of a drawn picture drifts and its cells differ a little, so the lines
    are not counted off: of all rows of lines whose distances stay near one size, this is the one with the most edges on it (dynamic
    programming, as in R. Bellman, "Dynamic Programming", 1957). Where there are no edges the lines go on evenly."""
    n = len(edges)
    soft = cv2.GaussianBlur(edges.astype(np.float32)[None], (0, 0), max(.5, size * .07))[0]
    at = np.arange(0, 2 * n + 1) / 2  # Places, half a pixel apart. The edge between pixel i and i + 1 lies on i + 1.
    pull = np.interp(at, np.arange(1, n + 1), soft)
    pull = np.minimum(1, pull / max(np.percentile(soft[soft > 0], 95) if (soft > 0).any() else 1, 1e-6)) ** .75
    for _ in range(2):  # The second time with the size that the figure itself has.
        steps = np.arange(int(np.ceil(size * 1.6)), int(size * 2.4) + 1)
        cost = 16 * (steps / 2 / size - 1) ** 2
        best, back = pull.copy(), np.zeros(len(at), int)
        for x in range(steps[0], len(at)):
            many = np.searchsorted(steps, x, "right")
            told = best[x - steps[:many]] - cost[:many]
            k = told.argmax()
            if x >= 2 * size or told[k] > 0: best[x] += told[k]; back[x] = steps[k]
        x = len(at) - 1 - int(best[::-1][:int(2 * size)].argmax())
        path = [x]
        while back[x]: x -= back[x]; path.append(x)
        lines = at[path[::-1]]
        held = pull[path[::-1]] > .3
        both = held[1:] & held[:-1]
        if both.sum() >= 10: size = float(np.diff(lines)[both].mean())
    # Lines beyond the borders, for the strips there.
    return np.concatenate([[lines[0] - size], lines, [lines[-1] + size]])


def cells(img):
    """The picture with one pixel for each cell, and what was found. Refuses a picture without a clear grid."""
    along, down = _edges(img, 1), _edges(img, 0)
    (wide, sure_x), (high, sure_y) = _pitch(along), _pitch(down)
    sure = min(sure_x, sure_y)
    how = f"(cells of {wide:.2f} x {high:.2f} px, {sure:.0%} of the edges in step, {PIXELS['grid_least']:.0%} needed)"
    if not wide or not high: raise InputError("there is no clear pixel grid in this picture: it has next to no edges")
    if sure < PIXELS["grid_least"]:
        raise InputError(f"there is no clear pixel grid in this picture {how}. It is painted softly, or its pixels are smaller than {PIXELS['cell_px'][0]} px or of mixed sizes. Make it again: ask for larger, even pixels")
    if abs(wide / high - 1) > PIXELS["grid_apart"]:
        raise InputError(f"the pixels are not square or not of one size {how}. Make it again")
    lines = _lines(along, wide), _lines(down, high)
    out = []
    for edge, limit in zip(lines, (img.shape[1], img.shape[0])):
        # A strip at the border counts as a cell when most of it is in the picture.
        out.append([(a, b) for a, b in zip(edge, edge[1:]) if a > -.4 * (b - a) and b < limit + .4 * (b - a)])
    # The middle of each cell, five by five places, and of those the middle value: soft rims and noise fall away.
    spots = [np.float32([a + (b - a) * p for a, b in side for p in (.3, .4, .5, .6, .7)]) - .5 for side in out]
    grid = cv2.remap(cv2.GaussianBlur(img, (3, 3), 0) if min(wide, high) >= 7 else img, np.tile(spots[0], (len(spots[1]), 1)), np.repeat(spots[1][:, None], len(spots[0]), axis=1),
                     cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
    rows, cols = len(out[1]), len(out[0])
    grid = grid.reshape(rows, 5, cols, 5, img.shape[2]).transpose(0, 2, 1, 3, 4).reshape(rows, cols, 25, -1)
    return np.median(grid, axis=2).astype(np.float32), {"cell": [round(float(wide), 3), round(float(high), 3)], "in_step": round(float(sure), 3), "cells": [cols, rows]}, [[(a + b) / 2 for a, b in side] for side in out]


def _screen(grid):
    """The color of the background: the most usual one along the border."""
    ring = np.concatenate([grid[0], grid[-1], grid[:, 0], grid[:, -1]])
    key = np.median(ring, axis=0)
    if (np.linalg.norm(to_lab(ring) - to_lab(key), axis=1) > PIXELS["screen_far"] / 2).mean() > .15:
        raise InputError("the background is not one flat color along the border, or the figure touches it")
    return key


def _swallowed(grid, key, which):
    """Cells that were taken for background although their color is not quite the background's: clothes in nearly the color of
    the screen, or a shadow. Only areas at least 3 wide that touch the figure or lie in it: a soft rim is thinner."""
    lab = to_lab(grid)
    ring = np.concatenate([lab[0], lab[-1], lab[:, 0], lab[:, -1]])
    noise = float(np.percentile(np.linalg.norm(ring - to_lab(key), axis=1), 99))
    odd = ((which < 0) & (np.linalg.norm(lab - to_lab(key), axis=2) > 2 * noise + 2)).astype(np.uint8)
    odd = cv2.morphologyEx(odd, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    count, parts, stats, _ = cv2.connectedComponentsWithStats(odd, connectivity=4)
    near = cv2.dilate((which >= 0).astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
    return int(sum(stats[i, cv2.CC_STAT_AREA] for i in range(1, count) if stats[i, cv2.CC_STAT_AREA] >= PIXELS["stray_cells"] and near[parts == i].any()))


def _blocks(img):
    """The size of a pixel in a small picture that was enlarged exactly, or 0 when it is no such picture."""
    for k in (4, 3, 2):
        if not img.shape[0] % k and not img.shape[1] % k and np.array_equal(img, img[::k, ::k].repeat(k, 0).repeat(k, 1)): return k
    return 1 if max(img.shape[:2]) <= max(map(int, PIXELS["frames"])) or len(np.unique(img.reshape(-1, 3), axis=0)) <= 256 else 0


def _own_colors(grid, key):
    """The colors of a still that has no palette yet, the most used first. Shades that differ only by noise become one."""
    lab = to_lab(grid)
    figure = np.linalg.norm(lab - to_lab(key), axis=2) > PIXELS["screen_far"]
    inner = cv2.erode(figure.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
    behind = cv2.dilate((~figure).astype(np.uint8), np.ones((5, 5), np.uint8)) > 0  # At most two cells from the background.
    found, counts, edge = [], [], []
    # First from inside, where nothing of the background is mixed in, then from the rim what the inside does not have.
    for part in (inner, figure & ~inner):
        px, flat, rim = lab[part], grid[part], behind[part]
        while len(px):
            if found:
                new = nearest(px, to_lab(np.float32(found)))[1] > PIXELS["same_color"] * (1 if part is inner else 2)
                px, flat, rim = px[new], flat[new], rim[new]
                if not len(px): break
            some = px[:: max(1, len(px) // 600)]
            close = np.linalg.norm(px[None] - some[:, None], axis=2) < PIXELS["same_color"]
            mine = close[close.sum(axis=1).argmax()]
            if mine.sum() < (1 if part is inner else 3): break  # A rim color of its own shows more than once.
            color = np.median(flat[mine], axis=0)
            found.append(color); counts.append(int(mine.sum())); edge.append(bool(rim[mine].all()))
            px, flat, rim = px[~mine], flat[~mine], rim[~mine]
    if not found: raise InputError("there is no figure in this picture")
    # What lies only at the rim and is another color with some background in it is no color of hers. Asked at the end, when all are known.
    own = [i for i, thin in enumerate(edge) if not thin]
    own += [i for i, thin in enumerate(edge) if thin and (not own or not _is_mix(found[i], key, np.float32([found[j] for j in own])))]
    found, counts = [found[i] for i in own], [counts[i] for i in own]
    # Too many: again and again that color goes whose cells lose the least when they take the nearest color that stays (Ward's rule for
    # joining groups, 1963). By use alone twelve cells of green eyes went before the tenth shade of a coat.
    found, counts = np.float32(found), np.float64(counts)
    far = np.linalg.norm(to_lab(found)[:, None] - to_lab(found)[None], axis=2)
    np.fill_diagonal(far, np.inf)
    while len(found) > PIXELS["colors"]:
        near = far.argmin(axis=1)
        gone = int((counts * far[np.arange(len(far)), near] ** 2).argmin())
        counts[near[gone]] += counts[gone]
        found, counts = np.delete(found, gone, 0), np.delete(counts, gone)
        far = np.delete(np.delete(far, gone, 0), gone, 1)
    return np.round(found[np.argsort(counts, kind="stable")[::-1]])


def _is_mix(color, key, others):
    """Is this only one of the other colors with some background in it?"""
    way = others - key
    share = np.clip(((color - key) * way).sum(axis=1) / np.maximum((way * way).sum(axis=1), 1e-6), 0, 1)
    return bool((np.linalg.norm(key + share[:, None] * way - color, axis=1) < 16).any())


def _only_inside(still, palette):
    """Which colors the still has hardly ever at its rim, such as those of the eyes."""
    seen = still[..., 3] > 0
    rim = seen & (cv2.erode(seen.astype(np.uint8), np.ones((3, 3), np.uint8)) == 0)
    return np.array([mask_of(still, [c])[rim].sum() < .05 * mask_of(still, [c]).sum() for c in palette])


def _pick(grid, key, palette, inside=None):
    """For each cell the number of its color, or -1 for background. A cell where figure and background are mixed is taken apart:
    it is the color that explains it best together with a share of background, and clear when that share is the larger half.
    So no rim keeps a tint of the screen. inside: which colors do not come at a rim. Eye green with some magenta is slate, and so is an
    outline: beside the background such a color is no answer."""
    flat, own = grid.reshape(-1, 3), np.float32(palette)
    best, off = nearest(to_lab(flat), to_lab(own))
    behind = np.linalg.norm(to_lab(flat) - to_lab(key), axis=1)
    out = np.where(behind < np.minimum(off, PIXELS["screen_far"]), -1, best)
    torn = (off > PIXELS["same_color"]) & (behind > PIXELS["same_color"])
    if torn.any():
        some, way = flat[torn], own - key
        share = np.clip(((some[:, None] - key) * way).sum(axis=2) / np.maximum((way * way).sum(axis=1), 1e-6), 0, 1)
        miss = np.linalg.norm(key + share[..., None] * way - some[:, None], axis=2) + 8 * (1 - share)  # All else equal, the whole color wins.
        if inside is not None and not inside.all():
            clear = cv2.copyMakeBorder((out < 0).reshape(grid.shape[:2]).astype(np.uint8), 1, 1, 1, 1, cv2.BORDER_CONSTANT, value=1)
            beside = cv2.dilate(clear, np.ones((3, 3), np.uint8))[1:-1, 1:-1].ravel()[torn] > 0
            miss[np.ix_(beside, inside)] = np.inf
        k = miss.argmin(axis=1)
        out[torn] = np.where(share[np.arange(len(k)), k] >= .5, k, -1)
    return out.reshape(grid.shape[:2]), off.reshape(grid.shape[:2]), behind.reshape(grid.shape[:2])


def mask_of(pic, colors):
    """Where the picture has exactly one of these colors."""
    out = np.zeros(pic.shape[:2], bool)
    for c in colors: out |= (pic[..., :3] == c).all(axis=2)
    return out & (pic[..., 3] > 0)


def own_colors(pic, part, share):
    """The colors that lie mostly inside `part` of the picture, by at least `share` of their pixels."""
    seen = pic[..., 3] > 0
    colors, inside = np.unique(pic[seen & part][:, :3], axis=0, return_counts=True)
    return [tuple(c) for c, n in zip(colors.tolist(), inside) if n >= 3 and n >= share * mask_of(pic, [c]).sum()]


def boots_of(still):
    """How a sole is told from a blade that hangs lower: the colors that only the boots have, and how many rows of outline lie
    below them."""
    wide = (still[..., 3] > 0).sum(axis=1)
    rows = np.flatnonzero(wide)
    low = np.flatnonzero(wide >= min(8, wide.max()))[-1]  # A blade that hangs lower is thinner than two feet.
    part = np.zeros(still.shape[:2], bool)
    part[low - (low - rows[0]) // 8:low + 1] = True
    colors = own_colors(still, part, .6)
    return colors, int(low - np.flatnonzero(mask_of(still, colors).any(axis=1))[-1]) if colors else 0


def ground_of(picture, boots):
    """The row under the soles."""
    colors, below = boots
    rows = np.flatnonzero(mask_of(picture, colors).sum(axis=1) >= 3)
    if len(rows): return int(rows[-1]) + 1 + below
    wide = (picture[..., 3] > 0).sum(axis=1)
    return int(np.flatnonzero(wide >= min(8, wide.max()))[-1]) + 1


def feet_of(size):
    """The point on the ground of a canvas this large."""
    if str(size) not in PIXELS["frames"]: raise InputError(f"a frame is {' or '.join(PIXELS['frames'])} pixels wide, not {size}")
    return PIXELS["frames"][str(size)]


def read(img, still=None, lift=0, size=None):
    """The figure of a large picture on the canvas. still: the finished pixel still, for a pose. lift: how many pixels the feet are
    off the ground in this pose, for a leap. size: the canvas of a new still, 256 without it. A pose gets the canvas of its still."""
    if still is not None: size = still.shape[0]
    size = size or PIXELS["frame"]
    pivot = feet_of(size)
    clear = img.shape[2] == 4 and (img[..., 3] < 128).any()
    if clear:  # Put on the color that is furthest from all it wears.
        worn = img[img[..., 3] >= 128][:, :3].astype(int)
        if not len(worn): raise InputError("there is nothing in this picture")
        back = max(FAR, key=lambda c: np.percentile(np.abs(worn - c).sum(axis=1), 1))
        img = np.where(img[..., 3:] >= 128, img[..., :3], np.uint8(back))
    img = np.ascontiguousarray(img[..., :3])
    small = _blocks(img) if max(img.shape[:2]) <= size * 2 else 0
    if small:  # Pixels already.
        img = img[::small, ::small]
        grid, about, middles = img.astype(np.float32), {"cell": [small, small], "in_step": 1.0, "cells": [img.shape[1], img.shape[0]]}, [np.arange(n) + .5 for n in img.shape[1::-1]]
    else: grid, about, middles = cells(img)
    key = _screen(grid)
    palette = _own_colors(grid, key) if still is None else np.unique(still[still[..., 3] > 0][:, :3], axis=0).astype(np.float32)
    if np.linalg.norm(to_lab(palette) - to_lab(key), axis=1).min() < PIXELS["screen_far"] / 2:
        raise InputError("the figure wears a color that is too close to its background. Put it on another one: green, magenta or blue")
    which, off, behind = _pick(grid, key, palette, None if still is None else _only_inside(still, palette))
    # Specks far from the figure are dust of the model. Larger loose parts stay and are reported.
    count, parts, stats, _ = cv2.connectedComponentsWithStats((which >= 0).astype(np.uint8), connectivity=8)
    if count < 2: raise InputError("there is no figure in this picture")
    dust = [i for i in range(1, count) if stats[i, cv2.CC_STAT_AREA] < 3]
    which[np.isin(parts, dust)] = -1
    about["dust"] = len(dust)
    look, lost = [], _swallowed(grid, key, which)
    if lost: look.append(f"{lost} cells in or beside the figure were cleared, but their color is not quite the background's. Is a piece of clothing missing, or was there a shadow? Clothes near the color of the screen need another screen")
    if still is not None and max(abs(n - size) for n in about["cells"]) > size * PIXELS["cells_off"]:
        look.append(f"the picture has {about['cells'][0]} x {about['cells'][1]} cells, the still was sent with {size} x {size}. Its grid drifts, or it was drawn anew in another size: rows may be missing or double. Hold it against the still")
    if about["in_step"] < PIXELS["grid_weak"]: look.append(f"the grid is weak: only {about['in_step']:.0%} of the edges lie on it. Thin lines may be wrong, look at them closely")
    about["look"] = look
    solid = which >= 0
    inside = cv2.erode(solid.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
    about["foreign"] = round(float((off[inside] > PIXELS["color_far"]).mean()) if inside.any() else 0.0, 4)
    small = np.zeros((*which.shape, 4), np.uint8)
    small[solid, :3], small[solid, 3] = palette[which[solid]], 255
    # How far the columns and the rows of cells are from their place on the canvas, if the picture is the canvas enlarged.
    usual = [int(round(float(np.median((np.float64(mid) / wide * size - .5 - np.arange(len(mid)))[solid.any(axis=axis)])))) for axis, (mid, wide) in enumerate(zip(middles, img.shape[1::-1]))]
    return _stand(small, still, lift, palette, about, size, pivot, usual)


def _stand(small, still, lift, palette, about, size, pivot, usual):
    """On the canvas: the soles on the ground line, and sideways where the model left it, or the feet on the pivot."""
    ground = ground_of(small, boots_of(small if still is None else still)) + lift
    rows, cols = np.flatnonzero((small[..., 3] > 0).any(axis=1)), np.flatnonzero((small[..., 3] > 0).any(axis=0))
    same_place = still is not None and all(abs(n - size) <= size * .03 for n in small.shape[:2])
    if same_place: x = usual[0]
    else:
        feet = np.flatnonzero((small[max(0, ground - lift - 4):ground - lift, :, 3] > 0).any(axis=0))
        x = pivot[0] - int(round((feet[0] + feet[-1] + 1) / 2))
    y = pivot[1] - ground
    if cols[0] + x < 0 or cols[-1] + x >= size or rows[0] + y < 0 or rows[-1] + y >= size:
        raise InputError(f"the figure does not fit on {size} x {size}: it is {cols[-1] - cols[0] + 1} wide and {rows[-1] - rows[0] + 1} high. Its pixels are too small for this figure")
    out = np.zeros((size, size, 4), np.uint8)
    part = small[rows[0]:rows[-1] + 1, cols[0]:cols[-1] + 1]
    out[rows[0] + y:rows[-1] + 1 + y, cols[0] + x:cols[-1] + 1 + x] = part
    if same_place: about["moved_down"] = int(y - usual[1])  # So much the feet were off the ground line.
    about.update(colors=len(np.unique(out[out[..., 3] > 0][:, :3], axis=0)))
    return Figure(out, palette, about)
