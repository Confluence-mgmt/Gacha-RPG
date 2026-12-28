"""Pictures drawn by the tests. GitHub's machine has only the notes of Git LFS, not our paid pictures."""
import numpy as np
from PIL import Image, ImageDraw


def ground(wide=400, high=400):
    """A soft slope of colour: on it every hard edge shows."""
    x, y = np.meshgrid(np.linspace(0, 1, wide), np.linspace(0, 1, high))
    return np.stack([120 + 60 * x, 110 + 50 * y, 150 - 40 * x], axis=2).astype(np.uint8)


def with_disc(pic, at, radius, colour):
    im = Image.fromarray(pic)
    ImageDraw.Draw(im).ellipse([at[0] - radius, at[1] - radius, at[0] + radius, at[1] + radius], fill=tuple(colour))
    return np.asarray(im)


def face(left=(60, 170, 60), right=(60, 170, 60)):
    """Two eyes: white, a coloured iris, a black pupil. The irises are at (120, 200) and (280, 200), 16 wide to each side."""
    im = Image.new("RGB", (400, 400), (240, 200, 180))
    pen = ImageDraw.Draw(im)
    for x, colour in ((120, left), (280, right)):
        pen.ellipse([x - 40, 180, x + 40, 220], fill=(250, 250, 250))
        pen.ellipse([x - 16, 184, x + 16, 216], fill=tuple(colour))
        pen.ellipse([x - 5, 195, x + 5, 205], fill=(10, 10, 10))
    return np.asarray(im)


LEFT, RIGHT = (120, 200, 13, 13), (280, 200, 13, 13)
