"""Cuts the Arts figure off its blue background and darkens a grey patch above her trousers that means nothing. usage: cut.py <generated.png> <out.png>"""
import sys

import numpy as np
from PIL import Image

pic = np.asarray(Image.open(sys.argv[1]).convert("RGB")).astype(float)
blue = np.median(pic[:40, :40].reshape(-1, 3), axis=0)
over = pic[..., 2] - pic[..., :2].max(-1)  # how much more blue than anything else
alpha = 1 - np.clip((over - 25) / ((blue[2] - blue[:2].max()) * .85 - 25), 0, 1)
color = np.clip((pic - (1 - alpha[..., None]) * blue) / np.maximum(alpha, .05)[..., None], 0, 255)
color[..., 2] = np.minimum(color[..., 2], color[..., :2].max(-1) + 20)
patch = color[1424:1486, 805:856]  # rows, columns; only its grey, not the golden edges beside it
grey = np.clip((72 - np.ptp(patch, axis=2)) / 14, 0, 1)[..., None] * (patch.max(-1, keepdims=True) < 200); cloth = np.array((44, 41, 46)) + np.clip(patch.mean(-1, keepdims=True) - 90, -60, 30) * .12
patch[:] = patch * (1 - grey) + np.minimum(patch, cloth) * grey
Image.fromarray(np.dstack([color, alpha * 255]).round().astype(np.uint8), "RGBA").save(sys.argv[2])
