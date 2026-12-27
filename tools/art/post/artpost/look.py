"""Compares a pose with its still and says where to look. It never says that a pose is good: no script can."""
import cv2
import numpy as np

from .align import body_of
from .checks import _limbs
from .finish import nearest, to_lab
from .grid import boots_of, feet_of, ground_of, mask_of, own_colors
from .settings import SETTINGS

PIXELS = SETTINGS["pixels"]
NOTHING = "nothing found by script. That does not mean it is good: look at the picture"


def _beside(shape, ends, wide):
    """Everything not further than `wide` from the line between two points."""
    out = np.zeros(shape, np.uint8)
    cv2.line(out, *[tuple(int(round(v)) for v in p) for p in ends], 1, wide * 2 + 1)
    return out > 0


def _longest(points):
    hull = cv2.convexHull(points.astype(np.int32)).reshape(-1, 2).astype(float)
    return float(np.linalg.norm(hull[:, None] - hull[None], axis=2).max()) + 1


def weapons(pic, colors):
    """Each piece in the colors of the weapon: (length, pixels), the largest first. A hand or an arm in front of it does not
    make two of it: pieces on one line are one."""
    count, parts = cv2.connectedComponents(cv2.dilate(mask_of(pic, colors).astype(np.uint8), np.ones((3, 3), np.uint8)), connectivity=8)
    parts = np.where(mask_of(pic, colors), parts, 0)
    pieces = sorted((np.argwhere(parts == i)[:, ::-1] for i in range(1, count)), key=len, reverse=True)
    pieces = [p for p in pieces if len(p) >= 4]
    out = []
    while pieces:
        main, rest = pieces[0], []
        thin = min(cv2.minAreaRect(main.astype(np.float32))[1]) + 3
        for p in pieces[1:]:
            both = np.vstack([main, p])
            if min(cv2.minAreaRect(both.astype(np.float32))[1]) <= thin: main = both
            else: rest.append(p)
        out.append((_longest(main), len(main))); pieces = rest
    return out


def family(pic, rows=None, marked=None):
    """Does a new still belong beside u01, the measure of every figure (art-src/style.md)? Rows, outline and number of colors. Face,
    beauty and the size of the detail are for the eye. rows: what the unit has by its figure.json, without it the usual height counts.
    marked: the height up to the crown marked there by eye, for heroes with a staff, a ring or a hat above the head."""
    low, high = PIXELS["height_range"]
    small, big = PIXELS["height_ends"]
    tall, seen, said = marked or Still(pic).height, pic[..., 3] > 0, []
    if rows is not None:
        if abs(tall - rows) > PIXELS["height_off"]: said.append(f"the figure is {tall} px high, this unit has {rows} rows (figure.json). Never enlarge or shrink the pixels, draw it again")
    elif not small <= tall <= big: said.append(f"the figure is {tall} px high. A normal hero has 104, {low} to {high} is fine, {small} and {big} are the ends for small and for giant ones. Never enlarge or shrink the pixels, draw it again")
    elif not low <= tall <= high: said.append(f"the figure is {tall} px high. That is for {'small' if tall < low else 'giant'} units only (ruling R66: {low} to {high})")
    rim = seen & (cv2.erode(np.pad(seen, 1).astype(np.uint8), np.ones((3, 3), np.uint8))[1:-1, 1:-1] == 0)
    dark = float((to_lab(pic[rim][:, :3])[:, 0] < PIXELS["outline_dark"]).mean())
    if dark < PIXELS["outline_share"]: said.append(f"only {dark:.0%} of the outline is dark, u01 has 74%. Is the outline missing, light, or broken?")
    colors = len(np.unique(pic[seen][:, :3], axis=0))
    if colors < PIXELS["colors_least"]: said.append(f"the figure has only {colors} colors, u01 has 48. Is the shading missing?")
    return said


class Still:
    """What every pose is held against. weapon: the two ends of the weapon in the still, the grip and the tip."""

    def __init__(self, picture, weapon=None):
        self.picture, self.ends = picture, weapon
        self.colors = np.unique(picture[picture[..., 3] > 0][:, :3], axis=0).astype(np.float32)
        self.boots = boots_of(picture)
        self.blade = own_colors(picture, _beside(picture.shape[:2], weapon, 3), .6) if weapon else []
        self.weapon = (weapons(picture, self.blade) or [None])[0] if self.blade else None
        body = self.body(picture)
        rows = np.flatnonzero(body.any(axis=1))
        upper = np.zeros_like(body); upper[:rows[0] + (rows[-1] - rows[0]) * 2 // 5] = True
        top = np.zeros_like(body); top[:rows[0] + 9] = True
        # What tells the head from a hand held above it: the colors near the top that the rest of the figure hardly has.
        self.crown = [c for c in own_colors(picture, upper, .6) if mask_of(picture, [c])[top].any()]
        self.above = 0
        self.above = int(self._top(picture) - rows[0])  # The outline above the hair has the color of every outline.
        self.height = self.height_of(picture)

    def body(self, pic):
        """The figure without its weapon and other thin things."""
        blade = cv2.dilate(mask_of(pic, self.blade).astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
        solid = np.where(blade, 0, pic[..., 3]).astype(np.float32) / 255
        return body_of(solid if (solid > 0).any() else pic[..., 3].astype(np.float32) / 255, 110) > 0

    def _top(self, pic):
        rows = np.flatnonzero((mask_of(pic, self.crown) & self.body(pic)).sum(axis=1) >= 3) if self.crown else []
        if not len(rows): rows = np.flatnonzero(self.body(pic).any(axis=1))
        return int(rows[0]) - self.above

    def height_of(self, pic): return ground_of(pic, self.boots) - self._top(pic)

    def notes(self, pic, weapon=None, limbs=2, leap=False):
        """Where to look, in words. weapon: the two ends by hand, for a pose where the script does not find them."""
        said, seen = [], pic[..., 3] > 0
        if not seen.any(): return ["the picture is empty"]
        tall = self.height_of(pic)
        if abs(tall - self.height) > PIXELS["height_px"]:
            said.append(f"the figure is {tall} px high from sole to the top of the head, the still {self.height}. Does it crouch or bend, or did it grow or shrink?")
        off = ground_of(pic, self.boots) - feet_of(len(pic))[1]
        if off and not leap: said.append(f"the soles are {abs(off)} px {'below' if off > 0 else 'above'} the ground line")
        said += self._weapon(pic, weapon)
        far = nearest(to_lab(pic[seen][:, :3]), to_lab(self.colors))[1]
        share = float((far > PIXELS["color_far"]).mean())
        if share > PIXELS["color_far_share"]: said.append(f"{share:.0%} of the figure has colors that the still does not have")
        new = len(np.unique(pic[seen][far > 0][:, :3], axis=0)) if (far > 0).any() else 0
        if new and share <= PIXELS["color_far_share"]: said.append(f"{new} shades are not exactly those of the still. Run it through: run.sh grid, with --still")
        loose = np.sort(cv2.connectedComponentsWithStats(seen.astype(np.uint8), connectivity=8)[2][1:, cv2.CC_STAT_AREA])[:-1]
        if loose.sum() > (0 if loose.size and loose.max() >= PIXELS["stray_cells"] else 3): said.append(f"{int(loose.sum())} stray pixels in {len(loose)} places do not touch the figure")
        flat = lambda p: np.dstack([p[..., :3], p[..., 3] / 255]).astype(np.float32)
        more = _limbs(flat(pic), self.height) - _limbs(flat(self.picture), self.height)
        if more > limbs: said.append(f"{more} more parts stick out than in the still. Count arms and legs")
        return said

    def _weapon(self, pic, ends):
        if not self.weapon: return []
        found, said = weapons(pic, self.blade), []
        if ends: long, own = float(np.hypot(*np.subtract(*ends))), float(np.hypot(*np.subtract(*self.ends)))
        elif found: long, own = found[0][0], self.weapon[0]
        else: return ["the weapon is not to be found. Is it hidden, or gone?"]
        if abs(long / own - 1) > PIXELS["weapon_share"]:
            said.append(f"the weapon is {long:.0f} px long, in the still {own:.0f}: {abs(long / own - 1):.0%} {'longer' if long > own else 'shorter'}. Is a part of it hidden, or is it another weapon?")
        if sum(n >= PIXELS["second_share"] * self.weapon[1] for _, n in found) > 1: said.append("there may be a second weapon: two pieces have its colors and do not lie on one line")
        return said
