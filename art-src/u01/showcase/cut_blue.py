"""Cuts one of Kaeda's two bought showcases (T-263) off its flat blue ground and makes the light behind her. No model paints here.
usage: cut_blue.py <generated.png> <cut.png>"""
import sys

import numpy as np
from PIL import Image


def cut(pic):
    """(colour, how much is there 0 to 1). Nothing on her is blue, so how much bluer than its other colours a pixel is says how much ground is in it."""
    ground = np.median(pic[:40, :40].reshape(-1, 3), axis=0); full = ground[2] - ground[:2].max()
    over = pic[..., 2] - pic[..., :2].max(-1)
    there = 1 - np.clip((over - 14) / (full * .9 - 14), 0, 1)
    color = np.clip((pic - (1 - there[..., None]) * ground) / np.maximum(there, .06)[..., None], 0, 255)
    color[..., 2] = np.minimum(color[..., 2], color[..., :2].max(-1) + 6)  # the last blue shine of the ground on hair and coat
    return color, np.where(there < .04, 0, there)


if __name__ == "__main__":
    color, there = cut(np.asarray(Image.open(sys.argv[1]).convert("RGB")).astype(float))
    Image.fromarray(np.dstack([color, there * 255]).round().astype(np.uint8), "RGBA").save(sys.argv[2], optimize=True)
