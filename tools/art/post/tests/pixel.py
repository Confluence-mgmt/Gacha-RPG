"""A figure in true pixels, drawn by code, and what a big picture model makes of it. Nothing here is taken from a game."""
import math

import cv2
import numpy as np

SIZE, GROUND = 256, 232
INK, SKIN, HAIR, COAT, FOLD, LIGHT, LEGS, BOOT, STEEL, SHINE, GOLD = ((36, 24, 32), (150, 190, 236), (40, 44, 150), (128, 72, 62), (94, 50, 44), (170, 106, 92), (78, 74, 84), (34, 42, 66),
                                                                     (200, 186, 176), (240, 232, 226), (70, 176, 222))
GREEN, MAGENTA = (64, 177, 0), (255, 0, 255)


def figure(arm=40, lean=0, blade=36, second=False, tall=100, sole=0, x=128):
    """256 x 256, clear, hard edges, facing left. arm: degrees, 0 is down, 90 straight ahead. Gives the picture and the two ends of the weapon."""
    img = np.zeros((SIZE, SIZE, 4), np.uint8)
    top, mid = GROUND - tall, x - lean

    def bar(a, b, wide, color):
        for w, c in ((wide + 2, INK), (wide, color)): cv2.line(img, a, b, (*c, 255), w)

    def box(x0, y0, x1, y1, color): cv2.rectangle(img, (x0, y0), (x1, y1), (*INK, 255), -1); cv2.rectangle(img, (x0 + 1, y0 + 1), (x1 - 1, y1 - 1), (*color, 255), -1)
    for foot, hip in ((x - 12, mid - 5), (x + 14, mid + 6)):
        bar((hip, 196), (foot + 2, 221), 7, LEGS)
        box(foot - 9, 222, foot + 6, 231 + sole, BOOT)
    box(mid - 15, top + 30, mid + 15, 206, COAT)
    box(mid + 5, top + 32, mid + 13, 204, FOLD)
    cv2.rectangle(img, (mid - 11, top + 34), (mid - 7, 186), (*LIGHT, 255), -1)
    cv2.rectangle(img, (mid - 14, 189), (mid + 14, 192), (*GOLD, 255), -1)
    box(mid - 16, top + 2, mid + 13, top + 30, SKIN)
    box(mid - 17, top, mid + 16, top + 12, HAIR)
    box(mid + 6, top + 8, mid + 16, top + 28, HAIR)
    cv2.rectangle(img, (mid - 11, top + 16), (mid - 9, top + 20), (*INK, 255), -1)
    ends = None
    for angle in ([arm + 100] if second else []) + [arm]:
        turn = lambda far, a, at: (round(at[0] - far * math.sin(math.radians(a))), round(at[1] + far * math.cos(math.radians(a))))
        shoulder = (mid - 4, top + 38)
        hand = turn(24, angle, shoulder)
        grip, tip = turn(5, angle + 25, hand), turn(5 + blade, angle + 25, hand)
        cv2.line(img, grip, tip, (*INK, 255), 5); cv2.line(img, grip, turn(4 + blade, angle + 25, hand), (*STEEL, 255), 3)
        bar(shoulder, hand, 7, LIGHT)
        cv2.circle(img, hand, 5, (*INK, 255), -1); cv2.circle(img, hand, 4, (*SKIN, 255), -1)
        ends = [list(grip), list(tip)]
    return img, ends


def model(img, cell=9.3, blur=1.0, noise=5.0, screen=GREEN, drift=0.0, start=(.33, .4), seed=1):
    """Enlarged to cells that are no whole number wide, not starting at the corner, with a grid that drifts, soft and noisy."""
    size = int(SIZE * cell)
    flat = np.where(img[..., 3:] > 0, img[..., :3], np.uint8(screen))
    at = np.arange(size) + .5
    look = [np.clip((at / cell - s + drift * np.sin(at / size * 2 * np.pi)), 0, SIZE - 1).astype(int) for s in start]
    big = flat[look[1]][:, look[0]].astype(np.float32)
    if blur: big = cv2.GaussianBlur(big, (0, 0), blur)
    return np.clip(np.round(big + np.random.RandomState(seed).normal(0, noise, big.shape)), 0, 255).astype(np.uint8)


def right(got, want):
    """How much is right, of all cells where either has something: clear where clear, and the same color."""
    either = (got[..., 3] > 0) | (want[..., 3] > 0)
    same = (got[..., 3] == want[..., 3]) & (np.abs(got[..., :3].astype(int) - want[..., :3]).max(axis=2) <= 6)
    return float(same[either].mean())


def painting(size=1024, seed=3):
    """A soft picture without pixels: what a model gives when it forgets the style."""
    big, _ = figure()
    flat = cv2.resize(np.where(big[..., 3:] > 0, big[..., :3], np.uint8(GREEN)), (size, size), interpolation=cv2.INTER_CUBIC)
    flat = cv2.GaussianBlur(flat.astype(np.float32), (0, 0), 7)
    return np.clip(flat + np.random.RandomState(seed).normal(0, 3, flat.shape), 0, 255).astype(np.uint8)
